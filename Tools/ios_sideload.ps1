# Builds Rainlight for iPhone so it can be installed with Sideloadly.
#   1. Unity (this PC) exports the Xcode project  -> build\iOS
#   2. It is packed and attached to a GitHub release on the RainLight repo
#   3. The "iOS -> unsigned IPA (Sideloadly)" workflow compiles it on a Mac runner
#      and attaches Rainlight.ipa to the same release.
# Needs: Unity iOS Build Support module, the GitHub CLI signed in. Close Unity first.
param(
    [string]$Repo = "dxqxwm6ctk-spec/RainLight",
    [string]$Tag = "ios-test",
    [switch]$SkipUnity
)
$ErrorActionPreference = "Stop"
$project = Split-Path $PSScriptRoot -Parent
$unity = "C:\Program Files\Unity\Hub\Editor\6000.5.0f1-x86_64\Editor\Unity.exe"
$out = Join-Path $project "build\iOS"
$log = Join-Path $project "Builds\unity_ios.log"

if (-not $SkipUnity) {
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    Write-Host "Exporting the Xcode project with Unity (this can take a while the first time)..."
    $p = Start-Process $unity -ArgumentList "-projectPath `"$project`" -buildTarget iOS -executeMethod CIBuild.BuildIOSSideload -logFile `"$log`"" -PassThru
    $p.WaitForExit()
    if (-not (Test-Path (Join-Path $out "Unity-iPhone.xcodeproj"))) { throw "Unity did not produce an Xcode project - see $log" }
}

Write-Host "Packing..."
$tgz = Join-Path $project "build\xcode-project.tgz"
if (Test-Path $tgz) { Remove-Item $tgz -Force }
tar -czf $tgz -C (Join-Path $project "build") iOS
Write-Host ("Packed {0:N0} MB" -f ((Get-Item $tgz).Length / 1MB))

gh release view $Tag -R $Repo *> $null
if ($LASTEXITCODE -ne 0) { gh release create $Tag -R $Repo --prerelease --title "iPhone test build" --notes "Unsigned build for Sideloadly. Rainlight.ipa appears here when the workflow finishes." }
gh release upload $Tag $tgz --clobber -R $Repo
gh workflow run ios-sideload.yml -R $Repo -f release=$Tag
Write-Host "Started the build on GitHub. The .ipa will be attached to release '$Tag'."
