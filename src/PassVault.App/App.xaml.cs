using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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

        // Versions before 1.0.2 kept this PC's files in AppData. See MachineStore.DefaultFolder.
        PassVault.Core.Machine.MachineStore.MoveFromOldPlace();

        // After the move: config.toml and the licence sit in this PC's folder. What is wrong is said on
        // the unlock screen, as the Linux app does - see UnlockWindow.OnLoaded.
        Settings = Settings.Load();

        // First, which settings count here. On its own "clear_after_seconds = 2 ... Using 5." was not
        // true: this app always clears the clipboard after 20 seconds.
        if (Settings.Problems.Count > 0) Settings.Problems.Insert(0, "this app uses only look.scheme, look.list_side and look.band so far.");
        Paint(Settings.Colours(PassVault.Core.Machine.MachineStore.DefaultFolder));
        Drawing = Settings.Drawing(Scheme, PassVault.Core.Machine.MachineStore.DefaultFolder);
        base.OnStartup(e);
    }

    /// <summary>
    /// The scheme's colours over the ones in App.xaml, and only then the styles. A style takes its colours
    /// once, as it is read. Changed after that, half the app keeps the old ones: tried, and the band turned
    /// blue while Save and every background stayed as they were.
    /// </summary>
    /// <param name="look">Null for the default look, which is what App.xaml has.</param>
    private void Paint(Look? look)
    {
        Scheme = look;
        if (look is not null)
            foreach (var colour in typeof(Look).GetProperties())
                if (colour.GetValue(look) is Rgb c) Resources[colour.Name + "Color"] = Color.FromRgb(c.R, c.G, c.B);

        // Windows lays 40% of the accent over selected text, letters and all. In "mono" that is white over white letters
        // on grey, and left 3.65:1.
        Resources["SelectionOpacity"] = look is null ? 0.4 : 0.3;
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("Styles.xaml", UriKind.Relative) });

        // A text box makes its right-click menu itself, from a class no style can name. So it is caught as it opens.
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(
            (menu, _) => ((ContextMenu)menu).Template = (ControlTemplate)Resources["RightClickMenu"]));

        // The list of sticks in the recovery window. The default look keeps the rows Windows draws.
        if (look is not null) Resources[typeof(ListBoxItem)] = Resources["SchemeRow"];
    }

    /// <summary>The colours the app was painted with. Null for the default look.</summary>
    internal static Look? Scheme { get; private set; }

    /// <summary>What plays while the PIN is checked. Null for the pins alone.</summary>
    internal static UnlockDrawing? Drawing { get; private set; }

    /// <summary>Nothing slides or hops: look.motion says so, or "Animation effects" is off in Windows' own settings.</summary>
    internal static bool Still => Settings.Motion == "still" || !SystemParameters.ClientAreaAnimation;

    /// <summary>Whether the windows are dark - for the title bar, and for the letters in SiteMark.</summary>
    internal static bool Dark => Scheme?.Dark ?? true;

    /// <summary>config.toml, read once as the app starts. For now this app uses only look.scheme, look.list_side and look.band.</summary>
    internal static Settings Settings { get; private set; } = Settings.Load("");

    protected override void OnExit(ExitEventArgs e)
    {
        // Closing the app is a deliberate "I am done". Locking is not - see ClipboardGuard.
        ClipboardGuard.ClearNow();
        _onlyOne?.Dispose();
        base.OnExit(e);
    }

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
