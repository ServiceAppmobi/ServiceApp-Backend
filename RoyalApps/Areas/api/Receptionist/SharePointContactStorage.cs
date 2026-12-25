using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Newtonsoft.Json.Linq;

namespace RoyalApps.Areas.api.Receptionist
{
    /// <summary>
    /// Minimal Microsoft Graph app-only adapter for the existing ServiceApp SharePoint
    /// Documents drive. Uses Sites.Selected and never creates sharing links.
    /// Callers must supply a CRM Contact GUID resolved by trusted CRM logic.
    /// </summary>
    public sealed class SharePointContactStorage
    {
        private const string GraphRoot = "https://graph.microsoft.com/v1.0";
        private readonly string _tenantId;
        private readonly string _clientId;
        private readonly string _clientSecret;
        private readonly string _siteId;
        private readonly string _driveId;

        public SharePointContactStorage()
        {
            _tenantId = RequiredSetting("ServiceAppSharePointTenantId");
            _clientId = RequiredSetting("ServiceAppSharePointClientId");
            _clientSecret = RequiredSetting("ServiceAppSharePointClientSecret");
            _siteId = RequiredSetting("ServiceAppSharePointSiteId");
            _driveId = RequiredSetting("ServiceAppSharePointDriveId");
        }

        public sealed class StoredFile
        {
            public string DriveId { get; set; }
            public string ItemId { get; set; }
            public string Name { get; set; }
            public string WebUrl { get; set; }
            public long Size { get; set; }
            public string CreatedUtc { get; set; }
        }

