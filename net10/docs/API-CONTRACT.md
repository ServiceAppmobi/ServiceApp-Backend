# API contract (legacy parity checklist)

Stages 2-5 integrated (5A push/Places/billing pix-verify-cancel, 5B
Receptionist calls/bookings/voices/live-token/Twilio, 5C Community/Finance/
Payment/Checkout/RealEstate; 5D deploy plan + contract diff). Remaining
gaps are listed per stage below and in CONTRACT-DIFF.md (Account/Register
remainder, Receptionist push-token/forwarding/calendar-google-url, Client
TestPushing, service-promotion webhook push). Each endpoint gets a contract
test diffed against legacy responses before cutover. Auth: Api-Key header + per-tenant x-api-key +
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
Gaps before cutover: Client TestPushing not ported, GetPhotos format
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
  Not in this part: calls/bookings/voices/live-token (pix/verify/cancel: stage 5A).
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

## Stage 5A push, Google Places, billing pix/verify/cancel
- Push sending (Push.cs, legacy PushNotificationAdapter.SendPush): wired into
  RegisterServiceRequest (ProviderServicePending + order id), Provider
  AcceptOrder, Client SetOrderOpinion ("Great Service!",
  ProviderServiceRating + order id) and Client CloseOrder. Response shape
  unchanged {sendPushResult, deviceRegistrations} (+id on register);
  sendPushResult is now {sent,failed,results[{deviceId,platform,success,
  error}]} instead of null (legacy return type unverified; handles never
  echoed). Platform values legacy CRM options iOS=100000000,
  Android=100000001, Windows=1000000002 (unsupported). Config keys exact
  legacy names incl. misspellings: googleSenderAuthToken, googleSenderId,
  apnsEnviroment, apnsCertyficateFilePath, apnsCertyficatePassword,
  firebaseAppFilePath. Transports are current equivalents with the same
  credentials: FCM HTTP v1 via the firebaseAppFilePath service account
  (preferred; legacy server-key request only as fallback, Google retired
  that endpoint in 2024) and APNs HTTP/2 with the same .p12 certificate
  (apns-topic from AppleAudience, default com.izarzadca.bepro). Missing
  credentials or a provider failure fail soft per device
  (push_not_configured etc.) and never fail the order request. Push texts
  are the legacy English resource values (localized resources still a gap).
- Google Places in GetServiceProviders (legacy GetServiceData +
  InsertContact): when placeType != 100000001, nearby-search radius 5000,
  types=<service name lower-cased>, pagetoken paging (max 3 pages), then
  place details per result (GoogleAPIkey, same key); contacts with a phone
  are inserted before companies are read. InsertContact legacy semantics:
  skip existing mobilephone, get-or-create new_adres street /
  new_kodpocztowy, country by dialling prefix contained in the phone,
  insert only on a country match, firstname=lastname=name truncated to 49,
  telephone1=mobilephone=phone, lat/lng strings, provided-service link.
  Two legacy bugs not reproduced: the provided-service row used the wrong
  entity logical name for the service and was never saved. Places/CRM
  failure is best-effort and does not fail the provider list (legacy threw).
