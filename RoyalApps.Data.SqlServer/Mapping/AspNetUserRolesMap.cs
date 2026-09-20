using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{


    public class AspnetuserrolesMap : ClassMap<Aspnetuserroles>
    {

        public AspnetuserrolesMap()
        {
            Table("AspNetUserRoles");
            LazyLoad();
            CompositeId().KeyProperty(x => x.userid, "UserId")
                         .KeyProperty(x => x.roleid, "RoleId");
            References(x => x.aspnetusers).Column("UserId");
            References(x => x.aspnetroles).Column("RoleId");
        }
    }
}
