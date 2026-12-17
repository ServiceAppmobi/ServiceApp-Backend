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
