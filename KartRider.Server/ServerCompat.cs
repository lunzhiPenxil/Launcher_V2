using System.Threading.Tasks;

namespace KartRider
{
    /// <summary>
    /// 服务端编译兼容垫片。
    ///
    /// 共享源码中有两处直接依赖客户端入口类：
    ///   - ExcData.SpeedPatch 读取 Program.SpeedPatch
    ///   - Server.RouterListener 调用 Update.GetCountryAsync（ipinfo 公网 IP 探测）
    ///
    /// 服务端项目不包含 Program.cs / Update.cs，因此在这里提供最小兼容实现：
    ///   - SpeedPatch 由服务端命令行参数 --speed-patch 控制
    ///   - 公网 IP 探测返回 null，服务端公告地址由 AdvertiseIP/AdvertiseMode 显式决定，
    ///     不依赖外部网络请求（更适合虚拟局域网/内网部署）
    /// </summary>
    internal static class Program
    {
        public static bool SpeedPatch;
        public static bool PreventItem;
    }

    internal sealed class IpInfo
    {
        public string Ip { get; set; }
        public string Country { get; set; }
    }

    internal static class Update
    {
        public static Task<IpInfo> GetCountryAsync() => Task.FromResult<IpInfo>(null);
    }
}
