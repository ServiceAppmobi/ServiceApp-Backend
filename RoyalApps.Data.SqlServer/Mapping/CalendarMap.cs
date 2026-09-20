using FluentNHibernate.Mapping;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RoyalApps.Data.ModelMaps;

namespace RoyalApps.Data.SqlServer.Mapping
{
    public class CalendarMap : ClassMap<CalendarModel>
    {

        public CalendarMap()
        {
            Table("Calendar");
            LazyLoad();
            Id(x => x.Id).GeneratedBy.Assigned().Column("Id");
            References(x => x.Aspnetusers).Column("UserId").Not.Nullable();
            Map(x => x.Text).Column("Text");
            Map(x => x.Datestart).Column("DateStart").Not.Nullable();
            Map(x => x.Dateend).Column("DateEnd").Not.Nullable();
            Map(x => x.Resourceid).Column("ResourceId");            
            Map(x => x.Typeid).Column("TypeId").Not.Nullable();
            Version(x => x.Version)
                .Column("Version")
                .Access.BackingField()
                .Generated.Always()
                .CustomSqlType("Timestamp")
                .UnsavedValue("null")
                .Not.Nullable();
            OptimisticLock.Version();
            DynamicUpdate();
        }
    }
}
