# KeyFlow 自签名脚本（本机用）
# 作用：没有证书就建一张（3 年、仅代码签名用途），把公钥证书导入本机信任链，
#       然后给 exe 签名。私钥始终留在当前用户的证书存储里（Cert:\CurrentUser\My），不导出。
#
# 用法：
#   powershell -ExecutionPolicy Bypass -File sign.ps1            # 签默认的 KeyFlow.exe
#   powershell -ExecutionPolicy Bypass -File sign.ps1 -Exe x.exe # 签别的文件
#   powershell -ExecutionPolicy Bypass -File sign.ps1 -NewCert   # 强制重造一张

param(
    [string]$Exe = "",
    [switch]$NewCert,
    [string]$Subject = "CN=KeyFlow Self-Signed",
    [string]$TimestampServer = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Definition
if ([string]::IsNullOrEmpty($Exe)) { $Exe = Join-Path $here "KeyFlow.exe" }
if (-not (Test-Path $Exe)) { Write-Host "[x] 找不到文件: $Exe" -ForegroundColor Red; exit 1 }

$certDir = Join-Path $here "certs"
if (-not (Test-Path $certDir)) { New-Item -ItemType Directory -Path $certDir | Out-Null }
$cerPath = Join-Path $certDir "KeyFlow-CodeSigning.cer"

function Get-SigningCert {
    Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $Subject -and $_.HasPrivateKey } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1
}

$cert = $null
if (-not $NewCert) { $cert = Get-SigningCert }

if ($null -eq $cert) {
    Write-Host "[*] 正在生成自签名代码签名证书（3 年有效期）..."
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -CertStoreLocation Cert:\CurrentUser\My `
        -KeyUsage DigitalSignature `
        -KeyExportPolicy Exportable `
        -NotAfter (Get-Date).AddYears(3) `
        -TextExtension @(
            "2.5.29.37={text}1.3.6.1.5.5.7.3.3",   # 仅代码签名 EKU，不给 Server Auth
            "2.5.29.19={text}"                      # CA=false
        )
    if ($null -eq $cert) { Write-Host "[x] 证书生成失败" -ForegroundColor Red; exit 1 }
    Write-Host ("[+] 证书已生成: " + $cert.Thumbprint)
}

# 导出公钥证书（只含公钥，可以安全分发）
Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
Write-Host ("[+] 公钥证书: " + $cerPath)

# 导入本机信任链：受信任的根 + 受信任的发布者（当前用户范围，不需要管理员）
foreach ($storeName in @("Root", "TrustedPublisher")) {
    $store = "Cert:\CurrentUser\$storeName"
    $exist = Get-ChildItem $store | Where-Object { $_.Thumbprint -eq $cert.Thumbprint }
    if ($null -eq $exist) {
        Import-Certificate -FilePath $cerPath -CertStoreLocation $store | Out-Null
        Write-Host ("[+] 已导入 " + $storeName)
    } else {
        Write-Host ("[=] 已在 " + $storeName + " 里，跳过")
    }
}

# 签名
Write-Host ("[*] 正在签名: " + $Exe)
$sig = $null
try {
    $sig = Set-AuthenticodeSignature -FilePath $Exe -Certificate $cert -TimestampServer $TimestampServer -HashAlgorithm SHA256
} catch {
    Write-Host ("[!] 带时间戳签名失败（可能没网）: " + $_.Exception.Message) -ForegroundColor Yellow
    $sig = Set-AuthenticodeSignature -FilePath $Exe -Certificate $cert -HashAlgorithm SHA256
}

if ($null -eq $sig -or $sig.Status -ne "Valid") {
    Write-Host ("[x] 签名未通过: " + ($(if ($null -eq $sig) { "无结果" } else { $sig.Status }))) -ForegroundColor Red
    exit 1
}

Write-Host ("[ok] 签名完成，状态: " + $sig.Status) -ForegroundColor Green
Write-Host ("     发布者: " + $sig.SignerCertificate.Subject)
Write-Host "注意：自签名只对本机生效；发给别人仍需对方导入 certs\KeyFlow-CodeSigning.cer，且 SmartScreen 可能照样提示。"
