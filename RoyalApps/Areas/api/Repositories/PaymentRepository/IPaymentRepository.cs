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
    }
}
