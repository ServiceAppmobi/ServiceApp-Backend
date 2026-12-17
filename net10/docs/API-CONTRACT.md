# API contract (legacy parity checklist)

Implemented: GET /api/Account/healthCheck, GET /api/billing/plans?country=,
POST /api/tenants, GET /api/tenants/{id}/billing/usage,
POST .../billing/subscribe-native, POST .../billing/checkout,
POST /api/billing/stripe-webhook (unsigned -> 400).

To port (stage 2-5), from legacy mobile controllers (~101 actions):
account/login/register/social, profile, order service, enquiries, providers,
notifications/push registration, Receptionist settings/calls/calendar/contacts,
billing cancel/usage. Each endpoint gets a contract test diffed against legacy
responses before cutover. Auth: Api-Key header + per-tenant x-api-key +
Bearer login token, exactly as apps send today.

## Stage 2 auth/account (identical legacy contract)
- Api-Key header on all /api actions when ValidateApiKey=true, incl. anonymous; /Token exempt.
- Errors: 400 {code,message}; 401 Api-Key code 503; 401 token code 501.
- POST /api/Account/Token {email|userName,password} -> TokenResponse
  {access_token,token_type,expires_in:"1036800",userName,accountTypeId,.issued,.expires,firstName,lastName,email,profileImage,locale}; codes 502/274/275/214/107.
- POST /Token form grant_type=password&username=&password= -> same, expires_in numeric.
- Social Apple/Google/Facebook: raw JSON string body, no auto-registration, codes 608/510/610.
- GET /api/Account/healthCheck -> "Hello from the other side!"; TokenTest -> true;
  /api/Authentication/IsTokenValid -> 204 / 400 code 280; GetUserData legacy UserProfile fields.
- Tokens opaque, 12 days, no refresh. Legacy OWIN tokens do not validate here:
  cutover needs dual-validation or user re-login.

## Stage 3
- POST /api/Register/RegisterCustomer, RegisterCustomerInSql, GetLoginExists,
  CheckVerificationCode (legacy fields/codes 030/031/036/074-100/261-269).
- Social login really verifies provider tokens, then TokenResponse with
  firstName/lastName/email/profileImage/locale; unknown email -> 214.

