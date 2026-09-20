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
            var result = svcContext.ContactSet.Where(x => x.Id == userCrmId).Select(x => x.new_Saldo).FirstOrDefault();
            return -result ?? 0;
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
            List<new_czynsz> rentList = new List<new_czynsz>();
            var userCrmInfo = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            return userCrmInfo.new_Lokal == null ?
                new List<new_czynsz>() :
                svcContext.new_czynszSet.Where(x => x.new_Lokal1.Id == userCrmInfo.new_Lokal.Id && x.CreatedOn > DateTime.Now.AddMonths(-13))
                    .OrderByDescending(x => x.CreatedOn).ToList();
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
            var userCrmInfo = svcContext.ContactSet.FirstOrDefault(x => x.Id == userCrmId);
            return userCrmInfo.new_Lokal == null ?
                new List<new_wplatyzaliczkiczynszowej>() :
                svcContext.new_wplatyzaliczkiczynszowejSet.Where(x => x.new_Lokal.Id == userCrmInfo.new_Lokal.Id && x.new_Kontakt.Id == userCrmId && x.CreatedOn > DateTime.Now.AddMonths(-13))
                    .OrderByDescending(x => x.CreatedOn).ToList();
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
}