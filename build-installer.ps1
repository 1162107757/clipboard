param(
    [string]$Version = "0.2.3"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$publishDirectory = Join-Path $root "artifacts\publish\win-x64"
$installerScript = Join-Path $root "Installer\ClipFlow.iss"
$innoCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)
$innoCompiler = $innoCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $innoCompiler) {
    throw "Inno Setup compiler was not found."
}

$env:DOTNET_CLI_HOME = Join-Path $root ".dotnet-home"
$env:APPDATA = Join-Path $root ".appdata"
$env:LOCALAPPDATA = Join-Path $root ".localappdata"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

dotnet publish (Join-Path $root "ClipFlow\ClipFlow.csproj") `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --configfile (Join-Path $root "NuGet.Publish.Config") `
    --output $publishDirectory `
    -p:Version=$Version `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    throw "ClipFlow publish failed with exit code $LASTEXITCODE."
}

& $innoCompiler "/DMyAppVersion=$Version" $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Installer build failed with exit code $LASTEXITCODE."
}

Write-Output "Installer created: $(Join-Path $root "artifacts\installer\ClipFlow-Setup-$Version-win-x64.exe")"
