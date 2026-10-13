using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class StripePriceInfo
    {
        public string Currency { get; set; }
        public decimal? Amount { get; set; }
        public string ProductId { get; set; }
        public string PriceId { get; set; }
       
        public string Last4 { get; set; }
        public string Brand { get; set; }
    }
}