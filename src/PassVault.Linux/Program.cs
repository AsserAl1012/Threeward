using System.Diagnostics;
using Avalonia;
using Avalonia.Dialogs;
using PassVault.Core.Config;
using PassVault.Core.Machine;
using PassVault.Core.Usb;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

namespace PassVault.Linux;

internal static class Program
{
    /// <summary>The settings for this run: config.toml, then any --set key=value given on the command line.</summary>
    public static Settings Settings { get; private set; } = Settings.Load("");

    private static readonly List<string> _overrides = [];

    /// <summary>config.toml, and what --set asked for on top of it.</summary>
    internal static void ReadSettings() => Settings = Settings.Load(overrides: _overrides);

    /// <summary>For the settings screen. What is saved there counts at once, so a --set for the same thing no longer does.</summary>
    internal static void SaveSettings(params (string Key, object Value)[] picked)
    {
        // The new file takes the place of the old one, and that works for a read-only one too. A link itself is never
        // read-only: there it is the file behind it that counts, the one that Save writes.
        var file = new FileInfo(Settings.DefaultPath);
        if (file.Exists && (file.ResolveLinkTarget(true) ?? file) is FileInfo { Exists: true, IsReadOnly: true })
            throw new UnauthorizedAccessException("It is read-only.");
        Settings.Save(Settings.DefaultPath, picked);
        _overrides.RemoveAll(o => picked.Any(p => p.Key == o.Split('=')[0].Trim()));
        ReadSettings();
    }

    /// <summary>What Linux would not do of the [linux] protections - shown on the first screen.</summary>
    public static List<string> ProtectionProblems { get; private set; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        LinuxProtection.StartHidden();   // before anything else: see there

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--set" && i + 1 < args.Length) _overrides.Add(args[++i]);
            else if (args[i].StartsWith("--set=")) _overrides.Add(args[i][6..]);
        }

        ReadSettings();
        foreach (var problem in Settings.Problems) Console.Error.WriteLine($"settings: {problem}");
        ProtectionProblems = LinuxProtection.Apply(Settings);
        UsbDetect.ExtraPlaces.AddRange(Settings.ExtraStickPlaces);
        if (!OperatingSystem.IsWindows()) LinuxChip.Allowed = Settings.UseChip;

        // Only where there is an X display to go to: a desktop without one (no XWayland) failed to open at all.
        var reader = Settings.Backend == "auto" && Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 } && ScreenReaderOn();
        X11 = Settings.Backend == "x11" || reader;
        if (reader) ProtectionProblems.Add("A screen reader is on, so Threeward uses X11 - where other programs can see "
                                           + "its window and your keys. Set look.backend = \"wayland\" to keep them hidden.");
        // Not waited for: the desktop may have to start the portal first.
        Task.Run(() => DesktopStill = DesktopWantsStill());
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Asked for X11: by the settings, or because a screen reader is on.</summary>
    public static bool X11 { get; private set; }

    /// <summary>
    /// Wayland where there is one - it keeps other programs from seeing this window or its keys. X11
    /// where there is not, or when asked for: Avalonia speaks to screen readers (AT-SPI) only from
    /// X11, and on Wayland PassVault was silent to them.
    /// </summary>
    /// Avalonia's own file chooser, not the desktop's: the desktop portal must look into /proc/PID/root
    /// to see who is asking, the hidden start (no dumping) shuts it out, and Back up crashed the app.
    /// This way no other program learns which file was picked either.
    public static AppBuilder BuildAvaloniaApp()
    {
        var app = AppBuilder.Configure<App>().UsePlatformDetect().UseManagedSystemDialogs().LogToTrace();
        return X11 ? app : app.UseWaylandWithFallback();   // the fallback goes after the platform detection
    }

    /// <summary>Nothing moves: look.motion says so, or the desktop asks every program for less movement.</summary>
    public static bool Still => Settings.Motion == "still" || DesktopStill;
    public static bool DesktopStill { get; private set; }

    /// <summary>What the desktop tells every app (org.a11y.Status) - GNOME's Orca and KDE's alike.</summary>
    private static bool ScreenReaderOn() => Ask("get-property org.a11y.Bus /org/a11y/bus org.a11y.Status ScreenReaderEnabled") == "b true";

    /// <summary>The portal has a setting for this since 2026. Before that there was GNOME's switch for all animations, through the same door.</summary>
    private static bool DesktopWantsStill()
    {
        const string read = "call org.freedesktop.portal.Desktop /org/freedesktop/portal/desktop org.freedesktop.portal.Settings Read ss ";
        return Ask(read + "org.freedesktop.appearance reduced-motion").EndsWith(" u 1") || Ask(read + "org.gnome.desktop.interface enable-animations").EndsWith(" b false");
    }

    /// <summary>One question to the desktop. Empty when it has no answer.</summary>
    private static string Ask(string what)
    {
        try
        {
            using var busctl = Process.Start(new ProcessStartInfo("busctl", "--user --timeout=5 " + what) { RedirectStandardOutput = true, RedirectStandardError = true })!;
            return busctl.StandardOutput.ReadToEnd().Trim();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "";   // no systemd: nothing to ask
        }
    }
}
