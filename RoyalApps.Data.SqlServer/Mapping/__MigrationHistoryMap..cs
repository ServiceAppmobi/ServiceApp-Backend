using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;


namespace RoyalApps.Maps
{


    public class MigrationhistoryMap : ClassMap<Migrationhistory>
    {

        public MigrationhistoryMap()
        {
            Table("__MigrationHistory");
            LazyLoad();
            CompositeId().KeyProperty(x => x.migrationid, "MigrationId")
                         .KeyProperty(x => x.contextkey, "ContextKey");
            Map(x => x.model).Column("Model").Not.Nullable();
            Map(x => x.productversion).Column("ProductVersion").Not.Nullable();
        }
    }
}
