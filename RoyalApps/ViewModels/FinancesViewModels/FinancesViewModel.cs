using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;
using DotNet.Highcharts;
using Microsoft.Xrm.Sdk.Metadata;

namespace RoyalApps.ViewModels.FinancesViewModels
{
    public class FinancesViewModel
    {
        public PagedList.IPagedList<new_wplatyzaliczkiczynszowej> Incomes { get; set; }
        public PagedList.IPagedList<new_fakturawprowadzanie> Bills { get; set; }
        public PagedList.IPagedList<Invoice> Invoices { get; set; }
        public PagedList.IPagedList<new_czynsz> Rent { get; set; }
        public PagedList.IPagedList<new_przychod> Profits { get; set; }
        public Highcharts IncomesChart { get; set; }
        public Highcharts BillsChart { get; set; }
        public Highcharts InvoicesChart { get; set; }
        public Highcharts RentChart { get; set; }
        public Highcharts BalanceChart { get; set; }
        public Highcharts ProfitsChart { get; set; }    
    }
}