using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// PasswordResetRequest
    /// </summary>
    public class PasswordResetRequest
    {
        /// <summary>
        /// Email
        /// </summary>
        public string Login { get; set; }

        public string Email { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(PasswordResetRequest model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            return string.Empty;
        }
    }
}