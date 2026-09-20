using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class BraintreeClientToken
    {

        /// <summary>
        /// Braintree client token response
        /// </summary>
        public string Token { get; set; }

        public BraintreeClientToken(string token)
        {
            Token = token;
        }
    }
}