using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using KartRider.Common.Data;

namespace LauncherClient
{
    /// <summary>
    /// 玩家分发版的启动核心：
    ///   - 游戏目录固定为 LauncherClient.exe 所在目录（相对路径）；
    ///   - 只改写 KartRider.pin 的登录服务器地址、移除 NgsOn；
    ///   - 启动 KartRider.exe，退出后恢复原 PIN；
    ///   - 不包含任何服务端启动/管理逻辑。
    /// </summary>
    internal static class PinLauncher
    {
        public static void Start(string baseDirectory, string serverIP, int serverPort, string nickname)
        {
            if (!IPAddress.TryParse(serverIP, out IPAddress address)
                || address.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException("服务器地址必须是 IPv4 地址（由服主在 LauncherClient.json 中配置）。");
            }
            if (serverPort <= 0 || serverPort > 65535)
            {
                throw new ArgumentException("服务器端口无效。");
            }

            string gameExe = Path.Combine(baseDirectory, "KartRider.exe");
            string pinFile = Path.Combine(baseDirectory, "KartRider.pin");
            string pinBackup = Path.Combine(baseDirectory, "KartRider-bak.pin");

            if (!File.Exists(gameExe))
            {
                throw new FileNotFoundException("当前目录找不到 KartRider.exe，请把 LauncherClient.exe 放到游戏目录。", gameExe);
            }
            if (!File.Exists(pinFile))
            {
                throw new FileNotFoundException("当前目录找不到 KartRider.pin，请把 LauncherClient.exe 放到游戏目录。", pinFile);
            }

            RestorePin(pinFile, pinBackup);
            File.Copy(pinFile, pinBackup, overwrite: true);

            try
            {
                var pin = new PINFile(pinFile);
                if (pin.AuthMethods != null)
                {
                    foreach (PINFile.AuthMethod auth in pin.AuthMethods)
                    {
                        if (auth.LoginServers == null)
                        {
                            auth.LoginServers = new List<PINFile.IPEndPoint>();
                        }
                        auth.LoginServers.Clear();
                        auth.LoginServers.Add(new PINFile.IPEndPoint
                        {
                            IP = serverIP,
                            Port = (ushort)serverPort
                        });
                    }
                }

                if (pin.BmlObjects != null)
                {
                    foreach (BmlObject bml in pin.BmlObjects)
                    {
                        if (bml.Name == "extra" && bml.SubObjects != null)
                        {
                            for (int i = bml.SubObjects.Count - 1; i >= 0; i--)
                            {
                                if (bml.SubObjects[i].Item1 == "NgsOn")
                                {
                                    bml.SubObjects.RemoveAt(i);
                                    break;
                                }
                            }
                        }
                    }
                }

                File.WriteAllBytes(pinFile, pin.GetEncryptedData());

                string passport = BuildPassport(nickname, pin.Header.MinorVersion);
                var startInfo = new ProcessStartInfo("KartRider.exe", $"TGC -region:3 -passport:{passport}")
                {
                    WorkingDirectory = baseDirectory,
                    UseShellExecute = true
                };
                using Process process = Process.Start(startInfo);
                if (process == null)
                {
                    throw new InvalidOperationException("启动 KartRider.exe 失败。");
                }
                process.WaitForExit();
            }
            finally
            {
                RestorePin(pinFile, pinBackup);
            }
        }

        private static string BuildPassport(string nickname, ushort clientVersion)
        {
            var packet = new
            {
                Nickname = nickname,
                ClientVersion = clientVersion,
                CompileTime = DateTime.Now.ToString("yyMMdd")
            };
            string json = JsonSerializer.Serialize(packet);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }

        private static void RestorePin(string pinFile, string pinBackup)
        {
            try
            {
                if (!File.Exists(pinBackup))
                {
                    return;
                }
                if (File.Exists(pinFile))
                {
                    File.Delete(pinFile);
                }
                File.Move(pinBackup, pinFile);
            }
            catch
            {
                // 恢复失败时保留备份，下次启动会再次尝试
            }
        }
    }
}
