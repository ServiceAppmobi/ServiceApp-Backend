# ServiceApp WhatsApp marketing audience export

The private endpoint `GET /api/internal/marketing/audience` exports existing Dynamics CRM contacts whose account type is the ServiceApp customer (`100000009`) or service provider (`100000006`).

Exported fields: CRM contact ID, E.164 mobile number, exact country calling prefix, first name, role, country, city, `app_registered=true` and `app_installed=true` (installed at least once, inferred from successful app registration). CRM does not expose whether the app remains installed on the device today.

Security:
- Supply `X-Marketing-Sync-Token`.
- Configure the same secret in `ServiceAppMarketingSyncToken` (appSettings) or the AWS environment variable `SERVICEAPP_MARKETING_SYNC_TOKEN`.
- Never commit the token to source control.
- The Lead Agent consumes this endpoint using `MARKETING_CRM_AUDIENCE_URL` and `MARKETING_CRM_SYNC_TOKEN`.

This export is read-only. It does not create CRM attributes, update contacts, or imply WhatsApp marketing consent. Consent is stored separately in the marketing audience service and must be captured explicitly. A CRM phone number is not an opt-in.


## Device platform and provider service synchronization

- The CRM already records device platform in `new_urzadzenia.new_Systemoperacyjny`, linked to Contact by `new_Kontakt`. Active registrations are exported as `Android`, `iOS`, or `Windows`; contacts with no active device registration are `Unknown`.
- The export now includes all Dynamics Contact and Lead records in a separate `records` collection, including records without a phone number. Lead platform is inherited only from a linked Contact (`parentcontactid`) or a unique exact phone-digit match; otherwise it is `Unknown`. No platform is guessed.
- `POST /api/internal/marketing/sync-provider-services` reconciles service catalogue links from each provider's Account to the provider's Contact, without duplicating existing links. New provider registration also creates Contact-level service links.
- Service type is stored as the existing CRM catalogue lookup to `Subject` through `new_swiadczona_usuga` (the CRM label shown as the service type / `Rodzaj usługi`). The export resolves the English catalogue label from `new_tematy_tlumaczenia` where `new_Jezyk=100000001`, and includes the stable Subject IDs. Missing English translations are not replaced with guessed translations.
- The Agent's CRM mirror stores per-record device platform and provided-service details for both Contacts and Leads. Existing CRM device-registration records remain the source of truth; no new CRM custom field is assumed.
