using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using KartRider.Logging;
using Profile;

namespace KartRider
{
    /// <summary>
    /// 管理接口（默认 127.0.0.1:39314；可用 AdminBind 开放到远端）。
    ///
    /// 用裸 TcpListener 实现最小 HTTP/1.1，避免 HttpListener 的 URL ACL 依赖。
    /// 默认只绑回环；绑定非回环地址时必须配置 AdminToken，浏览器首次访问会跳转
    /// /login，登录成功后写入 HttpOnly Cookie。
    ///
    ///   GET /healthz   存活探针
    ///   GET /status    在线人数、房间数、关键计数、内存
    ///   GET /metrics   Prometheus 文本格式
    ///   GET /rooms     房间列表（id/人数/是否开局）
    /// </summary>
    public static class LocalAdminApi
    {
        private static TcpListener _listener;
        private static volatile bool _running;
        private static readonly object Gate = new();

        public static bool IsRunning => _running;

        /// <summary>
        /// 收到 POST /shutdown 时的回调（由 ServerProgram 设置为请求退出）。
        /// 仅绑回环、可选 Token，供图形管理器优雅停止服务端。
        /// </summary>
        public static Action OnShutdownRequested;

        public static void Start(int port, string token = null, string bindAddress = null)
        {
            lock (Gate)
            {
                if (_running || port <= 0)
                {
                    return;
                }

                IPAddress bindIP = IPAddress.Loopback;
                if (!string.IsNullOrWhiteSpace(bindAddress))
                {
                    if (string.Equals(bindAddress, "localhost", StringComparison.OrdinalIgnoreCase))
                    {
                        bindIP = IPAddress.Loopback;
                    }
                    else if (!IPAddress.TryParse(bindAddress, out bindIP))
                    {
                        Log.Error($"[Admin] 管理绑定地址无效: {bindAddress}");
                        return;
                    }
                }

                // 非回环绑定必须配置 Token，避免管理后台裸奔公网
                if (!IPAddress.IsLoopback(bindIP) && string.IsNullOrEmpty(token))
                {
                    Log.Error("[Admin] 管理后台绑定到非回环地址时必须设置 AdminToken，已拒绝启动");
                    return;
                }

                try
                {
                    _listener = new TcpListener(bindIP, port);
                    _listener.Start();
                    _running = true;
                    _ = AcceptLoop(token);
                    Log.Info($"[Admin] 管理平台:http://{bindIP}:{port}/" +
                             (IPAddress.IsLoopback(bindIP) ? "（仅本机）" : "（允许远程访问，需 Token 登录）"));
                }
                catch (Exception ex)
                {
                    Log.Warn($"[Admin] 管理接口启动失败（端口 {port}）: {ex.Message}");
                    _running = false;
                    _listener = null;
                }
            }
        }

        public static void Stop()
        {
            lock (Gate)
            {
                _running = false;
                try
                {
                    _listener?.Stop();
                }
                catch
                {
                }
                _listener = null;
            }
        }

        private static async System.Threading.Tasks.Task AcceptLoop(string token)
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    if (_running)
                    {
                        Log.Debug($"[Admin] 接受连接失败: {ex.Message}");
                    }
                    continue;
                }

