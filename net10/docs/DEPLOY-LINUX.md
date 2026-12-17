# Linux parallel deploy plan (stage 5D)

Status: plan only. Nothing here is deployed, no DNS/webhook changed, legacy
Windows backend stays production until Pawel approves cutover.
Written at stage 4 (`b3a6bba`), updated in the 5A+5D merge onto PR #25 head
`b6ada96` (stage 5C, with 5A push/Places/billing pix-verify-cancel and 5B
Receptionist voice/Twilio integrated — env keys for those parts are now
required in the image, see §2),
legacy `main` controllers in `RoyalApps/Areas/api/Controllers/`, legacy
production `https://api-mobile-eu.propertiesplatform.com` on Elastic Beanstalk
`eu-propertiesplatform-mobile-prod` (eu-west-2, Windows/IIS, served from
`C:\staging`; EB version label/hooks are known-fragile — see MIGRATION.md).
Contract gaps that block cutover are listed in `CONTRACT-DIFF.md`.

## 1. Target shape (parallel, not replacement)

| Item | Legacy (keep running) | New parallel |
|---|---|---|
| Hostname | `api-mobile-eu.propertiesplatform.com` | `api-mobile-eu2.propertiesplatform.com` |
| Runtime | .NET Framework / IIS / Windows EB | .NET 10 container (`net10/Dockerfile`, `aspnet:10.0`, port 8080) |
| Region | eu-west-2 | eu-west-2 (same region as SQL/legacy; lowest added latency) |
| Data | SQL `DefaultConnection`, Dynamics `MicrosoftDynamicsCRM`, `dbo.ReceptionistTenants` | **Same** SQL + Dynamics + tenant table — shared state, no data migration |
| Apps | iOS/Android point at legacy hostname | No app change; test builds / Pawel's phone pointed at eu2 only for verification |
| Cost target | Windows EB | Linux container, est. US$18–45/mo (audit estimate, MIGRATION.md) |

Recommended host: a **new, separate** Elastic Beanstalk Docker (Linux)
environment in the same AWS account/region, single instance + ALB to start
(scale out only after cutover metrics), or ECS Fargate behind an ALB if EB
Docker proves awkward. Do **not** reuse/convert
`eu-propertiesplatform-mobile-prod`, and do not co-host on the fragile
Windows box. A plain EC2 + Docker + ALB is the fallback; whichever is chosen,
the container, port (8080), health path and env names below stay identical.

Prerequisites before first deploy (preflight, all in one pass):

- [ ] ACM certificate for `api-mobile-eu2.propertiesplatform.com` (eu-west-2)
      and a Route53 record for eu2 pointing at the new ALB/EB environment.
      Legacy hostname record untouched; note its current TTL before lowering.
- [ ] Egress reachability from the new environment to: SQL server in
      `DefaultConnection`, Dynamics/Dataverse, Stripe, Twilio, Gemini,
      Google (geocoding/Places + token verification), Apple, Facebook,
      FCM/APNs (push), Braintree and openexchangerates (Checkout). If SQL or
      Dynamics is IP-allowlisted, add the new environment's egress/NAT IP
      **before** testing — a missing allowlist entry looks like an auth bug.
- [ ] Inbound: ALB 443 only (80 → 443 redirect); container 8080 reachable
      only from the ALB security group. WebSocket upgrade must pass through
      the ALB (Twilio media stream / Gemini Live, stage 5B, incl. the legacy
      `/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx` path) —
      verify ALB idle timeout is raised above the longest expected call leg.
- [ ] Image built from the PR #25 branch commit being tested, tagged with
      the commit SHA (never deploy an untagged `latest`); `docker build`
      from `net10/` as in README.md. Record SHA + image digest in the
      deploy note so rollback is to a known artefact.
- [ ] Log destination decided (CloudWatch Logs) with **no secret values and
      no bearer/tenant keys in logs**; request logging must redact
      `Api-Key`, `x-api-key`, `Authorization`, Stripe/Twilio signatures.

## 2. Environment keys (names only — values never in repo/chat)

Values are copied server-to-server from the legacy environment/Web.config by
Pawel or via the AWS console/secret store; they are never committed, pasted
in chat, or printed by health endpoints (`/health` reports presence booleans
only — keep it that way). Set them as EB environment properties / ECS task
secrets, not in the image and not in `appsettings.json`.

Required for the integrated stage-4 + 5A/5B/5C surface (read by
`LegacyConfig.cs` / `SocialAuth.cs`; same names as legacy `Web.config`
appSettings / connectionStrings):

