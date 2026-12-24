using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using PassVault.Core.Config;

namespace PassVault.App;

/// <summary>
/// Starting up, shutting down, and the two things that have to be true for the whole
/// process: only one copy runs, and nothing ever disappears without saying why.
/// </summary>
public partial class App : Application
{
    private const string OnlyOneName = "PassVault.SingleInstance.v1";

    private Mutex? _onlyOne;

    protected override void OnStartup(StartupEventArgs e)
    {
        // One copy at a time. Two windows on one vault is not a cosmetic problem: each holds
        // its own snapshot of the entries, and whichever saves last writes its snapshot over
        // the other one, so a credential added in the first window is silently deleted by a
        // save in the second. Both say "Saved to your stick and the spare copy".
        _onlyOne = new Mutex(initiallyOwned: true, OnlyOneName, out bool mine);
        if (!mine)
        {
            Paint(null);   // WPF still makes the first window after Shutdown, and without the styles that is a crash
            BringTheOtherOneForward();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandled;
        ScreenGuard.Decide(e.Args);
        SystemEvents.SessionSwitch += (_, s) => { if (s.Reason == SessionSwitchReason.SessionLock) ScreenLocked = true; };

        // Versions before 1.0.2 kept this PC's files in AppData. See MachineStore.DefaultFolder.
        PassVault.Core.Machine.MachineStore.MoveFromOldPlace();

        // After the move: config.toml and the licence sit in this PC's folder. What is wrong is said on
        // the unlock screen, as the Linux app does - see UnlockWindow.OnLoaded.
        CatchWhatWindowsDraws();
        ReadSettings();
        base.OnStartup(e);
    }

    /// <summary>config.toml, as the app starts and again when the settings screen has written it.</summary>
    internal static void ReadSettings()
    {
        Settings = Settings.Load();

        // First, which settings count here. On its own "clear_after_seconds = 2 ... Using 5." was not
        // true: this app always clears the clipboard after 20 seconds.
        if (Settings.Problems.Count > 0)
            Settings.Problems.Insert(0, "this app uses only look.scheme, look.unlock, look.motion, look.font_size, look.list_side, look.rows and look.band so far.");
        Paint(Settings.Colours(PassVault.Core.Machine.MachineStore.DefaultFolder));
        Drawing = Settings.Drawing(Scheme, PassVault.Core.Machine.MachineStore.DefaultFolder);
    }

    /// <summary>
    /// The colours of a look, and then the styles made from them. A style takes its colours once, as it is read, so
    /// a new look means reading Styles.xaml again, into an empty dictionary: nothing of the old look stays behind.
    /// What is open already keeps the colours it was made with - see MainWindow.Redraw.
    /// </summary>
    /// <param name="look">Null for the default look, Look.Standard.</param>
    private static void Paint(Look? look)
    {
        Scheme = look;
        var colours = new ResourceDictionary();
        foreach (var colour in typeof(Look).GetProperties())
            if (colour.GetValue(look ?? Look.Standard) is Rgb c) colours[colour.Name + "Color"] = Color.FromRgb(c.R, c.G, c.B);

        // Windows lays 40% of the accent over selected text, letters and all. In "mono" that is white over white letters
        // on grey, and left 3.65:1.
        colours["SelectionOpacity"] = look is null ? 0.4 : 0.3;
        // How long things take to move: see MOTION in Styles.xaml. No time at all, for somebody who wants them still.
        foreach (var (name, ms) in new[] { ("Tick", 90), ("Shift", 160), ("Travel", 240), ("Settle", 320) })
            colours[name] = new Duration(TimeSpan.FromMilliseconds(Still ? 0 : ms));
        // Tooltips and menus are windows of their own: TextSize does not reach them.
        colours["TextScale"] = new ScaleTransform(Settings.FontSize / 13.0, Settings.FontSize / 13.0);

        Current.Resources = colours;   // before the styles, which look for their colours in here
        colours.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("Styles.xaml", UriKind.Relative) });

        // The list of sticks in the recovery window. The default look keeps the rows Windows draws.
        if (look is not null) colours[typeof(ListBoxItem)] = colours["SchemeRow"];
    }

    /// <summary>
    /// A text box makes its right-click menu itself, from a class no style can name. So it is caught as it opens.
    /// Once is enough: it asks for the look of that moment.
    /// </summary>
    private static void CatchWhatWindowsDraws()
        => EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(
            (menu, _) => ((ContextMenu)menu).Template = (ControlTemplate)Current.Resources["RightClickMenu"]));

    /// <summary>The colours the app was painted with. Null for the default look.</summary>
    internal static Look? Scheme { get; private set; }

    /// <summary>What plays while the PIN is checked. Null for the pins alone.</summary>
    internal static UnlockDrawing? Drawing { get; private set; }

    /// <summary>Nothing slides or hops: look.motion says so, or "Animation effects" is off in Windows' own settings.</summary>
    internal static bool Still => Settings.Motion == "still" || !SystemParameters.ClientAreaAnimation;

    /// <summary>Whether the windows are dark - for the title bar, and for the letters in SiteMark.</summary>
    internal static bool Dark => Scheme?.Dark ?? true;

    /// <summary>
    /// config.toml, as it was when the app started or when the settings screen last wrote it. For now this app uses
    /// only what [look] has, and of that not theme and backend.
    /// </summary>
    internal static Settings Settings { get; private set; } = Settings.Load("");

    protected override void OnExit(ExitEventArgs e)
    {
        // Closing the app is a deliberate "I am done". Locking is not - see ClipboardGuard.
        ClipboardGuard.ClearNow();
        _onlyOne?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Windows has locked the screen - Win+L, or the lock after the screen saver - since somebody last asked for the vault.
    /// Then the vault locks too, as in the Linux app on GNOME and KDE: see MainWindow.Countdown. The app listens for it and
    /// not the vault's window, because the vault can still be opening then, and it stayed open behind the lock screen.
    /// Windows may call on a thread of its own, so it is only a note for the next tick.
    /// </summary>
    internal static volatile bool ScreenLocked;

    /// <summary>Set once the last net below is telling the user. The vault's idle lock stops: see MainWindow.Countdown.</summary>
    internal static bool Failing { get; private set; }

    /// <summary>
    /// The last net under everything. A password manager that vanishes silently is worse
    /// than one that admits it broke: the user is left wondering whether their vault went
    /// with it. Everything on disk is written through WriteFileSafely, so it did not.
    /// </summary>
    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Failing = true;
        ClipboardGuard.ClearNow();

        MessageBox.Show(
            "Threeward has hit a problem and has to close.\n\n"
            + e.Exception.Message
            + "\n\nYour vault is safe. Nothing is ever written over in place, so the file on your "
            + "stick is either the last good save or the one before it.",
            "Threeward", MessageBoxButton.OK, MessageBoxImage.Error);

        Shutdown();
    }

    private static void BringTheOtherOneForward()
    {
        try
        {
            var me = Process.GetCurrentProcess();
            foreach (var other in Process.GetProcessesByName(me.ProcessName))
            {
                if (other.Id == me.Id || other.MainWindowHandle == IntPtr.Zero) continue;
                SetForegroundWindow(other.MainWindowHandle);
                return;
            }
        }
        catch (Exception)
        {
            // Not worth a dialog. The first window is open somewhere.
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
}
