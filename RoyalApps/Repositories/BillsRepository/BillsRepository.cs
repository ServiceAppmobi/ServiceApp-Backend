using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;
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
    using DotNet.Highcharts;
    using DotNet.Highcharts.Options;
    using DotNet.Highcharts.Enums;
    using Microsoft.Xrm.Sdk.Query;
    using System.Reflection;
    using Microsoft.Xrm.Sdk;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class BillsRepository : BaseRepository, IBillsRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        //Inicjalizacja repozytorium
        public BillsRepository(ISession session)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region Saldo

        /// <summary>
        /// Pobranie wszystkiech wystawionych czynszów zalogowanego użytkownika
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="userPackageNarrow">dostępny pakiet</param>
        /// <returns>Lista obiektów new_czynsz</returns>
        public IList<new_czynsz> UserInstallments(SessionContainer sessionContainer, DateTime userPackageNarrow)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var userInfo = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                    Guid userIdCrm = new Guid(userInfo.useridcrm);
                    var userCrmInfo = svcContext.ContactSet.Where(x => x.Id == userIdCrm).FirstOrDefault();
                    List<new_czynsz> list = new List<new_czynsz>();

                    if (userCrmInfo.new_Lokal != null)
                    {
                        list = svcContext.new_czynszSet.Where(x => x.new_Lokal1.Id == userCrmInfo.new_Lokal.Id && x.CreatedOn >= userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList<new_czynsz>();
                    }

                    return list;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Wyliczenie salda zalogowanego użytkownika
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>decimal</returns>
        public decimal? UserBalance(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var userInfo = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                    Guid userIdCrm = new Guid(userInfo.useridcrm);

                    using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                    {
                        var balance = svcContext.ContactSet.Where(x => x.Id == userIdCrm).Select(x => x.new_Saldo).FirstOrDefault();
                        return balance == null ? 0 : balance.Value * -1;
                    }
                }
            }
            catch (Exception)
            {
                throw;
            }
        }

        /// <summary>
        /// Update statusu zapłaconego rachunku
        /// </summary>
        /// <param name="amount">kwota</param>
        /// <param name="loggedUserId">id zalogowanego użytkownika</param>
        /// <param name="rentId">id rachunku</param>
        /// <returns>bool</returns>
        public bool AddNewPayment(string amount, string loggedUserId, string rentId)
        {
            try
            {
                if (amount != null)
                {
                    SystemUser systemUser = new SystemUser();
                    CrmServiceClient connection = Connection;

                    using (OrganizationService proxy = new OrganizationService(connection))
                    {
                        XrmServiceContext svcContext = new XrmServiceContext(proxy);
                        var rentIdGuid = new Guid(rentId);
                        var rentInfo = svcContext.new_czynszSet.Where(x => x.Id == rentIdGuid).Select(x => new { x.new_Lokal1 }).FirstOrDefault();
                        var userInfo = _session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).FirstOrDefault();
                        Guid userCommunityId = new Guid(userInfo.usercommunityid);
                        Guid userCrmId = new Guid(userInfo.useridcrm);
                        new_wplatyzaliczkiczynszowej payment = new new_wplatyzaliczkiczynszowej();
                        payment.new_Kwotawplaty = Convert.ToDecimal(amount) / 100;
                        CrmEntityReference client = new CrmEntityReference
                        {
                            Id = userCommunityId
                        };
                        payment.new_Klient = client;
                        CrmEntityReference name = new CrmEntityReference
                        {
                            Id = userCrmId
                        };
                        payment.new_Nazwisko = name;
                        payment.new_Datauregulowania = DateTime.Now;
                        CrmEntityReference flat = new CrmEntityReference
                        {
                            Id = rentInfo.new_Lokal1.Id
                        };
                        payment.new_Lokal = flat;

                        proxy.Create(payment);
                    }
                }

                return true;
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>
        /// Pobranie szczegółów danego rachunku
        /// </summary>
        /// <param name="id">szczegóły płatności</param>
        /// <returns>new_czynsz</returns>
        public new_czynsz PaymentDetails(string id)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid guidId = new Guid(id);

                    var bill = svcContext.new_czynszSet.Where(x => x.Id == guidId).ToList<new_czynsz>().FirstOrDefault();

                    return bill;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Pobranie id sprzedawcy dla wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>string</returns>
        public string GetCommunityMerchantId(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var userCommunity = _session.Query<Aspnetuserdetails>().Where(x => x.userid == sessionContainer.UserDetails.userid).FirstOrDefault();
                    if (userCommunity.usercommunityid != null)
                    {
                        Guid userCommunityIdCrm = new Guid(userCommunity.usercommunityid);
                        var merchantId = svcContext.AccountSet.Where(x => x.AccountId == userCommunityIdCrm).Select(x => x.new_p24_merchant_id).FirstOrDefault();

                        return merchantId;
                    }
                    else
                        return null;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Wykres salda dla lokatora
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="userPackageNarrow">dostępny pakiet</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateBalanceDiagram(SessionContainer sessionContainer, DateTime userPackageNarrow)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var query = svcContext.new_czynszSet.Where(x => x.new_Lokal1.Id == sessionContainer.Contact[0].new_Lokal.Id && x.CreatedOn >= userPackageNarrow).OrderBy(x => x.CreatedOn).ToList<new_czynsz>();

                    List<string> charTitles = new List<string>();

                    // wyliczenie nowej wilkości tablicy i sprawdzenia ilości dostępnych miesięcy
                    DateTime dayNow = DateTime.Now;
                    var count = (dayNow.Year - userPackageNarrow.Year) * 12 + dayNow.Month - userPackageNarrow.Month;

                    object[] charSeries1 = new object[count];
                    object[] charSeries2 = new object[count];
                    object[] charSeries3 = new object[count];
                    object[] charSeries4 = new object[count];
                    object[] charSeries5 = new object[count];
                    object[] charSeries6 = new object[count];
                    object[] charSeries7 = new object[count];
                    object[] charSeries8 = new object[count];
                    object[] charSeries9 = new object[count];
                    object[] charSeries10 = new object[count];
                    object[] charSeries11 = new object[count];
                    object[] charSeries12 = new object[count];
                    object[] charSeries13 = new object[count];
                    object[] charSeries14 = new object[count];
                    object[] charSeries15 = new object[count];
                    object[] charSeries16 = new object[count];

                    // licznik
                    int i = 0;

                    decimal? sumCentralneogrzewanie = 0;
                    decimal? sumFunduszremontowy = 0;
                    decimal? sumPodatkiioplatypubliczne = 0;
                    decimal? sumPracemodernizacyjne = 0;
                    decimal? sumUbezpieczeniebudynku = 0;
                    decimal? sumAdministrowanie = 0;
                    decimal? sumUtrzymanieczystosci = 0;
                    decimal? sumNaprawyikonserwacje = 0;
                    decimal? sumWynagrodzenieZarzadu = 0;
                    decimal? sumEnergiaelektryczna = 0;
                    decimal? sumPodgrzaniewody = 0;
                    decimal? sumWodaiscieki = 0;
                    decimal? sumOdprowadzeniesciekow = 0;
                    decimal? sumWywozsmieci = 0;
                    decimal? sumOchrona = 0;
                    decimal? sumInnekoszty = 0;

                    // data pośrednia
                    var pastDate = "";

                    // przypisujemy wartosci do utworoznej tablicy
                    foreach (var item in query)
                    {
                        if (i < count)
                        {
                            DateTime dateOnly = Convert.ToDateTime(item.CreatedOn);
                            var actualDate = dateOnly.ToString("yyyy-MM");

                            sumCentralneogrzewanie = sumCentralneogrzewanie + item.new_Centralneogrzewanie;
                            charSeries1.SetValue(sumCentralneogrzewanie, i);

                            sumFunduszremontowy = sumFunduszremontowy + item.new_Funduszremontowy;
                            charSeries2.SetValue(sumFunduszremontowy, i);

                            sumPodatkiioplatypubliczne = sumPodatkiioplatypubliczne + item.new_Podatkiioplatypubliczne;
                            charSeries3.SetValue(sumPodatkiioplatypubliczne, i);

                            sumPracemodernizacyjne = sumPracemodernizacyjne + item.new_Pracemodernizacyjne;
                            charSeries4.SetValue(sumPracemodernizacyjne, i);

                            sumUbezpieczeniebudynku = sumUbezpieczeniebudynku + item.new_Ubezpieczeniebudynku;
                            charSeries5.SetValue(sumUbezpieczeniebudynku, i);

                            sumAdministrowanie = sumAdministrowanie + item.new_Administrowanie;
                            charSeries6.SetValue(item.new_Administrowanie, i);

                            sumUtrzymanieczystosci = sumUtrzymanieczystosci + item.new_Utrzymanieczystosci;
                            charSeries7.SetValue(sumUtrzymanieczystosci, i);

                            sumNaprawyikonserwacje = sumNaprawyikonserwacje + item.new_Naprawyikonserwacje;
                            charSeries8.SetValue(sumNaprawyikonserwacje, i);

                            sumWynagrodzenieZarzadu = sumWynagrodzenieZarzadu + item.new_WynagrodzenieZarzadu;
                            charSeries9.SetValue(sumWynagrodzenieZarzadu, i);

                            sumEnergiaelektryczna = sumEnergiaelektryczna + item.new_Energiaelektryczna;
                            charSeries10.SetValue(sumEnergiaelektryczna, i);

                            sumPodgrzaniewody = sumPodgrzaniewody + item.new_Podgrzaniewody;
                            charSeries11.SetValue(sumPodgrzaniewody, i);

                            sumWodaiscieki = sumWodaiscieki + item.new_Wodaiscieki;
                            charSeries12.SetValue(sumWodaiscieki, i);

                            sumOdprowadzeniesciekow = sumOdprowadzeniesciekow + item.new_Odprowadzeniesciekow;
                            charSeries13.SetValue(sumOdprowadzeniesciekow, i);

                            sumWywozsmieci = sumWywozsmieci + item.new_Wywozsmieci;
                            charSeries14.SetValue(sumWywozsmieci, i);

                            sumOchrona = sumOchrona + item.new_Ochrona;
                            charSeries15.SetValue(sumOchrona, i);

                            sumInnekoszty = sumInnekoszty + item.new_Innekoszty;
                            charSeries16.SetValue(sumInnekoszty, i);

                            if (pastDate != actualDate)
                            {
                                charTitles.Add(actualDate);

                                sumCentralneogrzewanie = 0;
                                sumFunduszremontowy = 0;
                                sumPodatkiioplatypubliczne = 0;
                                sumPracemodernizacyjne = 0;
                                sumUbezpieczeniebudynku = 0;
                                sumAdministrowanie = 0;
                                sumUtrzymanieczystosci = 0;
                                sumNaprawyikonserwacje = 0;
                                sumWynagrodzenieZarzadu = 0;
                                sumEnergiaelektryczna = 0;
                                sumPodgrzaniewody = 0;
                                sumWodaiscieki = 0;
                                sumOdprowadzeniesciekow = 0;
                                sumWywozsmieci = 0;
                                sumOchrona = 0;
                                sumInnekoszty = 0;

                                i++;
                            }

                            pastDate = actualDate;
                        }
                    }
                    var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                    Highcharts chart = new Highcharts("chart")
                            .InitChart(new Chart { Type = ChartTypes.Line })
                            .SetTitle(new Title { Text = rm.GetString("DetailsBalance") })
                            .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                            .SetXAxis(new XAxis { Categories = charTitles.ToArray<string>() })
                            .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                            .SetSeries(new[]
                        {
                            new Series { Name = rm.GetString("CentralHeating"), Data = new DotNet.Highcharts.Helpers.Data(charSeries1) },
                            new Series { Name = rm.GetString("RepairFund"), Data = new DotNet.Highcharts.Helpers.Data(charSeries2) },
                            new Series { Name = rm.GetString("TaxesPublicFees"), Data = new DotNet.Highcharts.Helpers.Data(charSeries3) },
                            new Series { Name = rm.GetString("ModernizationWorks"), Data = new DotNet.Highcharts.Helpers.Data(charSeries4) },
                            new Series { Name = rm.GetString("BuildingInsurance"), Data = new DotNet.Highcharts.Helpers.Data(charSeries5) },
                            new Series { Name = rm.GetString("Administration"), Data = new DotNet.Highcharts.Helpers.Data(charSeries6) },
                            new Series { Name = rm.GetString("MaintenanceCleanliness"), Data = new DotNet.Highcharts.Helpers.Data(charSeries7) },
                            new Series { Name = rm.GetString("RepairMaintenance"), Data = new DotNet.Highcharts.Helpers.Data(charSeries8) },
                            new Series { Name = rm.GetString("RemunerationBoard"), Data = new DotNet.Highcharts.Helpers.Data(charSeries9) },
                            new Series { Name = rm.GetString("Electricity"), Data = new DotNet.Highcharts.Helpers.Data(charSeries10) },
                            new Series { Name = rm.GetString("WaterHeating"), Data = new DotNet.Highcharts.Helpers.Data(charSeries11) },
                            new Series { Name = rm.GetString("Water"), Data = new DotNet.Highcharts.Helpers.Data(charSeries12) },
                            new Series { Name = rm.GetString("DrainImpurity"), Data = new DotNet.Highcharts.Helpers.Data(charSeries13) },
                            new Series { Name = rm.GetString("GarbageDisposal"), Data = new DotNet.Highcharts.Helpers.Data(charSeries14) },
                            new Series { Name = rm.GetString("Protection"), Data = new DotNet.Highcharts.Helpers.Data(charSeries15) },
                            new Series { Name = rm.GetString("OtherCosts"), Data = new DotNet.Highcharts.Helpers.Data(charSeries16) }
                        });

                    return chart;
                }
            }
            catch (Exception ex)
            {

                throw;
            }
        }

        #endregion

        #region Czynsz

        /// <summary>
        /// Wykres czynszu
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="userPackageNarrow">dostępne pakieety</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateFirstDiagram(SessionContainer sessionContainer, DateTime userPackageNarrow)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var query = svcContext.new_czynszSet.Where(x => x.new_Lokal1.Id == sessionContainer.Contact[0].new_Lokal.Id && x.CreatedOn >= userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList<new_czynsz>();

                    if (query.Count > 0)
                    {
                        List<string> charTitles = new List<string>();
                        object[] charSeries1 = new object[query.Count];
                        object[] charSeries2 = new object[query.Count];

                        //licznik
                        int i = 0;
                        //przypisujemy wartosci do utworoznej tablicy
                        foreach (var item in query)
                        {
                            charSeries1.SetValue(item.new_Kwotarachunku, i);
                            if (item.new_Kwotawplaty != null)
                            {
                                charSeries2.SetValue(item.new_Kwotawplaty, i);
                            }
                            else
                            {
                                charSeries2.SetValue(0, i);
                            }
                            charTitles.Add(item.CreatedOn.ToString().Substring(0, 10));
                            i++;
                        }
                        var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                        Highcharts chart = new Highcharts("chart")
                             .InitChart(new Chart { Type = ChartTypes.Column })
                             .SetTitle(new Title { Text = rm.GetString("PaymentRent") })
                             .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                             .SetXAxis(new XAxis { Categories = charTitles.ToArray<string>() })
                             .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                             .SetSeries(new[]
                            {
                                new Series { Name = rm.GetString("AmountToPay"), Data = new DotNet.Highcharts.Helpers.Data(charSeries1) },
                                new Series { Name = rm.GetString("AmountPaid"), Data = new DotNet.Highcharts.Helpers.Data(charSeries2) }
                            });
                        return chart;
                    }
                    else
                    {
                        var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                        Highcharts chart = new Highcharts("chart")
                             .InitChart(new Chart { Type = ChartTypes.Column })
                             .SetTitle(new Title { Text = rm.GetString("PaymentRent") })
                             .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                             .SetXAxis(new XAxis { Categories = new[] { DateTime.Now.Date.ToShortDateString() } })
                             .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                             .SetSeries(new Series[]
                             {
                                    new Series() { Name = rm.GetString("AmountToPay"), Data = null},
                                    new Series() { Name = rm.GetString("AmountPaid"), Data = null}

                             });
                        return chart;
                    }
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Update statusu zapłaconego rachunku
        /// </summary>
        /// <param name="billId">Id rachunku</param>
        /// <returns>bool</returns>
        public bool UpdateBillStatus(string billId)
        {
            try
            {
                if (billId != null)
                {
                    SystemUser systemUser = new SystemUser();
                    CrmServiceClient connection = Connection;

                    using (OrganizationService proxy = new OrganizationService(connection))
                    {
                        XrmServiceContext svcContext = new XrmServiceContext(proxy);

                        ColumnSet cols = new ColumnSet(
                                new String[] { "new_statusrachunku" });
                        new_czynsz bill = (new_czynsz)proxy.Retrieve("new_czynsz", new Guid(billId), cols);
                        bill.new_Statusrachunku.Value = 100000004;
                        proxy.Update(bill);
                    }
                }

                return true;
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>       
        /// Update zapłaconych rachunków dla usera
        /// </summary>
        /// <param name="userId">Id użytkownika</param>
        /// <returns>bool</returns>
        public bool UpdateBillStatusForUser(string userId)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var userInfo = _session.Query<Aspnetuserdetails>().Where(x => x.userid == userId).FirstOrDefault();
                    Guid userIdCrm = new Guid(userInfo.useridcrm);
                    var userCrmInfo = svcContext.ContactSet.Where(x => x.Id == userIdCrm).FirstOrDefault();

                    //zmiana po nowym mapowaniu 2014-08-19
                    var list = svcContext.new_czynszSet.Where(x => x.new_Lokal1 == userCrmInfo.new_Lokal).Select(x => x.new_czynszId).ToList<Guid?>();

                    foreach (var billItem in list)
                    {
                        var test = billItem.ToString();
                        ColumnSet cols = new ColumnSet(
                                new String[] { "new_statusrachunku" });
                        new_czynsz bill = (new_czynsz)proxy.Retrieve("new_czynsz", new Guid(test), cols);
                        bill.new_Statusrachunku.Value = 100000004;
                        proxy.Update(bill);
                    }
                }
                return true;
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        #endregion

        #region Rejestracja odczytu i wydruku czynszu w MD

        /// <summary>
        /// Rejestracja kliknięcia szczegółów czynszu w MD
        /// </summary>
        /// <param name="sessionContainer">sesjs</param>
        /// <param name="rent">czynsz</param>
        public void RegistrationShowRentToMD(SessionContainer sessionContainer, new_czynsz rent)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_Odczyt Odczyt = new new_Odczyt
                    {
                        new_name = "Zaliczka czynszowa",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000000),
                        new_Numer = rent.new_Wystawcadokumentu.Name
                    };

                    svcContext.AddObject(Odczyt);
                    svcContext.SaveChanges();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Rejestracja kliknięcia drukowania czynszu w MD
        /// </summary>
        /// <param name="sessionContainer">sesjs</param>
        /// <param name="rent">czynsz</param>
        public void RegistrationPrintRentToMD(SessionContainer sessionContainer, new_czynsz rent)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_wydruk Print = new new_wydruk
                    {
                        new_name = "Zaliczka czynszowa",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000000),
                        new_Datautworzeniadokumentu = DateTime.Now,
                        new_Numer = rent.new_Wystawcadokumentu.Name
                    };

                    svcContext.AddObject(Print);
                    svcContext.SaveChanges();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion
    }
}