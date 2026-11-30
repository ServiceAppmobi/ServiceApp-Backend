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
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Models.NotificationsModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using NotificationsRepositoryContract = RoyalApps.Areas.api.Repositories.INotificationsRepository.INotificationsRepository;

namespace RoyalApps.Areas.api.Repositories.PaymentRepository
{
    /// <summary>
    /// Payment repository
    /// </summary>
    public class PaymentRepository : BaseRepository, IPaymentRepository
    {
        private const string BrazilStripeProductId = "prod_ScqCtPDg6FFrTI";
        private const string MexicoStripeProductId = "prod_ScqE5gJfA4jF8T";
        private const string SpainStripeProductId = "prod_T7srRijislNbJ5";
        private const string CanadaStripeProductId = "prod_TZHtiV1u77TzmG";
        private const string UnitedStatesStripeProductId = "prod_TZI1GDPlO6xpqk";
        private const string ArgentinaStripeProductId = "prod_Td0ffurGho9GcJ";
        private const string BoliviaStripeProductId = "prod_Td0l7ETJp5Xmnd";
        private const string ChileStripeProductId = "prod_Td0ohpPdvGC0dP";
        private const string ColombiaStripeProductId = "prod_Td0rGszawYG2Ak";
        private const string EcuadorStripeProductId = "prod_Td0tbXR2mW1cH1";
        private const string GuyanaStripeProductId = "prod_Td0xSG6MNGpdpS";
        private const string ParaguayStripeProductId = "prod_Td11viscGVzs4B";
        private const string PeruStripeProductId = "prod_Td151XCoOp6j35";
        private const string SurinameStripeProductId = "prod_Td1AjqUnbAJCrY";
        private const string UruguayStripeProductId = "prod_Td1DBP35O2XMhv";
        private const string VenezuelaStripeProductId = "prod_Td1GOGF0oct5bY";
        private const string ServicePromotionProductDescription = "Service Promotion";
        private const string PromotionPurpose = "service_promotion";
        private const int PromotionValidityDays = 5;
        private readonly ISession _session;
        private readonly IHomeApiRepository _homeApiRepository;
        private readonly IServiceApiRepository _serviceApiRepository;
        private readonly NotificationsRepositoryContract _notificationsRepository;
        private readonly IPushNotificationAdapter _pushNotificationAdapter;
      
        public PaymentRepository(ISession session, IHomeApiRepository homeApiRepository, IServiceApiRepository serviceApiRepository,
            NotificationsRepositoryContract notificationsRepository, IPushNotificationAdapter pushNotificationAdapter)
        {
            _session = session;
            _homeApiRepository = homeApiRepository;
            _serviceApiRepository = serviceApiRepository;
            _notificationsRepository = notificationsRepository;
            _pushNotificationAdapter = pushNotificationAdapter;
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

                    var product = service.List(options).FirstOrDefault(x =>
                        x.Active == true &&
                        string.Equals(x.UnitLabel, user.new_Kraj?.Name, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase));

                    var price = product == null ? null : GetStripePrice(product.Id); 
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
                        ProductId = product.Id,
                        PriceId = price.Id,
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
                    var product = GetAcceptanceProduct(countryName);
                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe acceptance product is configured for the order country.");

                    var price = GetStripePrice(product.Id);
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
                   
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new StripePaymentIntentData
                    {
                        PaymentIntent = response,
                        Amount = price.UnitAmountDecimal,
                        Currency = currency,
                        ProductId = product.Id,
                        PriceId = price.Id
                    });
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

                    var product = serv.List(opt).FirstOrDefault(x =>
                        x.Active == true &&
                        string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.UnitLabel, user.new_Kraj?.Name, StringComparison.OrdinalIgnoreCase));

                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe acceptance product is configured for the user country.");

                    var price = GetStripePrice(product.Id);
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
        /// Create a Stripe payment intent for a paid service promotion broadcast.
        /// Recipients are recomputed from <paramref name="request"/> once Stripe confirms the payment (see <see cref="HandleStripeWebhookEvent"/>),
        /// the count returned here is only a preview for the provider.
        /// </summary>
        public ResponseModel CreatePromotionPaymentIntent(string stripeCustomerid, Guid providerUserId, SendServicePromotionRequest request)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var provider = svcContext.ContactSet.SingleOrDefault(x => x.Id == providerUserId);
                    if (provider == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E515);

