param(
    [string]$UnityEditorPath = "",
    [string]$ProjectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path,
    [string]$Destination = "",
    [string]$ExpectedCommit = ""
)

$ErrorActionPreference = "Stop"
$ProjectPath = (Resolve-Path $ProjectPath).Path
if ([string]::IsNullOrWhiteSpace($Destination)) {
    $Destination = Join-Path $ProjectPath "artifacts\visual\morphology-windows"
}
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$Destination = (Resolve-Path $Destination).Path

if ([string]::IsNullOrWhiteSpace($UnityEditorPath)) {
    $versionLine = Select-String -Path (Join-Path $ProjectPath "ProjectSettings\ProjectVersion.txt") -Pattern "^m_EditorVersion:"
    if (-not $versionLine) { throw "Cannot read the Unity Editor version from ProjectSettings\ProjectVersion.txt." }
    $version = ($versionLine.Line -split ":", 2)[1].Trim()
    $UnityEditorPath = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
}
if (-not (Test-Path -LiteralPath $UnityEditorPath -PathType Leaf)) {
    throw "Unity Editor not found: $UnityEditorPath"
}

$buildDirectory = Join-Path $Destination "build"
$captureDirectory = Join-Path $Destination "capture"
New-Item -ItemType Directory -Force -Path $buildDirectory, $captureDirectory | Out-Null
$playerPath = Join-Path $buildDirectory "EVOLUTION.exe"
$buildLog = Join-Path $Destination "unity-build.log"
$playerLog = Join-Path $Destination "player.log"

$head = (& git -C $ProjectPath rev-parse HEAD 2>$null)
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($head)) {
    throw "ProjectPath must be a Git checkout so the screenshot evidence can be tied to source."
}
$head = $head.Trim()
$tree = (& git -C $ProjectPath rev-parse "HEAD^{tree}").Trim()
if ([string]::IsNullOrWhiteSpace($ExpectedCommit)) { $ExpectedCommit = $head }
if ($ExpectedCommit -ne $head) { throw "ExpectedCommit does not match the checked-out source commit." }

$env:EVOLUTION_PREVIEW_SHA = $ExpectedCommit
$env:EVOLUTION_BUILD_COMMIT = $head
$env:EVOLUTION_BUILD_TREE = $tree

Write-Host "Building Windows morphology-capture player from $head"
& $UnityEditorPath -batchmode -quit -projectPath $ProjectPath -executeMethod Evolution.Editor.ContinuousIntegration.BuildWindows -customBuildPath $playerPath -logFile $buildLog
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $playerPath -PathType Leaf)) {
    throw "Windows player build failed. See $buildLog"
}

Write-Host "Capturing all eight live organisms in world view and microscope"
& $playerPath -popupwindow -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -evolution-morphology-preview $captureDirectory -logFile $playerLog
if ($LASTEXITCODE -ne 0) { throw "Morphology capture player failed. See $playerLog" }

$manifestPath = Join-Path $captureDirectory "morphology.json"
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    throw "Morphology evidence file was not created. See $playerLog"
}
$evidence = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$frames = @($evidence.frames)
if ($evidence.commit -ne $ExpectedCommit -or $evidence.sourceCommit -ne $head -or $evidence.sourceTree -ne $tree) {
    throw "Screenshot evidence does not match the checked-out source."
}
if ($evidence.width -ne 1920 -or $evidence.height -ne 1080 -or $evidence.overviewFamilies -lt 5 -or $frames.Count -ne 20) {
    throw "The capture is incomplete or has unexpected dimensions."
}
if ($frames[0].visibleBodies -le 0) { throw "The game-world overview contains no rendered organisms." }
for ($i = 1; $i -lt 17; $i += 2) {
    $overview = $frames[$i]
    $microscope = $frames[$i + 1]
    if ($overview.id -le 0 -or $overview.id -ne $microscope.id -or $overview.family -ne $microscope.family -or $overview.tick -ne $microscope.tick -or $overview.pickOwner -ne $overview.id -or $microscope.pickOwner -ne $overview.id -or $overview.file -eq $microscope.file) {
        throw "World/microscope pair failed identity validation at frame index $i."
    }
}
$families = @()
for ($i = 1; $i -lt 17; $i += 2) { $families += $frames[$i].family }
if (@($families | Sort-Object -Unique).Count -ne 8) { throw "Not all eight morphology families were captured." }

$colony = $frames[17]
$rosetteOverview = $frames[18]
$rosetteMicroscope = $frames[19]
if ($colony.file -ne "10-colony.png" -or $colony.colonyCells -lt 4) {
    throw "The live multicellular colony capture is missing."
}
if ($rosetteOverview.file -ne "11-rosette-overview.png" -or $rosetteMicroscope.file -ne "11-rosette-microscope.png" -or $rosetteOverview.id -le 0 -or $rosetteOverview.id -ne $rosetteMicroscope.id -or $rosetteOverview.colonyId -le 0 -or $rosetteOverview.colonyId -ne $rosetteMicroscope.colonyId -or $rosetteOverview.tick -ne $rosetteMicroscope.tick -or $rosetteOverview.largestBondGapDegrees -lt 120 -or $rosetteOverview.largestBondGapDegrees -gt 155) {
    throw "The radial-colony overview/microscope pair failed validation."
}

foreach ($frame in $frames) {
    $png = Join-Path $captureDirectory $frame.file
    if (-not (Test-Path -LiteralPath $png -PathType Leaf)) { throw "Missing screenshot: $png" }
    $bytes = [System.IO.File]::ReadAllBytes($png)
    if ($bytes.Length -lt 1000 -or [BitConverter]::ToString($bytes, 0, 8) -ne "89-50-4E-47-0D-0A-1A-0A") {
        throw "Invalid or empty PNG screenshot: $png"
    }
    $width = [System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes, 16))
    $height = [System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes, 20))
    if ($width -ne 1920 -or $height -ne 1080) { throw "Unexpected screenshot dimensions: $png ($width x $height)" }
}

Write-Host "PASS: eight live morphology families captured in both camera modes."
Write-Host "Screenshots: $captureDirectory"
Write-Host "Evidence: $manifestPath"
