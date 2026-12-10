using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using NHibernate;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories;
using RoyalApps.Areas.API.Models;
using RoyalApps.Helpers;
using RoyalApps.Model;
using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Resources;
using Xrm;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using Microsoft.Xrm.Tooling.Connector;
using System.Threading.Tasks;
using System.Web;
using RoyalApps.Areas.api.Models.RegisterModel;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// RegisterApiRepository
    /// </summary>
    public class RegisterApiRepository : BaseRepository, IRegisterApiRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private readonly IAccountRepository _accountRepository;
        private UserManager<ApplicationUser> UserManager;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        //Inicjalizacja repozytorium
        public RegisterApiRepository(ISession session, IAccountRepository accountRepository )
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _session = session;
            _accountRepository = accountRepository;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }
        public async Task<ResponseModel> RegisterAsync(WebRegisterModel model, string authType)
        {
            ApplicationUser user;

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (var tran = _session.BeginTransaction())
                {
                    try
                    {
                        using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                        {
                            user = new ApplicationUser() { UserName = model.Email };

                            if (authType == AuthType.App) // App mechanism
                                await UserManager.CreateAsync(user, model.Password);
                            else
                                await UserManager.CreateAsync(user);

                            new_jezyk defaultLang = svcContext.new_jezykSet.FirstOrDefault(j => j.new_name == "English");

                            // dodajemu użytkownika w MD
                            Contact contact = new Contact();
                            contact.MiddleName = string.Empty;
                            contact.FirstName = model.FirstName;
                            contact.LastName = model.LastName;
                            contact.EMailAddress1 = model.Email;
                            contact.new_Stanowisko = new OptionSetValue((int)AccountType.PropertyManager);
                            contact.SetLanguage = (defaultLang == null)
                                ? null
                                : new EntityReference("new_jezyk", defaultLang.Id);

                            svcContext.AddObject(contact);

                            if (!String.IsNullOrEmpty(model.ImageUrl))
                            {
                                using (var webClient = new WebClient())
                                {
                                    byte[] imageBytes = webClient.DownloadData(model.ImageUrl);
                                    contact.EntityImage = imageBytes;
                                }
                            }

                            svcContext.UpdateObject(contact);
                            svcContext.SaveChanges();

                            // dodajemy szczegóły użytkownika
                            var newUser = _session.Query<Aspnetusers>().Where(x => x.username == model.Email).FirstOrDefault();
                            Aspnetuserdetails userDetail = new Aspnetuserdetails()
                            {
                                userid = newUser.id,
                                useridcrm = contact.Id.ToString(),
                                useremail = model.Email,
                                authType = authType,
                                isEmailConfirmed = authType != AuthType.App,
                                username = newUser.username
                            };

                            await _session.SaveAsync(userDetail);
                            tran.Commit();
                        }
                    }
                    catch (Exception)
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }

            string parameters = string.Empty;
            if (authType == AuthType.App)
            {
                // Create email verification token
                string token = AesHelper.EncryptString(user.Id, user.SecurityStamp.Substring(0, 32));
                token = HttpUtility.UrlEncode(token);

                // Configure URL parameters for email confirmation
                parameters = $"?userId={user.Id}&token={token}";
            }

            return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, rm.GetString("UserHasRegistered"), parameters);
        }

        public ResponseModel RegisterCustomerInSqlRepo(RegisterModel registerModel)
        {
            try
            {
                var user = new ApplicationUser() { UserName = registerModel.login };
                var result = UserManager.Create(user, registerModel.password);
                var phoneAlreadyExist = _session.Query<Aspnetuserdetails>().Where(x => x.userphone == registerModel.phone).FirstOrDefault();
                if (phoneAlreadyExist != null)
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, null, "User with this phone number already exists", string.Empty);

                using (var tran = _session.BeginTransaction())
                {
                    var newUser = _session.Query<Aspnetusers>().Where(x => x.username == registerModel.login).FirstOrDefault();
                    Aspnetuserdetails userDetail = new Aspnetuserdetails()
                    {
                        userid = newUser.id,
                        userphone = registerModel.phone,
                        useridcrm = registerModel.guid,
                        username = registerModel.login,
                        useremail = registerModel.Email
                    };

                    _session.Save(userDetail);
                    tran.Commit();
                }
                return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, rm.GetString("UserHasRegistered"), user.Id.ToString());
            }
            catch (Exception)
            {
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E030, rm.GetString("User Not Register"), string.Empty);

            }

        }
        /// <summary>
        /// Rejestracja użytkownika Etap 1
        /// </summary>
        /// <param name="registerModel">Model rejestracji</param>
        /// <returns>ResponseModel</returns>
        public ResponseModel RegisterCustomer(RegisterModel registerModel)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                // spradzamy czy użytkownik istnieje w bazie                       
                var existingUser = UserManager.FindByName(registerModel.login);

                if (existingUser == null)
                {
                    using (var tran = _session.BeginTransaction())
                    {
                        try
                        {
                            new_kodweryfikacyjny codeVerification = null;
                            using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                            {
                                codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                                    x => x.new_Kodweryfikacyjny == registerModel.code && x.new_Datawykorzystania == null).FirstOrDefault();

                                if (codeVerification != null)
                                {
                                    codeVerification.new_Datawykorzystania = DateTime.Now;
                                    svcContext.UpdateObject(codeVerification);
                                    svcContext.SaveChanges();
                                }
                            }

                            using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                            {
                                if (codeVerification != null)
                                {
                                    if (string.IsNullOrEmpty(registerModel.password))
                                        registerModel.password = System.Web.Security.Membership.GeneratePassword(16, 8);
                                    var user = new ApplicationUser() { UserName = registerModel.login };
                                    var result = UserManager.Create(user, registerModel.password);

                                    // pobierz kraj
                                    new_panstwo country = svcContext.new_panstwoSet.Where(x => x.Id == registerModel.countryId).FirstOrDefault();
                                    if (country == null)
                                    {
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E083, string.Empty, string.Empty);
                                    }

                                    if (country.new_Prefix == null || string.IsNullOrWhiteSpace(country.new_Prefix.Name))
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E083, "Country dialing prefix is not configured.", string.Empty);

                                    registerModel.phone = PhoneNumberHelper.Normalize(registerModel.phone, country.new_Prefix.Name);
                                    var phoneAlreadyExist = _session.Query<Aspnetuserdetails>().Any(x => x.userphone == registerModel.phone);
                                    if (phoneAlreadyExist)
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, null, "User with this phone number already exists", string.Empty);

                                    // sprawdzamy czy istnieje taka miejscowość
                                    Guid cityId = new Guid();
                                    var city = svcContext.new_miejscowoscSet.Where(x => x.new_name == registerModel.city).FirstOrDefault();
                                    if (city != null)
                                    {
                                        cityId = city.Id;
                                    }
                                    else
                                    {
                                        // add new city
                                        new_miejscowosc newCity = new new_miejscowosc();
                                        newCity.new_name = registerModel.city;
                                        svcContext.AddObject(newCity);
                                        svcContext.SaveChanges();
                                        cityId = newCity.Id;
                                    }

                                    // sprawdzamy czy istnieje taka ulica
                                    Guid streetId = new Guid();
                                    var street = svcContext.new_adresSet.Where(x => x.new_name == registerModel.street).FirstOrDefault();
                                    if (street != null)
                                    {
                                        streetId = street.Id;
                                    }
                                    else
                                    {
                                        // add street
                                        new_adres newStreet = new new_adres();
                                        newStreet.new_name = registerModel.street;
                                        svcContext.AddObject(newStreet);
                                        svcContext.SaveChanges();
                                        streetId = newStreet.Id;
                                    }

                                    // sprawdzamy czy istnieje taki kod pocztowy
                                    Guid postalCodeId = new Guid();
                                    var postalCode = svcContext.new_kodpocztowySet.Where(x => x.new_name == registerModel.postalCode).FirstOrDefault();
                                    if (postalCode != null)
                                    {
                                        postalCodeId = postalCode.Id;
                                    }
                                    else
                                    {
                                        new_kodpocztowy newPostalCode = new new_kodpocztowy();
                                        newPostalCode.new_name = registerModel.postalCode;
                                        svcContext.AddObject(newPostalCode);
                                        svcContext.SaveChanges();
                                        postalCodeId = newPostalCode.Id;
                                    }

                                    new_jezyk defaultLang = svcContext.new_jezykSet.FirstOrDefault(j => j.new_name == "English");

                                    // dodajemu użytkownika w MD
                                    Contact contact = new Contact();
                                    contact.MiddleName = registerModel.login;
                                    contact.Telephone1 = registerModel.phone;
                                    contact.MobilePhone = registerModel.phone;
                                    contact.new_KodweryfikacjiSMS = registerModel.code;
                                    contact.new_Kraj = new EntityReference("new_panstwo", country.Id);
                                    contact.FirstName = registerModel.name;
                                    contact.LastName = registerModel.surname;
                                    contact.new_Miejscowosc = new EntityReference("new_miejscowosc", cityId);
                                    contact.new_Ulica = new EntityReference("new_adres", streetId);
                                    contact.new_Budynek = registerModel.number;
                                    contact.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);
                                    contact.new_Stanowisko = new OptionSetValue(Convert.ToInt32(registerModel.accountType));
                                    contact.new_Jezyk = new OptionSetValue(Convert.ToInt32(registerModel.countryCode));
                                    contact.SetLanguage = (defaultLang == null)
                                        ? null
                                        : new EntityReference("new_jezyk", defaultLang.Id);
                                    contact.new_latGeo = registerModel.lat.ToString();
                                    contact.new_lngGeo = registerModel.lng.ToString();
                                    contact.EMailAddress1 = registerModel.Email;

                                    svcContext.AddObject(contact);
                                    svcContext.SaveChanges();

                                    // pobranie id użytkownika z MD
                                    Contact userMD = svcContext.ContactSet.Where(x => x.Id == contact.Id).FirstOrDefault();

                                    // dodajemy szczegóły użytkownika
                                    var newUser = _session.Query<Aspnetusers>().Where(x => x.username == registerModel.login).FirstOrDefault();
                                    Aspnetuserdetails userDetail = new Aspnetuserdetails()
                                    {
                                        userid = newUser.id,
                                        userphone = registerModel.phone,
                                        useridcrm = userMD.Id.ToString(),
                                        username = registerModel.login,
                                        useremail = registerModel.Email
                                    };                                   
                                    _session.Save(userDetail);                                   
                                    tran.Commit();

                                    // A successful mobile registration qualifies one unambiguous matching CRM Lead.
                                    TryQualifyRegisteredLead(proxy, registerModel.Email, registerModel.phone, registerModel.city, country.new_name);

                                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, rm.GetString("UserHasRegistered"), user.Id.ToString());
                                }
                                else
                                {
                                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E030, rm.GetString("VerificationCodeError"), string.Empty);
                                }
                            }
                        }
                        catch (Exception)
                        {
                            tran.Rollback();
                            throw;
                        }

                    }
                }
                else
                {
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E031, rm.GetString("UserExistError"), string.Empty);
                }
            }
        }

        public ResponseModel RegisterServiceProvider(RegisterServiceProviderModel registerModel)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                // spradzamy czy użytkownik istnieje w bazie                       
                var existingUser = UserManager.FindByName(registerModel.login);

                if (existingUser == null)
                {
                    using (var tran = _session.BeginTransaction())
                    {
                        try
                        {
                            new_kodweryfikacyjny codeVerification = null;
                            using (var svcContext = new XrmServiceContext(proxy))
                            {
                                codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                                  x => x.new_Kodweryfikacyjny == registerModel.code && x.new_Datawykorzystania == null).FirstOrDefault();

                                if (codeVerification != null)
                                {
                                    codeVerification.new_Datawykorzystania = DateTime.Now;
                                    svcContext.UpdateObject(codeVerification);
                                    svcContext.SaveChanges();
                                }
                            }

                            using (var svcContext = new XrmServiceContext(proxy))
                            {
                                if (codeVerification != null)
                                {

                                    new_panstwo country = null;

                                    if (registerModel.countryId == Guid.Empty)
                                    {
                                        var countries = svcContext.new_panstwoSet
                                       .Select(x => new { Id = x.Id, Prefix = x.new_Prefix == null ? null : x.new_Prefix.Name, x.new_KodPanstwa, PriceLevelId = x.new_cennik == null ? Guid.Empty : x.new_cennik.Id })
                                       .ToList();

                                        foreach (var item in countries)
                                        {
                                            if (item.Prefix != null && item.PriceLevelId != Guid.Empty && registerModel.phone.Contains(item.Prefix))
                                            {
                                                country = new new_panstwo();
                                                country.Id = item.Id;
                                                country.new_cennik = new EntityReference("pricelevel", item.PriceLevelId);
                                                break;
                                            }
                                        }
                                    }
                                    else
                                    {
                                        country = svcContext.new_panstwoSet.Where(x => x.Id == registerModel.countryId).FirstOrDefault();
                                    }


                                    if (country == null)
                                    {
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E164, string.Empty, string.Empty);
                                    }

                                    // Re-fetch the full CRM record after prefix-based country detection.
                                    country = svcContext.new_panstwoSet.FirstOrDefault(x => x.Id == country.Id);
                                    if (country == null || country.new_Prefix == null || string.IsNullOrWhiteSpace(country.new_Prefix.Name))
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E164, "Country dialing prefix is not configured.", string.Empty);

                                    registerModel.phone = PhoneNumberHelper.Normalize(registerModel.phone, country.new_Prefix.Name);
                                    var phoneAlreadyExist = _session.Query<Aspnetuserdetails>().Any(x => x.userphone == registerModel.phone);
                                    if (phoneAlreadyExist)
                                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, null, "User with this phone number already exists", string.Empty);

                                    // jeśli nie istnieje dodajmey użytkownika w azure
                                    if (string.IsNullOrEmpty(registerModel.password))
                                        registerModel.password = System.Web.Security.Membership.GeneratePassword(16, 8);
                                    var user = new ApplicationUser() { UserName = registerModel.login };
                                    var result = UserManager.Create(user, registerModel.password);

                                    // sprawdzamy czy istnieje taka miejscowość
                                    Guid cityId = new Guid();
                                    var city = svcContext.new_miejscowoscSet.Where(x => x.new_name == registerModel.city).FirstOrDefault();
                                    if (city != null)
                                    {
                                        cityId = city.Id;
                                    }
                                    else
                                    {
                                        // add new city
                                        new_miejscowosc newCity = new new_miejscowosc();
                                        newCity.new_name = registerModel.city;
                                        svcContext.AddObject(newCity);
                                        svcContext.SaveChanges();
                                        cityId = newCity.Id;
                                    }

                                    // sprawdzamy czy istnieje taka ulica
                                    Guid streetId = new Guid();
                                    var street = svcContext.new_adresSet.Where(x => x.new_name == registerModel.street).FirstOrDefault();
                                    if (street != null)
                                    {
                                        streetId = street.Id;
                                    }
                                    else
                                    {
                                        // add street
                                        new_adres newStreet = new new_adres();
                                        newStreet.new_name = registerModel.street;
                                        svcContext.AddObject(newStreet);
                                        svcContext.SaveChanges();
                                        streetId = newStreet.Id;
                                    }

                                    // sprawdzamy czy istnieje taki kod pocztowy
                                    Guid postalCodeId = new Guid();
                                    var postalCode = svcContext.new_kodpocztowySet.Where(x => x.new_name == registerModel.postalCode).FirstOrDefault();
                                    if (postalCode != null)
                                    {
                                        postalCodeId = postalCode.Id;
                                    }
                                    else
                                    {
                                        new_kodpocztowy newPostalCode = new new_kodpocztowy();
                                        newPostalCode.new_name = registerModel.postalCode;
                                        svcContext.AddObject(newPostalCode);
                                        svcContext.SaveChanges();
                                        postalCodeId = newPostalCode.Id;
                                    }
                                    // sprawdzamy czy istnieje numer
                                    Guid companyStreetNr = new Guid();
                                    var streetNrCompany = svcContext.new_numerblokuSet.Where(x => x.new_name == registerModel.number).FirstOrDefault();
                                    if (streetNrCompany != null)
                                    {
                                        companyStreetNr = streetNrCompany.Id;
                                    }
                                    else
                                    {
                                        new_numerbloku newStreetNr = new new_numerbloku();
                                        newStreetNr.new_name = registerModel.number;
                                        svcContext.AddObject(newStreetNr);
                                        svcContext.SaveChanges();
                                        companyStreetNr = newStreetNr.Id;
                                    }

                                    // dodajemu użytkownika w MD
                                    Contact contact = new Contact();
                                    contact.MiddleName = registerModel.login;
                                    contact.Telephone1 = registerModel.phone;
                                    contact.MobilePhone = registerModel.phone;
                                    contact.new_KodweryfikacjiSMS = registerModel.code;
                                    contact.new_Kraj = new EntityReference("new_panstwo", country.Id);
                                    contact.FirstName = registerModel.name;
                                    contact.LastName = registerModel.surname;
                                    contact.new_Miejscowosc = new EntityReference("new_miejscowosc", cityId);
                                    contact.new_Ulica = new EntityReference("new_adres", streetId);
                                    contact.new_Budynek = registerModel.number;
                                    contact.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);
                                    contact.new_Stanowisko = new OptionSetValue(Convert.ToInt32(registerModel.accountType));
                                    contact.new_Jezyk = new OptionSetValue(Convert.ToInt32(registerModel.countryCode));
                                    contact.new_latGeo = registerModel.lat.ToString();
                                    contact.new_lngGeo = registerModel.lng.ToString();
                                    contact.EMailAddress1 = registerModel.Email;

                                    svcContext.AddObject(contact);
                                    svcContext.SaveChanges();


                                    Account account = new Account();
                                    account.Name = registerModel.companyName;
                                    account.new_Ulica = new EntityReference("new_adres", streetId);
                                    account.new_Miejscowo = new EntityReference("new_miejscowosc", cityId);
                                    account.new_Numerbudynku = new EntityReference("new_numerbloku", companyStreetNr);
                                    account.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);
                                    account.new_NIP = registerModel.companyNIP;
                                    account.new_Pastwo = new EntityReference("new_panstwo", country.Id);
                                    account.new_Telefonkomrkowy = registerModel.phone;
                                    account.PrimaryContactId = new EntityReference("contact", contact.Id);
                                    account.new_Produkt = new EntityReference("product", new Guid("16E0FAD5-357B-E511-80F0-3863BB358FA8"));
                                    account.new_Jednostkabiznesowa = new EntityReference("businessunit", new Guid("D4CBD43D-E24D-E111-91F8-1CC1DE6D1BD7"));
                                    account.new_Ty = new OptionSetValue(100000003);
                                    account.BusinessTypeCode = new OptionSetValue(100000001);
                                    account.new_Statuskonta = new OptionSetValue(100000004);
                                    account.new_Typkonta = new OptionSetValue(100000000);
                                    account.EMailAddress1 = registerModel.Email;
                                    account.new_Cennik = country.new_cennik;
                                    account.new_Obszardzialalnosci = new OptionSetValue(int.Parse(registerModel.companyBusinessArea));
                                    account.Description = registerModel.companyDesc;

                                    svcContext.AddObject(account);
                                    svcContext.SaveChanges();


                                    var providedServiceIds = registerModel.ProvidedServices
                                        .Select(ps => ps.serviceId)
                                        .Distinct()
                                        .ToList();

                                    // Persist the authoritative Account service links first.
                                    foreach (var serviceId in providedServiceIds)
                                    {
                                        var accountProvidedService = new new_swiadczona_usuga
                                        {
                                            new_Klient = new EntityReference(Account.EntityLogicalName, account.Id),
                                            new_swiadczona_usluga = new EntityReference(Subject.EntityLogicalName, serviceId)
                                        };
                                        svcContext.AddObject(accountProvidedService);
                                    }
                                    svcContext.SaveChanges();

                                    // Contact links are a CRM mirror. A failure here must not strand
                                    // a verified user after the Account and Contact have been created;
                                    // the authenticated reconciliation endpoint can repair the mirror.
                                    try
                                    {
                                        foreach (var serviceId in providedServiceIds)
                                        {
                                            var existingContactService = svcContext.new_swiadczona_usugaSet.FirstOrDefault(x =>
                                                x.new_Klient != null && x.new_Klient.LogicalName == Contact.EntityLogicalName &&
                                                x.new_Klient.Id == contact.Id && x.new_swiadczona_usluga != null &&
                                                x.new_swiadczona_usluga.Id == serviceId);
                                            if (existingContactService == null)
                                            {
                                                var contactProvidedService = new new_swiadczona_usuga
                                                {
                                                    new_Klient = new EntityReference(Contact.EntityLogicalName, contact.Id),
                                                    new_swiadczona_usluga = new EntityReference(Subject.EntityLogicalName, serviceId)
                                                };
                                                svcContext.AddObject(contactProvidedService);
                                            }
                                        }
                                        svcContext.SaveChanges();
                                    }
                                    catch (Exception serviceMirrorException)
                                    {
                                        Trace.TraceError("Provider Contact service mirror failed after successful Account service save: " + serviceMirrorException.Message);
                                    }

                                    // pobranie id użytkownika z MD
                                    Contact userMD = svcContext.ContactSet.Where(x => x.Id == contact.Id).FirstOrDefault();

                                    // dodajemy szczegóły użytkownika
                                    var newUser = _session.Query<Aspnetusers>().Where(x => x.username == registerModel.login).FirstOrDefault();
                                    Aspnetuserdetails userDetail = new Aspnetuserdetails()
                                    {
                                        userid = newUser.id,
                                        userphone = registerModel.phone,
                                        useridcrm = userMD.Id.ToString(),
                                        username = registerModel.login,
                                        useremail = registerModel.Email
                                    };

                                    _session.Save(userDetail);
                                    tran.Commit();

                                    // A successful mobile registration qualifies one unambiguous matching CRM Lead.
                                    TryQualifyRegisteredLead(proxy, registerModel.Email, registerModel.phone, registerModel.city, country.new_name);

                                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, rm.GetString("UserHasRegistered"), user.Id.ToString());
                                }
                                else
                                {
                                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E161, rm.GetString("VerificationCodeError"), string.Empty);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            tran.Rollback();
                            throw;
                        }
                    }
                }
                else
                {
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E162, rm.GetString("UserExistError"), string.Empty);
                }
            }
        }
        /// <summary>
        /// Dokończenie rejestracji - aktualizacja profilu użytkownika
        /// </summary>
        /// <param name="updateProfilModel">Model kontakt, klient</param>
        /// <returns>ResponseModel</returns>
        public ResponseModel UpdateProfil(UpdateProfilModel updateProfilModel)
        {
            var phoneAlreadyExist = _session.Query<Aspnetuserdetails>().Where(x => x.userphone == updateProfilModel.phone).FirstOrDefault();
            if (phoneAlreadyExist != null)
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, null, "User with this phone number already exists", string.Empty);

            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    // spradzamy czy użytkownik istnieje w bazie
                    var existingUser = UserManager.Find(updateProfilModel.login, updateProfilModel.password);
                    if (existingUser != null)
                    {
                        XrmServiceContext svcContext = new XrmServiceContext(proxy);
                        IOrganizationService _proxy = proxy;

                        using (var tran = _session.BeginTransaction())
                        {
                            try
                            {
                                #region Azure user details

                                // dodajemy szczegóły użytkownika
                                var userDetail = _session.Query<Aspnetuserdetails>().Where(x => x.userid == existingUser.Id).FirstOrDefault();

                                // update danych w user detail
                                userDetail.useremail = updateProfilModel.companyEmail;
                                userDetail.username = updateProfilModel.name;
                                userDetail.usersurname = updateProfilModel.surname;

                                try
                                {
                                    _session.Update(userDetail);

                                }
                                catch (Exception)
                                {
                                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E033, string.Empty, string.Empty);
                                }

                                #endregion

                                #region Microsoft Dynamics Account

                                // produkt
                                var product = svcContext.ProductSet.Where(x => x.Id == new Guid("16E0FAD5-357B-E511-80F0-3863BB358FA8")).FirstOrDefault();

                                // sprawdzamy czy istnieją dane dla firmy
                                Guid cityCompanyId = new Guid();
                                var cityCompany = svcContext.new_miejscowoscSet.Where(x => x.new_name == updateProfilModel.companyCity).FirstOrDefault();
                                if (cityCompany != null)
                                {
                                    cityCompanyId = cityCompany.Id;
                                }
                                else
                                {
                                    // add new city
                                    new_miejscowosc newCity = new new_miejscowosc();
                                    newCity.new_name = updateProfilModel.companyCity;
                                    svcContext.AddObject(newCity);
                                    svcContext.SaveChanges();
                                    cityCompanyId = newCity.Id;
                                }

                                // sprawdzamy czy istnieje taka ulica
                                Guid streetCompanyId = new Guid();
                                var streetCompany = svcContext.new_adresSet.Where(x => x.new_name == updateProfilModel.companyStreet).FirstOrDefault();
                                if (streetCompany != null)
                                {
                                    streetCompanyId = streetCompany.Id;
                                }
                                else
                                {
                                    // add street
                                    new_adres newStreet = new new_adres();
                                    newStreet.new_name = updateProfilModel.companyStreet;
                                    svcContext.AddObject(newStreet);
                                    svcContext.SaveChanges();
                                    streetCompanyId = newStreet.Id;
                                }

                                // sprawdzamy czy istnieje taki kod pocztowy
                                Guid postalCodeCompanyId = new Guid();
                                var postalCodeCompany = svcContext.new_kodpocztowySet.Where(x => x.new_name == updateProfilModel.companyPostalCode).FirstOrDefault();
                                if (postalCodeCompany != null)
                                {
                                    postalCodeCompanyId = postalCodeCompany.Id;
                                }
                                else
                                {
                                    new_kodpocztowy newPostalCode = new new_kodpocztowy();
                                    newPostalCode.new_name = updateProfilModel.companyPostalCode;
                                    svcContext.AddObject(newPostalCode);
                                    svcContext.SaveChanges();
                                    postalCodeCompanyId = newPostalCode.Id;
                                }

                                // sprawdzamy czy istnieje numer
                                Guid companyStreetNr = new Guid();
                                var streetNrCompany = svcContext.new_numerblokuSet.Where(x => x.new_name == updateProfilModel.companyStreetNr).FirstOrDefault();
                                if (streetNrCompany != null)
                                {
                                    companyStreetNr = streetNrCompany.Id;
                                }
                                else
                                {
                                    new_numerbloku newStreetNr = new new_numerbloku();
                                    newStreetNr.new_name = updateProfilModel.companyStreetNr;
                                    svcContext.AddObject(newStreetNr);
                                    svcContext.SaveChanges();
                                    companyStreetNr = newStreetNr.Id;
                                }

                                // sprawdzamy czy istnieje państwo
                                Guid companyCountry = new Guid();
                                var countryCompany = svcContext.new_panstwoSet.Where(x => x.Id == updateProfilModel.countryId).FirstOrDefault();
                                if (countryCompany != null)
                                {
                                    companyCountry = countryCompany.Id;
                                }
                                else
                                {
                                    new_panstwo newCountry = new new_panstwo();
                                    newCountry.new_name = updateProfilModel.country;
                                    svcContext.AddObject(newCountry);
                                    svcContext.SaveChanges();
                                    companyCountry = newCountry.Id;
                                }

                                // subject
                                Guid subjectId = new Guid(updateProfilModel.companyServiceType);
                                CrmEntityReference subject = new CrmEntityReference { Id = subjectId, LogicalName = "subject" };

                                // add account
                                Account account = new Account();
                                account.Name = updateProfilModel.companyName;
                                account.new_Ulica = new EntityReference("new_ulica", streetCompanyId);
                                account.new_Miejscowo = new EntityReference("new_miejscowosc", cityCompanyId);
                                account.new_Numerbudynku = new EntityReference("new_numerbloku", companyStreetNr);
                                account.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeCompanyId);
                                account.new_NIP = updateProfilModel.companyNIP;
                                account.new_Pastwo = new EntityReference("new_panstwo", companyCountry);
                                account.new_Telefonkomrkowy = updateProfilModel.companyPhone;
                                account.PrimaryContactId = new EntityReference("contact", new Guid(userDetail.useridcrm));
                                account.new_Produkt = new EntityReference("product", new Guid("16E0FAD5-357B-E511-80F0-3863BB358FA8"));
                                account.new_Jednostkabiznesowa = new EntityReference("businessunit", new Guid("D4CBD43D-E24D-E111-91F8-1CC1DE6D1BD7"));
                                account.new_Ty = new OptionSetValue(100000003);
                                account.BusinessTypeCode = new OptionSetValue(100000001);
                                account.new_Statuskonta = new OptionSetValue(100000004);
                                account.new_Typkonta = new OptionSetValue(100000000);
                                account.EMailAddress1 = updateProfilModel.companyEmail;
                                account.new_Cennik = new EntityReference("pricelevel", new Guid("C31EE042-FC77-E511-80EB-3863BB35AF60"));
                                account.new_Typswiadczonychuslug = subject;
                                account.Description = updateProfilModel.companyDesc;

                                // saveorupdate account
                                try
                                {
                                    svcContext.AddObject(account);
                                    svcContext.SaveChanges();
                                }
                                catch (Exception)
                                {
                                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E052, string.Empty, string.Empty);
                                }

                                // dodanie notatki
                                Annotation annotation = new Annotation();
                                annotation.ObjectTypeCode = "account";
                                annotation.NoteText = updateProfilModel.companyDesc;
                                annotation.ObjectId = new EntityReference("account", account.Id);
                                svcContext.AddObject(annotation);
                                svcContext.SaveChanges();

                                #endregion     

                                #region Microsoft Dynamics Conntact

                                //update użytkownika w MD
                                ColumnSet cols = new ColumnSet(new String[] { "emailaddress1", "description", "new_klientkontaktid" });
                                Contact contact = (Contact)proxy.Retrieve("contact", new Guid(userDetail.useridcrm), cols);
                                contact.EMailAddress1 = updateProfilModel.companyEmail;
                                contact.Description = updateProfilModel.companyDesc;
                                contact.new_KlientkontaktId = new EntityReference("account", account.Id);

                                // update MD
                                try
                                {
                                    _proxy.Update(contact);
                                }
                                catch (Exception)
                                {
                                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E053, string.Empty, string.Empty);
                                }

                                #endregion

                                // commit trans
                                tran.Commit();

                                // response
                                return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, rm.GetString("UserProfilUpdate") + " " + userDetail.userid, string.Empty);
                            }
                            catch (Exception)
                            {
                                tran.Rollback();
                                throw;
                            }
                        }
                    }
                    else
                    {
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E032, rm.GetString("UserNoExistError"), string.Empty);
                    }
                }
            }
            catch (Exception)
            {
                throw;
            }
        }

        /// <summary>
        /// Pobranie kodu weryfikacyjnego
        /// </summary>
        /// <returns>new_kodweryfikacyjny</returns>
        public new_kodweryfikacyjny GetActualCodeVerification()
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                    x => x.new_Datawykorzystania == null
                    && (x.ModifiedOn == null || x.ModifiedOn.Value < DateTime.Now.AddHours(-3)) && x.new_Kodweryfikacyjny != null).OrderBy(x => x.CreatedOn).FirstOrDefault();

                if (codeVerification == null)
                {
                    codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                        x => x.new_Datawykorzystania != null
                        && (x.ModifiedOn == null || x.ModifiedOn.Value < DateTime.Now.AddHours(-3)) && x.new_Kodweryfikacyjny != null)
                        .OrderBy(x => x.CreatedOn).FirstOrDefault();
                }

                if (codeVerification == null)
                {
                    codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                        x => (x.ModifiedOn == null || x.ModifiedOn.Value < DateTime.Now.AddHours(-3)) && x.new_Kodweryfikacyjny != null)
                        .OrderBy(x => x.CreatedOn).FirstOrDefault();
                }

                if (codeVerification == null)
                {
                    codeVerification = svcContext.new_kodweryfikacyjnySet.Where(
                        x => x.new_Kodweryfikacyjny != null)
                        .OrderBy(x => x.CreatedOn).FirstOrDefault();
                }

                codeVerification.new_Datawykorzystania = null;
                svcContext.UpdateObject(codeVerification);
                svcContext.SaveChanges();

                return codeVerification;
            }
        }

        /// <summary>
        /// Check if SMS code is valid
        /// </summary>
        /// <param name="smsCode"></param>
        /// <returns></returns>
        public bool CheckVerificationCode(string smsCode)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                return svcContext.new_kodweryfikacyjnySet.Where(
                    x => x.new_Kodweryfikacyjny == smsCode && x.new_Datawykorzystania == null).FirstOrDefault() != null;
            }
        }

        /// <summary>
        /// Get countries
        /// </summary>
        /// <returns></returns>
        public List<CountryModel> GetCountries()
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                List<CountryModel> countryList = new List<CountryModel>();
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var counteries = svcContext.new_panstwoSet.Where(x => x.new_Udostepnij == true)
                    .Select(x => new { x.Id, x.new_name, x.new_KodPanstwa, numerKierunkowy = x.new_Prefix }).ToList();

                foreach (var item in counteries)
                {
                    CountryModel countryModel = new CountryModel()
                    {
                        id = item.Id,
                        name = item.new_name,
                        countryCode = item.new_KodPanstwa,
                        areaCode = item.numerKierunkowy != null ? item.numerKierunkowy.Name : string.Empty,
                    };

                    countryList.Add(countryModel);
                };

                countryList = countryList.OrderBy(x => x.name).ToList();

                    
                return countryList;
            }
        }

        /// <summary>
        /// Powiadom znajomych drogą SMS/Email
        /// </summary>
        /// <param name="contacts"></param>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public void RequestContacts(RequestContactModel contacts, Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                foreach (var item in contacts.contacts)
                {
                    Contact contact = new Contact();

                    if (!string.IsNullOrEmpty(item.phone))
                    {
                        var existContact = svcContext.ContactSet
                            .Where(x => x.new_Poleconyprzez != null && x.Telephone1 == item.phone).FirstOrDefault();

                        if (existContact != null)
                            continue;
                    }
                    if (!string.IsNullOrEmpty(item.email))
                    {
                        var existContact = svcContext.ContactSet
                            .Where(x => x.new_Poleconyprzez != null && x.EMailAddress1 == item.email).FirstOrDefault();

                        if (existContact != null)
                            continue;
                    }

                    contact.Telephone1 = item.phone;
                    contact.MobilePhone = item.phone;
                    contact.EMailAddress1 = item.email;
                    contact.FirstName = item.name;
                    contact.LastName = item.surname;
                    contact.new_Poleconyprzez = new EntityReference("contact", userCrmId);
                    contact.ShippingMethodCode = new OptionSetValue(int.Parse(item.notificationType));

                    svcContext.AddObject(contact);
                    svcContext.SaveChanges();
                }
            }
        }

        /// <summary>
        /// Rejestracja logowanie użytkownika w MD
        /// </summary>
        /// <param name="platform">nazwa systemu operacyjnego</param>
        /// <param name="userCrmId">id zalogowanego usera</param>
        /// <returns>ResponseModel</returns>
        public ResponseModel RegisterAuthInMD(string platform, Guid userCrmId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    List<string> response = new List<string>();

                    new_login Login = new new_login
                    {
                        new_name = "Logowanie",
                        new_Logowaniedo = new OptionSetValue(100000001),
                        new_Urzdzenie = new OptionSetValue(100000000),
                        new_Systemoperacyjny = new OptionSetValue(MapHelper.GetMobile(platform)),
                        new_Kontakt = new EntityReference("new_kontakt", userCrmId)
                    };

                    svcContext.AddObject(Login);
                    svcContext.SaveChanges();

                    // response
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, string.Empty, Login.Id.ToString(), string.Empty);
                }
            }
            catch (Exception)
            {
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E035, string.Empty, string.Empty);
            }
        }

        /// <summary>
        /// Pobieramy listę typów usług bez podania grupy usług
        /// </summary>
        /// <returns>Lista obiektów GroupServiceModel</returns>
        public List<ServiceIdModel> GetAllTypesServices(CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);


                IOrganizationService _proxy = proxy;

                Guid subjectId = new Guid("E43D2DF3-DA6D-E511-80EA-3863BB35AF60");

                // pobieramy listę tematów
                var groupListId = svcContext.SubjectSet.Where(x => x.ParentSubject.Id == subjectId).Select(x => x.Id).ToList();

                // pobieramy listę tematów
                List<ServiceIdModel> groupServicesList = new List<ServiceIdModel>();
                ServiceIdModel groupServiceModel = new ServiceIdModel();

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in groupListId)
                {
                    var subjectList = (from itemSubject in svcContext.SubjectSet

                                       where itemSubject.ParentSubject.Id == item
                                       select new
                                       {
                                           itemSubject.Id,
                                           itemSubject.Title
                                       }).ToList();

                    // add elements
                    for (var i = 0; i < subjectList.Count; i++)
                    {
                        string translation = null;
                        translation = translations.Where(x => x.Id == subjectList[i].Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                        groupServiceModel = new ServiceIdModel()
                        {
                            serviceId = subjectList[i].Id,
                            name = translation == null ? subjectList[i].Title : translation
                        };
                        groupServicesList.Add(groupServiceModel);
                    }
                }

                return groupServicesList;
            }
        }

        public void InsertContact(List<ContactModel> contacts, Guid ServiceId)
        {

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                var countries = svcContext.new_panstwoSet
                                       .Select(x => new { Id = x.Id, Prefix = x.new_Prefix == null ? null : x.new_Prefix.Name, x.new_KodPanstwa, PriceLevelId = x.new_cennik == null ? Guid.Empty : x.new_cennik.Id })
                                       .ToList();
                contacts.ForEach(item =>
                {
                    var isExist = svcContext.ContactSet.Where(x => x.MobilePhone == item.phone).FirstOrDefault();
                    if (isExist == null)
                    {
                        Contact contact = new Contact();
                        contact.MiddleName = "";
                        contact.Telephone1 = item.phone;
                        contact.MobilePhone = item.phone;
                        contact.new_KodweryfikacjiSMS = null;
                        contact.FirstName = item.name.Substring(0, item.name.Length < 50 ? item.name.Length : 49);
                        contact.LastName = item.name.Substring(0, item.name.Length < 50 ? item.name.Length : 49);
                        contact.new_latGeo = item.lat;
                        contact.new_lngGeo = item.lng;
                        Guid streetId = new Guid();
                        var street = svcContext.new_adresSet.Where(x => x.new_name == item.street && x.new_name != null).FirstOrDefault();
                        if (street != null)
                        {
                            streetId = street.Id;
                            contact.new_Ulica = new EntityReference("new_adres", streetId);

                        }
                        else
                        {
                            // add street
                            if (!string.IsNullOrEmpty(item.street))
                            {
                                new_adres newStreet = new new_adres();
                                newStreet.new_name = item.street;
                                svcContext.AddObject(newStreet);
                                svcContext.SaveChanges();
                                streetId = newStreet.Id;
                                contact.new_Ulica = new EntityReference("new_adres", streetId);
                            }
                        }


                        Guid postalCodeId;
                        var postalCode = svcContext.new_kodpocztowySet.Where(x => x.new_name == item.postalCode && x.new_name!=null).FirstOrDefault();
                        if (postalCode != null)
                        {
                            postalCodeId = postalCode.Id;
                            contact.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);

                        }
                        else
                        {
                            if (!string.IsNullOrEmpty(item.postalCode))
                            {
                                new_kodpocztowy newPostalCode = new new_kodpocztowy();
                                newPostalCode.new_name = item.postalCode;
                                svcContext.AddObject(newPostalCode);
                                svcContext.SaveChanges();
                                postalCodeId = newPostalCode.Id;
                                contact.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId);
                            }
                        }
                        //contact.CreatedBy = new EntityReference("wfjdg")
                        //contact.new_Poleconyprzez = new EntityReference("contact", item.userCrmId);
                        Guid countryId = new Guid();
                        foreach (var item1 in countries)
                        {
                            if (item1.Prefix != null && item.phone.Contains(item1.Prefix))
                            {
                                countryId = item1.Id;
                                break;
                            }
                        }
                      
                        contact.new_Kraj = new EntityReference("new_panstwo", countryId);
                        //contact.EMailAddress1 = "rohit@technocodz.com";
                        if (countryId != Guid.Empty)
                        {
                           
                            svcContext.AddObject(contact);
                            svcContext.SaveChanges();

                            var newProvidedService = new new_swiadczona_usuga
                            {
                                new_Klient = new EntityReference(Contact.EntityLogicalName, contact.Id),
                                new_swiadczona_usluga = new EntityReference(new_swiadczona_usuga.EntityLogicalName, ServiceId)
                            };
                            svcContext.AddObject(newProvidedService);
                        }
                    }
                });
            }
        }
        /// <summary>
        /// Updates and qualifies an existing CRM Lead after the mobile registration has
        /// completed successfully. Ambiguous matches are deliberately left open.
        /// </summary>
        private void TryQualifyRegisteredLead(OrganizationService service, string email, string phone, string city, string country)
        {
            try
            {
                var filter = new FilterExpression(LogicalOperator.Or);
                if (!string.IsNullOrWhiteSpace(email))
                    filter.AddCondition("emailaddress1", ConditionOperator.Equal, email.Trim());
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    filter.AddCondition("mobilephone", ConditionOperator.Equal, phone.Trim());
                    filter.AddCondition("telephone1", ConditionOperator.Equal, phone.Trim());
                }

                if (filter.Conditions.Count == 0)
                    return;

                var query = new QueryExpression("lead")
                {
                    ColumnSet = new ColumnSet("leadid", "statecode", "statuscode"),
                    TopCount = 2
                };
                query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
                query.Criteria.AddFilter(filter);

                var matches = service.RetrieveMultiple(query).Entities;
                if (matches.Count != 1)
                {
                    if (matches.Count > 1)
                        Trace.TraceWarning("Mobile registration matched multiple open CRM Leads; none were qualified.");
                    return;
                }

                var lead = matches[0];
                if (!string.IsNullOrWhiteSpace(city))
                    lead["address1_city"] = city.Trim();
                if (!string.IsNullOrWhiteSpace(country))
                    lead["address1_country"] = country.Trim();
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    lead["mobilephone"] = phone.Trim();
                    lead["telephone1"] = phone.Trim();
                }

                service.Update(lead);
                service.Execute(new QualifyLeadRequest
                {
                    LeadId = new EntityReference("lead", lead.Id),
                    Status = new OptionSetValue(3), // Standard Dynamics CRM Lead status reason: Qualified.
                    CreateAccount = false,
                    CreateContact = false,
                    CreateOpportunity = false
                });
            }
            catch (Exception ex)
            {
                // Do not undo a completed app registration if CRM Lead qualification fails.
                Trace.TraceError("CRM Lead qualification after mobile registration failed: " + ex.Message);
            }
        }

    }
}