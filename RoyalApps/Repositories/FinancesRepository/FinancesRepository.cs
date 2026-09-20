using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;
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
using RoyalApps.Helpers;
using DotNet.Highcharts.Options;
using DotNet.Highcharts.Enums;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using RoyalApps.ViewModels.FinancesViewModels;
using Microsoft.Xrm.Sdk;
using System.Resources;
using System.Reflection;
using RoyalApps.Areas.api.Repositories;
using Microsoft.Xrm.Tooling.Connector;

namespace RoyalApps.Repositories
{
    public class FinancesRepository : BaseRepository, IFinancesRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private readonly IHomeRepository homeRepository;
        private UserManager<ApplicationUser> UserManager;

        //Resources
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        //Inicjalizacja repozytorium
        public FinancesRepository(ISession session, IHomeRepository homeRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _session = session;
            this.homeRepository = homeRepository;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region Bilans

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

                    // faktury
                    var queryInvoice = svcContext.InvoiceSet.Where(x => x.CustomerId.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();

                    // rachunki
                    var queryBills = svcContext.new_fakturawprowadzanieSet.Where(x => x.new_WprowadzonedokumentyId.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();

                    // wypłaty 
                    var queryIncomes = svcContext.new_wplatyzaliczkiczynszowejSet.Where(x => x.new_Platnoscdla.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();


                    // wyliczenie nowej wilkości tablicy i sprawdzenia ilości dostępnych miesięcy
                    DateTime dayNow = DateTime.Now;
                    var count = ((dayNow.Year - userPackageNarrow.Year) * 12 + dayNow.Month - userPackageNarrow.Month)+1;

                    List<string> charTitles = new List<string>();
                    for (int j = 0; j < count; j++)
                    {
                        var actualDate = userPackageNarrow.ToString("yyyy-MM");
                        userPackageNarrow = userPackageNarrow.AddMonths(+1);
                        charTitles.Add(actualDate);
                    }

                    object[] charSeries1 = new object[count];
                    object[] charSeries2 = new object[count];
                    object[] charSeries3 = new object[count];

                    // zmienene
                    decimal? sumInvoice = 0;
                    decimal? sumBills = 0;
                    decimal? sumIncomes = 0;

                    //// data pośrednia
                    var pastDate = "";

                    // Invoice
                    int i = 0;
                    foreach (var item in queryInvoice)
                    {
                        if (i < count)
                        {
                            if (item.new_Cena != null)
                            {
                                DateTime dateOnly = Convert.ToDateTime(item.CreatedOn);
                                var actualDate = dateOnly.ToString("yyyy-MM");

                                item.new_Cena = item.new_Cena.Replace(".", ",");
                                sumInvoice = sumInvoice + Convert.ToDecimal(item.new_Cena);
                                charSeries1.SetValue(sumInvoice, i);

                                if (pastDate != actualDate)
                                {
                                    sumInvoice = 0;
                                    i++;
                                }

                                pastDate = actualDate;
                            }
                        }
                    }

                    // Bills
                    i = 0;
                    foreach (var item in queryBills)
                    {
                        if (i < count)
                        {
                            if (item.new_cznakwota != null)
                            {
                                DateTime dateOnly = Convert.ToDateTime(item.CreatedOn);
                                var actualDate = dateOnly.ToString("yyyy-MM");

                                sumBills = sumBills + item.new_cznakwota;
                                charSeries2.SetValue(sumBills, i);

                                if (pastDate != actualDate)
                                {
                                    sumBills = 0;
                                    i++;
                                }

                                pastDate = actualDate;
                            }
                        }
                    }

                    // Bills
                    i = 0;
                    foreach (var item in queryIncomes)
                    {
                        if (i < count)
                        {
                            if (item.new_Kwotawplaty != null)
                            {
                                DateTime dateOnly = Convert.ToDateTime(item.CreatedOn);
                                var actualDate = dateOnly.ToString("yyyy-MM");

                                sumIncomes = sumIncomes + item.new_Kwotawplaty;
                                charSeries3.SetValue(sumIncomes, i);

                                if (pastDate != actualDate)
                                {
                                    sumIncomes = 0;
                                    i++;
                                }

                                pastDate = actualDate;
                            }
                        }
                    }
                    var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                    Highcharts chart = new Highcharts("chart")
                            .InitChart(new Chart { Type = ChartTypes.Column })
                            .SetTitle(new Title { Text = rm.GetString("DetailsBalance") })
                            .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                            .SetXAxis(new XAxis { Categories = charTitles.ToArray<string>() })
                            .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                            .SetSeries(new[]
                        {
                            new Series { Name = rm.GetString("Invoice"), Data = new DotNet.Highcharts.Helpers.Data(charSeries1) },
                            new Series { Name = rm.GetString("Accounts"), Data = new DotNet.Highcharts.Helpers.Data(charSeries2) },
                            new Series { Name = rm.GetString("Payments"), Data = new DotNet.Highcharts.Helpers.Data(charSeries3) }
                        });

                    return chart;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region Zaliczki czynszowe

        /// <summary>
        /// Pobieranie czynszów dla wybranej wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów new_czynsz</returns>
        public IList<new_czynsz> GetRentByCommunity(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    return svcContext.new_czynszSet.Where(x => x.new_Wystawcadokumentu.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// zwraca wykres dla czynszu
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateRentDiagram(SessionContainer sessionContainer)
        {
            try
            {
                var rentList = GetRentByCommunity(sessionContainer);

                IList<ChartModel<decimal>> monthsList = new List<ChartModel<decimal>>();
                foreach (var rent in rentList)
                {
                    if (monthsList.Where(x => x.YearMonth.Year == rent.CreatedOn.Value.Year && x.YearMonth.Month == rent.CreatedOn.Value.Month).Count() == 0)
                    {
                        ChartModel<decimal> forRent = new ChartModel<decimal>();
                        forRent.YearMonth = new DateTime(rent.CreatedOn.Value.Year, rent.CreatedOn.Value.Month, 1);
                        forRent.Data = rent.new_Sumalaczna.Value;
                        forRent.YearMonthName = rent.CreatedOn.Value.Year.ToString() + "." + rent.CreatedOn.Value.Month.ToString("D2");
                        monthsList.Add(forRent);
                    }
                    else
                    {
                        var exactMonth = monthsList.Where(x => x.YearMonth.Year == rent.CreatedOn.Value.Year && x.YearMonth.Month == rent.CreatedOn.Value.Month).FirstOrDefault();
                        exactMonth.Data += rent.new_Sumalaczna.Value;
                    }
                }

                var orderedMonthsList = monthsList.OrderByDescending(x => x.YearMonth);
                var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                Highcharts chart = new Highcharts("rent_chart")
                    .InitChart(new Chart { Type = ChartTypes.Column })
                    .SetTitle(new Title { Text = rm.GetString("AmountAdvanceRent") })
                    .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                    .SetXAxis(new XAxis { Categories = orderedMonthsList.Select(x => x.YearMonthName).ToArray() })
                    .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                    .SetSeries(new[]
                    {
                        new Series { Name = rm.GetString("MonthDateCreation"), Data = new DotNet.Highcharts.Helpers.Data(orderedMonthsList.Select(x => x.Data).Cast<object>().ToArray()) }
                    });

                return chart;
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion 

        #region Wpłaty

        /// <summary>
        /// Pobranie wpłat dla wybranej wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów new_wplatyzaliczkiczynszowej</returns>
        public IList<new_wplatyzaliczkiczynszowej> GetIncomesByCommunity(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    return svcContext.new_wplatyzaliczkiczynszowejSet.Where(x => x.new_Platnoscdla.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// zwraca wykres dla wpłat
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateIncomesDiagram(SessionContainer sessionContainer)
        {
            try
            {
                var incomesList = GetIncomesByCommunity(sessionContainer);

                IList<ChartModel<decimal>> monthsList = new List<ChartModel<decimal>>();
                foreach (var income in incomesList)
                {
                    if (monthsList.Where(x => x.YearMonth.Year == income.CreatedOn.Value.Year && x.YearMonth.Month == income.CreatedOn.Value.Month).Count() == 0)
                    {
                        ChartModel<decimal> forincome = new ChartModel<decimal>();
                        forincome.YearMonth = new DateTime(income.CreatedOn.Value.Year, income.CreatedOn.Value.Month, 1);
                        forincome.Data = income.new_Kwotawplaty.Value;
                        forincome.YearMonthName = income.CreatedOn.Value.Year.ToString() + "." + income.CreatedOn.Value.Month.ToString("D2");
                        monthsList.Add(forincome);
                    }
                    else
                    {
                        var exactMonth = monthsList.Where(x => x.YearMonth.Year == income.CreatedOn.Value.Year && x.YearMonth.Month == income.CreatedOn.Value.Month).FirstOrDefault();
                        exactMonth.Data += income.new_Kwotawplaty.Value;
                    }
                }

                var orderedMonthsList = monthsList.OrderByDescending(x => x.YearMonth);
                var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                Highcharts chart = new Highcharts("incomes_chart")
                    .InitChart(new Chart { Type = ChartTypes.Column })
                    .SetTitle(new Title { Text = rm.GetString("SumAdvancePaymentsTenants") })
                    .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount")+": {point.y} " + currency + "</b>" })
                    .SetXAxis(new XAxis { Categories = orderedMonthsList.Select(x => x.YearMonthName).ToArray() })
                    .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                    .SetSeries(new[]
                    {
                        new Series { Name = rm.GetString("MonthDateCreation"), Data = new DotNet.Highcharts.Helpers.Data(orderedMonthsList.Select(x => x.Data).Cast<object>().ToArray()) }
                    });

                return chart;
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Rachunek

        /// <summary>
        /// Pobranie rachunków dla wybranej wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów new_fakturawprowadzanie</returns>
        public IList<new_fakturawprowadzanie> GetBillsByCommunity(SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    return svcContext.new_fakturawprowadzanieSet.Where(x => x.new_WprowadzonedokumentyId.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// zwraca diagram dla rachunków
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateBillsDiagram(SessionContainer sessionContainer)
        {
            try
            {
                var billsList = GetBillsByCommunity(sessionContainer);

                IList<ChartModel<decimal>> monthsList = new List<ChartModel<decimal>>();
                foreach (var bill in billsList)
                {
                    if (monthsList.Where(x => x.YearMonth.Year == bill.CreatedOn.Value.Year && x.YearMonth.Month == bill.CreatedOn.Value.Month).Count() == 0)
                    {
                        ChartModel<decimal> forbill = new ChartModel<decimal>();
                        forbill.YearMonth = new DateTime(bill.CreatedOn.Value.Year, bill.CreatedOn.Value.Month, 1);
                        forbill.Data = bill.new_cznakwota.Value;
                        forbill.YearMonthName = bill.CreatedOn.Value.Year.ToString() + "." + bill.CreatedOn.Value.Month.ToString("D2");
                        monthsList.Add(forbill);
                    }
                    else
                    {
                        var exactMonth = monthsList.Where(x => x.YearMonth.Year == bill.CreatedOn.Value.Year && x.YearMonth.Month == bill.CreatedOn.Value.Month).FirstOrDefault();
                        exactMonth.Data += bill.new_cznakwota.HasValue ? bill.new_cznakwota.Value : 0;
                    }
                }

                var orderedMonthsList = monthsList.OrderByDescending(x => x.YearMonth);
                var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                Highcharts chart = new Highcharts("bills_chart")
                    .InitChart(new Chart { Type = ChartTypes.Column })
                    .SetTitle(new Title { Text = rm.GetString("SumSpendingMonth") })
                    .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                    .SetXAxis(new XAxis { Categories = orderedMonthsList.Select(x => x.YearMonthName).ToArray() })
                    .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                    .SetSeries(new[]
                    {
                        new Series { Name = rm.GetString("MonthDateCreation"), Data = new DotNet.Highcharts.Helpers.Data(orderedMonthsList.Select(x => x.Data).Cast<object>().ToArray()) }
                    });

                return chart;
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Pobranie rachunku z MD
        /// </summary>
        /// <param name="billId">id rachunku</param>
        /// <returns>new_fakturawprowadzanie</returns>
        public new_fakturawprowadzanie GetBillFromCrm(Guid billId)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    return svcContext.new_fakturawprowadzanieSet.Where(x => x.Id == billId).FirstOrDefault();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Zapis do Xrm, zwraca status zapisu
        /// </summary>
        /// <param name="bill">rachunek</param>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>bool</returns>
        public bool SaveBillToCrm(BillsViewModel bill, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    if (bill.Bill.Id != Guid.Empty)
                    {
                        // sprawdzenie, czy jest co update'ować
                        var existingBill = GetBillFromCrm(bill.Bill.Id);

                        if (existingBill == null)
                        {
                            return false;
                        }

                        try
                        {
                            svcContext.Attach(bill.Bill);
                            svcContext.UpdateObject(bill.Bill);
                        }
                        catch (Exception ex)
                        {
                            return false;
                        }
                    }
                    else
                    {
                        // nadanie wartości polom, którze same się nie uzupełniają
                        bill.Bill.new_Uslugobiorca
                            = bill.Bill.new_WprowadzonedokumentyId
                            = new EntityReference("account", sessionContainer.ChosenCommunity.Id);

                        try
                        {
                            svcContext.AddObject(bill.Bill);
                        }
                        catch (Exception ex)
                        {
                            return false;
                        }
                    }

                    try
                    {
                        var resultCollection = svcContext.SaveChanges();
                        return (resultCollection.Count > 0) ? true : false;
                    }
                    catch (Exception ex)
                    {
                        return false;
                    }
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Usunięcie czynszu
        /// </summary>
        /// <param name="billId">id rachunku</param>
        /// <returns>bool</returns>
        public bool DeleteBillFromCrm(Guid billId)
        {
            try
            {
                if (billId != Guid.Empty)
                {
                    var existingBill = GetBillFromCrm(billId);

                    if (existingBill == null)
                    {
                        return false;
                    }

                    CrmServiceClient connection = Connection;

                    using (OrganizationService proxy = new OrganizationService(connection))
                    {
                        XrmServiceContext svcContext = new XrmServiceContext(proxy);

                        try
                        {
                            var billToDelete = new new_fakturawprowadzanie() { Id = billId };
                            svcContext.Attach(billToDelete);
                            svcContext.DeleteObject(billToDelete);
                            var resultCollection = svcContext.SaveChanges();
                            return (resultCollection.Count > 0) ? true : false;
                        }
                        catch
                        {
                            return false;
                        }
                    }
                }
                else
                {
                    return false;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Faktury

        /// <summary>
        /// Pobranie faktur dla wybranej wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lisa obiektów Invoice</returns>
        public IList<Invoice> GetInvoicesByCommunity(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    return svcContext.InvoiceSet.Where(x => x.CustomerId.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// zwraca wykres dla faktur
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateInvoicesDiagram(SessionContainer sessionContainer)
        {
            try
            {
                var invoicesList = GetInvoicesByCommunity(sessionContainer);

                IList<ChartModel<decimal>> monthsList = new List<ChartModel<decimal>>();
                foreach (var invoice in invoicesList)
                {
                    if (monthsList.Where(x => x.YearMonth.Year == invoice.CreatedOn.Value.Year && x.YearMonth.Month == invoice.CreatedOn.Value.Month).Count() == 0)
                    {
                        ChartModel<decimal> forinvoice = new ChartModel<decimal>();
                        forinvoice.YearMonth = new DateTime(invoice.CreatedOn.Value.Year, invoice.CreatedOn.Value.Month, 1);
                        forinvoice.Data = invoice.TotalAmount.Value;
                        forinvoice.YearMonthName = invoice.CreatedOn.Value.Year.ToString() + "." + invoice.CreatedOn.Value.Month.ToString("D2");
                        monthsList.Add(forinvoice);
                    }
                    else
                    {
                        var exactMonth = monthsList.Where(x => x.YearMonth.Year == invoice.CreatedOn.Value.Year && x.YearMonth.Month == invoice.CreatedOn.Value.Month).FirstOrDefault();
                        exactMonth.Data += invoice.TotalAmount.Value;
                    }
                }

                var orderedMonthsList = monthsList.OrderByDescending(x => x.YearMonth);
                var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                Highcharts chart = new Highcharts("invoices_chart")
                    .InitChart(new Chart { Type = ChartTypes.Column })
                    .SetTitle(new Title { Text = rm.GetString("TotalAmountIssuedInvoices") })
                    .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                    .SetXAxis(new XAxis { Categories = orderedMonthsList.Select(x => x.YearMonthName).ToArray() })
                    .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                    .SetSeries(new[]
                    {
                        new Series { Name = rm.GetString("MonthDateCreation"), Data = new DotNet.Highcharts.Helpers.Data(orderedMonthsList.Select(x => x.Data).Cast<object>().ToArray()) }
                    });

                return chart;
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// pobranie wszystkich wystawców faktury - firm do autocompletera
        /// </summary>
        /// <returns>Lista obiektów new_firma</returns>
        public List<new_firma> GetIssuersList()
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    return svcContext.new_firmaSet.OrderBy(x => x.new_name).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Przychód

        /// <summary>
        /// Pobranie przychodu dla wybranej wspólnoty
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów new_przychod</returns>
        public IList<new_przychod> GetProfitsByCommunity(SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    return svcContext.new_przychodSet.Where(x => x.new_account_new_przychod_Wystawcarachunku.Id == sessionContainer.ChosenCommunity.Id && x.CreatedOn.Value > sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Wykres dla zakładki przychód
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Highcharts</returns>
        public Highcharts GenerateProfitsDiagram(SessionContainer sessionContainer)
        {
            try
            {
                var profitsList = GetProfitsByCommunity(sessionContainer);

                IList<ChartModel<decimal>> monthsList = new List<ChartModel<decimal>>();
                foreach (var profit in profitsList)
                {
                    if (monthsList.Where(x => x.YearMonth.Year == profit.CreatedOn.Value.Year && x.YearMonth.Month == profit.CreatedOn.Value.Month).Count() == 0)
                    {
                        ChartModel<decimal> forincome = new ChartModel<decimal>();
                        forincome.YearMonth = new DateTime(profit.CreatedOn.Value.Year, profit.CreatedOn.Value.Month, 1);
                        
                        if (profit.new_lacznakwota != null) forincome.Data = profit.new_lacznakwota.Value;
                        if (profit.CreatedOn != null) forincome.YearMonthName = profit.CreatedOn.Value.Year.ToString() + "." + profit.CreatedOn.Value.Month.ToString("D2");
                        
                        monthsList.Add(forincome);
                    }
                    else
                    {
                        if (profit.new_lacznakwota != null)
                        {
                            var exactMonth = monthsList.Where(x => x.YearMonth.Year == profit.CreatedOn.Value.Year && x.YearMonth.Month == profit.CreatedOn.Value.Month).FirstOrDefault();
                            exactMonth.Data += profit.new_lacznakwota.Value;
                        }
                    }
                }

                var orderedMonthsList = monthsList.OrderByDescending(x => x.YearMonth);
                var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
                Highcharts chart = new Highcharts("profits_chart")
                    .InitChart(new Chart { Type = ChartTypes.Column })
                    .SetTitle(new Title { Text = rm.GetString("ProfitSumToEarn") })
                    .SetTooltip(new Tooltip() { PointFormat = "<b>" + rm.GetString("Amount") + ": {point.y} " + currency + "</b>" })
                    .SetXAxis(new XAxis { Categories = orderedMonthsList.Select(x => x.YearMonthName).ToArray() })
                    .SetYAxis(new YAxis { Title = new YAxisTitle() { Text = rm.GetString("Amount") + " " + currency } })
                    .SetSeries(new[]
                    {
                        new Series { Name = rm.GetString("MonthDateCreation"), Data = new DotNet.Highcharts.Helpers.Data(orderedMonthsList.Select(x => x.Data).Cast<object>().ToArray()) }
                    });

                return chart;
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Zapisanie przchodu
        /// </summary>
        /// <param name="profit">przygód</param>
        /// <returns>bool</returns>
        public bool SaveProfit(ProfitViewModel profit)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    svcContext.AddObject(profit.Profit);
                    var result = svcContext.SaveChanges();

                    return (result.Count > 0) ? true : false;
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