using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Helpers
{
    public class LocalHelper
    {
        public Guid LocalId { get; set; }
        public string LocalFullName { get; set; }

        public LocalHelper(Guid id, string fullname)
        {
            LocalId = id;
            LocalFullName = fullname;
        }
    }
}