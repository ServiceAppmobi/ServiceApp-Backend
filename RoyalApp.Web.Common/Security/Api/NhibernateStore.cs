
using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoyalApps.Web.Common.Security.Api
{

    public class NhibernateStore
    {
        private readonly IMembershipInfoProvider _membershipAdapter;
        private readonly ISessionFactory _sessionFactory;

        public NhibernateStore(IMembershipInfoProvider membershipAdapter, ISessionFactory sessionFactory)
        {
            _membershipAdapter = membershipAdapter;
            _sessionFactory = sessionFactory;
        }


        public bool IsValidUser(string user, string password)
        {
            //WsUser modelUser;
            //using (var session = _sessionFactory.OpenSession())
            //{
            //    modelUser = session.Get<WsUser>(user);
            //}
            //var isValided = _membershipAdapter.ValidateUser(user, password);
            //if (!isValided)
            //{
            //    return false;
            //}

            return true;
        }

        public bool IsValidUserId(string userId)
        {
            //WsUser modelUser;
            //using (var session = _sessionFactory.OpenSession())
            //{
            //    modelUser = session.Get<WsUser>(Convert.ToInt32(userId));
            //}
            return true;
        }
        public int GetUserId(string Username)
        {
            //using (var session = _sessionFactory.OpenSession())
            //{
            //    return session.Query<WsUser>().Where(x => x.userName == Username).Select(x => x.userId).FirstOrDefault();
            //}
            return -1;
        }
    }
}
