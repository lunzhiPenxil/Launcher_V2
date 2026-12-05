using KartRider.IO.Packet;
using Microsoft.Win32;
using Profile;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using System.Linq;
using System.Xml.Linq;
using System.Globalization;
using System.Threading.Tasks;
using KartRider.Common.Data;
using KartRider.Common.Security;
using KartRider.Logging;

namespace KartRider
{
    internal static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool AllocConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public const int SW_HIDE = 0;
        public const int SW_SHOW = 5;
        public static bool isVisible = true;
        public static readonly IntPtr consoleHandle = GetConsoleWindow();

        public static Launcher LauncherDlg;
        public static Setting SettingDlg;
        public static bool SpeedPatch;
        public static bool PreventItem;

        /// <summary>
        /// 当前客户端是否连接“本机服务端”（回环或本机网卡地址）。
        /// 远程模式下不启动本地服务端，StartGame 也不等待本机 ClientManager 的连接事件。
        /// </summary>
        public static bool IsLocalServerMode;

        /// <summary>当前进程是否已经完成“服务端连接/更新/PIN 版本”初始化。</summary>
        internal static bool EnvironmentPrepared;
        internal static string EnvironmentGameDir = "";
        internal static string EnvironmentPinFile = "";
        internal static string EnvironmentSignature = "";

        public static Encoding targetEncoding = Encoding.UTF8;

