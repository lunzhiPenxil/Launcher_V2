using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ExcData;
using Profile;
using KartRider.Logging;

namespace KartRider
{
    public partial class Setting : Form
    {
        public string[] AiSpeed = new string[] { "简单", "困难", "地狱" };

        public string[] urls = new string[] { "https://v6.gh-proxy.org/", "https://gh-proxy.com/", "https://cdn.gh-proxy.org/", "https://ghproxy.net/", "https://git.myany.uk/", "" };

        public Setting()
        {
            InitializeComponent();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            bool update = false;
            if (ServerIP.Text != ProfileService.SettingConfig.ServerIP || ushort.Parse(ServerPort.Text) != ProfileService.SettingConfig.ServerPort)
            {
                update = true;
            }
            ProfileService.SettingConfig.Name = PlayerName.Text;
            ProfileService.SettingConfig.ServerIP = ServerIP.Text;
            ProfileService.SettingConfig.ServerPort = ushort.Parse(ServerPort.Text);
            ProfileService.SettingConfig.NgsOn = NgsOn.Checked;
            ProfileService.SettingConfig.SoloRank = SoloRank.Checked;
            ProfileService.SettingConfig.EnableMod = EnableMod.Checked;
            ProfileService.SettingConfig.AutoUpdate = AutoUpdate.Checked;
            ProfileService.SettingConfig.AutoStartServer = AutoStartServer.Checked;
            ProfileService.SettingConfig.DisableP2P = DisableP2P.Checked;
            ProfileService.SettingConfig.GameDir = GameDir.Text.Trim();
            ProfileService.SettingConfig.ServerExePath = ServerExePath.Text.Trim();
            ProfileService.SaveSettings();
            if (update)
            {
                // 客户端不再在本进程启动服务端；连接目标变化需要重启启动器才能重新初始化
                // （服务端进程由 Server.exe/ServerManager 管理）。
                Log.Info("[Setting] 服务器地址/端口已修改，重启启动器后生效");
                MessageBox.Show(
                    "服务器地址或端口已修改。\n请关闭并重新打开启动器，再启动游戏。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnLoad(object sender, EventArgs e)
        {
            ProfileService.LoadSettings();
            PlayerName.Text = ProfileService.SettingConfig.Name;
            ServerIP.Text = ProfileService.SettingConfig.ServerIP;
            ServerPort.Text = ProfileService.SettingConfig.ServerPort.ToString();
            NgsOn.Checked = ProfileService.SettingConfig.NgsOn;
            SoloRank.Checked = ProfileService.SettingConfig.SoloRank;
            EnableMod.Checked = ProfileService.SettingConfig.EnableMod;
            AutoUpdate.Checked = ProfileService.SettingConfig.AutoUpdate;
            AutoStartServer.Checked = ProfileService.SettingConfig.AutoStartServer;
            DisableP2P.Checked = ProfileService.SettingConfig.DisableP2P;
            GameDir.Text = ProfileService.SettingConfig.GameDir;
            ServerExePath.Text = ProfileService.SettingConfig.ServerExePath;
            foreach (string key in SpeedType.speedNames[ProfileService.SettingConfig.Version].Keys)
            {
                Speed_comboBox.Items.Add(key);
            }
            foreach (string key in SpeedType.speedNames.Keys)
            {
                Version_comboBox.Items.Add(key);
            }
            foreach (string key in AiSpeed)
            {
                AiSpeed_comboBox.Items.Add(key);
            }
            foreach (string key in urls)
            {
                Proxy_comboBox.Items.Add(key);
            }
            Speed_comboBox.Text = SpeedType.speedNames[ProfileService.SettingConfig.Version].FirstOrDefault(x => x.Value == ProfileService.SettingConfig.SpeedType).Key;
            Speed_comboBox.SelectedIndexChanged += Speed_comboBox_SelectedIndexChanged;
            Version_comboBox.Text = ProfileService.SettingConfig.Version;
            Version_comboBox.SelectedIndexChanged += Version_comboBox_SelectedIndexChanged;
            AiSpeed_comboBox.Text = ProfileService.SettingConfig.AiSpeedType;
            AiSpeed_comboBox.SelectedIndexChanged += AiSpeed_comboBox_SelectedIndexChanged;
            Proxy_comboBox.Text = ProfileService.SettingConfig.Proxy;
            Proxy_comboBox.SelectedIndexChanged += Proxy_comboBox_SelectedIndexChanged;
        }

        private void Version_comboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (Version_comboBox.SelectedItem != null)
            {
                string selectedVersion = Version_comboBox.SelectedItem.ToString();
                if (SpeedType.speedNames.ContainsKey(selectedVersion))
                {
                    ProfileService.SettingConfig.Version = selectedVersion;
                    Speed_comboBox.Items.Clear();
                    foreach (string key in SpeedType.speedNames[selectedVersion].Keys)
                    {
                        Speed_comboBox.Items.Add(key);
                    }
                    if (Speed_comboBox.Items.Count > 0)
                    {
                        Speed_comboBox.SelectedIndex = 0;
                        ProfileService.SettingConfig.SpeedType = SpeedType.speedNames[selectedVersion][Speed_comboBox.Text];
                    }
                    ProfileService.SaveSettings();
                }
                else
                {
                    Log.Info($"Invalid speed type selected.");
                }
            }
        }

        private void Speed_comboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (Speed_comboBox.SelectedItem != null)
            {
                string selectedSpeed = Speed_comboBox.SelectedItem.ToString();
                if (SpeedType.speedNames[ProfileService.SettingConfig.Version].ContainsKey(selectedSpeed))
                {
                    ProfileService.SettingConfig.SpeedType = SpeedType.speedNames[ProfileService.SettingConfig.Version][selectedSpeed];
                    ProfileService.SaveSettings();
                }
                else
                {
                    Log.Info($"Invalid speed type selected.");
                }
            }
        }

        private void AiSpeed_comboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (AiSpeed_comboBox.SelectedItem != null)
            {
                string selectedAiSpeed = AiSpeed_comboBox.SelectedItem.ToString();
                if (AiSpeed.Contains(selectedAiSpeed))
                {
                    ProfileService.SettingConfig.AiSpeedType = selectedAiSpeed;
                    ProfileService.SaveSettings();
                }
                else
                {
                    Log.Info($"Invalid AiSpeed type selected.");
                }
            }
        }

