using Newtonsoft.Json;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class ErrorMessage
    {
        [JsonProperty("message")]
        public string Message { get; set; }
    }
}