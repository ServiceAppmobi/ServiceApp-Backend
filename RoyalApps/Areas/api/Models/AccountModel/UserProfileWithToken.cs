using RoyalApps.Areas.api.Models.CreditCardModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using System.Collections.Generic;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    public class UserProfileWithToken
    {
        /// <summary>
        /// User identifier
        /// </summary>
        public string UserId { get; set; }

        /// <summary>
        /// Name 
        /// </summary>
        public string UserName { get; set; }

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
        public string City { get; set; }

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
        /// Access Token
        /// </summary>
        public string AccessToken { get; set; }
    }
}