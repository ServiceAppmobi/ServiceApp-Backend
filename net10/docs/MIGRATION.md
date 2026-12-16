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
