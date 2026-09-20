using DotNet.Highcharts;
using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface IBillsRepository
    {
        IList<new_czynsz> UserInstallments(SessionContainer sessionContainer, DateTime userPackageNarrow);
        decimal? UserBalance(SessionContainer sessionContainer);
        Highcharts GenerateFirstDiagram(SessionContainer sessionContainer, DateTime userPackageNarrow);
        bool UpdateBillStatus(string billId);
        bool AddNewPayment(string amount, string loggedUserId, string rentId);
        new_czynsz PaymentDetails(string id);
        bool UpdateBillStatusForUser(string userId);
        string GetCommunityMerchantId(SessionContainer sessionContainer);
        void RegistrationShowRentToMD(SessionContainer sessionContainer, new_czynsz Rent);
        void RegistrationPrintRentToMD(SessionContainer sessionContainer, new_czynsz rent);
        Highcharts GenerateBalanceDiagram(SessionContainer sessionContainer, DateTime userPackageNarrow);
    }
}
