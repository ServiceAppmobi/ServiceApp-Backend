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
$webConfigPath = Join-Path $PackageTmp "Web.config"
$webConfig = Get-Content $webConfigPath -Raw
if ($webConfig -match "__[A-Z_]+__") { throw "Web.config still contains placeholders - secrets were not injected by the build" }
# MSBuild PackageTmp tokenizes connection strings as $(..._Web.config Connection String_0).
# A plain-zip deploy leaves those tokens literal, which breaks SQL/CRM at runtime.
if ($webConfig -match '\$\([^)]*Web\.config[^)]*\)') { throw "Web.config contains MSDeploy parameterization tokens - publish to a folder and package that output, not PackageTmp" }
[xml]$config = Get-Content $webConfigPath
foreach ($item in $config.configuration.connectionStrings.add) {
  if ([string]::IsNullOrWhiteSpace($item.connectionString)) { throw "Empty connection string in Web.config: $($item.name)" }
}
foreach ($key in @("Stripe_Account","Stripe_Webhook_Secret","GoogleAPIkey","TwilioAuthToken","GeminiApiKey","EmailSenderPassword")) {
  $setting = $config.configuration.appSettings.add | Where-Object { $_.key -eq $key }
  if ($null -eq $setting -or [string]::IsNullOrWhiteSpace($setting.value)) { throw "Missing or empty appSetting in Web.config: $key - GitHub secret was not injected" }
}
$stage = Join-Path $env:TEMP ("eb-stage-" + [guid]::NewGuid())
New-Item -ItemType Directory $stage | Out-Null
Compress-Archive -Path (Join-Path $PackageTmp "*") -DestinationPath (Join-Path $stage "site.zip")
Copy-Item (Join-Path $PSScriptRoot "aws-windows-deployment-manifest.json") $stage
$ebext = Join-Path $PSScriptRoot ".ebextensions"
if (Test-Path $ebext) { Copy-Item $ebext $stage -Recurse }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $Out -Force
Write-Host "EB bundle ready: $Out (manifest + site.zip + .ebextensions)"
