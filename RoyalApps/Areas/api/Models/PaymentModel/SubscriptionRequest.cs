using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class SubscriptionRequest
    {
        public string UserId { get; set; }

        public string CustomerId { get; set; }
        public string ProductId { get; set; }
        //public string PaymentMethodId { get; set; }
        public string PriceId { get; set; }

        public string IsValid()
        {
            if (!Guid.TryParse(ProductId, out var idGuid))
                return CommonConsts.E518;

            //if (string.IsNullOrEmpty(PaymentMethodId))
            //    return CommonConsts.E518;

            if (string.IsNullOrEmpty(UserId))
                return CommonConsts.E518;

            return string.IsNullOrEmpty(PriceId) ? CommonConsts.E518 : string.Empty;
        }
    }
}