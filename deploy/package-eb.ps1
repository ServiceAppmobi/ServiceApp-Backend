# Build an Elastic Beanstalk Windows source bundle from the build-backend.yml artifact.
# Usage: .\package-eb.ps1 -PackageTmp <path-to-extracted-artifact> [-Out serviceapp-eb.zip]
param(
  [Parameter(Mandatory=$true)][string]$PackageTmp,
  [string]$Out = "serviceapp-eb.zip"
)
$ErrorActionPreference = "Stop"
foreach ($required in @("Web.config","Global.asax","bin","Areas\api\Receptionist\TwilioMediaStreamHandler.ashx")) {
  if (-not (Test-Path (Join-Path $PackageTmp $required))) { throw "Missing in PackageTmp: $required" }
}
$webConfig = Get-Content (Join-Path $PackageTmp "Web.config") -Raw
if ($webConfig -match "__[A-Z_]+__") { throw "Web.config still contains placeholders - secrets were not injected by the build" }
$stage = Join-Path $env:TEMP ("eb-stage-" + [guid]::NewGuid())
New-Item -ItemType Directory $stage | Out-Null
Compress-Archive -Path (Join-Path $PackageTmp "*") -DestinationPath (Join-Path $stage "site.zip")
Copy-Item (Join-Path $PSScriptRoot "aws-windows-deployment-manifest.json") $stage
$ebext = Join-Path $PSScriptRoot ".ebextensions"
if (Test-Path $ebext) { Copy-Item $ebext $stage -Recurse }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $Out -Force
Write-Host "EB bundle ready: $Out (manifest + site.zip + .ebextensions)"
