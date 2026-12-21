# Contact SharePoint folders and AI Receptionist retention

Status: implementation plan on `feature/contact-sharepoint-retention`. No production configuration, CRM records, SharePoint content, or mobile API contracts are changed by this document.

## Verified baseline

- The existing backend uses the legacy ASP.NET / .NET Framework project `RoyalApps/iZarzadca.csproj`.
- Dynamics CRM connectivity already exists through the `MicrosoftDynamicsCRM` connection string, `CrmServiceClient`, and `IOrganizationService`.
- The AI Receptionist persists call metadata and transcript JSON in `dbo.ReceptionistCalls` through `ReceptionistStore`.
- `ReceptionistCallDto` has a `RecordingUrl` field, but the inspected call-completion path does not populate it. A field alone does not prove that Twilio recording is enabled or that audio exists.
- `PruneOldCalls(int retentionDays = 90)` exists, but no invocation/scheduler was found in the repository search. It must not be treated as an active retention control.
- No Microsoft Graph / SharePoint document upload or Dynamics `SharePointDocumentLocation` provisioning implementation was found in the inspected repository.
- The repository deployment notes refer to an older properties-platform host. That target is not accepted as authoritative for ServiceApp deployment without independent verification.

## Required design

### Contact folder provisioning

1. Resolve a caller/customer to exactly one existing Dynamics CRM Contact using trusted CRM identifiers. Never create or select a Contact from caller-supplied display text alone.
2. Use the immutable Dynamics Contact GUID as the folder key. The display name is metadata only and must not determine identity.
3. Provision folders idempotently under the already-approved ServiceApp SharePoint Documents library:
   - `Contacts/{contact-guid}/Contracts`
   - `Contacts/{contact-guid}/AI Receptionist/Call Recordings`
   - `Contacts/{contact-guid}/AI Receptionist/Transcripts`
   - `Contacts/{contact-guid}/AI Receptionist/Call Summaries`
   - `Contacts/{contact-guid}/Invoices`
   - `Contacts/{contact-guid}/Other Documents`
4. Store the SharePoint drive/item identifiers and folder URL as private CRM/backend metadata. Create or update the Dynamics `sharepointdocumentlocation` relationship only after confirming the existing CRM document-management configuration and correct parent site/library.
5. Use Microsoft Graph with application identity and least-privilege access. Do not create anonymous/public sharing links.
6. If matching is missing or ambiguous, do not upload into a Contact folder. Place the item into a restricted unmatched-review queue and log the reason.

### Call data and consent

- Store transcript, summary, call metadata, consent evidence, and audio as distinct data classes.
- Do not enable audio recording merely because a `RecordingUrl` property exists. First verify Twilio recording configuration and the caller notice/consent flow for each supported jurisdiction.
- Do not store audio bytes in SQL. Store the audio in the private SharePoint folder and keep its drive/item ID, checksum, content type, size, created timestamp, retention deadline, and CRM Contact reference in metadata.
- Keep existing call API response shapes unchanged. New fields, if needed internally, must be additive and must not alter existing mobile contracts.

### Initial retention policy (operational defaults; legal review required)

| Data class | Default retention | Deletion conditions |
| --- | --- | --- |
| Audio recordings | 90 days | Delete after expiry unless legal hold applies |
| Full transcripts | 90 days | Delete after expiry unless legal hold applies |
| Call summaries / appointment details | Retain only while needed for the service/contract and applicable purpose | Review against country-specific obligations; do not apply the 90-day transcript purge to these records |
| Consent evidence | As long as needed to demonstrate compliance or defend a claim | Retain according to documented legal basis and jurisdiction |
| Billing / contract records | Country-specific statutory period | Never use the transcript retention setting for these records |
| Legal hold | Until the hold is explicitly released | Suppress all automated deletion |

Every stored item must carry a data class, creation timestamp, retention deadline, legal-hold state, and deletion state. Cleanup must be idempotent, auditable, retry-safe, and separate from call completion. A failed SharePoint delete must remain visible for retry; a SQL row must not be deleted before the corresponding storage deletion is confirmed.

## Implementation sequence

1. Confirm the authoritative ServiceApp backend repository and base branch, build workflow, and deployment target. Do not rely on stale deployment notes.
2. Confirm SharePoint site, Documents drive, existing CRM document-management library configuration, app registration, Graph permissions, and service identity. Do not add credentials to source control.
3. Inspect the live CRM Contact schema and current caller-to-Contact matching rules. Add a fail-closed resolver and idempotent folder provisioner.
4. Add a SharePoint storage adapter using the repository's supported .NET Framework dependencies and the approved Graph authentication method. Avoid a dependency upgrade that changes unrelated application behavior.
5. Add document metadata/link persistence and restricted unmatched handling.
6. Implement consent-aware recording only after the legal/telephony prerequisites are verified.
7. Replace the broad call-row pruning behavior with per-data-class retention, legal holds, deletion audit, and a scheduled runner. Preserve call summaries and bookings according to their own rules.
8. Add automated tests using synthetic Contacts and synthetic calls only.
9. Build the complete solution and run regression tests for existing Receptionist endpoints, Stripe flows, CRM connectivity, and mobile API compatibility.
10. Open a draft PR for review. No production deployment or real-contact migration until tests pass and the production target/configuration are confirmed.

## Acceptance tests

- Repeated folder provisioning for the same Contact GUID returns the same folder IDs and creates no duplicates.
- Two Contacts with identical names receive separate folders.
- No folder or file is created for a missing/ambiguous Contact match.
- A file upload is private, retrievable by its stored Graph identifiers, and linked to the correct CRM Contact.
- Permission failures do not fall back to public links or another Contact's folder.
- Expired recordings/transcripts are deleted; unexpired items and legal-held items remain.
- Summary, appointment, consent, billing, and contract records are not deleted by the transcript/recording retention job.
- Failed deletion is logged and retried without losing the metadata needed to complete it.
- Existing mobile API request/response contracts and current Receptionist/payment behavior remain unchanged.

## Explicit non-actions

- No production SharePoint folder creation.
- No changes to Dynamics CRM records or document-management settings.
- No audio recording enablement.
- No SQL schema migration or deletion.
- No deployment, IIS/Elastic Beanstalk change, or mobile app change.


## Code status (2026-12-21)

A first isolated code component has been added on this feature branch:

- `RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs` implements app-only OAuth client-credentials token acquisition and private Graph folder/file operations against the configured Documents drive.
- The legacy project file includes this source file.
- The adapter provisions a Contact-GUID folder tree and accepts uploads only into the approved subfolders. Uploads over 4 MB are rejected; an upload-session implementation is still required for larger files.
- Configuration is read from appSettings: `ServiceAppSharePointTenantId`, `ServiceAppSharePointClientId`, `ServiceAppSharePointClientSecret`, `ServiceAppSharePointSiteId`, and `ServiceAppSharePointDriveId`. The client secret must be injected through the host's protected configuration/secret mechanism and must never be committed.
- This is not yet wired to CRM Contact resolution, `SharePointDocumentLocation`, Presupuesto generation, or Receptionist call persistence. No audio recording has been enabled. No retention deletion runner or metadata persistence has been added.
- No live Graph write, CRM write, build, automated test, deployment, or production change has been performed. The earlier Graph permission grant response was not independently verified; live access remains unconfirmed.

The component is deliberately fail-closed when configuration is absent and requires the caller to provide a trusted Contact GUID. Do not call it with a phone number, caller-supplied name, or Receptionist tenant ID.
