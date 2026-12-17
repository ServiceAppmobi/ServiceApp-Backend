using System;
using System.Collections.Generic;
using System.Linq;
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
            // AccountRepository.GetHomeScreenData displays PropertyBalance.
            // Falls back to the contact balance (contact.new_saldo, the
            // previous source) when the contact has no apartment or the
            // apartment balance is empty.
            var contact = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            if (contact == null)
                return 0;
            var apartment = ResolveApartment(contact, svcContext);
            decimal? saldo = apartment != null && apartment.new_Saldo != null
                ? apartment.new_Saldo
                : contact.new_Saldo;
            return -(saldo ?? 0);
        }

        /// <summary>
        /// The logged user's apartment, derived server-side from the CRM
        /// contact only - never from a client-supplied apartment id.
        /// Primary relation: contact.new_lokal. Fallback: an apartment
        /// (new_lokal) naming the contact as tenant/owner
        /// (new_najemca1 / new_wasciciel / new_wlasciciel2 /
        /// new_wlasciciel3), same relations as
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
                        || (l.new_wlasciciel3 != null && l.new_wlasciciel3.Id == contactId))
                .OrderBy(l => l.new_name)
                .FirstOrDefault();
        }

        private static IList<new_czynsz> AdvancesForApartment(Guid apartmentId, XrmServiceContext svcContext)
        {
            // Advance payments (zaliczki) issued for this apartment.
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
            decimal? saldo = result.Apartment != null && result.Apartment.new_Saldo != null
                ? result.Apartment.new_Saldo
                : contact.new_Saldo;
            result.BalanceAmount = -(saldo ?? 0);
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
        public IList<new_czynsz> AdvancePayments { get; set; }
        public List<new_wplatyzaliczkiczynszowej> Payments { get; set; }
    }
}