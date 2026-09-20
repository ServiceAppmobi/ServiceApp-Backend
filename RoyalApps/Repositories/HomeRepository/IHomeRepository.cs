using DotNet.Highcharts;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Ninject.Activation;
using RoyalApps.Areas.API.Models;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Data.SqlServer.Mapping;
using RoyalApps.Helpers;
using RoyalApps.Model;
using RoyalApps.Models;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Resources;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface IHomeRepository
    {
        IList<Contact> GetContact(SessionContainer sessionContainer);
        Aspnetuserdetails LoggedUserDetails(string loggedUserId);
        Aspnetuserdetails UserDetailsfromPhone(string userphone);

        IList<Account> AccountCommunityInformations(string loggedUserId);
        string SetUserPanel(Aspnetuserdetails userDetails, bool isUserAdmin);
        new_zarzadca GetAdministrator(string loggedUserId);
        bool UpdateAccount(string loggedUserId, string email, string mobilePhone);
        bool CheckIfChangedPassword(SessionContainer sessionContainer);
        string CheckIfUserCommunityIsActive(string loggedUserId);
        bool SychroCommunities();
        bool SychroTenant(ResourceManager rm);
        IList<new_odczytlicznika> CountersResults(IList<new_licznikgazu> counters, DateTime userPackageNarrow);
        IList<new_licznikgazu> Counters(SessionContainer sessionContainer, string loggedUserId, Guid? localId);
        new_licznikgazu CounterDetails(Guid id);
        Highcharts CounterResultDiagram(IList<new_licznikgazu> countersGuidList, IList<new_odczytlicznika> countersResults);
        DateTime GetPackageNarrow(string package);
        bool AddExistingUser(string pesel, string password);
        IList<string> GetUserRoles(string loggedUserId);
        bool IsUserAdmin(string loggedUserId);
        IList<Account> GetCommunitiesByUser(string loggedUserId);
        Account GetSelectedCommunity(string id);
        bool CommunityBelongsToUser(string loggedUserId, string communityId);
        IList<new_lokal> GetLocalsListByChosenCommunity(Guid? communityId);
        IList<LocalHelper> LocalsForSelectList(IList<new_lokal> localsList);
        bool CheckIfUserIsTenant(string useridcrm);
        OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName);
        int GetLanguage(SessionContainer sessionContainer);
        TransactionCurrency GetCurrency(Guid CurrencyId);
        bool SetLanguage(SessionContainer sessionContainer, int languageId);
        Task<IList<CalendarModel>> GetEvents(SessionContainer sessionContainer, DateTime StartDate);
        CalendarModel GetEvent(SessionContainer sessionContainer, Guid guid);
        void RegistrationAuthToMD(SessionContainer sessionContainer, HttpRequestBase req);
        Task<Aspnetusers> GetUserByEmailAsync(string email);
        bool CounterSave(CounterViewModel counter, SessionContainer sessionContainer, Guid id);
        AccountTypeModel GetUserCrmAccountType(string login);
    }
}
