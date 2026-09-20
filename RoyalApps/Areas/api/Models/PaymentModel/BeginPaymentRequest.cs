using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// Begin payment request
    /// </summary>
    public class BeginPaymentRequest
    {
        public Guid OrderId { get; set; }

        public static string IsValid(BeginPaymentRequest request)
        {
            return request == null || request.OrderId == Guid.Empty
                ? "OrderId is required."
                : string.Empty;
        }
    }
}