# Compila GhostHost.dll y genera los parcheadores autocontenidos (Linux y Windows) en .\dist
# Compiles GhostHost.dll and builds the self-contained patchers (Linux and Windows) into .\dist
#
# Uso / Usage:   .\build.ps1 C:\ruta\a\tu\servidor
#   (carpeta con TerrariaServer.exe y FNA.dll, version 1.4.6.2 / folder with TerrariaServer.exe and FNA.dll, v1.4.6.2)
param([Parameter(Mandatory = $true, Position = 0)][string]$ServerDir)

$ErrorActionPreference = 'Stop'
$ServerDir = (Resolve-Path -LiteralPath $ServerDir).Path.TrimEnd('\', '/')
if (-not (Test-Path -LiteralPath (Join-Path $ServerDir 'TerrariaServer.exe'))) {
    throw "No hay TerrariaServer.exe en $ServerDir / TerrariaServer.exe not found in $ServerDir"
}
$here = $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Run([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "Fallo / Failed: $what (codigo / code $LASTEXITCODE)" }
}

$build = Join-Path $here 'build'
$dist  = Join-Path $here 'dist'
foreach ($d in $build, $dist) { if (Test-Path -LiteralPath $d) { Remove-Item -Recurse -Force -LiteralPath $d } }
New-Item -ItemType Directory -Path $build, $dist | Out-Null

$ghDir = Join-Path $build 'ghosthost'
Run 'GhostHost' { dotnet build (Join-Path $here 'src/GhostHost/GhostHost.csproj') -c Release "-p:ServerDir=$ServerDir" -o $ghDir }

foreach ($rid in 'linux-x64', 'win-x64') {
    $out = Join-Path $build $rid
    Run "Patcher $rid" {
        dotnet publish (Join-Path $here 'src/Patcher/Patcher.csproj') -c Release -r $rid --self-contained true `
            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
            "-p:GhostHostDll=$(Join-Path $ghDir 'GhostHost.dll')" -o $out
    }
}

Copy-Item (Join-Path $build 'linux-x64/ghosthost-patcher')   (Join-Path $dist 'ghosthost-patcher-linux-x64')
Copy-Item (Join-Path $build 'win-x64/ghosthost-patcher.exe') (Join-Path $dist 'ghosthost-patcher-win-x64.exe')

$sums = Get-ChildItem -LiteralPath $dist -File | Where-Object Name -ne 'SHA256SUMS' | Sort-Object Name | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLower(), $_.Name
}
Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS') -Value $sums -Encoding ascii
Get-ChildItem -LiteralPath $dist | Format-Table Name, Length -AutoSize
