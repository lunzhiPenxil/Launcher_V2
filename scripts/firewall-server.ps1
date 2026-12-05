<#
.SYNOPSIS
    为 KartRider 独立服务端放行 Windows 防火墙入站端口。

.DESCRIPTION
    默认放行 TCP/UDP 39311-39313，仅允许指定虚拟局域网/局域网网段访问。
    适用于 UU 云联机（虚拟网卡 UU Lanplay，通常 172.16.0.0/12）、
    EasyN2N（如 10.10.10.0/24）、ZeroTier/Tailscale 等。

    必须以管理员身份运行 PowerShell。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1
    powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1 -RemoteIP 10.10.10.0/24
    powershell -ExecutionPolicy Bypass -File .\scripts\firewall-server.ps1 -Remove
#>
param(
    [int]$PortBase = 39311,
    [string]$RemoteIP = "172.16.0.0/12",
    [switch]$SinglePort,
    [switch]$Remove
)

$ErrorActionPreference = "Stop"
$portRange = if ($SinglePort) { "$PortBase" } else { "$PortBase-$($PortBase + 2)" }

$rules = @(
    @{ Name = "KartRider Server TCP"; Protocol = "TCP" },
    @{ Name = "KartRider Server UDP"; Protocol = "UDP" }
)

if ($Remove) {
    foreach ($rule in $rules) {
        Write-Host "删除规则: $($rule.Name)"
        netsh advfirewall firewall delete rule name="$($rule.Name)" | Out-Null
    }
    Write-Host "完成。"
    exit 0
}

foreach ($rule in $rules) {
    Write-Host "添加规则: $($rule.Name) ($($rule.Protocol) $portRange <- $RemoteIP)"
    netsh advfirewall firewall delete rule name="$($rule.Name)" 2>$null | Out-Null
    netsh advfirewall firewall add rule `
        name="$($rule.Name)" `
        dir=in action=allow `
        protocol=$($rule.Protocol) `
        localport=$portRange `
        remoteip=$RemoteIP `
        profile=any | Out-Null
}

Write-Host ""
Write-Host "已放行 TCP/UDP $portRange（来源 $RemoteIP，配置 profile=any）。"
Write-Host "如果队友仍然连不上，请确认："
Write-Host "  1. 双方在同一个 UU/N2N 虚拟局域网房间；"
Write-Host "  2. 客户端填写的是服务端虚拟网卡 IP（如 172.19.x.x / 10.10.10.x）；"
Write-Host "  3. 服务端控制台显示监听成功。"
Write-Host "移除规则：powershell -ExecutionPolicy Bypass -File $PSCommandPath -Remove"
