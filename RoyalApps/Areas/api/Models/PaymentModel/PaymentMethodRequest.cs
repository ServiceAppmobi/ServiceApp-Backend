using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class PaymentMethodRequest
    {
        [JsonProperty("cardNumber")]
        public string CardNumber { get; set; }

        [JsonProperty("expMonth")]
        public long? ExpMonth { get; set; }

        [JsonProperty("expYear")]
        public long? ExpYear { get; set;}

        [JsonProperty("cvc")]
        public string Cvc { get; set; }
    }
}