using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoyalApps.Areas.api.Helpers
{
    public static class SmsVerificationRateLimiter
    {
        private static readonly TimeSpan ShortWindow = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan DailyWindow = TimeSpan.FromHours(24);
        private const int MaxRequests = 3;
        private static readonly ConcurrentDictionary<string, List<DateTime>> Requests =
            new ConcurrentDictionary<string, List<DateTime>>();

        public static bool TryReserve(string phone, DateTime now, out TimeSpan retryAfter)
        {
            var key = Normalize(phone);
            if (string.IsNullOrEmpty(key))
            {
                retryAfter = TimeSpan.Zero;
                return false;
            }

            var timestamps = Requests.GetOrAdd(key, _ => new List<DateTime>());
            lock (timestamps)
            {
                timestamps.RemoveAll(timestamp => now - timestamp >= DailyWindow);

                var shortWindowStart = now - ShortWindow;
                var shortWindowRequests = timestamps.Where(timestamp => timestamp > shortWindowStart).ToList();
                if (shortWindowRequests.Count >= MaxRequests)
                {
                    retryAfter = shortWindowRequests.Min() + ShortWindow - now;
                    return false;
                }

                if (timestamps.Count >= MaxRequests)
                {
                    retryAfter = timestamps.Min() + DailyWindow - now;
                    return false;
                }

                timestamps.Add(now);
                retryAfter = TimeSpan.Zero;
                return true;
            }
        }

        private static string Normalize(string phone)
        {
            return string.IsNullOrWhiteSpace(phone)
                ? string.Empty
                : Regex.Replace(phone, @"[^0-9]", string.Empty);
        }
    }
}