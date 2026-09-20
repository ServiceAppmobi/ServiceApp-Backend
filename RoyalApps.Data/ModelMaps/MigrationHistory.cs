using System;
using System.Text;
using System.Collections.Generic;


namespace RoyalApps.Model
{

    public class Migrationhistory
    {
        public virtual string migrationid { get; set; }
        public virtual string contextkey { get; set; }
        public virtual byte[] model { get; set; }
        public virtual string productversion { get; set; }
        #region NHibernate Composite Key Requirements
        public override bool Equals(object obj)
        {
            if (obj == null) return false;
            var t = obj as Migrationhistory;
            if (t == null) return false;
            if (migrationid == t.migrationid
             && contextkey == t.contextkey)
                return true;

            return false;
        }
        public override int GetHashCode()
        {
            int hash = GetType().GetHashCode();
            hash = (hash * 397) ^ migrationid.GetHashCode();
            hash = (hash * 397) ^ contextkey.GetHashCode();

            return hash;
        }
        #endregion
    }
}
