using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Newtonsoft.Json;
using NLog;
using RoyalApps.Areas.api.Repositories;

namespace RoyalApps.Areas.api.Receptionist
{
    /// <summary>
    /// Optional, fail-closed archive of AI Receptionist text records.
    /// Disabled unless both explicit feature flags are enabled after legal review.
    /// Audio recording is intentionally not handled here.
    /// </summary>
    public static class ReceptionistSharePointArchiver
    {
        private static readonly Logger Log = LogManager.GetCurrentClassLogger();

        public static void TryArchive(ReceptionistCallDto call)
        {
            if (call == null || String.IsNullOrWhiteSpace(call.Phone) || call.Transcript == null || call.Transcript.Count == 0)
                return;
            if (!Enabled("ServiceAppSharePointReceptionistEnabled")
                || !Enabled("ServiceAppSharePointReceptionistTextArchiveEnabled"))
                return;

            try
            {
                var contactId = ResolveUniqueContact(call.Phone);
                if (!contactId.HasValue)
                {
                    Log.Warn("Receptionist SharePoint archive skipped: caller phone did not resolve to exactly one CRM Contact. Call {0}", call.Id);
                    return;
                }

                var storage = new SharePointContactStorage();
                // Twilio Call SID is stable across retries. Hash it for a safe deterministic filename.
                var stableCallKey = StableCallKey(call.Id);
                var transcriptJson = JsonConvert.SerializeObject(call.Transcript);
                var summaryText = "Call: " + (call.Id ?? "") + "\nCaller: " + (call.Name ?? "")
                    + "\nPhone: " + call.Phone + "\nService: " + (call.Service ?? "")
                    + "\nTime UTC: " + (call.Time ?? "") + "\nDuration: " + (call.Duration ?? "")
                    + "\nStatus: " + (call.Status ?? "") + "\nSummary: " + (call.Summary ?? "")
                    + "\nCalendar note: " + (call.CalendarNote ?? "");

                var transcriptName = "transcript-" + stableCallKey + ".json";
                var summaryName = "summary-" + stableCallKey + ".txt";
                var transcriptFile = storage.UploadContactFile(contactId.Value, "AI Receptionist/Transcripts",
                    transcriptName, Encoding.UTF8.GetBytes(transcriptJson), "application/json");
                var summaryFile = storage.UploadContactFile(contactId.Value, "AI Receptionist/Call Summaries",
                    summaryName, Encoding.UTF8.GetBytes(summaryText), "text/plain");
                DateTime createdUtc;
                if (String.IsNullOrWhiteSpace(transcriptFile.CreatedUtc)
                    || !DateTime.TryParse(transcriptFile.CreatedUtc, null,
                        System.Globalization.DateTimeStyles.RoundtripKind, out createdUtc))
                    createdUtc = DateTime.UtcNow;
                var expires = createdUtc.AddDays(90);

                var transcriptMetadata = JsonConvert.SerializeObject(new {
                    dataClass = "AIReceptionistTranscript",
                    createdUtc = createdUtc.ToString("o"),
                    retentionUntilUtc = expires.ToString("o"),
                    legalHold = false,
                    callId = call.Id ?? "",
                    crmContactId = contactId.Value.ToString("D"),
                    targetFileName = transcriptName
                });
                var summaryMetadata = JsonConvert.SerializeObject(new {
                    dataClass = "AIReceptionistSummary",
                    createdUtc = createdUtc.ToString("o"),
                    legalHold = false,
                    callId = call.Id ?? "",
                    crmContactId = contactId.Value.ToString("D"),
                    targetFileName = summaryName
                });
                storage.UploadContactFile(contactId.Value, "AI Receptionist/Transcripts",
                    transcriptName + ".metadata.json", Encoding.UTF8.GetBytes(transcriptMetadata), "application/json");
                storage.UploadContactFile(contactId.Value, "AI Receptionist/Call Summaries",
                    summaryName + ".metadata.json", Encoding.UTF8.GetBytes(summaryMetadata), "application/json");

                CreateCrmTimelineNote(contactId.Value, transcriptFile,
                    "AI Receptionist transcript " + stableCallKey, expires, call.Id);
                CreateCrmTimelineNote(contactId.Value, summaryFile,
                    "AI Receptionist call summary " + stableCallKey, null, call.Id);
            }
            catch (Exception ex)
            {
                // Archiving must never break call completion or the existing SQL persistence path.
                Log.Error(ex, "Receptionist SharePoint text archive failed for call {0}.", call.Id);
            }
        }

