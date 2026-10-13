using RoyalApps.Areas.api.Models.ServiceModel;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// IServiceApiRepository
    /// </summary>
    public interface IServiceApiRepository
    {
        string RegisterService(RegisterServiceModel serviceModel, Guid userCrmId);
        List<CompanyProfilModel> GetServiceProviders(Guid id, List<DistanceAreaModel> listDistance, GetCompaniesModel serviceModel);
        List<GroupServiceModel> GetServicesGroups(CultureInfo culture);
        List<ServiceIdModel> GetServices(Guid groupServiceId, CultureInfo culture);
        /// <summary>
        /// Get the nearest potential clients to notify about a promoted service, closest first
        /// </summary>
        /// <param name="providerId">provider contact identifier</param>
        /// <param name="radiusKilometers">maximum distance from the provider</param>
        /// <param name="maxRecipients">when set, limits the result to the N nearest recipients within the radius</param>
        List<PromotionRecipientModel> GetPromotionRecipients(Guid providerId, double radiusKilometers, int? maxRecipients = null);

        /// <summary>
        /// Get provider and service display information used to build a promotion notification
        /// </summary>
        /// <param name="providerId">provider contact identifier</param>
        /// <param name="serviceId">promoted service (subject) identifier</param>
        /// <param name="culture"></param>
        PromotionProviderInfo GetPromotionProviderInfo(Guid providerId, Guid serviceId, CultureInfo culture);

        UserOpinionsModel GetUserOpinions(UserModel userModel);

        /// <summary>
        /// Get service request details
        /// </summary>
        /// <param name="model"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        GetServiceResultModel GetServiceRequest(GetServiceModel model, CultureInfo culture);
    }
}
