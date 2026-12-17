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
