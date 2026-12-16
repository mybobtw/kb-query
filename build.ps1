# 建置腳本：產生時間戳記版本號、編譯為 x64、並可對執行檔進行數位簽章（Code Signing）。
# 用法：
#   .\build.ps1                              # 只編譯，不簽章（不會自動挑選憑證存放區內的憑證）
#   .\build.ps1 -Thumbprint <指紋>           # 使用指定憑證簽章（對外發佈請用 CA 核發的程式碼簽署憑證）
#   .\build.ps1 -CreateSelfSigned            # 建立自簽憑證（CurrentUser\My）後簽章，僅供自用／測試
#   .\build.ps1 -TimestampServer <URL>       # 簽章時加上時間戳記（需連網）
param(
    [string]$Thumbprint,
    [switch]$CreateSelfSigned,
    [string]$TimestampServer
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$now = Get-Date
$ver = $now.ToString('yyyyMMdd_HHmmss')
# Win32 檔案版本每段上限 65535：年.月日.時分.秒
$fileVer = '{0}.{1}.{2}.{3}' -f $now.Year, ($now.Month * 100 + $now.Day), ($now.Hour * 100 + $now.Minute), $now.Second

@"
using System.Reflection;
[assembly: AssemblyTitle("Windows KB 更新查詢")]
[assembly: AssemblyProduct("KbQuery_x64")]
[assembly: AssemblyVersion("$fileVer")]
[assembly: AssemblyFileVersion("$fileVer")]
[assembly: AssemblyInformationalVersion("$ver")]
"@ | Set-Content BuildInfo.g.cs -Encoding utf8

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /out:KbQuery_x64.exe `
    /win32icon:app.ico /resource:logo.png,logo.png `
    /r:System.dll /r:System.Core.dll /r:System.Data.dll /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll `
    KbQuery_x64.cs BuildInfo.g.cs
if ($LASTEXITCODE -ne 0) { throw "編譯失敗（csc exit $LASTEXITCODE）" }
Write-Host "編譯完成：KbQuery_x64.exe  版本 $ver"

# ---- 數位簽章 ----
$cert = $null
if ($Thumbprint) {
    $cert = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -ErrorAction SilentlyContinue |
        Where-Object Thumbprint -eq $Thumbprint | Select-Object -First 1
    if (-not $cert) { throw "找不到指紋為 $Thumbprint 的憑證" }
}
elseif ($CreateSelfSigned) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=KbQuery_x64 (self-signed)' `
        -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3)
    Write-Host "已建立自簽憑證：$($cert.Thumbprint)"
}

if (-not $cert) {
    Write-Warning '未簽章：未指定憑證。請以 -Thumbprint 指定 CA 核發的程式碼簽署憑證，或加 -CreateSelfSigned（僅自用）。'
    return
}

$sigArgs = @{ FilePath = 'KbQuery_x64.exe'; Certificate = $cert; HashAlgorithm = 'SHA256' }
if ($TimestampServer) { $sigArgs.TimestampServer = $TimestampServer }
$sig = Set-AuthenticodeSignature @sigArgs
Write-Host "簽章狀態：$($sig.Status)  憑證：$($cert.Subject)"
if ($cert.Subject -like '*self-signed*') {
    Write-Warning '自簽憑證不被其他電腦信任；對外發佈請使用 CA 核發的程式碼簽署憑證。'
}
