using Braintree;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;

namespace BrainTreePaymentApp.Controllers
{
    public class CheckoutController : ApiController
    {
        public IBraintreeConfiguration config = new BraintreeConfiguration();
        public static readonly TransactionStatus[] transactionSuccessStatuses = {
                                                                                    TransactionStatus.AUTHORIZED,
                                                                                    TransactionStatus.AUTHORIZING,
                                                                                    TransactionStatus.SETTLED,
                                                                                    TransactionStatus.SETTLING,
                                                                                    TransactionStatus.SETTLEMENT_CONFIRMED,
                                                                                    TransactionStatus.SETTLEMENT_PENDING,
                                                                                    TransactionStatus.SUBMITTED_FOR_SETTLEMENT
                                                                              };
        /// <summary>
        /// This api for Genrate ClientToken
        /// </summary>
        /// <param name="customerid"></param>
        /// <returns></returns>
        [System.Web.Http.HttpGet]
        [System.Web.Http.AllowAnonymous]
        [System.Web.Http.Route("api/Checkout/GetClientToken")]
        public HttpResponseMessage GetClientToken(string customerid)
        {
            var gateway = config.GetGateway();
            var clientToken = gateway.ClientToken.Generate(new ClientTokenRequest
            {
                CustomerId = customerid
            });
            return Request.CreateResponse(HttpStatusCode.OK, clientToken);

        }
        /// <summary>
        /// This api work for create Transaction
        /// </summary>
        /// <param name="Amount"></param>
        /// <param name="PaymentMethod"></param>
        /// <param name="customerId"></param>
        /// <returns></returns>
        // POST: api/CheckoutApi
        [System.Web.Http.HttpPost]
        [System.Web.Http.AllowAnonymous]
        [System.Web.Http.Route("api/Checkout/CreatePayment")]
        public HttpResponseMessage CreatePayment(string Amount, string PaymentMethod, string customerId)
        {
            var gateway = config.GetGateway();
            Decimal amount = 0;
            
            try
            {
                amount = Convert.ToDecimal(Amount);
            }
            catch (FormatException e)
            {
                //  TempData["Flash"] = "Error: 81503: Amount is an invalid format.";
                // return RedirectToAction("New");
            }
           
           

            PaymentMethod paymentMethod = gateway.PaymentMethod.Find("gf8sq7");
           
            var nonce = PaymentMethod;//tokencc_bf_bnd2sx_rynbt3_4z77dz_5k42zc_fj5
            Result<PaymentMethodNonce> result1 = gateway.PaymentMethodNonce.Create("gf8sq7");
            String nonce1 = result1.Target.Nonce;
            var request = new TransactionRequest
            {
                Amount = amount,
                PaymentMethodNonce = nonce1,
                //PaymentMethodToken = "gf8sq7",
                CustomerId = customerId,
                Options = new TransactionOptionsRequest
                {
                    SubmitForSettlement = true,
                    StoreInVaultOnSuccess = true
                }
            };

            Result<Transaction> result = gateway.Transaction.Sale(request);
            if (result.IsSuccess())
            {
                Transaction transaction = result.Target;
               
                return Request.CreateResponse(HttpStatusCode.OK, transaction);
                // return RedirectToAction("Show", new { id = transaction.Id });
            }
            else if (result.Transaction != null)
            {
                return Request.CreateResponse(HttpStatusCode.OK, result.Transaction.Id);
                //return RedirectToAction("Show", new { id = result.Transaction.Id });
            }
            else
            {
                string errorMessages = "";
                foreach (ValidationError error in result.Errors.DeepAll())
                {
                    errorMessages += "Error: " + (int)error.Code + " - " + error.Message + "\n";
                }
                //  TempData["Flash"] = errorMessages;
                return Request.CreateResponse(HttpStatusCode.BadRequest, errorMessages);
                //return RedirectToAction("New");
            }
        }

        [System.Web.Http.HttpGet]
        [System.Web.Http.AllowAnonymous]
        [System.Web.Http.Route("api/Checkout/ShowTrasactionDetail")]
        public HttpResponseMessage ShowTrasactionDetail(string id)
        {
            var gateway = config.GetGateway();
            Transaction transaction = gateway.Transaction.Find(id);
            Customer customer = gateway.Customer.Find("553864503");
            return Request.CreateResponse(HttpStatusCode.OK, transaction);
        }
    }
}
