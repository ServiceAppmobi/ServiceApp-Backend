using RoyalApps.Areas.api.Models.RegisterModel;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// IRegisterApiRepository
    /// </summary>
    public interface IRegisterApiRepository
    {
        Task<ResponseModel> RegisterAsync(WebRegisterModel model, string authType);
        ResponseModel RegisterCustomer(RegisterModel regsiterModel);

        ResponseModel RegisterCustomerInSqlRepo(RegisterModel regsiterModel);
        new_kodweryfikacyjny GetActualCodeVerification();
        
        /// <summary>
        /// Check SMS verification code
        /// </summary>
        /// <param name="smsCode"></param>
        /// <returns></returns>
        bool CheckVerificationCode(string smsCode);

        /// <summary>
        /// Get countries
        /// </summary>
        /// <returns></returns>
        List<CountryModel> GetCountries();

        /// <summary>
        /// Request contacts
        /// </summary>
        /// <param name="contacts"></param>
        /// <param name="userCrmId"></param>
        void RequestContacts(RequestContactModel contacts, Guid userCrmId);

        /// <summary>
        /// Get all types services
        /// </summary>
        /// <param name="culture"></param>
        /// <returns></returns>
        List<ServiceIdModel> GetAllTypesServices(CultureInfo culture);

        ResponseModel RegisterServiceProvider(RegisterServiceProviderModel registerModel);

        void InsertContact(List<ContactModel> contacts, Guid ServiceId);
    }
}
