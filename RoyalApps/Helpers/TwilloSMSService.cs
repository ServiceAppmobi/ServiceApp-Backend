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

        public static void SendNewPassword(string ToPhoneNumber, string pass)
        {
            string messageBody = "Szanowni Państwo,\r\n\rNowe hasło do konta w systemie E-Zarzadca.net to:\n" + pass + "\n";
            messageBody += "Powyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";
            string error;
            SendSms(ToPhoneNumber, messageBody, out error);
        }
    }
}