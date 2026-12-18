# ServiceApp backend — fix-forward runbook (NO rollback)

Date: 2026-12-15. Pawel chose fix-forward. Nothing deployed by this prep.
Production: EB app `iZarzadca`, env `eu-propertiesplatform-mobile-prod`, eu-west-2,
version `v20260717171408-143`, API https://api-mobile-eu.propertiesplatform.com

## Root cause (verified live + artifact)
Legacy API returns HTTP 400 `{"code":"500","message":"Unexpected error"}` on
GetServicesGroups/GetServices/Client/Provider/Dictionaries and even healthCheck.
Package deployed 15 Dec came from MSBuild `PackageTmp`: connection strings are
MSDeploy tokens `$(..._Web.config Connection String_0)`, and CI-injected appSettings
were empty because GitHub secrets are empty/missing. Constructors
(PaymentRepository→Stripe, PushNotificationAdapter→push/Firebase keys) throw before logic.

## Empty/missing GitHub secrets (names only, from artifact evidence)
Artifact appSettings length 0: `Stripe_Account`, `Stripe_Webhook_Secret`, `GoogleAPIkey`,
`TwilioAuthToken`, `GeminiApiKey`, `ResendApiKey`.
=> GitHub Secrets to set/check (ServiceApp-Backend → Settings → Secrets and variables → Actions):
`SQL_CONNECTION_STRING`, `CRM_CONNECTION_STRING`, `STRIPE_SECRET_KEY`, `STRIPE_WEBHOOK_SECRET`,
`GOOGLE_MAPS_KEY`, `TWILIO_AUTH_TOKEN`, `GEMINI_API_KEY`, `RESEND_API_KEY`.
Pawel enters values there himself; never in chat.

## Missing files in package
- `/content/push-cert-Prop2022.p12` (APNS cert; path from `apnsCertyficateFilePath`)
- `/content/service-firebase.json` (path from `firebaseAppFilePath`)
Take both from the live instance (they existed pre-deploy) or from Pawel's secure storage.
Do not commit them to git.

## Step 0 — workflow fix (browser GitHub edit, exact change)
File `.github/workflows/build-backend.yml`, step "Upload publish artifact":
```yaml
-      path: RoyalApps/obj/Release/Package/PackageTmp
+      path: artifact/RoyalApps
```
Publish step already writes to `${{ github.workspace }}\artifact\RoyalApps`.
Also add fail-fast before upload (optional but recommended): run
`deploy/package-eb.ps1 -PackageTmp artifact/RoyalApps` guard checks, or at minimum
grep Web.config for `$(` tokens and empty required settings and fail the job.
Muse GitHub App cannot edit workflow files; parent agent does this via browser,
or Pawel edits that one line. Then Pawel runs workflow_dispatch (Muse cannot trigger).

## Step 1 — Pawel signs in to AWS (root + MFA, browser takeover)
No saved AWS login. Confirm env `eu-propertiesplatform-mobile-prod` (eu-west-2), health,
instance id. Do NOT rollback (Pawel's decision); version -135 stays as emergency fallback only.

## Step 2 — capture live config + logs (SSM Run Command, PowerShell)
On the instance, names/emptiness only, never print values:
```powershell
[xml]$c = Get-Content C:\inetpub\wwwroot\Web.config
$c.configuration.connectionStrings.add | ForEach-Object { "$($_.name): empty=$([string]::IsNullOrWhiteSpace($_.connectionString)) token=$($_.connectionString -match '\$\(')" }
$c.configuration.appSettings.add | ForEach-Object { "$($_.key): empty=$([string]::IsNullOrWhiteSpace($_.value))" }
Test-Path C:\inetpub\wwwroot\content\push-cert-Prop2022.p12
Test-Path C:\inetpub\wwwroot\content\service-firebase.json
```
Also grab last NLog/Application error to confirm exact constructor exception.
Back up live Web.config + content files to a timestamped folder on the instance / S3.

## Step 3 — build corrected package
1. Download new artifact (publish folder, after Step 0 + secrets set + workflow run).
2. Merge config: `deploy/merge-live-webconfig.ps1 -NewConfig .\publish\Web.config
   -LiveConfig <live copy> -Out .\publish\Web.config`
   (new base keeps Receptionist keys; live secret values preserved; guards fail on
   tokens/placeholders/empty required settings — PR #10 guard in package-eb.ps1 too.)
3. Copy `content\push-cert-Prop2022.p12` and `content\service-firebase.json` from live backup
   into publish folder. Verify HostUrl/Currency are EU values from live, not repo CA variant.
4. Package: `deploy\package-eb.ps1 -PackageTmp .\publish -Out serviceapp-eb-fix.zip`
   (param name kept; input must be publish folder, not PackageTmp.)

## Step 4 — deploy fix-forward
EB → Application versions → Upload `serviceapp-eb-fix.zip` as new version → Deploy to
`eu-propertiesplatform-mobile-prod`. Watch health/events; if health goes red, stop and
report — rollback only with Pawel's explicit say-so.

## Step 5 — smoke tests (all must pass)
```bash
curl -s -o /dev/null -w "%{http_code}\n" https://api-mobile-eu.propertiesplatform.com/api/Account/healthCheck   # 200
curl -s -o /dev/null -w "%{http_code}\n" https://api-mobile-eu.propertiesplatform.com/api/Service/Test          # 401 (no key), NOT 500
curl -s -o /dev/null -w "%{http_code}\n" https://api-mobile-eu.propertiesplatform.com/api/Account/Token         # 405
# With Api-Key + user token (from app login): JSON array, not {code,message}
curl -s -H "Api-Key: <key>" -H "Authorization: Bearer <token>" \
  https://api-mobile-eu.propertiesplatform.com/api/Service/GetServicesGroups
curl -s https://api-mobile-eu.propertiesplatform.com/api/tenants/provision -o /dev/null -w "%{http_code}\n"     # 401/405, Receptionist route alive
```
Then Pawel retests in TestFlight build 171: My orders, Enquiry, Order Service categories.
Only then consider disabling public TestFlight link.

## Remaining blockers needing Pawel
1. AWS sign-in (root+MFA) for Steps 1–2, 4 (browser takeover).
2. GitHub secret values entered by Pawel in repo Settings (names above), or confirm
   live Web.config still holds good values so merge alone suffices.
3. Workflow one-line edit + workflow_dispatch run (browser; parent agent can do edit,
   Pawel may need to click Run workflow).
4. Firebase/APNS files if not recoverable from live instance.


## Email provider migration — ServiceApp.mobi / Resend
All backend transactional email is sent through the Resend API using the verified
ServiceApp domain. Sender: `ServiceApp <notifications@serviceapp.mobi>`.
The backend Actions secret `RESEND_API_KEY` must be configured in this repository.
Legacy SMTP passwords and the former IZarzadca/property-platform sender accounts are
not required. Do not copy SMTP credentials into Web.config or the repository.
