using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LauncherClient
{
    /// <summary>
    /// 玩家分发版 GUI：
    ///   - 只能修改昵称；
    ///   - 服务器地址/端口只读，由服主在 LauncherClient.json 中配置；
    ///   - 游戏/ PIN 路径固定为当前 exe 目录，不能修改；
    ///   - 不提供任何服务端启动、管理、P2P、管理后台等功能。
    /// </summary>
    internal sealed class ClientForm : Form
    {
        private readonly string _baseDirectory = AppContext.BaseDirectory;
        private readonly ClientConfig _config;
        private readonly TextBox _nicknameBox;
        private readonly Label _serverLabel;
        private readonly Label _pathLabel;
        private readonly Button _startButton;

        public ClientForm()
        {
            _config = ClientConfig.Load(_baseDirectory);

            Text = "跑跑卡丁车客户端";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(480, 250);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);

            Label nameLabel = new Label
            {
                Text = "昵称:",
                AutoSize = true,
                ForeColor = Color.Blue,
                Location = new Point(24, 28)
            };
            _nicknameBox = new TextBox
            {
                Location = new Point(90, 24),
                Size = new Size(340, 23),
                Text = _config.Nickname ?? ""
            };

            Label serverTitle = new Label
            {
                Text = "服务器:",
                AutoSize = true,
                ForeColor = Color.Blue,
                Location = new Point(24, 66)
            };
            _serverLabel = new Label
            {
                AutoSize = true,
                ForeColor = Color.DarkGreen,
                Location = new Point(90, 66),
                Text = BuildServerText()
            };

            Label pathTitle = new Label
            {
                Text = "游戏目录:",
                AutoSize = true,
                ForeColor = Color.Blue,
                Location = new Point(24, 96)
            };
            _pathLabel = new Label
            {
                AutoSize = true,
                ForeColor = Color.Gray,
                Location = new Point(90, 96),
                Text = _baseDirectory
            };

            _startButton = new Button
            {
                Text = "启动游戏",
                Location = new Point(90, 132),
                Size = new Size(140, 34),
                UseVisualStyleBackColor = true
            };
            _startButton.Click += StartButton_Click;

            Label note = new Label
            {
                AutoSize = true,
                ForeColor = Color.Gray,
                Location = new Point(24, 188),
                Text = "服务器地址由服主在 LauncherClient.json 中配置；\n" +
                       "本程序只能修改昵称，游戏/PIN 路径固定为当前目录。"
            };

            Controls.Add(nameLabel);
            Controls.Add(_nicknameBox);
            Controls.Add(serverTitle);
            Controls.Add(_serverLabel);
            Controls.Add(pathTitle);
            Controls.Add(_pathLabel);
            Controls.Add(_startButton);
            Controls.Add(note);
            FormClosing += OnFormClosing;
            Load += (s, e) => _nicknameBox.Focus();
        }

        private string BuildServerText()
        {
            if (string.IsNullOrWhiteSpace(_config.ServerIP) || _config.ServerPort <= 0)
            {
                return "未配置（请编辑 LauncherClient.json）";
            }
            return $"{_config.ServerIP}:{_config.ServerPort}";
        }

        private void StartButton_Click(object sender, EventArgs e)
        {
            string nickname = _nicknameBox.Text.Trim();
            if (string.IsNullOrEmpty(nickname))
            {
                MessageBox.Show("请输入昵称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _nicknameBox.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(_config.ServerIP) || _config.ServerPort <= 0)
            {
                MessageBox.Show(
                    "LauncherClient.json 未配置服务器地址/端口，请联系服主。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _config.Nickname = nickname;
            _config.Save(_baseDirectory);

            _startButton.Enabled = false;
            _startButton.Text = "游戏运行中...";
            var thread = new Thread(() =>
            {
                try
                {
                    PinLauncher.Start(_baseDirectory, _config.ServerIP, _config.ServerPort, nickname);
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() =>
                    {
                        MessageBox.Show(
                            $"启动游戏失败：\n{ex.Message}",
                            "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                finally
                {
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            _startButton.Enabled = true;
                            _startButton.Text = "启动游戏";
                        }));
                    }
                    catch
                    {
                    }
                }
            })
            {
                IsBackground = true,
                Name = "LauncherClientThread"
            };
            thread.Start();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            string nickname = _nicknameBox.Text.Trim();
            if (!string.IsNullOrEmpty(nickname))
            {
                _config.Nickname = nickname;
                _config.Save(_baseDirectory);
            }
        }
    }
}
