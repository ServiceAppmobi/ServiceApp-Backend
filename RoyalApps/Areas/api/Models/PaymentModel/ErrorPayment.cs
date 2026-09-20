using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class ErrorPayment
    {
        public bool isAcceptPayment { get; set; }
        public string Message { get; set; }
    }
}