        private static void CreateCrmTimelineNote(Guid contactId, SharePointContactStorage.StoredFile file,
            string subject, DateTime? retentionUntilUtc, string callId)
        {
            var crmConnection = new BaseRepository().Connection;
            using (var crm = new OrganizationService(crmConnection))
            {
                var existing = new QueryExpression("annotation")
                {
                    ColumnSet = new ColumnSet(false),
                    TopCount = 1
                };
                existing.Criteria.AddCondition("objectid", ConditionOperator.Equal, contactId);
                existing.Criteria.AddCondition("subject", ConditionOperator.Equal, subject);
                if (crm.RetrieveMultiple(existing).Entities.Any()) return;

                var note = new Entity("annotation");
                note["subject"] = subject;
                note["notetext"] = "Call ID: " + (callId ?? "")
                    + "\\nSharePoint item ID: " + file.ItemId
                    + "\\nDrive ID: " + file.DriveId
                    + (retentionUntilUtc.HasValue
                        ? "\\nRetention until UTC: " + retentionUntilUtc.Value.ToString("o") : "")
                    + "\\nPrivate SharePoint URL: " + file.WebUrl;
                note["objectid"] = new EntityReference("contact", contactId);
                crm.Create(note);
            }
        }

        private static string StableCallKey(string callId)
        {
            if (String.IsNullOrWhiteSpace(callId))
                throw new InvalidOperationException("A stable call identifier is required for archive idempotency.");
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(callId.Trim()));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        private static Guid? ResolveUniqueContact(string phone)
        {
            var digits = Digits(phone);
            if (digits.Length < 8) return null;
            var suffix = digits.Substring(digits.Length - 7);
            var query = new QueryExpression("contact");
            query.ColumnSet = new ColumnSet("contactid", "mobilephone", "telephone1");
            query.PageInfo = new PagingInfo { Count = 100, PageNumber = 1 };
            query.Criteria = new FilterExpression(LogicalOperator.And);
            var any = new FilterExpression(LogicalOperator.Or);
            any.AddCondition("mobilephone", ConditionOperator.Like, "%" + suffix);
            any.AddCondition("telephone1", ConditionOperator.Like, "%" + suffix);
            query.Criteria.AddFilter(any);

            var crmConnection = new BaseRepository().Connection;
            using (var crm = new OrganizationService(crmConnection))
            {
                var rows = crm.RetrieveMultiple(query);
                if (rows.MoreRecords) return null; // Too many candidates: fail closed.
                var matches = new HashSet<Guid>();
                foreach (var row in rows.Entities)
                {
                    var mobile = Digits(row.GetAttributeValue<string>("mobilephone"));
                    var telephone = Digits(row.GetAttributeValue<string>("telephone1"));
                    if (mobile == digits || telephone == digits)
                        matches.Add(row.Id);
                }
                return matches.Count == 1 ? matches.First() : (Guid?)null;
            }
        }

        private static string Digits(string value)
        {
            return new string((value ?? "").Where(Char.IsDigit).ToArray());
        }

        private static bool Enabled(string key)
        {
            var value = Environment.GetEnvironmentVariable(key);
            if (String.IsNullOrWhiteSpace(value)) value = ConfigurationManager.AppSettings[key];
            return String.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        private static string JsonEscape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ");
        }
    }
}
