using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Profile;
using KartRider.Logging;

namespace KartRider
{
    public partial class Launcher : Form
    {
        public string kartRiderDirectory;
        public static string KartRider;
        public static string pinFile;
        public static string pinFileBak;

        public Launcher()
        {
            RestorePinFile();
            this.InitializeComponent();
        }

        /// <summary>
        /// 恢复备份的 PIN 文件
        /// </summary>
        /// <returns>是否恢复成功</returns>
        private bool RestorePinFile()
        {
            if (string.IsNullOrEmpty(pinFileBak) || string.IsNullOrEmpty(pinFile))
                return false;

            if (!File.Exists(pinFileBak))
            {
                Log.Info($"[PIN] 备份文件不存在，无法恢复");
                return false;
            }

            try
            {
                if (File.Exists(pinFile))
                    File.Delete(pinFile);
                File.Move(pinFileBak, pinFile);
                return true;
            }
            catch (Exception ex)
            {
                Log.Info($"[PIN] 恢复 PIN 文件失败: {ex.Message}");
                return false;
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettingsFromUi(false);
            RestorePinFile();
        }

        /// <summary>打开同目录的 ServerManager.exe（服务端图形管理器）。</summary>
        private void ServerManager_Button_Click(object sender, EventArgs e)
        {
            string path = Path.Combine(FileName.appDir, "ServerManager.exe");
            if (!File.Exists(path))
            {
                MessageBox.Show(
                    $"找不到服务端管理器：\n{path}\n\n请把 ServerManager.exe 放到启动器同目录。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(path)
                {
                    WorkingDirectory = FileName.appDir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Log.Error($"[Launcher] 打开服务端管理器失败: {ex.Message}", ex);
                MessageBox.Show($"打开服务端管理器失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>复制本机所有可用 IPv4（含 UU Lanplay/N2N 虚拟网卡）。</summary>
        private void CopyIp_Button_Click(object sender, EventArgs e)
        {
            var interfaces = LanIpGetter.GetAllLocalLanInterfaces();
            if (interfaces.Count == 0)
            {
                MessageBox.Show("未找到可用 IPv4。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string text = string.Join(Environment.NewLine, interfaces.Select(x => $"{x.Address} ({x.Name})"));
            try
            {
                Clipboard.SetText(text);
                MessageBox.Show(
                    "已复制本机 IPv4（含虚拟网卡）：\n" + text +
                    "\n\n虚拟局域网联机时，把服务端的虚拟网卡地址发给队友。",
                    "本机 IP", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"复制失败：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnLoad(object sender, EventArgs e)
        {
            LoadSettingsToUi();
            ClientVersion.Text = ProfileService.SettingConfig.ClientVersion.ToString();
            Log.Info($"ClientVersion: {ClientVersion.Text}");
            Log.Info($"程序编译时间: {CompileTime.Time}");
            VersionLabel.Text = CompileTime.Time;
            Log.Info($"Process: {KartRider}");
            try
            {
                if (Directory.Exists(FileName.ProfileDir))
                {
                    foreach (string userPath in Directory.GetDirectories(FileName.ProfileDir))
                    {
                        ClientManager.GetUserNO(Path.GetFileName(userPath));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[Launcher] 枚举本地档案失败: {ex.Message}");
            }
        }

        private void LoadSettingsToUi()
        {
            var setting = ProfileService.SettingConfig;
            PlayerNameBox.Text = setting.Name;
            ServerIPBox.Text = setting.ServerIP;
            ServerPortBox.Text = setting.ServerPort.ToString();
            GameDirBox.Text = string.IsNullOrEmpty(setting.GameDir) ? kartRiderDirectory : setting.GameDir;
            ServerExeBox.Text = setting.ServerExePath;
            AutoStartServerBox.Checked = setting.AutoStartServer;
            DisableP2PBox.Checked = setting.DisableP2P;
        }

        private bool SaveSettingsFromUi(bool showErrors)
        {
            string name = PlayerNameBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                if (showErrors) MessageBox.Show("昵称不能为空。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            string ip = ServerIPBox.Text.Trim();
            if (string.IsNullOrEmpty(ip)) ip = "127.0.0.1";
            if (!ushort.TryParse(ServerPortBox.Text.Trim(), out ushort port) || port == 0)
            {
                if (showErrors) MessageBox.Show("端口必须是 1..65535 的数字。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            string gameDir = GameDirBox.Text.Trim();
            if (string.IsNullOrEmpty(gameDir) && !string.IsNullOrEmpty(kartRiderDirectory))
            {
                gameDir = kartRiderDirectory;
            }

            var setting = ProfileService.SettingConfig;
            setting.Name = name;
            setting.ServerIP = ip;
            setting.ServerPort = port;
            setting.GameDir = gameDir;
            setting.ServerExePath = ServerExeBox.Text.Trim();
            setting.AutoStartServer = AutoStartServerBox.Checked;
            setting.DisableP2P = DisableP2PBox.Checked;
            ProfileService.SaveSettings();
            return true;
        }

        private string ResolveGameDir()
        {
            string dir = GameDirBox.Text.Trim();
            if (string.IsNullOrEmpty(dir))
            {
                dir = kartRiderDirectory;
            }
            return string.IsNullOrEmpty(dir) ? "" : Path.GetFullPath(dir);
        }

        private void Start_Button_Click(object sender, EventArgs e)
        {
            if (!SaveSettingsFromUi(true))
            {
                return;
            }

            string gameDir = ResolveGameDir();
            if (string.IsNullOrEmpty(gameDir)
                || !File.Exists(Path.Combine(gameDir, "KartRider.exe"))
                || !File.Exists(Path.Combine(gameDir, "KartRider.pin")))
            {
                MessageBox.Show(
                    "请先在“游戏目录”中选择包含 KartRider.exe 和 KartRider.pin 的客户端目录。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            kartRiderDirectory = gameDir;
            Launcher.KartRider = Path.Combine(gameDir, "KartRider.exe");
            Launcher.pinFile = Path.Combine(gameDir, "KartRider.pin");
            Launcher.pinFileBak = Path.Combine(gameDir, "KartRider-bak.pin");

            var thread = new Thread(() =>
            {
                try
                {
                    if (!Program.PrepareClientEnvironment(kartRiderDirectory, Launcher.pinFile))
                    {
                        MessageBox.Show(
                            "初始化服务端/更新/PIN 失败，请检查服务器地址、服务端是否已启动、游戏目录是否正确。",
                            "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            ClientVersion.Text = ProfileService.SettingConfig.ClientVersion.ToString();
                        }));
                    }
                    catch
                    {
                    }
                    LaunchGame();
                }
                catch (Exception ex)
                {
                    Log.Error($"启动游戏失败: {ex.Message}", ex);
                    MessageBox.Show($"启动游戏失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            })
            {
                IsBackground = true,
                Name = "GameLauncherThread"
            };
            thread.Start();
        }

        private void Save_Button_Click(object sender, EventArgs e)
        {
            if (SaveSettingsFromUi(true))
            {
                MessageBox.Show("设置已保存。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void GameDirBrowse_Click(object sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择跑跑卡丁车客户端目录（含 KartRider.exe、KartRider.pin、Data）",
                SelectedPath = Directory.Exists(GameDirBox.Text) ? GameDirBox.Text : FileName.appDir
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                GameDirBox.Text = dialog.SelectedPath;
                string serverExe = Path.Combine(dialog.SelectedPath, "Server.exe");
                if (string.IsNullOrWhiteSpace(ServerExeBox.Text) && File.Exists(serverExe))
                {
                    ServerExeBox.Text = serverExe;
                }
            }
        }

        private void ServerExeBrowse_Click(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "Server.exe|Server.exe|可执行文件|*.exe|所有文件|*.*",
                CheckFileExists = true
            };
            if (!string.IsNullOrWhiteSpace(ServerExeBox.Text))
            {
                string dir = Path.GetDirectoryName(ServerExeBox.Text);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    dialog.InitialDirectory = dir;
                }
            }
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                ServerExeBox.Text = dialog.FileName;
            }
        }

        /// <summary>
        /// 启动游戏的核心逻辑
        /// </summary>
        private void LaunchGame()
        {
            if (string.IsNullOrEmpty(pinFile))
            {
                Log.Info($"[PIN] 文件不存在，无法启动游戏");
                return;
            }

            var Game = new StartGame();
            Game.Start(kartRiderDirectory, pinFile, pinFileBak);
        }

        private void Setting_Button_Click(object sender, EventArgs e)
        {
            Program.SettingDlg = new Setting();
            Program.SettingDlg.ShowDialog();
            LoadSettingsToUi();
            ClientVersion.Text = ProfileService.SettingConfig.ClientVersion.ToString();
        }

        private void GitHub_Click(object sender, EventArgs e)
        {
            string url = "https://yanygm.github.io/Launcher_V2/";
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Info($"错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 标签点击事件处理器（同步包装）
        /// </summary>
        private async void label_Client_Click(object sender, EventArgs e)
        {
            try
            {
                await label_Client_ClickAsync(sender, e);
            }
            catch (Exception ex)
            {
                Log.Info($"检查更新时出错: {ex.Message}");
                MessageBox.Show($"检查更新失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 异步执行检查更新逻辑
        /// </summary>
        private async Task label_Client_ClickAsync(object sender, EventArgs e)
        {
            var data = await global::KartRider.Update.GetUpdateAsync();
            if (data == null)
            {
                MessageBox.Show("获取游戏版本失败！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // 弹出“是否”确认框
            DialogResult result = MessageBox.Show(
                $"当前版本为：P{ClientVersion.Text}\n最新版本为：{data.version}\n是否需要更新？",
                "确认操作",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            // 根据用户选择执行对应逻辑
            if (result == DialogResult.Yes)
            {
                RestorePinFile();
                LauncherSystem.CheckGame(kartRiderDirectory);
            }
        }

        private void button_ToggleTerminal_Click(object sender, EventArgs e)
        {
            Program.isVisible = !Program.isVisible;
            // consoleHandle 在 AllocConsole 之前是 0，取不到时现取一次，避免按钮"点了没反应"
            IntPtr handle = Program.consoleHandle != IntPtr.Zero ? Program.consoleHandle : Program.GetConsoleWindow();
            if (handle != IntPtr.Zero)
            {
                Program.ShowWindow(handle, Program.isVisible ? Program.SW_SHOW : Program.SW_HIDE);
            }
            ProfileService.SettingConfig.Console = Program.isVisible;
            ProfileService.SaveSettings();
        }

        private void ConsoleLogger_Click(object sender, EventArgs e)
        {
            CachedConsoleWriter.SaveToFile();
            CachedConsoleWriter.cachedWriter.ClearCache();
        }
    }
}