# 服务端部署辅助脚本

## 构建发布包

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish.ps1
```

输出：

- `dist/Launcher`（Launcher.exe + Server.exe + ServerManager.exe）
- `dist/Server`（Server.exe + ServerManager.exe）
- `dist/LauncherClient/LauncherClient.exe`（玩家分发版，只能改昵称）

完整部署步骤见根目录 [DEPLOYMENT.md](../DEPLOYMENT.md)。

`ServerManager.exe` 是服务端的图形管理器：选择数据目录/PIN、启动/停止（优雅 `/shutdown`）、
数据校验、查看在线人数/房间/日志、复制本机虚拟网卡 IP、生成防火墙命令。
服务端本身仍然是无 GUI 的控制台程序。

## 虚拟局域网（UU 云联机 / EasyN2N / ZeroTier）

1. 所有玩家各自登录 UU / 加入同一 N2N 网络；
2. 服务端机器启动 `Server.exe`，控制台会打印本机所有 IPv4（含 `UU Lanplay` / N2N 网卡）；
3. 以管理员身份运行：

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1
   # N2N 示例：-RemoteIP 10.10.10.0/24
   # 只允许特定网段；如果虚拟局域网跨多个网段，可临时用 -RemoteIP any
   ```

4. 把服务端的虚拟网卡 IP 发给队友，客户端 `ServerIP` 填该地址；
5. 虚拟局域网环境建议给服务端加 `--disable-p2p`（强制经服务端中继）。

## 本地/同机测试

- 客户端填 `127.0.0.1`，启动器会自动拉起同目录 `Server.exe`（`AutoStartServer=true`）。
- 单独启动服务端：

  ```powershell
  .\Server.exe --port 39311 --data-dir "C:\KartRider" --pin "C:\KartRider\KartRider.pin" --disable-p2p
  ```

## 注意

- 防火墙规则只需要在**服务端主机**执行；客户端一般不需要入站规则。
- `Server.exe` 需要可读的 `Data` 顶层 `*.lpk` 与 `KartRider.pin`，以及可写的 `Profile` 目录。
- 管理后台默认只绑 `127.0.0.1:39314`；不要直接暴露到公网。
