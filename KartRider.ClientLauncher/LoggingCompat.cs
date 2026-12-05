using System;

namespace KartRider.Logging
{
    /// <summary>最小日志垫片：客户端分发版不包含服务端日志系统。</summary>
    internal static class Log
    {
        public static void Debug(string message, Exception ex = null) { }
        public static void Info(string message, Exception ex = null) { }
        public static void Warn(string message, Exception ex = null) { }
        public static void Error(string message, Exception ex = null) { }
    }
}