        [STAThread]
        private static void Main(string[] args)
        {
            // 无界面自检：只构造启动器窗体，不进入消息循环（便于构建/CI 验证 GUI 资源）
            if (args != null && args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using var form = new Launcher();
                form.CreateControl();
                File.WriteAllText(Path.Combine(FileName.appDir, "Launcher.selftest.ok"), "ok");
                return;
            }

            // 分配控制台
            AllocConsole();

            // 保存原始输出流
            var originalOut = Console.Out;

            // 创建缓存编写器并替换控制台输出（stdout + stderr 都拦截）
            CachedConsoleWriter.cachedWriter = new CachedConsoleWriter(originalOut);
            Console.SetOut(CachedConsoleWriter.cachedWriter);
            Console.SetError(CachedConsoleWriter.cachedWriter);

            // 崩溃转储只保留最近若干行（有界，不再无限增长）
            CachedConsoleWriter.cachedWriter = new CachedConsoleWriter(originalOut);
            Console.SetOut(CachedConsoleWriter.cachedWriter);
            Console.SetError(CachedConsoleWriter.cachedWriter);

            Log.Init(Path.Combine(FileName.appDir, "Logs"), LogLevel.Info, packetTrace: false, announce: false);
            // --no-kartrules：本次运行不使用客户端词条规则（二分定位用）
            bool noKartRules = args != null && args.Any(a => string.Equals(a, "--no-kartrules", StringComparison.OrdinalIgnoreCase));

            // 初始化自适应编码
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            SetAdaptiveConsoleEncoding();

            // 自更新后由新实例启动：清理旧版本备份文件，随后继续正常主流程
            bool isUpdatedRestart = args != null && args.Length > 0 && string.Equals(args[0], "/updated", StringComparison.OrdinalIgnoreCase);
            if (isUpdatedRestart)
            {
                Update.CleanupOldVersion();
            }

            if (args != null && args.Length > 0 && !isUpdatedRestart)
            {
                RhoPacker.PackTool(args);
            }
            else
            {
                // 先建 Profile 数据目录并开启大小写敏感：否则昵称 abc / ABC 会共用一个目录互相覆盖
                FileName.EnsureProfileDir();
                ProfileService.LoadSettings();
                ApplyLogSettings();
                ClientItemRules.SetEnabled(!noKartRules);
                // 启动器自更新：私服/定制构建默认关闭，避免被上游 Launcher.exe 覆盖。
                // 需要时在 Settings.json 里设 "SelfUpdate": true。
                if (ProfileService.SettingConfig.SelfUpdate)
                {
                    // AutoUpdate 开启时静默更新，关闭时弹窗提示
                    // 在 UI 线程启动前阻塞等待，保持 [STAThread] 主线程不被 async 续体切走
                    Update.UpdateDataAsync(ProfileService.SettingConfig.AutoUpdate).GetAwaiter().GetResult();
                }
                else
                {
                    Log.Info("[Update] 启动器自更新已禁用（SelfUpdate=false）");
                }
                string TCGame = "HKEY_CURRENT_USER\\Software\\TCGame\\kart";
                string RootDirectory = (string)Registry.GetValue(TCGame, "gamepath", null);

                // 客户端设置里显式指定的游戏目录优先（便于客户端和启动器分目录安装）
                string configuredGameDir = ProfileService.SettingConfig.GameDir;
                if (!string.IsNullOrWhiteSpace(configuredGameDir)
                    && File.Exists(Path.Combine(configuredGameDir, "KartRider.pin"))
                    && File.Exists(Path.Combine(configuredGameDir, "KartRider.exe")))
                {
                    RootDirectory = Path.GetFullPath(configuredGameDir);
                }
                else if (File.Exists(FileName.pinFile) && File.Exists(FileName.KartRider))
                {
                    RootDirectory = FileName.appDir;
                }
                else if (!string.IsNullOrEmpty(RootDirectory) &&
                    File.Exists(Path.Combine(RootDirectory, @"KartRider.pin")) &&
                    File.Exists(Path.Combine(RootDirectory, @"KartRider.exe")) &&
                    File.Exists(Path.Combine(RootDirectory, @"Patcher.ex0")))
                {
                    RootDirectory = Path.GetFullPath(RootDirectory);
                }
                else
                {
                    // 没有游戏目录也先打开 GUI：用户可以在界面里选择游戏目录，
                    // 点“启动游戏”时再做服务端/更新/PIN 初始化。
                    Log.Warn("[Client] 未找到游戏目录，启动器以参数配置模式打开");
                    RootDirectory = "";
                }

                Load_Data();
                global::KartRider.Packet.BuiltInPacketRegistry.RegisterAll();

                string KartRider = "";
                string pinFile = "";
                string pinFileBak = "";
                if (!string.IsNullOrEmpty(RootDirectory))
                {
                    if (!File.Exists(Path.Combine(RootDirectory, @"Patcher.exe")) && File.Exists(Path.Combine(RootDirectory, @"Patcher.ex0")))
                    {
                        File.Copy(Path.Combine(RootDirectory, @"Patcher.ex0"), Path.Combine(RootDirectory, @"Patcher.exe"));
                    }
                    KartRider = Path.GetFullPath(Path.Combine(RootDirectory, @"KartRider.exe"));
                    pinFile = Path.GetFullPath(Path.Combine(RootDirectory, @"KartRider.pin"));
                    pinFileBak = Path.GetFullPath(Path.Combine(RootDirectory, @"KartRider-bak.pin"));
                    if (File.Exists(pinFileBak))
                    {
                        File.Delete(pinFile);
                        File.Move(pinFileBak, pinFile);
                    }

                    try
                    {
                        PrepareClientEnvironment(RootDirectory, pinFile);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("[Client] 启动前初始化失败（可在 GUI 中修改参数后重试）", ex);
                    }
                }

                if (!ProfileService.SettingConfig.Console)
                {
                    ShowWindow(consoleHandle, SW_HIDE);
                    isVisible = false;
                }

                if (ProfileService.SettingConfig.EnableMod)
                {
                    // 初始化ModManager
                    ModManager.Initialize(FileName.appDir);
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Launcher StartLauncher = new Launcher();
                Program.LauncherDlg = StartLauncher;
                Program.LauncherDlg.kartRiderDirectory = RootDirectory;
                Launcher.KartRider = KartRider;
                Launcher.pinFile = pinFile;
                Launcher.pinFileBak = pinFileBak;
                Application.Run(StartLauncher);
            }
        }

        /// <summary>
        /// 客户端启动前的环境初始化：确认服务端可达/启动本机 Server.exe、读取首消息做更新、
        /// 读取 PIN 版本。可重复调用；参数没变化时直接复用上一次结果。
        /// </summary>
        internal static bool PrepareClientEnvironment(string rootDirectory, string pinFile)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory)
                || string.IsNullOrWhiteSpace(pinFile)
                || !File.Exists(Path.Combine(rootDirectory, "KartRider.exe"))
                || !File.Exists(pinFile))
            {
                Log.Warn($"[Client] 游戏目录/PIN 无效: {rootDirectory} / {pinFile}");
                return false;
            }

            if (string.IsNullOrEmpty(ProfileService.SettingConfig.GameDir))
            {
                // 把自动探测到的游戏目录持久化，避免主界面保存时签名变化导致重复初始化
                ProfileService.SettingConfig.GameDir = Path.GetFullPath(rootDirectory);
                ProfileService.SaveSettings();
            }

            string signature = BuildEnvironmentSignature();
            if (EnvironmentPrepared
                && string.Equals(EnvironmentSignature, signature, StringComparison.Ordinal)
                && string.Equals(EnvironmentGameDir, rootDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            try
            {
                string serverIP = ProfileService.SettingConfig.ServerIP;
                bool isIPv6 = LanIpGetter.IsIPv6(serverIP);
                Program.IsLocalServerMode = !isIPv6 && IsLocalServerTarget(serverIP);
                FillRouterIpList();

                if (isIPv6)
                {
                    // IPv6 远程服务器模式：仅启动端口转发（客户端 → IPv6 服务器）
                    TinyMapper.ClientStart();
                }
                else
                {
                    // 切回 IPv4 时停掉可能残留的 IPv6 转发
                    TinyMapper.Stop();
                    if (Program.IsLocalServerMode)
                    {
                        EnsureLocalServerRunningAsync(rootDirectory, pinFile).GetAwaiter().GetResult();
                        if (!IsTcpPortOpenAsync(ProfileService.SettingConfig.ServerPort, 400).GetAwaiter().GetResult())
                        {
                            Log.Error($"[Client] 本机服务端未就绪（端口 {ProfileService.SettingConfig.ServerPort}）");
                            return false;
                        }
                    }
                    else
                    {
                        Log.Info($"[Client] 远程服务器模式: {serverIP}:{ProfileService.SettingConfig.ServerPort}，不启动本地服务端");
                    }
                }

                PatchManager.StartUpdateAsync(rootDirectory).GetAwaiter().GetResult();

                PINFile val = new PINFile(pinFile);
                ProfileService.SettingConfig.ClientVersion = val.Header.MinorVersion;
                ProfileService.SettingConfig.LocaleID = val.Header.LocaleID;
                ProfileService.SettingConfig.nClientLoc = val.Header.Unk2;
                ProfileService.SaveSettings();

                EnvironmentPrepared = true;
                EnvironmentGameDir = rootDirectory;
                EnvironmentPinFile = pinFile;
                EnvironmentSignature = BuildEnvironmentSignature();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("[Client] 初始化服务端/更新/PIN 失败", ex);
                return false;
            }
        }

        internal static string BuildEnvironmentSignature()
        {
            var s = ProfileService.SettingConfig;
            return $"{s.ServerIP}|{s.ServerPort}|{s.GameDir}|{s.ServerExePath}|{s.AutoStartServer}|{s.DisableP2P}|{s.AdvertiseMode}|{s.AdvertiseIP}|{s.RelayAdvertise}";
        }

        /// <summary>是否把 ServerIP 视为“本机服务端”（回环或本机任一网卡地址，包括虚拟网卡）。</summary>
        private static bool IsLocalServerTarget(string serverIP)
        {
            if (string.IsNullOrWhiteSpace(serverIP))
            {
                return true; // 默认 127.0.0.1
            }
            if (string.Equals(serverIP, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (!IPAddress.TryParse(serverIP, out IPAddress address))
            {
                return false;
            }
            if (IPAddress.IsLoopback(address))
            {
                return true;
            }
            if (address.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            try
            {
                return LanIpGetter.GetAllLocalLanIps().Contains(serverIP);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 客户端不再启动 RouterListener，但 PatchManager 仍用 RouterIPList 判断
        /// “是否本机服务端模式”（决定是否 RhoDump）。这里只填充地址列表，不监听端口。
        /// </summary>
        private static void FillRouterIpList()
        {
            try
            {
                var ips = LanIpGetter.GetAllLocalLanIps();
                ips.Add("127.0.0.1");
                RouterListener.RouterIPList = ips;
            }
            catch (Exception ex)
            {
                Log.Debug($"[Client] 填充本机 IP 列表失败: {ex.Message}");
            }
        }

        private const int ServerWaitTimeoutMs = 60000;

        /// <summary>本机服务端模式：确保 Server.exe 已在监听。</summary>
        private static async Task EnsureLocalServerRunningAsync(string kartRiderDirectory, string pinFile)
        {
            int port = ProfileService.SettingConfig.ServerPort;
            if (await IsTcpPortOpenAsync(port, 400))
            {
                Log.Info($"[Client] 本机服务端已在运行（端口 {port}）");
                return;
            }

            if (!ProfileService.SettingConfig.AutoStartServer)
            {
                Log.Warn($"[Client] 本机服务端未运行，且 AutoStartServer=false；请先启动 Server.exe");
                return;
            }

            string serverExe = ResolveServerExePath();
            if (!File.Exists(serverExe))
            {
                Log.Warn($"[Client] 找不到服务端程序: {serverExe}");
                MessageBox.Show(
                    $"找不到服务端程序：\n{serverExe}\n\n请把 Server.exe 放到启动器目录，或在设置中指定 ServerExePath。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Log.Info($"[Client] 正在启动本机服务端: {serverExe}");
                var startInfo = new ProcessStartInfo(serverExe)
                {
                    WorkingDirectory = Path.GetDirectoryName(serverExe) ?? FileName.appDir,
                    UseShellExecute = true
                };

                // 启动器可能不在游戏目录内，显式把游戏目录/PIN 传给服务端。
                // 用 Arguments 字符串而不是 ArgumentList：UseShellExecute=true 时兼容性最好。
                var args = new StringBuilder();
                void AddArg(string value)
                {
                    if (args.Length > 0) args.Append(' ');
                    args.Append(value);
                }

                AddArg("--port");
                AddArg(port.ToString());
                AddArg("--data-dir");
                AddArg($"\"{Path.GetFullPath(kartRiderDirectory)}\"");
                AddArg("--pin");
                AddArg($"\"{Path.GetFullPath(pinFile)}\"");

                var setting = ProfileService.SettingConfig;
                if (!string.IsNullOrEmpty(setting.AdvertiseMode))
                {
                    AddArg("--advertise-mode");
                    AddArg($"\"{setting.AdvertiseMode}\"");
                }
                if (!string.IsNullOrEmpty(setting.AdvertiseIP))
                {
                    AddArg("--advertise");
                    AddArg(setting.AdvertiseIP);
                }
                if (!string.IsNullOrEmpty(setting.RelayAdvertise))
                {
                    AddArg("--relay-advertise");
                    AddArg(setting.RelayAdvertise);
                }
                // 显式覆盖服务端 Settings.json 里的值，保证设置页的勾选立即生效
                AddArg(setting.DisableP2P ? "--disable-p2p" : "--enable-p2p");
                AddArg(setting.SinglePort ? "--single-port" : "--multi-port");
                startInfo.Arguments = args.ToString();

                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                Log.Error($"[Client] 启动本机服务端失败: {ex.Message}", ex);
                MessageBox.Show($"启动服务端失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            for (int elapsed = 0; elapsed < ServerWaitTimeoutMs; elapsed += 250)
            {
                await Task.Delay(250);
                if (await IsTcpPortOpenAsync(port, 250))
                {
                    Log.Info($"[Client] 服务端已就绪（端口 {port}）");
                    return;
                }
            }

            Log.Warn($"[Client] 等待服务端端口 {port} 超时（{ServerWaitTimeoutMs / 1000} 秒）");
            MessageBox.Show(
                $"服务端启动超时（端口 {port}）。\n请查看服务端控制台/Logs 目录中的错误信息。",
                "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string ResolveServerExePath()
        {
            string configured = ProfileService.SettingConfig.ServerExePath;
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return Path.IsPathRooted(configured)
                    ? configured
                    : Path.GetFullPath(Path.Combine(FileName.appDir, configured));
            }
            return Path.Combine(FileName.appDir, "Server.exe");
        }

        private static async Task<bool> IsTcpPortOpenAsync(int port, int timeoutMs)
        {
            try
            {
                using var client = new TcpClient();
                using var cts = new CancellationTokenSource(timeoutMs);
                await client.ConnectAsync(IPAddress.Loopback, port, cts.Token);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void SetAdaptiveConsoleEncoding()
        {
            try
            {
                // 1. 检测操作系统类型
                bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

                // 2. 优先尝试 UTF-8（跨平台通用）
                targetEncoding = Encoding.UTF8;

                // 3. Windows 中文环境特殊处理（部分终端默认 GBK）
                if (isWindows)
                {
                    try
                    {
                        // 注册表路径
                        string codePageRegPath = "HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Control\\Nls\\CodePage";

                        // 读取 OEMCP 值（返回 object 类型，需判断是否为 null）
                        object oemcpObj = Registry.GetValue(codePageRegPath, "OEMCP", null);

                        // 正确判断：是否读取到有效值，且能转换为 int
                        if (oemcpObj != null && int.TryParse(oemcpObj.ToString(), out int oemcp))
                        {
                            try
                            {
                                // 获取对应编码
                                targetEncoding = Encoding.GetEncoding(oemcp);
                            }
                            catch (ArgumentException)
                            {
                                // 编码不支持时回退到 UTF-8
                                targetEncoding = Encoding.UTF8;
                            }
                        }
                        else
                        {
                            // 未读取到 OEMCP 值
                            targetEncoding = Encoding.UTF8;
                        }
                    }
                    catch (Exception ex)
                    {
                        // 捕获注册表读取异常（如权限不足）
                        targetEncoding = Encoding.UTF8;
                    }
                }
                // 4. 应用编码设置（输出/输入保持一致）
                Console.OutputEncoding = targetEncoding;
                Console.InputEncoding = targetEncoding;

                // 5. 验证编码是否生效（可选）
                Log.Info($"已适配编码: {targetEncoding.EncodingName}");
            }
            catch (Exception ex)
            {
                // 异常时使用系统默认编码作为最后保障
                Log.Info($"编码设置失败，使用默认编码: {ex.Message}");
            }
        }

        public static void Load_Data()
        {
            try
            {
                // ModelMax.xml 每次启动都按内置数据补齐：只追加程序内新增、本地缺失的条目，
                // 本地已有的条目（含程序内已删除的）原样保留，不覆盖、不删除。
                ModelMax.SyncLocalFile(FileName.ModelMax_LoadFile);
            }
            catch (Exception ex)
            {
                Log.Error("加载数据失败", ex);
            }
        }

        /// <summary>
        /// 把设置里的日志级别/包跟踪应用到日志器（设置变更后可再次调用）。
        /// </summary>
        public static void ApplyLogSettings()
        {
            Profile.Setting setting = ProfileService.SettingConfig ?? new Profile.Setting();
            LogLevel level = LogLevel.Info;
            if (!string.IsNullOrEmpty(setting.LogLevel))
            {
                Enum.TryParse(setting.LogLevel, true, out level);
            }
            Log.MinLevel = level;
            Log.SetEnabled(setting.LogEnabled);
            // 控制台窗口是否显示只由 Setting.Console 决定，与日志开关无关
            Log.Init(Path.Combine(FileName.appDir, "Logs"), level, setting.PacketTrace, console: true, announce: setting.LogEnabled);
            if (setting.LogEnabled)
            {
                Log.ConfigurePacketTrace(setting.PacketTrace, setting.PacketTraceFilter, setting.PacketTraceSample,
                                         setting.PacketTraceConsole, setting.PacketRing, 500, setting.PacketTraceShowUdp);
            }
        }
    }
}