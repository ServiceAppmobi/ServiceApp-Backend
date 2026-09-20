using System;
using System.Web.Mvc;
using System.Net;
using System.Collections.Specialized;
using System.Text;
using System.Security.Cryptography;
using RoyalApps.Areas.api.Repositories.ProviderRepository;
using System.Globalization;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using System.Resources;
using System.Reflection;
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Models.NotificationsModel;
using System.Web.Hosting;

namespace RoyalApps.Controllers
{
    [AllowAnonymous]
    public class PaymentController : Controller
    {
        private static string p24_CRC = "d4027fafa145197a";
        private readonly IProviderRepository providerRepository;
        private readonly INotificationsRepository notificationsRepository;
        private readonly IPushNotificationAdapter pushNotificationAdapter;
        private ResourceManager Resources = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        public PaymentController(IProviderRepository providerRepository, INotificationsRepository notificationsRepository,
            IPushNotificationAdapter pushNotificationAdapter)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                Resources = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            this.providerRepository = providerRepository;
            this.notificationsRepository = notificationsRepository;
            this.pushNotificationAdapter = pushNotificationAdapter;
        }

        [HttpPost]
        [AllowAnonymous]
        public ActionResult Przelewy()
        {
            var IpAddress = HttpContext.Request.UserHostAddress;

            string merchant_id = string.Empty;
            string pos_id = string.Empty;
            string session_id = string.Empty;
            string amount = string.Empty;
            string currency = string.Empty;
            string order_id = string.Empty;
            string method = string.Empty;
            string statement = string.Empty;
            string sign = string.Empty;

            if (Request.Params["p24_merchant_id"] != null)
                merchant_id = HttpContext.Request.Params["p24_merchant_id"];
            if (HttpContext.Request.Params["p24_pos_id"] != null)
                pos_id = HttpContext.Request.Params["p24_pos_id"];
            if (HttpContext.Request.Params["p24_session_id"] != null)
                session_id = HttpContext.Request.Params["p24_session_id"];
            if (HttpContext.Request.Params["p24_amount"] != null)
                amount = HttpContext.Request.Params["p24_amount"];
            if (HttpContext.Request.Params["p24_currency"] != null)
                currency = HttpContext.Request.Params["p24_currency"];
            if (HttpContext.Request.Params["p24_order_id"] != null)
                order_id = HttpContext.Request.Params["p24_order_id"];
            if (HttpContext.Request.Params["p24_method"] != null)
                method = HttpContext.Request.Params["p24_method"];
            if (HttpContext.Request.Params["p24_statement"] != null)
                statement = HttpContext.Request.Params["p24_statement"];
            if (HttpContext.Request.Params["p24_sign"] != null)
                sign = HttpContext.Request.Params["p24_sign"];

            WebClient client = new WebClient();

            var reqparm = new NameValueCollection();
            reqparm.Add("p24_merchant_id", merchant_id);
            reqparm.Add("p24_pos_id", pos_id);
            reqparm.Add("p24_session_id", session_id);
            reqparm.Add("p24_amount", amount);
            reqparm.Add("p24_currency", currency);
            reqparm.Add("p24_order_id", order_id);
            reqparm.Add("p24_sign", SetPrzelewy24Sign(session_id, merchant_id, amount, currency));

            byte[] response = client.UploadValues("https://secure.przelewy24.pl/trnVerify", "POST", reqparm);

            string result = Encoding.UTF8.GetString(response);

            string[] responseP24 = DeserializeResponse(result);

            //TODO Michał - obsługa null dla responseP24
            //jest to raczej nice to have niż must
            if (responseP24.Length > 0 && responseP24[0] == "0")
            {
                var userID = statement.Split('|')[1];
                var serviceId = new Guid(session_id);

                //TODO Michał lub ja - pobieranie z CRM informacji na temat culture
                //Potrzebne do ustawienia komunikatu PUSH w odpowiednim języku
                //Do zrobienia przed uruchmieniem Aplikacji w wersji EN!
                var culture = new CultureInfo("pl-PL");
                var markOrderAsPaidResult = providerRepository.MarkOrderAsPaid(serviceId);

                string message = Resources.GetString("PushProviderAcceptedYourServiceMessageText", culture);
                var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(markOrderAsPaidResult.Content.UserId);

                pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ClientServiceAccepted, serviceId.ToString());


                //TODO Michał - zapisanie informacji o płatności w encji, którą skonfigurowałem w CRM
                //technicznie - dodanie nowej metody IProviderRepository

                //TODO Michał - zwrócenie informacji o płatnościach w GetPendingOrders (pytanie czy w liście jest potrzebne) i GetPendingOrdersDetails
                //technicznie - dodanie do odpowiedzi API listy płatności pobieranej z encji, którą skonfigurowałem w CRM

                //TODO Marek - ponawianie transakcji na podstawie informacji zawatych  w GetPendingOrders? i GetPendingOrdersDetails

                //TODO Marek, Michał - przetestowanie /pl/payment/przelewy (niezdążyłem sam tego zrobić)

            }
            return null;
        }

        #region Przelewy24 private methods
        private string SetPrzelewy24Sign(string session_id, string merchant_id, string amount, string currency)
        {
            string sign = string.Empty;
            using (MD5 md5 = MD5.Create())
            {
                byte[] inputBytes = Encoding.ASCII.GetBytes(string.Format("{0}|{1}|{2}|{3}|{4}", session_id, merchant_id, amount, currency, p24_CRC));
                byte[] hashBytes = md5.ComputeHash(inputBytes);

                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < hashBytes.Length; i++)
                {
                    sb.Append(hashBytes[i].ToString("X2"));
                }
                sign = sb.ToString().ToLower();
            }
            return sign;
        }

        private string[] DeserializeResponse(string response)
        {
            try
            {
                string[] temp = response.Split('&');
                string[] result = new string[temp.Length];

                for (int i = 0; i < temp.Length; i++)
                {
                    result[i] = temp[i].Split('=')[1];
                }
                return result;
            }
            catch
            {
                return null;
            }
        }
        #endregion

    }
}