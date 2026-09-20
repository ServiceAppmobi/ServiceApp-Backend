using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class ContactModel
    {
        public string name { get; set; }
        public string surname { get; set; }
        public string nr { get; set; }
        public string city { get; set; }
        public string postalCode { get; set; }
        public string country { get; set; }
        public string countryId { get; set; }
        public string phone { get; set; }
        public string email { get; set; }
        public string accountType { get; set; }
        public string street { get; set; }
        public string companyName { get; set; }
        public string companyNip { get; set; }
        public string service { get; set; }
        public string companyBusinessArea { get; set; }       
        //1 - SMS; 2 - email 
        public string notificationType { get; set; }

        public string lat { get; set; }
        public string lng { get; set; }
        public Guid userCrmId { get; set; }
    }

    public class RequestContactModel
    {
        public List<ContactModel> contacts { get; set; }

        /// <summary>
        /// Check if model is valid
        /// If model is not valid retur error code
        /// If model is valid return string empty
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(RequestContactModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            foreach (var item in model.contacts)
            {
                #region Phone

                if (item.notificationType == "1")
                {

                    if (string.IsNullOrEmpty(item.phone))
                    {
                        return CommonConsts.E119;
                    }

                    item.phone = item.phone.Trim();

                    if (Regex.Matches(item.phone, CommonConsts.PhonePatter).Count == 0)
                    {
                        return CommonConsts.E120;
                    }

                    if (item.phone.Length < 9 || item.phone.Length > 30)
                    {
                        return CommonConsts.E121;
                    }
                }

                #endregion
            }

            return string.Empty;
        }
    }
}