                    var countryName = provider.new_Kraj?.Name;
                    var product = GetPromotionProduct(countryName);
                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe service promotion product is configured for the provider country.");

                    var price = GetStripePrice(product.Id);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();

                    var validUntil = DateTime.UtcNow.AddDays(PromotionValidityDays);
                    var metadata = new Dictionary<string, string>
                    {
                        ["purpose"] = PromotionPurpose,
                        ["provider_id"] = providerUserId.ToString(),
                        ["service_id"] = request.ServiceId.ToString(),
                        ["description"] = request.Description.Length > 500 ? request.Description.Substring(0, 500) : request.Description,
                        ["radius_km"] = request.RadiusKilometers.ToString(CultureInfo.InvariantCulture),
                        ["valid_until"] = validUntil.ToString("O", CultureInfo.InvariantCulture)
                    };
                    if (request.MaxRecipients.HasValue)
                        metadata["max_recipients"] = request.MaxRecipients.Value.ToString(CultureInfo.InvariantCulture);

                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        PaymentMethodTypes = new List<string> { "card" },
                        Metadata = metadata,
                    };
                    var service = new PaymentIntentService();
                    var response = service.Create(options);

                    var recipientsCount = _serviceApiRepository.GetPromotionRecipients(providerUserId, request.RadiusKilometers, request.MaxRecipients).Count;

                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new PromotionPaymentIntentData
                    {
                        PaymentIntent = response,
                        Amount = price.UnitAmountDecimal,
                        Currency = currency,
                        ProductId = product.Id,
                        PriceId = price.Id,
                        RecipientsCount = recipientsCount,
                        ValidUntil = validUntil
                    });
                }
            }
        }

        /// <summary>
        /// Verify and process a Stripe webhook event.
        /// When the event confirms a service promotion payment, notifies the nearest potential clients via push.
        /// </summary>
        public void HandleStripeWebhookEvent(string json, string stripeSignatureHeader)
        {
            var stripeEvent = EventUtility.ConstructEvent(json, stripeSignatureHeader, CommonHelper.GetStripeWebhookSecret());

            if (stripeEvent.Type != Events.PaymentIntentSucceeded)
                return;

            var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
            if (paymentIntent == null || paymentIntent.Metadata == null)
                return;

            string purpose;
            if (!paymentIntent.Metadata.TryGetValue("purpose", out purpose) || purpose != PromotionPurpose)
                return;

            SendServicePromotionNotifications(paymentIntent.Metadata);
        }

        /// <summary>
        /// Recomputes the nearest potential clients for the promoted service and sends them the "ServicePromotion" push,
        /// carrying a deep-link payload the client uses to pre-fill and submit the order before it expires.
        /// </summary>
        private void SendServicePromotionNotifications(IDictionary<string, string> metadata)
        {
            var providerId = new Guid(metadata["provider_id"]);
            var serviceId = new Guid(metadata["service_id"]);
            var description = metadata.ContainsKey("description") ? metadata["description"] : string.Empty;
            var radiusKilometers = double.Parse(metadata["radius_km"], NumberStyles.Float, CultureInfo.InvariantCulture);
            int? maxRecipients = null;
            int parsedMaxRecipients;
            if (metadata.ContainsKey("max_recipients") && int.TryParse(metadata["max_recipients"], out parsedMaxRecipients))
                maxRecipients = parsedMaxRecipients;
            var validUntil = DateTime.Parse(metadata["valid_until"], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            var culture = new CultureInfo("pl-PL");
            var providerInfo = _serviceApiRepository.GetPromotionProviderInfo(providerId, serviceId, culture);
            if (providerInfo == null)
                return;

            var recipients = _serviceApiRepository.GetPromotionRecipients(providerId, radiusKilometers, maxRecipients);
            if (!recipients.Any())
                return;

            var promotionId = Guid.NewGuid();
            var message = string.Format(resourceManager.GetString("PushServicePromotionMessageText", culture) ?? "{0}: {1}. {2}",
                providerInfo.providerDisplayName, providerInfo.serviceName, description);

            foreach (var recipient in recipients)
            {
                var deviceRegistrations = _notificationsRepository.GetUserDeviceRegistrations(recipient.id);
                if (deviceRegistrations == null || !deviceRegistrations.Any())
                    continue;

                var payload = new PromotionPushPayload
                {
                    promotionId = promotionId,
                    serviceId = providerInfo.serviceId,
                    serviceName = providerInfo.serviceName,
                    providerContactId = providerInfo.providerContactId,
                    providerName = providerInfo.providerDisplayName,
                    description = description,
                    validUntil = validUntil
                };

                _pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ServicePromotion,
                    Newtonsoft.Json.JsonConvert.SerializeObject(payload));
            }
        }

        private Stripe.Product GetPromotionProduct(string countryName)
        {
            var options = new ProductListOptions { Limit = 100 };
            var service = new ProductService();

            do
            {
                var products = service.List(options);
                if (!products.Any())
                    return null;

                var product = products.Data.FirstOrDefault(x =>
                    x.Active == true &&
                    string.Equals(x.Description, ServicePromotionProductDescription, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.UnitLabel, countryName, StringComparison.OrdinalIgnoreCase));

                if (product != null)
                    return product;

                options.StartingAfter = products.Last().Id;
            }
            while (true);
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
        public Price GetStripePrice(string productId)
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
                    .FirstOrDefault(p => p.Active == true && p.Product.Id == productId);

                options.StartingAfter = prices.Last().Id;

            } while (price == null);

            return price;
        }

        private Stripe.Product GetAcceptanceProduct(string countryName)
        {
            if (string.Equals(countryName, "Brazil", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Brasil", StringComparison.OrdinalIgnoreCase))
            {
                return GetConfiguredAcceptanceProduct(BrazilStripeProductId);
            }

            if (string.Equals(countryName, "Mexico", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "México", StringComparison.OrdinalIgnoreCase))
            {
                return GetConfiguredAcceptanceProduct(MexicoStripeProductId);
            }

            var configuredProductId = GetConfiguredProductId(countryName);
            if (configuredProductId != null)
                return GetConfiguredAcceptanceProduct(configuredProductId);

            var options = new ProductListOptions { Limit = 100 };
            var service = new ProductService();

            do
            {
                var products = service.List(options);
                if (!products.Any())
                    return null;

                var product = products.Data.FirstOrDefault(x =>
                    x.Active == true &&
                    string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.UnitLabel, countryName, StringComparison.OrdinalIgnoreCase));

                if (product != null)
                    return product;

                options.StartingAfter = products.Last().Id;
            }
            while (true);
        }

        private string GetConfiguredProductId(string countryName)
        {
            if (string.Equals(countryName, "Spain", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "España", StringComparison.OrdinalIgnoreCase)) return SpainStripeProductId;
            if (string.Equals(countryName, "Canada", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Canadá", StringComparison.OrdinalIgnoreCase)) return CanadaStripeProductId;
            if (string.Equals(countryName, "USA", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "United States", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "United States of America", StringComparison.OrdinalIgnoreCase)) return UnitedStatesStripeProductId;
            if (string.Equals(countryName, "Argentina", StringComparison.OrdinalIgnoreCase)) return ArgentinaStripeProductId;
            if (string.Equals(countryName, "Bolivia", StringComparison.OrdinalIgnoreCase)) return BoliviaStripeProductId;
            if (string.Equals(countryName, "Chile", StringComparison.OrdinalIgnoreCase)) return ChileStripeProductId;
            if (string.Equals(countryName, "Colombia", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Colombie", StringComparison.OrdinalIgnoreCase)) return ColombiaStripeProductId;
            if (string.Equals(countryName, "Ecuador", StringComparison.OrdinalIgnoreCase)) return EcuadorStripeProductId;
            if (string.Equals(countryName, "Guyana", StringComparison.OrdinalIgnoreCase)) return GuyanaStripeProductId;
            if (string.Equals(countryName, "Paraguay", StringComparison.OrdinalIgnoreCase)) return ParaguayStripeProductId;
            if (string.Equals(countryName, "Peru", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Perú", StringComparison.OrdinalIgnoreCase)) return PeruStripeProductId;
            if (string.Equals(countryName, "Suriname", StringComparison.OrdinalIgnoreCase)) return SurinameStripeProductId;
            if (string.Equals(countryName, "Uruguay", StringComparison.OrdinalIgnoreCase)) return UruguayStripeProductId;
            if (string.Equals(countryName, "Venezuela", StringComparison.OrdinalIgnoreCase)) return VenezuelaStripeProductId;

            return null;
        }

        private Stripe.Product GetConfiguredAcceptanceProduct(string productId)
        {
            var productService = new ProductService();
            var product = productService.Get(productId);

            return product != null && product.Active &&
                   string.Equals(product.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase)
                ? product
                : null;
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