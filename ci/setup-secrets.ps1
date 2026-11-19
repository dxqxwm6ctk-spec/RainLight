# Adds all secrets the iOS workflow needs to your GitHub repo (run it yourself, once).
# Requirements: GitHub CLI (winget install GitHub.cli) and `gh auth login`.
# Usage (from the project folder):  powershell -ExecutionPolicy Bypass -File ci\setup-secrets.ps1 -Repo owner/repo

param([Parameter(Mandatory = $true)][string]$Repo)
$ErrorActionPreference = 'Stop'

gh auth status | Out-Null
if (-not $?) { throw "Run 'gh auth login' first." }

function Set-Secret($name, $value) {
    if ([string]::IsNullOrWhiteSpace($value)) { throw "$name is empty" }
    $value | gh secret set $name --repo $Repo
    if (-not $?) { throw "Failed to set $name" }
    Write-Host "OK  $name" -ForegroundColor Green
}

Write-Host "`n--- Apple (App Store Connect > Users and Access > Integrations > App Store Connect API) ---"
$teamId   = Read-Host "Apple Team ID (developer.apple.com > Membership, 10 chars)"
$keyId    = Read-Host "API Key ID"
$issuerId = Read-Host "Issuer ID"
$p8Path   = Read-Host "Path to AuthKey_XXXX.p8"

Write-Host "`n--- Unity ---"
$ulfDefault = "C:\ProgramData\Unity\Unity_lic.ulf"
$ulfPath  = Read-Host "Path to Unity license file [$ulfDefault]"
if ([string]::IsNullOrWhiteSpace($ulfPath)) { $ulfPath = $ulfDefault }
$unityEmail = Read-Host "Unity account email"
$sec = Read-Host "Unity account password" -AsSecureString
$unityPass = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec))

Set-Secret APPLE_TEAM_ID  $teamId.Trim()
Set-Secret ASC_KEY_ID     $keyId.Trim()
Set-Secret ASC_ISSUER_ID  $issuerId.Trim()
Set-Secret ASC_KEY_P8     (Get-Content -Raw $p8Path)
Set-Secret UNITY_LICENSE  (Get-Content -Raw $ulfPath)
Set-Secret UNITY_EMAIL    $unityEmail.Trim()
Set-Secret UNITY_PASSWORD $unityPass

Write-Host "`nAll secrets set. Start the build: gh workflow run ios-appstore.yml --repo $Repo"
