using DotNet.Highcharts;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.BillsViewModels
{

    public class BillsViewModel
    {
        public BillsViewModel(IBillsRepository billsRepository)
        {
            
        }

        public IList<new_czynsz> UserInstallments { get; set; }
        public decimal? UserBalance { get; set; }
        public Highcharts FirstDiagram { get; set; }
        public DotNet.Highcharts.Container MultiDiagramsContainer { get; set; }
        public new_czynsz PaymentDetails { get; set; }
        public string MerchantId { get; set; }
        public PagedList.IPagedList<Xrm.new_czynsz> RentResultsList { get; set; }
    }
}