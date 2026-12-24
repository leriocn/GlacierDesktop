using System;
using System.Collections.Generic;
using System.Globalization;

namespace Glacier
{
    // Chinese mainland schedules. An announced break is distinct from the
    // festival's calendar date and may include ordinary weekend days.
    internal static class HolidayCalendar
    {
        private sealed class Period
        {
            internal readonly string Name;
            internal readonly DateTime Start, End;
            internal Period(string name, int year, int month, int day, int length)
            {
                Name = name;
                Start = new DateTime(year, month, day);
                End = Start.AddDays(length - 1);
            }
        }

        // 国办发明电〔2024〕12号 https://sdjy.shunde.gov.cn/index/policy/detail.html?id=3328
        // 国办发明电〔2025〕7号 https://www.beijing.gov.cn/fuwu/bmfw/sy/jrts/202511/t20251104_4258838.html
        // 国办发明电〔2026〕10号 https://chinajob.mohrss.gov.cn/h5/c/2026-11-09/635850.shtml
        private static readonly Period[] Holidays = {
            new Period("元旦",     2025,  1,  1, 1),
            new Period("春节",     2025,  1, 28, 8),
            new Period("清明节",   2025,  4,  4, 3),
            new Period("劳动节",   2025,  5,  1, 5),
            new Period("端午节",   2025,  5, 31, 3),
            new Period("国庆中秋", 2025, 10,  1, 8),

            new Period("元旦",     2026,  1,  1, 3),
            new Period("春节",     2026,  2, 15, 9),
            new Period("清明节",   2026,  4,  4, 3),
            new Period("劳动节",   2026,  5,  1, 5),
            new Period("端午节",   2026,  6, 19, 3),
            new Period("中秋节",   2026,  9, 25, 3),
            new Period("国庆节",   2026, 10,  1, 7),

            new Period("元旦",     2027,  1,  1, 3),
            new Period("春节",     2027,  2,  5, 9),
            new Period("清明节",   2027,  4,  3, 3),
            new Period("劳动节",   2027,  5,  1, 5),
            new Period("端午节",   2027,  6,  9, 1),
            new Period("中秋节",   2027,  9, 15, 1),
            new Period("国庆节",   2027, 10,  1, 7)
        };

        private static readonly HashSet<int> Work = new HashSet<int> {
            20250126, 20250208, 20250427, 20250928, 20251011,
            20260104, 20260214, 20260228, 20260509, 20260920, 20261010,
            20270131, 20270214, 20270508, 20270926, 20271009
        };

        internal static int Status(DateTime date)
        {
            DateTime day = date.Date;
            if (Work.Contains(day.Year * 10000 + day.Month * 100 + day.Day)) return -1;
            foreach (Period p in Holidays)
            {
                if (day < p.Start) break;
                if (day <= p.End) return 1;
            }
            return 0;
        }

        internal static Dictionary<string, DateTime> Breaks(int year)
        {
            var starts = new Dictionary<string, DateTime>();
            foreach (Period p in Holidays)
                if (p.Start.Year == year) starts.Add(p.Name, p.Start);
            return starts;
        }

        internal static string Countdown(DateTime day)
        {
            day = day.Date;
            if (day.Year < Holidays[0].Start.Year) return "本年假期暂无数据";
            foreach (Period p in Holidays)
            {
                if (day > p.End) continue;
                if (day < p.Start)
                    return String.Format(CultureInfo.InvariantCulture, "距{0}假期还有 {1} 天", p.Name, (p.Start - day).Days);
                if (p.Start == p.End) return "今天是" + p.Name + "假期";
                return String.Format(CultureInfo.InvariantCulture, "{0}假期 · 第 {1} 天，共 {2} 天",
                    p.Name, (day - p.Start).Days + 1, (p.End - p.Start).Days + 1);
            }
            return "后续假期暂无数据";
        }

        private static string Occasion(DateTime day, string lunar)
        {
            int mmdd = day.Month * 100 + day.Day;
            if (mmdd == 101) return "元旦";
            if (mmdd == 501) return "劳动节";
            if (mmdd == 1001) return "国庆节";
            // A leap month carries the explicit 闰 prefix, so its dates do not
            // duplicate the regular lunar festivals. Years can end on 29 or 30.
            switch (lunar)
            {
                case "农历正月初一": return "春节";
                case "农历正月十五": return "元宵节";
                case "农历二月初二": return "龙抬头";
                case "农历三月初三": return "上巳节";
                case "农历五月初五": return "端午节";
                case "农历七月初七": return "七夕节";
                case "农历七月十五": return "中元节";
                case "农历八月十五": return "中秋节";
                case "农历九月初九": return "重阳节";
                case "农历十月初一": return "寒衣节";
                case "农历十月十五": return "下元节";
                case "农历腊月初八": return "腊八节";
                case "农历腊月廿三": return "北方小年";
                case "农历腊月廿四": return "南方小年";
                case "农历腊月廿九":
                case "农历腊月三十":
                    if (ChineseDates.Lunar(day.AddDays(1)) == "农历正月初一") return "除夕";
                    break;
            }
            switch (mmdd)
            {
                case 214: return "情人节";
                case 308: return "妇女节";
                case 312: return "植树节";
                case 401: return "愚人节";
                case 504: return "青年节";
                case 512: return "护士节";
                case 601: return "儿童节";
                case 701: return "建党节";
                case 801: return "建军节";
                case 910: return "教师节";
                case 1031: return "万圣夜";
                case 1101: return "万圣节";
                case 1224: return "平安夜";
                case 1225: return "圣诞节";
            }
            int week = (day.Day - 1) / 7 + 1;
            if (day.DayOfWeek == DayOfWeek.Sunday)
            {
                if (day.Month == 5 && week == 2) return "母亲节";
                if (day.Month == 6 && week == 3) return "父亲节";
            }
            if (day.Month == 11 && day.DayOfWeek == DayOfWeek.Thursday && week == 4)
                return "感恩节";
            string term = ChineseDates.TermOn(day);
            return term == "清明" ? "清明节" : term;
        }

        internal static string Festival(DateTime day)
        {
            return Occasion(day.Date, ChineseDates.Lunar(day));
        }

        internal static string Caption(DateTime date)
        {
            string lunar = ChineseDates.Lunar(date);
            string name = Occasion(date.Date, lunar);
            if (name.Length != 0) return name;
            int monthEnd = lunar.IndexOf('月');
            if (monthEnd < 2) return String.Empty;
            string day = lunar.Substring(monthEnd + 1);
            return day == "初一" ? lunar.Substring(2, monthEnd - 1) : day;
        }
    }
}
