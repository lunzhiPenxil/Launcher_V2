using System;
using System.IO;
using System.Text.Json;

namespace LauncherClient
{
    /// <summary>
    /// 玩家分发版配置（LauncherClient.json，放在 LauncherClient.exe 同目录）。
    /// 服主只需要预置 ServerIP/ServerPort；玩家界面只能改 Nickname。
    /// </summary>
    internal sealed class ClientConfig
    {
        public string ServerIP { get; set; } = "127.0.0.1";
        public int ServerPort { get; set; } = 39311;
        public string Nickname { get; set; } = "";

        private static string PathFor(string baseDir) => Path.Combine(baseDir, "LauncherClient.json");

        public static ClientConfig Load(string baseDir)
        {
            try
            {
                string path = PathFor(baseDir);
                if (File.Exists(path))
                {
                    return JsonSerializer.Deserialize<ClientConfig>(File.ReadAllText(path)) ?? new ClientConfig();
                }
            }
            catch
            {
            }
            return new ClientConfig();
        }

        public void Save(string baseDir)
        {
            try
            {
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(PathFor(baseDir), json);
            }
            catch
            {
                // 配置目录只读时忽略；启动仍可使用内存中的值
            }
        }
    }
}
