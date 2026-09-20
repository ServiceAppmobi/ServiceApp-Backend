using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{


    public class AspnetuserclaimsMap : ClassMap<Aspnetuserclaims>
    {

        public AspnetuserclaimsMap()
        {
            Table("AspNetUserClaims");
            LazyLoad();
            Id(x => x.id).GeneratedBy.Identity().Column("Id");
            References(x => x.aspnetusers).Column("User_Id");
            Map(x => x.claimtype).Column("ClaimType");
            Map(x => x.claimvalue).Column("ClaimValue");
        }
    }
}
