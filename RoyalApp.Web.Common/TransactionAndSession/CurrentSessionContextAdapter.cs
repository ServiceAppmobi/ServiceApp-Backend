using System.ServiceModel.Channels;
using RoyalApps.Web.Common.Security;
using NHibernate;
using NHibernate.Context;
using ISession = NHibernate.ISession;

namespace RoyalApps.Web.Common
{
    public class CurrentSessionContextAdapter : ICurrentSessionContextAdapter
    {
        public bool HasBind(ISessionFactory sessionFactory)
        {
            return CurrentSessionContext.HasBind(sessionFactory);
        }

        public ISession Unbind(ISessionFactory sessionFactory)
        {
            return CurrentSessionContext.Unbind(sessionFactory);

        }

        NHibernate.ISession ICurrentSessionContextAdapter.Unbind(ISessionFactory sessionFactory)
        {
            throw new System.NotImplementedException();
        }

        public static ISession CurrentSession
        {
            get;
            set;
        }
        public static IUserSession CurrentUserSession
        {
            get;
            set;
        }
    }
}