using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// OrderRealizationDateRequest
    /// </summary>
    public class OrderRealizationDateRequest : OrderRequestBase
    {
        /// <summary>
        /// Start date
        /// </summary>
        public DateTime? StartDateTime { get; set; }
        
        /// <summary>
        /// End date
        /// </summary>
        public DateTime? EndDateTime { get; set; }

        /// <summary>
        /// Isuue description
        /// </summary>
        public string IssueDescription { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(OrderRealizationDateRequest model)
        {
            string error = OrderRequestBase.IsValid((OrderRequestBase)model);

            if (!string.IsNullOrWhiteSpace(error))
            {
                return error;
            }

            if (model.StartDateTime == null)
            {
                return CommonConsts.E252;
            }

            if (model.EndDateTime == null || model.EndDateTime <= model.StartDateTime)
            {
                return CommonConsts.E202;
            }

            return string.Empty;
        }
    }
}