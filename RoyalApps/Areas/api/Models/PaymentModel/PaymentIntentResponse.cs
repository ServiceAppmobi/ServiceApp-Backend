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
    }
}