using System;
using System.Configuration;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using RoyalApps.Helpers;

namespace RoyalApps.Areas.api.Helpers
{
    /// <summary>
    /// SMS helper
    /// </summary>
    public static class SmsHelper
    {
        /// <summary>
        /// Normalizes a phone number to international digits without leading '+' or '00'.
        /// </summary>
        public static string NormalizePhoneDigits(string phone)
        {
            string digits = Regex.Replace(phone ?? string.Empty, @"[^\d]", "");
            if (digits.StartsWith("00"))
            {
                digits = digits.Substring(2);
            }

            return digits;
        }

        /// <summary>
        /// Wysyłka smsa za pomocą SMS API z automatycznym fallbackiem na Twilio.
        /// </summary>
        /// <param name="phone">nr telefonu</param>
        /// <param name="msg">wiadomość</param>
        /// <param name="client">WebClient</param>
        /// <returns>bool</returns>
        public static bool SendSMS(string phone, string msg, WebClient client)
        {
            string result = NormalizePhoneDigits(phone);
            if (string.IsNullOrEmpty(result))
            {
                return false;
            }

            string username = ConfigurationManager.AppSettings["SmsApiUsername"];
            string password = ConfigurationManager.AppSettings["SmsApiPassword"];
            string smsApiError = null;

            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    string uri = string.Format(
                        "https://ssl.smsapi.pl/sms.do?username={0}&password={1}&to={2}&message={3}&encoding=utf-8",
                        Uri.EscapeDataString(username.Trim()),
                        Uri.EscapeDataString(password.Trim()),
                        Uri.EscapeDataString(result),
                        Uri.EscapeDataString(msg ?? string.Empty)
                    );
                    string response = client.DownloadString(new Uri(uri));
                    if (!string.IsNullOrWhiteSpace(response) && response.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return true;
                    }

                    smsApiError = string.IsNullOrWhiteSpace(response) ? "Empty SMSAPI response" : response.Trim();
                    Trace.TraceWarning("SmsHelper SMSAPI failed for prefix +{0}: {1}. Falling back to Twilio.",
                        result.Length >= 2 ? result.Substring(0, 2) : result, smsApiError);
                }
                catch (Exception ex)
                {
                    smsApiError = ex.Message;
                    Trace.TraceWarning("SmsHelper SMSAPI exception for prefix +{0}: {1}. Falling back to Twilio.",
                        result.Length >= 2 ? result.Substring(0, 2) : result, smsApiError);
                }
            }

            string twilioError;
            if (TwilloSMSService.SendSms("+" + result, msg ?? string.Empty, out twilioError))
            {
                return true;
            }

            Trace.TraceError("SmsHelper failed on both SMSAPI ({0}) and Twilio ({1}) for prefix +{2}.",
                smsApiError ?? "not configured",
                twilioError ?? "unknown error",
                result.Length >= 2 ? result.Substring(0, 2) : result);
            return false;
        }
    }
}