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
            return Ok(new
            {
                exported_at_utc = DateTime.UtcNow,
                source = "Dynamics CRM",
                total = contacts.Count,
                contacts = contacts
            });
        }
    }
}
