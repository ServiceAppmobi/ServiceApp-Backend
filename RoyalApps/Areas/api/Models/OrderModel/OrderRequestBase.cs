using RoyalApps.Areas.api.Consts;
using System;

namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// ServiceRequestBase
    /// </summary>
    public class OrderRequestBase
    {
        /// <summary>
        /// Service identifier
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(OrderRequestBase model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (model.Id == Guid.Empty )
            {
                return CommonConsts.E168;
            }

            return string.Empty;
        }
    }
}