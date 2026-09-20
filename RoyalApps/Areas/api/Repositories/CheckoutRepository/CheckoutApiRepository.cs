using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Repositories
{
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
    public class CheckoutApiRepository : BaseRepository, ICheckoutApiRepository
    {
        public CheckoutApiRepository()
        {
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public override string ToString()
        {
            return base.ToString();
        }
    }
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member

}