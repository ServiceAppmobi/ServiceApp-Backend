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
        /// Wysyłka smsa za pomocą Twilio.
        /// </summary>
        /// <param name="phone">nr telefonu</param>
        /// <param name="msg">wiadomość</param>
        /// <param name="client">WebClient (kept for signature compatibility)</param>
        /// <returns>bool</returns>
        public static bool SendSMS(string phone, string msg, WebClient client)
        {
            string result = NormalizePhoneDigits(phone);
            if (string.IsNullOrEmpty(result))
            {
                return false;
            }

            string twilioError;
            if (TwilloSMSService.SendSms("+" + result, msg ?? string.Empty, out twilioError))
            {
                return true;
            }

            Trace.TraceError("SmsHelper Twilio send failed for prefix +{0}: {1}",
                result.Length >= 2 ? result.Substring(0, 2) : result,
                twilioError ?? "unknown error");
            return false;
        }
    
        /// <summary>
        /// Sends a registration verification code: WhatsApp authentication template
        /// first (when enabled and configured), existing Twilio SMS as fallback on
        /// missing config or any WhatsApp failure.
        /// </summary>
        public static bool SendVerificationCode(string phone, string code, string smsMessage, WebClient client)
        {
            string result = NormalizePhoneDigits(phone);
            if (string.IsNullOrEmpty(result))
            {
                return false;
            }

            if (TwilloSMSService.IsWhatsAppOtpConfigured())
            {
                string whatsappError;
                if (TwilloSMSService.SendWhatsAppOtp("+" + result, code, out whatsappError))
                {
                    return true;
                }

                Trace.TraceError("SmsHelper WhatsApp OTP failed for prefix +{0}, falling back to SMS: {1}",
                    result.Length >= 2 ? result.Substring(0, 2) : result,
                    whatsappError ?? "unknown error");
            }

            return SendSMS(phone, smsMessage, client);
        }
    }
}
