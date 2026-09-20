using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{

    public class ExchangeRateResponse
    {

        public string Disclaimer { get; set; }
        public string License { get; set; }
        public double Timestamp { get; set; }
        public string Base { get; set; }
        public Dictionary<string, double> Rates { get; set; }

        public bool? Error { get; set; }
        public string Message { get; set; }
        public string Description { get; set; }

        public ExchangeRateResponse()
        {
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public override string ToString()
        {
            return base.ToString();
        }
    }
}