using System;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.API.Models;
using System.Globalization;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Model;
using Stripe;

namespace RoyalApps.Areas.api.Repositories.PaymentRepository
{
    /// <summary>
    /// Payment repository interface
    /// </summary>
    public interface IPaymentRepository
    {
        /// <summary>
        /// Check payment
        /// </summary>
        /// <param name="transactionId"></param>
        /// <returns></returns>
        OperationResult<PaymentDetails> CheckPayment(string transactionId, CultureInfo culture);
                
        ResponseModel GetPriceInfo(string userId, string userStripeId);        
        Price GetStripePrice(string productName);
                
        ResponseModel AttachUserPaymentMethod(string userStripeId, string paymentMethod);
        ResponseModel GetEphemeralKey(string stripeCustomerId);
        ResponseModel CreatePaymentMethod(string stripeCustomerid, PaymentMethodRequest req);
        ResponseModel CreatePaymentIntent(string stripeCustomerid, Guid providerUserId, Guid orderId);
        ResponseModel LisofOfPaymentmethods(string userStripeId);
        ResponseModel UsePaymentIntent(string stripeCustomerid, Guid userId, string paymnetIntentId);

        /// <summary>
        /// Create a Stripe payment intent for a paid service promotion broadcast
        /// </summary>
        /// <param name="stripeCustomerid"></param>
        /// <param name="providerUserId">provider contact identifier</param>
        /// <param name="request"></param>
        ResponseModel CreatePromotionPaymentIntent(string stripeCustomerid, Guid providerUserId, SendServicePromotionRequest request);

        /// <summary>Create a Brazil/BRL PIX PaymentIntent for a service promotion. Notifications remain webhook-gated.</summary>
        ResponseModel CreatePromotionPixPaymentIntent(string stripeCustomerId, Guid providerUserId, SendServicePromotionRequest request);

        /// <summary>
        /// Handle a Stripe webhook event. When it is a confirmed service promotion payment,
        /// sends the "ServicePromotion" push notification to the nearest potential clients.
        /// </summary>
        /// <param name="json">raw webhook request body</param>
        /// <param name="stripeSignatureHeader">value of the Stripe-Signature header</param>
        void HandleStripeWebhookEvent(string json, string stripeSignatureHeader);

        /// <summary>
        /// Return the provider's Stripe customer id, creating and persisting
        /// a Stripe customer first when the account has none (or it was
        /// deleted in Stripe). Returns null when no customer can be ensured.
        /// </summary>
        string EnsureStripeCustomer(Aspnetuserdetails userDetails);

        /// <summary>
        /// Current acceptance-fee price for an order country, or null when no
        /// Stripe acceptance product/price is configured for it.
        /// </summary>
        AcceptancePriceInfo GetAcceptancePrice(string countryName);

        /// <summary>
        /// Create a separate PIX PaymentIntent for the acceptance fee of a
        /// Brazil/BRL order. Response data is <see cref="AcceptancePixData"/>.
        /// </summary>
        ResponseModel CreateAcceptancePixPaymentIntent(string stripeCustomerId, Guid providerUserId, Guid orderId,
            string countryName, string payerName, string payerEmail, string taxId);

        /// <summary>
        /// Check whether the acceptance fee for an order was truly paid.
        /// The given PaymentIntent is checked first; because the apps verify
        /// a PIX payment with the original card acceptanceId, a succeeded
        /// matching PIX intent on the same Stripe customer is also accepted.
        /// Only an outcome of "paid" may accept the order.
        /// </summary>
        AcceptanceVerifyResult VerifyAcceptancePayment(string acceptanceId, string stripeCustomerId,
            Guid providerUserId, Guid orderId, string countryName);

        /// <summary>
        /// Cancel the acceptance PaymentIntent (and any other still-payable
        /// acceptance intent for the same order/provider) when it is
        /// cancelable. Never un-accepts an order.
        /// </summary>
        AcceptanceCancelResult CancelAcceptancePayment(string acceptanceId, string stripeCustomerId,
            Guid providerUserId, Guid orderId);

        /// <summary>
        /// Server-side Presupuesto price for a plan (INICIO 1 document /
        /// COMPLETO 3 documents) and optional docs.serviceapp.mobi
        /// country. Resolves the matching Stripe Price from the
        /// configured price id or the Stripe product catalogue when
        /// present, otherwise the server price catalogue. Null for an
        /// unknown/mismatched plan.
        /// </summary>
        PresupuestoPriceInfo GetPresupuestoPrice(string plan, int? documentCount, string country);

        /// <summary>
        /// Create a Stripe card PaymentIntent for a Presupuesto plan at
        /// the given server price, bound to the provider by metadata
        /// (purpose=presupuesto). Never trusts a client-sent amount.
        /// </summary>
        PresupuestoPaymentData CreatePresupuestoPaymentIntent(string stripeCustomerId, Guid providerUserId,
            PresupuestoPriceInfo price, string companyEmail, string clientEmail,
            string documentNumber, string trade);

        /// <summary>
        /// Check whether a Presupuesto PaymentIntent was truly paid by
        /// this provider at the server price bound into its metadata.
        /// Only an outcome of "paid" may release the document.
        /// </summary>
        PresupuestoVerifyResult VerifyPresupuestoPayment(string paymentIntentId, string stripeCustomerId,
            Guid providerUserId);

        /// <summary>
        /// Cancel a not-yet-paid Presupuesto PaymentIntent bound to
        /// this provider. A succeeded intent is never cancelled.
        /// </summary>
        PresupuestoCancelResult CancelPresupuestoPayment(string paymentIntentId, string stripeCustomerId,
            Guid providerUserId);
    }
}
