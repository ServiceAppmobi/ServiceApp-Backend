using DotNet.Highcharts.Helpers;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    public class HomeScreenModel
    {
        public string PropertyBalance { get; set; }
        public string MonthlyRent { get; set; }
        public string ApartmentName { get; set; }
        public string ApartmentAddress { get; set; }
        public string PaymentDueDate { get; set; }
        public string MeetingDate { get; set; }
        public List<Payment> Payments { get; set; }
        public List<BoardMemberContact> BoardMembers { get; set; }

    }
    public class Payment
    {
        public string Date { get; set; }
        public string Amount { get; set; }
    }
    public class BoardMemberContact
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
    }
}
