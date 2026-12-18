# AI Receptionist — existing WebService deployment

The AI Receptionist is an integrated module of the existing ServiceApp Windows/IIS WebService.
It is not a separate Node.js application and must use the existing ServiceApp Stripe account,
SQL Server connection, authentication, and tenant ownership model.

## Verified production target

- AWS region: eu-west-2
- Elastic Beanstalk application/environment: `iZarzadca` / `eu-propertiesplatform-mobile-prod`
- Active IIS site physical path: `C:\\staging`
- API base URL: `https://api-mobile-eu.propertiesplatform.com`
- IIS application pool: `ServiceApp-Framework`

## Build and deployment rules

- `ReceptionistController.cs`, `ReceptionistStore.cs`, `GeminiLiveHelper.cs`, and `GeminiTwilioBridge.cs` are included in `RoyalApps/iZarzadca.csproj` and compile into the main `RoyalApps.dll`.
- **Do not deploy a separate `ServiceApp.Receptionist.dll`.** It duplicates Receptionist types already compiled into `RoyalApps.dll` and causes ASP.NET compiler error CS0433.
- `Areas/api/Receptionist/TwilioMediaStreamHandler.ashx` is the IIS WebSocket handler. It references `GeminiTwilioBridge` from the main `RoyalApps.dll`.
- Build the normal WebService with `.github/workflows/build-backend.yml`. For a minimal controlled deployment, back up the live `bin\\RoyalApps.dll`, replace it with the DLL from the successful publish artifact, and preserve the live `Web.config`, certificates, Firebase files, and all other application assets.
- Never deploy the CI-generated `Web.config` over the live one; it may contain placeholders or different environment-specific settings.
- The active site is `C:\\staging`, not the inactive legacy copy at `C:\\inetpub\\wwwroot`.

## IIS WebSocket prerequisite

- Windows Server feature `Web-WebSockets` must be installed.
- IIS section `system.webServer/webSocket` must be unlocked for the site.
- The live `Web.config` must contain `<webSocket enabled="true" />`.
- Twilio Media Streams must use a public `wss://` URL.

## Runtime configuration

Existing live Web.config / environment settings are used; never print or commit their values:

- Gemini: `GeminiApiKey` or `GEMINI_API_KEY`
- Twilio: `TwilioAccountSid`, `TwilioAuthToken`, `TwilioPhoneNumber`, or the existing `Integrations__Twilio__*` environment settings
- Stripe API key: existing ServiceApp Stripe settings
- Stripe webhook: existing endpoint signing secret; Receptionist webhook rejects missing/invalid signatures
- Database: existing `DefaultConnection`

The Receptionist store uses the existing SQL Server database and creates/uses:
`dbo.ReceptionistTenants`, `dbo.ReceptionistCalls`, and `dbo.ReceptionistBookings`.

## Smoke tests

- `GET /api/Account/healthCheck` returns HTTP 200.
- `GET /api/billing/plans?country=BR` returns the three Brazilian tiers (starter, pro, business/scale).
- An unsigned request to `POST /api/billing/stripe-webhook` must be rejected (HTTP 400 with a configured secret, or 503 if the secret is missing).
- An unsigned request to `GET /api/receptionist/twilio/voice` must be rejected (HTTP 403 when Twilio signature validation is configured).
- A normal HTTP request to the Media Stream handler returns HTTP 400; a real Twilio WebSocket upgrade must use `wss://`.

## Rollback

Before deployment, back up the current live `RoyalApps.dll`. If the health check fails after the application-pool recycle, restore that exact DLL and recycle `ServiceApp-Framework` again.
