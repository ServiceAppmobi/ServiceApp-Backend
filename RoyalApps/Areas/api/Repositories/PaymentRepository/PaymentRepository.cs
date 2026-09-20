using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Linq;
using System.Web;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.api.Consts;
using System.Globalization;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using NHibernate;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.ResponseModel;
using Stripe;
using Xrm;
using RoyalApps.Areas.api.Models.Consts;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Model;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;

namespace RoyalApps.Areas.api.Repositories.PaymentRepository
{
    /// <summary>
    /// Payment repository
    /// </summary>
    public class PaymentRepository : BaseRepository, IPaymentRepository
    {
        private readonly ISession _session;
        private readonly IHomeApiRepository _homeApiRepository;
      
        public PaymentRepository(ISession session, IHomeApiRepository homeApiRepository)
        {
            _session = session;
            _homeApiRepository = homeApiRepository;           
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
        }

        /// <summary>
        /// Check payment
        /// </summary>
        /// <param name="transactionId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public OperationResult<PaymentDetails> CheckPayment(string transactionId, CultureInfo culture)
        {
            return new OperationResult<PaymentDetails>(false, 
                new API.Models.ErrorMessage { Code = CommonConsts.E303,
                    Message = errorCodeResources.GetString($"E{CommonConsts.E303}", culture)
                });
        }

        
        /// <summary>
        /// Get product price 
        /// </summary>
        /// <param name="productId"></param>
        /// <returns></returns>
        public ResponseModel GetPriceInfo(string userCrmId, string userStripeId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == new Guid(userCrmId));

                    StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                    var options = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var service = new ProductService();

                    var product = service.List(options).FirstOrDefault(x => x.UnitLabel == user.new_Kraj?.Name && x.Description == "Acceptance of an Service Request");

                    var price = GetStripePrice(product.Name); 
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560); 

                    var currency = price.Currency.ToUpper();

                    var opt = new PaymentMethodListOptions
                    {
                        Customer = userStripeId,
                        Type = "card",
                    };
                    var serv = new PaymentMethodService();
                    var paymentMethod = serv.List(opt);

