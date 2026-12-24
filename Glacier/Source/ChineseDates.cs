using System;
using System.Globalization;

namespace Glacier
{
    internal static class ChineseDates
    {
        static readonly string[] Months = {
            "正","二","三","四","五","六","七","八","九","十","十一","腊"
        };
        const string Digits = "一二三四五六七八九十";

        public static string Lunar(DateTime local)
        {
            var calendar = new ChineseLunisolarCalendar();
            DateTime day = local.Date;
            if (day < calendar.MinSupportedDateTime || day > calendar.MaxSupportedDateTime)
                return "农历暂无数据";
            int month = calendar.GetMonth(day);
            int leap = calendar.GetLeapMonth(calendar.GetYear(day));
            bool extra = leap == month;
            if (leap > 0 && month >= leap) --month;
            int n = calendar.GetDayOfMonth(day);
            string date = n == 30 ? "三十" : n == 20 ? "二十" :
                (n <= 10 ? "初" : n < 20 ? "十" : "廿") + Digits[(n - 1) % 10];
            return "农历" + (extra ? "闰" : "") + Months[month - 1] + "月" + date;
        }

        // Start at apparent solar longitude 0 degrees, then step 15 degrees.
        // https://www.hko.gov.hk/sc/gts/time/24solarterms.htm
        static readonly string[] Terms = {
            "春分","清明","谷雨","立夏","小满","芒种","夏至","小暑","大暑","立秋","处暑","白露",
            "秋分","寒露","霜降","立冬","小雪","大雪","冬至","小寒","大寒","立春","雨水","惊蛰"
        };

        // Hong Kong Observatory, Gregorian-Lunar Calendar Conversion Tables.
        // The two days per month are civil dates in UTC+8, January to December.
        // https://www.hko.gov.hk/tc/gts/time/calendar/pdf/files/2025.pdf
        // https://www.hko.gov.hk/tc/gts/time/calendar/pdf/files/2026.pdf
        // https://www.hko.gov.hk/tc/gts/time/calendar/pdf/files/2027.pdf
        static readonly byte[,] TermDays = {
            { 5,20, 3,18, 5,20, 4,20, 5,21, 5,21, 7,22, 7,23, 7,23, 8,23, 7,22, 7,21 },
            { 5,20, 4,18, 5,20, 5,20, 5,21, 5,21, 7,23, 7,23, 7,23, 8,23, 7,22, 7,22 },
            { 5,20, 4,19, 6,21, 5,20, 6,21, 6,21, 7,23, 8,23, 8,23, 8,23, 7,22, 7,22 }
        };

        internal static string TermOn(DateTime local)
        {
            DateTime date = local.Date;
            if (date.Year < 1901 || date.Year > 2100) return String.Empty;
            int next = SectorBeforeMidnight(date.AddDays(1));
            return next == SectorBeforeMidnight(date) ? String.Empty : Terms[next];
        }

        public static string Term(DateTime local)
        {
            DateTime date = local.Date;
            if (date.Year < 1901 || date.Year > 2100) return "节气暂无数据";
            int current = SectorBeforeMidnight(date);
            // Comparing two China Standard Time midnights gives the civil date,
            // even when the instant falls on the previous UTC day.
            for (int offset = 0; offset <= 16; ++offset)
            {
                int next = SectorBeforeMidnight(date.AddDays(offset + 1));
                if (next == current) continue;
                if (offset == 0) return "今日" + Terms[next];
                return Terms[current] + " · 距" + Terms[next] + " " +
                       offset.ToString(CultureInfo.InvariantCulture) + " 天";
            }
            return Terms[current];
        }

