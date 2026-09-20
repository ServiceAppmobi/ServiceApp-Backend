using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RoyalApps.Web.Common.Helpers;
using Newtonsoft.Json;
using NHibernate;
using System.Threading.Tasks;

namespace RoyalApps.Web.Common.Security.Api
{
    /// <summary>
    /// Klasa odpowiedzialna za wyłapywanie żadań do api
    /// </summary>
    public class TokenInspector : DelegatingHandler
    {
        private readonly IMembershipInfoProvider _membershipAdapter;
        private readonly ISessionFactory _sessionFactory;

        public TokenInspector(IMembershipInfoProvider membershipAdapter, ISessionFactory sessionFactory)
        {
            _membershipAdapter = membershipAdapter;
            _sessionFactory = sessionFactory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            
            ////Jeśli uzytkownik posiada token
            //if (request.Headers.Contains(SecurityConfiguration.AuthenticationScheme))
            //{
            //    //pobieramy repo
            //    NhibernateStore store = new NhibernateStore(_membershipAdapter, _sessionFactory);
            //    //pobieramy zakodowany token
            //    string encryptedToken = request.Headers.GetValues(SecurityConfiguration.AuthenticationScheme).First();
            //    try
            //    {
            //        //odkodywujemy
            //        Token token = Token.Decrypt(encryptedToken);
            //        //sprawdzamu id uzytkownika
            //        bool isValidUserId = store.IsValidUserId(token.UserId);
            //        //sprawdzamy wewrsje aplikacji
            //        bool isValidAppId = true;

            //        //spradzamy date żadania z limited ustawionym
            //        var isDateValid = IsDateValid(request);
            //        if (!isDateValid)
            //        {
            //            HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, "Token expired");
            //            return Task.FromResult(reply);
            //        }

            //        var isTokenValid = IsTokenValid(request, token);

            //        //if (MemoryCache.Default.Contains(encryptedToken))
            //        //{
            //        //    HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, "Cache error");
            //        //    return Task.FromResult(reply);
            //        //}
            //        //else
            //        //{
                   
            //        //    MemoryCache.Default.Add(encryptedToken, token.UserId.ToString(),
            //        //                            DateTimeOffset.UtcNow.AddMinutes(SecurityConfiguration.ValidityPeriodInMinutes));
            //        //}

            //        //wynik
            //        if (!isValidUserId || !isValidAppId)
            //        {
            //            HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, "Invalid indentity or client machine.");
            //            return Task.FromResult(reply);
            //        }
            //    }
            //    catch (Exception ex)
            //    {
            //        HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, ex.Message.ToString());
            //        return Task.FromResult(reply);
            //    }
            //}
            //    //Jeśli chce się zalogować
            //else if (request.Content.ReadAsStringAsync().Result != null)
            //{
            //    var data = request.Content.ReadAsStringAsync().Result;
            //    var model2 = JsonConvert.DeserializeObject<LoginModel>(data);
            //    if(model2 != null)
            //    {
            //        request.Headers.Date = new DateTimeOffset(DateTime.Now, DateTime.Now - DateTime.UtcNow);
            //        return base.SendAsync(request, cancellationToken);
            //    }

            //    HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, "Request is missing authorization token.");
            //    return Task.FromResult(reply);
            //}
            //    //Jeśli brak tokena
            //else
            //{
            //    HttpResponseMessage reply = request.CreateErrorResponse(HttpStatusCode.Unauthorized, "Request is missing authorization token.");
            //    return Task.FromResult(reply);
            //}

            return base.SendAsync(request, cancellationToken);
        }

        private bool IsTokenValid(HttpRequestMessage request, Token token)
        {
            var Now = DateTime.Now;
            DateTime MyDateTime = new DateTime();
            MyDateTime = DateTime.Parse(token.TimeSpan);
            if (MyDateTime >= Now.AddMinutes(SecurityConfiguration.ValidityPeriodInMinutes)
                || MyDateTime <= Now.AddMinutes(-SecurityConfiguration.ValidityPeriodInMinutes))
            {
                return false;
            }
            return true;
        }


        private bool IsDateValid(HttpRequestMessage requestMessage)
        {
            var utcNow = DateTime.UtcNow;
            var date = requestMessage.Headers.Date.Value.UtcDateTime;
            if (date >= utcNow.AddMinutes(SecurityConfiguration.ValidityPeriodInMinutes)
                || date <= utcNow.AddMinutes(-SecurityConfiguration.ValidityPeriodInMinutes))
            {
                return false;
            }
            return true;
        }
    }



    public class LoginModel
    {
        public string UserName { get; set; }
        public string Password { get; set; }
        public string ApplicationId { get; set; }
    }
}
