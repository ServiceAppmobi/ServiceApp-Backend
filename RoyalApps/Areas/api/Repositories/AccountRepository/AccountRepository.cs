using System;
using RoyalApps.Areas.api.Models.AccountModel;
using Xrm;
using Microsoft.Xrm.Client.Services;
using System.Linq;
using RoyalApps.Areas.API.Models;
using System.Globalization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using RoyalApps.Areas.api.Consts;
using iZarzadca.Libs.Extensions;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Models.CreditCardModel;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using System.Collections.Generic;
using System.Net.Mail;
using System.Net.Mime;
using NHibernate;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Repositories.CommunityRepository;
using RoyalApps.Model;
using Stripe;
using Account = Xrm.Account;
using AccountType = RoyalApps.Areas.api.Models.AccountModel.AccountType;
using RoyalApps.Areas.api.Repositories.PaymentRepository;
using RoyalApps.Areas.api.Models.Consts;
using Microsoft.Xrm.Tooling.Connector;
using RoyalApps.Areas.API.Repostories;
using System.Security.Principal;
using RoyalApps.Areas.api.Models.CalendarModel;
using System.Data.Entity;
using System.Configuration;

namespace RoyalApps.Areas.api.Repositories.INotificationsRepository
{
    /// <summary>
    /// AccountRepository
    /// </summary>
    public class AccountRepository : BaseRepository, IAccountRepository
    {
        private readonly ISession _session;
        private readonly IPaymentRepository _paymentRepository;
        private readonly IFinanceApiRepository _financeApiRepository;
        private readonly IHomeApiRepository _homeApiRepository;

        public AccountRepository(ISession session,
            IPaymentRepository paymentRepository,
            IFinanceApiRepository financeApiRepository,
            IHomeApiRepository homeApiRepository)
        {
            _session = session;
            _paymentRepository = paymentRepository;
            _financeApiRepository = financeApiRepository;
            _homeApiRepository = homeApiRepository;
        }

        /// <summary>
        /// Get user details
        /// </summary>
        /// <param name="id"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public UserProfileExtend GetUserData(Guid id, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);                
                var contact = (from crmContact in svcContext.ContactSet
                               join card in svcContext.po_creditcardSet on
                                    crmContact.Id equals card.po_ContactId.Id into usercards
                               from  usercard in usercards.DefaultIfEmpty()
                               where crmContact.ContactId.Value == id
                               select new
                                    {
                                        id,
                                        crmContact.FirstName,
                                        crmContact.LastName,
                                        crmContact.new_Budynek,
                                        crmContact.new_Miejscowosc,
                                        crmContact.new_Kraj,
                                        crmContact.new_Kodpocztowy,
                                        crmContact.new_Ulica,
                                        crmContact.EMailAddress1,
                                        crmContact.MobilePhone,
                                        crmContact.new_Stanowisko,
                                        crmContact.new_latGeo,
                                        crmContact.new_lngGeo,
                                        crmContact.new_orderAcceptingFee,
                                        crmContact.priceList,
                                        crmContact.new_ConvertBalance,
                                        crmContact.EntityImage, ///add Image 
                                   CreditCard = usercard == null || usercard.po_ContactId == null ? null : new CreditCard
                                   {
                                       ExpMonth = usercard.po_ExpMonth == null ? 0 : usercard.po_ExpMonth.Value,
                                       ExpYear = usercard.po_ExpYear == null ? 0 : usercard.po_ExpYear.Value,
                                       Number = usercard.po_Number,
                                       Type = usercard.po_Type == null ? 0 : usercard.po_Type.Value
                                   }
                               }).FirstOrDefault();
                Contact ct = svcContext.ContactSet
                    .SingleOrDefault(c => c.Id == contact.id);
                svcContext.LoadProperty(ct, nameof(contact.EntityImage));
                var profile = new UserProfileExtend()
                {
                    UserId = id.ToString(),
                    Name = contact.FirstName,
                    LastName = contact.LastName,
                    Number = contact.new_Budynek,
                    City = contact.new_Miejscowosc?.Name,
                    CityId = contact.new_Miejscowosc?.Id.ToString(),
                    Country = contact.new_Kraj?.Name,
                    CountryId = contact.new_Kraj?.Id.ToString(),
                    PostalCode = contact.new_Kodpocztowy?.Name,
                    PostalCodeId = contact.new_Kodpocztowy?.Id.ToString(),
                    Street = contact.new_Ulica?.Name,
                    StreetId = contact.new_Ulica?.Id.ToString(),
                    Email = contact.EMailAddress1,
                    Phone = contact.MobilePhone,
                    AccountType = contact.new_Stanowisko?.Value.ToString(),
                    Lat = contact.new_latGeo.GetDouble(),
                    Lng = contact.new_lngGeo.GetDouble(),
                    Image = (contact.EntityImage != null)           ///covert and set image
                        ? Convert.ToBase64String(contact.EntityImage, 0, contact.EntityImage.Length)
                        :null,
                    OrderAcceptingFee = contact.new_orderAcceptingFee,
                    PriceList = contact.priceList?.Name,
                    ConvertBalance = contact.new_ConvertBalance,
                    CreditCard = contact.CreditCard == null? null : new CreditCardHeader
                    {
                        Number = contact.CreditCard.Number.Length < 4? null : contact.CreditCard.Number.Substring(contact.CreditCard.Number.Length - 4),
                        ExpirationDate = string.Format("{0:00}-20{1}", contact.CreditCard.ExpMonth, contact.CreditCard.ExpYear),
                        CardType = contact.CreditCard.Type.ToString()
                    }
                };

