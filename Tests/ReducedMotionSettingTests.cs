using System.Diagnostics;
using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class ReducedMotionSettingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(true, false, MotionPreference.Reduce)]
    [InlineData(true, true, MotionPreference.Allow)]
    [InlineData(false, false, MotionPreference.Unknown)]
    [InlineData(false, true, MotionPreference.Unknown)]
    public void Windows_MapsTheAnimationSetting(bool succeeded, bool animationsEnabled, MotionPreference expected) =>
        Assert.Equal(expected, ReducedMotionSetting.FromWindows(succeeded, animationsEnabled));

    [Theory]
    [InlineData(true, MotionPreference.Reduce)]
    [InlineData(false, MotionPreference.Allow)]
    [InlineData(null, MotionPreference.Unknown)]
    public void MacOs_MapsReduceMotion(bool? reduceMotion, MotionPreference expected) =>
        Assert.Equal(expected, ReducedMotionSetting.FromMacOs(reduceMotion));

    // A null exit code is gsettings that could not start or was stopped at its time bound.
    [Theory]
    [InlineData(0, "false\n", MotionPreference.Reduce)]
    [InlineData(0, "true\n", MotionPreference.Allow)]
    [InlineData(0, "", MotionPreference.Unknown)]
    [InlineData(0, "uint32 1\n", MotionPreference.Unknown)]
    [InlineData(1, "false\n", MotionPreference.Unknown)]
    [InlineData(null, null, MotionPreference.Unknown)]
    [InlineData(null, "false\n", MotionPreference.Unknown)]
    public void Gnome_MapsEnableAnimations(int? exitCode, string? standardOutput, MotionPreference expected) =>
        Assert.Equal(expected, ReducedMotionSetting.FromGnome(exitCode, standardOutput));

    [Fact]
    public async Task AProcessThatOutlivesItsBound_IsStoppedAndCountsAsUnreadable()
    {
        using var process = PowerShell("Start-Sleep -Seconds 300");

        try
        {
            var (exitCode, standardOutput) = await ReducedMotionSetting
                .RunBoundedAsync(process, TimeSpan.FromMilliseconds(250))
                .WaitAsync(TestWaits.Condition);

            Assert.Null(exitCode);
            Assert.Null(standardOutput);
            await process.WaitForExitAsync().WaitAsync(TestWaits.Condition);
            Assert.Equal(MotionPreference.Unknown, ReducedMotionSetting.FromGnome(exitCode, standardOutput));
        }
        finally
        {
            // Whatever the read did, the sleeper does not outlive this test.
            process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public async Task AProcessThatAnswersInTime_GivesItsExitCodeAndOutput()
    {
        using var process = PowerShell("Write-Output false");

        var (exitCode, standardOutput) = await ReducedMotionSetting
            .RunBoundedAsync(process, TestWaits.Condition)
            .WaitAsync(TestWaits.Condition);

        Assert.Equal(0, exitCode);
        Assert.Equal(MotionPreference.Reduce, ReducedMotionSetting.FromGnome(exitCode, standardOutput));
    }

    // The one test that reads the real setting, and it only reads it. The read stops its process
    // at ReducedMotionSetting.ProcessBound (the test above); a slow runner gets as much again to
    // start and stop that process.
    [Fact]
    public async Task LiveRead_AnswersOnThisPlatformWithinItsBound()
    {
        var started = Stopwatch.GetTimestamp();

        var preference = await ReducedMotionSetting.ReadAsync().WaitAsync(TestWaits.Condition);

        var elapsed = Stopwatch.GetElapsedTime(started);
        output.WriteLine($"Live reduced-motion read: {preference} after {elapsed.TotalMilliseconds:F0} ms.");
        Assert.True(Enum.IsDefined(preference));
        // test-wait-policy: allow - SNOW-WP1 acceptance 6 asserts the live read returns within its bound.
        Assert.True(elapsed < ReducedMotionSetting.ProcessBound * 2, $"The read took {elapsed}.");
        if (OperatingSystem.IsWindows()) Assert.NotEqual(MotionPreference.Unknown, preference);
    }

    // PowerShell runs the suite on every platform, so it is the one program sure to be there.
    private static Process PowerShell(string command) => new()
    {
        StartInfo = new ProcessStartInfo("pwsh")
        {
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", command },
        },
    };
}
