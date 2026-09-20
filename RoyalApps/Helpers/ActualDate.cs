using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Helpers
{
    public static class ActualDate
    {
        public static DateTime GetActualDate()
        {
            DateTime timeUtc = DateTime.UtcNow;
            TimeZoneInfo kstZone = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
            DateTime kstTime = TimeZoneInfo.ConvertTimeFromUtc(timeUtc, kstZone);

            return kstTime;
        }
    }
}