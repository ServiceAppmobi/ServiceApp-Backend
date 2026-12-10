using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace RoyalApps.Areas.api.Helpers
{
    /// <summary>
    /// Best-effort acquisition telemetry. It never writes to SQL Server and must
    /// never interfere with a customer-facing API operation.
    /// </summary>
    public static class ServiceAppNewRelic
    {
        private static readonly HttpClient Client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(2)
        };

        public static IDictionary<string, object> ReadCampaignAttributes(HttpRequestMessage request)
        {
            var values = new Dictionary<string, object>();
            if (request == null) return values;

            AddHeader(request, values, "X-ServiceApp-Ref", "ref", 128);
            AddHeader(request, values, "X-ServiceApp-UTM-Source", "utmSource", 128);
            AddHeader(request, values, "X-ServiceApp-UTM-Medium", "utmMedium", 128);
            AddHeader(request, values, "X-ServiceApp-UTM-Campaign", "utmCampaign", 128);
            AddHeader(request, values, "X-ServiceApp-UTM-Content", "utmContent", 128);
            AddHeader(request, values, "X-ServiceApp-UTM-Term", "utmTerm", 128);
            AddHeader(request, values, "X-ServiceApp-App-Version", "appVersion", 64);
            return values;
        }

        public static async Task RecordAsync(string eventName, IDictionary<string, object> attributes)
        {
            try
            {
                var accountId = Environment.GetEnvironmentVariable("NEW_RELIC_ACCOUNT_ID");
                var licenseKey = Environment.GetEnvironmentVariable("NEW_RELIC_LICENSE_KEY");
                if (String.IsNullOrWhiteSpace(accountId) || String.IsNullOrWhiteSpace(licenseKey))
                    return;

                var region = (Environment.GetEnvironmentVariable("NEW_RELIC_REGION") ?? "US").Trim().ToUpperInvariant();
                var host = region == "EU"
                    ? "https://insights-collector.eu01.nr-data.net"
                    : "https://insights-collector.newrelic.com";

                var payload = new Dictionary<string, object>
                {
                    { "eventType", "ServiceAppAcquisition" },
                    { "eventName", eventName },
                    { "eventTimestampUtc", DateTime.UtcNow.ToString("o") },
                    { "application", "ServiceApp" }
                };

                if (attributes != null)
                {
                    foreach (var item in attributes)
                    {
                        if (item.Value != null && !payload.ContainsKey(item.Key))
                            payload[item.Key] = item.Value;
                    }
                }

                using (var message = new HttpRequestMessage(
                    HttpMethod.Post,
                    host + "/v1/accounts/" + Uri.EscapeDataString(accountId) + "/events"))
                {
                    message.Headers.TryAddWithoutValidation("Api-Key", licenseKey);
                    message.Content = new StringContent(
                        JsonConvert.SerializeObject(new[] { payload }),
                        Encoding.UTF8,
                        "application/json");

                    using (var response = await Client.SendAsync(message).ConfigureAwait(false))
                    {
                        // Telemetry is deliberately best-effort; do not throw into API flows.
                    }
                }
            }
            catch
            {
                // A New Relic outage or missing configuration must not break ServiceApp.
            }
        }

        private static void AddHeader(
            HttpRequestMessage request,
            IDictionary<string, object> target,
            string headerName,
            string attributeName,
            int maxLength)
        {
            IEnumerable<string> values;
            if (!request.Headers.TryGetValues(headerName, out values)) return;

            var value = System.Linq.Enumerable.FirstOrDefault(values);
            if (String.IsNullOrWhiteSpace(value)) return;

            value = value.Trim();
            if (value.Length > maxLength) value = value.Substring(0, maxLength);
            target[attributeName] = value;
        }
    }
}