                _ = HandleAsync(client, token);
            }
        }

        private static async System.Threading.Tasks.Task HandleAsync(TcpClient client, string token)
        {
            try
            {
                client.NoDelay = true;
                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    client.ReceiveTimeout = 5000;
                    byte[] buffer = new byte[8192];
                    var raw = new MemoryStream();
                    int headerEnd = -1;
                    while (raw.Length < 4 * 1024 * 1024)
                    {
                        int read = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                        if (read <= 0)
                        {
                            break;
                        }
                        raw.Write(buffer, 0, read);
                        byte[] snapshot = raw.ToArray();
                        headerEnd = IndexOfHeaderEnd(snapshot, snapshot.Length);
                        if (headerEnd >= 0)
                        {
                            break;
                        }
                    }
                    if (headerEnd < 0)
                    {
                        await WriteAsync(stream, 400, "text/plain", "bad request").ConfigureAwait(false);
                        return;
                    }
                    byte[] rawBytes = raw.ToArray();
                    string head = Encoding.ASCII.GetString(rawBytes, 0, headerEnd);
                    string[] lines = head.Split("\r\n");
                    string[] parts = lines[0].Split(' ');
                    if (parts.Length < 2)
                    {
                        await WriteAsync(stream, 400, "text/plain", "bad request").ConfigureAwait(false);
                        return;
                    }

                    string method = parts[0];
                    string path = parts[1];
                    string query = "";
                    int q = path.IndexOf('?');
                    if (q >= 0)
                    {
                        query = path.Substring(q + 1);
                        path = path.Substring(0, q);
                    }

                    bool isPost = string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase);
                    bool isGet = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase);
                    string trimPath = path.TrimEnd('/');
                    bool isShutdown = isPost && trimPath.Equals("/shutdown", StringComparison.OrdinalIgnoreCase);
                    bool isLogin = trimPath.Equals("/login", StringComparison.OrdinalIgnoreCase);
                    bool isPageOrApi = path == "/" || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase)
                                       || path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
                                       || isShutdown;
                    if (!isGet && !(isPost && (isPageOrApi || isLogin)))
                    {
                        await WriteAsync(stream, 405, "text/plain", "only GET (and POST /api/*, /login) is allowed").ConfigureAwait(false);
                        return;
                    }

                    // 登录页：未配置 Token 时直接回首页；配置后提供简单密码框并写 Cookie
                    if (isLogin)
                    {
                        if (isPost)
                        {
                            string bodyText = await ReadBodyAsync(stream, rawBytes, headerEnd, lines).ConfigureAwait(false);
                            string submitted = GetFormValue(bodyText, "token");
                            if (!string.IsNullOrEmpty(token) && string.Equals(submitted, token, StringComparison.Ordinal))
                            {
                                string cookie = "KRAdminToken=" + Uri.EscapeDataString(token) + "; Path=/; HttpOnly; SameSite=Lax";
                                await WriteAsync(stream, 302, "text/html", "", "Location: /\r\nSet-Cookie: " + cookie + "\r\n").ConfigureAwait(false);
                                return;
                            }
                            await WriteAsync(stream, 403, "text/html", LoginPage("令牌不正确")).ConfigureAwait(false);
                            return;
                        }

                        if (string.IsNullOrEmpty(token))
                        {
                            await WriteAsync(stream, 302, "text/html", "", "Location: /\r\n").ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteAsync(stream, 200, "text/html", LoginPage(null)).ConfigureAwait(false);
                        }
                        return;
                    }

                    if (!string.IsNullOrEmpty(token) && !TokenMatches(query, lines, token))
                    {
                        if (isGet && (path == "/" || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase)))
                        {
                            await WriteAsync(stream, 302, "text/html", "", "Location: /login\r\n").ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteAsync(stream, 401, "text/plain", "unauthorized").ConfigureAwait(false);
                        }
                        return;
                    }

                    // 允许通过 /?token=xxx 打开后自动写入 Cookie，后续 API fetch 就不用再带 token
                    if (!string.IsNullOrEmpty(token)
                        && isGet
                        && (path == "/" || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
                        && QueryTokenMatches(query, token)
                        && !CookieTokenMatches(lines, token))
                    {
                        string cookie = "KRAdminToken=" + Uri.EscapeDataString(token) + "; Path=/; HttpOnly; SameSite=Lax";
                        await WriteAsync(stream, 302, "text/html", "", "Location: /\r\nSet-Cookie: " + cookie + "\r\n").ConfigureAwait(false);
                        return;
                    }

                    // 图形管理器用的优雅停止入口；只接受 POST，避免误触
                    if (isPost && path.TrimEnd('/').Equals("/shutdown", StringComparison.OrdinalIgnoreCase))
                    {
                        Action shutdown = OnShutdownRequested;
                        if (shutdown == null)
                        {
                            await WriteAsync(stream, 501, "text/plain", "shutdown not available").ConfigureAwait(false);
                            return;
                        }
                        shutdown();
                        await WriteAsync(stream, 200, "text/plain", "stopping").ConfigureAwait(false);
                        return;
                    }

                    // 网页管理后台（/ 与 /api/*）交给 AdminWeb
                    if (isPageOrApi)
                    {
                        string bodyText = await ReadBodyAsync(stream, rawBytes, headerEnd, lines).ConfigureAwait(false);
                        AdminWeb.Result result = AdminWeb.Handle(method, path, query, bodyText);
                        await WriteAsync(stream, result.Code, result.ContentType, result.Body).ConfigureAwait(false);
                        return;
                    }

                    switch (path.TrimEnd('/').ToLowerInvariant())
                    {
                        case "":
                        case "/healthz":
                            await WriteAsync(stream, 200, "text/plain", "ok").ConfigureAwait(false);
                            break;
                        case "/status":
                            await WriteAsync(stream, 200, "application/json", JsonSerializer.Serialize(BuildStatus())).ConfigureAwait(false);
                            break;
                        case "/metrics":
                            await WriteAsync(stream, 200, "text/plain; version=0.0.4", BuildMetrics()).ConfigureAwait(false);
                            break;
                        case "/rooms":
                            await WriteAsync(stream, 200, "application/json", JsonSerializer.Serialize(BuildRooms())).ConfigureAwait(false);
                            break;
                        case "/packets":
                        {
                            // 回看最近 N 个包：/packets?n=200&filter=GameSlot&dir=C
                            int count = ParseInt(GetQuery(query, "n"), 100);
                            string filter = GetQuery(query, "filter");
                            string dir = GetQuery(query, "dir");
                            var packetLines = PacketRing.Snapshot(Math.Clamp(count, 1, PacketRing.Capacity), filter, dir);
                            string header = $"# 最近 {packetLines.Count} 个包（总记录 {PacketRing.Total}，容量 {PacketRing.Capacity}）"
                                            + Environment.NewLine;
                            await WriteAsync(stream, 200, "text/plain", header + string.Join(Environment.NewLine, packetLines)).ConfigureAwait(false);
                            break;
                        }
                        default:
                            await WriteAsync(stream, 404, "text/plain", "not found").ConfigureAwait(false);
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug($"[Admin] 请求处理失败: {ex.Message}");
            }
        }

        private static int IndexOfHeaderEnd(byte[] data, int length)
        {
            for (int i = 0; i + 3 < length; i++)
            {
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
                {
                    return i;
                }
            }
            return -1;
        }

        private static async System.Threading.Tasks.Task<string> ReadBodyAsync(
            NetworkStream stream, byte[] rawBytes, int headerEnd, string[] lines)
        {
            int contentLength = 0;
            foreach (string line in lines)
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(line.Substring("Content-Length:".Length).Trim(), out int parsedLength))
                {
                    contentLength = parsedLength;
                }
            }
            int prefixLength = Math.Max(0, rawBytes.Length - headerEnd - 4);
            byte[] body = new byte[contentLength > prefixLength ? contentLength : prefixLength];
            if (prefixLength > 0)
            {
                Array.Copy(rawBytes, headerEnd + 4, body, 0, prefixLength);
            }
            int got = prefixLength;
            while (got < body.Length)
            {
                int read = await stream.ReadAsync(body, got, body.Length - got).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }
                got += read;
            }
            return Encoding.UTF8.GetString(body, 0, got);
        }

        private static string GetFormValue(string body, string key)
        {
            if (string.IsNullOrEmpty(body))
            {
                return null;
            }
            foreach (string pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == key)
                {
                    try
                    {
                        return Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' '));
                    }
                    catch
                    {
                        return null;
                    }
                }
            }
            return null;
        }

        private static string LoginPage(string error)
        {
            string errorBlock = string.IsNullOrEmpty(error)
                ? ""
                : $"<p style=\"color:#c00\">{System.Net.WebUtility.HtmlEncode(error)}</p>";
            return "<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\">"
                 + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">"
                 + "<title>KartRider 管理登录</title></head>"
                 + "<body style=\"font-family:system-ui,sans-serif;max-width:420px;margin:80px auto;padding:24px;\">"
                 + "<h2>KartRider 管理后台</h2>"
                 + errorBlock
                 + "<form method=\"post\" action=\"/login\">"
                 + "<p><input type=\"password\" name=\"token\" placeholder=\"管理令牌 AdminToken\" "
                 + "style=\"width:100%;padding:10px;box-sizing:border-box\" autofocus></p>"
                 + "<p><button type=\"submit\" style=\"padding:10px 24px\">登录</button></p>"
                 + "</form></body></html>";
        }

        private static bool QueryTokenMatches(string query, string token)
        {
            if (string.IsNullOrEmpty(query))
            {
                return false;
            }
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == "token")
                {
                    try
                    {
                        return Uri.UnescapeDataString(pair.Substring(eq + 1)) == token;
                    }
                    catch
                    {
                        return false;
                    }
                }
            }
            return false;
        }

        private static bool CookieTokenMatches(string[] headerLines, string token)
        {
            foreach (string line in headerLines)
            {
                if (!line.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                foreach (string part in line.Substring("Cookie:".Length).Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    string item = part.Trim();
                    if (item.StartsWith("KRAdminToken=", StringComparison.Ordinal))
                    {
                        try
                        {
                            return Uri.UnescapeDataString(item.Substring("KRAdminToken=".Length)) == token;
                        }
                        catch
                        {
                            return false;
                        }
                    }
                }
            }
            return false;
        }

        private static string GetQuery(string query, string key)
        {
            if (string.IsNullOrEmpty(query))
            {
                return null;
            }
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == key)
                {
                    return Uri.UnescapeDataString(pair.Substring(eq + 1));
                }
            }
            return null;
        }

        private static int ParseInt(string text, int fallback)
        {
            return int.TryParse(text, out int value) ? value : fallback;
        }

        private static bool TokenMatches(string query, string[] headerLines, string token)
        {
            if (QueryTokenMatches(query, token) || CookieTokenMatches(headerLines, token))
            {
                return true;
            }
            foreach (string line in headerLines)
            {
                if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)
                    && line.Substring("Authorization:".Length).Trim() == "Bearer " + token)
                {
                    return true;
                }
            }
            return false;
        }

        private static Dictionary<string, object> BuildStatus()
        {
            var status = Metrics.Snapshot();
            status["online"] = ClientManager.OnlineCount;
            status["rooms"] = RoomManager._rooms.Count;
            status["udpPeers"] = UdpServer.PeerCount;
            status["profilesCached"] = ProfileService.CachedProfiles;
            status["packetRingTotal"] = PacketRing.Total;
            status["packetRingCapacity"] = PacketRing.Capacity;
            status["players"] = ClientManager.GetOnlinePlayers();

            List<string> roomList = new();
            foreach (var pair in RoomManager._rooms.OrderBy(k => k.Key).Take(50))
            {
                roomList.Add($"{pair.Key}:{pair.Value.GetPlayerCount()}/{(pair.Value.Started ? "playing" : "waiting")}");
            }
            status["roomList"] = roomList;
            return status;
        }

        private static string BuildMetrics()
        {
            var sb = new StringBuilder();
            void Add(string name, object value, string help)
            {
                sb.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n');
                sb.Append("# TYPE ").Append(name).Append(" gauge\n");
                sb.Append(name).Append(' ').Append(value).Append('\n');
            }

            var s = Metrics.Snapshot();
            Add("kr_online_players", ClientManager.OnlineCount, "当前在线玩家数");
            Add("kr_rooms", RoomManager._rooms.Count, "房间数");
            Add("kr_uptime_seconds", s["uptimeSeconds"], "运行秒数（自进程启动）");
            Add("kr_tcp_packets_total", s["tcpIn"], "TCP 收包总数");
            Add("kr_tcp_packets_out_total", s["tcpOut"], "TCP 发包总数");
            Add("kr_udp_packets_total", s["udpIn"], "UDP 收包总数");
            Add("kr_udp_packets_out_total", s["udpOut"], "UDP 发包总数");
            Add("kr_tcp_in_per_sec", s["tcpInPerSec"], "TCP 收包速率");
            Add("kr_udp_in_per_sec", s["udpInPerSec"], "UDP 收包速率");
            Add("kr_handler_errors_total", s["handlerErrors"], "处理器异常次数");
            Add("kr_protocol_errors_total", s["protocolErrors"], "协议错误次数");
            Add("kr_checksum_mismatch_total", s["checksumMismatch"], "校验和不匹配次数");
            Add("kr_disconnects_total", s["disconnects"], "断开次数");
            Add("kr_slow_client_drops_total", s["slowClientDrops"], "慢客户端被断开次数");
            Add("kr_profile_cache_hits_total", s["profileCacheHits"], "档案缓存命中");
            Add("kr_profile_cache_misses_total", s["profileCacheMisses"], "档案缓存未命中");
            Add("kr_profile_disk_reads_total", s["profileDiskReads"], "档案磁盘读取次数");
            Add("kr_profile_disk_writes_total", s["profileDiskWrites"], "档案磁盘写入次数");
            Add("kr_memory_working_set_mb", s["workingSetMB"], "工作集（MB）");
            Add("kr_gc_heap_mb", s["gcHeapMB"], "GC 堆（MB）");
            return sb.ToString();
        }

        private static List<object> BuildRooms()
        {
            var list = new List<object>();
            foreach (var pair in RoomManager._rooms.OrderBy(k => k.Key))
            {
                var room = pair.Value;
                list.Add(new
                {
                    id = pair.Key,
                    name = room.RoomName,
                    players = room.GetPlayerCount(),
                    ai = room.GetAiCount(),
                    started = room.Started,
                    locked = room.Lock
                });
            }
            return list;
        }

        private static async System.Threading.Tasks.Task WriteAsync(
            NetworkStream stream, int code, string contentType, string body, string extraHeaders = null)
        {
            byte[] payload = Encoding.UTF8.GetBytes(body ?? "");
            string reason = code switch
            {
                200 => "OK",
                302 => "Found",
                400 => "Bad Request",
                401 => "Unauthorized",
                403 => "Forbidden",
                404 => "Not Found",
                405 => "Method Not Allowed",
                _ => "OK"
            };
            string head = $"HTTP/1.1 {code} {reason}\r\n"
                          + $"Content-Type: {contentType}; charset=utf-8\r\n"
                          + $"Content-Length: {payload.Length}\r\n"
                          + "Cache-Control: no-store\r\n"
                          + "Connection: close\r\n"
                          + (extraHeaders ?? "")
                          + "\r\n";
            byte[] headBytes = Encoding.ASCII.GetBytes(head);
            await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);
            if (payload.Length > 0)
            {
                await stream.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
            }
            await stream.FlushAsync().ConfigureAwait(false);
        }
    }
}
