<#
Builds both release packages into publish/dist:
  *-win-x64-standalone.zip  .NET runtime inside the .exe + official PawnIO setup
  *-win-x64.zip             .exe only (.NET 10 Desktop Runtime and PawnIO are installed separately)
Works in Windows PowerShell 5.1 and PowerShell 7.
#>
param([string]$Version)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$root = Split-Path $PSScriptRoot
$name = 'SteelSeriesEngine.ResourceMonitor'
$project = Join-Path $root "src/$name.App/$name.App.csproj"
$publish = Join-Path $root 'publish'
$dist = Join-Path $publish 'dist'

if (-not $Version) { $Version = "dev-$(git -C $root rev-parse --short=7 HEAD)" }
$pawnIoVersion = dotnet msbuild $project -getProperty:PawnIoVersion
$pawnIoSha256 = dotnet msbuild $project -getProperty:PawnIoSetupSha256

function Publish-App([string]$Folder, [string[]]$Options) {
    if (Test-Path $Folder) { Remove-Item $Folder -Recurse -Force }
    dotnet publish $project -c Release -r win-x64 -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $Folder --nologo -v q @Options
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $LASTEXITCODE" }
    Copy-Item (Join-Path $root 'LICENSE.txt') $Folder
}

$full = Join-Path $publish 'win-x64-standalone'
$light = Join-Path $publish 'win-x64-framework-dependent'
Publish-App $full @('--self-contained', 'true', '-p:IncludeNativeLibrariesForSelfExtract=true')
Publish-App $light @('--self-contained', 'false')

# PawnIO: official signed setup, unmodified (its author allows redistribution in that form)
$cache = Join-Path $publish "cache/pawnio-$pawnIoVersion"
$setup = Join-Path $cache 'PawnIO_setup.exe'
if (-not (Test-Path $setup)) {
    New-Item -ItemType Directory -Force $cache | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest "https://github.com/namazso/PawnIO.Setup/releases/download/$pawnIoVersion/PawnIO_setup.exe" -OutFile $setup -UseBasicParsing
}
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $pawnIoSha256) { throw "Unexpected SHA-256 of $setup" }
Copy-Item $setup $full
@"
PawnIO_setup.exe is the official, unmodified setup of the PawnIO driver $pawnIoVersion,
Copyright (C) namazso, https://pawnio.eu/
It is a separate program with its own terms. Driver source code (GPL-2.0-or-later):
https://github.com/namazso/PawnIO
The driver is optional: it is needed only for CPU temperature, CPU power and motherboard sensors.
"@ | Out-File (Join-Path $full 'PawnIO-NOTICE.txt') -Encoding ascii

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory $dist | Out-Null
Compress-Archive "$full/*" "$dist/$name-$Version-win-x64-standalone.zip"
Compress-Archive "$light/*" "$dist/$name-$Version-win-x64.zip"
Get-ChildItem $dist -Filter *.zip | ForEach-Object {
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
} | Out-File "$dist/SHA256SUMS.txt" -Encoding ascii
Get-ChildItem $dist | Select-Object Name, Length
