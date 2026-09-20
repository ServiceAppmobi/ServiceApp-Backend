using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;
using RoyalApps.Helpers;
using System.Resources;

namespace RoyalApps.Repostories
{
    using Newtonsoft.Json;
    using System.Drawing;
    using System.Web;
    using RoyalApps.Repostories;
    using Xrm;
    using Microsoft.Xrm.Client;
    using Microsoft.Xrm.Client.Services;
    using Microsoft.AspNet.Identity;
    using RoyalApps.Controllers;
    using Microsoft.AspNet.Identity.EntityFramework;
    using RoyalApps.Model;
    using RoyalApps.Models;
    using Microsoft.Xrm.Sdk.Query;
    using RoyalApps.Helpers;
    using DotNet.Highcharts;
    using DotNet.Highcharts.Options;
    using DotNet.Highcharts.Enums;
    using Microsoft.Xrm.Sdk.Metadata;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using System.Reflection;
    using RoyalApps.Data.SqlServer.Mapping;
    using RoyalApps.Data.ModelMaps;
    using Ninject.Activation;
    using System.IO;
    using RoyalApps.Areas.API.Models;
    using RoyalApps.ViewModels.HomeViewModels;
    using System.Net;
    using RoyalApps.Areas.api.Repositories;
    using System.Xml;
    using Microsoft.Xrm.Tooling.Connector;

    public class HomeRepository : BaseRepository, IHomeRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;
        private IBillsRepository _billsRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        //Inicjalizacja repozytorium
        public HomeRepository(ISession session, IBillsRepository billsRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {

                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _session = session;
            _billsRepository = billsRepository;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region zakładki moje dane i zarządca (autoryzacja i ustawienia użytkownika)

        /// <summary>
        /// Pobranie szczegółowych infromacji na temat zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <returns>Aspnetuserdetails</returns>
        public Aspnetuserdetails LoggedUserDetails(string loggedUserId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userDetails = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId || x.userphone == loggedUserId).FirstOrDefault();

                return userDetails;
            }
        }
        /// <summary>
        /// Pobranie szczegółowych infromacji na temat zalogowanego użytkownika
        /// </summary>
        /// <param name="userphone">user phone zalogowanego użytkownika</param>
        /// <returns>Aspnetuserdetails</returns>
        public Aspnetuserdetails UserDetailsfromPhone(string userphone)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userDetails = _session.Query<Aspnetuserdetails>().Where(x =>  x.userphone == userphone).FirstOrDefault();

