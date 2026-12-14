using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.CreditCardModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoyalApps.Areas.api.Models.AccountModel
{

    /// <summary>
    /// User profile request
    /// </summary>
    public class UserProfileExtend : UserProfile
    {
        /// <summary>
        /// Culture 
        /// </summary>
        public string Culture { get; set; }

        
    }

    /// <summary>
    /// User profile response model
    /// </summary>
    public class UserProfile
    {
        /// <summary>
        /// User identifier
        /// </summary>
        public string UserId { get; set; }

        /// <summary>
        /// Name 
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Last name
        /// </summary>
        public string LastName { get; set; }

        /// <summary>
        /// User photo
        /// </summary>
        public string Image { get; set; }

        /// <summary>
        /// Email
        /// </summary>
        public string Email { get; set; }

        /// <summary>
        /// Street
        /// </summary>
        public string Street { get; set; }

        /// <summary>
        /// Street Id
        /// </summary>
        public string StreetId { get; set; }

        /// <summary>
        /// Number
        /// </summary>
        public string Number { get; set; }

        /// <summary>
        /// Postal code
        /// </summary>
        public string PostalCode { get; set; }

        /// <summary>
        /// Postal code Id
        /// </summary>
        public string PostalCodeId { get; set; }

        /// <summary>
        /// City
        /// </summary>
        public string City { get; set;}

        /// <summary>
        /// City Id
        /// </summary>
        public string CityId { get; set; }

        /// <summary>
        /// Country
        /// </summary>
        public string Country { get; set; }

        /// <summary>
        /// Country identifier
        /// </summary>
        public string CountryId { get; set; }

        /// <summary>AI Receptionist enabled for the user's country (Dynamics new_panstwo.new_aireceptionist = Yes). False when not set.</summary>
        public bool AiReceptionist { get; set; }

        /// <summary>
        /// Phone
        /// </summary>
        public string Phone { get; set; }

        /// <summary>
        /// CompanyName
        /// </summary>
        public string CompanyName { get; set; }

        /// <summary>
        /// NIP
        /// </summary>
        public string NIP { get; set; }

        /// <summary>
        /// CompanyDescription
        /// </summary>
        public string CompanyDescription { get; set; }

        /// <summary>
        /// AccountType
        /// </summary>
        public string AccountType { get; set; }
        
        /// <summary>
        /// Account name - company name
        /// </summary>
        public string AccountName { get; set; }

        /// <summary>
        /// CompanyBusinessAreaId
        /// </summary>
        public string CompanyBusinessAreaId { get; set; }

        /// <summary>
        /// CompanyBusinessArea
        /// </summary>
        public string CompanyBusinessArea { get; set; }

        /// <summary>
        /// Provided services
        /// </summary>
        public IEnumerable<ServiceIdModel> ProvidedServices { get; set; }

        /// <summary>
        /// Credit card details
        /// </summary>
        public CreditCardHeader CreditCard { get; set; }

        /// <summary>
        /// Lng
        /// </summary>
        public double? Lng { get; set; }

        /// <summary>
        /// Lat
        /// </summary>
        public double? Lat { get; set; }

        /// <summary>
        /// Order accepting fee
        /// </summary>
        public bool OrderAcceptingFee { get; set; }

        /// <summary>
        /// Price list
        /// </summary>
        public string PriceList { get; set; }

        /// <summary>
        /// Convert Balance
        /// </summary>
        public bool ConvertBalance { get; set; }

        /// <summary>
        /// List of apartments with current user
        /// </summary>
        public List<ApartmentInfo> Apartments { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(UserProfile model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            #region Name

            if (string.IsNullOrEmpty(model.Name))
            {
                return CommonConsts.E084;
            }

            model.Name = model.Name.Trim();

            if (Regex.Matches(model.Name, CommonConsts.NonNumberPatter).Count == 0)
            {
                return CommonConsts.E085;
            }

            if (model.Name.Length < 2 || model.Name.Length > 50)
            {
                return CommonConsts.E086;
            }

            #endregion

            #region LasName

            if (string.IsNullOrEmpty(model.LastName))
            {
                return CommonConsts.E087;
            }

            model.LastName = model.LastName.Trim();

            if (Regex.Matches(model.LastName, CommonConsts.NonNumberPatter).Count == 0)
            {
                return CommonConsts.E088;
            }

            if (model.LastName.Length < 2 || model.LastName.Length > 200)
            {
                return CommonConsts.E089;
            }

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

            #region Street

            if (string.IsNullOrEmpty(model.Street))
            {
                return CommonConsts.E131;
            }

            model.Street = model.Street.Trim();

            if (model.Street.Length < 2 || model.Street.Length > 300)
            {
                return CommonConsts.E133;
            }

            #endregion

            #region City

            if (string.IsNullOrEmpty(model.City))
            {
                return CommonConsts.E138;
            }

            model.City = model.City.Trim();

            if (model.City.Length < 1 || model.City.Length > 200)
            {
                return CommonConsts.E140;
            }

            #endregion

            #region Number

            if (string.IsNullOrEmpty(model.Number))
            {
                return CommonConsts.E143;
            }

            model.Number = model.Number.Trim();
            if (Regex.Matches(model.Number, CommonConsts.BuildingNumberPattern).Count == 0)
            {
                return CommonConsts.E144;
            }

            if (model.Number.Length > 6)
            {
                return CommonConsts.E145;
            }
            #endregion

            #region PostalCode

            if (string.IsNullOrEmpty(model.PostalCode))
            {
                return CommonConsts.E134;
            }

            model.PostalCode = model.PostalCode.Trim();

            if (model.PostalCode.Length < 5 || model.PostalCode.Length > 50)
            {
                return CommonConsts.E135;
            }

            #endregion

            #region Phone

            if (string.IsNullOrEmpty(model.Phone))
            {
                return CommonConsts.E119;
            }

            model.Phone = model.Phone.Trim();

            if (Regex.Matches(model.Phone, CommonConsts.PhonePatter).Count == 0)
            {
                return CommonConsts.E120;
            }

            if (model.Phone.Length < 9 || model.Phone.Length > 30)
            {
                return CommonConsts.E121;
            }

            #endregion

            #region AccountType

            int accountType = 0;

            if (model.AccountType == null || !Int32.TryParse(model.AccountType, out accountType))
            {
                return CommonConsts.E141;
            }

            if (!Enum.IsDefined(typeof(AccountType), accountType))
            {
                return CommonConsts.E264;
            }

            #endregion

            #region If provider

            if (accountType == (int)RoyalApps.Areas.api.Models.AccountModel.AccountType.ServiceProvider)
            {
                #region CompanyDescription

                if (string.IsNullOrEmpty(model.CompanyDescription))
                {
                    return CommonConsts.E152;
                }

                if (model.CompanyDescription.Length > 500)
                {
                    return CommonConsts.E153;
                }

                #endregion

                #region CompanyName

                if (string.IsNullOrEmpty(model.CompanyName))
                {
                    return CommonConsts.E148;
                }
                model.CompanyName = model.CompanyName.Trim();
                if (model.CompanyName.Length > 300)
                {
                    return CommonConsts.E149;
                }
                
                #endregion

                #region CompanyName

                if (model.CompanyName.Length > 200)
                {
                    return CommonConsts.E165;
                }

                #endregion

                #region CompanyNIP

                //if (!string.IsNullOrEmpty(model.NIP))
                //{
                //    model.NIP = model.NIP.Trim();
                //    if (model.NIP.Length != 10)
                //    {
                //        return CommonConsts.E159;
                //    }

                //    if (Regex.Matches(model.NIP, CommonConsts.NumberPatter).Count == 0)
                //    {
                //        return CommonConsts.E160;
                //    }
                //}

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

                #region CompanyBusinessAreaId
                int companyBusinessAreaId = 0;
                if (model.CompanyBusinessAreaId == null || !Int32.TryParse(model.AccountType, out companyBusinessAreaId))
                {
                    return CommonConsts.E154;
                }

                if (companyBusinessAreaId == 0)
                {
                    return CommonConsts.E155;
                }
                
                #endregion
            }

            #endregion

            return string.Empty;
        }
    }
}