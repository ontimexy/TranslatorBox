$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$winmd = "C:\Windows\System32\WinMetadata"

if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework C# 编译器: $csc"
}

$outExe = Join-Path $root "翻译框.exe"
$iconPath = Join-Path $root "assets\app.ico"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:x64",
    "/out:$outExe",
    "/reference:$fw\System.dll",
    "/reference:$fw\System.Core.dll",
    "/reference:$fw\System.Drawing.dll",
    "/reference:$fw\System.Windows.Forms.dll",
    "/reference:$fw\System.Net.Http.dll",
    "/reference:$fw\System.Web.Extensions.dll",
    "/reference:$fw\System.Runtime.dll",
    "/reference:$fw\System.Threading.Tasks.dll",
    "/reference:$fw\System.Runtime.WindowsRuntime.dll",
    "/reference:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/reference:$winmd\Windows.Foundation.winmd",
    "/reference:$winmd\Windows.Globalization.winmd",
    "/reference:$winmd\Windows.Graphics.winmd",
    "/reference:$winmd\Windows.Media.winmd",
    "/reference:$winmd\Windows.Storage.winmd"
)
if (Test-Path $iconPath) {
    $argsList += "/win32icon:$iconPath"
}
$argsList += $sources

Write-Host "正在编译 翻译框.exe ..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

Write-Host "编译成功: $outExe"