                return userDetails;
            }
        }

        /// <summary>
        /// Pobranie Aspnetuser na podstawie adresu email
        /// </summary>
        /// <param name="email">email</param>
        /// <returns>Aspnetusers</returns>
        public async Task<Aspnetusers> GetUserByEmailAsync(string email)
        {
            try
            {
                var userDetails = _session.Query<Aspnetuserdetails>().Where(x => x.useremail == email).FirstOrDefault();
                Aspnetusers user = _session.Query<Aspnetusers>().Where(x => x.id == userDetails.userid).FirstOrDefault();

                return user;
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Ustawienie odpowiedniego panelu na podstawie uprawnień
        /// </summary>
        /// <param name="userDetails">szcegóły użytkownika</param>
        /// <param name="isUserAdmin">czy admin</param>
        /// <returns>string</returns>
        public string SetUserPanelOld(Aspnetuserdetails userDetails, bool isUserAdmin)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Guid userCommunityIdCrm = new Guid(userDetails.usercommunityid);
                Guid userIdCrm = new Guid(userDetails.useridcrm);

                // sprawdzenie czy jest kontaktem podstawowym
                // lista wspólnot, których contactUser jest kontaktem podstawowym
                var accountsList = svcContext.AccountSet.Where(x => x.new_contact_account_Kontaktpodstawowy.Id == userIdCrm).ToList();

                string userPanel;

                // jeśli jest kontaktem podstawowym dla żadnego z AccountSet                
                //if (accountsList.Count > 0)
                if (isUserAdmin == true)
                {
                    userPanel = "Admin";
                }
                else
                {
                    // czy jest lokatorem
                    var accountUser = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).FirstOrDefault();
                    userPanel = (accountUser.new_Paneldlalokatorow != null) ? svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).Select(x => x.FormattedValues["new_paneldlalokatorow"]).FirstOrDefault() : "Minimalny";
                }

                return userPanel;
            }
        }
        /// <summary>
        /// Ustawienie odpowiedniego panelu na podstawie uprawnień
        /// </summary>
        /// <param name="userDetails">szcegóły użytkownika</param>
        /// <param name="isUserAdmin">czy admin</param>
        /// <returns>string</returns>
        public string SetUserPanel(Aspnetuserdetails userDetails, bool isUserAdmin)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Guid? userCommunityIdCrm = null;
                if (!string.IsNullOrEmpty(userDetails.usercommunityid))
                    userCommunityIdCrm = new Guid(userDetails.usercommunityid);
                Guid userIdCrm = new Guid(userDetails.useridcrm);

                // sprawdzenie czy jest kontaktem podstawowym
                // lista wspólnot, których contactUser jest kontaktem podstawowym
                var accountsList = svcContext.AccountSet.Where(x => x.new_contact_account_Kontaktpodstawowy.Id == userIdCrm).ToList();

                string userPanel;

                // jeśli jest kontaktem podstawowym dla żadnego z AccountSet                
                //if (accountsList.Count > 0)
                if (isUserAdmin == true)
                {
                    userPanel = "Admin";
                }
                else
                {
                    if (userCommunityIdCrm != null)
                    {
                        // czy jest lokatorem
                        var accountUser = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm.Value).FirstOrDefault();
                        if (accountUser != null)
                        {
                            userPanel = (accountUser.new_Paneldlalokatorow != null) ? svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm.Value).Select(x => x.FormattedValues["new_paneldlalokatorow"]).FirstOrDefault() : "Minimalny";
                            userPanel = CommonHelper.TransformRoleEnglishToPolish(userPanel);
                        }
                        else
                            userPanel = "Minimalny";
                    }
                    else
                    {
                        userPanel = "Minimalny";
                    }
                }

                return userPanel;
            }
        }
        /// <summary>
        /// Pobranie danych o wspólnotach do których należy zalogowany użytkownik
        /// </summary>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <returns>Lista obiektów Account</returns>
        public IList<Account> AccountCommunityInformations(string loggedUserId)
        {
            var list = new List<Account>();
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).FirstOrDefault();
                if (userCommunity != null && userCommunity.usercommunityid != null)
                {
                    Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);
                    list = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).ToList<Account>();
                }
                else
                {
                    list = null;
                }

                return list;
            }
        }

        /// <summary>
        /// pobieranie listy wspólnot dla podanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <returns>Lista obiektów Account</returns>
        public IList<Account> GetCommunitiesByUser(string loggedUserId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userIdCrmString = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).Select(x => x.useridcrm).FirstOrDefault();
                Guid userIdCrm = new Guid(userIdCrmString);

                return svcContext.AccountSet.Where(x =>
                            x.new_contact_account_Kontaktpodstawowy.ContactId == userIdCrm
                            || x.new_contact_account_Iczlonekzarzadu.ContactId == userIdCrm
                            || x.new_contact_account_IIczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_IIIczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_IVczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_Vczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_VIczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_VIIczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_VIIIczonekzarzdu.ContactId == userIdCrm
                            || x.new_contact_account_IXczonekzarzdu.ContactId == userIdCrm
                            ).ToList();
            }
        }

        /// <summary>
        /// Pobranie danych o zalogowanym użytkowniku
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> GetContact(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userInfo = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                Guid userIdCrm = userInfo != null ? new Guid(userInfo.useridcrm) : new Guid();
                var list = svcContext.ContactSet.Where(x => x.Id == userIdCrm).ToList<Contact>();

                return list;
            }
        }

        /// <summary>
        ///  Pobieranie danych o zarządcy
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <returns>new_zarzadca</returns>
        public new_zarzadca GetAdministrator(string loggedUserId)
        {
            var list = new new_zarzadca();
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).FirstOrDefault();
                if (userCommunity.usercommunityid != null)
                {
                    Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);
                    var community = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).ToList<Account>().FirstOrDefault();
                    list = svcContext.new_zarzadcaSet.ToList<new_zarzadca>().FirstOrDefault();
                }
                else
                {
                    list = null;
                }

                return list;
            }
        }

        /// <summary>
        /// Update maila oraz telefonu zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <param name="email">Email użytkownika</param>
        /// <param name="mobilePhone">Telefon użytkownika</param>
        /// <returns>bool</returns>
        public bool UpdateAccount(string loggedUserId, string email, string mobilePhone)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var useridcrm = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).Select(x => x.useridcrm).FirstOrDefault();

                    ColumnSet cols = new ColumnSet(
                            new String[] { "emailaddress1", "mobilephone" });
                    Contact account = (Contact)proxy.Retrieve("contact", new Guid(useridcrm), cols);
                    account.EMailAddress1 = email;
                    account.MobilePhone = mobilePhone;
                    proxy.Update(account);

                    return true;
                }
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>
        /// Sprawdzanie czy nastąpiła zmiana hasła przy pierwszym zalogowaniu
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>bool</returns>
        public bool CheckIfChangedPassword(SessionContainer sessionContainer)
        {
            try
            {
                var userdetails = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                var passStatus = userdetails.userischangedpass != 1 ? false : true;
                if (!passStatus)
                {
                    userdetails.userischangedpass = 1;
                    using (var tran = _session.BeginTransaction())
                    {
                        _session.SaveOrUpdate(userdetails);
                        tran.Commit();
                    }
                }

                return passStatus;
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>
        /// Sprawdzenie czy dana wspólnota ma status włączony
        /// </summary>
        /// <param name="id">Id zalogowanego użytkownika</param>
        /// <returns>string</returns>
        public string CheckIfUserCommunityIsActive(string loggedUserId)
        {
            try
            {
                var returnValue = "true";
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).FirstOrDefault();
                    if (userCommunity.usercommunityid != null)
                    {
                        Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);
                        var communityStatus = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).Select(x => x.new_Statuskonta).FirstOrDefault();
                        if (communityStatus.Value == 100000002 || communityStatus.Value == 100000003)
                        {
                            returnValue = "false";
                        }
                    }

                    return returnValue;
                }
            }
            catch (Exception Ex)
            {
                return "false";
            }
        }

        /// <summary>
        /// Sprawdzenie czy użytkownik jest adminem
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <returns>bool</returns>
        public bool IsUserAdmin(string loggedUserId)
        {
            var rolesList = GetUserRoles(loggedUserId);
            if (rolesList != null && rolesList.Count > 0)
            {
                foreach (var role in rolesList)
                {
                    if (role == "1")
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// pobranie wszystkich ról zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <returns></returns>
        public IList<string> GetUserRoles(string loggedUserId)
        {
            var loggedUser = _session.Query<Aspnetusers>().Where(x => x.id == loggedUserId).FirstOrDefault();

            var roles = new List<string>();

            if (loggedUser != null)
            {
                foreach (var role in loggedUser.aspnetuserroles)
                {
                    roles.Add(role.roleid);
                }
            }

            return roles;
        }

        /// <summary>
        /// Wspólnoty należące do użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <param name="communityId">Id wspólnoty</param>
        /// <returns></returns>
        public bool CommunityBelongsToUser(string loggedUserId, string communityId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var userIdCrmString = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).Select(x => x.useridcrm).FirstOrDefault();
                Guid userIdCrm = new Guid(userIdCrmString);

                var community = svcContext.AccountSet.Where(x => x.AccountId == new Guid(communityId) & x.new_Kontaktpodstawowy.Id == userIdCrm).FirstOrDefault();

                return (community == null) ? false : true;
            }
        }

        /// <summary>
        /// Zwraca wspólnotę o wybranym id
        /// </summary>
        /// <param name="communityId">id wspolnoty</param>
        /// <returns>Account</returns>
        public Account GetSelectedCommunity(string communityId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                Account selectedCommunity = new Account();

                if (communityId != null)
                {
                    selectedCommunity = svcContext.AccountSet.Where(x => x.AccountId == new Guid(communityId)).FirstOrDefault();
                }

                return selectedCommunity;
            }
        }

        /// <summary>
        /// Dodanie użytkownika z CRM do AspNetUsers    
        /// </summary>
        /// <param name="pesel">pesel</param>
        /// <param name="password">hasło</param>
        /// <returns>bool</returns>
        public bool AddExistingUser(String pesel, String password)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                List<string> ContactList = svcContext.ContactSet.Where(a => a.new_PESEL != null && a.new_PESEL != string.Empty).Select(a=>a.new_PESEL).Take(200).ToList();
                var existingContact = svcContext.ContactSet.Where(x => x.new_PESEL == pesel).FirstOrDefault();

                //var accountsList = svcContext.AccountSet.Where(x => x.new_contact_account_Kontaktpodstawowy.ContactId == existingContact.ContactId).ToList();
                if (existingContact != null)
                {
                    // sprawdź czy użytkownik istnieje już w bazie danych
                    //var existingUser = UserManager.Find(pesel, password);
                    var existingUser = UserManager.FindByName(pesel);

                    if (existingUser != null)
                    {
                        if (existingContact.new_Wsplnota1 != null)
                        {
                            UserManager.AddToRole(existingUser.Id, "Lokator");
                        }

                        var accounts = svcContext.AccountSet.Where(x =>
                            x.new_contact_account_Kontaktpodstawowy.ContactId == existingContact.ContactId
                            || x.new_contact_account_Iczlonekzarzadu.ContactId == existingContact.ContactId
                            || x.new_contact_account_IIczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_IIIczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_IVczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_Vczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_VIczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_VIIczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_VIIIczonekzarzdu.ContactId == existingContact.ContactId
                            || x.new_contact_account_IXczonekzarzdu.ContactId == existingContact.ContactId
                            ).ToList();

                        if (accounts.Count > 0)
                        {
                            UserManager.AddToRole(existingUser.Id, "Admin");
                        }
                    }
                    else
                    {
                        // wykonaj poniższy kod jeśli użytkownika nie ma w bazie
                        var user = new ApplicationUser() { UserName = existingContact.new_PESEL };
                        var result = UserManager.Create(user, existingContact.new_PESEL);
                        if (result.Succeeded)
                        {
                            var newUser = _session.Query<Aspnetusers>().Where(x => x.username.Equals(existingContact.new_PESEL)).FirstOrDefault();

                            if (existingContact.new_Wsplnota1 != null)
                            {
                                UserManager.AddToRole(user.Id, "Lokator");
                            }

                            var accounts = svcContext.AccountSet.Where(x =>
                                x.new_contact_account_Kontaktpodstawowy.ContactId == existingContact.ContactId
                                || x.new_contact_account_Iczlonekzarzadu.ContactId == existingContact.ContactId
                                || x.new_contact_account_IIczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_IIIczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_IVczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_Vczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_VIczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_VIIczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_VIIIczonekzarzdu.ContactId == existingContact.ContactId
                                || x.new_contact_account_IXczonekzarzdu.ContactId == existingContact.ContactId
                                ).ToList();

                            if (accounts.Count > 0)
                            {
                                UserManager.AddToRole(user.Id, "Admin");
                            }

                            Aspnetuserdetails newUserDetails = new Aspnetuserdetails();
                            newUserDetails.userid = newUser.id;
                            newUserDetails.useridcrm = existingContact.Id.ToString();
                            newUserDetails.useremail = existingContact.EMailAddress1;
                            newUserDetails.userphone = existingContact.MobilePhone;
                            newUserDetails.username = existingContact.FirstName;
                            newUserDetails.usersurname = existingContact.LastName;
                            if (existingContact.new_Wsplnota1 != null)
                            {
                                newUserDetails.usercommunityid = existingContact.new_Wsplnota1.Id.ToString();
                            }

                            using (var tran = _session.BeginTransaction())
                            {
                                try
                                {
                                    _session.Save(newUserDetails);
                                    tran.Commit();
                                }
                                catch (Exception Ex)
                                {
                                    throw new Exception(Ex.Message);
                                }
                            }
                        }
                    }
                }
                else
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Synchronizacja wszystkich nowych członków wspólnot
        /// </summary>
        /// <param name="rm">resources</param>
        /// <returns>bool</returns>
        public bool SychroTenant(ResourceManager rm)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var list = svcContext.ContactSet.OrderBy(x => x.FirstName).ToList<Contact>();

                // dodanie od nowa wszystkich nowych użytkowników do tabeli AspNetUsers i w relacji
                foreach (Contact contact in list)
                {
                    if (contact.new_PESEL == null)
                    {
                        var checkIfUserExists = _session.Query<Aspnetusers>().Where(x => x.username == contact.new_PESEL).FirstOrDefault();
                        if (checkIfUserExists != null && contact.new_PESEL != null)
                        {
                            var user = new ApplicationUser() { UserName = contact.new_PESEL };
                            var result = UserManager.Create(user, contact.new_PESEL);
                            if (result.Succeeded)
                            {
                                var newUser = _session.Query<Aspnetusers>().Where(x => x.username.Equals(contact.new_PESEL)).FirstOrDefault();
                                var result2 = UserManager.AddToRole(newUser.id, "Lokator");
                                Aspnetuserdetails newUserDetails = new Aspnetuserdetails();
                                newUserDetails.userid = newUser.id;
                                newUserDetails.useridcrm = contact.Id.ToString();
                                newUserDetails.useremail = contact.EMailAddress1;
                                newUserDetails.userphone = contact.MobilePhone;
                                newUserDetails.username = contact.FirstName;
                                newUserDetails.usersurname = contact.LastName;
                                if (contact.new_Wsplnota1 != null)
                                {
                                    newUserDetails.usercommunityid = contact.new_Wsplnota1.Id.ToString();
                                }

                                using (var tran = _session.BeginTransaction())
                                {
                                    try
                                    {
                                        _session.Save(newUserDetails);
                                        tran.Commit();
                                    }
                                    catch (Exception Ex)
                                    {
                                        throw new Exception(Ex.Message);
                                    }
                                }
                                EmailHelper.SendWelcomeEmailToUserFromMD(contact.EMailAddress1, 0, rm);
                            }
                        }
                    }
                }
                return true;
            }
        }

        /// <summary>
        /// Synchronizacja wszystkich nowych wspólnot
        /// </summary>
        /// <returns>bool</returns>
        public bool SychroCommunities()
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var list = svcContext.AccountSet.ToList<Account>();

                //DateTime today = DateTime.Today;
                // usunięcie wszystkich użytkowników z tabeli AspNetUsers
                //var allOldUsers = _session.Query<Aspnetusers>().Where(x => x.username != "admin" && x.username != "pkarolak");
                //foreach (Aspnetusers oldContact in allOldUsers)
                //{
                //    try
                //    {
                //        var userRole = _session.Query<Aspnetuserroles>().Where(x => x.userid == oldContact.id).FirstOrDefault();
                //        var userDetails = _session.Query<Aspnetuserdetails>().Where(x => x.userid == oldContact.id).FirstOrDefault();
                //        using (var tran = _session.BeginTransaction())
                //        {
                //            if (userRole != null)
                //            {
                //                _session.Delete(userRole);
                //            }
                //            if (userDetails != null)
                //            {
                //                _session.Delete(userDetails);
                //            }
                //            //_session.Delete(oldContact);
                //            tran.Commit();
                //        }
                //    }
                //    catch (Exception Ex)
                //    {
                //        throw new Exception(Ex.Message);
                //    }
                //}

                foreach (Account account in list)
                {
                    var checkIfUserExists = _session.Query<Aspnetusers>().Where(x => x.username == account.new_NIP).FirstOrDefault();
                    if (checkIfUserExists == null && account.new_NIP != null)
                    {
                        var user = new ApplicationUser() { UserName = account.new_NIP };
                        var result = UserManager.Create(user, account.new_NIP);
                        if (result.Succeeded)
                        {
                            var newUser = _session.Query<Aspnetusers>().Where(x => x.username.Equals(account.new_NIP)).FirstOrDefault();
                            var result2 = UserManager.AddToRole(newUser.id, "Wspolnota");
                            Aspnetuserdetails newUserDetails = new Aspnetuserdetails();
                            newUserDetails.userid = newUser.id;
                            newUserDetails.useridcrm = account.PrimaryContactId != null ? account.PrimaryContactId.Id.ToString() : string.Empty;
                            newUserDetails.usercommunityid = account.AccountId.ToString();
                            newUserDetails.useremail = account.EMailAddress1;
                            newUserDetails.userphone = account.new_Telefonkomrkowy;
                            newUserDetails.username = account.Name;
                            using (var tran = _session.BeginTransaction())
                            {
                                try
                                {
                                    _session.Save(newUserDetails);
                                    tran.Commit();
                                }
                                catch (Exception Ex)
                                {

                                    throw new Exception(Ex.Message);
                                }
                            }
                            EmailHelper.SendWelcomeEmailToUserFromMD(account.EMailAddress1, 1, rm);
                        }
                    }
                }
                return true;
            }
        }

        /// <summary>
        /// Lista wspólnot głównym selecie dla administratora
        /// </summary>
        /// <param name="localsList">lista lokali</param>
        /// <returns>Lista obiektow LocalHelper</returns>
        public IList<LocalHelper> LocalsForSelectList(IList<new_lokal> localsList)
        {
            IList<LocalHelper> SelectListLocals = new List<LocalHelper>();

            if (localsList != null && localsList.Count > 0)
            {
                foreach (var local in localsList)
                {
                    SelectListLocals.Add(new LocalHelper(local.Id, local.new_Budynek.Name + " " + local.new_name + ", " + local.new_Ulica.Name + ", " + local.new_Kodpocztowy.Name + " " + local.new_Miejscowosc.Name));
                }
            }

            return SelectListLocals;
        }

        /// <summary>
        /// pobranie lokali należących do wybranej wspólnoty
        /// </summary>
        /// <param name="communityId">id wspólnoty</param>
        /// <returns>Lista obiektów new_lokal</returns>
        public IList<new_lokal> GetLocalsListByChosenCommunity(Guid? communityId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return svcContext.new_lokalSet.Where(x => x.new_Wsplnota.Id == communityId).ToList();
            }
        }

        /// <summary>
        /// sprawdzenie czy użytkownik jest lokatorem
        /// </summary>
        /// <param name="useridcrm">id użytkownika w CRM</param>
        /// <returns>bool</returns>
        public bool CheckIfUserIsTenant(string useridcrm)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                var loggedUserId = useridcrm;
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Guid userIdCrm = new Guid(loggedUserId);

                // sprawdzenie piwnic
                var basements = svcContext.new_piwnicaSet.Where(x => x.new_Wlasciciel1.Id == userIdCrm || x.new_wlasciciel2.Id == userIdCrm || x.new_Wlasciciel3.Id == userIdCrm || x.new_Najemca.Id == userIdCrm).ToList<new_piwnica>().Count;
                var locals = svcContext.new_lokalSet.Where(x => x.new_wasciciel.Id == userIdCrm || x.new_Wlasciciel.Id == userIdCrm || x.new_wlasciciel2.Id == userIdCrm || x.new_wasciciel3.Id == userIdCrm || x.new_Najemca1.Id == userIdCrm).ToList<new_lokal>().Count;
                var garages = svcContext.new_garazSet.Where(x => x.new_Wasciciel1.Id == userIdCrm || x.new_Wasciciel2.Id == userIdCrm || x.new_Walsciciel3.Id == userIdCrm).ToList<new_garaz>().Count;
                var parkings = svcContext.new_miejsceparkingoweSet.Where(x => x.new_Wlasciciel.Id == userIdCrm).ToList<new_miejsceparkingowe>().Count;

                return (basements == 0 && locals == 0 && garages == 0 && parkings == 0) ? false : true;
            }
        }

        public AccountTypeModel GetUserCrmAccountType(string login)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Contact contact = svcContext.ContactSet.Where(x => x.MiddleName == login).FirstOrDefault();

                var contacts = svcContext.ContactSet.Where(x => x.MiddleName == login).ToList();
                AccountTypeModel accountTypeModel = new AccountTypeModel();
                if (contact == null)
                    return accountTypeModel;
                var result = RetrieveOptionSet("contact", "new_stanowisko");
                var resultList = result.Options.ToList();

                var stanowisko = resultList.Where(x => x.Value == contact.new_Stanowisko.Value).FirstOrDefault();

                accountTypeModel.id = stanowisko.Value;


                return accountTypeModel;
            }
        }

        /// <summary>
        /// Pobieranie zawężenia dla danego pakietu
        /// </summary>
        /// <param name="package">nazwa pakietu</param>
        /// <returns>Data do zawężenia</returns>
        public DateTime GetPackageNarrow(string package)
        {
            DateTime date;
            switch (package)
            {
                case "Minimalny":
                    date = DateTime.Now.AddMonths(-6).Date;
                    break;
                case "Podstawowy":
                    date = DateTime.Now.AddMonths(-12).Date;
                    break;
                case "Profesjonalny":
                    date = DateTime.Now.AddMonths(-24).Date;
                    break;
                case "Biznesowy":
                    date = Convert.ToDateTime("2010-01-01").Date;
                    break;
                case "Admin":
                    date = DateTime.Now.AddMonths(-13).Date;
                    break;
                default:
                    date = DateTime.Now.AddMonths(-6).Date;
                    break;
            }
            return new DateTime(date.Year, date.Month, 1);
        }

        /// <summary>
        /// pobranie listy opcji (wartość, nazwa)
        /// </summary>
        /// <param name="entityName">nazwa encji w MD</param>
        /// <param name="attributeName">nazwa atrybutu w MD</param>
        /// <returns>OptionSetMetadata</returns>
        public OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                var entityResponse = (RetrieveEntityResponse)proxy.Execute(
                    new RetrieveEntityRequest { LogicalName = entityName, EntityFilters = EntityFilters.Attributes });

                var entityMetadata = entityResponse.EntityMetadata;

                for (int i = 0; i < entityMetadata.Attributes.Length; i++)
                {
                    if (attributeName.Equals(entityMetadata.Attributes[i].LogicalName))
                    {
                        if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.Picklist)
                        {
                            var attributeMD = (PicklistAttributeMetadata)
                                entityMetadata.Attributes[i];
                            return attributeMD.OptionSet;
                        }

                        if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.State)
                        {
                            var attributeMD = (StateAttributeMetadata)entityMetadata.Attributes[i];
                            return attributeMD.OptionSet;
                        }
                    }
                }

                return null;
            }
        }

        #endregion

        #region zakładka liczniki

        /// <summary>
        /// Metoda pobierająca wszystkie liczniki zalogowanego użytkownika
        /// </summary>
        /// <param name="counters">lista liczników</param>
        /// <param name="userPackageNarrow">dostępny pakiet</param>
        /// <returns>Lista obiektów new_odczytlicznika</returns>
        public IList<new_odczytlicznika> CountersResults(IList<new_licznikgazu> counters, DateTime userPackageNarrow)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    List<new_odczytlicznika> countersResultList = new List<new_odczytlicznika>();

                    foreach (var counter in counters)
                    {
                        var counterResults = svcContext.new_odczytlicznikaSet.Where(x => x.new_Licznik.Id == counter.Id && x.CreatedOn >= userPackageNarrow).ToList<new_odczytlicznika>();
                        foreach (var counterResult in counterResults)
                        {
                            countersResultList.Add(counterResult);
                        }
                    }

                    return countersResultList.OrderByDescending(x => x.CreatedOn).ToList<new_odczytlicznika>();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Metoda pobierająca wszystkie odczyty liczników zalogowanego użytkownika
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <param name="localId">id lokalu</param>
        /// <returns>Lista obiektów new_licznikgazu</returns>
        public IList<new_licznikgazu> Counters(SessionContainer sessionContainer, string loggedUserId, Guid? localId)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var userIdCrmString = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).Select(x => x.useridcrm).FirstOrDefault();
                    Guid userIdCrm = new Guid(userIdCrmString);

                    var locals = new List<new_lokal>();

                    //sprawdzenie, czy użytkownik jest adminem
                    if (sessionContainer.IsUserAdmin == true)
                    {
                        //lokale całej wspólnoty
                        var community = svcContext.AccountSet.Where(x => x.AccountId == sessionContainer.ChosenCommunity.AccountId).FirstOrDefault();
                        // wybranie lokalu z listy lub pierwszego
                        locals = localId != null ? svcContext.new_lokalSet.Where(x => x.Id == localId).ToList() : svcContext.new_lokalSet.Where(x => x.new_Wsplnota.Id == community.Id).ToList();
                    }
                    else
                    {
                        //lokale użytkownika
                        locals = svcContext.new_lokalSet.Where(x => x.new_wasciciel.Id == userIdCrm || x.new_Wlasciciel.Id == userIdCrm || x.new_wlasciciel2.Id == userIdCrm || x.new_wasciciel3.Id == userIdCrm || x.new_Najemca1.Id == userIdCrm).ToList<new_lokal>();
                    }

                    List<Guid> localsList = new List<Guid>();
                    List<new_licznikgazu> countersList = new List<new_licznikgazu>();
                    // Artur - dla każdego lokalu dodajemy jego 3 liczniki (woda, gaz, prąd)                    
                    foreach (var local in locals)
                    {
                        var counters = svcContext.new_licznikgazuSet.Where(x => x.new_Lokal.Id == local.Id).ToList<new_licznikgazu>();
                        foreach (var counter in counters)
                        {
                            countersList.Add(counter);
                        }
                    }
                    List<new_licznikgazu> threeCounter = new List<new_licznikgazu>();

                    //dodajemy licznik wody
                    if (countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Wody").ToList().Count > 0)
                        threeCounter.Add(countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Wody").FirstOrDefault());
                    //dodajemy licznik prądu
                    if (countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Energi Elektrycznej").ToList().Count > 0)
                        threeCounter.Add(countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Energi Elektrycznej").FirstOrDefault());
                    //dodajemy licznik gazu
                    if (countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Gazu").ToList().Count > 0)
                        threeCounter.Add(countersList.Where(x => x.FormattedValues.ContainsKey("new_typ") && x.FormattedValues["new_typ"] == "Licznik Gazu").FirstOrDefault());

                    return threeCounter;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Pobieranie szczegółow dot. licznika
        /// </summary>
        /// <param name="id">id licznika</param>
        /// <returns>new_licznikgazu</returns>
        public new_licznikgazu CounterDetails(Guid id)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    var counter = svcContext.new_licznikgazuSet.Where(x => x.Id == id).ToList<new_licznikgazu>().FirstOrDefault();

                    return counter;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Dodanie nowego odczytu
        /// </summary>
        /// <param name="counter">licznik</param>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="id">id licznika</param>
        /// <returns>bool</returns>
        public bool CounterSave(CounterViewModel counter, SessionContainer sessionContainer, Guid id)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // sprawdzamy czy istnieje id licznika
                    if (id != null)
                    {
                        counter.CounterRead.new_Licznik = new EntityReference("new_licznikgazu", id);
                        svcContext.AddObject(counter.CounterRead);
                        var result = svcContext.SaveChanges();

                        return (result.Count > 0) ? true : false;
                    }

                    return false;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Wykres liczników
        /// </summary>
        /// <param name="countres">liczniki</param>
        /// <param name="countersResults">lista new_odczytlicznika</param>
        /// <returns>Highcharts</returns>
        public Highcharts CounterResultDiagram(IList<new_licznikgazu> countres, IList<new_odczytlicznika> countersResults)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                if (countersResults.Count > 0)
                {
                    List<string> charTitles = new List<string>();
                    var arraysSize = (int)Math.Round(countersResults.Count / 3.0, MidpointRounding.AwayFromZero);
                    object[] charSeries1 = new object[arraysSize];
                    object[] charSeries2 = new object[arraysSize];
                    object[] charSeries3 = new object[arraysSize];

                    //licznik
                    int i = 0; int j = 0; int k = 0; int l = 0;
                    //przypisujemy wartosci do utworoznej tablicy
                    foreach (var countersResult in countersResults)
                    {
                        if (countersResult.new_Licznik.Id == countres.ElementAt(0).Id)
                        {
                            if (countersResult.new_Zuzycie_mm != null)
                            {
                                charSeries1.SetValue(countersResult.new_Zuzycie_mm.Value, i);
                                i++;
                            }
                        }
                        else if (countersResult.new_Licznik.Id == countres.ElementAt(1).Id)
                        {
                            if (countersResult.new_Zuzycie_mm != null)
                            {
                                charSeries2.SetValue(countersResult.new_Zuzycie_mm.Value, j);
                                j++;
                            }
                        }
                        else if (countersResult.new_Licznik.Id == countres.ElementAt(2).Id)
                        {
                            if (countersResult.new_Zuzycie_mm != null)
                            {
                                charSeries3.SetValue(countersResult.new_Zuzycie_mm.Value, k);
                                k++;
                            }
                        }
                        if (l < i || l < j || l < k)
                        {
                            charTitles.Add(countersResult.CreatedOn.ToString().Substring(0, 7));
                            l++;
                        }
                    }

                    Highcharts chart = new Highcharts("chart")
                         .InitChart(new Chart { Type = ChartTypes.Column })
                         .SetTitle(new Title { Text = rm.GetString("MeterReading") })
                         .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Wear") + ": {point.y}</b>" })
                         .SetXAxis(new XAxis { Categories = charTitles.ToArray<string>() })
                         .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Wear") } })
                         .SetSeries(new[]
                        {
                            new Series { Name = rm.GetString("Water"), Data = new DotNet.Highcharts.Helpers.Data(charSeries1) },
                            new Series { Name = rm.GetString("Gas"), Data = new DotNet.Highcharts.Helpers.Data(charSeries2) },
                            new Series { Name = rm.GetString("Electricity"), Data = new DotNet.Highcharts.Helpers.Data(charSeries3) }
                        });
                    return chart;
                }
                else
                {
                    Highcharts chart = new Highcharts("chart")
                         .InitChart(new Chart { Type = ChartTypes.Column })
                         .SetTitle(new Title { Text = rm.GetString("MeterReading") })
                         .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Wear") + ": {point.y}</b>" })
                         .SetXAxis(new XAxis { Categories = new[] { DateTime.Now.Date.ToShortDateString() } })
                         .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Wear") } })
                         .SetSeries(new Series[]
                         {
                                new Series() { Name = rm.GetString("Water"), Data = null},
                                new Series() { Name = rm.GetString("Gas"), Data = null},
                                new Series() { Name = rm.GetString("Electricity"), Data = null}
                         });
                    return chart;
                }
            }
        }

        #endregion

        #region język i waluta

        /// <summary>
        /// Pobieramy język zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">ID zalogowanego użytkownika</param>
        /// <returns>int</returns>
        public int GetLanguage(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;

            int languageId;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                // pobierze id języka aktualnie zalogowanego kontaktu
                languageId = sessionContainer.Contact[0].new_Jezyk.Value;

            }

            return languageId;
        }

        /// <summary>
        /// Ustawienie języka panelu w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="languageId">id języka</param>
        /// <returns>bool</returns>
        public bool SetLanguage(SessionContainer sessionContainer, int languageId)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    IOrganizationService _proxy = (IOrganizationService)proxy;

                    if (languageId != null)
                    {
                        try
                        {
                            // ustawienie encji do edycji
                            Entity contact = new Entity("contact");

                            // ustawienie atrybutów do określenia edycji
                            ColumnSet attributes = new ColumnSet(new string[] { "contactid" });
                            contact = _proxy.Retrieve(contact.LogicalName, sessionContainer.Contact[0].Id, attributes);
                            contact["new_jezyk"] = new OptionSetValue(languageId);

                            // edycja encji
                            _proxy.Update(contact);
                        }
                        catch (Exception)
                        {

                            return false;
                        }
                    }
                }
                return true;
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Pobieramy aktualną walutę przypisaną do Wspólnoty
        /// </summary>
        /// <param name="CurrencyId">ID waluty jaką posiada wspólnota</param>
        /// <returns>TransactionCurrency</returns>
        public TransactionCurrency GetCurrency(Guid CurrencyId)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    var transactionCurrencyId = svcContext.PriceLevelSet.Where(x => x.Id == CurrencyId).Select(x => x.TransactionCurrencyId.Id).FirstOrDefault();
                    var Currency = svcContext.TransactionCurrencySet.Where(x => x.Id == transactionCurrencyId).FirstOrDefault();

                    return Currency;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region zakladka kalendarz

        /// <summary>
        /// Pobranie wydarzeń przypisanych do uzytkownika lub wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="StartDate">data początkowa</param>
        /// <returns>lista obiektów CalendarModel</returns>
        public async Task<IList<CalendarModel>> GetEvents(SessionContainer sessionContainer, DateTime StartDate)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    List<ActivityPointer> activities = new List<ActivityPointer>();
                    List<CalendarModel> calendarList = new List<CalendarModel>();
                    int count = 1;

                    // pobieramy id kontaktu
                    Guid contactId = sessionContainer.Contact[0].Id;

                    // pobieramy id wspolnoty
                    Guid accountId = sessionContainer.Contact[0].new_Wsplnota1.Id;

                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    // jeśli użytkownik jest adminem
                    if (sessionContainer.IsUserAdmin)
                    {
                        activities = svcContext.ActivityPointerSet.Where(x => x.ScheduledStart >= StartDate.AddDays(-7) && x.ScheduledEnd <= StartDate.AddDays(+7) && (x.RegardingObjectId.Id == accountId)).ToList<ActivityPointer>();
                    }
                    else
                    {
                        activities = svcContext.ActivityPointerSet.Where(x => x.ScheduledStart >= StartDate.AddDays(-7) && x.ScheduledEnd <= StartDate.AddDays(+7) && (x.RegardingObjectId.Id == contactId || x.RegardingObjectId.Id == accountId)).ToList<ActivityPointer>();
                    }

                    foreach (var activity in activities)
                    {
                        CalendarModel calendar = new CalendarModel()
                        {
                            Datestart = Convert.ToDateTime(activity.ScheduledStart),
                            Dateend = Convert.ToDateTime(activity.ScheduledEnd),
                            Text = activity.Subject,
                            Id = count,
                            Guid = activity.Id
                        };
                        count++;

                        calendarList.Add(calendar);
                    }

                    return calendarList;
                }
            }
            catch (Exception Ex)
            {
                throw new Exception(Ex.InnerException.Message);
            }
        }

        /// <summary>
        /// Pobranie wydarzenia na podstawie ID
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="eventId">id wydazrenia</param>
        /// <returns>CalendarModel</returns>
        public CalendarModel GetEvent(SessionContainer sessionContainer, Guid eventId)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    List<ActivityPointer> activities = new List<ActivityPointer>();
                    CalendarModel calendar = new CalendarModel();

                    // pobieramy id kontaktu
                    Guid contactId = sessionContainer.Contact[0].Id;

                    // pobieramy id wspolnoty
                    Guid accountId = sessionContainer.Contact[0].new_Wsplnota1.Id;

                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    activities = svcContext.ActivityPointerSet.Where(x => x.Id == eventId && (x.RegardingObjectId.Id == contactId || x.RegardingObjectId.Id == accountId)).ToList<ActivityPointer>();

                    foreach (var activity in activities)
                    {
                        calendar = new CalendarModel()
                        {
                            Datestart = Convert.ToDateTime(activity.ScheduledStart),
                            Dateend = Convert.ToDateTime(activity.ScheduledEnd),
                            Text = activity.Subject,
                            Id = 1,
                            Guid = activity.Id
                        };
                    }

                    return calendar;
                }
            }
            catch (Exception Ex)
            {
                throw new Exception(Ex.InnerException.Message);
            }
        }

        #endregion

        #region rejestracja danych w MD przy pierwszym logowaniu

        /// <summary>
        /// Rejestracja autoryzacji użytkownika w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="req">request</param>
        public void RegistrationAuthToMD(SessionContainer sessionContainer, HttpRequestBase req)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // system
                    int system = 100000001; // windows
                    if (req.UserAgent.ToLower().Contains("win") == true)
                    {
                        system = 100000001;
                    }
                    else if (req.UserAgent.ToLower().Contains("android") == true)
                    {
                        system = 100000000; // android
                    }
                    else
                    {
                        system = 100000002; // mac
                    }

                    // urządzenie
                    int platform = 100000002;
                    if (req.Browser.IsMobileDevice) platform = 100000000;

                    new_login Login = new new_login
                    {
                        new_name = "Logowanie",
                        new_Logowaniedo = new OptionSetValue(100000000),
                        new_Urzdzenie = new OptionSetValue(platform),
                        new_Miejscowo = new EntityReference("new_miejscowosc", sessionContainer.Contact[0].new_Miejscowosc.Id),
                        new_Panstwo = new EntityReference("new_panstwo", sessionContainer.Contact[0].new_Kraj.Id),
                        new_Systemoperacyjny = new OptionSetValue(system),
                        new_Kontakt = new EntityReference("contact", sessionContainer.Contact[0].Id), 

                        //new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id)
                        //OwnerId = new EntityReference("new_wlasciciel", sessionContainer.Contact[0].OwnerId.Id)
                    };

                    svcContext.AddObject(Login);
                    svcContext.SaveChanges();
                    
                    /// to retrive entity
                    /*  
                    RetrieveAllEntitiesRequest request = new RetrieveAllEntitiesRequest()
                    {
                        EntityFilters = EntityFilters.Entity,
                        RetrieveAsIfPublished = true
                    };

                    // Retrieve the MetaData.
                    RetrieveAllEntitiesResponse response = (RetrieveAllEntitiesResponse)svcContext.Execute(request);


                    // Create an instance of StreamWriter to write text to a file.
                    // The using statement also closes the StreamWriter.
                    // To view this file, right click the file and choose open with Excel. 
                    // Excel will figure out the schema and display the information in columns.

                    String filename = String.Concat("D:\\EntityInfo.xml");
                    using (StreamWriter sw = new StreamWriter(filename))
                    {
                        // Create Xml Writer.
                        XmlTextWriter metadataWriter = new XmlTextWriter(sw);

                        // Start Xml File.
                        metadataWriter.WriteStartDocument();

                        // Metadata Xml Node.
                        metadataWriter.WriteStartElement("Metadata");

                        foreach (EntityMetadata currentEntity in response.EntityMetadata)
                        {
                            //if (currentEntity.IsIntersect.Value == false)
                            if (true)
                            {
                                // Start Entity Node
                                metadataWriter.WriteStartElement("Entity");

                                // Write the Entity's Information.
                                metadataWriter.WriteElementString("EntitySchemaName", currentEntity.SchemaName);
                                metadataWriter.WriteElementString("OTC", currentEntity.ObjectTypeCode.ToString());
                                metadataWriter.WriteElementString("OwnershipType", currentEntity.OwnershipType.Value.ToString());
                                if (currentEntity.DisplayName.UserLocalizedLabel != null)
                                    metadataWriter.WriteElementString("DisplayName", currentEntity.DisplayName.UserLocalizedLabel.Label);
                                if (currentEntity.DisplayCollectionName.UserLocalizedLabel != null)
                                    metadataWriter.WriteElementString("DisplayCollectionName", currentEntity.DisplayCollectionName.UserLocalizedLabel.Label);
                                metadataWriter.WriteElementString("IntroducedVersion", currentEntity.IntroducedVersion.ToString());
                                metadataWriter.WriteElementString("AutoRouteToOwnerQueue", currentEntity.AutoRouteToOwnerQueue.ToString());
                                metadataWriter.WriteElementString("CanBeInManyToMany", currentEntity.CanBeInManyToMany.Value.ToString());
                                metadataWriter.WriteElementString("CanBePrimaryEntityInRelationship", currentEntity.CanBePrimaryEntityInRelationship.Value.ToString());
                                metadataWriter.WriteElementString("CanBeRelatedEntityInRelationship", currentEntity.CanBeRelatedEntityInRelationship.Value.ToString());
                                metadataWriter.WriteElementString("CanCreateAttributes", currentEntity.CanCreateAttributes.Value.ToString());
                                metadataWriter.WriteElementString("CanCreateCharts", currentEntity.CanCreateCharts.Value.ToString());
                                metadataWriter.WriteElementString("CanCreateForms", currentEntity.CanCreateForms.Value.ToString());
                                metadataWriter.WriteElementString("CanCreateViews", currentEntity.CanCreateViews.Value.ToString());
                                metadataWriter.WriteElementString("CanModifyAdditionalSettings", currentEntity.CanModifyAdditionalSettings.Value.ToString());
                                metadataWriter.WriteElementString("CanTriggerWorkflow", currentEntity.CanTriggerWorkflow.Value.ToString());

                                metadataWriter.WriteElementString("IsActivity", currentEntity.IsActivity.Value.ToString());
                                //metadataWriter.WriteElementString("ActivityTypeMask", currentEntity.ActivityTypeMask.ToString());

                                metadataWriter.WriteElementString("IsActivityParty", currentEntity.IsActivityParty.Value.ToString());

                                metadataWriter.WriteElementString("IsAuditEnabled", currentEntity.IsAuditEnabled.Value.ToString());
                                metadataWriter.WriteElementString("IsAvailableOffline", currentEntity.IsAvailableOffline.ToString());
                                metadataWriter.WriteElementString("IsChildEntity", currentEntity.IsChildEntity.ToString());
                                metadataWriter.WriteElementString("IsConnectionsEnabled", currentEntity.IsConnectionsEnabled.ManagedPropertyLogicalName.ToString());
                                metadataWriter.WriteElementString("IsCustomEntity", currentEntity.IsCustomEntity.Value.ToString());
                                metadataWriter.WriteElementString("IsCustomizable", currentEntity.IsCustomizable.Value.ToString());

                                metadataWriter.WriteElementString("IsDocumentManagementEnabled", currentEntity.IsDocumentManagementEnabled.Value.ToString());
                                metadataWriter.WriteElementString("IsDuplicateDetectionEnabled", currentEntity.IsDuplicateDetectionEnabled.Value.ToString());
                                if (currentEntity.IsEnabledForCharts != null)
                                    metadataWriter.WriteElementString("IsEnabledForCharts", currentEntity.IsEnabledForCharts.Value.ToString());
                                metadataWriter.WriteElementString("IsImportable", currentEntity.IsImportable.Value.ToString());
                                metadataWriter.WriteElementString("IsIntersect", currentEntity.IsIntersect.Value.ToString());

                                metadataWriter.WriteElementString("IsMailMergeEnabled", currentEntity.IsMailMergeEnabled.Value.ToString());
                                metadataWriter.WriteElementString("IsManaged", currentEntity.IsManaged.Value.ToString());
                                metadataWriter.WriteElementString("IsMappable", currentEntity.IsMappable.Value.ToString());

                                metadataWriter.WriteElementString("IsReadingPaneEnabled", currentEntity.IsReadingPaneEnabled.Value.ToString());
                                metadataWriter.WriteElementString("IsRenameable", currentEntity.IsRenameable.Value.ToString());
                                metadataWriter.WriteElementString("IsValidForAdvancedFind", currentEntity.IsValidForAdvancedFind.Value.ToString());
                                metadataWriter.WriteElementString("IsValidForQueue", currentEntity.IsValidForQueue.Value.ToString());
                                metadataWriter.WriteElementString("IsVisibleInMobile", currentEntity.IsVisibleInMobile.Value.ToString());

                                metadataWriter.WriteElementString("PrimaryIdAttribute", currentEntity.PrimaryIdAttribute);
                                metadataWriter.WriteElementString("PrimaryNameAttribute", currentEntity.PrimaryNameAttribute);
                                metadataWriter.WriteElementString("ReportViewName", currentEntity.ReportViewName);
                                metadataWriter.WriteElementString("RecurrenceBaseEntityLogicalName", currentEntity.RecurrenceBaseEntityLogicalName);
                                if (currentEntity.Description.UserLocalizedLabel != null)
                                    metadataWriter.WriteElementString("Description", currentEntity.Description.UserLocalizedLabel.Label);



                                // End Entity Node
                                metadataWriter.WriteEndElement();
                            }
                        }

                        // End Metadata Xml Node
                        metadataWriter.WriteEndElement();
                        metadataWriter.WriteEndDocument();

                        // Close xml writer.
                        metadataWriter.Close();
                    }
                    */

                }
            }
            catch (Exception ex)
            {

                throw;
            }
        }

        #endregion
    }
}