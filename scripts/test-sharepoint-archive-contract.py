#!/usr/bin/env python3
"""Offline source-contract checks for SharePoint/Presupuesto/Receptionist safeguards.

These checks do not contact Microsoft Graph, Dataverse, Stripe, Twilio, Gemini or production.
They are guardrails only; they are not integration tests.
"""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
checks = []

def require(label, path, *needles):
    text = (ROOT / path).read_text(encoding="utf-8")
    missing = [needle for needle in needles if needle not in text]
    checks.append((label, not missing, ", ".join(missing)))

require("Presupuesto upload requires authenticated ServiceProvider",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        '[ApiAuthorize(AccountType.ServiceProvider)]',
        '[Route("api/Presupuesto/UploadDocument")]')
require("Presupuesto upload verifies paid PaymentIntent",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'VerifyPresupuestoPayment(', 'verified.Outcome != "paid"')
require("Presupuesto upload validates PDF signature and size",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'bytes.Length > 4 * 1024 * 1024', 'Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-"')

require("Presupuesto upload enforces the paid document-count entitlement and allows same-file retry",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'verified.Price.DocumentCount',
        'ListContactFiles(providerId, "Presupuesto")',
        'paymentFiles.Any',
        'HttpStatusCode.Conflict',
        'document_limit_reached')
require("Presupuesto retention metadata is five years",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'createdUtc.AddYears(5)', 'retentionUntilUtc')
require("Presupuesto listing is restricted to PDF files in Presupuesto folder",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'relativeFolder, "Presupuesto"', 'EndsWith(".pdf"')
require("Receptionist archive is opt-in and fail-closed",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'ServiceAppSharePointReceptionistEnabled',
        'ServiceAppSharePointReceptionistTextArchiveEnabled',
        'matches.Count == 1')
require("Receptionist transcript has 90-day expiry metadata",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'transcriptFile.CreatedUtc', 'createdUtc.AddDays(90)', 'retentionUntilUtc')
require("Receptionist audio is not uploaded by the archiver",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'Audio recording is intentionally not handled here.',
        '"AI Receptionist/Transcripts"', '"AI Receptionist/Call Summaries"')
require("Retention deletion is disabled unless explicitly enabled",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'ServiceAppSharePointRetentionDeletionEnabled', 'if (!SettingEnabled(')
require("SharePoint upload rejects unapproved folders",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'var allowed = new HashSet<string>', 'Folder is not in the approved Contact folder set.')



require("No audio archive folder is provisioned or approved",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        '"AI Receptionist/Transcripts"', '"AI Receptionist/Call Summaries"')
storage_source = (ROOT / "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs").read_text(encoding="utf-8")
checks.append(("Audio folder is absent from storage implementation",
               "Call Recordings" not in storage_source, "audio storage path must remain absent"))

# A GET/list path must not call folder-creation helpers; it only locates existing folders.
storage = (ROOT / "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs").read_text(encoding="utf-8")
method_start = storage.index("public List<StoredFile> ListContactFiles")
method_end = storage.index("public string EnsureContactFolder", method_start)
listing_method = storage[method_start:method_end]
checks.append(("Presupuesto document listing does not create folders",
               "EnsureContactFolder(" not in listing_method and "EnsureFolder(" not in listing_method
               and "FindFolder(" in listing_method, "GET must remain read-only"))


require("Presupuesto retry preserves SharePoint creation timestamp and five-year retention",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'stored.CreatedUtc', 'createdUtc.AddYears(5)');
require("Presupuesto metadata is safely JSON-serialized",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'JsonConvert.SerializeObject(new', 'targetFileName = storedName');
require("Presupuesto CRM timeline note is idempotent by Contact and PaymentIntent",
        "RoyalApps/Areas/api/Controllers/PresupuestoController.cs",
        'var noteSubject = "Presupuesto " + paymentIntentId',
        'existingNoteQuery.Criteria.AddCondition("objectid"',
        'existingNoteQuery.Criteria.AddCondition("subject"',
        'crm.RetrieveMultiple(existingNoteQuery)');
require("SharePoint upload response returns original creation timestamp",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'CreatedUtc = (string)item["createdDateTime"]');


require("Retention deletion validates data class, sidecar target and file facet",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'var dataClass = (string)metadata["dataClass"]',
        'dataClass, "Presupuesto"',
        'dataClass, "AIReceptionistTranscript"',
        'sidecarName, targetName + ".metadata.json"',
        'x["folder"] == null && x["file"] != null');
require("SharePoint child listing requests file facet for safe retention checks",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        '$select=id,name,folder,file,webUrl,size,createdDateTime');

require("Receptionist archive filenames and CRM notes are idempotent by stable call ID",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'StableCallKey(call.Id)', 'SHA256.Create()', 'transcript-" + stableCallKey',
        'AI Receptionist transcript " + stableCallKey',
        'crm.RetrieveMultiple(existing).Entities.Any()');
require("Receptionist archive metadata uses safe JSON serialization and preserves transcript creation time",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'JsonConvert.SerializeObject(new', 'transcriptFile.CreatedUtc',
        'dataClass = "AIReceptionistTranscript"', 'dataClass = "AIReceptionistSummary"');

require("Receptionist summary metadata has no automatic expiry",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        'dataClass = "AIReceptionistSummary"', 'AI Receptionist call summary " + stableCallKey, null',
        'retentionUntilUtc.HasValue');

require("Receptionist CRM timeline notes contain real line breaks and preserve optional summary expiry",
        "RoyalApps/Areas/api/Receptionist/ReceptionistSharePointArchiver.cs",
        '"\\nSharePoint item ID: "', '"\\nDrive ID: "', 'retentionUntilUtc.HasValue');

require("SharePoint credentials are placeholders and archive/deletion flags default off",
        "RoyalApps/Web.config",
        'ServiceAppSharePointTenantId', 'ServiceAppSharePointClientId',
        'ServiceAppSharePointClientSecret', 'ServiceAppSharePointSiteId',
        'ServiceAppSharePointDriveId',
        'ServiceAppSharePointReceptionistEnabled" value="false"',
        'ServiceAppSharePointReceptionistTextArchiveEnabled" value="false"',
        'ServiceAppSharePointRetentionDeletionEnabled" value="false"');

require("SharePoint adapter rejects unconfigured placeholder credentials",
        "RoyalApps/Areas/api/Receptionist/SharePointContactStorage.cs",
        'value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0',
        'Missing protected setting: ');

failed = 0
for label, ok, detail in checks:
    print(("PASS" if ok else "FAIL") + " - " + label + ((": " + detail) if detail else ""))
    failed += 0 if ok else 1
print(f"\n{len(checks)-failed}/{len(checks)} source-contract checks passed.")
sys.exit(1 if failed else 0)
