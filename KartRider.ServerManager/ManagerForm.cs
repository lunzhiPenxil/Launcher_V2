using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KartRider.ServerManager
{
    /// <summary>
    /// 无 GUI 服务端的图形管理器：
    ///   - 选择 Server.exe / 数据目录 / PIN / 端口 / 公告策略；
    ///   - 启动、停止（优先通过管理接口优雅停止）、数据校验；
    ///   - 显示服务端日志、在线人数/房间数、本机 IPv4（含 UU/N2N 虚拟网卡）；
    ///   - 打开本机管理后台、复制防火墙命令。
    ///
    /// 管理器只通过命令行和管理接口操作服务端，不引用服务端程序集。
    /// </summary>
    internal sealed class ManagerForm : Form
    {
        private ManagerConfig _config = new();

        private readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false })
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

        private readonly Timer _statusTimer = new() { Interval = 2000 };

        private TextBox _serverExeBox;
        private TextBox _dataDirBox;
        private TextBox _pinBox;
        private TextBox _portBox;
        private TextBox _adminPortBox;
        private TextBox _adminTokenBox;
        private TextBox _advertiseIpBox;
        private TextBox _relayAdvertiseBox;
        private TextBox _firewallRemoteIpBox;
        private ComboBox _advertiseModeBox;
        private ComboBox _ipListBox;
        private CheckBox _disableP2PBox;
        private CheckBox _singlePortBox;
        private CheckBox _remoteAdminBox;
        private Button _startButton;
        private Button _stopButton;
        private Button _validateButton;
        private Button _openAdminButton;
        private Button _copyIpButton;
        private Button _firewallButton;
        private Label _statusLabel;
        private TextBox _logBox;
        private Process _server;
        private int _logLines;

        private static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "ServerManager.json");

        public ManagerForm()
        {
            Text = "KartRider 服务端管理器";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(840, 620);
            Size = new Size(980, 740);
            Font = new Font("Microsoft YaHei UI", 9F);

            BuildUi();
            LoadConfig();
            RefreshIpList();
            UpdateUi();

            _statusTimer.Tick += StatusTimer_Tick;
            _statusTimer.Start();
            FormClosing += OnFormClosing;
        }

        #region UI

        private void BuildUi()
        {
            var settings = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 10,
                Padding = new Padding(8, 8, 8, 2),
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < settings.RowCount; i++)
            {
                settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            _serverExeBox = MakeText();
            _dataDirBox = MakeText();
            _pinBox = MakeText();
            _portBox = MakeText();
            _adminPortBox = MakeText();
            _adminTokenBox = MakeText();
            _advertiseIpBox = MakeText();
            _relayAdvertiseBox = MakeText();
            _firewallRemoteIpBox = MakeText();
            _advertiseModeBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 5, 3, 4) };
            _advertiseModeBox.Items.AddRange(new object[] { "local", "fixed", "any" });
            _disableP2PBox = new CheckBox { Text = "强制 UDP 中继（推荐）", AutoSize = true, Margin = new Padding(3, 8, 3, 4) };

            settings.Controls.Add(MakeLabel("Server.exe"), 0, 0);
            settings.Controls.Add(_serverExeBox, 1, 0);
            settings.Controls.Add(MakeButton("浏览...", (s, e) => BrowseFile(_serverExeBox, "可执行文件|Server.exe;*.exe|所有文件|*.*")), 2, 0);

            settings.Controls.Add(MakeLabel("数据目录"), 0, 1);
            settings.Controls.Add(_dataDirBox, 1, 1);
            settings.Controls.Add(MakeButton("浏览...", (s, e) => BrowseDataDir()), 2, 1);

            settings.Controls.Add(MakeLabel("KartRider.pin"), 0, 2);
            settings.Controls.Add(_pinBox, 1, 2);
            settings.Controls.Add(MakeButton("浏览...", (s, e) => BrowseFile(_pinBox, "PIN 文件|KartRider.pin;*.pin|所有文件|*.*")), 2, 2);

            settings.Controls.Add(MakeLabel("游戏端口"), 0, 3);
            settings.Controls.Add(_portBox, 1, 3);
            settings.Controls.Add(MakeLabel("管理端口"), 2, 3);
            settings.Controls.Add(_adminPortBox, 3, 3);

            settings.Controls.Add(MakeLabel("AdminToken"), 0, 4);
            settings.Controls.Add(_adminTokenBox, 1, 4);
            settings.Controls.Add(MakeLabel("公告模式"), 2, 4);
            settings.Controls.Add(_advertiseModeBox, 3, 4);

            settings.Controls.Add(MakeLabel("公告 IP（fixed）"), 0, 5);
            settings.Controls.Add(_advertiseIpBox, 1, 5);
            settings.Controls.Add(MakeLabel("RelayAdvertise"), 2, 5);
            settings.Controls.Add(_relayAdvertiseBox, 3, 5);

            settings.Controls.Add(MakeLabel("防火墙来源网段"), 0, 6);
            settings.Controls.Add(_firewallRemoteIpBox, 1, 6);
            settings.Controls.Add(MakeLabel("P2P"), 2, 6);
            settings.Controls.Add(_disableP2PBox, 3, 6);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 8, 0, 0)
            };
            _singlePortBox = new CheckBox
            {
                Text = "单端口模式（仅 TCP/UDP 主端口；聊天/好友不可用）",
                AutoSize = true,
                Margin = new Padding(6, 6, 12, 3)
            };
            buttons.Controls.Add(_singlePortBox);
            _remoteAdminBox = new CheckBox
            {
                Text = "允许远程管理（需 Token）",
                AutoSize = true,
                Margin = new Padding(6, 6, 12, 3)
            };
            buttons.Controls.Add(_remoteAdminBox);
            _startButton = MakeButton("启动服务端", (s, e) => StartServer());
            _stopButton = MakeButton("停止服务端", (s, e) => StopServer());
            _validateButton = MakeButton("数据校验", (s, e) => _ = ValidateServerAsync());
            _openAdminButton = MakeButton("打开管理后台", (s, e) => OpenAdmin());
            _copyIpButton = MakeButton("复制本机 IP", (s, e) => CopySelectedIp());
            _firewallButton = MakeButton("复制防火墙命令", (s, e) => CopyFirewallCommand());
            var restartButton = MakeButton("重启服务端", (s, e) => { StopServer(); StartServer(); });
            var openDataButton = MakeButton("打开数据目录", (s, e) => OpenDirectory(GetDataDir()));
            var openLogsButton = MakeButton("打开日志目录", (s, e) => OpenDirectory(Path.Combine(GetServerDir(), "Logs")));
            var openProfileButton = MakeButton("打开存档目录", (s, e) => OpenDirectory(Path.Combine(GetServerDir(), "Profile")));
            var downloadGameButton = MakeButton("下载游戏数据", (s, e) =>
                OpenUrl("https://github.com/brownsugar/popkart-client-archive/releases"));
            buttons.Controls.Add(_startButton);
            buttons.Controls.Add(_stopButton);
            buttons.Controls.Add(restartButton);
            buttons.Controls.Add(_validateButton);
            buttons.Controls.Add(_openAdminButton);
            buttons.Controls.Add(_copyIpButton);
            buttons.Controls.Add(_firewallButton);
            buttons.Controls.Add(openDataButton);
            buttons.Controls.Add(openLogsButton);
            buttons.Controls.Add(openProfileButton);
            buttons.Controls.Add(downloadGameButton);
            settings.Controls.Add(buttons, 0, 7);
            settings.SetColumnSpan(buttons, 4);

            _statusLabel = new Label
            {
                Text = "未运行",
                AutoSize = true,
                ForeColor = Color.DarkRed,
                Margin = new Padding(6, 8, 3, 4)
            };
            settings.Controls.Add(_statusLabel, 0, 8);
            settings.SetColumnSpan(_statusLabel, 4);

            var ipPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 4, 0, 4)
            };
            ipPanel.Controls.Add(MakeLabel("本机 IPv4（含虚拟网卡）"));
            _ipListBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360, Margin = new Padding(3, 4, 3, 4) };
            ipPanel.Controls.Add(_ipListBox);
            ipPanel.Controls.Add(MakeButton("刷新", (s, e) => RefreshIpList()));
            settings.Controls.Add(ipPanel, 0, 9);
            settings.SetColumnSpan(ipPanel, 4);

            _logBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BackColor = Color.FromArgb(24, 24, 24),
                ForeColor = Color.Gainsboro,
                Font = new Font("Consolas", 9F),
                Margin = new Padding(8, 2, 8, 8)
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(settings, 0, 0);
            root.Controls.Add(_logBox, 0, 1);
            Controls.Add(root);
        }

        private static Label MakeLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(6, 8, 4, 4)
            };
        }

        private static TextBox MakeText()
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 5, 3, 4)
            };
        }

        private static Button MakeButton(string text, EventHandler onClick)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(3, 3, 3, 3)
            };
            button.Click += onClick;
            return button;
        }

        private void BrowseDataDir()
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择包含 Data 目录和 KartRider.pin 的游戏目录",
                SelectedPath = Directory.Exists(_dataDirBox.Text) ? _dataDirBox.Text : AppContext.BaseDirectory
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            _dataDirBox.Text = dialog.SelectedPath;
            if (string.IsNullOrWhiteSpace(_pinBox.Text))
            {
                string candidate = Path.Combine(dialog.SelectedPath, "KartRider.pin");
                if (File.Exists(candidate))
                {
                    _pinBox.Text = candidate;
                }
            }
        }

        private void BrowseFile(TextBox target, string filter)
        {
            using var dialog = new OpenFileDialog
            {
                Filter = filter,
                CheckFileExists = true
            };
            string current = target.Text?.Trim();
            if (!string.IsNullOrEmpty(current))
            {
                string dir = Path.GetDirectoryName(current);
                if (Directory.Exists(dir))
                {
                    dialog.InitialDirectory = dir;
                }
            }
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                target.Text = dialog.FileName;
            }
        }

        #endregion

        #region 配置

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    _config = JsonSerializer.Deserialize<ManagerConfig>(File.ReadAllText(ConfigPath)) ?? new ManagerConfig();
                }
            }
            catch
            {
                _config = new ManagerConfig();
            }

            if (string.IsNullOrWhiteSpace(_config.ServerExe))
            {
                _config.ServerExe = Path.Combine(AppContext.BaseDirectory, "Server.exe");
            }
            _serverExeBox.Text = _config.ServerExe;
            _dataDirBox.Text = _config.DataDir;
            _pinBox.Text = _config.PinPath;
            _portBox.Text = _config.Port.ToString();
            _adminPortBox.Text = _config.AdminPort.ToString();
            _adminTokenBox.Text = _config.AdminToken;
            _advertiseIpBox.Text = _config.AdvertiseIP;
            _relayAdvertiseBox.Text = _config.RelayAdvertise;
            _firewallRemoteIpBox.Text = _config.FirewallRemoteIP;
            _advertiseModeBox.SelectedItem = _config.AdvertiseMode;
            if (_advertiseModeBox.SelectedIndex < 0)
            {
                _advertiseModeBox.SelectedItem = "local";
            }
            _disableP2PBox.Checked = _config.DisableP2P;
            _singlePortBox.Checked = _config.SinglePort;
            _remoteAdminBox.Checked = _config.RemoteAdmin;
        }

        private void CollectConfig()
        {
            _config.ServerExe = _serverExeBox.Text.Trim();
            _config.DataDir = _dataDirBox.Text.Trim();
            _config.PinPath = _pinBox.Text.Trim();
            if (int.TryParse(_portBox.Text.Trim(), out int port))
            {
                _config.Port = port;
            }
            if (int.TryParse(_adminPortBox.Text.Trim(), out int adminPort))
            {
                _config.AdminPort = adminPort;
            }
            _config.AdminToken = _adminTokenBox.Text;
            _config.AdvertiseMode = _advertiseModeBox.SelectedItem?.ToString() ?? "local";
            _config.AdvertiseIP = _advertiseIpBox.Text.Trim();
            _config.RelayAdvertise = _relayAdvertiseBox.Text.Trim();
            _config.DisableP2P = _disableP2PBox.Checked;
            _config.SinglePort = _singlePortBox.Checked;
            _config.RemoteAdmin = _remoteAdminBox.Checked;
            _config.FirewallRemoteIP = _firewallRemoteIpBox.Text.Trim();
        }

        private void SaveConfig()
        {
            try
            {
                CollectConfig();
                string json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 保存配置失败: " + ex.Message);
            }
        }

        #endregion

        #region 启动 / 停止 / 校验

        private bool BuildArgs(List<string> args, bool validate)
        {
            if (!int.TryParse(_portBox.Text.Trim(), out int port) || port <= 0 || port > 65533)
            {
                MessageBox.Show("游戏端口必须在 1..65533 之间。", "参数错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            int adminPort = GetAdminPort();
            if (adminPort < 0 || adminPort > 65535)
            {
                MessageBox.Show("管理端口必须在 0..65535 之间（0=关闭）。", "参数错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            args.Add("--port");
            args.Add(port.ToString());
            if (!string.IsNullOrWhiteSpace(_dataDirBox.Text))
            {
                args.Add("--data-dir");
                args.Add(_dataDirBox.Text.Trim());
            }
            if (!string.IsNullOrWhiteSpace(_pinBox.Text))
            {
                args.Add("--pin");
                args.Add(_pinBox.Text.Trim());
            }

            string mode = _advertiseModeBox.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(mode))
            {
                args.Add("--advertise-mode");
                args.Add(mode);
            }
            if (!string.IsNullOrWhiteSpace(_advertiseIpBox.Text))
            {
                args.Add("--advertise");
                args.Add(_advertiseIpBox.Text.Trim());
            }
            if (!string.IsNullOrWhiteSpace(_relayAdvertiseBox.Text))
            {
                args.Add("--relay-advertise");
                args.Add(_relayAdvertiseBox.Text.Trim());
            }
            args.Add(_disableP2PBox.Checked ? "--disable-p2p" : "--enable-p2p");
            args.Add(_singlePortBox.Checked ? "--single-port" : "--multi-port");

            args.Add("--admin-port");
            args.Add(adminPort.ToString());
            if (!string.IsNullOrEmpty(_adminTokenBox.Text))
            {
                args.Add("--admin-token");
                args.Add(_adminTokenBox.Text);
            }
            if (_remoteAdminBox.Checked)
            {
                if (string.IsNullOrWhiteSpace(_adminTokenBox.Text))
                {
                    MessageBox.Show("允许远程管理时必须填写 AdminToken。", "参数错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                args.Add("--admin-bind");
                args.Add("0.0.0.0");
            }
            else
            {
                args.Add("--admin-bind");
                args.Add("127.0.0.1");
            }
            if (validate)
            {
                args.Add("--validate");
            }
            return true;
        }

        private ProcessStartInfo BuildStartInfo(string exe, List<string> args)
        {
            var psi = new ProcessStartInfo(exe)
            {
                WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            foreach (string arg in args)
            {
                psi.ArgumentList.Add(arg);
            }
            return psi;
        }

        private void StartServer()
        {
            if (_server != null && !_server.HasExited)
            {
                return;
            }

            string exe = _serverExeBox.Text.Trim();
            if (string.IsNullOrEmpty(exe))
            {
                exe = Path.Combine(AppContext.BaseDirectory, "Server.exe");
            }
            if (!File.Exists(exe))
            {
                MessageBox.Show($"找不到服务端程序：\n{exe}", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var args = new List<string>();
            if (!BuildArgs(args, false))
            {
                return;
            }

            try
            {
                var psi = BuildStartInfo(exe, args);
                var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
                process.OutputDataReceived += (s, e) => { if (e.Data != null) AppendLog(e.Data); };
                process.ErrorDataReceived += (s, e) => { if (e.Data != null) AppendLog("[stderr] " + e.Data); };
                process.Exited += (s, e) =>
                {
                    AppendLog($"[管理器] 服务端进程已退出，ExitCode={SafeExitCode(process)}");
                    try { BeginInvoke(new Action(UpdateUi)); } catch { }
                };
                AppendLog($"[管理器] 启动: {exe} {string.Join(" ", args)}");
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                _server = process;
                SaveConfig();
                UpdateUi();
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 启动失败: " + ex.Message);
                MessageBox.Show($"启动服务端失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static int SafeExitCode(Process process)
        {
            try { return process.ExitCode; } catch { return -1; }
        }

        private void StopServer()
        {
            Process process = _server;
            if (process == null || process.HasExited)
            {
                UpdateUi();
                return;
            }

            int adminPort = GetAdminPort();
            if (adminPort > 0)
            {
                try
                {
                    string url = $"http://127.0.0.1:{adminPort}/shutdown{TokenQuery()}";
                    using var response = _http.PostAsync(url, new StringContent("")).GetAwaiter().GetResult();
                    AppendLog($"[管理器] 请求优雅停止，HTTP {(int)response.StatusCode}");
                }
                catch (Exception ex)
                {
                    AppendLog("[管理器] 优雅停止失败，将强制结束: " + ex.Message);
                }
            }

            try
            {
                if (!process.WaitForExit(5000))
                {
                    AppendLog("[管理器] 服务端未在 5 秒内退出，强制结束进程");
                    process.Kill(true);
                    process.WaitForExit(3000);
                }
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 停止服务端失败: " + ex.Message);
            }
            UpdateUi();
        }

        private async Task ValidateServerAsync()
        {
            string exe = _serverExeBox.Text.Trim();
            if (string.IsNullOrEmpty(exe))
            {
                exe = Path.Combine(AppContext.BaseDirectory, "Server.exe");
            }
            if (!File.Exists(exe))
            {
                MessageBox.Show($"找不到服务端程序：\n{exe}", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var args = new List<string>();
            if (!BuildArgs(args, true))
            {
                return;
            }

            try
            {
                var psi = BuildStartInfo(exe, args);
                using var process = new Process { StartInfo = psi };
                process.Start();
                Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                Task<string> stderrTask = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                string stdout = await stdoutTask;
                string stderr = await stderrTask;
                if (!string.IsNullOrEmpty(stdout)) AppendLog(stdout.TrimEnd());
                if (!string.IsNullOrEmpty(stderr)) AppendLog("[stderr] " + stderr.TrimEnd());
                bool ok = process.ExitCode == 0;
                AppendLog($"[管理器] 数据校验退出码: {process.ExitCode}");
                MessageBox.Show(
                    ok ? "数据校验通过，可以启动服务端。" : "数据校验失败，详见日志。\n常见原因：Data 不完整、PIN 版本不对。",
                    "数据校验",
                    MessageBoxButtons.OK,
                    ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 数据校验失败: " + ex.Message);
                MessageBox.Show($"数据校验失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        #endregion

        #region 状态 / 工具

        private int GetAdminPort()
        {
            return int.TryParse(_adminPortBox.Text.Trim(), out int port) ? port : 0;
        }

        private string TokenQuery()
        {
            string token = _adminTokenBox.Text;
            return string.IsNullOrEmpty(token) ? "" : "?token=" + Uri.EscapeDataString(token);
        }

        private async void StatusTimer_Tick(object sender, EventArgs e)
        {
            Process process = _server;
            if (process == null || process.HasExited)
            {
                UpdateUi();
                return;
            }

            int adminPort = GetAdminPort();
            if (adminPort <= 0)
            {
                _statusLabel.Text = $"运行中 PID {process.Id}（管理接口已关闭）";
                _statusLabel.ForeColor = Color.DarkGreen;
                return;
            }

            try
            {
                string url = $"http://127.0.0.1:{adminPort}/status{TokenQuery()}";
                string json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                int online = root.TryGetProperty("online", out var o) ? o.GetInt32() : 0;
                int rooms = root.TryGetProperty("rooms", out var r) ? r.GetInt32() : 0;
                long uptime = root.TryGetProperty("uptimeSeconds", out var u) ? u.GetInt64() : 0;
                _statusLabel.Text = $"运行中 PID {process.Id} | 在线 {online} | 房间 {rooms} | 运行 {TimeSpan.FromSeconds(uptime):hh\\:mm\\:ss}";
                _statusLabel.ForeColor = Color.DarkGreen;
                _openAdminButton.Enabled = true;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = $"运行中 PID {process.Id} | 状态接口不可用: {ex.Message}";
                _statusLabel.ForeColor = Color.DarkOrange;
            }
        }

        private void UpdateUi()
        {
            bool running = _server != null && !_server.HasExited;
            if (_startButton != null) _startButton.Enabled = !running;
            if (_stopButton != null) _stopButton.Enabled = running;
            if (_validateButton != null) _validateButton.Enabled = !running;
            if (_openAdminButton != null) _openAdminButton.Enabled = running && GetAdminPort() > 0;
            if (!running)
            {
                _statusLabel.Text = "未运行";
                _statusLabel.ForeColor = Color.DarkRed;
            }
        }

        private string GetServerDir()
        {
            string exe = _serverExeBox.Text.Trim();
            if (string.IsNullOrEmpty(exe))
            {
                exe = Path.Combine(AppContext.BaseDirectory, "Server.exe");
            }
            return Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
        }

        private string GetDataDir()
        {
            string data = _dataDirBox.Text.Trim();
            return string.IsNullOrEmpty(data) ? GetServerDir() : data;
        }

        private void OpenDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            try
            {
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog($"[管理器] 打开目录失败 {path}: {ex.Message}");
                MessageBox.Show($"打开目录失败：\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 打开链接失败: " + ex.Message);
            }
        }

        private void OpenAdmin()
        {
            int adminPort = GetAdminPort();
            if (adminPort <= 0)
            {
                return;
            }
            string url = $"http://127.0.0.1:{adminPort}/{TokenQuery()}";
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 打开管理后台失败: " + ex.Message);
            }
        }

        private void RefreshIpList()
        {
            if (_ipListBox == null) return;
            _ipListBox.Items.Clear();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation info in ni.GetIPProperties().UnicastAddresses)
                    {
                        IPAddress address = info.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
                        {
                            continue;
                        }
                        byte[] bytes = address.GetAddressBytes();
                        if (bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254)
                        {
                            continue; // link-local 对别人不可达
                        }
                        _ipListBox.Items.Add($"{address} ({ni.Name})");
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 枚举本机 IP 失败: " + ex.Message);
            }
            if (_ipListBox.Items.Count > 0)
            {
                _ipListBox.SelectedIndex = 0;
            }
        }

        private void CopySelectedIp()
        {
            if (_ipListBox.Items.Count == 0)
            {
                RefreshIpList();
            }
            string text;
            if (_ipListBox.SelectedItem != null)
            {
                text = ExtractIp(_ipListBox.SelectedItem.ToString());
            }
            else
            {
                text = string.Join(Environment.NewLine,
                    _ipListBox.Items.Cast<object>().Select(item => ExtractIp(item.ToString())));
            }
            if (string.IsNullOrEmpty(text))
            {
                MessageBox.Show("未找到可用 IPv4。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Clipboard.SetText(text);
                AppendLog("[管理器] 已复制本机 IP: " + text.Replace("\r", "").Replace("\n", "; "));
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 复制失败: " + ex.Message);
            }
        }

        private static string ExtractIp(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            int index = value.IndexOf(' ');
            return index > 0 ? value.Substring(0, index) : value;
        }

        private void CopyFirewallCommand()
        {
            int port = int.TryParse(_portBox.Text.Trim(), out int parsed) ? parsed : 39311;
            string ports = _singlePortBox.Checked ? $"{port}" : $"{port}-{port + 2}";
            string remote = string.IsNullOrWhiteSpace(_firewallRemoteIpBox.Text)
                ? "172.16.0.0/12"
                : _firewallRemoteIpBox.Text.Trim();
            string command =
                $"netsh advfirewall firewall add rule name=\"KartRider Server TCP\" dir=in action=allow protocol=TCP localport={ports} remoteip={remote} profile=any{Environment.NewLine}" +
                $"netsh advfirewall firewall add rule name=\"KartRider Server UDP\" dir=in action=allow protocol=UDP localport={ports} remoteip={remote} profile=any";
            int adminPort = GetAdminPort();
            if (_remoteAdminBox.Checked && adminPort > 0)
            {
                command += Environment.NewLine +
                    $"netsh advfirewall firewall add rule name=\"KartRider Admin\" dir=in action=allow protocol=TCP localport={adminPort} remoteip={remote} profile=any";
            }
            try
            {
                Clipboard.SetText(command);
                AppendLog("[管理器] 已复制防火墙命令（需管理员 PowerShell 执行）");
            }
            catch (Exception ex)
            {
                AppendLog("[管理器] 复制失败: " + ex.Message);
            }
        }

        private void AppendLog(string line)
        {
            if (_logBox == null) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(AppendLog), line); } catch { }
                return;
            }
            _logBox.AppendText(line + Environment.NewLine);
            _logLines++;
            if (_logLines > 4000)
            {
                string[] lines = _logBox.Lines;
                _logBox.Text = string.Join(Environment.NewLine, lines.Skip(Math.Max(0, lines.Length - 3000)));
                _logLines = 3000;
            }
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SaveConfig();
            _statusTimer.Stop();
            if (_server != null && !_server.HasExited)
            {
                DialogResult result = MessageBox.Show(
                    "服务端仍在运行。是否停止服务端？\n\n选择“否”会让服务端继续运行（管理器关闭后无法再查看其输出）。",
                    "退出管理器",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);
                if (result == DialogResult.Cancel)
                {
                    e.Cancel = true;
                    _statusTimer.Start();
                    return;
                }
                if (result == DialogResult.Yes)
                {
                    StopServer();
                }
            }
        }

        #endregion
    }
}
