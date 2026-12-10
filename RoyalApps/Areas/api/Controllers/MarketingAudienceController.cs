using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Web.Http;
using RoyalApps.Areas.API.Repostories;

namespace RoyalApps.Areas.api.Controllers
{
    /// <summary>
    /// Private service-to-service export of existing ServiceApp CRM contacts for consent-gated marketing.
    /// </summary>
    [RoutePrefix("api/internal/marketing")]
    [AllowAnonymous]
    public class MarketingAudienceController : ApiController
    {
        private readonly IHomeApiRepository homeApiRepository;

        public MarketingAudienceController(IHomeApiRepository homeApiRepository)
        {
            this.homeApiRepository = homeApiRepository;
        }

        private static bool FixedTimeEquals(string left, string right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;
            var difference = 0;
            for (var i = 0; i < left.Length; i++)
                difference |= left[i] ^ right[i];
            return difference == 0;
        }

        [HttpPost]
        [Route("sync-provider-services")]
        public IHttpActionResult SyncProviderServices()
        {
            // This endpoint mutates CRM links and therefore uses a distinct credential
            // from the read-only audience export.
            var expected = ConfigurationManager.AppSettings["ServiceAppProviderServiceSyncToken"] ?? Environment.GetEnvironmentVariable("SERVICEAPP_PROVIDER_SERVICE_SYNC_TOKEN");
            if (string.IsNullOrWhiteSpace(expected))
                return Content(HttpStatusCode.ServiceUnavailable, new { error = "Provider service sync is not configured." });

            IEnumerable<string> suppliedValues;
            var supplied = Request.Headers.TryGetValues("X-Provider-Service-Sync-Token", out suppliedValues)
                ? suppliedValues.FirstOrDefault()
                : null;
            if (string.IsNullOrWhiteSpace(supplied) || !FixedTimeEquals(supplied, expected))
                return Content(HttpStatusCode.Forbidden, new { error = "Invalid provider service sync token." });

            var created = homeApiRepository.SyncProviderServicesToContacts();
            return Ok(new
            {
                source = "Dynamics CRM",
                operation = "provider_service_contact_reconciliation",
                contact_service_links_created = created,
                duplicate_links_created = 0
            });
        }

        [HttpGet]
        [Route("audience")]
        public IHttpActionResult GetAudience()
        {
            var expected = ConfigurationManager.AppSettings["ServiceAppMarketingSyncToken"] ?? Environment.GetEnvironmentVariable("SERVICEAPP_MARKETING_SYNC_TOKEN");
            if (string.IsNullOrWhiteSpace(expected))
                return Content(HttpStatusCode.ServiceUnavailable, new { error = "Marketing sync is not configured." });

            IEnumerable<string> suppliedValues;
            var supplied = Request.Headers.TryGetValues("X-Marketing-Sync-Token", out suppliedValues)
                ? suppliedValues.FirstOrDefault()
                : null;
            if (string.IsNullOrWhiteSpace(supplied) || !FixedTimeEquals(supplied, expected))
                return Content(HttpStatusCode.Forbidden, new { error = "Invalid marketing sync token." });

            var contacts = homeApiRepository.GetMarketingAudience();
            var records = homeApiRepository.GetMarketingCrmRecords();
            return Ok(new
            {
                exported_at_utc = DateTime.UtcNow,
                source = "Dynamics CRM",
                total = contacts.Count,
                contacts = contacts,
                crm_records_total = records.Count,
                records = records
            });
        }
    }
}
