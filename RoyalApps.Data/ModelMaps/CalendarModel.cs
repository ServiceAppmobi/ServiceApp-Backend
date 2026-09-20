using RoyalApps.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoyalApps.Data.ModelMaps
{
    public class CalendarModel
    {
        public virtual int Id { get; set; }
        public virtual string Userid { get; set; }
        public virtual Aspnetusers Aspnetusers { get; set; }
        public virtual string Text { get; set; }
        public virtual DateTime Datestart { get; set; }
        public virtual DateTime Dateend { get; set; }
        public virtual int? Resourceid { get; set; }
        public virtual int Typeid { get; set; }
        public virtual DateTime Version { get; set; }
        public virtual Guid Guid { get; set; }
    }
}
