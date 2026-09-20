using System;
using System.Text;
using System.Collections.Generic;

namespace RoyalApps.Model
{
    public class Aspnetroles
    {
        public Aspnetroles()
        {
            aspnetuserroles = new List<Aspnetuserroles>();
        }
        public virtual string id { get; set; }
        public virtual string name { get; set; }
        public virtual IList<Aspnetuserroles> aspnetuserroles { get; set; }
    }
}