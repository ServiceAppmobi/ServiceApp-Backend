using Stripe;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class StripePaymentIntentData
    {
        public PaymentIntent PaymentIntent { get; set; }
        public decimal? Amount { get; set; }
        public string Currency { get; set; }
        public string ProductId { get; set; }
        public string PriceId { get; set; }
    }
}