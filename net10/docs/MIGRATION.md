# Migration plan (parallel, no app changes)

Principle: same hostname after DNS cutover, same paths/JSON/headers/tokens.
Apps must not notice. Console/MVC portal omitted.

Stages:
1. Scaffold (this PR): health, billing plans, tenant skeleton, Docker, contract tests.
2. Data layer: Dynamics CRM/Dataverse + SQL (DefaultConnection), tenant store in SQL.
3. Auth/account: OAuth token format identical to legacy, Apple/Google/Facebook
   verification, profile/photos (S3 instead of local disk).
4. Marketplace core: order service steps, enquiries, providers, notifications
   (Firebase/APNs), SharePoint where legacy used it.
5. Receptionist: Twilio media stream, Gemini Live, Stripe subscriptions/webhook,
   minute metering, greeting/settings.
6. Parallel run on api-mobile-eu2, contract-test diff vs legacy, Pawel test build,
   lower DNS TTL, switch DNS + webhook URLs last, keep Windows as rollback, then off.

External connections (env names identical to legacy): Dynamics, SQL, Stripe,
Twilio, Gemini, Firebase, APNs, SharePoint, Facebook/Google/Apple login.
Secret values live only on the server / GitHub secrets, never in this repo.

Cost target: Linux container on EC2/EB/ECS ARM, est. US$18-45/mo vs Windows.

## Stage 2 done
CI-ready build fix (Content Update), global.json, .dockerignore, workflow template
in ci/ (copy to .github/workflows via browser), LegacyConfig same key names,
data-layer interfaces (SQL DefaultConnection, Dynamics MicrosoftDynamicsCRM),
auth/account contract above, contract tests. Next: confirm live CRM connection
string parameter names, plug SqlClient + Dataverse ServiceClient, Identity
password-hash compatibility, social verification, register flow.

## Stage 3 done
Real SqlClient (DefaultConnection: AspNetUsers/AspNetUserDetails/
ReceptionistTenants, same columns), Dataverse ServiceClient singleton
(MicrosoftDynamicsCRM connection string unchanged), legacy Identity v2
password hash verify+write (Core v3 verify), Apple/Google/Facebook
verification identical to legacy, RegisterCustomer/GetLoginExists/
RegisterCustomerInSql/CheckVerificationCode with legacy validation codes.
In-memory repos remain dev/test only when DefaultConnection is absent.
Next: marketplace core, Receptionist, profile/GetUserData CRM fields.

## Stage 4A done (marketplace core)
Marketplace.cs: 34 Service/Provider/Client/Dictionaries/Notifications
actions behind IMarketplaceRepository (Dataverse + in-memory dev/test),
legacy routes/JSON/error codes/config keys, contract tests. Next: push
adapter (Firebase/APNs), Places insertion, Community/Finance/Payment/
Checkout/RealEstate, live contract diff vs legacy.

## Stage 4B done (GetUserData CRM)
GET /api/Account/GetUserData implemented from Dataverse (contact, po_creditcard,
account, provided services + translations, apartments, country
aiReceptionist) with exact legacy UserProfile JSON; see API-CONTRACT.md.
Contract tests in UserProfileTests.cs; also fixed a missing using in
ContractTests.cs that stopped the stage-3 tests compiling.

## Stage 4C done
Receptionist tenant provision/recovery, usage, subscribe-native, hosted
checkout and Stripe webhook ported from legacy ReceptionistController/
ReceptionistStore (main) with identical formats, 402 paid gate on config
auto/calendar, Stripe over REST with the same config key names, idempotent
provision/customer/subscription/webhook handling, SQL tenant store with
legacy schema. plans.json (42 prices) restored — it was missing from the
stage-3 copy — and verified identical to the legacy catalog. Next: pix/
verify/cancel, calls/bookings/voices/live-token (402 helper ready),
parallel-run contract diff before DNS/webhook cutover.

## Stage 5A done (push, Places, billing pix/verify/cancel)
Push.cs: legacy PushNotificationAdapter contract/config keys (incl.
apnsEnviroment/apnsCertyficate* spellings) over FCM HTTP v1
(firebaseAppFilePath service account; googleSenderAuthToken legacy request
as fallback) and APNs HTTP/2 (.p12), wired into RegisterServiceRequest,
AcceptOrder, SetOrderOpinion and CloseOrder with the legacy
{sendPushResult, deviceRegistrations} shape, fail-soft per device.
MarketplaceGoogle.PlacesAsync + InsertContactsAsync: legacy GetServiceData
nearby-search/details and InsertContact semantics in GetServiceProviders
(provided-service entity/save bugs fixed, best-effort side effect).
Billing pix/verify/cancel ported with legacy bodies/statuses and PI/sub
verification rules, idempotent PIX activation. Contract tests in
Stage5Tests.cs. (Integrated with 5B/5C/5D in one merge onto the stage-5C
head; service-promotion webhook push and Client TestPushing still not
sent/ported.) Next: parallel-run contract diff (push result shape + live
FCM/APNs/Places/Stripe verification with real credentials on the server)
before DNS/webhook cutover.

## Stage 5B done (Receptionist calls/bookings/voices/live-token/Twilio)
Voices, live-token (402 gate), voice-preview WAV, calls list/PATCH status,
bookings list, Twilio voice webhook (signature, TwiML Dial/Hangup/Stream)
and the Twilio Media Streams <-> Gemini Live WebSocket bridge (mu-law
transcoding, tools, transcripts, SMS confirmation, minute billing) ported
from legacy ReceptionistController/GeminiLiveHelper/GeminiTwilioBridge/
ReceptionistStore with identical routes/JSON/config key names; SQL calls/
bookings tables keep legacy DDL. Safety divergences documented in
API-CONTRACT.md (no most-recent-tenant phone fallback, stream tenant
validated paid/auto before Gemini, idempotent call/booking saves).
Next: parallel-run contract diff, set GeminiApiKey +
TwilioAuthToken/TwilioAccountSid on the Linux host before any Twilio
webhook/DNS cutover.

## Stage 5C done (Community/Finance/Payment/Checkout/RealEstate)
35 legacy actions ported in CommunityFinance.cs + PaymentCheckout.cs
(Dataverse + SQL user details, Stripe/Braintree/exchange-rate via REST,
same config key names, contract tests in Stage5CTests.cs). Remaining
before cutover: service-promotion webhook push sending, live contract
diff vs legacy (esp. reconstructed CheckIsAdmin/GetUserPackageNarrow,
Braintree history shape, dates), Account/Register remainder,
Receptionist push-token/forwarding/calendar-google-url (see
CONTRACT-DIFF.md).

## Stage 5D done (Linux deploy plan + contract diff)
DEPLOY-LINUX.md: parallel eu2 host, env key names only, smoke/contract-diff
order, webhook caution, cutover and rollback (legacy Windows untouched).
CONTRACT-DIFF.md: coverage vs legacy controllers and cutover blockers,
updated for the integrated 5A+5B+5C surface. Plan only — nothing deployed,
no DNS/webhook changed.
