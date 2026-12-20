using System;
using System.Globalization;

namespace LiquidWidget.Services;

/// <summary>
/// 农历：直接用 .NET 自带的 ChineseLunisolarCalendar，不背表、不联网。
/// 月份按"正月…腊月"，日期按"初一…三十"，闰月标出来。
/// </summary>
public static class LunarService
{
    private static readonly ChineseLunisolarCalendar Calendar = new();

    private static readonly string[] MonthNames =
    {
        "", "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊",
    };

    private static readonly string[] DayNames =
    {
        "", "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
        "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
        "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十",
    };

    /// <summary>返回形如「八月廿三」；闰月返回「闰六月十二」。</summary>
    public static string Describe(DateTime date)
    {
        try
        {
            var time = date.Date;
            int year = Calendar.GetYear(time);
            int month = Calendar.GetMonth(time);
            int day = Calendar.GetDayOfMonth(time);

            int leapMonth = Calendar.GetLeapMonth(year);
            bool leap = leapMonth > 0 && month == leapMonth;
            if (leapMonth > 0 && month >= leapMonth) month--;

            string monthName = month >= 1 && month < MonthNames.Length ? MonthNames[month] : month.ToString(CultureInfo.InvariantCulture);
            string dayName = day >= 1 && day < DayNames.Length ? DayNames[day] : day.ToString(CultureInfo.InvariantCulture);
            return (leap ? "闰" : "") + monthName + "月" + dayName;
        }
        catch
        {
            return "";
        }
    }

    /// <summary>今天是否农历初一（卡片上用来提醒换月）。</summary>
    public static bool IsFirstDay(DateTime date)
    {
        try { return Calendar.GetDayOfMonth(date.Date) == 1; }
        catch { return false; }
    }
}