| Key name | Used for | Required at eu2 start? |
|---|---|---|
| `DefaultConnection` (alias `SQL_CONNECTION_STRING`) | SQL: AspNetUsers, AspNetUserDetails, ReceptionistTenants | Yes |
| `MicrosoftDynamicsCRM` (alias `CRM_CONNECTION_STRING`) | Dynamics/Dataverse | Yes |
| `Api-Key` | shared app key header check | Yes |
| `ValidateApiKey` | `true` in production (legacy behaviour) | Yes |
| `Stripe_Account` (fallbacks, in order: `Stripe_Secret_Key`, `StripeSecretKey`, `STRIPE_SECRET_KEY`, `Stripe_Api_Key`) | Stripe secret; set **one** name, the legacy one | Yes, for billing |
| `Stripe_Webhook_Secret` (alias `STRIPE_WEBHOOK_SECRET`) | Stripe webhook signature | Yes, before webhook test |
| `GoogleAPIkey` | geocoding + Places nearby-search/details (GetServiceProviders) | Yes, marketplace |
| `AppleAudience`, `GoogleAudience`, `GoogleAppId` | social token audience checks | Yes, social login |
| `FacebookAppId`, `FacebookSecret`, `FacebookWebAppId`, `FacebookWebAppSecret` | Facebook login verification | Yes, social login |
| `TwilioPhoneNumber` | default Receptionist number | Yes, Receptionist |
| `TwilioAccountSid`, `TwilioAuthToken` | Twilio voice webhook signature + SMS (5B); without `TwilioAuthToken` the signature check is skipped — must be set | Yes, before any Twilio test |
| `GeminiApiKey` (alias `GEMINI_API_KEY`), `ReceptionistDefaultVoice`, `HostUrl` | Gemini Live / live-token / voice-preview (5B) | Yes, Receptionist voice |
| `googleSenderAuthToken`, `googleSenderId`, `firebaseAppFilePath` | FCM push sending (5A; service-account file preferred, legacy server key fallback) | Yes, push |
| `apnsEnviroment`, `apnsCertyficateFilePath`, `apnsCertyficatePassword` (legacy spellings; correctly-spelled `apnsCertificatePassword` accepted as fallback), `apnsTopic` (optional; defaults to `AppleAudience`/legacy bundle id) | APNs push sending (5A) | Yes, push |
| `Currency`, `OpenExchangeRateAppId`, `BraintreeEnvironment`, `BraintreeMerchantId`, `BraintreePublicKey`, `BraintreePrivateKey` | Finance/Checkout (5C) | Yes, Community/Finance/Checkout |

Still to decide / not yet read by ported code (names in legacy Web.config /
`.env.example`):

`EmailSenderPassword`, `EmailSenderPasswordLegacy`,
`EmailSenderPasswordLegacy2` (note: these were still empty on the legacy
server — do not assume a value exists to copy), `SharePointSiteUrl`,
`JwtSigningKey`, `EnableSwagger` (keep off/false in production).

Legacy EB environment-property names seen on the Windows environment —
decide explicitly per name whether eu2 needs it; do not copy blindly:
`ApplicationInsights__ConnectionString`,
`ApplicationInsights__InstrumentationKey`, `ConnectionStrings__DefaultConnection`,
`CustomSettings__BlobContainerName`, `CustomSettings__BlobEndpoint`,
`CustomSettings__BlobName`, `CustomSettings__BlobStorageConnectionString`,
`JwtSettings__Key`, `JwtSettings__TokenLifeTime`.

File-based legacy config does not transfer as env vars: APNs certificate
file, Firebase service-account file and any `content/` push/Firebase files
must be delivered as mounted secrets/files on Linux with the path keys above
pointing at them — never baked into the image or committed.

Rotation note: several legacy secrets were historically disclosed in
repo/CI history and still need rotation (see app-launch notes). Rotating
during cutover is possible but must be its own step with its own rollback;
do not silently change a value on eu2 only, or legacy/eu2 behaviour will
diverge during parallel run (e.g. a different `Api-Key` or Stripe secret
breaks contract diffing).

## 3. Parallel run on api-mobile-eu2 (before any cutover)

1. Deploy image (SHA-tagged) to the new Linux environment with the env keys
   above. Legacy untouched.
2. Smoke, in order, recording status + body shape (no secrets):
   `GET /health` (presence booleans all expected-true),
   `GET /api/Account/healthCheck`, `GET /api/billing/plans?country=BR`
   (and MX/PL), unsigned `POST /api/billing/stripe-webhook` → 400 signature
   error (not 503/500), login with a test account, `GetUserData`,
   dictionaries, one marketplace read, tenant provision/recovery with a
   **test** tenant, billing pix/verify/cancel in Stripe test mode, voices/
   live-token 402 gate, one push to a test device (iOS + Android).
