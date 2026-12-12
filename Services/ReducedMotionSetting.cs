using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HappyPhoton.Services;

public enum MotionPreference
{
    Unknown,
    Allow,
    Reduce,
}

/// <summary>
/// Reads the operating system's reduced-motion setting once per call: Windows "Animation
/// effects", macOS "Reduce motion" and GNOME "Reduce animation". Each platform's raw answer
/// goes through a pure mapping, so the mapping is testable without the real setting.
/// </summary>
internal static class ReducedMotionSetting
{
    /// <summary>How long the GNOME read may take before it is stopped and counts as unreadable.</summary>
    internal static readonly TimeSpan ProcessBound = TimeSpan.FromSeconds(2);

    private const uint GetClientAreaAnimation = 0x1042;
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";

    /// <summary>Never throws: a setting that cannot be read is <see cref="MotionPreference.Unknown"/>.</summary>
    public static Task<MotionPreference> ReadAsync() => Task.Run(ReadCoreAsync);

    internal static MotionPreference FromWindows(bool succeeded, bool animationsEnabled) =>
        !succeeded ? MotionPreference.Unknown
        : animationsEnabled ? MotionPreference.Allow
        : MotionPreference.Reduce;

    internal static MotionPreference FromMacOs(bool? reduceMotion) => reduceMotion switch
    {
        true => MotionPreference.Reduce,
        false => MotionPreference.Allow,
        null => MotionPreference.Unknown,
    };

    /// <summary>A null exit code means gsettings was stopped at its bound.</summary>
    internal static MotionPreference FromGnome(int? exitCode, string? output) =>
        exitCode != 0 ? MotionPreference.Unknown : output?.Trim() switch
        {
            "true" => MotionPreference.Allow,
            "false" => MotionPreference.Reduce,
            _ => MotionPreference.Unknown,
        };

    private static async Task<MotionPreference> ReadCoreAsync()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var succeeded = SystemParametersInfo(GetClientAreaAnimation, 0, out var enabled, 0);

                return FromWindows(succeeded, enabled != 0);
            }

            if (OperatingSystem.IsMacOS()) return FromMacOs(ReadMacOsReduceMotion());

            if (OperatingSystem.IsLinux())
            {
                var (exitCode, output) = await RunGsettingsAsync();

                return FromGnome(exitCode, output);
            }
        }
        catch (Exception)
        {
            // A missing tool or library is an unreadable setting, not an error.
        }

        return MotionPreference.Unknown;
    }

    private static bool? ReadMacOsReduceMotion()
    {
        // NSWorkspace lives in AppKit, which a process without a window has not loaded.
        NativeLibrary.TryLoad(AppKit, out _);
        var workspaceClass = objc_getClass("NSWorkspace");
        if (workspaceClass == 0) return null;

        var workspace = Send(workspaceClass, sel_registerName("sharedWorkspace"));
        if (workspace == 0) return null;

        return SendBool(workspace, sel_registerName("accessibilityDisplayShouldReduceMotion"));
    }

    /// <summary>
    /// Starts <paramref name="process"/> and returns its exit code and output, or nulls after
    /// stopping it when it has not finished within <paramref name="bound"/>.
    /// </summary>
    internal static async Task<(int? ExitCode, string? Output)> RunBoundedAsync(Process process, TimeSpan bound)
    {
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;
        process.Start();
        // Drained and ignored, so a complaint about a missing schema cannot fill its pipe.
        process.BeginErrorReadLine();
        using var deadline = new CancellationTokenSource(bound);

        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);

            return (process.ExitCode, output);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);

            return (null, null);
        }
    }

    private static async Task<(int? ExitCode, string? Output)> RunGsettingsAsync()
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("gsettings")
            {
                ArgumentList = { "get", "org.gnome.desktop.interface", "enable-animations" },
            },
        };

        return await RunBoundedAsync(process, ProcessBound);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);

    [DllImport(ObjC)]
    private static extern nint objc_getClass(string name);

    [DllImport(ObjC)]
    private static extern nint sel_registerName(string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool SendBool(nint receiver, nint selector);
}
