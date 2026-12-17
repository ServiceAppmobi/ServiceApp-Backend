using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.OrderModel;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoyalApps.Areas.api.Repositories.ProviderRepository
{
    /// <summary>
    /// IProviderRepository
    /// </summary>
    public interface IProviderRepository
    {
        /// <summary>
        /// Get provider completed orders
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetCompletedOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Get provider completed order details
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetCompletedOrderDetails(Guid userId, Guid serviceId, CultureInfo culture);

        /// <summary>
        /// Accept order by provider
        /// Setting flag that order waiting for payment
        /// Change order status to accepted is set in PaymentController 
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns>CrmUserBase class with CRM user identifier</returns>
        BaseOperationResult AcceptOrder(Guid userId, Guid serviceId, CultureInfo culture);

        /// <summary>
        /// Mark order as paid
        /// Change service order status to accepted
        /// </summary>
        /// <param name="serviceId"></param>
        /// <returns>CrmUserBase class with CRM user identifier</returns>
        OperationResult<CrmUserBase> MarkOrderAsPaid(Guid serviceId);

        /// <summary>
        /// Reject order by provider
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult RejectOrder(Guid userId, Guid serviceId, CultureInfo culture);

        /// <summary>
        /// Get provider accepted orders
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetAcceptedOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Get provider pending orders
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceOrderToTranslate> GetPendingOrders(Guid userId, CultureInfo culture);

        /// <summary>
        /// Get pending order details
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="orderId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        ServiceOrderToTranslate GetPendingOrderDetails(Guid userId, Guid orderId, CultureInfo culture);

        /// <summary>
        /// Get accepted order details
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="orderId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        ServiceOrderToTranslate GetAcceptedOrderDetails(Guid userId, Guid orderId, CultureInfo culture);

        /// <summary>
        /// Get order accept cost
        /// </summary>
        /// <returns></returns>
        OrderAcceptCost GetOrderAcceptCost(Guid userId);

        /// <summary>
        /// CRM state of an order for one provider (belongs / already accepted /
        /// unavailable / inactive / acceptance payment required / country),
        /// without changing anything. Used by the acceptance checkout so the
        /// order is only accepted after the acceptance fee is paid.
        /// </summary>
        AcceptanceOrderState GetAcceptanceState(Guid userId, Guid orderId);
    }
}
