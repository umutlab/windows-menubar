using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;
using Windows_10_MenuBar.Services;
using Xunit;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace MenuBar.Tests;

public class CalendarMonthTests
{
    [Theory]
    [InlineData(2026, 2)]  // pazar günü başlar
    [InlineData(2027, 2)]  // tam 4 hafta
    [InlineData(2026, 12)] // sonraki yıla taşar
    public void Always_fills_six_consecutive_weeks_from_monday(int year, int month)
    {
        var days = CalendarHelper.BuildMonth(year, month, new DateTime(2026, 1, 1));

        Assert.Equal(42, days.Count);
        Assert.Equal(DayOfWeek.Monday, days[0].Date.DayOfWeek);
        Assert.All(Enumerable.Range(1, 41), i => Assert.Equal(days[i - 1].Date.AddDays(1), days[i].Date));
        Assert.Equal(DateTime.DaysInMonth(year, month), days.Count(d => d.IsCurrentMonth));
    }

    [Fact]
    public void Marks_today_and_holidays()
    {
        var days = CalendarHelper.BuildMonth(2026, 10, new DateTime(2026, 10, 29, 15, 0, 0));

        var today = Assert.Single(days, d => d.IsToday);
        Assert.Equal(29, today.Day);
        Assert.Equal("Cumhuriyet Bayramı", today.SpecialDayName);
    }
}

public class BarThemeTests
{
    [Theory]
    [InlineData("#E8E8E8", BarTheme.DarkText)]
    [InlineData("#FFF", BarTheme.DarkText)]
    [InlineData("#1A1A1A", BarTheme.LightText)]
    [InlineData("#00081A", BarTheme.LightText)]
    [InlineData("bozuk", BarTheme.LightText)]
    public void Text_stays_readable_on_the_bar_color(string background, string expected)
        => Assert.Equal(expected, BarTheme.TextColorFor(background));

    [Theory]
    [InlineData(12, 7, 20, true)]
    [InlineData(20, 7, 20, false)]
    [InlineData(23, 20, 7, true)]  // gece yarısını aşan aralık
    [InlineData(3, 20, 7, true)]
    [InlineData(12, 20, 7, false)]
    public void Light_hours_may_cross_midnight(int hour, int light, int dark, bool expected)
        => Assert.Equal(expected, BarTheme.IsLightHour(hour, light, dark));
}

public class WeatherIconTests
{
    [Theory]
    [InlineData(75, SymbolRegular.WeatherSnowflake24)]
    [InlineData(81, SymbolRegular.WeatherRainShowersDay24)]
    [InlineData(86, SymbolRegular.WeatherSnowflake24)]
    public void Showers_are_not_confused_with_snow_or_sun(int code, SymbolRegular expected)
        => Assert.Equal(expected, WeatherService.CodeToIcon(code));
}

public class TaskbarStateTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("0", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    [InlineData("99", 0)]
    public void Corrupt_saved_state_falls_back_to_a_visible_taskbar(string? saved, int expected)
        => Assert.Equal(expected, TaskbarService.ParseState(saved));
}

public class StartupTests
{
    [Fact]
    public void Reads_the_task_manager_switch()
    {
        Assert.False(StartupService.IsDisabledByTaskManager(null));
        Assert.False(StartupService.IsDisabledByTaskManager([2, 0, 0]));
        Assert.True(StartupService.IsDisabledByTaskManager([3, 0, 0]));
    }
}

public class BatteryTests
{
    [Theory]
    [InlineData(10, false, true)]
    [InlineData(4, false, true)]
    [InlineData(4, true, false)]
    [InlineData(11, false, false)]
    public void Warns_at_or_below_ten_percent(int level, bool charging, bool expected)
        => Assert.Equal(expected, new BatteryInfo { HasBattery = true, Level = level, IsCharging = charging }.IsLow);
}

public class IconFileTests
{
    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    public void Tray_icon_file_is_readable(int size)
    {
        using var icon = new System.Drawing.Icon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico"), size, size);
        Assert.Equal(size, icon.ToBitmap().Width);
    }
}
