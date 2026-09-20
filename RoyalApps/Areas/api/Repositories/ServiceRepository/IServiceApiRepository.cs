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
        List<PromotionRecipientModel> GetPromotionRecipients(Guid providerId, double radiusKilometers);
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
