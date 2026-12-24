using System;
using System.Collections.Generic;
using System.Linq;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Helpers;

public static class CalendarHelper
{
    public static readonly Dictionary<(int month, int day), string> TurkishHolidays = new()
    {
        { (1,  1),  "Yılbaşı"           },
        { (4,  23), "23 Nisan"          },
        { (5,  1),  "İşçi Bayramı"      },
        { (5,  19), "19 Mayıs"          },
        { (7,  15), "15 Temmuz"         },
        { (8,  30), "30 Ağustos"        },
        { (10, 29), "Cumhuriyet Bayramı" },
    };

    /// <summary>Pazartesi ile başlayan 6 haftalık (42 günlük) ay görünümü.</summary>
    public static List<CalendarDay> BuildMonth(int year, int month, DateTime today)
    {
        var first = new DateTime(year, month, 1);
        var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));

        return Enumerable.Range(0, 42).Select(i =>
        {
            var date = start.AddDays(i);
            bool isCurrent = date.Month == month;
            string? holiday = isCurrent ? TurkishHolidays.GetValueOrDefault((date.Month, date.Day)) : null;
            return new CalendarDay
            {
                Day = date.Day, Date = date, IsCurrentMonth = isCurrent,
                IsToday        = isCurrent && date == today.Date,
                IsWeekend      = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
                IsSpecialDay   = holiday != null,
                SpecialDayName = holiday,
            };
        }).ToList();
    }
}
