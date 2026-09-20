using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    public enum AccountStatus
    {
        Paid = 100000001,
        Disabled = 100000002,
        Expired = 100000003,
        Ordered = 100000005
    }
}