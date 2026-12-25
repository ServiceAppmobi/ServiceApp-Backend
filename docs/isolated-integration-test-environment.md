# Isolated integration-test environment runbook

Status: preparation only. This repository change does not provision cloud resources, alter production, or create CRM/SharePoint data.

## Safety decision

Do not use `https://manageronline.sharepoint.com/sites/ServiceApp` as a test target. It is the existing ServiceApp site and no isolated test boundary has been verified. The SharePoint connector can read that site, but that delegated access does not prove that the backend app-only identity has access.

Do not point tests at the existing production Dataverse organization, SQL database, Stripe live mode, Twilio live messaging/voice, or production Gemini endpoints.

## Target topology

Create/identify these isolated resources before running integration tests:

1. Dataverse sandbox environment with a dedicated test solution and synthetic Contact records only.
2. Dedicated SharePoint test site (preferred) or a separately governed test tenant. Do not reuse the production ServiceApp site. Create a dedicated Documents library and grant the backend app only site-scoped access.
3. Dedicated Entra application identity for the test environment, with Microsoft Graph application permission `Sites.Selected` and an explicit write grant only on the test site. Keep client secret/certificate in the test host secret store; never in GitHub files, logs, or chat.
4. Isolated backend test host using the test Dataverse connection, test SharePoint site/drive IDs, and test-only feature flags. No production connection strings or secret reuse.
5. Test-only SQL database/schema for Receptionist call persistence.
6. Stripe test mode and transport fakes/stubs for Twilio and Gemini. No real calls, SMS, recording, charges, or customer data.

## Required configuration names

Use protected host secrets/configuration, not committed values:

- `ServiceAppSharePointTenantId`
- `ServiceAppSharePointClientId`
- `ServiceAppSharePointClientSecret` (or certificate-based credential if supported)
- `ServiceAppSharePointSiteId` (test site only)
- `ServiceAppSharePointDriveId` (test Documents drive only)
- `ServiceAppSharePointReceptionistEnabled=false` until text-archive tests are explicitly enabled
- `ServiceAppSharePointReceptionistTextArchiveEnabled=false` until test fixtures are ready
- `ServiceAppSharePointRetentionDeletionEnabled=false` except during disposable test runs
- Separate test Dataverse and SQL connection settings; never copy production values into test.

## Provisioning gates

- [ ] Identify or create a Dataverse sandbox; record environment URL and environment ID in the restricted environment inventory.
- [ ] Create or identify a dedicated SharePoint test site and Documents library.
- [ ] Verify the test app's Graph token acquisition using the test identity.
- [ ] Verify the app-only `Sites.Selected` grant by a read/write probe inside the test site only.
- [ ] Verify the app cannot access the production ServiceApp site.
- [ ] Configure the isolated backend host and test-only secrets.
- [ ] Confirm SQL, Stripe, Twilio, and Gemini are test-only or stubbed.
- [ ] Add synthetic test Contacts with unique GUIDs and controlled phone numbers.
- [ ] Capture cleanup/teardown procedure before creating test artifacts.

## Integration test matrix

| Area | Test | Expected result |
|---|---|---|
| Folder provisioning | Provision same Contact GUID twice | Same folder IDs; no duplicates |
| Contact isolation | Two Contacts with identical display names | Separate GUID-keyed folders |
| Resolver | No match or multiple phone matches | Fail closed; no upload |
| Permissions | Test app accesses another/unapproved site | Denied; no fallback |
| Presupuesto upload | Valid paid test PaymentIntent and PDF | One private PDF in correct Contact folder |
| Retry | Repeat same upload after simulated timeout | Same logical document; no duplicate |
| Listing | List Contact Presupuesto documents | Only Presupuesto PDFs; no sidecars or receptionist files |
| CRM link | Upload completes | CRM annotation points to correct Contact and SharePoint item |
| Receptionist text | Synthetic completed call with one Contact match | Transcript and summary archived separately |
| Receptionist ambiguity | Unknown/ambiguous caller | No archive to any Contact |
| Audio | Call fixture includes no recording | No audio recording or audio upload |
| Retention dry run | Expired and unexpired fixtures | Only eligible expired items selected |
| Retention legal hold | Expired item with legal hold | Preserved |
| Retention retry | Simulated delete failure | Metadata remains; retry is possible |
| Regression | Existing API/payment contract tests | No changed mobile API or Stripe live behavior |

## Execution order

1. Provision and verify isolated Dataverse and SharePoint.
2. Verify app-only Graph access and production-site denial.
3. Run folder, CRM relationship, PDF upload/list/retry tests.
4. Run Receptionist text-only archive tests using synthetic calls.
5. Run retention in dry-run mode, then destructive deletion only in disposable test site.
6. Run complete backend build and regression suite.
7. Record logs, test IDs, artifact IDs, and outcomes in a test report. Redact tokens, secrets, phone numbers, and personal data.
8. Only after all gates pass, request review of the draft PRs. No automatic merge or production deployment.

## Current blockers

- No isolated Dataverse environment has been identified or connected.
- No dedicated SharePoint test site has been provisioned/verified.
- Backend app-only Graph access has not been proven; delegated SharePoint connector access is not equivalent.
- No isolated host secrets/configuration have been verified.
- No end-to-end CRM/SharePoint integration test has been executed.

## Explicit non-actions

No production site writes, production CRM records, production SQL changes, live Stripe charges, live Twilio calls/messages, audio recording, production deployment, or mobile release.

## Verification update (2026-12-22)

- Delegated SharePoint discovery successfully resolved the existing ServiceApp site and its Documents library. This confirms only the signed-in connector's read access and the site/drive identifiers; it does not prove backend app-only `Sites.Selected` access.
- No isolated Dataverse sandbox or dedicated SharePoint test site is currently exposed through the connected provisioning tools. No test site was created and no writes were made to the production ServiceApp site.
- The backend build and source-contract checks passed on commit `18ba6959f37c52cb9a5a1ad27a4f3c54c9d0bcd7`. A follow-up formatting correction was committed after that run and requires a fresh build before it can be considered validated.
- Behavioral tests against fake Graph/CRM transports are not yet present. The existing source-contract checks are static checks and must not be represented as runtime or end-to-end integration tests.
