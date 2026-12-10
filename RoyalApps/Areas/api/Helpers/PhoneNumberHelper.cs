using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoyalApps.Areas.api.Helpers
{
    /// <summary>
    /// Converts mobile numbers to an international format using the dialing prefix
    /// configured for the selected country in CRM.
    /// </summary>
    public static class PhoneNumberHelper
    {
        public static string Normalize(string phone, string countryPrefix)
        {
            if (string.IsNullOrWhiteSpace(phone))
                throw new ArgumentException("A mobile phone number is required.", nameof(phone));

            var digits = Regex.Replace(phone, @"\\D", string.Empty);
            var prefixDigits = Regex.Replace(countryPrefix ?? string.Empty, @"\\D", string.Empty);

            if (digits.Length == 0)
                throw new ArgumentException("The mobile phone number is invalid.", nameof(phone));

            // Keep an explicitly supplied international country code.
            if (phone.TrimStart().StartsWith("+", StringComparison.Ordinal))
                return "+" + digits;

            if (digits.StartsWith("00", StringComparison.Ordinal))
                return "+" + digits.Substring(2);

            if (prefixDigits.Length == 0)
                throw new ArgumentException("The selected country has no configured dialing prefix.", nameof(countryPrefix));

            // Avoid adding the country prefix twice.
            if (digits.StartsWith(prefixDigits, StringComparison.Ordinal))
                return "+" + digits;

            return "+" + prefixDigits + digits;
        }
    }
}