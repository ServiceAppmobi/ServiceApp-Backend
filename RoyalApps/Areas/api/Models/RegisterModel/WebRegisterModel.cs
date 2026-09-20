using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;

namespace RoyalApps.Areas.api.Models.RegisterModel
{
    public class WebRegisterModel
    {
        public string Email { get; set; }
        public string Password { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string ImageUrl { get; set; }

        public string IsValid()
        {
            #region Email
            if (string.IsNullOrWhiteSpace(this.Email))
                return CommonConsts.E261;

            if (!new EmailAddressAttribute().IsValid(this.Email))
                return CommonConsts.E262;

            if (this.Email.Length > 200)
                return CommonConsts.E263;
            #endregion

            #region Password
            if (string.IsNullOrEmpty(this.Password))
                return CommonConsts.E080;

            if (this.Password.Length < 6)
                return CommonConsts.E081;

            if (this.Password.Length > 30)
                return CommonConsts.E082;
            #endregion

            #region FirstName
            if (string.IsNullOrEmpty(this.FirstName))
                return CommonConsts.E084;

            this.FirstName = this.FirstName.Trim();
            if (Regex.Matches(this.FirstName, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E085;

            if (this.FirstName.Length < 2 || this.FirstName.Length > 50)
                return CommonConsts.E086;
            #endregion

            #region LastName
            if (string.IsNullOrEmpty(this.LastName))
                return CommonConsts.E087;

            this.LastName = this.LastName.Trim();
            if (Regex.Matches(this.LastName, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E088;

            if (this.LastName.Length < 2 || this.LastName.Length > 200)
                return CommonConsts.E089;
            #endregion

            return string.Empty;
        }
    }
}