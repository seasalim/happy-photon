namespace HappyPhoton.Services;

/// <summary>The days on which Help &amp; About hints at its snowfall.</summary>
internal static class SeasonalHint
{
    /// <summary>20 December to 1 January inclusive, by the clock's local date.</summary>
    public static bool IsHintDay(TimeProvider clock)
    {
        var today = clock.GetLocalNow();

        return today.Month == 12 ? today.Day >= 20 : today is { Month: 1, Day: 1 };
    }
}
