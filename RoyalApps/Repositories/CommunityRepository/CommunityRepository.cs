using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;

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
    using Microsoft.Xrm.Sdk;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class CommunityRepository : BaseRepository, ICommunityRepostiory
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Inicjalizacja repozytorium
        public CommunityRepository(ISession session)
        {
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region Community

        /// <summary>
        /// Pobieramy listę wszystkich wspólnot
        /// </summary>
        /// <param name="sessionContainer">sessja</param>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <returns>Lista obiektów Account</returns>
        public IList<Account> GetCommunity(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            IList<Account> accountList = new List<Account>();

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                accountList = svcContext.AccountSet.ToList();
            }

            return accountList;
        }

        /// <summary>
        /// Pobieranie danych o wspólnotach do których należy zalogowany użytkownik
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów Account</returns>
        public IList<Account> CommunityHousing(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);

                IList<Account> list = new List<Account>();

                if (sessionContainer.IsUserAdmin == true)
                {
                    list = svcContext.AccountSet.Where(x => x.AccountId == sessionContainer.ChosenCommunity.AccountId).ToList();
                }
                else
                {
                    list = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).ToList<Account>();
                }
                
                return list;
            }
        }

        /// <summary>
        /// Pobranie wszystkich członków wspólnot
        /// </summary>
        /// <param name="communityId">id wspólnoty</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> CommunityContacts(Guid communityId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var list = svcContext.ContactSet.Where(x => x.StatusCode.Equals("1") && x.new_Wsplnota1.Id == communityId).OrderBy(x => x.FirstName).ToList<Contact>();

                if (1 != 1)//lol - mikołaj
                {
                    // dodanie od nowa wszystkich nowych użytkowników do tabeli AspNetUsers i w relacji
                    foreach (Contact contact in list)
                    {
                        if(contact.new_PESEL != null)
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
                            }
                        }
                    }
                }
                return list;
            }
        }

        /// <summary>
        /// Dodanie wspólnoty do Microsoft Dynamics
        /// </summary>
        /// <param name="account">klient</param>
        /// <returns>bool</returns>
        public bool AddNewCommunity(Account account)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    proxy.Create(account);
                }

                return true;
            }
            catch (Exception Ex)
            {
                return false;
            }
        }

        #endregion 

        #region Account 

        /// <summary>
        /// Pobranie danych o księgowych wspólnot dla zalogowanego użytkownika
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>new_ksiegowy</returns>
        public new_ksiegowy Aaccountant(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);

                new_ksiegowy accountant = new new_ksiegowy();

                if (sessionContainer.IsUserAdmin == true)
                {
                    Guid? chosenCommunityId = sessionContainer.ChosenCommunity.AccountId;
                    accountant = svcContext.new_ksiegowySet.Where(x => x.new_Wspolnota1.Id == chosenCommunityId || x.new_Wspolnota2.Id == chosenCommunityId || x.new_Wspolnota3.Id == chosenCommunityId || x.new_Wspolnota4.Id == chosenCommunityId || x.new_Wspolnota5.Id == chosenCommunityId).ToList<new_ksiegowy>().FirstOrDefault();
                }
                else
                {
                    accountant = svcContext.new_ksiegowySet.Where(x => x.new_Wspolnota1.Id == userCommunityIdCrm || x.new_Wspolnota2.Id == userCommunityIdCrm || x.new_Wspolnota3.Id == userCommunityIdCrm || x.new_Wspolnota4.Id == userCommunityIdCrm || x.new_Wspolnota5.Id == userCommunityIdCrm).ToList<new_ksiegowy>().FirstOrDefault();
                }

                return accountant;
            }
        }

        /// <summary>
        /// Stworzenie listy członków zarządu
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> MembersOfABoard(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);

                Account community = new Account();

                if (sessionContainer.IsUserAdmin == true)
                {
                    community = svcContext.AccountSet.Where(x => x.AccountId == sessionContainer.ChosenCommunity.AccountId).FirstOrDefault();
                }
                else
                {
                    community = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).FirstOrDefault();
                }
                
                //var community = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).FirstOrDefault();
                // Dodanie niezbędnych ifów, aby nie wysypywało się zapytanie poniźej
                Guid defaultGuid = new Guid();
                List<Guid> guidMembersOfABoard = new List<Guid>();
                for(int i = 0; i < 9; i++)
                {
                    guidMembersOfABoard.Add(defaultGuid);
                }
                if (community.new_Iczlonekzarzadu != null) { guidMembersOfABoard[0] = community.new_Iczlonekzarzadu.Id; }
                if (community.new_IIczonekzarzdu != null) { guidMembersOfABoard[1] = community.new_IIczonekzarzdu.Id; }
                if (community.new_IIIczonekzarzdu != null) { guidMembersOfABoard[2] = community.new_IIIczonekzarzdu.Id; }
                if (community.new_IVczonekzarzdu != null) { guidMembersOfABoard[3] = community.new_IVczonekzarzdu.Id; }
                if (community.new_Vczonekzarzdu != null) { guidMembersOfABoard[4] = community.new_Vczonekzarzdu.Id; }
                if (community.new_VIczonekzarzdu != null) { guidMembersOfABoard[5] = community.new_VIczonekzarzdu.Id; }
                if (community.new_VIIczonekzarzdu != null) { guidMembersOfABoard[6] = community.new_VIIczonekzarzdu.Id; }
                if (community.new_VIIIczonekzarzdu != null) { guidMembersOfABoard[7] = community.new_VIIIczonekzarzdu.Id; }
                if (community.new_IXczonekzarzdu != null) { guidMembersOfABoard[8] = community.new_IXczonekzarzdu.Id; }
                var membersOfABoard = svcContext.ContactSet.Where(x => x.Id == guidMembersOfABoard[0] || x.Id == guidMembersOfABoard[1] || x.Id == guidMembersOfABoard[2] || x.Id == guidMembersOfABoard[3] || x.Id == guidMembersOfABoard[4] || x.Id == guidMembersOfABoard[5] || x.Id == guidMembersOfABoard[6] || x.Id == guidMembersOfABoard[7] || x.Id == guidMembersOfABoard[8]).ToList<Contact>();

                return membersOfABoard;
            }
        }

        /// <summary>
        /// Zapis wartości udostępnienia pól dla zarządu
        /// </summary>
        /// <param name="checkbox">tablica checkboxow</param>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>bool</returns>
        public bool AccountShareUpdate(int[] checkbox, SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    IOrganizationService _proxy = (IOrganizationService)proxy;

                    // przgotowanie pól do edycji
                    ColumnSet cols = new ColumnSet(
                            new String[] { "new_udostpninazwiska", "new_udostpnitelefon", "new_udostpniemail", });
                    
                    // edycja pól na kliencie
                    Account account = (Account)proxy.Retrieve("account", sessionContainer.ChosenCommunity.Id, cols);
                    account.new_Udostpninazwiska = (checkbox[0] == 1) ? true : false;
                    account.new_Udostpnitelefon = (checkbox[1] == 1) ? true : false;
                    account.new_UdostpniEmail = (checkbox[2] == 1) ? true : false;

                    _proxy.Update(account);

                    return  true;
                }
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>
        /// Dodanie potencjalnego klienta do tabeli Lead
        /// </summary>
        /// <param name="lead">obiekt potencjalny klient</param>
        /// <returns>bool</returns>
        public bool AddNewLead(Lead lead)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    using(var tran = _session.BeginTransaction())
                    {
                        proxy.Create(lead);
                    }
                }

                return true;
            }
            catch (Exception Ex)
            {
                throw;
            }
        }

        #endregion
    }
}