        public List<StoredFile> ListContactFiles(Guid contactId, string relativeFolder)
        {
            if (contactId == Guid.Empty) throw new ArgumentException("A trusted CRM Contact GUID is required.", "contactId");
            if (!String.Equals(relativeFolder, "Presupuesto", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Only the Presupuesto folder can be listed by this method.", "relativeFolder");
            var token = AcquireToken();
            // Listing is deliberately read-only: a GET must never create folders
            // Missing folders mean there are no archived documents yet; provision them only on upload
            // or mutate the SharePoint document library as a side effect.
            var contactsFolder = FindFolder(token, null, "Contacts");
            if (contactsFolder == null) return new List<StoredFile>();
            var contactFolder = FindFolder(token, contactsFolder, contactId.ToString("D"));
            if (contactFolder == null) return new List<StoredFile>();
            var folderId = FindFolder(token, contactFolder, "Presupuesto");
            if (folderId == null) return new List<StoredFile>();
            var children = GetChildren(token, folderId);
            return children
                .Where(x => x["folder"] == null
                    && ((string)x["name"] ?? "").EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                .Select(x => new StoredFile {
                    DriveId = _driveId,
                    ItemId = (string)x["id"],
                    Name = (string)x["name"],
                    WebUrl = (string)x["webUrl"],
                    Size = (long?)x["size"] ?? 0L,
                    CreatedUtc = (string)x["createdDateTime"]
                }).ToList();
        }

        public string EnsureContactFolder(Guid contactId)
        {
            if (contactId == Guid.Empty) throw new ArgumentException("A trusted CRM Contact GUID is required.", "contactId");
            var token = AcquireToken();
            // Validate that the configured drive belongs to the configured ServiceApp site.
            Send("GET", GraphRoot + "/sites/" + Uri.EscapeDataString(_siteId) + "/drives/" + Uri.EscapeDataString(_driveId), token, null, null);
            var root = EnsureFolder(token, null, "Contacts");
            var contact = EnsureFolder(token, root, contactId.ToString("D"));
            EnsureFolder(token, contact, "Presupuesto");
            var receptionist = EnsureFolder(token, contact, "AI Receptionist");
            EnsureFolder(token, receptionist, "Transcripts");
            EnsureFolder(token, receptionist, "Call Summaries");
            EnsureFolder(token, contact, "Invoices");
            EnsureFolder(token, contact, "Other Documents");
            return contact;
        }

        public StoredFile UploadContactFile(Guid contactId, string relativeFolder, string fileName,
            byte[] content, string contentType)
        {
            if (contactId == Guid.Empty) throw new ArgumentException("A trusted CRM Contact GUID is required.", "contactId");
            if (String.IsNullOrWhiteSpace(fileName) || fileName.IndexOf('/') >= 0 || fileName.IndexOf('\\') >= 0)
                throw new ArgumentException("A simple file name is required.", "fileName");
            if (content == null) throw new ArgumentNullException("content");
            if (content.Length > 4 * 1024 * 1024)
                throw new InvalidOperationException("Files larger than 4 MB require an upload session and are not accepted by this method.");

            var token = AcquireToken();
            var contactFolder = EnsureContactFolder(contactId);
            var folderId = contactFolder;
            if (!String.IsNullOrWhiteSpace(relativeFolder))
            {
                var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                    "Presupuesto", "AI Receptionist/Transcripts",
                    "AI Receptionist/Call Summaries", "Invoices", "Other Documents"
                };
                if (!allowed.Contains(relativeFolder)) throw new ArgumentException("Folder is not in the approved Contact folder set.", "relativeFolder");
                foreach (var segment in relativeFolder.Split('/')) folderId = EnsureFolder(token, folderId, segment);
            }

            var escapedName = Uri.EscapeDataString(fileName);
            var url = GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId) +
                      "/items/" + Uri.EscapeDataString(folderId) + ":/" + escapedName + ":/content";
            var response = Send("PUT", url, token, content, contentType ?? "application/octet-stream");
            var item = JObject.Parse(response);
            return new StoredFile {
                DriveId = _driveId,
                ItemId = (string)item["id"],
                Name = (string)item["name"],
                WebUrl = (string)item["webUrl"],
                Size = (long?)item["size"] ?? content.Length,
                CreatedUtc = (string)item["createdDateTime"]
            };
        }

        /// <summary>
        /// Deletes expired files only when explicitly enabled. Each file must have a matching
        /// metadata sidecar with targetFileName, retentionUntilUtc and legalHold=false.
        /// Missing/invalid metadata, legal holds and missing target files are preserved.
        /// </summary>
        public int RunRetentionSweep()
        {
            if (!SettingEnabled("ServiceAppSharePointRetentionDeletionEnabled"))
                return 0;

            var token = AcquireToken();
            Send("GET", GraphRoot + "/sites/" + Uri.EscapeDataString(_siteId) + "/drives/" + Uri.EscapeDataString(_driveId), token, null, null);
            var roots = GetChildren(token, null);
            var contacts = roots.Find(x => String.Equals((string)x["name"], "Contacts", StringComparison.OrdinalIgnoreCase)
                && x["folder"] != null);
            return contacts == null ? 0 : SweepFolder(token, (string)contacts["id"], 0);
        }

        private int SweepFolder(string token, string folderId, int depth)
        {
            if (depth > 12) return 0;
            var children = GetChildren(token, folderId);
            int deleted = 0;
            foreach (var child in children)
            {
                if (child["folder"] != null)
                {
                    deleted += SweepFolder(token, (string)child["id"], depth + 1);
                    continue;
                }

                var sidecarName = (string)child["name"];
                if (String.IsNullOrWhiteSpace(sidecarName) || !sidecarName.EndsWith(".metadata.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var json = Send("GET", GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId)
                        + "/items/" + Uri.EscapeDataString((string)child["id"]) + "/content", token, null, null);
                    var metadata = JObject.Parse(json);
                    var dataClass = (string)metadata["dataClass"];
                    var targetName = (string)metadata["targetFileName"];
                    var expiryText = (string)metadata["retentionUntilUtc"];
                    DateTime expiry;
                    var approvedTarget = String.Equals(dataClass, "Presupuesto", StringComparison.Ordinal)
                        && !String.IsNullOrWhiteSpace(targetName)
                        && targetName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                        || String.Equals(dataClass, "AIReceptionistTranscript", StringComparison.Ordinal)
                        && !String.IsNullOrWhiteSpace(targetName)
                        && targetName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                    if (!approvedTarget
                        || !String.Equals(sidecarName, targetName + ".metadata.json", StringComparison.OrdinalIgnoreCase)
                        || !DateTime.TryParse(expiryText, null,
                            System.Globalization.DateTimeStyles.RoundtripKind, out expiry))
                        continue;
                    if ((bool?)metadata["legalHold"] == true || expiry.ToUniversalTime() > DateTime.UtcNow)
                        continue;

                    var target = children.Find(x => String.Equals((string)x["name"], targetName, StringComparison.OrdinalIgnoreCase)
                        && x["folder"] == null && x["file"] != null);
                    if (target == null) continue; // Preserve sidecar for manual reconciliation.
                    Send("DELETE", GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId)
                        + "/items/" + Uri.EscapeDataString((string)target["id"]), token, null, null);
                    Send("DELETE", GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId)
                        + "/items/" + Uri.EscapeDataString((string)child["id"]), token, null, null);
                    deleted++;
                }
                catch (Exception ex)
                {
                    // Retain the sidecar and retry on the next sweep.
                    NLog.LogManager.GetCurrentClassLogger().Error(ex, "SharePoint retention deletion failed for metadata item {0}.", sidecarName);
                }
            }
            return deleted;
        }

