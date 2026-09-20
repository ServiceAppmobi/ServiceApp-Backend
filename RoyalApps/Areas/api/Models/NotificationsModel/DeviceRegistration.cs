using RoyalApps.Areas.api.Consts;
using System;

namespace RoyalApps.Areas.api.Models.NotificationsModel
{

    /// <summary>
    /// DeviceRegistration
    /// </summary>
    public class DeviceRegistration : DeviceRegistrationBase
    {
        /// <summary>
        /// Handle
        /// </summary>
        public string Handle { get; set; }

        /// <summary>
        /// DevicePlatform
        /// </summary>
        public DevicePlatform Platform { get; set; }

        public bool IsActive { get; set; }  

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(DeviceRegistration model)
        {
            var error = IsValid((DeviceRegistrationBase)model);

            if (!string.IsNullOrWhiteSpace(error))
            {
                return error;
            }

            if (string.IsNullOrWhiteSpace(model.Handle))
            {
                return CommonConsts.E277;
            }

            if (!Enum.IsDefined(typeof(DevicePlatform), model.Platform))
            {
                return CommonConsts.E278;
            }

            return string.Empty;
        }
    }
}