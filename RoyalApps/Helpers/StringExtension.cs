using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;

namespace iZarzadca.Libs.Extensions
{
    public static class StringExtension
    {
        public static string RemoveNewLines(this string text)
        {
            return text.Replace(System.Environment.NewLine, " ");
        }

        public static string RemovePolishLetters(this string text)
        {
            return text
                .Replace("ą", "a")
                .Replace("Ą", "A")
                .Replace("ę", "e")
                .Replace("Ę", "E")
                .Replace("ś", "s")
                .Replace("Ś", "S")
                .Replace("ż", "z")
                .Replace("Ż", "Z")
                .Replace("ć", "c")
                .Replace("Ć", "C")
                .Replace("ź", "z")
                .Replace("Ź", "Z")
                .Replace("ń", "n")
                .Replace("Ń", "N")
                .Replace("ó", "o")
                .Replace("Ó", "O")
                .Replace("ł", "l")
                .Replace("Ł", "L");
        }

        public static string RemoveHTMLTags(this string text)
        {
            return Regex.Replace(text, "<.*?>", String.Empty);
        }

        /// <summary>
        /// Get double from string
        /// </summary>
        /// <param name="value"></param>
        /// <param name="defaultValue"></param>
        /// <returns></returns>
        public static double? GetDouble(this string value, double? defaultValue = null)
        {
            double result;

            if (!double.TryParse(value, System.Globalization.NumberStyles.Any, CultureInfo.CurrentCulture, out result) &&
                !double.TryParse(value, System.Globalization.NumberStyles.Any, CultureInfo.GetCultureInfo("en-US"), out result) &&
                !double.TryParse(value, System.Globalization.NumberStyles.Any, CultureInfo.InvariantCulture, out result))
            {
                return defaultValue;
            }

            return result;
        }

    }
}