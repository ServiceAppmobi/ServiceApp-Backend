# Build a complete Elastic Beanstalk Windows source bundle from the
# precompiled FileSystem publish output (artifact/RoyalApps), NOT PackageTmp.
# Usage: .\package-eb.ps1 -PackageTmp <publish-folder> [-Out serviceapp-eb.zip]
param(
  [Parameter(Mandatory=$true)][string]$PackageTmp,
  [string]$Out = "serviceapp-eb.zip"
)
$ErrorActionPreference = "Stop"
# Whole-app completeness: precompiled publish must contain compiled resources.
foreach ($required in @("Web.config","Global.asax","bin","Areas\api\Receptionist\TwilioMediaStreamHandler.ashx")) {
  if (-not (Test-Path (Join-Path $PackageTmp $required))) {
    throw "Missing in publish output: $required - publish with /p:PrecompileBeforePublish=true /p:EnableUpdateable=false to a folder"
  }
}
$compiledRes = Test-Path (Join-Path $PackageTmp "bin\app_globalresources.dll")
$resx = @(Get-ChildItem (Join-Path $PackageTmp "App_GlobalResources") -Filter *.resx -ErrorAction SilentlyContinue)
Write-Host "Global resources: compiled=$compiledRes resx=$($resx.Count)"
if (-not $compiledRes -and $resx.Count -lt 1) { throw "Missing global resources: need bin/app_globalresources.dll or App_GlobalResources/*.resx" }
$dlls = @(Get-ChildItem (Join-Path $PackageTmp "bin") -Filter *.dll)
if ($dlls.Count -lt 50) { throw "Suspiciously few DLLs in bin: $($dlls.Count)" }

# Stage a copy so transforms never touch the publish folder.
$tempRoot = if ($env:TEMP) { $env:TEMP } else { [IO.Path]::GetTempPath() }
$stage = Join-Path $tempRoot ("eb-stage-" + [guid]::NewGuid())
$site = Join-Path $stage "site"
New-Item -ItemType Directory $site | Out-Null
Copy-Item (Join-Path $PackageTmp "*") $site -Recurse -Force

# Content placeholders: real cert/Firebase files are restored from live backup
# before deploy; placeholders keep bundle structure complete and API bootable.
$content = Join-Path $site "content"
New-Item -ItemType Directory $content -Force | Out-Null
foreach ($f in @("push-cert-Prop2022.p12","service-firebase.json")) {
  $p = Join-Path $content $f
  if (-not (Test-Path $p)) {
    Set-Content $p "PLACEHOLDER - replace with live file before deploy"
    Write-Warning "Placeholder created: content/$f"
  }
}

$webConfigPath = Join-Path $site "Web.config"
$webConfig = Get-Content $webConfigPath -Raw
if ($webConfig -match "__[A-Z_]+__") { throw "Web.config still contains placeholders - secrets were not injected" }
if ($webConfig -match '\$\([^)]*Web\.config[^)]*\)') { throw "Web.config contains MSDeploy tokens - package publish folder, not PackageTmp" }

[xml]$config = Get-Content $webConfigPath
if ($null -eq $config.configuration) { throw "Web.config missing <configuration>" }
foreach ($item in @($config.configuration.connectionStrings.add)) {
  if ($null -eq $item) { throw "Web.config missing connectionStrings" }
  if ([string]::IsNullOrWhiteSpace($item.connectionString)) { throw "Empty connection string: $($item.name)" }
}
# All keys constructors / features require must exist; secrets must be non-empty.
foreach ($key in @("Stripe_Account","Stripe_Webhook_Secret","GoogleAPIkey","TwilioAuthToken","GeminiApiKey","EmailSenderPassword","googleSenderAuthToken","googleSenderId","apnsEnviroment","apnsCertyficateFilePath","apnsCertyficatePassword","firebaseAppFilePath")) {
  $setting = @($config.configuration.appSettings.add | Where-Object { $_.key -eq $key })[0]
  if ($null -eq $setting) { throw "Missing appSetting in Web.config: $key" }
}
foreach ($key in @("Stripe_Account","Stripe_Webhook_Secret","GoogleAPIkey","TwilioAuthToken","GeminiApiKey","EmailSenderPassword")) {
  $setting = @($config.configuration.appSettings.add | Where-Object { $_.key -eq $key })[0]
  if ($null -eq $setting -or [string]::IsNullOrWhiteSpace($setting.value)) { throw "Empty appSetting: $key - GitHub secret not injected" }
}
# EU production values in bundle regardless of repo CA/dev variant.
$apns = @($config.configuration.appSettings.add | Where-Object { $_.key -eq "apnsEnviroment" })[0]
if ($null -eq $apns) { throw "Missing appSetting in Web.config: apnsEnviroment" }
$apns.SetAttribute("value", "Production")
$systemWeb = $config.configuration.'system.web'
$compilation = if ($null -ne $systemWeb) { @($systemWeb.compilation)[0] } else { $null }
if ($null -ne $compilation) { $compilation.SetAttribute("debug", "false") }
$config.Save($webConfigPath)

Compress-Archive -Path (Join-Path $site "*") -DestinationPath (Join-Path $stage "site.zip")
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }
Copy-Item (Join-Path $scriptRoot "aws-windows-deployment-manifest.json") $stage
$ebext = Join-Path $scriptRoot ".ebextensions"
if (Test-Path $ebext) { Copy-Item $ebext $stage -Recurse }
Compress-Archive -Path (Join-Path $stage "site.zip"),(Join-Path $stage "aws-windows-deployment-manifest.json"),(Join-Path $stage ".ebextensions") -DestinationPath $Out -Force

# Verify bundle contents before anyone deploys it.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$bundle = $null
$bundle = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Out))
try {
  $names = @($bundle.Entries | ForEach-Object { $_.FullName -replace '\\','/' })
  foreach ($required in @("aws-windows-deployment-manifest.json","site.zip")) {
    if ($names -notcontains $required) { throw "Bundle missing: $required" }
  }
  if (-not ($names | Where-Object { $_ -like ".ebextensions/*" })) { throw "Bundle missing .ebextensions" }
  Write-Host "Bundle entries:"; $names | ForEach-Object { Write-Host "  $_" }
} finally { if ($null -ne $bundle) { $bundle.Dispose() } }
$siteZip = $null
$siteZip = [IO.Compression.ZipFile]::OpenRead((Join-Path $stage "site.zip"))
try {
  $siteNames = @($siteZip.Entries | ForEach-Object { $_.FullName -replace '\\','/' })
  foreach ($required in @("Web.config","Global.asax","content/push-cert-Prop2022.p12","content/service-firebase.json")) {
    if ($siteNames -notcontains $required) { throw "site.zip missing: $required" }
  }
  if (-not ($siteNames -contains "bin/app_globalresources.dll") -and -not ($siteNames | Where-Object { $_ -like "App_GlobalResources/*.resx" })) { throw "site.zip missing global resources" }
  $binCount = @($siteNames | Where-Object { $_ -like "bin/*.dll" }).Count
  Write-Host "site.zip verified: $($siteNames.Count) entries, $binCount bin DLLs, app_globalresources present"
} finally { if ($null -ne $siteZip) { $siteZip.Dispose() } }
Write-Host "EB bundle ready and verified: $Out"
