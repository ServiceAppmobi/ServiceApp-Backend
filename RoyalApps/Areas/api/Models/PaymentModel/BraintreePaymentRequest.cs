using RoyalApps.Areas.api.Models.AccountModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class BraintreePaymentRequest
    {
        public UserProfile User { get; set; }
        public Decimal Amount { get; set; }
        public string Currency { get; set; }
        public string Nonce { get; set; }
        public Guid OrderId { get; set; }
        public PaymentNonce PaymentNonce { get; set; }

    }

    public class PaymentNonce
    {
        public string Type { get; set; }
        public string Description { get; set; }
        public Dictionary<String, Object> nonce { get; set; }

        // Credit Card
        public string LastFour { get; set; }
        public string CardType { get; set; }

        // Paypal
        public string ClientMetadataId { get; set; }
        public string Email { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string PayerId { get; set; }
        public string Phone { get; set; }
        public string ShippingAddress { get; set; }

        // Venmo
        public string Username { get; set; }
        public string TypeLabel { get; set; }

        // Google Pay
        public string BillingAddress { get; set; }
        //public string ShippingAddress { get; set; }
        //public string CardType { get; set; }
        //public string LastFour { get; set; }


    }
}