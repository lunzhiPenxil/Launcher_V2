using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using KartRider.Common.Data;
using KartRider.Logging;
using KartRider.Packet;
using Profile;

namespace KartRider
{
    /// <summary>
    /// 独立服务端入口。
    ///
    /// 与客户端启动器（Launcher.exe）分离运行：
    ///   1. 读取服务端设置与 KartRider.pin；
    ///   2. 先加载 Data 顶层 *.lpk，再开始监听（避免客户端在数据未就绪时连入）；
    ///   3. 启动 TCP/UDP/Msgr 监听及可选管理接口；
    ///   4. Ctrl+C 优雅停止。
    ///
    /// 常用参数：
    ///   --port 39311
    ///   --data-dir C:\KartRider_Server        （含 Data 子目录和 KartRider.pin）
    ///   --pin C:\KartRider_Server\KartRider.pin
    ///   --advertise-mode local|fixed|any      （默认 local）
    ///   --advertise 192.168.1.10              （fixed 模式/NAT）
    ///   --relay-advertise 127.0.0.1           （IPv6 TinyMapper 客户端）
    ///   --disable-p2p                         （虚拟局域网/公网推荐）
    ///   --single-port                         只开放 TCP/UDP 主端口（聊天/好友不可用）
    ///   --admin-port 39314
    ///   --admin-token change-me
    ///   --admin-bind 0.0.0.0                 （允许远程管理；必须配 Token）
    /// </summary>
    internal static class ServerProgram
    {
        private static readonly ManualResetEventSlim ExitEvent = new(false);

