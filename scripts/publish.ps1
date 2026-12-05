<#
.SYNOPSIS
    构建 Launcher.exe / Server.exe 的 Windows 发布目录。

.DESCRIPTION
    输出：
      dist/Launcher/Launcher.exe        客户端启动器
      dist/Launcher/Server.exe          同目录服务端（本机开服时自动拉起）
      dist/Launcher/ServerManager.exe   同目录图形管理器
      dist/Server/Server.exe            仅服务端（远程部署时复制此目录 + Data/PIN）
      dist/Server/ServerManager.exe     图形管理器（启动/停止/状态/日志）

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\publish.ps1
#>
param(
    [string]$OutDir = "dist",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    if (Test-Path $OutDir) {
        Remove-Item $OutDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $OutDir | Out-Null

    $selfContainedArg = if ($SelfContained) { "true" } else { "false" }
    if ($SelfContained) {
        Write-Host "使用 self-contained 发布：目标机无需安装 .NET 运行时（体积更大）"
    }

    Write-Host "发布客户端 -> $OutDir/Launcher"
    dotnet publish Launcher.csproj `
        --runtime $Runtime `
        --configuration Release `
        --self-contained $selfContainedArg `
        -p:PublishSingleFile=true `
        -p:AssemblyName=Launcher `
        -o "$OutDir/Launcher"

    Write-Host "发布服务端 -> $OutDir/Server"
    dotnet publish KartRider.Server/KartRider.Server.csproj `
        --runtime $Runtime `
        --configuration Release `
        --self-contained $selfContainedArg `
        -p:PublishSingleFile=true `
        -p:AssemblyName=Server `
        -o "$OutDir/Server"

    Write-Host "发布服务端管理器 -> $OutDir/Server"
    dotnet publish KartRider.ServerManager/KartRider.ServerManager.csproj `
        --runtime $Runtime `
        --configuration Release `
        --self-contained $selfContainedArg `
        -p:PublishSingleFile=true `
        -p:AssemblyName=ServerManager `
        -o "$OutDir/Server"

    Write-Host "发布玩家分发版 -> $OutDir/LauncherClient"
    dotnet publish KartRider.ClientLauncher/KartRider.ClientLauncher.csproj `
        --runtime $Runtime `
        --configuration Release `
        --self-contained $selfContainedArg `
        -p:PublishSingleFile=true `
        -p:AssemblyName=LauncherClient `
        -o "$OutDir/LauncherClient"

    Copy-Item "$OutDir/Server/Server.exe" "$OutDir/Launcher/Server.exe" -Force
    Copy-Item "$OutDir/Server/ServerManager.exe" "$OutDir/Launcher/ServerManager.exe" -Force

    Write-Host ""
    Write-Host "完成："
    Write-Host "  本机/虚拟局域网开服: $OutDir/Launcher（Launcher.exe + Server.exe + ServerManager.exe 同目录）"
    Write-Host "  远程服务端部署:      $OutDir/Server（复制 Data、KartRider.pin、可写 Profile 后运行 Server.exe 或 ServerManager.exe）"
    Write-Host "  玩家客户端分发:      $OutDir/LauncherClient/LauncherClient.exe（放到游戏目录，配 LauncherClient.json）"
    Write-Host "  客户端单独分发:      只取 $OutDir/Launcher/Launcher.exe（带服务端管理功能）"
}
finally {
    Pop-Location
}
