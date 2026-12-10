# ServiceApp WhatsApp marketing audience export

The private endpoint `GET /api/internal/marketing/audience` exports existing Dynamics CRM contacts whose account type is the ServiceApp customer (`100000009`) or service provider (`100000006`).

Exported fields: CRM contact ID, E.164 mobile number, exact country calling prefix, first name, role, country, city, `app_registered=true` and `app_installed=true` (installed at least once, inferred from successful app registration). CRM does not expose whether the app remains installed on the device today.

Security:
- The private controller bypasses the legacy global API-key filter only because each action enforces a dedicated token using a constant-time comparison. Do not remove the action-level token checks.
- For `GET /api/internal/marketing/audience`, supply `X-Marketing-Sync-Token` and configure `ServiceAppMarketingSyncToken` (appSettings) or `SERVICEAPP_MARKETING_SYNC_TOKEN` (environment).
- For `POST /api/internal/marketing/sync-provider-services`, supply the separate `X-Provider-Service-Sync-Token` and configure `ServiceAppProviderServiceSyncToken` (appSettings) or `SERVICEAPP_PROVIDER_SERVICE_SYNC_TOKEN` (environment). The read token must not authorize CRM writes.
- Never commit either token to source control.
- The Lead Agent consumes the export using `MARKETING_CRM_AUDIENCE_URL` and `MARKETING_CRM_SYNC_TOKEN`; its provider reconciliation call additionally requires `MARKETING_CRM_PROVIDER_SYNC_TOKEN`.

The audience GET export is read-only. The separate provider-service reconciliation POST updates only existing Contact-to-Subject service links to match the provider's authoritative Account selections. Neither operation creates CRM attributes or implies WhatsApp marketing consent. Consent is stored separately in the marketing audience service and must be captured explicitly. A CRM phone number is not an opt-in.


## Device platform and provider service synchronization

- The CRM already records device platform in `new_urzadzenia.new_Systemoperacyjny`, linked to Contact by `new_Kontakt`. Active registrations are exported as `Android`, `iOS`, or `Windows`; contacts with no active device registration are `Unknown`.
- The export now includes all Dynamics Contact and Lead records in a separate `records` collection, including records without a phone number. Lead platform is inherited only from a linked Contact (`parentcontactid`) or a unique exact phone-digit match; otherwise it is `Unknown`. No platform is guessed.
- `POST /api/internal/marketing/sync-provider-services` reconciles service catalogue links from each provider's Account to the provider's Contact, without duplicating existing links. New provider registration also creates Contact-level service links.
- Service type is stored as the existing CRM catalogue lookup to `Subject` through `new_swiadczona_usuga` (the CRM label shown as the service type / `Rodzaj usługi`). The export resolves the English catalogue label from `new_tematy_tlumaczenia` where `new_Jezyk=100000001`, and includes the stable Subject IDs. Missing English translations are not replaced with guessed translations.
- The Agent's CRM mirror stores per-record device platform and provided-service details for both Contacts and Leads. Existing CRM device-registration records remain the source of truth; no new CRM custom field is assumed.
