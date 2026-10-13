using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class PaymentIntentResponse
    {
        [JsonProperty("clientSecret")]
        public string ClientSecret { get; set; }

        [JsonProperty("ephemeralKey")]
        public string EphemeralKey { get; set; }

        [JsonProperty("customerId")]
        public string CustomerId { get; set; }

        [JsonProperty("amount")]
        public decimal? Amount { get; set; }

        [JsonProperty("currency")]
        public string Currency { get; set; }

        [JsonProperty("productId")]
        public string ProductId { get; set; }

        [JsonProperty("priceId")]
        public string PriceId { get; set; }
    }
}