- Billing pix/verify/cancel (legacy ReceptionistController, same tenant
  auth, no global Api-Key): POST /api/tenants/{id}/billing/pix
  {plan,payerName,payerEmail,taxId} -> {paymentIntentId,status,pixCode,
  qrImageUrl,expiresAt}; BR plan only, amount/currency brl, customer via
  EnsureStripeCustomer, payment_method_types [pix], confirm, metadata
  tenant_id/plan_id/tier/region/country/product + tax_id,
  payment_method_data billing_details name (default "ServiceApp User") /
  email; invalid plan 400 {message:"Invalid plan."}, Stripe failure 502
  {error,message}. POST .../billing/verify
  {paymentIntentId,subscriptionId,plan,country} -> {status,plan}: sub_ ids
  activate only on metadata tenant match + price plan match + active/
  trialing; PaymentIntents activate one month only on succeeded + metadata
  tenant/plan + amount + currency match, idempotent per PI (no double
  extension/minute reset); missing id 400 {message:"Missing
  subscriptionId."}, Stripe failure 502 {error}. POST .../billing/cancel:
  sub_ -> cancel_at_period_end=true, {cancelled:true,cancelAtPeriodEnd:
  true,paidUntilUtc}, access until period end; one-off/PIX -> free plan,
  15 minutes, paid-until cleared, mode manual, {cancelled:true,
  cancelAtPeriodEnd:false}; Stripe failure 502 {error} and plan kept.
  Tests: Stage5Tests.cs (push FCM v1/legacy/APNs-unconfigured, Places
  paging/dedupe, InsertContact dedupe, pix/verify/cancel + Stripe REST
  form/parsing).

## Stage 5B Receptionist calls/bookings/voices/live-token/Twilio
- Routes: GET /api/tenants/{id}/voices, POST /api/tenants/{id}/live-token,
  POST /api/tenants/{id}/voice-preview, GET /api/tenants/{id}/calls,
  PATCH /api/tenants/{id}/calls/{callId}, GET /api/tenants/{id}/bookings,
  GET+POST /api/receptionist/twilio/voice (TwiML application/xml),
  WebSocket /Areas/api/Receptionist/TwilioMediaStreamHandler.ashx (legacy
  IIS path, so the TwiML stream URL and Twilio config need no change at
  cutover) + alias /api/receptionist/twilio/stream. Non-WebSocket stream
  request -> 400 text "WebSocket connection required for Twilio Media
  Streams." (legacy exact).
- Auth legacy-exact: AllowAnonymous controller, no global Api-Key; tenant
  access = x-api-key OR Bearer matching tenant owner; 401
  {error:"tenant_unauthorized",message,action:"sign_in"} (voice-preview
  keeps legacy bare 401). Store failure -> 503 receptionist_unavailable
  (legacy: unhandled 500).
- Formats: voices [{id,name,gender,style,languages[8]}] x7 curated
  (Aoede/Kore/Leda/Zephyr/Puck/Charon/Fenrir); live-token {token,model:
  "models/gemini-4-live",voice_name,voice_language,websocket_url
  (BidiGenerateContentConstrained?access_token=),system_instruction,
  expires_at} via POST v1beta/auth_tokens uses=1, 15m/2m expiries;
  voice-preview audio/wav 24kHz PCM16 (defaults: tenant voice/language,
  owner greeting exact else standard greeting naming no company/service;
  old ServiceApp default greetings treated as unset); calls [{id,name,
  service,time,dateLabel,status,phone,duration,summary,calendar_note,
  recording_url,transcript[{speaker,role,text}]}] newest first limit 50;
  PATCH {status} -> {updated:true,status:<sent>}, stored status normalised
  answered|missed|callback (invalid -> answered), missing status 400
  {message:"Status required."}, unknown/other-tenant call 404; bookings
  [{id,caller_name,caller_phone,caller_email,starts_at,mode,status,notes}]
  newest first limit 50. Live-token 402 {error:"payment_required",message,
  plan} when mode != manual and no paid subscription/minutes left; Gemini
  failure 502 {error:<message>} (incl. "GeminiApiKey is not configured on
  the backend.").
- Config keys unchanged: GeminiApiKey (alias GEMINI_API_KEY),
  ReceptionistDefaultVoice, TwilioAccountSid, TwilioAuthToken,
  TwilioPhoneNumber, HostUrl, DefaultConnection. No secret values in repo.
- Twilio webhook: X-Twilio-Signature HMAC-SHA1 over URL + sorted POST
  params, candidate URLs for TLS termination/X-Forwarded-Host/HostUrl,
  enforced when TwilioAuthToken is configured (skipped only when
  unconfigured, legacy dev behaviour — must be set before cutover);
  invalid -> 403 TwiML Hangup. Tenant resolution: ?tenantId, else
  ForwardedFrom, else To; unknown -> default-twilio tenant. AI answers
  only paid + mode != manual -> TwiML Connect/Stream with tenantId/
  callerPhone/callSid parameters; otherwise Dial transfer_number if set,
  else Hangup. Store failure -> 503 Hangup TwiML.
- Media-stream bridge: mu-law 8kHz <-> PCM16 (8kHz in, 24kHz out
  downsampled), setup payload + tools create_booking/request_callback/
  transfer_to_owner, greeting trigger, barge-in clear, input/output
  transcripts merged per speaker, booking saved (ai_phone/confirmed,
  notes "service • address notes"), SMS confirmation text and
  sms_confirmation gate as legacy (Twilio REST, no SDK), call persisted
  with summary/calendar_note and minutes billed ceil(duration/60) min 1,
  14-minute cap.
- Safety divergences from legacy (wire contract unchanged): phone lookup
  matches owner transfer number first, then a Twilio number owned by
  exactly one tenant — legacy SQL fell back to the most recently updated
  tenant, so shared/unknown numbers were answered as a random tenant;
  default-twilio tenant is provisioned without a transfer number (legacy
  set it to the called number, Dialling itself); the media stream
  validates tenant exists + paid + Auto/Auto Calendar before connecting
  Gemini (legacy answered any direct WebSocket with a guessed tenantId);
  SaveCall/SaveBooking are idempotent by id (no double minute billing /
  duplicate-key throw on replay; booking id deterministic per call);
  transfer tool result no longer echoes the owner's number to the model.
  Transfer still does not move the live call (legacy gap, unchanged).
- Unverified live: real Gemini Live session, real Twilio call/media
  stream, SQL Server calls/bookings tables (no live credentials/SQL in
  this stage); contract tests use fakes/in-memory + local HTTP smoke.

## Stage 5C Community/Finance/Payment/Checkout/RealEstate (35 actions)
- Community (12): GET CheckIfCommunityMember (bool), GetContactDetails
  (CommunityModel or 400 code 298), GetCommunityBoardMembers
  [{position,fullName,phone,email}] (empty -> 298), GetAnnouncements,
  GetFailureReports (photoUrl = first annotation documentbody), POST
  RegisterFailureReport (204; codes 502/299/300/301/298/302, incident +
  annotation photo), POST GetCommunity/GetCommunityInfo/
  GetCommunityFinanceInfo/GetCommunityMembers/GetCommunityManagement
  (old {status,messages,data} envelope, error envelope codes 054-058),
  POST advances/add (+ conventional AddAdvance alias; 200, codes 502/552/524).
  Class-level ApiAuthorize: Api-Key 401/503 + Bearer 401/501 on all.
  Legacy quirks kept: GetContactDetails nr = address; CommunityModel field
  names incl. exterlnalSpaveGarages; board/management privacy flags
  (new_udostpni*) gate surname/email/phone.
- Finance (7): GET GetRentBalance {balance,lastRent{amount,createDate,
  paymentDate}} ("{0:N2} {Currency}", config key Currency, balance =
  -contact new_saldo), GetRents [{amount,createDate,status,paymentDays}],
  GetPaidRents [{amount,createDate,paymentType,name,local}] (all 298 when
  not a community member; last 13 months), POST GetIncomes/GetBills/
  GetInvoices/GetProfits (envelope, error codes 061-064, MapHelper Polish
  labels verbatim).
- RealEstate (4): POST GetLocals/GetBasements/GetGarages/GetParkings
  (envelope, error codes 067-070). Legacy bug kept: GetGarages reads
  basements (new_piwnica) and maps them onto GarageModel.
- Payment (7): POST create-payment-intent / use-payment-intent/{id} /
  create-promotion-payment-intent (+ conventional-name aliases),
  POST webhook, GET list-payment-methods, GET info-credit-card,
  POST BeginPayment (legacy stub, provider-only, 200). Shapes:
  {clientSecret,ephemeralKey,customerId,amount,currency,productId,priceId},
  promotion {response,recipientsCount,validUntil} (5 days, metadata
  purpose=service_promotion), info {currency(symbol),amount,productId,
  priceId,last4,brand} (zero-decimal rule), use-payment-intent error ->
  200 {isAcceptPayment:false,message}, success/list -> raw Stripe JSON.
  Validation 400 {message} verbatim; missing user details 400 code 515;
  no payment methods/customer 518; no product/price 560. Acceptance
  products: configured ids for BR/MX/ES/CA/US/AR/BO/CL/CO/EC/GY/PY/PE/SR/
  UY/VE, else search description+unit_label=country. Stripe via REST,
  keys Stripe_Account/Stripe_Webhook_Secret (LegacyConfig fallbacks).
  Webhook is AllowAnonymous (signature only, no Api-Key); bad signature
  400 {message}. Promotion push sending is still not wired (stage 5A wired
  marketplace order push only): recipients/devices are resolved in the
  webhook, nothing is sent yet.
- Checkout (5, Braintree): GET GetClientToken[?customerId=] -> {token} or
  200 "" on any gateway failure (legacy catch); POST Checkout (exchange
  rate openexchangerates base=currency, EUR amount = Amount/100*Rates[EUR],
  sale submit-for-settlement; success {transactionId,status} PascalCase,
  failure 400 JSON string "Error: <code> - <message>\n", bad rate 400
  "Can't convert currency"; invoice created when the pending order has a
  customer); POST CreateInvoice (fixed amount 100); GET
  GetBraintreeTransactionHistory?customerId= -> [{id,status,amount,
  currencyIsoCode,createdAt,customerId}] (legacy returned the raw Braintree
  collection; shape simplified, verify against apps). Braintree via XML
  REST, config BraintreeEnvironment/MerchantId/PublicKey/PrivateKey +
  OpenExchangeRateAppId, same names as legacy.
- Auth reconstruction (legacy ApiControllerBase is a broken symlink):
  Api-Key on all routes except the Stripe webhook; Bearer where legacy had
  [ApiAuthorize] (Community class-level, Finance rents, Payment
  promotion/info/BeginPayment, Checkout token-with-customer/sale/history);
  provider-only also accepts CRM new_stanowisko=100000006 when the token
  account type is empty. Payment create/use/list and Checkout CreateInvoice
  had no [ApiAuthorize]: missing/invalid Bearer -> 400 code 515, as legacy
  LoggedUserDetails(null) did. Old-style Finance/RealEstate: invalid token
  -> 204 (legacy returned null). CheckIsAdmin reconstructed as CRM
  PropertyManager (100000000) or matching token claim; non-admins are
  pinned to their own UserCommunityId, Finance old-style additionally
  requires selectedCommunityId = own community (or admin+switchAdmin) and
  narrows history to 13 months for non-admins (GetUserPackageNarrow is in
  the missing base class) - verify live before cutover. Error envelopes no
  longer leak exception text (legacy sent InnerException.ToString()).
  Checkout CreateInvoice uses the CRM contact id (legacy passed the SQL
  user id, which could never match a contact).
- CRM entities/fields as legacy repositories (account/contact/incident/
  new_ogoszenia/new_ksiegowy/new_czynsz/new_wplatyzaliczkiczynszowej/
  new_fakturawprowadzanie/invoice/new_przychod/new_lokal/new_piwnica/
  new_miejsceparkingowe); SQL only LoggedUserDetails
  (AspNetUserDetails UserIdCrm/UserCommunityId/StripeCustomerId).
  No live CRM/Stripe/Braintree verification yet.
