using System;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// Stripe payment intent data for a service promotion purchase
    /// </summary>
    public class PromotionPaymentIntentData : StripePaymentIntentData
    {
        /// <summary>
        /// Number of nearby potential clients that will be notified once the payment is confirmed by Stripe
        /// </summary>
        public int RecipientsCount { get; set; }

        /// <summary>
        /// Expiry (UTC) of the promotion notifications sent to recipients
        /// </summary>
        public DateTime ValidUntil { get; set; }
    }
}
