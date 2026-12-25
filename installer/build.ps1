$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csproj = Join-Path $root 'agent\PcRemote.Agent\PcRemote.Agent.csproj'

$iscc = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Nem találom az Inno Setup 6 ISCC.exe-t (%LOCALAPPDATA%\Programs\Inno Setup 6 vagy Program Files).' }

$version = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '1.0.0' }

Write-Host "1/2 Az ügynök kiadott változata ($version)…"
dotnet publish $csproj -p:PublishProfile=Release
if ($LASTEXITCODE -ne 0) { throw 'A dotnet publish sikertelen.' }

Write-Host '2/2 A telepítő fordítása…'
& $iscc "/DAppVersion=$version" (Join-Path $PSScriptRoot 'PcRemote.iss')
if ($LASTEXITCODE -ne 0) { throw 'Az Inno Setup fordítása sikertelen.' }

Write-Host "Kész: $(Join-Path $PSScriptRoot "Output\PcRemoteSetup-$version.exe")"
