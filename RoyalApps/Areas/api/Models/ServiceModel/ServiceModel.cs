using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Helpers;
using System;
using System.Collections.Generic;
using System.Device.Location;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoyalApps.Areas.api.Models.ServiceModel
{
    public class PromotionRecipientModel
    {
        public Guid id { get; set; }
        public string displayName { get; set; }
        public string city { get; set; }
        public double distanceKilometers { get; set; }
    }

    /// <summary>
    /// Provider and promoted service details used to build the promotion push message and its deep-link payload
    /// </summary>
    public class PromotionProviderInfo
    {
        public Guid providerContactId { get; set; }
        public Guid? providerAccountId { get; set; }
        public string providerDisplayName { get; set; }
        public Guid serviceId { get; set; }
        public string serviceName { get; set; }
    }

    /// <summary>
    /// Data embedded (as JSON) in the "ServicePromotion" push notification identifier.
    /// Used by the client to open the order creation screen pre-filled with the promoted service and provider,
    /// and to submit it back to the server before <see cref="ValidUntil"/> expires.
    /// </summary>
    public class PromotionPushPayload
    {
        public Guid promotionId { get; set; }
        public Guid serviceId { get; set; }
        public string serviceName { get; set; }
        public Guid providerContactId { get; set; }
        public string providerName { get; set; }
        public string description { get; set; }
        public DateTime validUntil { get; set; }
    }

    public class ServiceModel
    {
        public Guid? id { get; set; }
        public string name { get; set; }
        public string servicesGroup { get; set; }
        public string servicesGroupName { get; set; }
        public string services { get; set; }
        public string servicesName { get; set; }
        public string street { get; set; }
        public string performer { get; set; }
        public string postalCode { get; set; }
        public string adress { get; set; }
        public string city { get; set; }
        public string country { get; set; }
        public string date { get; set; }
        public string time { get; set; }
        public List<string> pictures { get; set; }
        public string description { get; set; }
        public int statuscode { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string confirmation { get; set; }
        public string satisfaction { get; set; }
        public int rating { get; set; }
        public List<string> companies { get; set; }
    }

    public class BaseProviderServiceModel
    {
        public Guid? id { get; set; }
        public string serviceName { get; set; }
        public string startDateTime { get; set; }
        public string endDateTime { get; set; }
    }

    public class ProviderServiceModel : BaseProviderServiceModel
    {

        public int rating { get; set; }
        public string opinion { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
    }

    public class ProviderServiceModelDetails
    {
        public Guid? id { get; set; }
        public string serviceName { get; set; }
        public int rating { get; set; }
        public string opinion { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string closedDateTime { get; set; }
        public string distanceToCustomer { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string country { get; set; }
        public string phone { get; set; }
        public string name { get; set; }
        public string lastname { get; set; }
        public string issueDescription { get; set; }
        public List<string> photos { get; set; }
    }

    public class ProviderServiceModelExt : BaseProviderServiceModel
    {
        public string distanceToCustomer { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string country { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string phone { get; set; }
        public string name { get; set; }
        public string lastname { get; set; }
        public bool? paymentStarted { get; set; }
        public bool? isPaymentRequired { get; set; }
    }

    /// <summary>
    /// ServiceOrderBase
    /// Contains most base service order model properties 
    /// </summary>
    public class ServiceOrderBase
    {
        public Guid? id { get; set; }
        public string startDateTime { get; set; }
        public string endDateTime { get; set; }
        public string street { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string country { get; set; }
        public string serviceName { get; set; }
    }

    /// <summary>
    /// ServiceOrderBaseWithNumber
    /// </summary>
    public class ServiceOrderBaseWithNumber : ServiceOrderBase
    {
        public string number { get; set; }
    }

    /// <summary>
    /// ProviderOrderDetailsBase
    /// </summary>
    public class ProviderPendingOrderDetails : ServiceOrderBase
    {
        public List<string> photos { get; set; }
        public string issueDescription { get; set; }
    }

    /// <summary>
    /// ProviderAcceptedOrderDetails
    /// </summary>
    public class ProviderAcceptedOrderDetails : ProviderPendingOrderDetails
    {
        public string number { get; set; }
        public string name { get; set; }
        public string lastname { get; set; }
        public string emial { get; set; }
        public string phone { get; set; }
        public string issueDescription { get; set; }
    }

    /// <summary>
    /// ServiceOrderPending
    /// Class for API response contains information about pending order
    /// </summary>
    public class ServiceOrderPending : ServiceOrderBaseWithNumber
    {
        public string issueDescription { get; set; }
    }

    /// <summary>
    /// ServiceOrderAccepted
    /// Class for API response contains information about accepted order
    /// </summary>
    public class ServiceOrderAccepted : ServiceOrderBaseWithNumber
    {
        public string serviceProvider { get; set; }
    }

    /// <summary>
    /// ServiceOrderCompleatedToRating
    /// Class for API response contains information about compleated order ready to rating
    /// </summary>
    public class ServiceOrderCompleatedToRating : ServiceOrderAccepted
    {
        public int rating { get; set; }
        public string opinion { get; set; }
        public string closedDateTime { get; set; }
    }

    /// <summary>
    /// ServiceOrdersTranslateModel
    /// Most extended class contains full information about service orders
    /// Class is dedicated for model translation
    /// </summary>
    public class ServiceOrderToTranslate
    {
        public string countryId { get; set; }
        public string serviceId { get; set; }
        public string serviceProvider { get; set; }
        public Guid? id { get; set; }
        public string startDateTime { get; set; }
        public string endDateTime { get; set; }
        public string closedDateTime { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string country { get; set; }
        public string serviceName { get; set; }
        public string issueDescription { get; set; }
        public int rating { get; set; }
        public string opinion { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string distanceToCustomer { get; set; }
        public string phone { get; set; }
        public string name { get; set; }
        public string lastname { get; set; }
        public List<string> photos { get; set; }
        public bool? paymentStarted { get; set; }
        public bool? isPaymentRequired { get; set; }
        public Guid? customerId { get; set; }
    }

    public class GetCompaniesModel
    {
        public string serviceId { get; set; }
        public string countryId { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string placeType { get; set; }
        public string city { get; set; }
        public string street { get; set; }
        public string postalCode { get; set; }
        public string number { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(GetCompaniesModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.serviceId))
            {
                return CommonConsts.E168;
            }

            Guid serviceId;
            if (!Guid.TryParse(model.serviceId, out serviceId))
            {
                return CommonConsts.E169;
            }

            if (string.IsNullOrEmpty(model.placeType))
                return CommonConsts.E216;
            int placeType;
            if (!int.TryParse(model.placeType, out placeType))
                return CommonConsts.E217;

            switch (placeType)
            {
                case 100000000:
                    {
                        #region country
                        //if (string.IsNullOrEmpty(model.countryId))
                        //    return CommonConsts.E218;
                        Guid countryId;
                        if (model.countryId.Length > 0 && !Guid.TryParse(model.countryId, out countryId))
                            return CommonConsts.E219;
                        #endregion
                        #region street

                        //if (string.IsNullOrEmpty(model.street))
                        //    return CommonConsts.E220;
                        model.street = model.street.Trim();
                        //if (Regex.Matches(model.street, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
                        //    return CommonConsts.E091;

                        if ((model.street.Length > 0 && model.street.Length < 2) || model.street.Length > 300)
                            return CommonConsts.E221;

                        #endregion
                        #region postalCode

                        //if (string.IsNullOrEmpty(model.postalCode))
                        //    return CommonConsts.E222;
                        model.postalCode = model.postalCode.Trim();
                        if ((model.postalCode.Length > 0 && model.postalCode.Length < 5) || model.postalCode.Length > 50)
                            return CommonConsts.E223;

                        #endregion                    
                        #region city

                        //if (string.IsNullOrEmpty(model.city))
                        //    return CommonConsts.E224;
                        model.city = model.city.Trim();
                        //if (Regex.Matches(model.city, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
                        //    return CommonConsts.E098;

                        if ((model.city.Length > 0 && model.city.Length < 1) || model.city.Length > 200)
                            return CommonConsts.E225;

                        #endregion
                        #region number

                        //if (string.IsNullOrEmpty(model.number))
                        //    return CommonConsts.E226;
                        model.number = model.number.Trim();
                        if (model.number.Length > 0 && Regex.Matches(model.number, CommonConsts.BuildingNumberPattern).Count == 0)
                            return CommonConsts.E227;
                        if (model.number.Length > 0 && model.number.Length > 6)
                            return CommonConsts.E228;

                        #endregion
                        break;
                    }
                case 100000001:
                    {
                        break;
                    }
                case 100000002:
                    {
                        #region lng
                        if (model.lng == null)
                            return CommonConsts.E229;

                        #endregion
                        #region lat
                        if (model.lat == null)
                            return CommonConsts.E231;

                        #endregion
                        try
                        {
                            GeoCoordinate geoCor = new GeoCoordinate(model.lat.Value, model.lng.Value);
                        }
                        catch
                        {
                            return CommonConsts.E233;
                        }
                        break;
                    }
                default:
                    {
                        return CommonConsts.E234;
                    }
            }
            return string.Empty;
        }
    }

    /// <summary>
    /// GetServiceModel
    /// </summary>
    public class GetServiceModel
    {
        /// <summary>
        /// Service request identifier
        /// </summary>
        public string ServiceRequestId { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(GetServiceModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.ServiceRequestId))
            {
                return CommonConsts.E248;
            }

            Guid serviceRequestId;
            if (!Guid.TryParse(model.ServiceRequestId, out serviceRequestId))
            {
                return CommonConsts.E249;
            }

            return string.Empty;
        }
    }

    public class GetServiceResultModel
    {
        public GetServiceResultModel()
        {
            serviceProvidersNames = new List<string>();
            photos = new List<string>();
        }
        public string issueDescription { get; set; }
        public string startDateTime { get; set; }
        public string endDateTime { get; set; }
        public string serviceGroupName { get; set; }
        public string serviceGroupId { get; set; }
        public string serviceName { get; set; }
        public List<string> serviceProvidersNames { get; set; }
        public List<string> photos { get; set; }
        public int? rating { get; set; }
        public string serviceRealizeOpinion { get; set; }
        public int statusCode { get; set; }
        public string acceptedBy { get; set; }
        public string acceptedById { get; set; }
        public string serviceAddress { get; set; }
        public string customerName { get; set; }
        public string customerId { get; set; }
    }


    public class RegisterServiceModel
    {
        public string serviceId { get; set; }
        public string countryId { get; set; }
        public string issueDescription { get; set; }
        public string city { get; set; }
        public string street { get; set; }
        public string postalCode { get; set; }
        public string startDateTime { get; set; }
        public string endDateTime { get; set; }
        public string number { get; set; }
        public string address { get; set; }
        public double? lat { get; set; }
        public double? lng { get; set; }
        public string placeType { get; set; }
        public List<string> photos { get; set; }
        public List<string> serviceProviders { get; set; }

        /// <summary>
        /// When the order originates from a service promotion notification, this carries the notification's
        /// expiry (ISO 8601, UTC). The order is rejected if submitted after this date.
        /// </summary>
        public string promotionValidUntil { get; set; }

        public static string IsValid(RegisterServiceModel model)
        {
            if (model == null)
                return CommonConsts.E175;
            if (string.IsNullOrEmpty(model.placeType))
                return CommonConsts.E176;
            int placeType;
            if (!int.TryParse(model.placeType, out placeType))
                return CommonConsts.E177;
            if (!string.IsNullOrEmpty(model.issueDescription) && model.issueDescription.Length > 5000)
                return CommonConsts.E237;

            DateTime endDate;
            if (!DateTime.TryParse(model.endDateTime, out endDate))
            {
                return CommonConsts.E202;
            }

            DateTime startDate;
            if (!DateTime.TryParse(model.startDateTime, out startDate))
            {
                return CommonConsts.E196;
            }

            if (model.photos != null && model.photos.Any())
            {
                if (model.photos.Count > 3)
                    return CommonConsts.E197;
                foreach (var photo in model.photos)
                {
                    //if (string.IsNullOrEmpty(photo.name) || string.IsNullOrEmpty(photo.name.Trim()))
                    //    return CommonConsts.E198;
                    if (string.IsNullOrEmpty(photo))
                    {
                        //   return CommonConsts.E199;
                        continue;
                    }
                    try
                    {
                        byte[] contentByte = Convert.FromBase64String(photo);
                        if (!FileHelper.IsValidJPGImage(contentByte))
                            return CommonConsts.E200;
                    }
                    catch
                    {
                        return CommonConsts.E200;
                    }
                }
            }

            if (model.serviceProviders == null || !model.serviceProviders.Any())
            {
                return CommonConsts.E203;
            }
            foreach (var company in model.serviceProviders)
            {
                Guid companyId;
                if (!Guid.TryParse(company, out companyId))
                    return CommonConsts.E204;
            }

            switch (placeType)
            {
                case 100000000:
                    {
                        #region country
                        if (string.IsNullOrEmpty(model.countryId))
                            return CommonConsts.E179;
                        Guid countryId;
                        if (!Guid.TryParse(model.countryId, out countryId))
                            return CommonConsts.E180;
                        #endregion
                        #region street

                        if (string.IsNullOrEmpty(model.street))
                            return CommonConsts.E181;
                        model.street = model.street.Trim();
                        //if (Regex.Matches(model.street, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
                        //    return CommonConsts.E091;

                        if (model.street.Length < 2 || model.street.Length > 300)
                            return CommonConsts.E182;

                        #endregion
                        #region postalCode

                        //if (string.IsNullOrEmpty(model.postalCode))
                        //    return CommonConsts.E183;
                        model.postalCode = model.postalCode.Trim();
                        if ((model.postalCode.Length > 0 && model.postalCode.Length < 5) || model.postalCode.Length > 50)
                            return CommonConsts.E184;

                        #endregion                    
                        #region city

                        //if (string.IsNullOrEmpty(model.city))
                        //    return CommonConsts.E185;
                        model.city = model.city.Trim();
                        //if (Regex.Matches(model.city, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
                        //    return CommonConsts.E098;

                        if ((model.city.Length > 0 && model.city.Length < 1) || model.city.Length > 200)
                            return CommonConsts.E186;

                        #endregion
                        #region number

                        //if (string.IsNullOrEmpty(model.number))
                        //    return CommonConsts.E187;
                        model.number = model.number.Trim();
                        if (model.number.Length > 0 && Regex.Matches(model.number, CommonConsts.BuildingNumberPattern).Count == 0)
                            return CommonConsts.E188;
                        if (model.number.Length > 0 && model.number.Length > 6)
                            return CommonConsts.E189;

                        #endregion
                        break;
                    }
                case 100000001:
                    {
                        break;
                    }
                case 100000002:
                    {
                        #region lng
                        if (model.lng == null)
                            return CommonConsts.E190;


                        #endregion
                        #region lat
                        if (model.lat == null)
                            return CommonConsts.E192;

                        #endregion
                        try
                        {
                            GeoCoordinate geoCor = new GeoCoordinate(model.lat.Value, model.lng.Value);
                        }
                        catch
                        {
                            return CommonConsts.E194;
                        }
                        break;
                    }
                default:
                    {
                        return CommonConsts.E178;
                    }
            }
            return string.Empty;
        }

    }

    public class UserOpinionsModel
    {
        public UserOpinionsModel()
        {
            opinions = new List<UserOpinionModel>();
        }
        public List<UserOpinionModel> opinions { get; set; }
    }

    public class UserOpinionModel
    {
        public string name { get; set; }
        public int rating { get; set; }
        public string opinion { get; set; }

    }

    /// <summary>
    /// UserModel
    /// </summary>
    public class UserModel
    {
        /// <summary>
        /// User identifier
        /// </summary>
        public string userId { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(UserModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.userId))
            {
                return CommonConsts.E207;
            }

            Guid userId;
            if (!Guid.TryParse(model.userId, out userId))
            {
                return CommonConsts.E208;
            }

            return string.Empty;
        }
    }

    public class CompanyProfilModel
    {
        public Guid id { get; set; }
        public string name { get; set; }
        public string street { get; set; }
        public string city { get; set; }
        public string postalCode { get; set; }
        public string streetNr { get; set; }
        public string country { get; set; }
        public int businessArea { get; set; }
        public string businessAreaValue { get; set; }
        public int ratingsNumber { get; set; }
        public int rating { get; set; }
        public string description { get; set; }
        public double lat { get; set; }
        public double lng { get; set; }
        public double distance { get; set; }
    }

    public class ServiceIdModel
    {
        public Guid serviceId { get; set; }
        public string name { get; set; }
    }

    public class GroupServiceModel
    {
        public Guid serviceGroupId { get; set; }
        public string name { get; set; }
    }


    public class ContactAddressModel
    {
        public string city { get; set; }
        public string street { get; set; }
        public string nr { get; set; }
        public string postalCode { get; set; }
        public string name { get; set; }
        public string surName { get; set; }
        public string phone { get; set; }
        public string country { get; set; }
        public string email { get; set; }
    }

    /// <summary>
    /// TypeServiceModel
    /// </summary>
    public class TypeServiceModel
    {
        /// <summary>
        /// ServiceGroupId
        /// </summary>
        public string ServiceGroupId { get; set; }

        /// <summary>
        /// Distance
        /// </summary>
        public string Distance { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(TypeServiceModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.ServiceGroupId))
            {
                return CommonConsts.E238;
            }

            Guid servicesGroupId;
            if (!Guid.TryParse(model.ServiceGroupId, out servicesGroupId))
            {
                return CommonConsts.E239;
            }

            return string.Empty;
        }
    }

    /// <summary>
    /// Failure subject
    /// </summary>
    public class FailureSubject
    {
        /// <summary>
        /// Subject identifier
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Subject title
        /// </summary>
        public string Title { get; set; }
    }

    public class DistanceAreaModel
    {
        public int? id { get; set; }
        public string value { get; set; }
    }

    public class ServicesResponseMessage<T>
    {
        public string status { get; set; }
        public string code { get; set; }
        public string messages { get; set; }
        public List<T> data { get; set; }
    }

    public class ServiceResponseMessage<T>
    {
        public string status { get; set; }
        public string code { get; set; }
        public string messages { get; set; }
        public T data { get; set; }
    }

    /// <summary>
    /// ServiceProviderInputModel
    /// </summary>
    public class ServiceProviderInputModel
    {
        /// <summary>
        /// User identifier
        /// </summary>
        public string UserId { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(ServiceProviderInputModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.UserId))
            {
                return CommonConsts.E207;
            }

            Guid userId;
            if (!Guid.TryParse(model.UserId, out userId))
            {
                return CommonConsts.E208;
            }

            return string.Empty;
        }
    }

    public class ServiceProviderOutputModel
    {
        public string name { get; set; }
        public string surname { get; set; }
        public string nr { get; set; }
        public string city { get; set; }
        public string postalCode { get; set; }
        public string country { get; set; }
        public string phone { get; set; }
        public string email { get; set; }
        public string accountType { get; set; }
        public string street { get; set; }
        public string companyName { get; set; }
        public string companyNip { get; set; }
        public IEnumerable<ServiceIdModel> providedServices { get; set; }
        public string companyBusinessArea { get; set; }
        public string opinionsCount { get; set; }
    }
}