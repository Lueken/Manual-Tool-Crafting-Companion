<#
    Dev loop for the Manual Tool Crafting Companion.

    Builds the mod (Debug) and launches Vintage Story with the build output added on
    top of your normal Mods folder via --addModPath, so the companion runs against your
    full installed pack (MTC + the broken-tool mods) exactly as players would have it.

    Usage:
        .\launch.ps1            # build + launch client
        .\launch.ps1 -NoBuild   # skip the build, just launch the last build
        .\launch.ps1 -Server    # launch the dedicated server instead of the client

    After launch, watch the log for the diagnostic lines:
        [mtccompanion:patch]   applied N Harmony postfix(es) to ManualToolCrafting.
        [mtccompanion:restore] Server: MTC had N ... re-enabled M headless tool recipe(s).
        [mtccompanion:restore] restored outputs (M): tongs, sling, walkingstick, ...
#>

param(
    [switch]$NoBuild,
    [switch]$Server
)

$ErrorActionPreference = 'Stop'
$modDir   = $PSScriptRoot
$modOutput = Join-Path $modDir 'bin\Debug\Mods'

if (-not $env:VINTAGE_STORY) {
    throw 'VINTAGE_STORY is not set. Point it at your Vintage Story install directory.'
}

if (-not $NoBuild) {
    Write-Host '[launch] building (Debug)...' -ForegroundColor Cyan
    dotnet build "$modDir" -c Debug
    if ($LASTEXITCODE -ne 0) { throw "build failed (exit $LASTEXITCODE)" }
}

if (-not (Test-Path (Join-Path $modOutput 'mtccompanion\modinfo.json'))) {
    throw "build output not found at $modOutput — run without -NoBuild first."
}

$exe = if ($Server) { 'VintagestoryServer.exe' } else { 'Vintagestory.exe' }
$exePath = Join-Path $env:VINTAGE_STORY $exe

Write-Host "[launch] starting $exe with companion added on top of your Mods folder..." -ForegroundColor Cyan
& "$exePath" --addModPath "$modOutput"
