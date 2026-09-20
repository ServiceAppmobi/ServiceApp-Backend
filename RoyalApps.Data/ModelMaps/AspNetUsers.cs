using System;
using System.Text;
using System.Collections.Generic;


namespace RoyalApps.Model
{
    public class Aspnetusers
    {
        public Aspnetusers()
        {
            aspnetuserclaims = new List<Aspnetuserclaims>();
            aspnetuserdetails = new List<Aspnetuserdetails>();
            aspnetuserlogins = new List<Aspnetuserlogins>();
            aspnetuserroles = new List<Aspnetuserroles>();
        }
        public virtual string id { get; set; }
        public virtual string username { get; set; }
        public virtual string passwordhash { get; set; }
        public virtual string securitystamp { get; set; }
        public virtual string discriminator { get; set; }
        public virtual IList<Aspnetuserclaims> aspnetuserclaims { get; set; }
        public virtual IList<Aspnetuserdetails> aspnetuserdetails { get; set; }
        public virtual IList<Aspnetuserlogins> aspnetuserlogins { get; set; }
        public virtual IList<Aspnetuserroles> aspnetuserroles { get; set; }
    }
}