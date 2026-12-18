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

        /// <summary>Copy-and-paste PIX payload returned by Stripe for Brazil PIX payments.</summary>
        public string PixCode { get; set; }

        /// <summary>Hosted PIX QR image URL returned by Stripe, when available.</summary>
        public string QrImageUrl { get; set; }

        /// <summary>PIX QR expiry as a Unix timestamp, when supplied by Stripe.</summary>
        public long? PixExpiresAt { get; set; }
    }
}
