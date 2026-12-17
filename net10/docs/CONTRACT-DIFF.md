# Contract diff vs legacy (stage 5D)

Snapshot: net10 stage 5A+5B+5C+5D integrated onto PR #25 head `b6ada96`
(stage 5C; 5B `15fa7bf`, stage 4 `b3a6bba` below it) vs legacy `main`
`RoyalApps/Areas/api/Controllers/` (Account, Authentication, Checkout,
Client, Community, Dictionaries, Finance, Notifications, Payment, Provider,
RealEstate, Receptionist, Register, Service). Originally written at stage 4
(stage 5D), updated in the 5A+5D merge for the integrated surface; do not
treat a route as ported until it is in the image Pawel tests, and no live
CRM/Stripe/Twilio/Gemini/FCM/APNs verification has happened yet. Detail per implemented area is in
`API-CONTRACT.md`; deploy/cutover/rollback is in `DEPLOY-LINUX.md`.

Legend: ✅ ported (route + legacy shape) · ⚠️ ported with known diff ·
❌ not ported yet · 🚫 intentionally omitted (console/MVC portal only).

## 1. Coverage by legacy controller

Legacy action counts are the stage-4A inventory (`api/{controller}/{action}`
unless attribute-routed). Net10 mapped routes at this snapshot: ~110
(incl. conventional-name aliases and the Twilio media-stream WebSocket).

| Legacy controller | Legacy actions | Net10 at snapshot | Missing / diff |
|---|---:|---|---|
| Account | 22 | ⚠️ partial | ✅ healthCheck, Token, Apple/Google/FacebookLogin, TokenTest, GetUserData. ❌ ChangePassword, GetUserDataByPhone, CreditCard (POST+DELETE), `deleteContact`, `contacts/image/upload`, `contacts/image/delete`, `contact/serviceEnabled`, `add` (AddUserToStripe) |
| Authentication | 1 | ✅ | IsTokenValid (204 / 400 code 280) |
| Register | 7 | ⚠️ partial | ✅ RegisterCustomer, RegisterCustomerInSql, GetLoginExists, CheckVerificationCode. ❌ RegisterServiceProvider, AccountVerification, RequestContacts |
| Dictionaries | 6 | ✅ | GetCountries, GetAllTypesServices, GetFailureSubjects, GetDistanceArea, GetAccountType, CreditCardType |
| Service | 9 | ⚠️ | ✅ Test, GetServicesGroups, RegisterServiceRequest, GetServiceRequest, GetServiceProvider, GetServiceProviderOpinions, GetServiceProviders, GetServices, GetPromotionRecipients, incl. Google Places nearby-search/details + InsertContact side effect in GetServiceProviders (5A; best-effort, legacy threw; two legacy provided-service bugs fixed). ⚠️ GetPhotos format unverified |
| Provider | 10 | ⚠️ | ✅ pending/accepted/completed lists+details, AcceptOrder, RejectOrder, MarkOrderAsPaid, GetOrderAcceptCost. ⚠️ role check needs token `accountTypeId` populated (stage-3 SQL repo returns `""`) |
| Client | 8 | ⚠️ | ✅ pending/accepted/completed, SetDatesAndIssueDescription, SetOrderOpinion, CloseOrder, DeletePendingOrder. ❌ TestPushing |
| Notifications | 2 | ⚠️ | ✅ RegisterOrUpdateDevice, DeleteDevice; push **sending** ported (5A, Push.cs: FCM HTTP v1 via `firebaseAppFilePath` service account, legacy server-key fallback, APNs HTTP/2 `.p12`; wired into RegisterServiceRequest/AcceptOrder/SetOrderOpinion/CloseOrder, fail-soft per device). ⚠️ `sendPushResult` shape `{sent,failed,results[]}` is new (legacy return type unverified, was null); push texts are legacy English resources (localised resources a gap); service-promotion webhook push still not sent (recipients/devices resolved only); no live FCM/APNs verification yet |
| Receptionist | 22 attribute routes | ⚠️ partial | ✅ tenant provision (+ alias), get tenant, config, billing plans/usage/subscribe-native/checkout/pix/verify/cancel (pix/verify/cancel 5A), Stripe webhook, voices, live-token, voice-preview, calls + PATCH status, bookings, Twilio voice webhook + media-stream WebSocket/Gemini Live bridge (5B). ❌ `POST .../push-token`, `GET .../forwarding`, `GET .../forwarding/verify`, `GET .../calendar/google/url` not ported in any stage-5 part. ⚠️ Twilio signature skipped when `TwilioAuthToken` unconfigured (must set before cutover); transfer tool does not move the live call (legacy gap); no live Gemini/Twilio/SQL verification yet |
| Community | 12 | ⚠️ | ✅ all 12 ported (5C, incl. `advances/add` + alias). ⚠️ auth/CheckIsAdmin reconstructed (legacy ApiControllerBase missing) — verify live; error envelopes no longer leak exception text |
| Checkout | 5 | ⚠️ | ✅ all 5 ported (5C, Braintree via XML REST). ⚠️ GetBraintreeTransactionHistory shape simplified vs legacy raw collection — verify against apps; no live Braintree verification |
| Finance | 7 | ⚠️ | ✅ all 7 ported (5C). ⚠️ old-style envelope/auth narrowing (GetUserPackageNarrow) reconstructed — verify live |
| Payment | 7 | ⚠️ | ✅ all 7 ported (5C, Stripe via REST, promotion payment intent + webhook). ⚠️ service-promotion push not sent in webhook (above); no live Stripe verification |
| RealEstate | 4 | ⚠️ | ✅ all 4 ported (5C; legacy GetGarages-reads-basements bug kept). Side-menu Real Estate buttons stay in apps until .NET 10 change (Pawel) |
| MVC/console portal | — | 🚫 | omitted by design (mobile only) |
| Extra net10-only | — | ✅ | `GET /health` (presence booleans, no values), `POST /Token` form grant alias. Neither may leak secrets or change app behaviour |

