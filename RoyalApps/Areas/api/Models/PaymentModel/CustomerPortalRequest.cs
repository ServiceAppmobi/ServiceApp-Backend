using Newtonsoft.Json;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class CustomerPortalRequest
    {
        [JsonProperty("sessionId")]
        public string SessionId { get; set; }
    }
}