3. Contract diff vs legacy per `CONTRACT-DIFF.md` checklist: same request
   to legacy and eu2, diff status/JSON field names/types/error codes.
   Read-only requests first; mutating requests only with test
   accounts/tenants, because both sides write to the same SQL/Dynamics.
4. Pawel test build / phone pointed at eu2: login (expect re-login — legacy
   OWIN tokens do not validate on net10, see CONTRACT-DIFF.md), marketplace
   flow, Receptionist provision → plans → Pay (test mode first), greeting/
   config save, 402 gate. "Done" = works on his phone, not health-check 200.
5. Soak: leave eu2 running in parallel, watch error rate/latency/logs for
   an agreed period; fix-forward on eu2 only. Legacy remains the rollback
   the whole time.

Stripe/Twilio webhook caution during parallel run: do **not** repoint the
live Stripe webhook or Twilio voice URL to eu2 for testing. Use Stripe test
mode / a separate test webhook endpoint and a test Twilio number. The live
webhook URL switches last, at cutover, because both backends share the
tenant table and a double-delivered webhook must stay idempotent
(stage 4C made webhook replay idempotent — re-verify on eu2).

## 4. Cutover (only after CONTRACT-DIFF.md blockers are closed + Pawel approves)

1. Lower DNS TTL on `api-mobile-eu.propertiesplatform.com` (e.g. to 60s) at
   least one old-TTL period before the switch. Record old record + TTL.
2. Freeze: no legacy deploys, no schema changes, no secret rotation during
   the window. Confirm eu2 image SHA = the SHA Pawel tested.
3. Switch `api-mobile-eu` DNS to the Linux ALB/EB environment. Keep eu2
   hostname working as an alias for debugging.
4. Immediately re-run the section-3 smoke against the production hostname,
   then Pawel verifies on his phone (login, marketplace, Receptionist Pay).
5. Switch external webhook/callback URLs last, one at a time, verifying
   each: Stripe webhook → `https://api-mobile-eu.propertiesplatform.com/api/billing/stripe-webhook`
   (send a test event, confirm 200 + tenant state), Twilio voice/media
   URLs, any Google calendar / SharePoint callbacks in use.
6. Watch logs/error rate/latency and Stripe webhook deliveries for the
   first hours; announce the re-login expectation (legacy tokens invalid)
   in advance so it is not read as an outage.
7. Keep the Windows environment running, unchanged, for an agreed rollback
   window (suggest ≥ 2 weeks / one billing cycle) before switching it off.
   Decommissioning is a separate, approved step.

## 5. Rollback

Trigger examples: production-hostname smoke fails, Pawel's phone cannot
login/pay, error rate or latency clearly worse than legacy, webhook
deliveries failing, Dynamics/SQL errors unique to eu2.

1. DNS: point `api-mobile-eu` back to the legacy Windows environment
   (recorded old value). With 60s TTL this is minutes, not hours.
2. Webhooks: point Stripe/Twilio URLs back to legacy if they were switched;
   check for events delivered to eu2 in the window and confirm tenant
   state in the shared SQL table is consistent (shared DB is what makes
   this rollback safe — no data to migrate back).
3. Users who logged in on net10 will need to log in again on legacy
   (tokens are not cross-valid), same as at cutover. Say so plainly.
4. Keep eu2 running for diagnosis; do not delete logs/image. Fix on eu2,
   re-run contract diff + Pawel phone test, and only then re-attempt
   cutover. No blind retry of the same image/config.

Rollback is **not** available by "redeploying Windows quickly" — the legacy
EB deploy path is fragile (`C:\staging` fix-forward). Rollback relies on
the Windows environment never having been touched, which is why sections
3–4 forbid changing it during parallel run/cutover.

## 6. Open decisions for Pawel

- Host choice: EB Docker (Linux) vs ECS Fargate vs EC2+Docker (cost/ops).
- Token strategy at cutover: accept one re-login for all users, or build
  dual-validation of legacy OWIN tokens first (extra work, see
  CONTRACT-DIFF.md).
- Account/Register remainder, Receptionist push-token/forwarding/
  calendar-google-url, Client TestPushing and service-promotion webhook
  push: port, prove app-unused, or formally drop (Community/Finance/
  Payment/Checkout/RealEstate were ported in 5C; console/MVC is already
  agreed omitted). See CONTRACT-DIFF.md §4.
- Rollback window length and who approves switching Windows off.