        /// <summary>显示并复制本机所有可用 IPv4（含 UU Lanplay/N2N 等虚拟网卡），方便发给队友。</summary>
        private void LocalIpButton_Click(object sender, EventArgs e)
        {
            var interfaces = LanIpGetter.GetAllLocalLanInterfaces();
            string text = string.Join(Environment.NewLine, interfaces.Select(x => $"{x.Address} ({x.Name})"));
            if (string.IsNullOrEmpty(text))
            {
                text = "未找到可用 IPv4";
            }
            try
            {
                Clipboard.SetText(text);
            }
            catch
            {
            }
            MessageBox.Show(
                "本机 IPv4（已复制到剪贴板）：\n" + text +
                "\n\n如果使用 UU 云联机/N2N，请把虚拟网卡地址发给队友作为服务器 IP。",
                "本机 IP", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void GameDirBrowse_Click(object sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择跑跑卡丁车客户端目录（含 KartRider.exe、KartRider.pin、Data）",
                SelectedPath = Directory.Exists(GameDir.Text) ? GameDir.Text : FileName.appDir
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                GameDir.Text = dialog.SelectedPath;
            }
        }

        private void ServerExeBrowse_Click(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "Server.exe|Server.exe|可执行文件|*.exe|所有文件|*.*",
                CheckFileExists = true
            };
            if (!string.IsNullOrWhiteSpace(ServerExePath.Text))
            {
                string dir = Path.GetDirectoryName(ServerExePath.Text);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    dialog.InitialDirectory = dir;
                }
            }
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                ServerExePath.Text = dialog.FileName;
            }
        }

        private void Proxy_comboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (Proxy_comboBox.SelectedItem != null)
            {
                string selectedProxy = Proxy_comboBox.SelectedItem.ToString();
                if (urls.Contains(selectedProxy))
                {
                    ProfileService.SettingConfig.Proxy = selectedProxy;
                    ProfileService.SaveSettings();
                }
                else
                {
                    Log.Info($"Invalid Proxy type selected.");
                }
            }
        }
    }
}
