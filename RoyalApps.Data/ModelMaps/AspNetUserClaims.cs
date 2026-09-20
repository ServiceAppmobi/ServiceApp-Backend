using System;
using System.Text;
using System.Collections.Generic;


namespace RoyalApps.Model
{

    public class Aspnetuserclaims
    {
        public virtual int id { get; set; }
        public virtual Aspnetusers aspnetusers { get; set; }
        public virtual string claimtype { get; set; }
        public virtual string claimvalue { get; set; }
    }
}
