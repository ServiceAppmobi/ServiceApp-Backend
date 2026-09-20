using System;
using System.Text;
using System.Collections.Generic;

namespace RoyalApps.Model
{

    public class Aspnetuserroles
    {
        public virtual string userid { get; set; }
        public virtual string roleid { get; set; }
        public virtual Aspnetusers aspnetusers { get; set; }
        public virtual Aspnetroles aspnetroles { get; set; }
        #region NHibernate Composite Key Requirements
        public override bool Equals(object obj)
        {
            if (obj == null) return false;
            var t = obj as Aspnetuserroles;
            if (t == null) return false;
            if (userid == t.userid
             && roleid == t.roleid)
                return true;

            return false;
        }
        public override int GetHashCode()
        {
            int hash = GetType().GetHashCode();
            hash = (hash * 397) ^ userid.GetHashCode();
            hash = (hash * 397) ^ roleid.GetHashCode();

            return hash;
        }
        #endregion
    }
}
