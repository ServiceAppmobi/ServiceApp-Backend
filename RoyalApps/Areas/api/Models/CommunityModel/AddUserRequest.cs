using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Repositories.CommunityRepository;

namespace RoyalApps.Areas.api.Models.CommunityModel
{
    public class AddUserRequest
    {
        public string Name { get; set; }
        public string MobilePhone { get; set; }
        public string Email { get; set; }
        public EntityData Country { get; set; }
        public EntityData PostCode { get; set; }
        public EntityData Province { get; set; }
        public EntityData City { get; set; }
        public EntityData Street { get; set; }
        public EntityData PropertyNumber { get; set; }

        public string IsValid()
        {
            #region MobilePhone
            if (string.IsNullOrEmpty(this.MobilePhone))
                return CommonConsts.E077;

            this.MobilePhone = this.MobilePhone.Trim();
            if (Regex.Matches(this.MobilePhone, CommonConsts.PhonePatter).Count == 0)
                return CommonConsts.E078;

            if (this.MobilePhone.Length < 9 || this.MobilePhone.Length > 30)
                return CommonConsts.E079;
            #endregion

            #region Email
            if (String.IsNullOrEmpty(Email))
            {
                return CommonConsts.E519;
            }
            else
            {
                if (!new EmailAddressAttribute().IsValid(this.Email))
                    return CommonConsts.E262;

                if (this.Email.Length > 200)
                    return CommonConsts.E263;
            }
            #endregion

            string errorCode = string.Empty;

            #region Country
            if (Country == null)
            {
                return CommonConsts.E521;
            }
            else
            {
                if (String.IsNullOrEmpty(Country.Id))
                    return CommonConsts.E521;
            }
            #endregion

            #region PostCode
            if (PostCode == null)
            {
                return CommonConsts.E521;
            }
            else
            {
                errorCode = PostCode.IsValid();
                if (!String.IsNullOrEmpty(errorCode))
                    return errorCode;
            }
            #endregion

            #region Province
            if (Province != null)
            {
                errorCode = Province.IsValid();
                if (!String.IsNullOrEmpty(errorCode))
                    return errorCode;
            }
            #endregion

            #region City
            if (City == null)
            {
                return CommonConsts.E521;
            }
            else
            {
                errorCode = City.IsValid();
                if (!String.IsNullOrEmpty(errorCode))
                    return errorCode;
            }
            #endregion

            #region Street
            if (Street == null)
            {
                return CommonConsts.E521;
            }
            else
            {
                errorCode = Street.IsValid();
                if (!String.IsNullOrEmpty(errorCode))
                    return errorCode;
            }
            #endregion

            #region Property Number
            if (PropertyNumber == null)
            {
                return CommonConsts.E521;
            }
            else
            {
                errorCode = PropertyNumber.IsValid();
                if (!String.IsNullOrEmpty(errorCode))
                    return errorCode;
            }
            #endregion

            return string.Empty;
        }
    }
}