using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace KartRider
{
    partial class Launcher
    {
        private void InitializeComponent()
        {
            Start_Button = new Button();
            Save_Button = new Button();
            Setting_Button = new Button();
            ServerManager_Button = new Button();
            CopyIp_Button = new Button();
            button_ToggleTerminal = new Button();
            ConsoleLogger = new Button();
            PlayerNameBox = new TextBox();
            Name_label = new Label();
            ServerIPBox = new TextBox();
            IP_label = new Label();
            ServerPortBox = new TextBox();
            Port_label = new Label();
            GameDirBox = new TextBox();
            GameDir_label = new Label();
            GameDirBrowse = new Button();
            ServerExeBox = new TextBox();
            ServerExe_label = new Label();
            ServerExeBrowse = new Button();
            AutoStartServerBox = new CheckBox();
            DisableP2PBox = new CheckBox();
            label_Client = new Label();
            ClientVersion = new Label();
            VersionLabel = new Label();
            Launcher_label = new Label();
            SuspendLayout();
            // 
            // Start_Button
            // 
            Start_Button.Location = new System.Drawing.Point(16, 135);
            Start_Button.Name = "Start_Button";
            Start_Button.Size = new System.Drawing.Size(90, 25);
            Start_Button.TabIndex = 10;
            Start_Button.Text = "启动游戏";
            Start_Button.UseVisualStyleBackColor = true;
            Start_Button.Click += Start_Button_Click;
            // 
            // Save_Button
            // 
            Save_Button.Location = new System.Drawing.Point(112, 135);
            Save_Button.Name = "Save_Button";
            Save_Button.Size = new System.Drawing.Size(90, 25);
            Save_Button.TabIndex = 11;
            Save_Button.Text = "保存设置";
            Save_Button.UseVisualStyleBackColor = true;
            Save_Button.Click += Save_Button_Click;
            // 
            // Setting_Button
            // 
            Setting_Button.Location = new System.Drawing.Point(208, 135);
            Setting_Button.Name = "Setting_Button";
            Setting_Button.Size = new System.Drawing.Size(90, 25);
            Setting_Button.TabIndex = 12;
            Setting_Button.Text = "高级设置";
            Setting_Button.UseVisualStyleBackColor = true;
            Setting_Button.Click += Setting_Button_Click;
            // 
            // ServerManager_Button
            // 
            ServerManager_Button.Location = new System.Drawing.Point(304, 135);
            ServerManager_Button.Name = "ServerManager_Button";
            ServerManager_Button.Size = new System.Drawing.Size(90, 25);
            ServerManager_Button.TabIndex = 13;
            ServerManager_Button.Text = "服务端管理";
            ServerManager_Button.UseVisualStyleBackColor = true;
            ServerManager_Button.Click += ServerManager_Button_Click;
            // 
            // CopyIp_Button
            // 
            CopyIp_Button.Location = new System.Drawing.Point(400, 135);
            CopyIp_Button.Name = "CopyIp_Button";
            CopyIp_Button.Size = new System.Drawing.Size(110, 25);
            CopyIp_Button.TabIndex = 14;
            CopyIp_Button.Text = "复制本机IP";
            CopyIp_Button.UseVisualStyleBackColor = true;
            CopyIp_Button.Click += CopyIp_Button_Click;
            // 
            // button_ToggleTerminal
            // 
            button_ToggleTerminal.Location = new System.Drawing.Point(16, 168);
            button_ToggleTerminal.Name = "button_ToggleTerminal";
            button_ToggleTerminal.Size = new System.Drawing.Size(57, 23);
            button_ToggleTerminal.TabIndex = 15;
            button_ToggleTerminal.Text = "控制台";
            button_ToggleTerminal.UseVisualStyleBackColor = true;
            button_ToggleTerminal.Click += button_ToggleTerminal_Click;
            // 
            // ConsoleLogger
            // 
            ConsoleLogger.Location = new System.Drawing.Point(80, 168);
            ConsoleLogger.Name = "ConsoleLogger";
            ConsoleLogger.Size = new System.Drawing.Size(57, 23);
            ConsoleLogger.TabIndex = 16;
            ConsoleLogger.Text = "输出";
            ConsoleLogger.UseVisualStyleBackColor = true;
            ConsoleLogger.Click += ConsoleLogger_Click;
            // 
            // PlayerNameBox
            // 
            PlayerNameBox.Location = new System.Drawing.Point(80, 15);
            PlayerNameBox.Name = "PlayerNameBox";
            PlayerNameBox.Size = new System.Drawing.Size(180, 23);
            PlayerNameBox.TabIndex = 1;
            // 
            // Name_label
            // 
            Name_label.AutoSize = true;
            Name_label.ForeColor = System.Drawing.Color.Blue;
            Name_label.Location = new System.Drawing.Point(16, 19);
            Name_label.Name = "Name_label";
            Name_label.Size = new System.Drawing.Size(30, 12);
            Name_label.Text = "昵称:";
            // 
            // ServerIPBox
            // 
            ServerIPBox.Location = new System.Drawing.Point(310, 15);
            ServerIPBox.Name = "ServerIPBox";
            ServerIPBox.Size = new System.Drawing.Size(100, 23);
            ServerIPBox.TabIndex = 2;
            ServerIPBox.Text = "127.0.0.1";
            // 
            // IP_label
            // 
            IP_label.AutoSize = true;
            IP_label.ForeColor = System.Drawing.Color.Blue;
            IP_label.Location = new System.Drawing.Point(280, 19);
            IP_label.Name = "IP_label";
            IP_label.Size = new System.Drawing.Size(24, 12);
            IP_label.Text = "IP:";
            // 
            // ServerPortBox
            // 
            ServerPortBox.Location = new System.Drawing.Point(460, 15);
            ServerPortBox.Name = "ServerPortBox";
            ServerPortBox.Size = new System.Drawing.Size(50, 23);
            ServerPortBox.TabIndex = 3;
            ServerPortBox.Text = "39311";
            // 
            // Port_label
            // 
            Port_label.AutoSize = true;
            Port_label.ForeColor = System.Drawing.Color.Blue;
            Port_label.Location = new System.Drawing.Point(420, 19);
            Port_label.Name = "Port_label";
            Port_label.Size = new System.Drawing.Size(30, 12);
            Port_label.Text = "端口:";
            // 
            // GameDirBox
            // 
            GameDirBox.Location = new System.Drawing.Point(80, 45);
            GameDirBox.Name = "GameDirBox";
            GameDirBox.Size = new System.Drawing.Size(360, 23);
            GameDirBox.TabIndex = 4;
            // 
            // GameDir_label
            // 
            GameDir_label.AutoSize = true;
            GameDir_label.ForeColor = System.Drawing.Color.Blue;
            GameDir_label.Location = new System.Drawing.Point(16, 49);
            GameDir_label.Name = "GameDir_label";
            GameDir_label.Size = new System.Drawing.Size(54, 12);
            GameDir_label.Text = "游戏目录:";
            // 
            // GameDirBrowse
            // 
            GameDirBrowse.Location = new System.Drawing.Point(448, 44);
            GameDirBrowse.Name = "GameDirBrowse";
            GameDirBrowse.Size = new System.Drawing.Size(70, 25);
            GameDirBrowse.TabIndex = 5;
            GameDirBrowse.Text = "浏览...";
            GameDirBrowse.UseVisualStyleBackColor = true;
            GameDirBrowse.Click += GameDirBrowse_Click;
            // 
            // ServerExeBox
            // 
            ServerExeBox.Location = new System.Drawing.Point(80, 75);
            ServerExeBox.Name = "ServerExeBox";
            ServerExeBox.Size = new System.Drawing.Size(360, 23);
            ServerExeBox.TabIndex = 6;
            // 
            // ServerExe_label
            // 
            ServerExe_label.AutoSize = true;
            ServerExe_label.ForeColor = System.Drawing.Color.Blue;
            ServerExe_label.Location = new System.Drawing.Point(16, 79);
            ServerExe_label.Name = "ServerExe_label";
            ServerExe_label.Size = new System.Drawing.Size(54, 12);
            ServerExe_label.Text = "Server.exe:";
            // 
            // ServerExeBrowse
            // 
            ServerExeBrowse.Location = new System.Drawing.Point(448, 74);
            ServerExeBrowse.Name = "ServerExeBrowse";
            ServerExeBrowse.Size = new System.Drawing.Size(70, 25);
            ServerExeBrowse.TabIndex = 7;
            ServerExeBrowse.Text = "浏览...";
            ServerExeBrowse.UseVisualStyleBackColor = true;
            ServerExeBrowse.Click += ServerExeBrowse_Click;
            // 
            // AutoStartServerBox
            // 
            AutoStartServerBox.AutoSize = true;
            AutoStartServerBox.ForeColor = System.Drawing.Color.Blue;
            AutoStartServerBox.Location = new System.Drawing.Point(80, 107);
            AutoStartServerBox.Name = "AutoStartServerBox";
            AutoStartServerBox.Size = new System.Drawing.Size(72, 16);
            AutoStartServerBox.TabIndex = 8;
            AutoStartServerBox.Text = "自动开服";
            AutoStartServerBox.UseVisualStyleBackColor = true;
            // 
            // DisableP2PBox
            // 
            DisableP2PBox.AutoSize = true;
            DisableP2PBox.ForeColor = System.Drawing.Color.Blue;
            DisableP2PBox.Location = new System.Drawing.Point(200, 107);
            DisableP2PBox.Name = "DisableP2PBox";
            DisableP2PBox.Size = new System.Drawing.Size(96, 16);
            DisableP2PBox.TabIndex = 9;
            DisableP2PBox.Text = "强制 UDP 中继";
            DisableP2PBox.UseVisualStyleBackColor = true;
            // 
            // label_Client
            // 
            label_Client.AutoSize = true;
            label_Client.ForeColor = System.Drawing.Color.Blue;
            label_Client.Location = new System.Drawing.Point(16, 205);
            label_Client.Name = "label_Client";
            label_Client.Size = new System.Drawing.Size(47, 12);
            label_Client.TabIndex = 17;
            label_Client.Text = "Client:";
            label_Client.Click += label_Client_Click;
            // 
            // ClientVersion
            // 
            ClientVersion.AutoSize = true;
            ClientVersion.ForeColor = System.Drawing.Color.Red;
            ClientVersion.Location = new System.Drawing.Point(70, 205);
            ClientVersion.Name = "ClientVersion";
            ClientVersion.Size = new System.Drawing.Size(0, 12);
            ClientVersion.TabIndex = 18;
            ClientVersion.Click += label_Client_Click;
            // 
            // Launcher_label
            // 
            Launcher_label.AutoSize = true;
            Launcher_label.ForeColor = System.Drawing.Color.Blue;
            Launcher_label.Location = new System.Drawing.Point(16, 225);
            Launcher_label.Name = "Launcher_label";
            Launcher_label.Size = new System.Drawing.Size(59, 12);
            Launcher_label.TabIndex = 19;
            Launcher_label.Text = "Launcher:";
            Launcher_label.Click += GitHub_Click;
            // 
            // VersionLabel
            // 
            VersionLabel.AutoSize = true;
            VersionLabel.ForeColor = System.Drawing.Color.Red;
            VersionLabel.Location = new System.Drawing.Point(80, 225);
            VersionLabel.Name = "VersionLabel";
            VersionLabel.Size = new System.Drawing.Size(0, 12);
            VersionLabel.TabIndex = 20;
            VersionLabel.Click += GitHub_Click;
            // 
            // Launcher
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = SystemColors.Control;
            ClientSize = new System.Drawing.Size(540, 250);
            Controls.Add(PlayerNameBox);
            Controls.Add(Name_label);
            Controls.Add(ServerIPBox);
            Controls.Add(IP_label);
            Controls.Add(ServerPortBox);
            Controls.Add(Port_label);
            Controls.Add(GameDirBox);
            Controls.Add(GameDir_label);
            Controls.Add(GameDirBrowse);
            Controls.Add(ServerExeBox);
            Controls.Add(ServerExe_label);
            Controls.Add(ServerExeBrowse);
            Controls.Add(AutoStartServerBox);
            Controls.Add(DisableP2PBox);
            Controls.Add(Start_Button);
            Controls.Add(Save_Button);
            Controls.Add(Setting_Button);
            Controls.Add(ServerManager_Button);
            Controls.Add(CopyIp_Button);
            Controls.Add(button_ToggleTerminal);
            Controls.Add(ConsoleLogger);
            Controls.Add(ClientVersion);
            Controls.Add(label_Client);
            Controls.Add(VersionLabel);
            Controls.Add(Launcher_label);
            Font = new System.Drawing.Font("宋体", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Icon = Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
            MaximizeBox = false;
            Name = "Launcher";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Launcher";
            FormClosing += OnFormClosing;
            Load += OnLoad;
            ResumeLayout(false);
            PerformLayout();
        }

        private Button Start_Button;
        private Button Save_Button;
        private Button Setting_Button;
        private Button ServerManager_Button;
        private Button CopyIp_Button;
        private Button button_ToggleTerminal;
        private Button ConsoleLogger;
        private TextBox PlayerNameBox;
        private Label Name_label;
        private TextBox ServerIPBox;
        private Label IP_label;
        private TextBox ServerPortBox;
        private Label Port_label;
        private TextBox GameDirBox;
        private Label GameDir_label;
        private Button GameDirBrowse;
        private TextBox ServerExeBox;
        private Label ServerExe_label;
        private Button ServerExeBrowse;
        private CheckBox AutoStartServerBox;
        private CheckBox DisableP2PBox;
        private Label label_Client;
        private Label ClientVersion;
        private Label Launcher_label;
        private Label VersionLabel;
    }
}