## 2. Behavioural diffs on ported routes (known, from API-CONTRACT.md)

- **Tokens (cutover blocker to decide):** net10 tokens are opaque, 12 days,
  no refresh; legacy OWIN tokens do **not** validate on net10 and vice
  versa. Cutover = every user logs in again, or dual-validation is built
  first. Same on rollback.
- **Auth:** Api-Key header on all `/api` actions when `ValidateApiKey=true`
  (incl. anonymous), `/Token` exempt; Receptionist routes are AllowAnonymous
  in legacy and stay so — tenant access is per-tenant `x-api-key` OR Bearer
  owner match, provision also accepts the shared app Api-Key. Error codes:
  Api-Key 401/code 503, token 401/code 501, validation 400 `{code,message}`.
- **Error shape/message:** codes are legacy-exact; messages are English
  where legacy localised. GetUserData failure is 400 `{code:"500"}` where
  legacy threw unhandled HTTP 500 — apps must be checked against both.
  Receptionist errors use `{error,message,action}` shapes (401
  tenant_unauthorized / tenant_recovery_requires_login, 402
  payment_required, 502 Stripe, 503 receptionist_unavailable /
  webhook_secret_not_configured, webhook bad signature 400).
- **JSON:** field names exact incl. legacy `emial`; TokenResponse
  `expires_in` is string `"1036800"` on `/api/Account/Token`, numeric on
  `/Token`; `.issued`/`.expires` preserved. Plans: 42 prices/14 markets,
  default BR, scale tier id `business`. Date lists pinned to en-US
  `DateTime.ToString()` shape — diff against legacy under other cultures.
- **Culture:** `Culture` header honoured as legacy (unknown → en-US);
  accountName/companyBusinessArea from legacy resx values, no header →
  Polish defaults, language without resx → English (legacy crashed).
  Country/account-type translation helpers not fully ported.
- **Side effects not yet equal:** service-promotion webhook push (above;
  marketplace order push and Places insertion are ported, 5A, but
  unverified live), photo upload/storage (legacy local disk/`content/` vs
  Linux — needs S3/blob decision), email sending (`EmailSenderPassword*`
  empty on legacy server), SharePoint where legacy used it.
- **Billing:** Stripe via REST, same key names/order, placeholders ignored;
  default_incomplete monthly subscription + ephemeral key for PaymentSheet,
  hosted Checkout `mode=subscription`, success/cancel deep links unchanged;
  402 gate on config auto/calendar; provision/customer/subscription/webhook
  idempotent; tenant store is the shared `dbo.ReceptionistTenants`.
  Minute allowances: Stripe catalog 100/300/800 vs app/local design
  120/400/1200 — reconcile before cutover, do not discover it from users.
