using NHibernate;
using System;
using System.Collections.Generic;
using System.Linq;
using Xrm;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.api.Repositories;
using RoyalApps.Areas.api.Consts;
using System.Globalization;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.CommunityModel;
using RoyalApps.Areas.api.Models.ResponseModel;
using Microsoft.Xrm.Sdk;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Repositories.CommunityRepository;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Model;
using Microsoft.Xrm.Tooling.Connector;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// Community repository
    /// </summary>
    public class CommunityApiRepository : BaseRepository, ICommunityApiRepository
    {
        private readonly ISession _session;

        /// <summary>
        /// Default constructor
        /// </summary>
        /// <param name="session"></param>
        public CommunityApiRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Check if user is community member
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public bool CheckIfCommunityMember(Guid userId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    // A resident is linked to a managed community through a
                    // CRM apartment (new_lokal), not necessarily through the
                    // Contact.ParentCustomerId account relationship.
                    var managedApartment = svcContext.new_lokalSet
                        .Where(l => l.new_Wsplnota != null
                            && ((l.new_Najemca1 != null && l.new_Najemca1.Id == userId)
                                || (l.new_wasciciel != null && l.new_wasciciel.Id == userId)
                                || (l.new_wlasciciel2 != null && l.new_wlasciciel2.Id == userId)
                                || (l.new_wasciciel3 != null && l.new_wasciciel3.Id == userId)))
                        .Select(l => l.Id)
                        .FirstOrDefault();

                    if (managedApartment != Guid.Empty)
                        return true;

                    // Keep the historical direct account/contact association
                    // for existing community-member records.
                    var communityId = (from account in svcContext.AccountSet
                                       join contact in svcContext.ContactSet on account.Id equals contact.ParentCustomerId.Id
                                       where contact.ContactId == userId
                                       select account.AccountId).FirstOrDefault();

                    return communityId != null;
                }
            }
        }

        /// <summary>
        /// Register report
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="report"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public OperationResult<string> RegisterFailureReport(Guid userId, RegisterReport report, CultureInfo culture)
        {
            string id = null;

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var userCommunityId = (from account in svcContext.AccountSet
                                           join contact in svcContext.ContactSet on account.Id equals contact.ParentCustomerId.Id
                                           where contact.ContactId == userId
                                           select account.AccountId).FirstOrDefault();

                    if (userCommunityId == null)
                    {
                        return new OperationResult<string>(false,
                            new ErrorMessage
                            {
                                Code = CommonConsts.E298,
                                Message = errorCodeResources.GetString($"E{CommonConsts.E298}", culture)
                            }, null);
                    } 

                    Incident incident = new Incident();
                    incident.Title = report.Title;
                    incident.Description = report.Description;
                    incident.PrimaryContactId = new CrmEntityReference { Id = userId };
                    incident.new_Kontakt = new CrmEntityReference { Id = userId };
                    incident.CustomerId = new CrmEntityReference { Id = userCommunityId.Value, LogicalName = "account" };
                    CrmEntityReference subject = new CrmEntityReference { Id = report.SubjectId, LogicalName = "subject" };
                    incident.SubjectId = subject;

                    svcContext.AddObject(incident);
                    svcContext.SaveChanges();
                    id = incident.Id.ToString();
                }
            }

            return new OperationResult<string>(true, null, id);
        }

        /// <summary>
        /// Get community announcements
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public List<CommunityAnnouncement> GetAnnouncements(Guid userId)
        {
            using (OrganizationService proxy = new OrganizationService(Connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Guid userCommunityId = svcContext.ContactSet.Where(x => x.ContactId == userId).Select(x => x.ParentCustomerId.Id).FirstOrDefault();

                var announcement = new List<CommunityAnnouncement>();
                var announcementsCrm = svcContext.new_ogoszeniaSet.Where(x => x.new_Klient.Id == userCommunityId)
                    .Select(x =>
                   new
                   {
                       x.new_name,
                       x.CreatedOn,
                       x.new_Obowiazujedo,
                       community = x.new_Klient ==null? null : x.new_Klient.Name,
                       x.new_Treogloszenia2
                   }).ToList().OrderByDescending(x => x.CreatedOn);

                int i = 0;
                foreach (var item in announcementsCrm)
                {
                    i += 1;
                    announcement.Add(
                            new CommunityAnnouncement
                            {
                                Number = i,
                                Name = item.new_name,
                                CreateDate = item.CreatedOn,
                                ValidUntil =  item.new_Obowiazujedo,
                                Community = item.community,
                                MessageBody = item.new_Treogloszenia2
                            }
                        );
                }

                return announcement;
            }
        }

        /// <summary>
        /// Get user failure reports 
        /// </summary>
        /// <returns></returns>
        public List<FailureReports> GetFailureReports(Guid userId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var failureReports = new List<FailureReports>();
                    var failureList = svcContext.IncidentSet.Where(x => x.new_Kontakt.Id == userId).OrderByDescending(x => x.CreatedOn).ToList<Incident>();

                    foreach (var item in failureList)
                    {
                        failureReports.Add(
                            new FailureReports
                            {
                                Id = item.Id,
                                CreateDate = item.CreatedOn,
                                Title = item.Title,
                                StatusCode = item.FormattedValues["statuscode"].ToString(),
                                Priority = item.PriorityCode != null ? item.FormattedValues["prioritycode"] : null,
                                Description = item.Description,
                                Ticket = item.TicketNumber
                            });
                    }

                    return failureReports;
                }
            }
        }

        /// <summary>
        /// Get community contact details
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public CommunityModel GetContactDetails(Guid userId)
        {
            CommunityModel community = null;

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var crmCommunity = (from account in svcContext.AccountSet
                                        join contact in svcContext.ContactSet on account.Id equals contact.ParentCustomerId.Id
                                        where contact.ContactId == userId
                                        select
                                        new
                                        {
                                            AccountId = account.Id,
                                            Name = account.Name,
                                            Address = account.Address1_Line1,
                                            Nr = account.new_Numerbudynku != null ? account.new_Numerbudynku.Name : null,
                                            City = account.Address1_City,
                                            PostalCode = account.new_Kodpocztowy != null ? account.new_Kodpocztowy.Name : null,
                                            PostalCodeId = account.new_Kodpocztowy.Id,
                                            Region = account.Address1_StateOrProvince,
                                            Country = account.Address1_Country,
                                            CountryId = account.Address1_AddressId,
                                            Phone = account.new_Telefonkomrkowy,
                                            Email = account.EMailAddress1,
                                            Contact = account.PrimaryContactId != null ? account.PrimaryContactId.Name : null,
                                            Skype = account.new_NumerSkype}).FirstOrDefault();

                    if (crmCommunity != null)
                    {
                        var accountant = svcContext.new_ksiegowySet
                            .Where(x => x.new_Wspolnota1.Id == crmCommunity.AccountId
                            || x.new_Wspolnota2.Id == crmCommunity.AccountId
                            || x.new_Wspolnota3.Id == crmCommunity.AccountId
                            || x.new_Wspolnota4.Id == crmCommunity.AccountId
                            || x.new_Wspolnota5.Id == crmCommunity.AccountId).
                            Select(x => new { x.new_Imie, x.new_name, x.new_telefonkomorkowy}).
                            FirstOrDefault();

                        community = new CommunityModel
                        {
                            name = crmCommunity.Name,
                            address = crmCommunity.Address,
                            nr = crmCommunity.Address,
                            city = crmCommunity.City,
                            postalCode = crmCommunity.PostalCode,
                            postalCodeId = crmCommunity.PostalCodeId.ToString(),
                            region = crmCommunity.Region,
                            country = crmCommunity.Country,
                            countryid = crmCommunity.CountryId.ToString(),
                            phone = crmCommunity.Phone,
                            email = crmCommunity.Email,
                            contact = crmCommunity.Contact,
                            skype = crmCommunity.Skype,
                            accountant = accountant == null? null : $"{accountant?.new_Imie} {accountant?.new_name}",
                            phoneNr = accountant?.new_telefonkomorkowy
                        };
                    }
                }
            }

            return community;
        }

        /// <summary>
        /// Get community board members
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public List<BoardMember> GetCommunityBoardMembersOld(Guid userId)
        {
            List<BoardMember> memberList = new List<BoardMember>();

            CrmServiceClient connection = Connection; 
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                   var community = (from account in svcContext.AccountSet
                                        join contact in svcContext.ContactSet on account.Id equals contact.ParentCustomerId.Id
                                        where contact.ContactId == userId
                                        select new {
                                            account.Id,
                                            showSurname = account.new_Udostpninazwiska.HasValue? account.new_Udostpninazwiska.Value : false,
                                            showEmail = account.new_UdostpniEmail.HasValue? account.new_UdostpniEmail.Value : false,
                                            showPhone = account.new_Udostpnitelefon.HasValue? account.new_Udostpnitelefon.Value : false
                                        }).FirstOrDefault();

                    if (community != null)
                    {
                        var crmMembers = svcContext.ContactSet
                            .Where(x => x.StatusCode.Equals("1") && x.new_Wsplnota1.Id == community.Id)
                            .Select(x => new { x.FirstName, x.LastName, x.EMailAddress1, x.MobilePhone }).
                            ToList().OrderBy(x => x.FirstName);


                        memberList = crmMembers.Select(x => new BoardMember()
                        {
                            FullName = $"{x.FirstName}{(community.showSurname && x.LastName != null ? " " + x.LastName : string.Empty)}",
                            Phone = community.showPhone ? x.MobilePhone : null,
                            Email = community.showEmail ? x.EMailAddress1 : null
                        }).ToList();
                    }
                }
            }

            return memberList;
        }

        /// <summary>
        /// Get community board members
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public List<BoardMember> GetCommunityBoardMembers(Guid userId)
        {
            List<BoardMember> memberList = new List<BoardMember>();

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var community = (from account in svcContext.AccountSet
                                     join contact in svcContext.ContactSet on account.Id equals contact.ParentCustomerId.Id
                                     where contact.ContactId == userId
                                     select new
                                     {
                                         account.Id,
                                         showSurname = account.new_Udostpninazwiska.HasValue ? account.new_Udostpninazwiska.Value : false,
                                         showEmail = account.new_UdostpniEmail.HasValue ? account.new_UdostpniEmail.Value : false,
                                         showPhone = account.new_Udostpnitelefon.HasValue ? account.new_Udostpnitelefon.Value : false,
                                         account.new_Iczlonekzarzadu,
                                         account.new_IIczonekzarzdu,
                                         account.new_IIIczonekzarzdu,
                                         account.new_IVczonekzarzdu,
                                         account.new_Vczonekzarzdu,
                                         account.new_VIczonekzarzdu,
                                         account.new_VIIczonekzarzdu,
                                         account.new_VIIIczonekzarzdu,
                                         account.new_IXczonekzarzdu
                                     }).FirstOrDefault();

                    if (community != null)
                    {
                        Guid defaultGuid = new Guid();
                        List<Guid> guidMembersOfABoard = new List<Guid>();
                        for (int i = 0; i < 9; i++)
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



                        memberList = membersOfABoard.Select(x => new BoardMember()
                        {
                            FullName = $"{x.FirstName}{(community.showSurname && x.LastName != null ? " " + x.LastName : string.Empty)}",
                            Phone = community.showPhone ? x.MobilePhone : null,
                            Email = community.showEmail ? x.EMailAddress1 : null
                        }).ToList();
                    }
                }
            }

            return memberList;
        }
        /// <summary>
        /// Dane wspólnoty
        /// </summary>
        /// <param name="communityId">ID wspólnoty</param>
        /// <param name="chosenCommunityId">ID wybranej wspólnoty</param>
        /// <param name="IsUserAdmin">Czy jest administratorem</param>
        /// <returns>Account</returns>
        public Account GetCommunity(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Account community = new Account();

                    if (IsUserAdmin == true)
                    {
                        community = svcContext.AccountSet.Where(x => x.AccountId == chosenCommunityId).FirstOrDefault();
                    }
                    else
                    {
                        community = svcContext.AccountSet.Where(x => x.AccountId == communityId).FirstOrDefault<Account>();
                    }

                    return community;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Dane księgowego
        /// </summary>
        /// <param name="communityId">ID wspólnoty</param>
        /// <param name="chosenCommunityId">ID wybranej wspólnoty</param>
        /// <param name="IsUserAdmin">Czy jest administratorem</param>
        /// <returns>new_ksiegowy</returns>
        public new_ksiegowy GetAccountant(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    new_ksiegowy accountant = new new_ksiegowy();

                    if (IsUserAdmin == true)
                    {
                        accountant = svcContext.new_ksiegowySet.Where(x => x.new_Wspolnota1.Id == chosenCommunityId || x.new_Wspolnota2.Id == chosenCommunityId || x.new_Wspolnota3.Id == chosenCommunityId || x.new_Wspolnota4.Id == chosenCommunityId || x.new_Wspolnota5.Id == chosenCommunityId).ToList<new_ksiegowy>().FirstOrDefault();
                    }
                    else
                    {
                        accountant = svcContext.new_ksiegowySet.Where(x => x.new_Wspolnota1.Id == communityId || x.new_Wspolnota2.Id == communityId || x.new_Wspolnota3.Id == communityId || x.new_Wspolnota4.Id == communityId || x.new_Wspolnota5.Id == communityId).ToList<new_ksiegowy>().FirstOrDefault();
                    }

                    return accountant;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Członkowie wspólnoty
        /// </summary>
        /// <param name="communityId">ID wspólnoty</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> GetCommunityMembers(Guid communityId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    IList<Contact>  contactList = svcContext.ContactSet.Where(x => x.StatusCode.Equals("1") && x.new_Wsplnota1.Id == communityId).OrderBy(x => x.FirstName).ToList<Contact>();

                    return contactList;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Zarząd
        /// </summary>
        /// <param name="communityId">ID wspólnoty</param>
        /// <param name="chosenCommunityId">ID wybranej wspólnoty</param>
        /// <param name="IsUserAdmin">Czy jest administratorem</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> GetCommunityManagement(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Account community = new Account();

                    if (IsUserAdmin == true)
                    {
                        community = svcContext.AccountSet.Where(x => x.AccountId == chosenCommunityId).FirstOrDefault();
                    }
                    else
                    {
                        community = svcContext.AccountSet.Where(x => x.AccountId == communityId).FirstOrDefault<Account>();
                    }

                    // + generowanie zarządu
                    Guid randomGuid = new Guid();
                    List<Guid> membersOfBoardList = new List<Guid>();
                    
                    // maksymalnie może być 9 członków zarządu według MD
                    for (int i = 0; i < 9; i++)
                    {
                        membersOfBoardList.Add(randomGuid);
                    }

                    if (community.new_Iczlonekzarzadu != null) { membersOfBoardList[0] = community.new_Iczlonekzarzadu.Id; }
                    if (community.new_IIczonekzarzdu != null) { membersOfBoardList[1] = community.new_IIczonekzarzdu.Id; }
                    if (community.new_IIIczonekzarzdu != null) { membersOfBoardList[2] = community.new_IIIczonekzarzdu.Id; }
                    if (community.new_IVczonekzarzdu != null) { membersOfBoardList[3] = community.new_IVczonekzarzdu.Id; }
                    if (community.new_Vczonekzarzdu != null) { membersOfBoardList[4] = community.new_Vczonekzarzdu.Id; }
                    if (community.new_VIczonekzarzdu != null) { membersOfBoardList[5] = community.new_VIczonekzarzdu.Id; }
                    if (community.new_VIIczonekzarzdu != null) { membersOfBoardList[6] = community.new_VIIczonekzarzdu.Id; }
                    if (community.new_VIIIczonekzarzdu != null) { membersOfBoardList[7] = community.new_VIIIczonekzarzdu.Id; }
                    if (community.new_IXczonekzarzdu != null) { membersOfBoardList[8] = community.new_IXczonekzarzdu.Id; }
                    
                    // pobranie zarządu
                    var membersOfABoard = svcContext.ContactSet.Where(x => x.Id == membersOfBoardList[0] || x.Id == membersOfBoardList[1] || x.Id == membersOfBoardList[2] || x.Id == membersOfBoardList[3] || x.Id == membersOfBoardList[4] || x.Id == membersOfBoardList[5] || x.Id == membersOfBoardList[6] || x.Id == membersOfBoardList[7] || x.Id == membersOfBoardList[8]).ToList<Contact>();

                    return membersOfABoard;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }
        public ResponseModel AddAdvance(AddAdvanceRequest request)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    new_lokal apartment = svcContext.new_lokalSet
                        .SingleOrDefault(ap => ap.Id == new Guid(request.ApartmentId));

                    if (apartment == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E552, null, null);

                    Account account = svcContext.AccountSet
                        .SingleOrDefault(acc => acc.Id == apartment.new_Wsplnota.Id);

                    if (account == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E524, null, null);

                    new_czynsz newAdvance = new new_czynsz
                    {
                        new_Wystawcadokumentu = new EntityReference(account.LogicalName, account.Id),
                        new_Lokal1 = new EntityReference(apartment.LogicalName, apartment.Id),
                        new_Najemca = apartment.new_Najemca1,
                        new_Sumalaczna = request.Amount,
                        new_kontaktczynszId = apartment.new_wasciciel,
                        new_Wasciciellokalu = apartment.new_wlasciciel2
                    };

                    svcContext.AddObject(newAdvance);

                    Annotation note = new Annotation()
                    {
                        NoteText = request.Note,
                        new_czynsz_Annotations = newAdvance
                    };

                    svcContext.AddObject(note);

                    svcContext.SaveChanges();

                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, null);
                }
            }
        }

    }
}