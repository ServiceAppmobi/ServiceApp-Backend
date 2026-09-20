using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.NotificationsModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoyalApps.Areas.api.Repositories.INotificationsRepository
{
    /// <summary>
    /// INotificationsRepository
    /// </summary>
    public interface INotificationsRepository
    {
        /// <summary>
        /// Register or update device registration
        /// </summary>
        /// <param name="deviceRegistration"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult RegisterOrUpdateDevice(DeviceRegistration deviceRegistration, Guid contactId, CultureInfo culture);

        /// <summary>
        /// Delete device registration
        /// </summary>
        /// <param name="deviceId"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult DeleteDevice(string deviceId, Guid contactId, CultureInfo culture);

        /// <summary>
        /// Get user device registrations
        /// </summary>
        /// <param name="contactId"></param>
        /// <returns></returns>
        List<DeviceRegistration> GetUserDeviceRegistrations(Guid contactId);

        /// <summary>
        /// Get user device registrations for service order
        /// </summary>
        /// <param name="serviceId"></param>
        /// <returns></returns>
        List<DeviceRegistration> GetUserDeviceRegistrationsForServiceOrder(Guid serviceId);
    }
}