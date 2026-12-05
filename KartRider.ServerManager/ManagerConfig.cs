namespace KartRider.ServerManager
{
    /// <summary>管理器自己的配置（ServerManager.json），与服务端 Settings.json 分离。</summary>
    internal sealed class ManagerConfig
    {
        public string ServerExe { get; set; } = "";
        public string DataDir { get; set; } = "";
        public string PinPath { get; set; } = "";
        public int Port { get; set; } = 39311;
        public string AdvertiseMode { get; set; } = "local";
        public string AdvertiseIP { get; set; } = "";
        public string RelayAdvertise { get; set; } = "";
        public bool DisableP2P { get; set; } = true;
        public bool SinglePort { get; set; } = false;
        public int AdminPort { get; set; } = 39314;
        public string AdminToken { get; set; } = "";
        public bool RemoteAdmin { get; set; } = false;
        public string FirewallRemoteIP { get; set; } = "172.16.0.0/12";
    }
}
