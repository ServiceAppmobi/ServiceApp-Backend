using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

using System.Configuration;
using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;
using Twilio.TwiML;
using Twilio.AspNet.Mvc;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.IO;
using System.Text;

namespace RoyalApps.Helpers
{
    public static class TwilloSMSService
    {
        public static bool SendSms(string toPhoneNumber, string messageBody, out string error)
        {
            error = null;
            try
            {
                var accountSid = ConfigurationManager.AppSettings["TwilioAccountSid"];
                var authToken = ConfigurationManager.AppSettings["TwilioAuthToken"];
                var fromPhone = ConfigurationManager.AppSettings["TwilioPhoneNumber"];

                if (string.IsNullOrWhiteSpace(accountSid) ||
                    string.IsNullOrWhiteSpace(authToken) ||
                    string.IsNullOrWhiteSpace(fromPhone))
                {
                    error = "Twilio credentials not configured";
                    return false;
                }

                string digits = Regex.Replace(toPhoneNumber ?? string.Empty, @"[^\d]", "");
                if (digits.StartsWith("00"))
                {
                    digits = digits.Substring(2);
                }

                if (string.IsNullOrEmpty(digits))
                {
                    error = "Empty destination phone number";
                    return false;
                }

                string e164 = "+" + digits;
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                TwilioClient.Init(accountSid.Trim(), authToken.Trim());
                var message = MessageResource.Create(
                    body: messageBody,
                    from: new Twilio.Types.PhoneNumber(fromPhone.Trim()),
                    to: new Twilio.Types.PhoneNumber(e164)
                );

                return message != null && !string.IsNullOrWhiteSpace(message.Sid);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Trace.TraceError("Twilio SendSms failed: {0}", ex.Message);
                return false;
            }
        }

        /// <summary>
        /// True only when WhatsApp OTP is enabled and fully configured.
        /// Missing/placeholder config means: skip WhatsApp, caller falls back to SMS.
        /// </summary>
        public static bool IsWhatsAppOtpConfigured()
        {
            bool enabled;
            if (!bool.TryParse(ConfigurationManager.AppSettings["WhatsAppOtpEnabled"], out enabled) || !enabled)
            {
                return false;
            }
            return IsConfiguredValue(ConfigurationManager.AppSettings["TwilioAccountSid"])
                && IsConfiguredValue(ConfigurationManager.AppSettings["TwilioAuthToken"])
                && IsConfiguredValue(ConfigurationManager.AppSettings["TwilioWhatsAppFrom"])
                && IsConfiguredValue(ConfigurationManager.AppSettings["WhatsAppAuthTemplateSid"]);
        }

        private static bool IsConfiguredValue(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && !string.Equals(value.Trim(), "REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase);
        }

        private static string WhatsAppAddress(string phone)
        {
            string digits = Regex.Replace(phone ?? string.Empty, @"[^\d]", "");
            if (digits.StartsWith("00"))
            {
                digits = digits.Substring(2);
            }
            return string.IsNullOrEmpty(digits) ? null : "whatsapp:+" + digits;
        }

        /// <summary>
        /// Sends the registration code via a Twilio WhatsApp authentication template
        /// (ContentSid/ContentVariables). Uses the Twilio REST API directly because the
        /// bundled Twilio SDK 5.37.1 predates ContentSid support. Returns false on any
        /// config/transport/API failure so the caller can fall back to SMS.
        /// The code itself is never logged.
        /// </summary>
        public static bool SendWhatsAppOtp(string toPhoneNumber, string code, out string error)
        {
            error = null;
            try
            {
                if (!IsWhatsAppOtpConfigured())
                {
                    error = "WhatsApp OTP not configured";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(code))
                {
                    error = "Empty verification code";
                    return false;
                }
                string to = WhatsAppAddress(toPhoneNumber);
                string from = WhatsAppAddress(ConfigurationManager.AppSettings["TwilioWhatsAppFrom"]);
                if (to == null || from == null)
                {
                    error = "Empty WhatsApp phone number";
                    return false;
                }
                string accountSid = ConfigurationManager.AppSettings["TwilioAccountSid"].Trim();
                string authToken = ConfigurationManager.AppSettings["TwilioAuthToken"].Trim();
                string contentSid = ConfigurationManager.AppSettings["WhatsAppAuthTemplateSid"].Trim();
                string variable = ConfigurationManager.AppSettings["WhatsAppOtpCodeVariable"];
                variable = string.IsNullOrWhiteSpace(variable) ? "1" : variable.Trim();
                string contentVariables = "{\"" + variable + "\":\"" + code.Trim() + "\"}";

                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                string url = "https://api.twilio.com/2010-04-01/Accounts/" + Uri.EscapeDataString(accountSid) + "/Messages.json";
                string form = "From=" + Uri.EscapeDataString(from)
                    + "&To=" + Uri.EscapeDataString(to)
                    + "&ContentSid=" + Uri.EscapeDataString(contentSid)
                    + "&ContentVariables=" + Uri.EscapeDataString(contentVariables);
                byte[] payload = Encoding.UTF8.GetBytes(form);

                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "POST";
                request.ContentType = "application/x-www-form-urlencoded";
                request.Timeout = 15000;
                request.Headers[HttpRequestHeader.Authorization] =
                    "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(accountSid + ":" + authToken));
                request.ContentLength = payload.Length;
                using (Stream stream = request.GetRequestStream())
                {
                    stream.Write(payload, 0, payload.Length);
                }

                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    bool ok = (int)response.StatusCode >= 200 && (int)response.StatusCode < 300
                        && body != null && body.Contains("\"sid\"");
                    if (!ok)
                    {
                        error = "Twilio WhatsApp HTTP " + (int)response.StatusCode;
                    }
                    return ok;
                }
            }
            catch (WebException ex)
            {
                var http = ex.Response as HttpWebResponse;
                error = http != null ? "Twilio WhatsApp HTTP " + (int)http.StatusCode : ex.Message;
                Trace.TraceError("Twilio SendWhatsAppOtp failed: {0}", error);
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Trace.TraceError("Twilio SendWhatsAppOtp failed: {0}", ex.Message);
                return false;
            }
        }

        public static void SendNewPassword(string ToPhoneNumber, string pass)
        {
            string messageBody = "Szanowni Państwo,\r\n\rNowe hasło do konta w systemie E-Zarzadca.net to:\n" + pass + "\n";
            messageBody += "Powyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";
            string error;
            SendSms(ToPhoneNumber, messageBody, out error);
        }
    }
}