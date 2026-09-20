using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;
using DotNet.Highcharts;
using RoyalApps.ViewModels.FinancesViewModels;

namespace RoyalApps.Repositories
{
    public interface IFinancesRepository
    {
        IList<new_wplatyzaliczkiczynszowej> GetIncomesByCommunity(SessionContainer sessionContainer);
        IList<new_fakturawprowadzanie> GetBillsByCommunity(SessionContainer sessionContainer);
        IList<Invoice> GetInvoicesByCommunity(SessionContainer sessionContainer);
        IList<new_czynsz> GetRentByCommunity(SessionContainer sessionContainer);
        Highcharts GenerateRentDiagram(SessionContainer sessionContainer);
        Highcharts GenerateIncomesDiagram(SessionContainer sessionContainer);
        Highcharts GenerateBillsDiagram(SessionContainer sessionContainer);
        Highcharts GenerateInvoicesDiagram(SessionContainer sessionContainer);
        List<new_firma> GetIssuersList();
        bool SaveBillToCrm(BillsViewModel bill, SessionContainer sessionContainer);
        new_fakturawprowadzanie GetBillFromCrm(Guid billId);
        bool DeleteBillFromCrm(Guid billId);
        Highcharts GenerateBalanceDiagram(SessionContainer sessionContainer, DateTime userPackageNarrow);
        IList<new_przychod> GetProfitsByCommunity(SessionContainer sessionContainer);
        Highcharts GenerateProfitsDiagram(SessionContainer sessionContainer);
        bool SaveProfit(ProfitViewModel profit);
    }
}