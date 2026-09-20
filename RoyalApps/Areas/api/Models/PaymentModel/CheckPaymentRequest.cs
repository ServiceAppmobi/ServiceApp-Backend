using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// Check payment request
    /// </summary>
    public class CheckPaymentRequest
    {
        /// <summary>
        /// Transaction identifier
        /// </summary>
        public string TransactionId { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(CheckPaymentRequest model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.TransactionId))
            {
                return CommonConsts.E304;
            }

            return string.Empty;
        }
    }
}