- **Config:** same key names as legacy (see DEPLOY-LINUX.md §2); values
  server-only. `plans.json` verified identical to legacy catalog at 4C.

## 3. Diff checklist (run on api-mobile-eu2 vs legacy, before cutover)

Method: same request → legacy and eu2; compare status, headers that apps
use, JSON field names/types/order-insensitive values, error code+shape.
Read-only first; mutating only with test accounts/tenants (shared SQL/
Dynamics). Record date, image SHA, legacy version, pass/fail per row.

- [ ] Health/plans: healthCheck body, `/health` presence, plans BR/MX/PL +
      unknown country, 42 prices, amounts/currency/priceId per market.
- [ ] Auth: login ok/bad password/empty password (must reject), social
      Apple/Google/Facebook ok + unknown email 214 + bad token codes
      608/510/610, TokenTest, IsTokenValid, expired/garbage token 501,
      missing/wrong Api-Key 503, `/Token` form grant shape.
- [ ] Register: RegisterCustomer(+InSql), GetLoginExists,
      CheckVerificationCode, duplicate/invalid codes (030/031/036/074-100/
      261-269); missing Register actions confirmed unused by apps or ported.
- [ ] Profile: GetUserData full field diff (incl. providedServices null vs
      list, creditCard last4/expiry, apartments, aiReceptionist, lng/lat),
      Culture variants, missing-contact failure shape.
- [ ] Marketplace: dictionaries (caller's country first), service groups,
      RegisterServiceRequest → provider pending → accept/reject → client
      lists/details → opinion/close/delete, GetServiceProviders (Places
      diff noted), opinions, order-accept cost, provider role gate.
- [ ] Notifications: register/update/delete device; push actually received
      on iOS+Android for RegisterServiceRequest/AcceptOrder/SetOrderOpinion/
      CloseOrder (not just registration 200), `sendPushResult` shape checked
      against apps; service-promotion push gap confirmed or wired.
- [ ] Receptionist: provision new + recovery (tenant key, Bearer owner,
      stale tenant, wrong owner 401 shape), get tenant (`api_key` null),
      config save incl. greeting exact/empty, 402 gate auto/calendar vs
      manual free, usage fields, subscribe-native + checkout (Stripe test
      mode), webhook valid/invalid/replayed, pix (BR, test mode) /
      verify (PI + subscription, replay = no double extension) / cancel
      (subscription vs one-off/PIX shapes); push-token/forwarding/
      calendar-google-url confirmed app-unused or ported.
- [ ] Receptionist voice: voices list, live-token 402 gate,
      voice-preview, Twilio incoming voice + media stream, Gemini Live
      greeting/language, calls/bookings lists, forwarding verify, calendar
      URL, minute metering decrement, demo data gone after payment.
- [ ] Remainder decision recorded: Account/Register leftovers, Receptionist
      push-token/forwarding/calendar-google-url and Client TestPushing each
      marked ported / app-unused (evidence: app code search) / dropped by
      Pawel. (Community/Checkout/Finance/Payment/RealEstate ported in 5C;
      diff them live, esp. reconstructed admin/narrowing and Braintree
      history shape.)
- [ ] Non-functional: p95 latency vs legacy on login/GetUserData/plans,
      error rate in soak, log redaction check, ALB WebSocket/idle timeout,
      container restart does not lose tenants (SQL store, not in-memory),
      env-key presence all-true on `/health`, Swagger off in production.
- [ ] Pawel phone verification on eu2 (iOS + Android parity): login,
      marketplace order flow, Receptionist Pay end-to-end. Not done until
      he confirms on his phone.

## 4. Cutover blockers (from this diff)

1. Token re-login vs dual-validation decision (§2).
2. Unported remainder (§1): Account/Register leftovers, Receptionist
   push-token/forwarding/calendar-google-url, Client TestPushing — port or
   prove app-unused with evidence before cutover.
3. Live verification of the integrated 5A/5B/5C surface on eu2 (§3): push
   received on iOS+Android + `sendPushResult` shape, Places/InsertContact,
   pix/verify/cancel, Gemini Live/Twilio call, Community/Finance/Payment/
   Checkout/RealEstate vs legacy; service-promotion webhook push wired or
   formally dropped; provider `accountTypeId` populated.
4. Minute-allowance reconciliation 100/300/800 vs 120/400/1200 (§2).
5. Photo storage on Linux (upload/delete routes + blob/S3) (§1–2).
