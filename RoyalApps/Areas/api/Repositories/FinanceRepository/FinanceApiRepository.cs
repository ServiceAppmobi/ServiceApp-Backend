using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using Xrm;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using RoyalApps.Areas.api.Repositories;
using Microsoft.Xrm.Tooling.Connector;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// Finance repository
    /// </summary>
    public class FinanceApiRepository : BaseRepository, IFinanceApiRepository
    {
        /// <summary>
        /// Default constructor
        /// </summary>
        public FinanceApiRepository() { }

        /// <summary>
        /// Get user rent balance
        /// </summary>
        /// <param name="userCrmId">ID użytkownika w CRM</param>
        /// <returns>decimal</returns>
        public decimal GetRentBalance(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    return RentBalance(userCrmId, svcContext);
                }
            }
        }

        public decimal RentBalance(Guid userCrmId, XrmServiceContext svcContext)
        {
            // Apartment balance (new_lokal.new_saldo), negated exactly as
            // AccountRepository.GetHomeScreenData displays PropertyBalance
            // (0 - new_saldo, 0 when the apartment balance is empty).
            // The contact balance (contact.new_saldo) is used only when
            // the contact has no apartment at all.
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            if (contact == null)
                return 0;
            var apartment = ResolveApartment(contact, svcContext);
            decimal? saldo = apartment != null ? apartment.new_Saldo : contact.new_Saldo;
            return -(saldo ?? 0);
        }

        /// <summary>
        /// The logged user's apartment, derived server-side from the CRM
        /// contact only - never from a client-supplied apartment id.
        /// Primary relation: contact.new_lokal. Fallback: an apartment
        /// (new_lokal) naming the contact as tenant/owner
        /// (new_najemca1 / new_wasciciel / new_wlasciciel2 /
        /// new_wasciciel3), same relations as
        /// AccountRepository.GetApartmentsInfo.
        /// </summary>
        private static new_lokal ResolveApartment(Contact contact, XrmServiceContext svcContext)
        {
            if (contact == null)
                return null;
            if (contact.new_Lokal != null)
            {
                var apartment = svcContext.new_lokalSet
                    .FirstOrDefault(x => x.Id == contact.new_Lokal.Id);
                if (apartment != null)
                    return apartment;
            }
            Guid contactId = contact.Id;
            return svcContext.new_lokalSet
                .Where(l => l.new_Najemca1.Id == contactId
                        || (l.new_wasciciel != null && l.new_wasciciel.Id == contactId)
                        || (l.new_wlasciciel2 != null && l.new_wlasciciel2.Id == contactId)
                        || (l.new_wasciciel3 != null && l.new_wasciciel3.Id == contactId))
                .OrderBy(l => l.new_name)
                .FirstOrDefault();
        }

        /// <summary>
        /// Country the apartment/property is in, and its currency.
        /// Order: apartment new_lokal.new_Pastwo (lookup entity
        /// new_panstwo), then its community account
        /// (new_lokal.new_Wsplnota -> Account.new_Pastwo /
        /// Account.Address1_Country), then the contact
        /// (contact.new_Kraj / contact.Address1_Country). Currency
        /// stays null when no country maps, so the caller falls back
        /// to AppSettings["Currency"] only then. A CRM failure here
        /// must never break the finances payload itself.
        /// </summary>
        private static void ResolveCountry(Contact contact, FinancesData result,
            XrmServiceContext svcContext)
        {
            try
            {
                // (value to map, country name to display)
                var candidates = new List<KeyValuePair<string, string>>();
                var apartment = result.Apartment;
                if (apartment != null)
                {
                    AddCountryCandidate(candidates, apartment.new_Pastwo, svcContext);
                    if (apartment.new_Wsplnota != null)
                    {
                        Guid communityId = apartment.new_Wsplnota.Id;
                        var account = svcContext.AccountSet
                            .FirstOrDefault(x => x.Id == communityId);
                        if (account != null)
                        {
                            AddCountryCandidate(candidates, account.new_Pastwo, svcContext);
                            if (!string.IsNullOrWhiteSpace(account.Address1_Country))
                                candidates.Add(new KeyValuePair<string, string>(
                                    account.Address1_Country, account.Address1_Country));
                        }
                    }
                }
                AddCountryCandidate(candidates, contact.new_Kraj, svcContext);
                if (!string.IsNullOrWhiteSpace(contact.Address1_Country))
                    candidates.Add(new KeyValuePair<string, string>(
                        contact.Address1_Country, contact.Address1_Country));

                foreach (var candidate in candidates)
                {
                    if (result.Country == null)
                        result.Country = candidate.Value;
                    string code, currency, symbol;
                    if (CountryCurrency.TryResolve(candidate.Key, out code, out currency, out symbol))
                    {
                        result.Country = candidate.Value;
                        result.CountryCode = code;
                        result.Currency = currency;
                        result.CurrencySymbol = symbol;
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // Country/currency are additive; keep balance/payments.
            }
        }

        private static void AddCountryCandidate(
            List<KeyValuePair<string, string>> candidates,
            Microsoft.Xrm.Sdk.EntityReference countryRef, XrmServiceContext svcContext)
        {
            if (countryRef == null)
                return;
            Guid countryId = countryRef.Id;
            var country = svcContext.new_panstwoSet
                .FirstOrDefault(x => x.Id == countryId);
            string name = country != null && !string.IsNullOrWhiteSpace(country.new_name)
                ? country.new_name : countryRef.Name;
            // Code first (new_KodPanstwa, e.g. IE/BR), then the name;
            // the displayed country is the name when CRM has one.
            if (country != null && !string.IsNullOrWhiteSpace(country.new_KodPanstwa))
                candidates.Add(new KeyValuePair<string, string>(country.new_KodPanstwa,
                    string.IsNullOrWhiteSpace(name) ? country.new_KodPanstwa : name));
            if (!string.IsNullOrWhiteSpace(name))
                candidates.Add(new KeyValuePair<string, string>(name, name));
        }

        private static IList<new_czynsz> AdvancesForApartment(Guid apartmentId, XrmServiceContext svcContext)
        {
            // ALL generated advance-pay records (new_czynsz, as created
            // by CommunityApiRepository.AddAdvance with new_Lokal1 =
            // this apartment) for the Balance tab list: newest first,
            // no limit and no status/date/package filter, so generated
            // and unpaid advances are never dropped.
            return svcContext.new_czynszSet
                .Where(x => x.new_Lokal1.Id == apartmentId)
                .OrderByDescending(x => x.CreatedOn)
                .ToList();
        }

        private static List<new_wplatyzaliczkiczynszowej> PaymentsForApartment(Guid apartmentId, XrmServiceContext svcContext)
        {
            // All payments for this apartment, whoever paid them - no
            // contact filter and no date window.
            return svcContext.new_wplatyzaliczkiczynszowejSet
                .Where(x => x.new_Lokal.Id == apartmentId)
                .OrderByDescending(x => x.CreatedOn)
                .ToList()
                .OrderByDescending(x => x.new_Datauregulowania ?? x.CreatedOn)
                .ToList();
        }

        /// <summary>
        /// Mobile Finances data for the CRM contact's apartment:
        /// balance, advance payments and all apartment payments,
        /// in one CRM context.
        /// </summary>
        public FinancesData GetFinances(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    return Finances(userCrmId, svcContext);
                }
            }
        }

        public FinancesData Finances(Guid userCrmId, XrmServiceContext svcContext)
        {
            var result = new FinancesData
            {
                AdvancePayments = new List<new_czynsz>(),
                Payments = new List<new_wplatyzaliczkiczynszowej>()
            };
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            if (contact == null)
                return result;
            result.Apartment = ResolveApartment(contact, svcContext);
            // Balance of this apartment/property only; contact balance
            // only when there is no apartment (see RentBalance).
            decimal? saldo = result.Apartment != null
                ? result.Apartment.new_Saldo
                : contact.new_Saldo;
            result.BalanceAmount = -(saldo ?? 0);
            ResolveCountry(contact, result, svcContext);
            if (result.Apartment == null)
                return result;
            result.AdvancePayments = AdvancesForApartment(result.Apartment.Id, svcContext);
            result.Payments = PaymentsForApartment(result.Apartment.Id, svcContext);
            return result;
        }

        /// <summary>
        /// Get user rents - rent list
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public IList<new_czynsz> GetRents(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    return Rents(userCrmId, svcContext);
                }
            }
        }

        public IList<new_czynsz> Rents(Guid userCrmId, XrmServiceContext svcContext)
        {
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            var apartment = ResolveApartment(contact, svcContext);
            return apartment == null ?
                new List<new_czynsz>() :
                AdvancesForApartment(apartment.Id, svcContext);
        }

        /// <summary>
        /// Get user paid rents
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public IList<new_wplatyzaliczkiczynszowej> GetPaidRents(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    return PaidRents(userCrmId, svcContext);
                }
            }
        }

        public List<new_wplatyzaliczkiczynszowej> PaidRents(Guid userCrmId, XrmServiceContext svcContext)
        {
            // All payments for the logged user's apartment (previously
            // only this contact's payments from the last 13 months).
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            var apartment = ResolveApartment(contact, svcContext);
            return apartment == null ?
                new List<new_wplatyzaliczkiczynszowej>() :
                PaymentsForApartment(apartment.Id, svcContext);
        }

        /// <summary>
        /// Wpłaty
        /// </summary>
        /// <param name="chosenCommunityId">ID użytkownika w CRM</param>
        /// <param name="userPackageNarrow">Dostępny pakiet użytkwonika</param>
        /// <returns>new_wplatyzaliczkiczynszowej</returns>
        public IList<new_wplatyzaliczkiczynszowej> GetIncomes(Guid chosenCommunityId, DateTime userPackageNarrow)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // pobranie danych z CRMa
                    return svcContext.new_wplatyzaliczkiczynszowejSet.Where(x => x.new_Platnoscdla.Id == chosenCommunityId && x.CreatedOn.Value > userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        ///  Rachunki
        /// </summary>
        /// <param name="chosenCommunityId">ID użytkownika w CRM</param>
        /// <param name="userPackageNarrow">Dostępny pakiet użytkwonika</param>
        /// <returns>new_fakturawprowadzanie</returns>
        public IList<new_fakturawprowadzanie> GetBills(Guid chosenCommunityId, DateTime userPackageNarrow)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // pobranie danych z CRMa
                    return svcContext.new_fakturawprowadzanieSet.Where(x => x.new_WprowadzonedokumentyId.Id == chosenCommunityId && x.CreatedOn.Value > userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Faktury IZarzadca
        /// </summary>
        /// <param name="chosenCommunityId">ID użytkownika w CRM</param>
        /// <param name="userPackageNarrow">Dostępny pakiet użytkwonika</param>
        /// <returns>Invoice</returns>
        public IList<Invoice> GetInvoices(Guid chosenCommunityId, DateTime userPackageNarrow)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // pobranie danych z CRMa
                    return svcContext.InvoiceSet.Where(x => x.CustomerId.Id == chosenCommunityId && x.CreatedOn.Value > userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Create Invoice
        /// </summary>
        /// <param name="invoices">List of invoices</param>
        public void CreateInvoices(IList<Invoice> invoices)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    foreach (Invoice invoice in invoices)
                    {
                        svcContext.AddObject(invoice);
                    }
                    svcContext.SaveChanges();
                }
            }
            catch (Exception)
            {
                throw;
            }

        }

        /// <summary>
        /// Create Invoice
        /// </summary>
        /// <param name="customerId">customer id</param>
        /// <param name="amount">order amount</param>
        /// <param name="currency">currency</param>
        /// <param name="orderId">customer request order id</param>
        public void CreateInvoice(Guid userId, Guid customerId, Decimal amount, string currency, string orderId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    var contact = (from crmContact in svcContext.ContactSet
                                   where crmContact.ContactId.Value == userId
                                   select crmContact).FirstOrDefault();

                    var pricelevel = (from crmPriceLevel in svcContext.PriceLevelSet
                                    where crmPriceLevel.Id == contact.priceList.Id
                                    select crmPriceLevel).FirstOrDefault();

                    var products = (from p in svcContext.ProductSet
                                    where p.PriceLevelId.Id == contact.priceList.Id
                                    && p.ProductTypeCode.Value == 3
                                    select p).ToList();

                    Invoice invoice = new Invoice();
                    invoice.Id = new Guid();
                    invoice.CustomerId = new Microsoft.Xrm.Sdk.EntityReference(Contact.EntityLogicalName, userId);
                    invoice.PriceLevelId = contact.priceList; // This is product 
                    invoice.TransactionCurrencyId = pricelevel.TransactionCurrencyId;
                    invoice.TotalAmount = new Microsoft.Xrm.Sdk.Money(amount); // This is amount
                    svcContext.AddObject(invoice);
                    svcContext.SaveChanges();

                    foreach (var item in products)
                    {

                        InvoiceDetail _detials = new InvoiceDetail();
                        _detials.ProductId = new Microsoft.Xrm.Sdk.EntityReference()
                        {
                            Id = item.Id,
                            LogicalName = item.LogicalName,
                            Name = item.Name
                        };
                        _detials.Quantity = 1;
                        _detials.InvoiceId = new Microsoft.Xrm.Sdk.EntityReference()
                        {
                            Id = invoice.Id,
                            LogicalName = invoice.LogicalName
                        };
                        _detials.UoMId = new Microsoft.Xrm.Sdk.EntityReference
                        {
                            Id = item.DefaultUoMId.Id,
                            LogicalName = item.DefaultUoMId.LogicalName,
                            Name = item.DefaultUoMId.Name
                        };
                        svcContext.AddObject(_detials);
                    }

                    svcContext.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                throw;
            }

        }

        /// <summary>
        /// Przychód
        /// </summary>
        /// <param name="chosenCommunityId">ID użytkownika w CRM</param>
        /// <param name="userPackageNarrow">Dostępny pakiet użytkwonika</param>
        /// <returns>new_przychod</returns>
        public IList<new_przychod> GetProfits(Guid chosenCommunityId, DateTime userPackageNarrow)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // pobranie danych z CRMa
                    return svcContext.new_przychodSet.Where(x => x.new_account_new_przychod_Wystawcarachunku.Id == chosenCommunityId && x.CreatedOn.Value > userPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }
    }

    /// <summary>
    /// CRM data behind mobile Finances for one contact's apartment.
    /// </summary>
    public class FinancesData
    {
        public new_lokal Apartment { get; set; }
        public decimal BalanceAmount { get; set; }
        // Country the apartment/property is in (CRM new_panstwo name
        // or code as stored), its ISO code and ISO 4217 currency.
        // Currency is null when the country is unknown/unmapped.
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string Currency { get; set; }
        public string CurrencySymbol { get; set; }
        public IList<new_czynsz> AdvancePayments { get; set; }
        public List<new_wplatyzaliczkiczynszowej> Payments { get; set; }
    }

    /// <summary>
    /// Maps a CRM country (Dynamics new_panstwo: new_KodPanstwa code
    /// such as "IE"/"BR", a culture such as "en-IE"/"pt-BR", or the
    /// country name new_name / Address1_Country in English, Polish,
    /// Portuguese or Spanish) to its ISO 4217 currency. The currency
    /// follows the country the apartment/property is in - e.g.
    /// Ireland EUR, Brazil BRL - never a single global setting.
    /// </summary>
    public static class CountryCurrency
    {
        // ISO 3166-1 alpha-2 -> ISO 4217. Eurozone (incl. IE, ES, DE,
        // FR, IT, NL, PT and BG since 2026) is EUR.
        private static readonly Dictionary<string, string> CurrencyByCountryCode =
            new Dictionary<string, string>
            {
                { "AD", "EUR" }, { "AT", "EUR" }, { "BE", "EUR" }, { "BG", "EUR" },
                { "CY", "EUR" }, { "DE", "EUR" }, { "EE", "EUR" }, { "ES", "EUR" },
                { "FI", "EUR" }, { "FR", "EUR" }, { "GR", "EUR" }, { "HR", "EUR" },
                { "IE", "EUR" }, { "IT", "EUR" }, { "LT", "EUR" }, { "LU", "EUR" },
                { "LV", "EUR" }, { "MC", "EUR" }, { "ME", "EUR" }, { "MT", "EUR" },
                { "NL", "EUR" }, { "PT", "EUR" }, { "SI", "EUR" }, { "SK", "EUR" },
                { "SM", "EUR" }, { "VA", "EUR" }, { "XK", "EUR" },
                { "PL", "PLN" }, { "GB", "GBP" }, { "UK", "GBP" }, { "CH", "CHF" },
                { "LI", "CHF" }, { "NO", "NOK" }, { "SE", "SEK" }, { "DK", "DKK" },
                { "CZ", "CZK" }, { "HU", "HUF" }, { "RO", "RON" }, { "IS", "ISK" },
                { "TR", "TRY" }, { "UA", "UAH" }, { "RU", "RUB" }, { "BY", "BYN" },
                { "RS", "RSD" }, { "BA", "BAM" }, { "MK", "MKD" }, { "AL", "ALL" },
                { "MD", "MDL" }, { "GE", "GEL" }, { "AM", "AMD" }, { "AZ", "AZN" },
                { "US", "USD" }, { "CA", "CAD" }, { "MX", "MXN" }, { "BR", "BRL" },
                { "AR", "ARS" }, { "CL", "CLP" }, { "CO", "COP" }, { "PE", "PEN" },
                { "UY", "UYU" }, { "PY", "PYG" }, { "BO", "BOB" }, { "EC", "USD" },
                { "VE", "VES" }, { "GT", "GTQ" }, { "CR", "CRC" }, { "PA", "USD" },
                { "DO", "DOP" }, { "CU", "CUP" }, { "JM", "JMD" }, { "TT", "TTD" },
                { "BS", "BSD" }, { "BZ", "BZD" }, { "HN", "HNL" }, { "NI", "NIO" },
                { "SV", "USD" }, { "PR", "USD" },
                { "AU", "AUD" }, { "NZ", "NZD" }, { "JP", "JPY" }, { "CN", "CNY" },
                { "IN", "INR" }, { "KR", "KRW" }, { "SG", "SGD" }, { "HK", "HKD" },
                { "TW", "TWD" }, { "TH", "THB" }, { "VN", "VND" }, { "ID", "IDR" },
                { "MY", "MYR" }, { "PH", "PHP" }, { "PK", "PKR" }, { "BD", "BDT" },
                { "LK", "LKR" }, { "NP", "NPR" }, { "AE", "AED" }, { "SA", "SAR" },
                { "QA", "QAR" }, { "KW", "KWD" }, { "IL", "ILS" }, { "EG", "EGP" },
                { "NG", "NGN" }, { "ZA", "ZAR" }, { "KE", "KES" }, { "MA", "MAD" },
                { "TN", "TND" }, { "DZ", "DZD" }, { "GH", "GHS" }, { "ET", "ETB" },
                { "TZ", "TZS" }, { "UG", "UGX" }, { "AO", "AOA" }, { "MZ", "MZN" },
                { "ZM", "ZMW" }, { "BW", "BWP" }, { "MU", "MUR" }, { "IR", "IRR" },
                { "IQ", "IQD" }, { "JO", "JOD" }, { "LB", "LBP" }, { "OM", "OMR" },
                { "BH", "BHD" }, { "KZ", "KZT" }, { "UZ", "UZS" }, { "MN", "MNT" },
                { "KH", "KHR" }, { "MM", "MMK" }, { "FJ", "FJD" }, { "PG", "PGK" }
            };

        // Alpha-3 codes and country names (EN/PL/PT/ES, compared after
        // stripping diacritics, case, spaces and punctuation) -> alpha-2.
        private static readonly Dictionary<string, string> CountryCodeByAlias =
            new Dictionary<string, string>
            {
                { "irl", "IE" }, { "ireland", "IE" }, { "irlandia", "IE" }, { "irlanda", "IE" },
                { "eire", "IE" }, { "republicofireland", "IE" },
                { "bra", "BR" }, { "brazil", "BR" }, { "brazylia", "BR" }, { "brasil", "BR" },
                { "pol", "PL" }, { "poland", "PL" }, { "polska", "PL" }, { "polonia", "PL" },
                { "esp", "ES" }, { "spain", "ES" }, { "hiszpania", "ES" }, { "espana", "ES" },
                { "espanha", "ES" },
                { "deu", "DE" }, { "germany", "DE" }, { "niemcy", "DE" }, { "alemania", "DE" },
                { "alemanha", "DE" }, { "deutschland", "DE" },
                { "fra", "FR" }, { "france", "FR" }, { "francja", "FR" }, { "francia", "FR" },
                { "franca", "FR" },
                { "ita", "IT" }, { "italy", "IT" }, { "wlochy", "IT" }, { "italia", "IT" },
                { "nld", "NL" }, { "netherlands", "NL" }, { "holandia", "NL" }, { "holanda", "NL" },
                { "paisesbajos", "NL" }, { "niderlandy", "NL" }, { "holland", "NL" },
                { "prt", "PT" }, { "portugal", "PT" }, { "portugalia", "PT" },
                { "gbr", "GB" }, { "unitedkingdom", "GB" }, { "greatbritain", "GB" },
                { "wielkabrytania", "GB" }, { "reinounido", "GB" }, { "england", "GB" },
                { "anglia", "GB" }, { "inglaterra", "GB" }, { "scotland", "GB" },
                { "szkocja", "GB" }, { "escocia", "GB" }, { "wales", "GB" }, { "walia", "GB" },
                { "gales", "GB" }, { "northernireland", "GB" },
                { "usa", "US" }, { "unitedstates", "US" }, { "unitedstatesofamerica", "US" },
                { "stanyzjednoczone", "US" }, { "estadosunidos", "US" }, { "eeuu", "US" },
                { "mex", "MX" }, { "mexico", "MX" }, { "meksyk", "MX" },
                { "can", "CA" }, { "canada", "CA" }, { "kanada", "CA" },
                { "che", "CH" }, { "switzerland", "CH" }, { "szwajcaria", "CH" },
                { "suiza", "CH" }, { "suica", "CH" }, { "schweiz", "CH" },
                { "aut", "AT" }, { "austria", "AT" },
                { "bel", "BE" }, { "belgium", "BE" }, { "belgia", "BE" }, { "belgica", "BE" },
                { "grc", "GR" }, { "greece", "GR" }, { "grecja", "GR" }, { "grecia", "GR" },
                { "hrv", "HR" }, { "croatia", "HR" }, { "chorwacja", "HR" }, { "croacia", "HR" },
                { "cze", "CZ" }, { "czechia", "CZ" }, { "czechrepublic", "CZ" },
                { "czechy", "CZ" }, { "chequia", "CZ" }, { "republicacheca", "CZ" },
                { "svk", "SK" }, { "slovakia", "SK" }, { "slowacja", "SK" }, { "eslovaquia", "SK" },
                { "svn", "SI" }, { "slovenia", "SI" }, { "slowenia", "SI" }, { "eslovenia", "SI" },
                { "hun", "HU" }, { "hungary", "HU" }, { "wegry", "HU" }, { "hungria", "HU" },
               
                { "rou", "RO" }, { "romania", "RO" }, { "rumunia", "RO" }, { "rumania", "RO" },
                { "romenia", "RO" },
                { "bgr", "BG" }, { "bulgaria", "BG" },
                { "fin", "FI" }, { "finland", "FI" }, { "finlandia", "FI" },
                { "swe", "SE" }, { "sweden", "SE" }, { "szwecja", "SE" }, { "suecia", "SE" },
                { "nor", "NO" }, { "norway", "NO" }, { "norwegia", "NO" }, { "noruega", "NO" },
                { "dnk", "DK" }, { "denmark", "DK" }, { "dania", "DK" }, { "dinamarca", "DK" },
                { "isl", "IS" }, { "iceland", "IS" }, { "islandia", "IS" },
                { "est", "EE" }, { "estonia", "EE" },
                { "lva", "LV" }, { "latvia", "LV" }, { "lotwa", "LV" }, { "letonia", "LV" },
                { "ltu", "LT" }, { "lithuania", "LT" }, { "litwa", "LT" }, { "lituania", "LT" },
                { "lux", "LU" }, { "luxembourg", "LU" }, { "luksemburg", "LU" },
                { "luxemburgo", "LU" },
                { "mlt", "MT" }, { "malta", "MT" },
                { "cyp", "CY" }, { "cyprus", "CY" }, { "cypr", "CY" }, { "chipre", "CY" },
                { "tur", "TR" }, { "turkey", "TR" }, { "turkiye", "TR" }, { "turcja", "TR" },
                { "turquia", "TR" },
                { "ukr", "UA" }, { "ukraine", "UA" }, { "ukraina", "UA" }, { "ucrania", "UA" },
                { "rus", "RU" }, { "russia", "RU" }, { "rosja", "RU" }, { "rusia", "RU" },
                { "arg", "AR" }, { "argentina", "AR" }, { "argentyna", "AR" },
                { "chl", "CL" }, { "chile", "CL" },
                { "col", "CO" }, { "colombia", "CO" }, { "kolumbia", "CO" },
                { "per", "PE" }, { "peru", "PE" },
                { "ury", "UY" }, { "uruguay", "UY" }, { "urugwaj", "UY" }, { "uruguai", "UY" },
                { "pry", "PY" }, { "paraguay", "PY" }, { "paragwaj", "PY" }, { "paraguai", "PY" },
                { "bol", "BO" }, { "bolivia", "BO" }, { "boliwia", "BO" },
                { "ecu", "EC" }, { "ecuador", "EC" }, { "ekwador", "EC" }, { "equador", "EC" },
                { "ven", "VE" }, { "venezuela", "VE" }, { "wenezuela", "VE" },
                { "aus", "AU" }, { "australia", "AU" },
                { "nzl", "NZ" }, { "newzealand", "NZ" }, { "nowazelandia", "NZ" },
                { "nuevazelanda", "NZ" }, { "novazelandia", "NZ" },
                { "jpn", "JP" }, { "japan", "JP" }, { "japonia", "JP" }, { "japon", "JP" },
                { "japao", "JP" },
                { "chn", "CN" }, { "china", "CN" }, { "chiny", "CN" },
                { "ind", "IN" }, { "india", "IN" }, { "indie", "IN" },
                { "kor", "KR" }, { "southkorea", "KR" }, { "korea", "KR" },
                { "koreapoludniowa", "KR" }, { "coreadelsur", "KR" }, { "coreiadosul", "KR" },
                { "sgp", "SG" }, { "singapore", "SG" }, { "singapur", "SG" }, { "singapura", "SG" },
                { "hkg", "HK" }, { "hongkong", "HK" },
                { "twn", "TW" }, { "taiwan", "TW" }, { "tajwan", "TW" },
                { "are", "AE" }, { "unitedarabemirates", "AE" }, { "emiratosarabesunidos", "AE" },
                { "emiradosarabesunidos", "AE" }, { "zjednoczoneemiratyarabskie", "AE" },
                { "sau", "SA" }, { "saudiarabia", "SA" }, { "arabiasaudyjska", "SA" },
                { "arabiasaudita", "SA" },
                { "isr", "IL" }, { "israel", "IL" }, { "izrael", "IL" },
                { "egy", "EG" }, { "egypt", "EG" }, { "egipt", "EG" }, { "egipto", "EG" },
                { "egito", "EG" },
                { "nga", "NG" }, { "nigeria", "NG" },
                { "zaf", "ZA" }, { "southafrica", "ZA" }, { "republicapoludniowejafryki", "ZA" },
                { "sudafrica", "ZA" }, { "africadosul", "ZA" },
                { "ken", "KE" }, { "kenya", "KE" }, { "kenia", "KE" }, { "quenia", "KE" },
                { "mar", "MA" }, { "morocco", "MA" }, { "maroko", "MA" }, { "marruecos", "MA" },
                { "marrocos", "MA" },
                { "ago", "AO" }, { "angola", "AO" },
                { "moz", "MZ" }, { "mozambique", "MZ" }, { "mozambik", "MZ" }, { "mocambique", "MZ" },
                // Remaining countries with a currency above, so a CRM
                // record carrying only the country name (no
                // new_KodPanstwa code) still resolves instead of
                // falling back to the global AppSettings currency.
                { "and", "AD" }, { "andorra", "AD" },
                { "alb", "AL" }, { "albania", "AL" },
                { "arm", "AM" }, { "armenia", "AM" },
                { "aze", "AZ" }, { "azerbaijan", "AZ" }, { "azerbejdzan", "AZ" },
                { "azerbaiyan", "AZ" }, { "azerbaijao", "AZ" },
                { "bih", "BA" }, { "bosniaandherzegovina", "BA" }, { "bosnia", "BA" },
                { "bosniaihercegowina", "BA" }, { "bosniayherzegovina", "BA" },
                { "bosniaeherzegovina", "BA" },
                { "bgd", "BD" }, { "bangladesh", "BD" }, { "bangladesz", "BD" },
                { "bhr", "BH" }, { "bahrain", "BH" }, { "bahrajn", "BH" },
                { "barein", "BH" }, { "bahrein", "BH" },
                { "bhs", "BS" }, { "bahamas", "BS" }, { "bahamy", "BS" },
                { "bwa", "BW" }, { "botswana", "BW" }, { "botsuana", "BW" },
                { "blr", "BY" }, { "belarus", "BY" }, { "bialorus", "BY" },
                { "bielorrusia", "BY" }, { "bielorrussia", "BY" },
                { "blz", "BZ" }, { "belize", "BZ" }, { "belice", "BZ" },
                { "cri", "CR" }, { "costarica", "CR" }, { "kostaryka", "CR" },
                { "cub", "CU" }, { "cuba", "CU" }, { "kuba", "CU" },
                { "dom", "DO" }, { "dominicanrepublic", "DO" }, { "dominikana", "DO" },
                { "republicadominicana", "DO" },
                { "dza", "DZ" }, { "algeria", "DZ" }, { "algieria", "DZ" },
                { "argelia", "DZ" },
                { "eth", "ET" }, { "ethiopia", "ET" }, { "etiopia", "ET" },
                { "fji", "FJ" }, { "fiji", "FJ" }, { "fidzi", "FJ" }, { "fiyi", "FJ" },
                { "geo", "GE" }, { "georgia", "GE" }, { "gruzja", "GE" },
                { "gha", "GH" }, { "ghana", "GH" }, { "gana", "GH" },
                { "gtm", "GT" }, { "guatemala", "GT" }, { "gwatemala", "GT" },
                { "hnd", "HN" }, { "honduras", "HN" },
                { "idn", "ID" }, { "indonesia", "ID" }, { "indonezja", "ID" },
                { "irq", "IQ" }, { "iraq", "IQ" }, { "irak", "IQ" }, { "iraque", "IQ" },
                { "irn", "IR" }, { "iran", "IR" },
                { "jam", "JM" }, { "jamaica", "JM" }, { "jamajka", "JM" },
                { "jor", "JO" }, { "jordan", "JO" }, { "jordania", "JO" },
                { "khm", "KH" }, { "cambodia", "KH" }, { "kambodza", "KH" },
                { "camboya", "KH" }, { "camboja", "KH" },
                { "kwt", "KW" }, { "kuwait", "KW" }, { "kuwejt", "KW" },
                { "kaz", "KZ" }, { "kazakhstan", "KZ" }, { "kazachstan", "KZ" },
                { "kazajistan", "KZ" }, { "cazaquistao", "KZ" },
                { "lbn", "LB" }, { "lebanon", "LB" }, { "liban", "LB" },
                { "lie", "LI" }, { "liechtenstein", "LI" },
                { "lka", "LK" }, { "srilanka", "LK" },
                { "mco", "MC" }, { "monaco", "MC" }, { "monako", "MC" },
                { "mda", "MD" }, { "moldova", "MD" }, { "moldawia", "MD" },
                { "moldavia", "MD" },
                { "mne", "ME" }, { "montenegro", "ME" }, { "czarnogora", "ME" },
                { "mkd", "MK" }, { "northmacedonia", "MK" }, { "macedonia", "MK" },
                { "macedoniapolnocna", "MK" }, { "macedoniadelnorte", "MK" },
                { "macedoniadonorte", "MK" },
                { "mmr", "MM" }, { "myanmar", "MM" }, { "birma", "MM" },
                { "mng", "MN" }, { "mongolia", "MN" },
                { "mus", "MU" }, { "mauritius", "MU" }, { "mauricio", "MU" },
                { "mys", "MY" }, { "malaysia", "MY" }, { "malezja", "MY" },
                { "malasia", "MY" },
                { "nic", "NI" }, { "nicaragua", "NI" }, { "nikaragua", "NI" },
                { "npl", "NP" }, { "nepal", "NP" },
                { "omn", "OM" }, { "oman", "OM" },
                { "pan", "PA" }, { "panama", "PA" },
                { "png", "PG" }, { "papuanewguinea", "PG" },
                { "papuanowagwinea", "PG" }, { "papuanuevaguinea", "PG" },
                { "papuanovaguine", "PG" },
                { "phl", "PH" }, { "philippines", "PH" }, { "filipiny", "PH" },
                { "filipinas", "PH" },
                { "pak", "PK" }, { "pakistan", "PK" }, { "paquistao", "PK" },
                { "pri", "PR" }, { "puertorico", "PR" }, { "portoryko", "PR" },
                { "qat", "QA" }, { "qatar", "QA" }, { "katar", "QA" }, { "catar", "QA" },
                { "srb", "RS" }, { "serbia", "RS" },
                { "smr", "SM" }, { "sanmarino", "SM" },
                { "slv", "SV" }, { "elsalvador", "SV" }, { "salwador", "SV" },
                { "tha", "TH" }, { "thailand", "TH" }, { "tajlandia", "TH" },
                { "tailandia", "TH" },
                { "tun", "TN" }, { "tunisia", "TN" }, { "tunezja", "TN" },
                { "tunez", "TN" },
                { "tto", "TT" }, { "trinidadandtobago", "TT" },
                { "tryidaditobago", "TT" }, { "trinidadytobago", "TT" },
                { "trindadeetobago", "TT" },
                { "tza", "TZ" }, { "tanzania", "TZ" },
                { "uga", "UG" }, { "uganda", "UG" },
                { "uzb", "UZ" }, { "uzbekistan", "UZ" },
                { "vat", "VA" }, { "vaticancity", "VA" }, { "vatican", "VA" },
                { "watykan", "VA" }, { "ciudaddelvaticano", "VA" },
                { "vnm", "VN" }, { "vietnam", "VN" }, { "wietnam", "VN" },
                { "xkx", "XK" }, { "kosovo", "XK" }, { "kosowo", "XK" },
                { "zmb", "ZM" }, { "zambia", "ZM" }
            };

        private static readonly Dictionary<string, string> SymbolByCurrency =
            new Dictionary<string, string>
            {
                { "EUR", "€" }, { "BRL", "R$" }, { "PLN", "zł" }, { "GBP", "£" },
                { "USD", "$" }, { "MXN", "$" }, { "CAD", "$" }, { "AUD", "$" },
                { "NZD", "$" }, { "CHF", "CHF" }, { "CZK", "Kč" }, { "HUF", "Ft" },
                { "RON", "lei" }, { "SEK", "kr" }, { "NOK", "kr" }, { "DKK", "kr" },
                { "ISK", "kr" }, { "HRK", "kn" }, { "TRY", "₺" }, { "UAH", "₴" },
                { "RUB", "₽" }, { "JPY", "¥" }, { "CNY", "¥" }, { "INR", "₹" },
                { "KRW", "₩" }, { "ILS", "₪" }, { "ZAR", "R" }, { "ARS", "$" },
                { "CLP", "$" }, { "COP", "$" }, { "PEN", "S/" }, { "UYU", "$" }
            };

        private static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            string decomposed = value.Trim().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;
                // Letters FormD does not decompose (Polish l with stroke etc.).
                switch (c)
                {
                    case 'ł': case 'Ł': builder.Append('l'); continue;
                    case 'đ': case 'Đ': builder.Append('d'); continue;
                    case 'ø': case 'Ø': builder.Append('o'); continue;
                    case 'æ': case 'Æ': builder.Append("ae"); continue;
                    case 'ß': builder.Append("ss"); continue;
                }
                if (char.IsLetterOrDigit(c))
                    builder.Append(char.ToLowerInvariant(c));
            }
            return builder.Length == 0 ? null : builder.ToString();
        }

        /// <summary>
        /// Resolve a CRM country code/name to country code, ISO 4217
        /// currency and symbol. False when the country is unknown, so
        /// the caller can fall back to the configured currency.
        /// </summary>
        public static bool TryResolve(string countryValue, out string countryCode,
            out string currency, out string currencySymbol)
        {
            countryCode = null;
            currency = null;
            currencySymbol = null;
            if (string.IsNullOrWhiteSpace(countryValue))
                return false;

            string raw = countryValue.Trim();
            // Culture form "en-IE" / "pt-BR": the region part is the country.
            int separator = raw.LastIndexOfAny(new char[] { '-', '_' });
            if (separator > 0 && separator < raw.Length - 1)
            {
                string region = raw.Substring(separator + 1).Trim();
                if (region.Length == 2 || region.Length == 3)
                    raw = region;
            }

            string code = null;
            string upper = raw.ToUpperInvariant();
            if (upper.Length == 2 && CurrencyByCountryCode.ContainsKey(upper))
            {
                code = upper == "UK" ? "GB" : upper;
            }
            else
            {
                string alias;
                if (CountryCodeByAlias.TryGetValue(Normalize(raw) ?? string.Empty, out alias))
                    code = alias;
            }
            if (code == null || !CurrencyByCountryCode.TryGetValue(code, out currency))
                return false;

            countryCode = code;
            string symbol;
            currencySymbol = SymbolByCurrency.TryGetValue(currency, out symbol)
                ? symbol : currency;
            return true;
        }
    }

}

