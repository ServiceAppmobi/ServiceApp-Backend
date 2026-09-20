using Newtonsoft.Json;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class CreateCheckoutSessionRequest
    {
        [JsonProperty("amount")]
        public long? Amount { get; set; }

        [JsonProperty("paymentMethodId")]
        public string PaymentMethodId { get; set; }

        [JsonProperty("currency")]
        public string Currency { get; set; }

    }
}