        private List<JObject> GetChildren(string token, string parentId)
        {
            var url = parentId == null
                ? GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId) + "/root/children?$select=id,name,folder,file,webUrl,size,createdDateTime"
                : GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId) + "/items/" + Uri.EscapeDataString(parentId) + "/children?$select=id,name,folder,file,webUrl,size,createdDateTime";
            var result = new List<JObject>();
            while (!String.IsNullOrWhiteSpace(url))
            {
                var page = JObject.Parse(Send("GET", url, token, null, null));
                var values = page["value"] as JArray;
                if (values != null) result.AddRange(values.OfType<JObject>());
                url = (string)page["@odata.nextLink"];
            }
            return result;
        }

        private string FindFolder(string token, string parentId, string name)
        {
            var values = GetChildren(token, parentId);
            foreach (var item in values)
                if (String.Equals((string)item["name"], name, StringComparison.OrdinalIgnoreCase)
                    && item["folder"] != null)
                    return (string)item["id"];
            return null;
        }

        private string EnsureFolder(string token, string parentId, string name)
        {
            string listUrl = parentId == null
                ? GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId) + "/root/children"
                : GraphRoot + "/drives/" + Uri.EscapeDataString(_driveId) + "/items/" + Uri.EscapeDataString(parentId) + "/children";
            var values = GetChildren(token, parentId);
            foreach (var item in values)
                if (String.Equals((string)item["name"], name, StringComparison.OrdinalIgnoreCase) && item["folder"] != null)
                    return (string)item["id"];

            var body = Encoding.UTF8.GetBytes(new JObject {
                ["name"] = name,
                ["folder"] = new JObject(),
                ["@microsoft.graph.conflictBehavior"] = "fail"
            }.ToString());
            try
            {
                var created = JObject.Parse(Send("POST", listUrl, token, body, "application/json"));
                return (string)created["id"];
            }
            catch (InvalidOperationException)
            {
                // Concurrent requests may create the same deterministic folder.
                // Re-read once; only treat the failure as a race if the folder now exists.
                var refreshed = GetChildren(token, parentId);
                foreach (var item in refreshed)
                    if (String.Equals((string)item["name"], name, StringComparison.OrdinalIgnoreCase)
                        && item["folder"] != null)
                        return (string)item["id"];
                throw;
            }
        }

        private string AcquireToken()
        {
            var url = "https://login.microsoftonline.com/" + Uri.EscapeDataString(_tenantId) + "/oauth2/v2.0/token";
            var form = "client_id=" + Uri.EscapeDataString(_clientId) +
                       "&client_secret=" + Uri.EscapeDataString(_clientSecret) +
                       "&scope=" + Uri.EscapeDataString("https://graph.microsoft.com/.default") +
                       "&grant_type=client_credentials";
            var bytes = Encoding.UTF8.GetBytes(form);
            var json = JObject.Parse(Send("POST", url, null, bytes, "application/x-www-form-urlencoded"));
            var token = (string)json["access_token"];
            if (String.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Microsoft identity returned no access token.");
            return token;
        }

        private static string Send(string method, string url, string token, byte[] body, string contentType)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = method;
            request.Accept = "application/json";
            request.Timeout = 60000;
            request.ReadWriteTimeout = 60000;
            if (!String.IsNullOrEmpty(token)) request.Headers["Authorization"] = "Bearer " + token;
            if (body != null) {
                request.ContentType = contentType;
                request.ContentLength = body.Length;
                using (var stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
            }
            try {
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    var responseStream = response.GetResponseStream();
                    if (responseStream == null) return String.Empty;
                    using (var reader = new StreamReader(responseStream))
                        return reader.ReadToEnd();
                }
            }
            catch (WebException ex) {
                var response = ex.Response as HttpWebResponse;
                string detail = null;
                if (response != null) using (var reader = new StreamReader(response.GetResponseStream())) detail = reader.ReadToEnd();
                throw new InvalidOperationException("Microsoft Graph request failed (" +
                    (response == null ? "network" : ((int)response.StatusCode).ToString()) + "): " + detail, ex);
            }
        }

        private static string RequiredSetting(string key)
        {
            var value = Environment.GetEnvironmentVariable(key);
            if (String.IsNullOrWhiteSpace(value)) value = ConfigurationManager.AppSettings[key];
            if (String.IsNullOrWhiteSpace(value)
                || value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new ConfigurationErrorsException("Missing protected setting: " + key);
            return value.Trim();
        }

        private static bool SettingEnabled(string key)
        {
            var value = Environment.GetEnvironmentVariable(key);
            if (String.IsNullOrWhiteSpace(value)) value = ConfigurationManager.AppSettings[key];
            return String.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
