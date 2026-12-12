using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class SeasonalHintTests
{
    // Each row names an instant in UTC and the zone the computer is in. The local date decides,
    // so the rows either side of an edge differ by one minute and sit on a different UTC date.
    [Theory]
    [InlineData("2026-12-19T10:59:00Z", 13, false)]
    [InlineData("2026-12-19T11:00:00Z", 13, true)]
    [InlineData("2027-01-01T10:59:00Z", 13, true)]
    [InlineData("2027-01-01T11:00:00Z", 13, false)]
    [InlineData("2026-12-20T07:59:00Z", -8, false)]
    [InlineData("2026-12-20T08:00:00Z", -8, true)]
    [InlineData("2027-01-02T07:59:00Z", -8, true)]
    [InlineData("2027-01-02T08:00:00Z", -8, false)]
    [InlineData("2026-06-15T12:00:00Z", -8, false)]
    [InlineData("2026-11-30T12:00:00Z", 13, false)]
    [InlineData("2026-12-25T12:00:00Z", -8, true)]
    [InlineData("2028-12-31T12:00:00Z", 13, true)]
    public void IsHintDay_FollowsTheLocalDate(string utc, int zoneHours, bool expected)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone(
            "hint-test", TimeSpan.FromHours(zoneHours), "hint-test", "hint-test");
        var clock = new TestTimeProvider(DateTimeOffset.Parse(utc), zone);

        Assert.Equal(expected, SeasonalHint.IsHintDay(clock));
    }

    [Fact]
    public void DefaultTestClock_IsAHintDayInEveryZone()
    {
        foreach (var hours in new[] { -12, -8, 0, 13, 14 })
        {
            var zone = TimeZoneInfo.CreateCustomTimeZone(
                "hint-test", TimeSpan.FromHours(hours), "hint-test", "hint-test");

            Assert.True(SeasonalHint.IsHintDay(new TestTimeProvider(localTimeZone: zone)));
            Assert.False(SeasonalHint.IsHintDay(new TestTimeProvider(
                new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero), zone)));
        }
    }
}
