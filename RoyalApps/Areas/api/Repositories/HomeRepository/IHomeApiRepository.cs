using Microsoft.Xrm.Sdk.Metadata;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.api.Models.MarketingModel;
using RoyalApps.Model;
using System;
using System.Collections.Generic;
using System.Globalization;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// IHomeApiRepository
    /// </summary>
    public interface IHomeApiRepository
    {
        Contact GetContactByAppId(string username);
        IList<MarketingAudienceContact> GetMarketingAudience();
        IList<MarketingCrmRecord> GetMarketingCrmRecords();
        int SyncProviderServicesToContacts();
        /// <summary>
        /// Get CRM contact details
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        Contact GetContact(Guid userCrmId);

        /// <summary>
        /// Logged user details
        /// </summary>
        /// <param name="loggedUserId"></param>
        /// <returns></returns>
        Aspnetuserdetails LoggedUserDetails(string loggedUserId);

        /// <summary>
        /// Get available failure subjects
        /// </summary>
        /// <param name="culture"></param>
        /// <returns></returns>
        IEnumerable<FailureSubject> GetFailureSubjects(CultureInfo culture);
        /// <summary>
        /// 
        /// </summary>
        /// <param name="culture"></param>
        /// <param name="subjectId"></param>
        /// <param name="svcContext"></param>
        /// <returns></returns>
        List<FailureSubject> FailureSabjects(CultureInfo culture, XrmServiceContext svcContext);

        /// <summary>
        /// Get option set
        /// </summary>
        /// <param name="entityName"></param>
        /// <param name="attributeName"></param>
        /// <returns></returns>
        OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName);

        /// <summary>
        /// Get account details using CRM user identifier
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        Account GetAccountByCrmUser(Guid userCrmId);

        /// <summary>
        /// Get provided services
        /// </summary>
        /// <param name="crmUserId"></param>
        /// <param name="culture"></param>
        IEnumerable<ServiceIdModel> GetProvidedServices(Guid crmUserId, CultureInfo culture);

        /// <summary>
        /// Get country identifier bycode
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        Guid? GetCountryIdByCode(string code);
    }
}