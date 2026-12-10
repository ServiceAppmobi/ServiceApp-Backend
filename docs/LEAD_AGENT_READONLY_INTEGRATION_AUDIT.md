# Lead Agent read-only integration audit

Status: **audit only — no runtime code, credentials, CRM data, or production configuration changed.**

## Decision

Do not connect the Lead Agent to the existing WebService yet. The repository confirms that the backend uses Dynamics CRM through `XrmServiceContext`, but it does not yet establish a safe, dedicated machine-to-machine read-only contract for this integration.

The Lead Agent must remain in dry-run mode. No outbound WhatsApp/SMS and no CRM write-back are authorized by this audit.

## Verified backend facts

- The API project is `iZarzadca.WebApi`, targeting .NET Framework 4.6.1.
- `App_Start/UnityConfig.cs` creates a Unity container but contains no service/repository registrations. A new controller that depends on a repository cannot assume that constructor injection is configured.
- `App_Start/WebApiConfig.cs` enables attribute routes and the conventional `api/{controller}/{id}` route.
- Existing `ApiKeyAuthorizeAttribute` reads a single `Api-Key` value from application settings when `ValidateApiKey` is enabled. It does not provide per-client scopes or a read-only permission boundary. It is not suitable as the Lead Agent's dedicated credential without a separate design.
- Existing CRM code uses:
  - `AccountSet`, `ContactSet`, `SubjectSet`, and `new_swiadczona_usugaSet`.
  - `Account.PrimaryContactId` to associate an account with its primary contact.
  - `new_swiadczona_usuga.new_Klient` to associate a provided-service record with an account.
  - `new_swiadczona_usuga.new_swiadczona_usluga` to associate that record with a service subject.
  - `Account.BusinessTypeCode` in at least one existing provider-selection query.
  - `Contact.new_Stanowisko`, `Contact.MobilePhone`, `Contact.EMailAddress1`, `Contact.new_latGeo`, and `Contact.new_lngGeo` are referenced elsewhere in the backend.
- Existing public app methods are not safe substitutes for this integration:
  - `GetServiceProviders` is part of customer request flow and has side effects in some request paths.
  - `GetPromotionRecipients` returns nearby CRM contacts and does not establish provider eligibility, service match, contact consent, or availability.
  - Provider order methods are account/user-context operations, not a server-to-server provider directory.

## Blocking items before runtime implementation

1. **Consent field and semantics:** repository inspection did not establish the authoritative Dynamics field(s) representing permission to receive WhatsApp/SMS marketing or service alerts, the source of consent, timestamp, channel, and withdrawal semantics. Do not infer consent from the existence of a phone number or email address.
2. **Provider eligibility:** the code shows several account/contact relationships and a BusinessTypeCode filter in one workflow, but this is not enough to establish the authoritative provider predicate for every market. Confirm the valid option values and whether an account, contact, or both must be active.
3. **Location and radius:** coordinates and address fields exist, but the canonical location for a provider and the approved radius semantics must be confirmed. Missing coordinates must exclude a record; never substitute a city or default coordinates.
4. **Service taxonomy:** CRM `Subject` identifiers and parent-child relationships exist. The mapping from Lead Agent categories to canonical Subject IDs must be explicit and versioned; do not infer IDs from labels.
5. **Authentication and DI:** define a dedicated machine identity with read-only scope, secret storage/rotation, constant-time credential validation, rate limiting, and audit logging. Do not reuse the global app API key. Add and test the required dependency registrations or use an intentionally self-contained controller pattern consistent with the project's runtime.
6. **Build/test validation:** this legacy .NET Framework project must be built and tested in a compatible Windows/MSBuild environment. A repository-only static review is not proof of runtime compatibility.

## Proposed contract after blockers are resolved

A dedicated GET-only endpoint, for example:

`GET /api/LeadAgent/Providers?subjectId={guid}&cityId={guid}&radiusKm={number}&page={number}&pageSize={number}`

The endpoint must:
- require the dedicated machine identity and enforce read-only scope;
- accept canonical CRM Subject GUIDs, not free-form category names;
- return only explicitly eligible provider records;
- include only fields required for matching (opaque provider ID, display name, approved service IDs, approved location/distance, and channel-specific consent state if legally appropriate);
- never return customer records, addresses, payment data, credentials, or unrelated CRM fields;
- enforce bounded pagination, validated radius, rate limits, and audit events;
- return no records when eligibility, consent, or location is missing or ambiguous;
- perform no writes to CRM and expose no generic event/write-back route.

## Required next input from the ServiceApp data owner

The data owner must identify and verify the authoritative CRM consent field(s), provider active/eligible status, valid provider BusinessTypeCode option values, canonical service Subject IDs/mapping, and provider coordinate source. These must be checked against the actual Dynamics environment or an approved metadata export. This repository alone cannot prove live CRM option values or current data quality.

## Safety state

- No production deployment.
- No AWS, IIS, Dynamics, Twilio, or New Relic changes.
- No new database or hosting service.
- No outbound messaging.
- No merge performed.
