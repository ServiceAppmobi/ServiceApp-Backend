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

        /// <summary>
        /// Handle a Stripe webhook event. When it is a confirmed service promotion payment,
        /// sends the "ServicePromotion" push notification to the nearest potential clients.
        /// </summary>
        /// <param name="json">raw webhook request body</param>
        /// <param name="stripeSignatureHeader">value of the Stripe-Signature header</param>
        void HandleStripeWebhookEvent(string json, string stripeSignatureHeader);
    }
}
