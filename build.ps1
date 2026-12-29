$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
    throw '找不到 .NET Framework 4.x 的 csc.exe'
}

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$source = Join-Path $root 'src\PeripheralBattery.cs'
$icon = Join-Path $root 'assets\外设电量.ico'
$exe = Join-Path $dist '外设电量.exe'

& $csc /nologo /target:winexe "/out:$exe" "/win32icon:$icon" /r:System.Windows.Forms.dll /r:System.Drawing.dll $source
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码 $LASTEXITCODE"
}

Copy-Item -LiteralPath $icon -Destination $dist -Force
Copy-Item -LiteralPath (Join-Path $root 'docs\使用说明.txt') -Destination $dist -Force
Write-Host "构建完成: $exe"