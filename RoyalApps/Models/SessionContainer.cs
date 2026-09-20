using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;
using RoyalApps.Model;

namespace RoyalApps.Models
{
    public class SessionContainer
    {
        // true oznacza, że użytkownik jest adminem
        public bool IsUserAdmin { get; set; }
        public bool CanUserBeAdmin { get; set; }
        public bool CanUserBeTenant { get; set; }
        // lista wspólnot dla admina
        public IList<Account> Communities { get; set; }
        // aktualnie wybrana wspólnota z listy
        public Account ChosenCommunity { get; set; }
        public Aspnetuserdetails UserDetails { get; set; }
        public string UserStatus { get; set; }
        public string UserPanel { get; set; }
        public DateTime UserPackageNarrow { get; set; }
        public string BasicUserOption { get; set; }
        public IList<Contact> Contact { get; set; }
        public TransactionCurrency Currency { get; set; }
        public IList<Account> Account { get; set; }
        public string PanelLanguage { get; set; }
        public DateTime CalendardStartDate { get; set; }
    }
}