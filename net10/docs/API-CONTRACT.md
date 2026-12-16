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