        private static int Main(string[] args)
        {
            TrySetConsoleEncoding();

            ServerOptions options = ServerOptions.Parse(args);
            if (options.Help)
            {
                PrintHelp();
                return 0;
            }

            // 服务端以文件日志为主：必须在 Log.Init 之前打开文件开关
            Log.SetFileEnabled(true);
            Log.Init(Path.Combine(FileName.appDir, "Logs"), LogLevel.Info, packetTrace: false,
                     console: true, announce: true);

            try
            {
                FileName.EnsureProfileDir();
                ProfileService.LoadSettings();
                ApplyOptions(options);

                Log.Info($"[Server] 端口={ProfileService.SettingConfig.ServerPort}，公告模式={ProfileService.SettingConfig.AdvertiseMode}，"
                         + $"AdvertiseIP={ProfileService.SettingConfig.AdvertiseIP}，RelayAdvertise={ProfileService.SettingConfig.RelayAdvertise}，"
                         + $"DisableP2P={ProfileService.SettingConfig.DisableP2P}，SinglePort={ProfileService.SettingConfig.SinglePort}");
                foreach (var nic in LanIpGetter.GetAllLocalLanInterfaces())
                {
                    Log.Info($"[Server] 本机地址: {nic.Address} ({nic.Name})");
                }

                // 服务端数据目录：默认与 Server.exe 同目录，也可指向一份只读的客户端数据目录
                string dataRoot = ResolveDataRoot(options);
                string dataDir = ResolveDataDir(dataRoot);
                string pinPath = ResolvePinPath(options, dataRoot);

                if (!File.Exists(pinPath))
                {
                    Log.Error($"[Server] 找不到 KartRider.pin: {pinPath}（用 --pin 指定，或放到数据目录下）");
                    return 2;
                }
                if (!Directory.Exists(dataDir))
                {
                    Log.Error($"[Server] 找不到游戏数据目录: {dataDir}（用 --data-dir 指定含 Data 的目录）");
                    return 3;
                }

                LoadPin(pinPath);
                ProfileService.SaveSettings();

                BuiltInPacketRegistry.RegisterAll();
                ModelMax.SyncLocalFile(FileName.ModelMax_LoadFile);

                // 先加载数据，再监听端口
                string dumpInput = File.Exists(Path.Combine(dataDir, "aaa.pk"))
                    ? Path.Combine(dataDir, "aaa.pk")
                    : dataDir;
                Log.Info($"[Server] 开始加载游戏数据: {dumpInput}");
                var pack = KartRhoFile.Dump(dumpInput);
                bool dataIncomplete = pack == null
                    || GameSupport.Channels.Count == 0
                    || Kart.kartName.Count == 0;
                if (dataIncomplete)
                {
                    if (!options.AllowEmptyData)
                    {
                        Log.Error($"[Server] 游戏数据不完整（频道 {GameSupport.Channels.Count}，车辆 {Kart.kartName.Count}），"
                                  + "拒绝启动；请检查 Data 是否为完整客户端数据，或先用 --validate 诊断");
                        return 4;
                    }
                    Log.Warn($"[Server] 游戏数据不完整（频道 {GameSupport.Channels.Count}，车辆 {Kart.kartName.Count}），"
                             + "但指定了 --allow-empty-data，继续启动（仅用于诊断/联调）");
                }
                else
                {
                    Log.Info($"[Server] 游戏数据加载完成，频道 {GameSupport.Channels.Count} 个，车辆 {Kart.kartName.Count} 个");
                }

                if (options.ValidateOnly)
                {
                    if (dataIncomplete)
                    {
                        Log.Error("[Server] --validate 失败：数据不完整");
                        return 4;
                    }
                    Log.Info("[Server] --validate 通过：数据可加载");
                    return 0;
                }

                // 复刻启动器 OnLoad 的 UserNO 预分配，保证重启后玩家编号稳定
                PreallocateUserNumbers();

                try
                {
                    RouterListener.Start();
                }
                catch (System.Net.Sockets.SocketException ex)
                {
                    Log.Error($"[Server] 监听端口失败（可能被占用）: {ex.Message}");
                    return 5;
                }

                Metrics.StartSampler();
                if (ProfileService.SettingConfig.AdminPort > 0)
                {
                    // 图形管理器通过 POST /shutdown 请求优雅退出
                    LocalAdminApi.OnShutdownRequested = () => ExitEvent.Set();
                    LocalAdminApi.Start(ProfileService.SettingConfig.AdminPort,
                                        ProfileService.SettingConfig.AdminToken,
                                        ProfileService.SettingConfig.AdminBind);
                }

                Log.Info("[Server] 服务端已启动。按 Ctrl+C 停止。");
                Console.CancelKeyPress += OnCancelKeyPress;
                ExitEvent.Wait();
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("[Server] 启动失败", ex);
                return 1;
            }
            finally
            {
                try { RouterListener.Stop(); } catch { }
                try { LocalAdminApi.Stop(); } catch { }
                Log.Info("[Server] 已停止");
            }
        }

        private static void OnCancelKeyPress(object sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            ExitEvent.Set();
        }

        private static void TrySetConsoleEncoding()
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch
            {
                // 无控制台/服务宿主下忽略
            }
        }

        private static void ApplyOptions(ServerOptions options)
        {
            if (options.Port.HasValue)
            {
                if (options.Port.Value <= 0 || options.Port.Value > 65533)
                {
                    throw new ArgumentException("--port 必须在 1..65533（还需要 +2 的 Msgr 端口）");
                }
                ProfileService.SettingConfig.ServerPort = (ushort)options.Port.Value;
            }
            if (!string.IsNullOrEmpty(options.AdvertiseMode))
            {
                ProfileService.SettingConfig.AdvertiseMode = options.AdvertiseMode;
            }
            if (options.AdvertiseIP != null)
            {
                ProfileService.SettingConfig.AdvertiseIP = options.AdvertiseIP;
            }
            if (options.RelayAdvertise != null)
            {
                ProfileService.SettingConfig.RelayAdvertise = options.RelayAdvertise;
            }
            if (options.DisableP2P.HasValue)
            {
                ProfileService.SettingConfig.DisableP2P = options.DisableP2P.Value;
            }
            if (options.SinglePort.HasValue)
            {
                ProfileService.SettingConfig.SinglePort = options.SinglePort.Value;
            }
            if (options.AdminPort.HasValue)
            {
                ProfileService.SettingConfig.AdminPort = (ushort)options.AdminPort.Value;
            }
            if (options.AdminToken != null)
            {
                ProfileService.SettingConfig.AdminToken = options.AdminToken;
            }
            if (options.AdminBind != null)
            {
                ProfileService.SettingConfig.AdminBind = options.AdminBind;
            }
            if (options.SpeedPatch)
            {
                Program.SpeedPatch = true;
            }
            if (!string.IsNullOrEmpty(options.GameDataDir))
            {
                ProfileService.SettingConfig.GameDataDir = options.GameDataDir;
            }
        }