                    var response = new StripePriceInfo
                    {
                        Amount = PaymentConsts.ZeroDecimalCurrencies.Contains(currency)
                            ? price.UnitAmountDecimal
                            : price.UnitAmountDecimal / 100,
                        Currency = TryGetCurrencysymbols(currency),
                        Brand = paymentMethod.Data[0].Card.Brand,
                        Last4 = paymentMethod.Data[0].Card.Last4
                    };

                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
                }
            }
        }      

        /// <summary>
        /// Create new Payment method
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public ResponseModel CreatePaymentMethod(string stripeCustomerid, PaymentMethodRequest req)
        {
            var options = new PaymentMethodCreateOptions
            {
                Type = "card",               
                Card = new PaymentMethodCardOptions
                {
                    Number = req.CardNumber,
                    ExpMonth = req.ExpMonth,
                    ExpYear = req.ExpYear,
                    Cvc = req.Cvc,
                },
            };
            var service = new PaymentMethodService();
            var response = service.Create(options);
            AttachUserPaymentMethod(stripeCustomerid, response.Id);
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
        }
        
        /// <summary>
        /// Create payment intent
        /// </summary>
        /// <param name="stripeCustomerid"></param>
        /// <param name="data"></param>
        /// <returns></returns>
        public ResponseModel CreatePaymentIntent(string stripeCustomerid, Guid providerUserId, Guid orderId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var accountId = svcContext.AccountSet
                        .Where(x => x.PrimaryContactId.Id == providerUserId)
                        .Select(x => x.Id)
                        .FirstOrDefault();
                    var order = svcContext.CreateQuery<new_zlecenieuslugi>()
                        .FirstOrDefault(x => x.Id == orderId && x.new_Firmaprzyjmujacazlecenie != null && x.new_Firmaprzyjmujacazlecenie.Id == accountId);
                    if (order == null || order.new_Panstwo == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "The order or its country could not be found.");

                    var countryName = order.new_Panstwo.Name;
                    var opt = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var serv = new ProductService();

                    var product = serv.List(opt).FirstOrDefault(x => x.Description == "Acceptance of an Service Request" && x.UnitLabel == countryName);
                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe acceptance product is configured for the order country.");

                    var price = GetStripePrice(product.Name);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();

                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        
                        PaymentMethodTypes = new List<string>
                        {
                            "card",
                        },
                        Metadata = new Dictionary<string, string>
                        {
                            ["order_id"] = orderId.ToString(),
                            ["country"] = countryName,
                            ["purpose"] = "service_request_acceptance"
                        },
                       
                    };                   
                    var service = new PaymentIntentService();
                    var response = service.Create(options);
                   
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
                }
            }
        }

        public ResponseModel UsePaymentIntent(string stripeCustomerid, Guid userId, string paymnetIntentId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userId);
                    var opt = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var serv = new ProductService();

                    var product = serv.List(opt).FirstOrDefault(x => x.Description == "Acceptance of an Service Request" && x.UnitLabel == user.new_Kraj?.Name);

                    var price = GetStripePrice(product.Name);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();
                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        PaymentMethod = paymnetIntentId,                        
                        Confirm = true,
                        OffSession = true,
                    };

                    var service = new PaymentIntentService();
                    PaymentIntent response;
                    try
                    {
                        response = service.Create(options);
                    }
                    catch(StripeException ex)
                    {
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR,message:ex.Message);
                    }
                    
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
                }
            }
        }




        /// <summary>
        /// Return all payment intents methods for user
        /// </summary>
        /// <param name="userStripeId"></param>
        /// <returns></returns>
        public ResponseModel LisofOfPaymentmethods(string userStripeId)
        {
            var options = new PaymentMethodListOptions
            {
                Customer = userStripeId,
                Type = "card",
            };
            var service = new PaymentMethodService();
            var paymentMethods = service.List(options);
             return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, paymentMethods);
        }


        /// <summary>
        /// Update user default payment after payment
        /// </summary>
        /// <param name="userStripeId"></param>
        /// <param name="paymentMethod"></param>
        /// <returns></returns>
        public ResponseModel AttachUserPaymentMethod(string userStripeId, string paymentMethod)
        {           
            var options = new PaymentMethodAttachOptions
            {
               Customer = userStripeId,
            };
            var service = new PaymentMethodService();
            
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, service.Attach(paymentMethod, options));
        }

        /// <summary>
        /// return ephemeral key for user
        /// </summary>
        /// <returns></returns>
        public ResponseModel GetEphemeralKey(string stripeCustomerId)
        {
            var ephemeralKeyOptions = new EphemeralKeyCreateOptions
            {
                Customer = stripeCustomerId,
                StripeVersion = "2020-08-27",
            };

            var service = new EphemeralKeyService();
            var response = service.Create(ephemeralKeyOptions);
            var secret = response.RawJObject?["secret"]?.ToString();
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, secret);
        }


        /// <summary>
        /// Get information about product by Name
        /// </summary>
        /// <param name="productName"></param>
        /// <returns></returns>
        public Price GetStripePrice(string productName)
        {
            var options = new PriceListOptions()
            {
                Limit = 50
            };
            options.AddExpand("data.product");

            var service = new PriceService();

            Price price = null;

            do
            {
                var prices = service.List(options);
                if (!prices.Any())
                    break;

                price = prices.Data
                    .FirstOrDefault(p => p.Product.Name == productName);

                options.StartingAfter = prices.Last().Id;

            } while (price == null);

            return price;
        }

        private string TryGetCurrencysymbols(string ISOCurrencySymbol)
        {
            var symbol = CultureInfo
            .GetCultures(CultureTypes.AllCultures)
            .Where(c => !c.IsNeutralCulture)
            .Select(culture => {
                try
                {
                    return new RegionInfo(culture.Name);
                }
                catch
                {
                    return null;
                }
            })
            .Where(ri => ri != null && ri.ISOCurrencySymbol == ISOCurrencySymbol)
            .Select(ri => ri.CurrencySymbol)
            .FirstOrDefault();
            return symbol;
        }
    }
}