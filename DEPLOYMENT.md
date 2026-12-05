# 部署指南（客户端 / 服务端分离）

本项目现在产出两个独立程序：

- `Launcher.exe`：客户端启动器（WinForms），负责改写 PIN、启动 `KartRider.exe`、更新检查。
- `Server.exe`：独立服务端（控制台），负责 TCP/UDP/Msgr 监听、房间/对局、玩家档案、管理后台。

两者可以同目录运行（本机开服），也可以完全分开部署（远端服务器）。运行时是两个独立进程。

---

## 1. 构建发布包

需要 .NET 8 SDK；目标机需要 **.NET 8 Desktop Runtime**（当前发布为 framework-dependent
single-file）。在仓库根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish.ps1
# 目标机不想装 .NET 运行时：
# powershell -ExecutionPolicy Bypass -File .\scripts\publish.ps1 -SelfContained
```

输出：

```
dist/
├─ Launcher/
│  ├─ Launcher.exe         完整客户端启动器（含联机/开服功能）
│  ├─ Server.exe           同目录服务端（本机开服自动拉起）
│  └─ ServerManager.exe    图形管理器
├─ LauncherClient/
│  └─ LauncherClient.exe   玩家分发版（只改昵称，无服务端功能）
└─ Server/
   ├─ Server.exe           服务端（无 GUI）
   └─ ServerManager.exe    图形管理器（启动/停止/状态/日志）