        // Truncated VSOP87D terrestrial longitude. Each triple is amplitude
        // (10^-8 rad), phase and frequency per Julian millennium from J2000.
        static readonly double[] L0 = {
            3341656,4.6692568,6283.07585, 34894,4.6261,12566.1517, 3497,2.7441,5753.3849,
            3418,2.8289,3.5231, 3136,3.6277,77713.7715, 2676,4.4181,7860.4194,
            2343,6.1352,3930.2097, 1324,.7425,11506.7698, 1273,2.0371,529.691,
            1199,1.1096,1577.3435, 990,5.233,5884.927, 902,2.045,26.298,
            857,3.508,398.149, 780,1.179,5223.694, 753,2.533,5507.553,
            505,4.583,18849.228, 492,4.205,775.523, 357,2.920,.067,
            317,5.849,11790.629, 284,1.899,796.298, 271,.315,10977.079,
            243,.345,5486.778, 206,4.806,2544.314, 205,1.869,5573.143,
            202,2.458,6069.777, 156,.833,213.299, 132,3.411,2942.463,
            126,1.083,20.775, 115,.645,.980, 103,.636,4694.003,
            102,.976,15720.839, 102,4.267,7.114, 99,6.21,2146.17,
            98,.68,155.42, 86,5.98,161000.69, 85,1.30,6275.96,
            85,3.67,71430.70, 80,1.81,17260.15, 79,3.04,12036.46,
            75,1.76,5088.63, 74,3.50,3154.69, 74,4.68,801.82,
            70,.83,9437.76, 62,3.98,8827.39, 61,1.82,7084.90,
            57,2.78,6286.60, 56,4.39,14143.50, 56,3.47,6279.55,
            52,.19,12139.55, 52,1.33,1748.02, 51,.28,5856.48,
            49,.49,1194.45, 41,5.37,8429.24, 41,2.40,19651.05,
            39,6.17,10447.39, 37,6.04,10213.29, 37,2.57,1059.38,
            36,1.71,2352.87, 36,1.78,6812.77, 33,.59,17789.85,
            30,.44,83996.85, 30,2.74,1349.87, 25,3.16,4690.48
        };
        static readonly double[] L1 = {
            206059,2.678235,6283.07585, 4303,2.6351,12566.1517, 425,1.590,3.523,
            119,5.796,26.298, 109,2.966,1577.344, 93,2.59,18849.23,
            72,1.14,529.69, 68,1.87,398.15, 67,4.41,5507.55, 59,2.89,5223.69,
            56,2.17,155.42, 45,.40,796.30, 36,.47,775.52, 29,2.65,7.11,
            21,5.34,.98, 19,1.85,5486.78, 19,4.97,213.30
        };
        static double Sum(double[] terms, double t)
        {
            double value = 0;
            for (int i = 0; i < terms.Length; i += 3)
                value += terms[i] * Math.Cos(terms[i + 1] + terms[i + 2] * t);
            return value;
        }

        // Approximate TT-UT seconds at decade boundaries, estimated after 2020.
        static readonly double[] Seconds = { -2.8,10,21,24,24,29,33,40,51,57,64,66,69,70,78,90,106,124,145,170,200,225 };
        static readonly DateTime EpochInChina = new DateTime(2000, 1, 1, 20, 0, 0);
        const double Rad = Math.PI / 180;
        static int SectorBeforeMidnight(DateTime date)
        {
            if (date.Year >= 2025 && date.Year <= 2027)
            {
                int row = date.Year - 2025, column = (date.Month - 1) * 2;
                int previous = 18 + column; // December solstice precedes January's first term.
                if (date.Day > TermDays[row, column]) ++previous;
                if (date.Day > TermDays[row, column + 1]) ++previous;
                return previous % 24;
            }
            int decade = (date.Year - 1900) / 10;
            double f = (date.Year % 10 + (date.DayOfYear - 1) / 365.25) / 10;
            double seconds = Seconds[decade] * (1 - f) + Seconds[decade + 1] * f;
            double t = ((date - EpochInChina).TotalDays + seconds / 86400.0) / 365250;
            double l2 = 52919 + 8720*Math.Cos(1.0721+6283.0758*t) + 309*Math.Cos(.867+12566.152*t);
            double l3 = 289*Math.Cos(5.844+6283.076*t) - 35;
            double earth = 175347046 + Sum(L0, t) + t * (628331966747.0 + Sum(L1, t) + t * (l2 + t*l3));
            double sun = 180 + earth * 1e-8 / Rad;
            double node = (125.04452 - 19341.36261*t) * Rad;
            double moon = (218.3165 + 4812678.813*t) * Rad;
            double nutation = -17.2*Math.Sin(node) - 1.32*Math.Sin(2*sun*Rad)
                            - .23*Math.Sin(2*moon) + .21*Math.Sin(2*node);
            double radius = 1.00014 - .01671*Math.Cos(6.24006 + 6283.01955*t);
            double apparent = sun + (nutation - 20.4898/radius - .09033) / 3600;
            return ((int)Math.Floor(apparent / 15) % 24 + 24) % 24;
        }
    }
}
