using RoyalApps.Areas.api.Models.NotificationsModel;
using System.Collections.Generic;

namespace RoyalApps.Areas.api.Adapters
{
    /// <summary>
    /// IPushNotificationAdapter
    /// </summary>
    public interface IPushNotificationAdapter
    {
        /// <summary>
        /// SendPush
        /// </summary>
        /// <param name="deviceRegistrations"></param>
        /// <param name="message"></param>
        /// <param name="pushType"></param>
        /// <param name="identifier"></param>
        string SendPush(IEnumerable<DeviceRegistration> deviceRegistrations, string message, PushActionType pushType = PushActionType.None, string identifier = null);
    }
}