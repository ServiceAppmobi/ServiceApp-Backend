using System;
using System.Collections.Generic;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// Fiance repository interface
    /// </summary>
    public interface IFinanceApiRepository
    {
        /// <summary>
        /// Get user rent ballance
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        decimal GetRentBalance(Guid userCrmId);

        /// <summary>
        /// Rent balance
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <param name="svcContext"></param>
        /// <returns></returns>
        decimal RentBalance(Guid userCrmId, XrmServiceContext svcContext);

        /// <summary>
        /// Get user rents - rent list
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        IList<new_czynsz> GetRents(Guid userCrmId);

        /// <summary>
        /// Rents
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <param name="svcContext"></param>
        /// <returns></returns>
        IList<new_czynsz> Rents(Guid userCrmId, XrmServiceContext svcContext);

        /// <summary>
        /// Get user paid rents
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        IList<new_wplatyzaliczkiczynszowej> GetPaidRents(Guid userCrmId);

        /// <summary>
        /// Get paid rents
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <param name="svcContext"></param>
        /// <returns></returns>
        List<new_wplatyzaliczkiczynszowej> PaidRents(Guid userCrmId, XrmServiceContext svcContext);

        /// <summary>
        /// Apartment balance, advance payments and all payments for
        /// the apartment of the given CRM contact (derived server-side).
        /// </summary>
        FinancesData GetFinances(Guid userCrmId);
        FinancesData Finances(Guid userCrmId, XrmServiceContext svcContext);

        IList<new_wplatyzaliczkiczynszowej> GetIncomes(Guid chosenCommunityId, DateTime userPackageNarrow);
        IList<new_fakturawprowadzanie> GetBills(Guid chosenCommunityId, DateTime userPackageNarrow);
        IList<Invoice> GetInvoices(Guid chosenCommunityId, DateTime userPackageNarrow);
        IList<new_przychod> GetProfits(Guid chosenCommunityId, DateTime userPackageNarrow);
    }
}
