using Braintree;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    public class BraintreeTransactionSuccess
    {

        public string TransactionId { get; set; }

        public string Status { get; set; }

        public BraintreeTransactionSuccess(
            string transactionId,
            string status
            )
        {
            TransactionId = transactionId;
            Status = status;
        }
    }
}