## Stage 4A marketplace core (Marketplace.cs)
Legacy inventory (main, api/{controller}/{action}): Service 9, Provider 10,
Client 8, Dictionaries 6, Notifications 2, Community 12, Account 22,
Authentication 1, Checkout 5, Finance 7, Payment 7, RealEstate 4,
Receptionist 22, Register 7 actions. Implemented here (34 actions):
- Dictionaries GET GetCountries/GetAllTypesServices/GetFailureSubjects/
  GetDistanceArea/GetAccountType/CreditCardType (Api-Key only, as legacy;
  GetCountries puts caller's country first when a token is sent).
- Service GET Test/GetServicesGroups/GetPromotionRecipients (also legacy
  attribute path /GetPromotionRecipients), POST RegisterServiceRequest/
  GetServiceRequest/GetServiceProvider/GetServiceProviderOpinions/
  GetServiceProviders/GetServices.
- Provider (Bearer accountType 100000006) GET GetPendingOrders/
  GetAcceptedOrders/GetCompletedOrders/GetOrderAcceptCost, POST
  GetPendingOrderDetails/GetAcceptedOrderDetails/GetCompletedOrderDetails/
  AcceptOrder/RejectOrder/MarkOrderAsPaid.
- Client GET GetPendingOrders/GetAcceptedOrders/GetCompletedOrders, POST
  SetDatesAndIssueDescription/SetOrderOpinion/CloseOrder/DeletePendingOrder.
- Notifications POST RegisterOrUpdateDevice/DeleteDevice.
Auth/errors: Api-Key 401/503, Bearer 401/501, validation 400 {code,message}
with legacy codes (168-279, 039, 214, 235-239, 248/249, 252-260, 515, 561).
JSON field names exact incl. legacy "emial". CRM entities/fields/status codes
as legacy repositories (new_zlecenieuslugi 1/100000000/100000001/100000002,
new_z 1/100000000); SQL only resolves token user -> CRM contact id.
Config keys unchanged: MicrosoftDynamicsCRM, DefaultConnection, Api-Key,
GoogleAPIkey (geocoding in RegisterServiceRequest/GetServiceProviders).
Gaps before cutover: push sending (sendPushResult null, deviceRegistrations
still returned), Google Places nearby-search + InsertContact side effect in
GetServiceProviders, Client TestPushing not ported, GetPhotos format
(annotation documentbody base64; legacy ApiControllerBase is a broken symlink
on GitHub), list date format pinned to en-US DateTime.ToString() shape,
error messages English (codes exact), country/account-type translation
helpers not ported, provider role needs token accountTypeId populated
(stage 3 SQL repo returns ""), no live CRM/build verification yet.

## Stage 4B GetUserData (CRM)
- GET /api/Account/GetUserData: Api-Key (401 code 503), Bearer (401 code 501),
  then SQL AspNetUserDetails.UserIdCrm -> Dataverse contact aggregate.
  Missing SQL row / bad CRM id / missing contact / CRM not configured or
  failing -> 400 {code:"500"} (legacy: unhandled HTTP 500).
- 200 UserProfile, Newtonsoft camelCase order: userId (CRM contact GUID),
  name, lastName, image (entityimage base64), email, street/streetId, number,
  postalCode/postalCodeId, city/cityId, country/countryId, aiReceptionist
  (new_panstwo.new_aireceptionist), phone, companyName, nip,
  companyDescription, accountType (new_stanowisko as string), accountName,
  companyBusinessAreaId, companyBusinessArea, providedServices
  [{serviceId,name}] or null (no account / no services; names translated via
  new_tematy_tlumaczenia for the Culture language option), creditCard
  {number:last4,expirationDate:"MM-20YY",cardType:po_type option label} or
  null, lng, lat (string geo parsed request-culture -> en-US -> invariant),
  orderAcceptingFee, priceList, convertBalance, apartments [{id,name,role}]
  (always a list, role Tenant/Owner).
- Culture header as legacy (unknown -> en-US); accountName/companyBusinessArea
  from legacy Resource*.resx values, no header -> default (Polish) values,
  language without a legacy resx -> English (legacy crashed). Country renamed
  only for the two legacy GUIDs (PL/UK, Polish names).
- Unverified live: contact priceList logical name (probed "pricelist" then
  "new_pricelist", failure -> priceList null, profile still returns).

## Stage 4C Receptionist tenant/billing/Stripe (legacy ReceptionistController)
- Routes: POST /api/tenants/provision (alias POST /api/tenants),
  GET /api/tenants/{id}, PUT /api/tenants/{id}/config,
  GET /api/billing/plans?country=, GET /api/tenants/{id}/billing/usage,
  POST /api/tenants/{id}/billing/subscribe-native,
  POST /api/tenants/{id}/billing/checkout, POST /api/billing/stripe-webhook.
  Not in this part: billing pix/verify/cancel, calls/bookings/voices/live-token.
- Auth is legacy-exact: the Receptionist controller is AllowAnonymous, so no
  global Api-Key on these routes. Tenant access = per-tenant x-api-key OR
  Bearer whose user name/id matches the stored tenant owner; provision
  creation also accepts the shared app Api-Key (pre-login installs), and
  existing-tenant recovery needs the tenant key or a matching login
  (401 {error:"tenant_recovery_requires_login",message,action:"sign_in"}).
  Canonical tenant owner = Bearer user name, never body user_id; body email
  is never ownership proof. Account linkage (AspNetUserDetails/AspNetUsers)
  + Stripe customer-email proof relink stale/device owners, as legacy.
- Formats: provision/get-tenant {id,api_key,config{snake_case},phones[]}
  (api_key null on GET), plans [{id,name,price_brl,minutes,stripe_price_id,
  interval,country,region,tier,currency,amount,amount_minor,priceId,
  languages}] (42 live prices, default BR, scale tier = id "business"),
  usage {allowed,reason,plan,minutes_used,minutes_left,upgraded,
  payment_failed,subscription_status,paid_until_utc,cancel_at_period_end,
  country,region}, subscribe-native {customerId,ephemeralKeySecret,
  paymentIntentClientSecret,subscriptionId,status,plan,region,country,
  currency,amount,minutes}, checkout {url} or {url:null,updated:true,
  subscriptionId,status,plan,region}. Errors: 400 {message:"Invalid plan."},
  401 {error:"tenant_unauthorized",message,action:"sign_in"},
  502 {error:<stripe message>}, 503 {error:"receptionist_unavailable",...}
  on store failure (apps keep the tenant link), webhook missing secret
  503 {error:"webhook_secret_not_configured"}, bad signature 400 {message}.
- 402 gate: PUT config mode auto/calendar without a paid subscription ->
  402 {error:"payment_required",message,plan}; manual is free. Paid =
  non-free plan, not payment-failed/canceled/unpaid/incomplete_expired,
  PaidUntilUtc in future (or legacy null), minutes left. Same helper gates
  live-token in its part.
- Stripe via REST (no Stripe.net), secret from Stripe_Account /
  Stripe_Secret_Key / StripeSecretKey / STRIPE_SECRET_KEY / Stripe_Api_Key
  (placeholders ignored), webhook secret Stripe_Webhook_Secret.
  default_incomplete monthly subscription + ephemeral key (2020-08-27) for
  PaymentSheet; hosted Checkout mode=subscription, success
  serviceapp://billing-success?plan=, cancel serviceapp://receptionist.
- Idempotent: provision per owner, existing customer/subscription reused
  (plan change updates in place, prorated, cancel-at-period-end undone),
  deterministic Stripe Idempotency-Key on customer/subscription/checkout
  creates, webhook invoice/subscription/PI replay does not reset minutes
  or extend the paid period twice (legacy PaidUntilUtc period checks),
  mutating billing ops serialised in-process.
- Tenant store: dbo.ReceptionistTenants in DefaultConnection (legacy DDL/
  columns, MERGE save, 5s connect / 8s command timeouts); in-memory only
  when no SQL is configured (dev/tests).
