# ServiceApp Mobile WebService (.NET 10, Linux)

Parallel replacement for the legacy .NET Framework backend, **mobile apps only**.
The console/MVC portal is intentionally omitted. Goal: identical API contract
(endpoints, JSON, auth headers, tokens) so iOS/Android need **no changes**;
cutover is a DNS switch to the same hostname.

Status: stage 5A+5B+5C+5D integrated (push sending/Places/billing
pix-verify-cancel, Receptionist calls/bookings/voices/live-token/Twilio,
Community/Finance/Payment/Checkout/RealEstate, Linux deploy plan +
contract diff). Health, auth/register, marketplace core
(Service/Provider/Client/Dictionaries/Notifications), GetUserData CRM
profile, Receptionist tenant provision, billing plans/usage/
subscribe-native/checkout/pix/verify/cancel, Stripe webhook, 402 gate;
contract tests. See docs/MIGRATION.md, docs/CONTRACT-DIFF.md and
docs/DEPLOY-LINUX.md (plan only, nothing deployed).

## Run
```
docker build -t serviceapp-mobile-api .
docker run -p 8080:8080 --env-file .env serviceapp-mobile-api
curl localhost:8080/api/Account/healthCheck
curl "localhost:8080/api/billing/plans?country=BR"
```
Secrets come only from environment variables (same names as legacy Web.config
appSettings). Never commit secret values. See .env.example.

Build: `cd net10 && docker build -t serviceapp-mobile-api .`
