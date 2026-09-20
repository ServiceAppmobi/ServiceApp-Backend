using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{


    public class AspnetuserloginsMap : ClassMap<Aspnetuserlogins>
    {

        public AspnetuserloginsMap()
        {
            Table("AspNetUserLogins");
            LazyLoad();
            CompositeId().KeyProperty(x => x.userid, "UserId")
                         .KeyProperty(x => x.loginprovider, "LoginProvider")
                         .KeyProperty(x => x.providerkey, "ProviderKey");
            References(x => x.aspnetusers).Column("UserId");
        }
    }
}
