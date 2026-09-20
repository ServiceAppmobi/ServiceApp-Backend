using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// IServiceApiRepository
    /// </summary>
    public interface IClientApiRepository
    {
        /// <summary>
        /// Get accepted ordes
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetAcceptedOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Get compleated order ready to rating
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetCompletedOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Closing performed order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        OperationResult<CrmUserBase> CloseOrder(Guid userId, Guid serviceId, CultureInfo culture);

        /// <summary>
        /// Delete pending order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult DeletePendingOrder(Guid userId, Guid serviceId, CultureInfo culture);

        /// <summary>
        /// Get pending orders
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetPendingOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Set order realization date and issue description
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <param name="issueDescription"></param>
        /// <returns></returns>
        BaseOperationResult SetDatesAndIssueDescription(Guid userId, Guid serviceId,
            CultureInfo culture, DateTime startDate, DateTime? endDate, string issueDescription);

        /// <summary>
        /// Set opinion to closed order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <param name="rating"></param>
        /// <param name="opinion"></param>
        /// <returns></returns>
        OperationResult<CrmUserBase> SetOrderOpinion(Guid userId, Guid serviceId,
            CultureInfo culture, int rating, string opinion);
    }
}
