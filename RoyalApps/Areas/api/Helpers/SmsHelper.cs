using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Configuration;

namespace RoyalApps.Areas.api.Helpers
{
    /// <summary>
    /// SMS helper
    /// </summary>
    public static class SmsHelper
    {
        /// <summary>
        /// Wysyłka smsa za pomocą SMS API
        /// </summary>
        /// <param name="phone">nr telefonu</param>
        /// <param name="msg">wiadomość</param>
        /// <param name="client">WebClient</param>
        /// <returns>bool</returns>
        public static bool SendSMS(string phone, string msg, WebClient client)
        {
            // parse phone
            string result = Regex.Replace(phone, @"[^\d]", "");            
            string username = ConfigurationManager.AppSettings["SmsApiUsername"];
            string password = ConfigurationManager.AppSettings["SmsApiPassword"];
            string uri = String.Format("https://ssl.smsapi.pl/sms.do?username={0}&password={1}&to={2}&message={3}&encoding=utf-8", username, password, result, msg);
            var x = client.DownloadString(new Uri(uri));
            if (x == "ERROR:103")
            {
                return false;
            }
            else if (x.Contains("ERROR"))
            {
                return false;
            }

            return true;
        }
    }
}