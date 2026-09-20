using System;
using System.Text;
using System.Collections.Generic;
namespace RoyalApps.Model
{
    public class Aspnetuserdetails
    {
        public virtual string userid { get; set; }
        public virtual Aspnetusers aspnetusers { get; set; }
        public virtual string useridcrm { get; set; }
        public virtual string useremail { get; set; }
        public virtual bool isEmailConfirmed { get; set; }
        public virtual string userphone { get; set; }
        public virtual string usercommunityid { get; set; }
        public virtual string username { get; set; }
        public virtual string usersurname { get; set; }
        public virtual int userischangedpass { get; set; }
        public virtual string authType { get; set; }
        public virtual string StripeCustomerId { get; set; }
        public virtual string StripeSubscriptionId { get; set; }
        public virtual bool? IsSubscriptionActive { get; set; }
      

    }
}
