# Merge a NEW publish-folder Web.config (base: new Receptionist keys/structure)
# with LIVE secret values preserved from the currently deployed Web.config.
# Run ON the EB instance (SSM PowerShell) or on a machine holding a copy of live Web.config.
# Never prints secret values; only key names and empty/non-empty status.
# Usage: .\merge-live-webconfig.ps1 -NewConfig .\publish\Web.config -LiveConfig C:\inetpub\wwwroot\Web.config -Out .\publish\Web.config
param(
  [Parameter(Mandatory=$true)][string]$NewConfig,
  [Parameter(Mandatory=$true)][string]$LiveConfig,
  [string]$Out = $NewConfig
)
$ErrorActionPreference = "Stop"

# Keys whose values must come from live (secrets / environment-specific), never from repo/CI empties.
$preserveAppSettings = @(
  "Stripe_Account","Stripe_Webhook_Secret","Stripe_Secret_Key","GoogleAPIkey","TwilioAuthToken","TwilioAccountSid",
  "TwilioPhoneNumber","GeminiApiKey","EmailSenderPassword","EmailSenderPasswordLegacy",
  "EmailSenderPasswordLegacy2","ResendApiKey","ResendFrom","googleSenderAuthToken","googleSenderId","apnsEnviroment",
  "apnsCertyficateFilePath","apnsCertyficatePassword","firebaseAppFilePath","HostUrl","Currency",
  "Api-Key","iKey","FacebookAppId","FacebookSecret","FacebookWebAppId","FacebookWebAppSecret",
  "GoogleAppId","GoogleAudience","AppleAudience","BraintreeEnvironment","BraintreeMerchantId",
  "BraintreePublicKey","BraintreePrivateKey","OpenExchangeRateAppId","ValidateApiKey"
)
$requiredAppSettings = @(
  "Stripe_Account","Stripe_Webhook_Secret","GoogleAPIkey","TwilioAuthToken","GeminiApiKey",
  "ResendApiKey","googleSenderAuthToken","googleSenderId","apnsEnviroment",
  "apnsCertyficateFilePath","firebaseAppFilePath"
)

[xml]$new = Get-Content $NewConfig
[xml]$live = Get-Content $LiveConfig

# 1) connectionStrings: take every live value; add live-only entries to new.
foreach ($liveItem in $live.configuration.connectionStrings.add) {
  $target = $new.configuration.connectionStrings.add | Where-Object { $_.name -eq $liveItem.name }
  if ($null -eq $target) {
    $target = $new.CreateElement("add")
    $target.SetAttribute("name", $liveItem.name)
    $new.configuration.connectionStrings.AppendChild($target) | Out-Null
  }
  if (-not [string]::IsNullOrWhiteSpace($liveItem.connectionString) -and
      $liveItem.connectionString -notmatch '\$\([^)]*Web\.config[^)]*\)') {
    $target.SetAttribute("connectionString", $liveItem.connectionString)
    if ($liveItem.providerName) { $target.SetAttribute("providerName", $liveItem.providerName) }
  }
}

# 2) appSettings: preserve listed live values; keep new-only keys (Receptionist) from new;
#    add live-only keys so nothing the old build needed disappears.
foreach ($liveItem in $live.configuration.appSettings.add) {
  $target = $new.configuration.appSettings.add | Where-Object { $_.key -eq $liveItem.key }
  if ($null -eq $target) {
    $target = $new.CreateElement("add")
    $target.SetAttribute("key", $liveItem.key)
    $target.SetAttribute("value", $liveItem.value)
    $new.configuration.appSettings.AppendChild($target) | Out-Null
  } elseif (($preserveAppSettings -contains $liveItem.key) -or
            [string]::IsNullOrWhiteSpace($target.value) -or
            $target.value -eq "REPLACE_ON_SERVER" -or
            $target.value -match "^__[A-Z_]+__$") {
    # Listed keys always come from live. Additionally, a placeholder/empty
    # value in the new (CI artifact) config must NEVER overwrite a live
    # value, for any key - artifacts now ship placeholders only.
    if (-not [string]::IsNullOrWhiteSpace($liveItem.value) -and
        $liveItem.value -ne "REPLACE_ON_SERVER") {
      $target.SetAttribute("value", $liveItem.value)
    }
  }
}

# 3) Guards (same as deploy/package-eb.ps1 PR #10): fail loudly, deploy nothing broken.
$raw = $new.OuterXml
if ($raw -match "__[A-Z_]+__") { throw "Placeholders remain in merged Web.config" }
foreach ($key in @("Api-Key","FacebookSecret","Stripe_Account","TwilioAuthToken")) {
  $setting = $new.configuration.appSettings.add | Where-Object { $_.key -eq $key }
  if ($null -ne $setting -and $setting.value -eq "REPLACE_ON_SERVER") {
    throw "Merged Web.config still has REPLACE_ON_SERVER for $key - live config missing that value; set it on the server, never in repo/CI"
  }
}
if ($raw -match '\$\([^)]*Web\.config[^)]*\)') { throw "MSDeploy tokens remain - new config came from PackageTmp, use publish folder" }
foreach ($item in $new.configuration.connectionStrings.add) {
  if ([string]::IsNullOrWhiteSpace($item.connectionString)) { throw "Empty connection string: $($item.name) - fill from live/secret store" }
}
foreach ($key in $requiredAppSettings) {
  $setting = $new.configuration.appSettings.add | Where-Object { $_.key -eq $key }
  if ($null -eq $setting -or [string]::IsNullOrWhiteSpace($setting.value)) {
    throw "Missing/empty required appSetting: $key - set it in GitHub Secrets / live config, never in chat"
  }
}
$new.Save($Out)
Write-Host "Merged Web.config written to $Out (values not printed)."
