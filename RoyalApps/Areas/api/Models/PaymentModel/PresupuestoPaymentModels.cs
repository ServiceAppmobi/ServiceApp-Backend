using System;
using Stripe;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// POST /api/Presupuesto/Prices body. CountryCode is preferred when supplied.
    /// </summary>
    public class PresupuestoPricesRequest
    {
        public string Country { get; set; }
        public string CountryCode { get; set; }
    }

    /// <summary>
    /// POST /api/Presupuesto/CreatePaymentIntent body.
    /// Plan is "INICIO" (1 document) or "COMPLETO" (3 documents);
    /// "START"/"COMPLETE" are accepted aliases. Country is an optional
    /// ISO code (AR, BR, BO, CL, CO, EC, GY, PY, PE, SR, UY, VE) or
    /// country name selecting the docs.serviceapp.mobi local price;
    /// omitted/unknown means the USD price shown in the apps.
    /// Any client-sent amount is ignored: the server price catalogue
    /// (or the matching Stripe Price, when found) decides the charge.
    /// The document fields are identifiers only; document generation
    /// stays in the apps, so no document payload is stored server-side.
    /// </summary>
    public class PresupuestoCreatePaymentIntentRequest
    {
        public string Plan { get; set; }
        public string Tier { get; set; }
        public int? DocumentCount { get; set; }
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string CompanyEmail { get; set; }
        public string ClientEmail { get; set; }
        public string DocumentNumber { get; set; }
        public string Trade { get; set; }
    }

    /// <summary>
    /// POST /api/Presupuesto/ConfirmPayment and
    /// POST /api/Presupuesto/CancelPayment body. paymentIntentId is the
    /// Stripe PaymentIntent id returned by CreatePaymentIntent.
    /// </summary>
    public class PresupuestoConfirmPaymentRequest
    {
        public string PaymentIntentId { get; set; }
        public string Plan { get; set; }
        public string Tier { get; set; }
        public int? DocumentCount { get; set; }
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string CompanyEmail { get; set; }
        public string ClientEmail { get; set; }
        public string DocumentNumber { get; set; }
        public string Trade { get; set; }
    }

    /// <summary>
    /// Server-side Presupuesto price for one plan/country. AmountMinor is
    /// in the Stripe minor unit of Currency. ProductId/PriceId are set
    /// when the price was resolved from the Stripe catalogue (the
    /// docs.serviceapp.mobi products) or from a configured price id;
    /// Source is "stripe_price", "configured_price" or "catalogue".
    /// </summary>
    public class PresupuestoPriceInfo
    {
        public string Plan { get; set; }
        public int DocumentCount { get; set; }
        public string CountryCode { get; set; }
        public long AmountMinor { get; set; }
        public string Currency { get; set; }
        public string ProductId { get; set; }
        public string PriceId { get; set; }
        public string Source { get; set; }
    }

    /// <summary>
    /// Created Presupuesto PaymentIntent plus the server price used.
    /// </summary>
    public class PresupuestoPaymentData
    {
        public PaymentIntent PaymentIntent { get; set; }
        public PresupuestoPriceInfo Price { get; set; }
    }

    /// <summary>
    /// Result of checking a Presupuesto payment. Outcome is one of
    /// "paid", "pending" or "invalid". Only "paid" may release the
    /// document in the apps. Price is the price bound to the intent.
    /// </summary>
    public class PresupuestoVerifyResult
    {
        public string Outcome { get; set; }
        public string Message { get; set; }
        public string PaymentIntentId { get; set; }
        public string PaymentIntentStatus { get; set; }
        public PresupuestoPriceInfo Price { get; set; }
        public string CompanyEmail { get; set; }
        public string ClientEmail { get; set; }
        public string DocumentNumber { get; set; }
    }

    /// <summary>
    /// Result of cancelling a Presupuesto payment.
    /// </summary>
    public class PresupuestoCancelResult
    {
        public bool Success { get; set; }
        public string Status { get; set; }
        public string Message { get; set; }
    }
}
