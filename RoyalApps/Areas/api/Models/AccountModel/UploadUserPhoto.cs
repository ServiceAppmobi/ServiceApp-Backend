using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    public class UploadUserPhoto
    {
        public string ImageString { get; set; }

        public string IsValid()
        {
            #region ImageString

            return string.IsNullOrEmpty(ImageString) ? CommonConsts.E214 : string.Empty; 

            #endregion

        }
    }

}