                // AI Receptionist is shown only when the user's country has
                // new_aireceptionist = Yes on the Dynamics Country (new_panstwo) entity.
                profile.AiReceptionist = false;
                if (contact.new_Kraj != null)
                {
                    try
                    {
                        var countryEntity = proxy.Retrieve(
                            "new_panstwo",
                            contact.new_Kraj.Id,
                            new ColumnSet("new_aireceptionist"));
                        profile.AiReceptionist = countryEntity.GetAttributeValue<bool?>("new_aireceptionist") == true;
                    }
                    catch
                    {
                        // Field not created in Dynamics yet -> feature stays hidden.
                        profile.AiReceptionist = false;
                    }
                }

                if (profile?.AccountType != null)
                {
                    profile.AccountName = resourceManager.GetString($"AccountTypeName{profile.AccountType}", culture);
                }

                var account = svcContext.AccountSet.Where(x => x.PrimaryContactId.Id == id).FirstOrDefault();

                var providedServices = (from company in svcContext.AccountSet
                                        join providedService in svcContext.new_swiadczona_usugaSet
                                            on company.Id equals providedService.new_Klient.Id
                                        join subject in svcContext.SubjectSet
                                            on providedService.new_swiadczona_usluga.Id equals subject.Id
                                        where company.PrimaryContactId.Id == id
                                        select new
                                        {
                                            subjectId = subject.SubjectId,
                                            name = subject.Title
                                        }).ToList();
                    
                if (account != null)
                {
                    profile.CompanyName = account.Name;
                    profile.NIP = account.new_NIP;
                    profile.CompanyDescription = account.Description;
                    profile.CompanyBusinessAreaId = account.new_Obszardzialalnosci?.Value.ToString();

                    if (providedServices.Any())
                    {
                        profile.ProvidedServices = providedServices
                            .Select(x => new ServiceIdModel { serviceId = x.subjectId.Value, name = x.name }).ToList();

                        OptionSetValue language = GetLanguageOption(culture);
                        var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();
                        foreach (var item in profile.ProvidedServices)
                        {
                            string translation = null;
                            translation = translations.Where(x => x.Id == item.serviceId).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                            item.name = translation == null ? item.name : translation;
                        }
                    }
                }

                if (profile?.CompanyBusinessAreaId != null)
                {
                    profile.CompanyBusinessArea = resourceManager.GetString($"CompanyBusinessArea{profile.CompanyBusinessAreaId}", culture);
                }

                profile.Apartments = GetApartmentsInfo(id, svcContext);