```

`ServerManager.exe` 是**服务端管理器**：服务端本身保持无 GUI，管理器通过命令行启动它、
通过本机管理接口（默认 `127.0.0.1:39314`）读取状态并优雅停止。管理器不引用服务端程序集，
可以单独复制。

也可以手动发布：

```powershell
dotnet publish Launcher.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o dist/Launcher
dotnet publish KartRider.Server/KartRider.Server.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o dist/Server
```

---

## 2. 服务端目录

`Server.exe` 不会自己下载游戏数据，必须有一份与服务端版本一致的客户端数据：

```
KartRiderServer/
├─ Server.exe
├─ ServerManager.exe       （可选，图形管理）
├─ KartRider.pin          （从同版本客户端目录复制）
├─ Data/                  （客户端 Data 目录，顶层 *.lpk 必须齐全；aaa.pk 可带可不带）
│  ├─ DataPack*.lpk
│  └─ ...
├─ Profile/               （可写；首次启动生成 Settings.json、玩家档案）
├─ Logs/                  （自动生成）
└─ ServerManager.json     （管理器首次保存设置后生成）
```

也可以用参数指向别处：

```powershell
.\Server.exe --data-dir "D:\KartRiderClient" --pin "D:\KartRiderClient\KartRider.pin" --port 39311
```

> `Data/*.rho`、`Item.xml`、`KartSpec.xml` 等旧文件不需要；真正读取的是 `Data` 顶层 `*.lpk`
> 里的 XML/KML，以及 `Profile` 下的玩家 JSON。

---

## 3. 三种使用方式

### 3.1 本机开服 + 本机玩

1. `Launcher.exe` 和 `Server.exe` 放在同一目录；
2. 客户端设置 `ServerIP=127.0.0.1`，勾选"自动开服"（默认开）；
3. 点"启动游戏"：启动器会拉起 `Server.exe`，等待 39311 就绪，再启动游戏；
4. 关闭游戏后启动器会恢复 PIN；服务端进程独立运行，可在控制台 Ctrl+C 停止。

如果 `Server.exe` 不在启动器目录，可在 `Profile/Settings.json` 里设置
`"ServerExePath": "D:\\KartRiderServer\\Server.exe"`。

### 3.2 虚拟局域网（UU 云联机 / N2N / ZeroTier）

这是当前的主要使用场景：

1. 所有玩家安装 UU，各自登录账号；UU 搜索"局域网联机 / 云联机"→ 创建房间 →
   游戏选 **"通用联机"**；
2. 服务端机器加入同一房间，启动 `Server.exe`；
3. 服务端控制台会打印：
   ```
   本机地址: 172.19.x.x (UU Lanplay)
   本机地址: 10.10.10.x (N2N)
   ```
   把服务端对应的虚拟网卡 IP 发给队友；
4. 服务端主机（管理员 PowerShell）放行端口：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1
   # N2N 示例：-RemoteIP 10.10.10.0/24
   ```
   UU 默认只放行 ICMP，**不放行 TCP/UDP 就会表现为约 8 秒无响应**；
5. 队友在 Launcher 设置里填服务端虚拟 IP，启动游戏；
6. 服务端默认 `DisableP2P=true`（强制中继），不依赖客户端之间的 P2P 端口。

### 3.3 客户端启动器界面

`Launcher.exe` 主界面**可以直接填写所有常用参数**，不需要先安装游戏也能打开：

- 昵称、服务器 IP/端口；
- 游戏目录（含 `KartRider.exe`、`KartRider.pin`、`Data`）；
- Server.exe 路径；
- 自动开服、强制 UDP 中继；
- **启动游戏**：保存界面参数 → 按需启动本机服务端 → 检查更新/PIN → 启动客户端；
- **保存设置**；
- **高级设置**：速度频道、版本、AI、代理、NGS、MOD 等；
- **服务端管理**：直接打开同目录 `ServerManager.exe`；
- **复制本机IP**：复制物理网卡 + UU/N2N 虚拟网卡地址，方便发给队友；
- 底部显示客户端版本和启动器编译版本。

> 即使没有游戏目录，`Launcher.exe` 也会正常显示这个界面；选择游戏目录后再点“启动游戏”即可。

高级设置页：

| 字段 | 说明 |
|---|---|
| 游戏目录 | 含 `KartRider.exe`、`KartRider.pin`、`Data` 的客户端目录；空=按启动器同目录/TCGame 注册表自动探测 |
| 服务端 | `Server.exe` 路径；空=启动器同目录 |
| 自动开服 | 仅当 `ServerIP` 是本机地址（回环或本机网卡/虚拟网卡 IP）时生效 |
| 强制中继 | 写入服务端 `--disable-p2p/--enable-p2p`，虚拟局域网建议开启 |

主界面修改服务器地址/端口后，点“启动游戏”会按新参数重新初始化连接目标；高级设置窗口修改后建议重启启动器。

### 3.4 玩家分发版（LauncherClient.exe）

这是给普通玩家用的精简版，**没有服务端相关功能**：

- 只能改昵称；服务器地址/端口只读，由服主在 `LauncherClient.json` 配置；
- 游戏目录、`KartRider.exe`、`KartRider.pin` 固定为 `LauncherClient.exe` 所在目录，界面不能改；
- 没有 Server 启动、P2P、管理后台、数据校验、服务端管理等按钮；
- 不包含游戏更新/RhoDump；请先用 TCGame/BrownSugar 安装好客户端。

分发步骤：

1. 把 `LauncherClient.exe` 放到游戏目录（与 `KartRider.exe`、`KartRider.pin`、`Data` 同级）；
2. 在**同一目录**创建 `LauncherClient.json`：
   ```json
   {
     "ServerIP": "1.2.3.4",
     "ServerPort": 39311,
     "Nickname": ""
   }
   ```
   `ServerIP` 填服务端公网 IP、LAN IP，或 UU/N2N 的虚拟 IP；玩家打开界面时只能看到、
   不能修改。`Nickname` 留空让玩家自己填。
3. 把游戏目录打包/补丁发给玩家；玩家只双击 `LauncherClient.exe`。

注意：

- 路径是相对当前 exe 的；如果 `LauncherClient.exe` 不在游戏目录，会提示找不到
  `KartRider.exe` / `KartRider.pin`。
- 使用 UU/N2N 时虚拟 IP 可能每个房间不同，服主需要把对应 IP 写进 `LauncherClient.json`
  后再分发（或在玩家群里发一份新的配置文件）。
- 玩家修改昵称后会写回 `LauncherClient.json`，不会影响 `ServerIP`/`ServerPort`。

### 3.5 独立公网 IP / 端口映射

1. 服务端有公网 IP（或路由器映射 39311–39313，**外部端口必须与内部端口相同**）；
2. 直接持有公网 IP：`--advertise-mode local`（默认）即可，客户端填公网 IP；
3. NAT 后：启动参数加 `--advertise-mode fixed --advertise 公网IP`；
4. 防火墙放行 TCP+UDP 39311–39313；
5. IPv6 转发场景：服务端可启用现有 TinyMapper 路径，客户端 `ServerIP` 填 IPv6，
   启动器会用 127.0.0.1 转发。

---

## 4. 图形管理器（ServerManager.exe）

服务端本身无 GUI；需要图形化启停/查看状态时运行 `ServerManager.exe`：

1. **Server.exe**、**数据目录**、**KartRider.pin** 可直接浏览选择（默认 Server.exe 在管理器同目录）；
2. 设置游戏端口、管理端口/Token、公告模式、公告 IP、RelayAdvertise、强制中继；
3. 点 **数据校验**：以 `--validate` 运行一次，日志区会显示频道/车辆数量或失败原因；
4. 点 **启动服务端**：无控制台窗口，服务端 stdout/stderr 实时显示在管理器日志区；
5. 状态栏每 2 秒读取 `/status`，显示 PID、在线人数、房间数、运行时长；
6. **停止服务端**：优先 `POST /shutdown` 优雅停止，5 秒不退再强制结束；
7. **打开管理后台**：浏览器打开 `127.0.0.1:39314`（带 Token）；
8. **复制本机 IP**：列出物理网卡 + `UU Lanplay`/N2N 等虚拟网卡，方便发给队友；
9. **复制防火墙命令**：按当前端口和来源网段生成 netsh 命令，管理员 PowerShell 执行；
10. **重启/打开目录**：重启服务端、打开数据/日志/存档目录；
11. **下载游戏数据**：打开 BrownSugar 客户端存档 Release 页，选择 P3587 等版本。

管理器配置保存在同目录 `ServerManager.json`，不读取/覆盖服务端 `Settings.json`。
如果关闭管理器时服务端仍在运行，会询问是否停止；选择“否”服务端继续运行，但管理器内日志会断开。

> 管理接口 `POST /shutdown` 只在 `AdminPort>0` 时可用，且受 `AdminToken` 保护；服务端仍只绑
> `127.0.0.1`。不要把管理端口直接暴露到公网。

---

## 5. 服务端命令行

```text
Server.exe
  --port 39311                 监听端口
  --data-dir <path>            含 Data 的游戏数据根目录（或 Data 目录本身）
  --pin <path>                 KartRider.pin
  --advertise-mode local|fixed|any
  --advertise <ipv4>           fixed 模式公告地址（NAT）
  --relay-advertise <ipv4>     IPv6/TinyMapper relay 公告地址（通常 127.0.0.1）
  --disable-p2p / --enable-p2p 默认 disable；物理 LAN 可 enable
  --single-port                只开放 TCP/UDP 主端口（聊天/好友不可用）
  --multi-port                 恢复 P2P(+1)/Msgr(+2) 端口
  --admin-port <n>             管理接口端口（0=关闭，默认 39314）
  --admin-token <token>        管理接口令牌
  --speed-patch                服务端侧速度补丁参数
  --validate                   只加载数据并输出频道/车辆数量，然后退出
  --allow-empty-data           数据加载失败仍启动（仅诊断/联调，不要用于正式服）
  --help
```

部署前建议先校验数据：

```powershell
.\Server.exe --data-dir "C:\KartRider" --pin "C:\KartRider\KartRider.pin" --validate
```

看到 `游戏数据加载完成，频道 N 个，车辆 M 个` 再正式启动。

管理后台默认只绑定 `127.0.0.1:39314`；需要远端访问时：

```powershell
.\Server.exe ... --admin-bind 0.0.0.0 --admin-token "至少8位强令牌"
```

或在 ServerManager 勾选“允许远程管理（需 Token）”。浏览器访问
`http://服务器IP:39314/`，会跳到登录页；输入 AdminToken 后使用 Cookie 会话。

- 非回环绑定**必须**配置 AdminToken，否则管理接口拒绝启动；
- 防火墙需要额外放行管理端口（ServerManager 的“复制防火墙命令”会包含）；
- 管理后台是 HTTP，不是 HTTPS；公网使用时建议限制来源 IP，或只用 SSH/VPN 隧道。
- `/?token=xxx` 也可以直接打开并自动写入 Cookie；API 也支持 `Authorization: Bearer xxx`。

---

### 5.1 单端口模式（防火墙只允许一个端口号）

如果托管平台/防火墙只能开放**一个端口号**，使用：

```powershell
.\Server.exe --data-dir . --pin .\KartRider.pin --single-port --disable-p2p
```

或 ServerManager 勾选“单端口模式”。

- 只监听 `TCP 39311` 和 `UDP 39311`（同一个端口号，两种协议都需要放开）；
- 不再监听 `UDP 39312`（P2P）和 `TCP 39313`（Messenger）；
- 登录、频道、房间、对局 UDP 都走主端口；服务端强制中继；
- **聊天/好友等 Messenger 功能不可用**（客户端连接聊天端口会失败，但核心对局路径不受影响）；
- 防火墙脚本加 `-SinglePort` 只放行主端口：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1 -SinglePort
  ```

限制：这要求平台同时允许 **TCP 和 UDP** 的同一个端口号。如果只能开放“一个 TCP 端口”或
“一个 UDP 端口”，游戏无法正常运行（客户端登录需要 TCP，对局需要 UDP）。

> 单端口模式是兼容模式，建议先用 2 个客户端验证登录/房间/开局；如果客户端拒绝连接或
> 登录后卡住，需要回到多端口模式。

---

## 6. 配置文件

客户端与服务端共用同目录的 `Profile/Settings.json`（本机开服方便）；远程部署建议把
`Server.exe` 放在自己的目录，避免和客户端设置互相覆盖。

常用字段：

| 字段 | 说明 |
|---|---|
| `ServerIP` | 客户端连接目标；服务端仅作兜底公告地址 |
| `ServerPort` | 默认 39311；Msgr=+2，P2P=+1 |
| `AutoStartServer` | 客户端在本机地址模式下自动拉起 Server.exe |
| `ServerExePath` | Server.exe 路径（空=启动器同目录） |
| `DisableP2P` | 强制 UDP 中继；虚拟局域网/NAT 默认 true |
| `SinglePort` | 单端口模式；只监听 TCP/UDP 主端口，聊天/好友不可用 |
| `AdvertiseMode` | `local`（默认）/`fixed`/`any` |
| `AdvertiseIP` | fixed 模式的公网公告 IP |
| `RelayAdvertise` | IPv6 relay 公告地址（通常 127.0.0.1） |
| `GameDataDir` | 服务端数据根目录（也可用 `--data-dir`） |
| `AdminPort` / `AdminToken` | 管理接口端口/令牌 |
| `AdminBind` | 管理接口绑定地址；默认 `127.0.0.1`，远端访问用 `0.0.0.0`（必须有 Token） |
| `SelfUpdate` | 启动器自身从 GitHub 更新；私服构建默认 false，避免覆盖定制版 |
| `AutoUpdate` | 自更新发现新版本时是否静默（仅在 `SelfUpdate=true` 时有效） |

---

## 7. 常见问题

**服务端启动即退出**
- 日志提示找不到 `KartRider.pin`：用 `--pin` 指定或复制到数据目录；
- 找不到 `Data` / "未找到任何 .lpk"：`--data-dir` 指向含 `Data` 的客户端目录；
- 端口被占用：换 `--port` 或停止旧进程；
- `Profile`/`Logs` 不可写：不要把服务端放在只读目录（如 Program Files）。

**客户端连不上**
- 双方是否在同一个 UU/N2N 房间；
- 服务端是否放行 TCP+UDP 39311–39313（`profile=any`）；
- 客户端填的是否是服务端虚拟网卡 IP（不是 192.168 物理网卡）；
- 8 秒左右无响应通常是防火墙/不同房间；
- 版本不一致：服务端和客户端使用同一份 `KartRider.pin`。

**本机开服时提示找不到 Server.exe**
- 把 `Server.exe` 放到 `Launcher.exe` 同目录，或设置 `ServerExePath`；
- 发布脚本 `scripts/publish.ps1` 会自动把 Server.exe 放进 Launcher 目录。

**改了"强制中继/自动开服"没生效**
- 自动开服只在 `ServerIP` 为本机地址（回环或本机网卡/虚拟网卡 IP）时生效；
- `DisableP2P` 变更需要重启服务端进程。

**版本不一致但服务端没配补丁源**
- 服务端 `Settings.json` 的 `PatchUrl` 为空时，客户端无法自动更新，会提示手动复制同版本客户端；
- 建议服务端和所有客户端使用同一份 `KartRider.pin`/游戏版本；需要自动更新时给服务端配置
  `PatchUrl`（指向 `NT.txf` 所在的 HTTP 目录）。

**启动器被上游版本覆盖**
- 私服构建默认 `SelfUpdate=false`，不会从 yanygm 仓库拉取 Launcher.exe；
- 如果手动改成 true，请确认你知道这会拉取上游程序集。

**管理后台打不开**
- 默认只绑 `127.0.0.1:39314`；确认 `--admin-port` 未被改为 0，且本机访问。

---

## 8. 备份与迁移

- 备份整个 `Profile/`：玩家档案、封禁、兑换码、门牌等都在里面；
- `Data/` 和 `KartRider.pin` 只需与客户端版本保持一致，升级前先备份 `Profile/`；
- 迁移服务器：复制 `Server.exe`、`Profile/`、`Data/`、`KartRider.pin` 即可。

---

## 9. 已知限制

- 当前服务端仍引用 WinForms 程序集（大量 Packet 文件残留 using），只能在 Windows 上运行；
  阶段 2 清理后可改为 `net8.0` 跨平台。
- 服务端需要一份客户端 `Data`，不能只放一个 exe。
- 真实跨机 UU/N2N、公网 NAT、MTU 分片需要在有条件时做一次外部补测；
  单机可验证进程分离、回环/LAN IP、虚拟网卡监听、防火墙规则和错误路径。
- 本项目为客户端修改/私服方案，请仅在朋友间或小范围使用，自行评估游戏版权/服务条款风险。
