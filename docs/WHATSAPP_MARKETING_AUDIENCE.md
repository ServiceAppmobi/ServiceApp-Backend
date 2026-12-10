# ServiceApp WhatsApp marketing audience export

The private endpoint `GET /api/internal/marketing/audience` exports existing Dynamics CRM contacts whose account type is the ServiceApp customer (`100000009`) or service provider (`100000006`).

Exported fields: CRM contact ID, E.164 mobile number, exact country calling prefix, first name, role, country, city, `app_registered=true` and `app_installed=true` (installed at least once, inferred from successful app registration). CRM does not expose whether the app remains installed on the device today.

Security:
- Supply `X-Marketing-Sync-Token`.
- Configure the same secret in `ServiceAppMarketingSyncToken` (appSettings) or the AWS environment variable `SERVICEAPP_MARKETING_SYNC_TOKEN`.
- Never commit the token to source control.
- The Lead Agent consumes this endpoint using `MARKETING_CRM_AUDIENCE_URL` and `MARKETING_CRM_SYNC_TOKEN`.

This export is read-only. It does not create CRM attributes, update contacts, or imply WhatsApp marketing consent. Consent is stored separately in the marketing audience service and must be captured explicitly. A CRM phone number is not an opt-in.