        private static string ResolveDataRoot(ServerOptions options)
        {
            string root = options.DataDir;
            if (string.IsNullOrEmpty(root))
            {
                root = ProfileService.SettingConfig.GameDataDir;
            }
            if (string.IsNullOrEmpty(root))
            {
                root = FileName.appDir;
            }
            return Path.GetFullPath(root);
        }

        /// <summary>接受 --data-dir 指向"含 Data 的根目录"或"Data 目录本身"。</summary>
        private static string ResolveDataDir(string dataRoot)
        {
            if (Directory.Exists(Path.Combine(dataRoot, "Data")))
            {
                return Path.Combine(dataRoot, "Data");
            }
            if (string.Equals(Path.GetFileName(dataRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                               "Data", StringComparison.OrdinalIgnoreCase))
            {
                return dataRoot;
            }
            return Path.Combine(dataRoot, "Data");
        }

        private static string ResolvePinPath(ServerOptions options, string dataRoot)
        {
            if (!string.IsNullOrEmpty(options.PinPath))
            {
                return Path.GetFullPath(options.PinPath);
            }
            string inApp = Path.Combine(FileName.appDir, "KartRider.pin");
            if (File.Exists(inApp))
            {
                return inApp;
            }
            return Path.Combine(dataRoot, "KartRider.pin");
        }

        private static void LoadPin(string pinPath)
        {
            var pin = new PINFile(pinPath);
            ProfileService.SettingConfig.ClientVersion = pin.Header.MinorVersion;
            ProfileService.SettingConfig.LocaleID = pin.Header.LocaleID;
            ProfileService.SettingConfig.nClientLoc = pin.Header.Unk2;
            Log.Info($"[Server] PIN: version={pin.Header.MinorVersion}, locale={pin.Header.LocaleID}, nClientLoc={pin.Header.Unk2}");
        }

        private static void PreallocateUserNumbers()
        {
            try
            {
                if (!Directory.Exists(FileName.ProfileDir))
                {
                    return;
                }
                int count = 0;
                foreach (string dir in Directory.GetDirectories(FileName.ProfileDir))
                {
                    string nickname = Path.GetFileName(dir);
                    if (!string.IsNullOrEmpty(nickname))
                    {
                        ClientManager.GetUserNO(nickname);
                        count++;
                    }
                }
                if (count > 0)
                {
                    Log.Info($"[Server] 已为 {count} 个历史昵称预分配 UserNO");
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[Server] 预分配 UserNO 失败: {ex.Message}");
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("KartRider Server (standalone)");
            Console.WriteLine("  --port <n>                 监听端口（默认 39311）");
            Console.WriteLine("  --data-dir <path>          含 Data 子目录的游戏数据根目录（或 Data 目录本身）");
            Console.WriteLine("  --pin <path>               KartRider.pin 路径（默认 exe 目录/数据目录）");
            Console.WriteLine("  --advertise-mode <mode>    local（默认）/ fixed / any");
            Console.WriteLine("  --advertise <ipv4>         fixed 模式公告地址（NAT/端口映射）");
            Console.WriteLine("  --relay-advertise <ipv4>   IPv6/TinyMapper relay 客户端公告地址（通常 127.0.0.1）");
            Console.WriteLine("  --disable-p2p / --enable-p2p");
            Console.WriteLine("  --single-port              只开放 TCP/UDP 主端口（聊天/好友不可用）");
            Console.WriteLine("  --multi-port               恢复 P2P(+1)/Msgr(+2) 端口");
            Console.WriteLine("  --admin-port <n>           管理接口端口（0=关闭，默认 39314）");
            Console.WriteLine("  --admin-token <token>      管理接口令牌（远程管理必填）");
            Console.WriteLine("  --admin-bind <ip>          管理接口绑定地址（默认 127.0.0.1；远程用 0.0.0.0）");
            Console.WriteLine("  --speed-patch              启用客户端速度补丁参数（服务端侧）");
            Console.WriteLine("  --validate                 只加载数据并报告频道/车辆数量，然后退出");
            Console.WriteLine("  --allow-empty-data         数据加载失败时仍启动（仅诊断/联调，不用于正式服）");
            Console.WriteLine("  --help");
        }

        private sealed class ServerOptions
        {
            public int? Port;
            public string DataDir;
            public string PinPath;
            public string AdvertiseMode;
            public string AdvertiseIP;
            public string RelayAdvertise;
            public bool? DisableP2P;
            public bool? SinglePort;
            public int? AdminPort;
            public string AdminToken;
            public string AdminBind;
            public bool SpeedPatch;
            public string GameDataDir;
            public bool ValidateOnly;
            public bool AllowEmptyData;
            public bool Help;

            public static ServerOptions Parse(string[] args)
            {
                var o = new ServerOptions();
                if (args == null)
                {
                    return o;
                }
                for (int i = 0; i < args.Length; i++)
                {
                    string key = args[i];
                    string value = null;
                    int eq = key.IndexOf('=');
                    if (eq > 0)
                    {
                        value = key.Substring(eq + 1);
                        key = key.Substring(0, eq);
                    }

                    string NextValue()
                    {
                        if (value != null) return value;
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        {
                            return args[++i];
                        }
                        return null;
                    }

                    switch (key.ToLowerInvariant())
                    {
                        case "--port":
                            if (int.TryParse(NextValue(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int port))
                                o.Port = port;
                            break;
                        case "--data-dir":
                            o.DataDir = NextValue();
                            o.GameDataDir = o.DataDir;
                            break;
                        case "--pin":
                            o.PinPath = NextValue();
                            break;
                        case "--advertise-mode":
                            o.AdvertiseMode = NextValue();
                            break;
                        case "--advertise":
                            o.AdvertiseIP = NextValue() ?? "";
                            break;
                        case "--relay-advertise":
                            o.RelayAdvertise = NextValue() ?? "";
                            break;
                        case "--disable-p2p":
                            o.DisableP2P = true;
                            break;
                        case "--enable-p2p":
                            o.DisableP2P = false;
                            break;
                        case "--single-port":
                            o.SinglePort = true;
                            break;
                        case "--multi-port":
                            o.SinglePort = false;
                            break;
                        case "--admin-port":
                            if (int.TryParse(NextValue(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int adminPort))
                                o.AdminPort = adminPort;
                            break;
                        case "--admin-token":
                            o.AdminToken = NextValue() ?? "";
                            break;
                        case "--admin-bind":
                            o.AdminBind = NextValue() ?? "";
                            break;
                        case "--speed-patch":
                            o.SpeedPatch = true;
                            break;
                        case "--validate":
                            o.ValidateOnly = true;
                            break;
                        case "--allow-empty-data":
                            o.AllowEmptyData = true;
                            break;
                        case "--help":
                        case "-h":
                        case "/?":
                            o.Help = true;
                            break;
                    }
                }
                return o;
            }
        }
    }
}
