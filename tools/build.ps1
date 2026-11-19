# Compila o ClubLive.exe com o compilador C# que ja vem no Windows (.NET Framework 4.8).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw 'csc.exe'
$ico = Join-Path $root 'assets\clublive.ico'
$exe = Join-Path $root 'ClubLive.exe'

if (-not (Test-Path $ico)) { & (Join-Path $PSScriptRoot 'make-icon.ps1') }

# fecha o app se estiver aberto, para poder substituir o .exe
Get-Process ClubLive -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

$src = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /platform:anycpu `
    "/out:$exe" "/win32icon:$ico" "/win32manifest:$(Join-Path $root 'src\app.manifest')" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/r:$fw\WPF\UIAutomationClient.dll" "/r:$fw\WPF\UIAutomationTypes.dll" "/r:$fw\WPF\WindowsBase.dll" `
    $src
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao" }
Write-Host "OK: $exe"