                return profile;
            }
        }

        public HomeScreenModel GetHomeScreenData(Guid userId, Guid apartmentId, CultureInfo culture)
        {
            var result = new HomeScreenModel();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var apartment = svcContext.new_lokalSet
                        .SingleOrDefault(a => a.Id == apartmentId);

                    if (apartment != null)
                    {
                        svcContext.LoadProperty(apartment, nameof(apartment.new_new_adres_new_lokal_Ulica));
                        svcContext.LoadProperty(apartment, nameof(apartment.new_new_kodpocztowy_new_lokal_Kodpocztowy));
                        svcContext.LoadProperty(apartment, nameof(apartment.new_new_panstwo_new_lokal_Pastwo));

                        result.ApartmentName = apartment.new_name;

                        var street = apartment.new_new_adres_new_lokal_Ulica?.new_name;
                        var postCode = apartment.new_new_kodpocztowy_new_lokal_Kodpocztowy?.new_name;
                        var country = apartment.new_Pastwo?.Name;
                        result.ApartmentAddress = $"{postCode}, {country}, {street}";

                        // Currency of the country this apartment is in
                        // (new_lokal.new_Pastwo -> new_panstwo), e.g.
                        // Ireland EUR / Brazil BRL; AppSettings only
                        // when the country is unknown/unmapped.
                        var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                        try
                        {
                            string countryCode, countryCurrency, currencySymbol;
                            string countryValue = country;
                            if (apartment.new_Pastwo != null)
                            {
                                Guid countryId = apartment.new_Pastwo.Id;
                                var countryEntity = svcContext.new_panstwoSet
                                    .FirstOrDefault(x => x.Id == countryId);
                                if (countryEntity != null
                                    && !string.IsNullOrWhiteSpace(countryEntity.new_KodPanstwa))
                                    countryValue = countryEntity.new_KodPanstwa;
                            }
                            if (CountryCurrency.TryResolve(countryValue,
                                    out countryCode, out countryCurrency, out currencySymbol)
                                || CountryCurrency.TryResolve(country,
                                    out countryCode, out countryCurrency, out currencySymbol))
                                currency = countryCurrency;
                        }
                        catch (Exception)
                        {
                            // Keep the configured fallback currency.
                        }
                        result.PropertyBalance = apartment.new_Saldo != null ? $"{0 - apartment.new_Saldo.Value:N2} {currency}" : $"0 {currency}";
                        result.MonthlyRent = apartment.new_Sumalaczna != null ? $"{apartment.new_Sumalaczna:N2} {currency}" : $"0 {currency}";

                        int payTime = 0;
                        if (apartment.new_Terminplatnosci != null)
                        {
                            switch (apartment.new_Terminplatnosci.Value)
                            {
                                case 100000000:
                                    payTime = 2; break;
                                case 100000001:
                                    payTime = 5; break;
                                case 100000002:
                                    payTime = 7; break;
                                case 100000003:
                                    payTime = 10; break;
                                case 100000004:
                                    payTime = 14; break;
                                case 100000005:
                                    payTime = 21; break;
                                case 100000006:
                                    payTime = 25; break;
                                case 100000007:
                                    payTime = 30; break;
                            }
                        }
                        var currentDate = DateTime.Now;
                        var dueDate = payTime == 30 ?
                            new DateTime(currentDate.Year, currentDate.Month, 1).AddMonths(1) :
                            new DateTime(currentDate.Year, currentDate.Month, 1).AddDays(payTime);
                        if (dueDate < currentDate)
                            dueDate = dueDate.AddMonths(1);
                        result.PaymentDueDate = dueDate.ToString();

                        result.Payments = svcContext.new_wplatyzaliczkiczynszowejSet
                            .Where(p => p.new_Kontakt != null && p.new_Kontakt.Id == userId
                                       && p.new_Lokal != null && p.new_Lokal.Id == apartmentId)
                            .OrderByDescending(p => p.CreatedOn)
                            .Select(p=> new Payment { Date = p.CreatedOn.Value.Date.ToString(), Amount = $"{p.new_Kwotawplaty:N2} {currency}" })
                            .ToList();

                        result.BoardMembers = BoardMembersInApartment(apartmentId, svcContext);

                        var appointment = svcContext.AppointmentSet
                                        .Where(a => a.ScheduledStart.Value > currentDate
                                                && a.RegardingObjectId.Id == apartment.new_Wsplnota.Id
                                                && a.new_EventTypes.Value == (int)AppointmentType.ManagingTenants)
                                        .ToList()
                                        .Where(a => a.RequiredAttendees.Any(c => c.PartyId.Id == userId))
                                        .OrderBy(a=>a.ScheduledStart.Value)
                                        .FirstOrDefault();
                        if (appointment != null)
                            result.MeetingDate = appointment.ScheduledStart.Value.ToString();
                    }
                }
            }
            return result;
        }



        private List<BoardMemberContact> BoardMembersInApartment(Guid apartmentId, XrmServiceContext svcContext)
        {
            var boardMembers = new List<BoardMemberContact>();
            if (apartmentId == null) return boardMembers;

            var accountId = svcContext.new_lokalSet.FirstOrDefault(l => l.Id == apartmentId)?.new_Wsplnota.Id;
            if (accountId == null) return boardMembers;

            var account = svcContext.AccountSet.FirstOrDefault(a => a.Id == accountId);
            if (account == null) return boardMembers;

            if (account.new_Iczlonekzarzadu != null) boardMembers.Add(GetBoardMember(account.new_Iczlonekzarzadu.Id, svcContext));
            if (account.new_IIczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_IIczonekzarzdu.Id, svcContext));
            if (account.new_IIIczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_IIIczonekzarzdu.Id, svcContext));
            if (account.new_IVczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_IVczonekzarzdu.Id, svcContext));
            if (account.new_Vczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_Vczonekzarzdu.Id, svcContext));
            if (account.new_VIczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_VIczonekzarzdu.Id, svcContext));
            if (account.new_VIIczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_VIIczonekzarzdu.Id, svcContext));
            if (account.new_VIIIczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_VIIIczonekzarzdu.Id, svcContext));
            if (account.new_IXczonekzarzdu != null) boardMembers.Add(GetBoardMember(account.new_IXczonekzarzdu.Id, svcContext));

            return boardMembers;
        }

        private BoardMemberContact GetBoardMember(Guid boardMemberId, XrmServiceContext svcContext)
        {
            return svcContext.ContactSet.Where(c => c.Id == boardMemberId)
                .Select(c => new BoardMemberContact { Name = $"{c.FirstName} {c.LastName}", Email = c.EMailAddress1, PhoneNumber = c.MobilePhone })
                .FirstOrDefault();
        }

        public object GetHomeScreenData2(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var finances = _financeApiRepository.Finances(userId, svcContext);
                    var balance = finances.BalanceAmount;
                    var instalment = finances.AdvancePayments.FirstOrDefault();
                    var currency = !string.IsNullOrWhiteSpace(finances.Currency)
                        ? finances.Currency
                        : System.Configuration.ConfigurationManager.AppSettings["Currency"];
                    var rentBalance = new RentBalance()
                    {
                        Balance = string.Format("{0:N2} {1}", balance, currency),
                        BalanceAmount = balance,
                        Currency = currency,
                        Country = finances.Country,
                        CountryCode = finances.CountryCode,
                        CurrencySymbol = finances.CurrencySymbol,
                        LastRent = instalment != null ?
                        new RentHeader
                        {
                            CreateDate = instalment.CreatedOn,
                            Amount = string.Format("{0:N2} {1}", instalment.new_Kwotarachunku, currency),
                            PaymentDate = instalment.new_Datauregulowanianaleznosci
                        } : null
                    };
                    var paidRents = finances.Payments;
                    List<RentPaidModel> rentList = new List<RentPaidModel>();
                    paidRents.ForEach(installment =>
                        rentList.Add(new RentPaidModel()
                        {
                            amount = installment.new_Kwotawplaty,
                            createDate = installment.CreatedOn,
                            name = installment.new_Nazwisko != null ? installment.new_Nazwisko.Name : string.Empty,
                            local = installment.new_Lokal != null ? installment.new_Lokal.Name : string.Empty,
                            paymentType = installment.new_Typlplatnosci != null ?
                                RoyalApps.Helpers.MapHelper.GetPaymentType(installment.new_Typlplatnosci.Value) :
                                string.Empty
                        }));

                    var failureSubjects = _homeApiRepository.FailureSabjects(culture, svcContext);
                    var emails = Emails(userId, svcContext);
                    return new { rentBalance, rentList, failureSubjects, emails };
                }
            }
        }

        private static List<ApartmentInfo> GetApartmentsInfo(Guid contactId, XrmServiceContext svcContext)
        {
            if (contactId == null || svcContext == null)
                return new List<ApartmentInfo>();
            return svcContext.new_lokalSet
                .Where(l => l.new_Najemca1.Id == contactId
                        || (l.new_wasciciel != null && l.new_wasciciel.Id == contactId)
                        || (l.new_wlasciciel2 != null && l.new_wlasciciel2.Id == contactId)
                        || (l.new_wasciciel3 != null && l.new_wasciciel3.Id == contactId))
                .OrderBy(l => l.new_name)
                .Select(l => new ApartmentInfo
                {
                    Id = l.Id.ToString(),
                    Name = l.new_name,
                    Role = l.new_Najemca1.Id == contactId ?
                            AccountType.Tenant.ToString() :
                            AccountType.Owner.ToString()
                })
                .ToList();
        }

        /// <summary>
        /// Get user emails
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public List<EmailModel> GetEmails(Guid id)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return Emails(id, svcContext);
            }
        }

        /// <summary>
        /// Get user apartments list
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public List<ApartmentInfo> GetUserApartmentsList(Guid id)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return GetApartmentsInfo(id, svcContext);
            }
        }

        private List<EmailModel> Emails(Guid id, XrmServiceContext svcContext)
        {
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == id);
            if (contact == null)
                return new List<EmailModel>();

            svcContext.LoadProperty(contact, "EMailAddress1");
            var contactEmail = contact.EMailAddress1?.ToLower();

            if (contactEmail == null)
                return new List<EmailModel>();

            var emails = svcContext.EmailSet.Where(x => x.ToRecipients.Contains(contactEmail) || x.RegardingObjectId.Id == id)
                .OrderByDescending(x => x.CreatedOn)
                .Select(x =>
                new EmailModel
                {
                    CreateAt = x.CreatedOn,
                    EmailFrom = string.Join(";", x.Sender),
                    EmailTo = x.ToRecipients,
                    Topic = x.Subject,
                    MessageBody = x.Description
                }).ToList();

            return emails;
        }

        /// <summary>
        /// Password reset
        /// </summary>
        /// <param name="login"></param>
        /// <param name="email"></param>
        /// <param name="newPassword"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult PasswordReset(string login, string email, string newPassword, CultureInfo culture)
        {
            /*
            string emailBody =
                "<h3>You have requested reset password for <b>iZarzadca</b>.</h3><br><br>" +
                "This is your new password.<br>" +
                "<b>" + newPassword + "</b><br><br>";
            string subject =
                "iZarzadca reset password";

            SendMail(email, subject, emailBody);
            */

            CrmServiceClient crmServiceClient = Connection;
            using (OrganizationService proxy = new OrganizationService(crmServiceClient))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    var contact = svcContext.ContactSet.FirstOrDefault(x => x.EMailAddress1 == email && x.MiddleName == login);

                    if (contact == null)
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E272,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E272}", culture)
                        });
                    }

                    if (String.IsNullOrEmpty(contact.MobilePhone))
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E077,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E077}", culture)
                        });
                    }

                    var sms = new posms_smsmessage()
                    {
                        posms_PhoneNumber = contact.MobilePhone,
                        RegardingObjectId = new EntityReference("contact", contact.Id),
                        Subject = string.Format(resourceManager.GetString("PasswordRemiderEmailText", culture), newPassword)
                    };

                    svcContext.AddObject(sms);
                    svcContext.SaveChanges();

                    sms.StateCode = posms_smsmessageState.Completed;

                    svcContext.Attach(sms);

                    svcContext.UpdateObject(sms);
                    svcContext.SaveChanges();

                    return new BaseOperationResult(true);
                }
            }
        }

        void SendMail(string toEmail, string subject, string body)
        {
            MailMessage msg = new MailMessage { IsBodyHtml = true, Subject = subject};
            msg.From = new MailAddress("noreplyloadrpm@gmail.com");
            msg.To.Add(new MailAddress(toEmail));
            msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(body, null, MediaTypeNames.Text.Html));
            SmtpClient smtpClient = new SmtpClient("smtp.gmail.com", Convert.ToInt32(587));
            System.Net.NetworkCredential credentials = new System.Net.NetworkCredential("noreplyloadrpm@gmail.com", ConfigurationManager.AppSettings["EmailSenderPassword"]);
            smtpClient.Credentials = credentials;
            smtpClient.EnableSsl = true;
            smtpClient.Send(msg);
        }


        /// <summary>
        /// Update user details
        /// </summary>
        /// <param name="userProfile"></param>
        /// <param name="culture"></param>
        /// <param name="id"></param>
        /// <param name="lat"></param>
        /// <param name="lng"></param>
        /// <returns></returns>
        public BaseOperationResult UpdateUserData(UserProfileExtend userProfile, Guid id, CultureInfo culture, double lat, double lng)
        {
            var updatingStep = "Connect to CRM";
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    updatingStep = "Update postal code";
                    Guid postalCodeId = new Guid();
                    var postalCode = svcContext.new_kodpocztowySet.FirstOrDefault(x => x.new_name == userProfile.PostalCode);
                    if (postalCode != null)
                    {
                        postalCodeId = postalCode.Id;
                    }
                    else
                    {
                        new_kodpocztowy newPostalCode = new new_kodpocztowy();
                        newPostalCode.new_name = userProfile.PostalCode;
                        svcContext.AddObject(newPostalCode);
                        svcContext.SaveChanges();
                        postalCodeId = newPostalCode.Id;
                    }

                    updatingStep = "Update country";
                    // pobierz kraj
                    new_panstwo country = svcContext.new_panstwoSet.FirstOrDefault(x => x.new_KodPanstwa == userProfile.Culture);
                    if (country == null)
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E083,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E083}", culture)
                        }); ;
                    }

                    updatingStep = "Update city";
                    Guid cityId = new Guid();
                    var city = svcContext.new_miejscowoscSet.FirstOrDefault(x => x.new_name == userProfile.City);
                    if (city != null)
                    {
                        cityId = city.Id;
                    }
                    else
                    {
                        new_miejscowosc newCity = new new_miejscowosc();
                        newCity.new_name = userProfile.City;
                        svcContext.AddObject(newCity);
                        svcContext.SaveChanges();
                        cityId = newCity.Id;
                    }

                    updatingStep = "Update street";
                    Guid streetId = new Guid();
                    var street = svcContext.new_adresSet.FirstOrDefault(x => x.new_name == userProfile.Street);
                    if (street != null)
                    {
                        streetId = street.Id;
                    }
                    else
                    {
                        new_adres newStreet = new new_adres();
                        newStreet.new_name = userProfile.Street;
                        svcContext.AddObject(newStreet);
                        svcContext.SaveChanges();
                        streetId = newStreet.Id;
                    }

                    var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == id);

                    int accountType = 0;
                    Int32.TryParse(userProfile.AccountType, out accountType);

                    if (accountType == (int)AccountType.AppUser
                        && contact.new_Stanowisko.Value == (int)AccountType.ServiceProvider)
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E268,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E268}", culture)
                        });
                    }

                    updatingStep = "Update contact";
                    if (contact != null)
                    {
                        contact.FirstName = userProfile.Name;
                        contact.LastName = userProfile.LastName;
                        contact.new_Budynek = userProfile.Number;
                        contact.new_Miejscowosc = new EntityReference(new_miejscowosc.EntityLogicalName, cityId);
                        contact.new_Kraj = new EntityReference(new_panstwo.EntityLogicalName, country.Id);
                        contact.new_Kodpocztowy = new EntityReference(new_kodpocztowy.EntityLogicalName, postalCodeId);
                        contact.new_Ulica = new EntityReference(new_adres.EntityLogicalName, streetId);
                        contact.EMailAddress1 = userProfile.Email;
                        contact.Telephone1 = userProfile.Phone;
                        contact.MobilePhone = userProfile.Phone;
                        contact.new_Stanowisko = new OptionSetValue(accountType);
                        contact.new_latGeo = lat.ToString();
                        contact.new_lngGeo = lng.ToString();

                        svcContext.UpdateObject(contact);
                        svcContext.SaveChanges();
                    }
                    else
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E214,
                            Message = "The CRM contact could not be found."
                        });
                    }

                    updatingStep = "Update account type";
                    if (accountType == (int)AccountType.ServiceProvider)
                    {
                        var account = svcContext.AccountSet.FirstOrDefault(x => x.PrimaryContactId.Id == id);
                        bool update = account != null;

                        if (!update)
                        {
                            account = new Account();
                            account.PrimaryContactId = new EntityReference(Contact.EntityLogicalName, id);
                        }

                        updatingStep = "Update account type company street";
                        Guid companyStreetNr = new Guid();
                        var streetNrCompany = svcContext.new_numerblokuSet.FirstOrDefault(x => x.new_name == userProfile.Number);
                        if (streetNrCompany != null)
                        {
                            companyStreetNr = streetNrCompany.Id;
                        }
                        else
                        {
                            new_numerbloku newStreetNr = new new_numerbloku();
                            newStreetNr.new_name = userProfile.Number;
                            svcContext.AddObject(newStreetNr);
                            svcContext.SaveChanges();
                            companyStreetNr = newStreetNr.Id;
                        }

                        int companyBusinessAreaId = 0;
                        Int32.TryParse(userProfile.CompanyBusinessAreaId, out companyBusinessAreaId);

                        updatingStep = "Update account";
                        account.Name = userProfile.CompanyName;
                        account.new_NIP = userProfile.NIP;
                        account.Description = userProfile.CompanyDescription;
                        account.new_Obszardzialalnosci = new OptionSetValue(companyBusinessAreaId);
                        account.EMailAddress1 = userProfile.Email;
                        account.PrimaryContactId = new EntityReference(Contact.EntityLogicalName, id);
                        account.new_Ulica = new EntityReference("new_adres", streetId);
                        account.new_Miejscowo = new EntityReference("new_miejscowosc", cityId);
                        account.new_Numerbudynku = new EntityReference("new_numerbloku", companyStreetNr);
                        account.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);
                        account.new_Telefonkomrkowy = userProfile.Phone;

                        if (update)
                        {
                            svcContext.UpdateObject(account);
                        }
                        else
                        {
                            svcContext.AddObject(account);
                        }

                        updatingStep = "Update account save changes";
                        svcContext.SaveChanges();

                        updatingStep = "Update CRM provided services";
                        var crmProvidedServices = svcContext.new_swiadczona_usugaSet
                            .Where(x => x.new_Klient.Id == account.Id).ToList();

                        crmProvidedServices.ForEach(ps =>
                        {
                            if (!userProfile.ProvidedServices.Any(x => x.serviceId == ps.new_swiadczona_usluga.Id))
                            {
                                svcContext.DeleteObject(ps);
                            }
                        });

                        userProfile.ProvidedServices.ToList().ForEach(ps =>
                        {

                            if (!crmProvidedServices.Any(x => x.new_swiadczona_usluga.Id == ps.serviceId))
                            {
                                var newProvidedService = new new_swiadczona_usuga
                                {
                                    new_Klient = new EntityReference(Account.EntityLogicalName, account.Id),
                                    new_swiadczona_usluga = new EntityReference(new_swiadczona_usuga.EntityLogicalName, ps.serviceId)
                                };

                                svcContext.AddObject(newProvidedService);
                            }
                        });

                        updatingStep = "Save changes";
                        svcContext.SaveChanges();
                    }
                    return new BaseOperationResult(true);
                }
            }
            catch (Exception ex)
            {
                return new BaseOperationResult(false, new ErrorMessage { Message = $"{updatingStep} failed." });
            }
        }

        /// <summary>
        /// Register credit card
        /// </summary>
        /// <param name="creditCard"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult RegisterCreditCard(CreditCard creditCard, Guid contactId, CultureInfo culture)
        {
            using (OrganizationService proxy = new OrganizationService(Connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    int cardNumberLength = creditCard.Number.Length;
                    var existingCard = (from contact in svcContext.ContactSet
                                        join card in svcContext.po_creditcardSet on
                                        contact.Id equals card.po_ContactId.Id
                                        where contact.ContactId.Value == contactId
                                        select new { card.po_Number }
                                        ).FirstOrDefault();

                    if (existingCard != null)
                    {
                        return new BaseOperationResult(false, new ErrorMessage
                        {
                            Code = CommonConsts.E293,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E293}", culture)
                        });
                    }

                    var country = svcContext.ContactSet.Where(x => x.Id == contactId).Select(x => x.new_Jezyk).FirstOrDefault();

                    var attReq = new RetrieveAttributeRequest();
                    attReq.EntityLogicalName = Contact.EntityLogicalName;
                    attReq.LogicalName = nameof(Contact.new_Jezyk).ToLower();
                    attReq.RetrieveAsIfPublished = true;

                    var attResponse = (RetrieveAttributeResponse)svcContext.Execute(attReq);
                    var attMetadata = (EnumAttributeMetadata)attResponse.AttributeMetadata;
                    var countryCode = attMetadata.OptionSet.Options.Where(x => x.Value == country.Value).FirstOrDefault().Label.UserLocalizedLabel.Label;

                    var crmCreditcard = new po_creditcard
                    {
                        po_ContactId = new EntityReference(Contact.EntityLogicalName, contactId),
                        po_CCV = creditCard.CVV.ToString(),
                        po_Number = creditCard.Number,
                        po_Country = countryCode,
                        po_name = creditCard.Name,
                        po_Type = new OptionSetValue(creditCard.Type),
                        po_ExpMonth = creditCard.ExpMonth,
                        po_ExpYear = creditCard.ExpYear
                    };

                    svcContext.AddObject(crmCreditcard);
                    svcContext.SaveChanges();
                }
            }

            return new BaseOperationResult(true);
        }

        /// <summary>
        /// Delete credit card
        /// </summary>
        /// <param name="contactId"></param>
        /// <returns></returns>
        public bool DeleteCreditCard(Guid contactId)
        {
            using (OrganizationService proxy = new OrganizationService(Connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var existingCard = (from card in svcContext.po_creditcardSet
                                        join contact in svcContext.ContactSet on
                                             card.po_ContactId.Id equals contact.Id
                                        where contact.ContactId.Value == contactId
                                        select card).FirstOrDefault();

                    if (existingCard == null)
                    {
                        return false;
                    }

                    svcContext.DeleteObject(existingCard);
                    return svcContext.SaveChanges().Count > 0;
                }
            }
        }


        /// <summary>
        /// Upload user photo
        /// </summary>
        /// <param name="usetGuid"></param>
        /// <param name="imageString"></param>
        /// <returns></returns>
        public ResponseModel UploadUserPhoto(Guid userGuid, UploadUserPhoto request)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userGuid);
                    if (user == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E214);
                   
                    //update user profile photo
                    if (!string.IsNullOrEmpty(request.ImageString))
                        user.EntityImage = Convert.FromBase64String(request.ImageString);

                    svcContext.UpdateObject(user);
                    svcContext.SaveChanges();
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK);
                }
            }
        }

        /// <summary>
        /// Delete user photo
        /// </summary>
        /// <param name="userGuid"></param>
        /// <returns></returns>
        public ResponseModel DeleteUserPhoto(Guid userGuid)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userGuid);
                    if (user == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E214);
                    
                    user.EntityImage = null;

                    svcContext.UpdateObject(user);
                    svcContext.SaveChanges();
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK);
                }
            }
        }
      
        /// <summary>
        /// Get value from field Service Enabled
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public ServiceEnabledResponse GetServiceEnableValue(Guid userId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {                
                using (var svcContext = new XrmServiceContext(proxy))
                {
                  
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userId);
                    var response = new ServiceEnabledResponse();
                    response.Value = user.new_orderAcceptingFee;
                     
                    //get price SA product 
                    StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                    var options = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var service = new ProductService();

                    var productSA = service.List(options).SingleOrDefault(x => x.Name.Remove(3) == "ASR" && x.UnitLabel == user.new_Kraj?.Name);
                    var priceSAProduct = _paymentRepository.GetStripePrice(productSA.Name);

                    response.Currency = TryGetCurrencysymbols(priceSAProduct.Currency.ToUpper());
                    if (PaymentConsts.ZeroDecimalCurrencies.Contains(priceSAProduct.Currency.ToUpper()))
                        response.Price = priceSAProduct.UnitAmountDecimal.ToString();
                    else
                        response.Price = (priceSAProduct.UnitAmountDecimal / 100).ToString();

                    return response;                    
                }
            }
        }
                     

        /// <summary>
        /// Covert currency to the Symbols
        /// </summary>
        /// <param name="ISOCurrencySymbol"></param>
        /// <returns></returns>
        public string TryGetCurrencysymbols(string ISOCurrencySymbol)
        {
            var symbol = CultureInfo
            .GetCultures(CultureTypes.AllCultures)
            .Where(c => !c.IsNeutralCulture)
            .Select(culture => {
                try
                {
                    return new RegionInfo(culture.Name);
                }
                catch
                {
                    return null;
                }
            })
            .Where(ri => ri != null && ri.ISOCurrencySymbol == ISOCurrencySymbol)
            .Select(ri => ri.CurrencySymbol)
            .FirstOrDefault();
                return symbol;
        }


        public bool IsEmailConfirmed(string userId)
        {
            var userDetails = _session.Query<Aspnetuserdetails>()
                .SingleOrDefault(ud => ud.userid == userId);

            return userDetails.isEmailConfirmed;
        }

        public ResponseModel AddUser(Aspnetuserdetails apAspnetuserdetails)
        {
            Contact newUser = null;
            try
            {
                var userResponse = GetUser(new Guid(apAspnetuserdetails.useridcrm));
                if (userResponse.status == CommonConsts.ERROR)
                    return userResponse;

                newUser = userResponse.data as Contact;

                //Register new stripe Customer 
                StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();

                var options = new CustomerCreateOptions
                {
                    Name = newUser.FullName,
                    Email = newUser.EMailAddress1,
                    Phone = newUser.MobilePhone,
                    //PaymentMethod = "card",
                    Address = new AddressOptions()
                    {
                        City = newUser.Address1_City,
                        Country = newUser.Address1_Country,
                        PostalCode = newUser.Address1_PostalCode
                    }
                };
                
                var service = new CustomerService();
                Customer customer;  // comment
                if (apAspnetuserdetails.StripeCustomerId == null)
                {
                    customer = service.Create(options);
                    using (var tran = _session.BeginTransaction())
                    {
                        apAspnetuserdetails.StripeCustomerId = customer.Id;
                        _session.Update(apAspnetuserdetails);
                        tran.Commit();
                    }
                }
                else
                {
                    customer = service.Get(apAspnetuserdetails.StripeCustomerId);
                }

                return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, customer.Id);
            }
            catch (Exception ex)
            {
                if (newUser == null) return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E556);
                var deleteResponse = DeleteUser(newUser.Id, apAspnetuserdetails.userid);

                return deleteResponse.status == CommonConsts.ERROR ? deleteResponse : ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E556);
            }
        }

        public ResponseModel DeleteUser(Guid userId, string apAspnetuserdetailsId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userId);
                    if(user == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E524);

                    user.StatusCode = new OptionSetValue((int) AccountStatus.Disabled);
                    
                    svcContext.UpdateObject(user);
                    svcContext.SaveChanges();

                    using (var tran = _session.BeginTransaction())
                    {
                        var userDb = _session.Query<Aspnetuserdetails>()
                            .SingleOrDefault(x => x.userid == apAspnetuserdetailsId);
                        if (userDb != null)
                        {
                            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                            var service = new Stripe.CustomerService();
                            service.Delete(userDb.StripeCustomerId);

                           // _session.Delete(userDb);
                        }
                        tran.Commit();
                    }
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK);
                }
            }
        }


        private ResponseModel GetUser(Guid userId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                   var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userId);
                   return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, user);

                    #region AddAccount




                    //var country = svcContext.new_panstwoSet
                    //    .SingleOrDefault(p => p.Id == new Guid(userInfo.CountryId));
                    //if (country == null)
                    //    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E164);

                    //var dataPostCode = new EntityData { Id = userInfo.PostalCodeId, Name = userInfo.PostalCode };
                    //var postCode = GetLocation<new_kodpocztowy>(svcContext, dataPostCode);
                    //if (postCode == null)
                    //    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E551);

                    //new_wojewdztwo province = null;
                    //if (request.Province != null)
                    //{
                    //    province = GetLocation<new_wojewdztwo>(svcContext, request.Province);
                    //    if (province == null)
                    //        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E553);
                    //}

                    //var dataCity = new EntityData { Id = userInfo.CityId, Name = userInfo.City };
                    //var city = GetLocation<new_miejscowosc>(svcContext, dataCity);
                    //if (city == null)
                    //    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E549);

                    //var dataStreet = new EntityData { Id = userInfo.StreetId, Name = userInfo.Street };
                    //var street = GetLocation<new_adres>(svcContext, dataStreet);
                    //if (street == null)
                    //    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E550);

                    ////var propertyNumber = GetLocation<new_numerbloku>(svcContext, request.PropertyNumber);
                    ////if (propertyNumber == null)
                    ////    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E552);

                    //var newUser = new Account()
                    //{
                    //    Name = user.FullName,
                    //    new_Telefonkomrkowy = userInfo.Phone,
                    //    EMailAddress1 = userInfo.Email,
                    //    new_Kontaktpodstawowy = new EntityReference(user.LogicalName, user.Id),
                    //    new_Jezykkomunikacji = user.SetLanguage,
                    //    new_Pastwo = new EntityReference
                    //    { LogicalName = country.LogicalName, Id = country.Id, Name = country.new_name },
                    //    new_Kodpocztowy = new EntityReference(postCode.LogicalName, postCode.Id),
                    //    //new_Wojewdztwo = (province != null)
                    //    //    ? new EntityReference(province.LogicalName, province.Id)
                    //    //    : null,
                    //    new_Miejscowo = new EntityReference(city.LogicalName, city.Id),
                    //    new_Ulica = new EntityReference(street.LogicalName, street.Id),
                    //    //new_Numerbudynku = new EntityReference(propertyNumber.LogicalName, propertyNumber.Id),
                    //    Address1_Country = $"{country.new_name} ",
                    //    Address1_PostalCode = $"{postCode.new_name} ",
                    //    //Address1_StateOrProvince = $"{province?.new_name} ",
                    //    Address1_City = $"{city.new_name} ",
                    //    // Address1_Line1 = $"{street.new_name} {propertyNumber.new_name} "
                    //};

                    //svcContext.AddObject(newUser);
                    //svcContext.SaveChanges();
                    #endregion
                }
            }
        }

        private TEntity GetLocation<TEntity>(XrmServiceContext svcContext, EntityData data)
            where TEntity : Entity, new()
        {
            TEntity resultEntity;
            if (!string.IsNullOrEmpty(data.Id))
            {
                var entity = svcContext.CreateQuery<TEntity>()
                    .SingleOrDefault(m => m.Id == new Guid(data.Id));

                if (entity == null)
                    return null;

                resultEntity = entity;
            }
            else
            {
                var newEntity = new TEntity { ["new_name"] = data.Name.Trim() };

                svcContext.AddObject(newEntity);
                svcContext.SaveChanges();

                resultEntity = newEntity;
            }

            return resultEntity;
        }

        public ResponseModel DeleteContact(Guid contactId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    Contact contact = svcContext.ContactSet
                        .SingleOrDefault(c => c.Id == contactId);

                    if (contact == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E523);

                    if (svcContext.new_lokalSet.FirstOrDefault(a => (a.new_wasciciel != null && a.new_wasciciel.Id == contactId)
                                                                || (a.new_wlasciciel2 != null && a.new_wlasciciel2.Id == contactId)
                                                                || (a.new_wasciciel3 != null && a.new_wasciciel3.Id == contactId)
                                                                || (a.new_Najemca1 != null && a.new_Najemca1.Id == contactId)) != null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, "The contact has an assigned apartment.");

                    svcContext.DeleteObject(contact);
                    svcContext.SaveChanges();

                    //delete from database
                    Aspnetuserdetails details = null;
                    try
                    {
                        var userDetails = _session.Query<Aspnetuserdetails>().FirstOrDefault(x => x.useridcrm == contactId.ToString());
                        var user = _session.Query<Aspnetusers>().FirstOrDefault(x => x.id == userDetails.userid);
                        details = userDetails;
                        using (var tran = _session.BeginTransaction())
                        {
                            try
                            {
                                _session.Delete(userDetails);
                                tran.Commit();
                            }
                            catch (Exception)
                            {
                                tran.Rollback();
                            }
                        }
                        using (var tran = _session.BeginTransaction())
                        {
                            try
                            {
                                _session.Delete(user);
                                tran.Commit();
                            }
                            catch (Exception)
                            {
                                tran.Rollback();
                                if (details != null) _session.SaveAsync(details);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        throw;
                    }
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK);
                }
            }
        }
    }
}