using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoyalApps.Areas.API.Models
{
    public class RegisterModel
    {
        public string countryCode { get; set; }
        public Guid countryId { get; set; }
        public string login { get; set; }
        public string phone { get; set; }
        public string password { get; set; }
        public string confirmPassword { get; set; }
        public string code { get; set; }
        public string guid { get; set; }
        public string name { get; set; }
        public string surname { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string accountType { get; set; }
        public double? lng { get; set; }
        public double? lat { get; set; }
        public string Email { get; set; }
        public string culture { get; set; }

        public static string IsRegisterModelValid(RegisterModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            #region login

            if (string.IsNullOrEmpty(model.login))
                return CommonConsts.E074;
            //model.login = model.login.Trim();
            //if (Regex.Matches(model.login, CommonConsts.LowerUpperNumberPatter).Count == 0)
            //    return CommonConsts.E075;

            if (model.login.Length < 5 || model.login.Length > 20)
                return CommonConsts.E076;

            #endregion
            #region phone

            if (string.IsNullOrEmpty(model.phone))
                return CommonConsts.E077;
            model.phone = model.phone.Trim();
            if (Regex.Matches(model.phone, @"^\+?[0-9]+$").Count == 0)
                return CommonConsts.E078;

            if (model.phone.Length < 9 || model.phone.Length > 30)
                return CommonConsts.E079;

            #endregion
            #region password

            //if (string.IsNullOrEmpty(model.password))
            //    return CommonConsts.E080;

            //if (model.password.Length < 6)
            //    return CommonConsts.E081;

            //if (model.password.Length > 30)
            //    return CommonConsts.E082;

            #endregion
            #region name

            if (string.IsNullOrEmpty(model.name))
                return CommonConsts.E084;
            model.name = model.name.Trim();
            if (Regex.Matches(model.name, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E085;

            if (model.name.Length < 2 || model.name.Length > 50)
                return CommonConsts.E086;

            #endregion
            #region surname

            if (string.IsNullOrEmpty(model.surname))
                return CommonConsts.E087;
            model.surname = model.surname.Trim();
            if (Regex.Matches(model.surname, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E088;

            if (model.surname.Length < 2 || model.surname.Length > 200)
                return CommonConsts.E089;

            #endregion
            #region street

            //if (string.IsNullOrEmpty(model.street))
            //    return CommonConsts.E090;
            model.street = model.street.Trim();
            //if (Regex.Matches(model.street, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
            //    return CommonConsts.E091;

            if ((model.street.Length > 0 && model.street.Length < 2) || model.street.Length > 300)
                return CommonConsts.E092;

            #endregion
            #region postalCode

            //if (string.IsNullOrEmpty(model.postalCode))
            //    return CommonConsts.E093;
            model.postalCode = model.postalCode.Trim();
            if ((model.postalCode.Length > 0 && model.postalCode.Length < 5) || model.postalCode.Length > 50)
                return CommonConsts.E094;

            #endregion
            #region code

            //if (string.IsNullOrEmpty(model.code))
            //    return CommonConsts.E095;

            if (model.code.Length > 0 && model.code.Length != 6)
                return CommonConsts.E096;

            #endregion
            #region city

            //if (string.IsNullOrEmpty(model.city))
            //    return CommonConsts.E097;
            model.city = model.city.Trim();
            //if (Regex.Matches(model.city, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
            //    return CommonConsts.E098;

            if ((model.city.Length > 0 && model.city.Length < 1) || model.city.Length > 200)
                return CommonConsts.E099;

            #endregion
            #region accountType

            if (string.IsNullOrEmpty(model.accountType))
            {
                return CommonConsts.E100;
            }

            int accountTypeId = 0;
            if (Int32.TryParse(model.accountType, out accountTypeId) && accountTypeId != (int)AccountType.AppUser)
            {
                return CommonConsts.E281;
            }

            #endregion

            #region number

            //if (string.IsNullOrEmpty(model.number))
            //    return CommonConsts.E102;
            model.number = model.number.Trim();
            if (model.number.Length > 0 && Regex.Matches(model.number, CommonConsts.BuildingNumberPattern).Count == 0)
                return CommonConsts.E103;

            if (model.number.Length > 0 && model.number.Length > 6)
                return CommonConsts.E104;

            #endregion

            #region Email
            if (string.IsNullOrWhiteSpace(model.Email))
            {
                return CommonConsts.E261;
            }

            if (!new EmailAddressAttribute().IsValid(model.Email))
            {
                return CommonConsts.E262;
            }

            if (model.Email.Length > 200)
            {
                return CommonConsts.E263;
            }
            #endregion

            #region lng, lat

            if (model.lat.HasValue)
            {
                if (model.lat.Value < -90 || model.lat.Value > 90)
                {
                    return CommonConsts.E305;
                }

                if (!model.lng.HasValue)
                {
                    return CommonConsts.E306;
                }
            }

            if (model.lng.HasValue)
            {
                if (model.lng.Value < -180 || model.lng.Value > 180)
                {
                    return CommonConsts.E306;
                }

                if (!model.lat.HasValue)
                {
                    return CommonConsts.E305;
                }
            }

            #endregion

            return string.Empty;
        }
    }

    public class RegisterServiceProviderModel
    {
        public string countryCode { get; set; }
        public Guid countryId { get; set; }
        public string login { get; set; }
        public string phone { get; set; }
        public string password { get; set; }
        public string confirmPassword { get; set; }
        public string code { get; set; }
        public string guid { get; set; }
        public string name { get; set; }
        public string surname { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string accountType { get; set; }
        public string companyName { get; set; }
        public string companyNIP { get; set; }
        public string companyDesc { get; set; }
        public string companyBusinessArea { get; set; }
        public double? lng { get; set; }
        public double? lat { get; set; }
        public string Email { get; set; }
        public string culture { get; set; }

        /// <summary>
        /// Provided services
        /// </summary>
        public IEnumerable<ServiceIdModel> ProvidedServices { get; set; }

        public static string IsRegisterSubcontracorModelValid(RegisterServiceProviderModel model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            #region login

            if (string.IsNullOrEmpty(model.login))
                return CommonConsts.E116;
            //model.login = model.login.Trim();
            //if (Regex.Matches(model.login, CommonConsts.LowerUpperNumberPatter).Count == 0)
            //    return CommonConsts.E117;

            if (model.login.Length < 5 || model.login.Length > 20)
                return CommonConsts.E118;

            #endregion
            #region phone

            if (string.IsNullOrEmpty(model.phone))
                return CommonConsts.E119;
            model.phone = model.phone.Trim();
            if (Regex.Matches(model.phone, @"^\+?[0-9]+$").Count == 0)
                return CommonConsts.E120;

            if (model.phone.Length < 9 || model.phone.Length > 30)
                return CommonConsts.E121;

            #endregion
            #region password

            //if (string.IsNullOrEmpty(model.password))
            //    return CommonConsts.E122;

            //if (model.password.Length < 6)
            //    return CommonConsts.E123;

            //if (model.password.Length > 30)
            //    return CommonConsts.E124;

            #endregion
            #region name

            if (string.IsNullOrEmpty(model.name))
                return CommonConsts.E125;
            model.name = model.name.Trim();
            if (Regex.Matches(model.name, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E126;

            if (model.name.Length < 2 || model.name.Length > 50)
                return CommonConsts.E127;

            #endregion
            #region surname

            if (string.IsNullOrEmpty(model.surname))
                return CommonConsts.E128;
            model.surname = model.surname.Trim();
            if (Regex.Matches(model.surname, CommonConsts.NonNumberPatter).Count == 0)
                return CommonConsts.E129;

            if (model.surname.Length < 2 || model.surname.Length > 200)
                return CommonConsts.E130;

            #endregion
            #region street

            //if (string.IsNullOrEmpty(model.street))
            //    return CommonConsts.E131;
            model.street = model.street.Trim();
            //if (Regex.Matches(model.street, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
            //    return CommonConsts.E132;

            if ((model.street.Length > 0 && model.street.Length < 2) || model.street.Length > 300)
                return CommonConsts.E133;

            #endregion
            #region postalCode

            //if (string.IsNullOrEmpty(model.postalCode))
            //    return CommonConsts.E134;
            model.postalCode = model.postalCode.Trim();
            if ((model.postalCode.Length > 0 && model.postalCode.Length < 5) || model.postalCode.Length > 50)
                return CommonConsts.E135;

            #endregion
            #region code

            //if (string.IsNullOrEmpty(model.code))
            //    return CommonConsts.E136;

            if (model.code.Length > 0 && model.code.Length != 6)
                return CommonConsts.E137;

            #endregion
            #region city

            //if (string.IsNullOrEmpty(model.city))
            //    return CommonConsts.E138;
            model.city = model.city.Trim();
            //if (Regex.Matches(model.city, CommonConsts.LowerUpperNationalWhiteSpacePatter).Count == 0)
            //    return CommonConsts.E139;

            if ((model.city.Length > 0 && model.city.Length < 1) || model.city.Length > 200)
                return CommonConsts.E140;

            #endregion
            #region accountType

            if (string.IsNullOrEmpty(model.accountType))
            {
                return CommonConsts.E141;
            }

            int accountTypeId = 0;
            if (Int32.TryParse(model.accountType, out accountTypeId)
                && !(accountTypeId == (int)AccountType.ServiceProvider))
            {
                return CommonConsts.E282;
            }

            #endregion

            #region number

            //if (string.IsNullOrEmpty(model.number))
            //    return CommonConsts.E143;
            model.number = model.number.Trim();
            if (model.number.Length > 0 && Regex.Matches(model.number, CommonConsts.BuildingNumberPattern).Count == 0)
                return CommonConsts.E144;

            if (model.number.Length > 0 && model.number.Length > 6)
                return CommonConsts.E145;

            #endregion

            #region CompanyName
            if (string.IsNullOrEmpty(model.companyName))
                return CommonConsts.E148;
            model.companyName = model.companyName.Trim();
            if (model.companyName.Length > 300)
                return CommonConsts.E149;
            #endregion

            #region CompanyName

            if (model.companyName.Length > 200)
                return CommonConsts.E165;
            #endregion

            #region Email
            if (string.IsNullOrWhiteSpace(model.Email))
            {
                return CommonConsts.E261;
            }

            if (!new EmailAddressAttribute().IsValid(model.Email))
            {
                return CommonConsts.E262;
            }

            if (model.Email.Length > 200)
            {
                return CommonConsts.E263;
            }
            #endregion

            #region CompanyDescription
            if (string.IsNullOrEmpty(model.companyDesc))
                return CommonConsts.E152;

            if (model.companyDesc.Length > 500)
                return CommonConsts.E153;
            #endregion

            #region CompanyBusinessArea
            if (string.IsNullOrEmpty(model.companyBusinessArea))
                return CommonConsts.E154;
            int areaId;
            if (!int.TryParse(model.companyBusinessArea, out areaId))
                return CommonConsts.E155;
            #endregion

            #region ServiceId

            if (model.ProvidedServices == null || !model.ProvidedServices.Any())
            {
                return CommonConsts.E265;
            }

            foreach (var item in model.ProvidedServices)
            {
                if (item.serviceId == Guid.Empty)
                {
                    return CommonConsts.E266;
                }
            }

            #endregion

            #region CompanyNIP

            //if (!string.IsNullOrEmpty(model.companyNIP))
            //{

            //    model.companyNIP = model.companyNIP.Trim();
            //    if (model.companyNIP.Length != 10)
            //        return CommonConsts.E159;

            //    if (Regex.Matches(model.companyNIP, CommonConsts.NumberPatter).Count == 0)
            //        return CommonConsts.E160;
            //}

            #endregion

            #region lng, lat

            if (model.lat.HasValue)
            {
                if (model.lat.Value < -90 || model.lat.Value > 90)
                {
                    return CommonConsts.E305;
                }

                if (!model.lng.HasValue)
                {
                    return CommonConsts.E306;
                }
            }

            if (model.lng.HasValue)
            {
                if (model.lng.Value < -180 || model.lng.Value > 180)
                {
                    return CommonConsts.E306;
                }

                if (!model.lat.HasValue)
                {
                    return CommonConsts.E305;
                }
            }

            #endregion

            return string.Empty;
        }
    }

    public class UpdateProfilModel
    {
        public string login { get; set; }
        public string phone { get; set; }
        public string password { get; set; }
        public string name { get; set; }
        public string surname { get; set; }
        public string street { get; set; }
        public string number { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public string type { get; set; }
        public string companyName { get; set; }
        public string companyStreet { get; set; }
        public string companyStreetNr { get; set; }
        public string companyPostalCode { get; set; }
        public string companyCity { get; set; }
        public string companyNIP { get; set; }
        public string companyContactName { get; set; }
        public string companyPhone { get; set; }
        public string companyEmail { get; set; }
        public string companyServiceTypeName { get; set; }
        public string companyServiceType { get; set; }
        public string companyDesc { get; set; }
        public string companyBusinessArea { get; set; }
        public string accountTypes { get; set; }
        public string accountType { get; set; }
        public string Email { get; set; }
        public string country { get; set; }
        public string countryCode { get; set; }
        public Guid countryId { get; set; }
    }

    public class AccountTypeModel
    {
        public int? id { get; set; }
        public string name { get; set; }
    }

    public class CountryModel
    {
        public Guid id { get; set; }
        public string name { get; set; }
        public string countryCode { get; set; }
        public string areaCode { get; set; }
        /// <summary>AI Receptionist enabled for this country (Dynamics new_panstwo.new_aireceptionist = Yes)</summary>
        public bool aiReceptionist { get; set; }
    }

    /// <summary>
    /// SMSVerification
    /// </summary>
    public class SMSVerification
    {
        /// <summary>
        /// Phone
        /// </summary>
        public string Phone { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(SMSVerification model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.Phone))
            {
                return CommonConsts.E077;
            }

            model.Phone = model.Phone.Trim();
            if (Regex.Matches(model.Phone, CommonConsts.PhonePatter).Count == 0)
            {
                return CommonConsts.E078;
            }

            if (model.Phone.Length < 9 || model.Phone.Length > 30)
            {
                return CommonConsts.E079;
            }

            return string.Empty;
        }
    }

    /// <summary>
    /// SmsCodeVerification
    /// </summary>
    public class SmsCodeVerification
    {
        /// <summary>
        /// Code
        /// </summary>
        public string Code { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(SmsCodeVerification model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrWhiteSpace(model.Code))
            {
                return CommonConsts.E007;
            }

            return string.Empty;
        }
    }

    public class RegisterResponseMessage
    {
        public string status { get; set; }
        public string code { get; set; }
        public string messages { get; set; }
        public string data { get; set; }
    }
}