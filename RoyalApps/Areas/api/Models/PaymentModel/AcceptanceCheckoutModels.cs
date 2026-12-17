using System;
using Stripe;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// POST /api/Provider/VerifyAcceptance and /api/Provider/CancelAcceptance body.
    /// acceptanceId is the Stripe PaymentIntent id returned by AcceptanceCheckout.
    /// </summary>
    public class AcceptanceVerifyRequest
    {
        public Guid Id { get; set; }
        public string AcceptanceId { get; set; }
    }

    /// <summary>
    /// POST /api/PixPayment/AcceptancePix body (Brazil / BRL only).
    /// </summary>
    public class AcceptancePixRequest
    {
        public Guid Id { get; set; }
        public string AcceptanceId { get; set; }
        public string PayerName { get; set; }
        public string PayerEmail { get; set; }
        public string TaxId { get; set; }
    }

    /// <summary>
    /// CRM state of an order from the point of view of one provider, used to
    /// authorize the acceptance checkout without accepting the order before
    /// the acceptance fee is paid.
    /// </summary>
    public class AcceptanceOrderState
    {
        public bool Found { get; set; }
        public bool BelongsToProvider { get; set; }
        public bool AlreadyAccepted { get; set; }
        public bool IsUnavailable { get; set; }
        public bool IsInactive { get; set; }
        public bool PaymentRequired { get; set; }
        public string CountryName { get; set; }
        public Guid AccountId { get; set; }
    }

    /// <summary>
    /// Current Stripe acceptance-fee price for an order country.
    /// </summary>
    public class AcceptancePriceInfo
    {
        public long AmountMinor { get; set; }
        public string Currency { get; set; }
        public string ProductId { get; set; }
        public string PriceId { get; set; }
        public string CountryName { get; set; }
    }

    /// <summary>
    /// Created PIX PaymentIntent plus the copy-paste PIX code for the apps.
    /// </summary>
    public class AcceptancePixData
    {
        public PaymentIntent PaymentIntent { get; set; }
        public string PixCode { get; set; }
        public string QrImageUrl { get; set; }
        public long? ExpiresAt { get; set; }
        public long AmountMinor { get; set; }
        public string Currency { get; set; }
    }

    /// <summary>
    /// Result of checking a Stripe acceptance payment. Outcome is one of
    /// "paid", "pending" or "invalid". Only "paid" may accept the order.
    /// </summary>
    public class AcceptanceVerifyResult
    {
        public string Outcome { get; set; }
        public string Message { get; set; }
        public string PaymentIntentId { get; set; }
        public string PaymentIntentStatus { get; set; }
    }

    /// <summary>
    /// Result of cancelling a Stripe acceptance payment.
    /// </summary>
    public class AcceptanceCancelResult
    {
        public bool Success { get; set; }
        public string Status { get; set; }
        public string Message { get; set; }
    }
}
