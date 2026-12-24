using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using PassVault.Core.Licensing;
using PassVault.Core.Machine;

namespace PassVault.App;

/// <summary>
/// Where you see whether this copy is yours, and where you paste a licence.
///
/// It is reachable from a quiet button and never appears on its own. The free version is
/// complete and safe, so there is nothing here to nag about - only something to explain.
/// </summary>
public partial class LicenceWindow : Window
{
    private readonly string _folder = MachineStore.DefaultFolder;

    public Licence? Licence { get; private set; }

    public LicenceWindow()
    {
        InitializeComponent();
        TextSize.Apply(this);
        ScreenGuard.Protect(this);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DarkTitleBar.Apply(this);
        Licence = LicenceStore.Load(_folder);
        Paint();
    }

    /// <summary>
    /// The version you are running. Worth showing somewhere, because this app never checks
    /// for updates on its own - so being able to compare against what is published is the
    /// only way to know whether you are behind.
    /// </summary>
    private static string Version =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}"
            : "";

    private void Paint()
    {
        Band.Trailing = Version;

        var owned = Licence is not null;

        OwnedPanel.Visibility = owned ? Visibility.Visible : Visibility.Collapsed;
        FreePanel.Visibility = owned ? Visibility.Collapsed : Visibility.Visible;

        if (owned)
        {
            Band.State = $"Owned by {Licence!.Name}";
            Band.Detail = "Yours. No expiry, no account, nothing to renew.";
            Band.Mood = Mood.Good;
            OwnerId.Text = Licence.Id;
            OwnerIssued.Text = $"Issued {Licence.Issued:d MMMM yyyy}";
        }
        else
        {
            Band.State = "Free version";
            Band.Detail = "Complete, and safe. Nothing about your security costs money.";
            Band.Mood = Mood.Idle;
        }
    }

    /// <summary>Your browser goes there. Threeward itself still connects to nothing.</summary>
    private void OnBuy(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://" + LicenceText.Page) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            Say($"Windows could not open your browser. The page is {LicenceText.Page}");
        }
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        Licence? saved;
        try
        {
            saved = LicenceStore.Save(_folder, PasteBox.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"Could not save it on this PC - {ex.Message}");
            return;
        }

        if (saved is null)
        {
            Say("That does not look like a Threeward licence. Paste the whole block, including the "
                + "BEGIN and END lines.");
            return;
        }

        Licence = saved;
        PasteBox.Clear();
        Say(Owner is SettingsWindow ? "Close this, and your settings are saved."
            : App.Settings.ColoursWait ? "The colours in your config.toml appear the next time Threeward starts." : "", error: false);
        Paint();
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        try
        {
            LicenceStore.Remove(_folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"Could not remove it - {ex.Message}");
            return;
        }
        Licence = null;
        Say("Removed from this PC. Your licence still works - paste it back any time.", error: false);
        Paint();
    }

    internal void Say(string text, bool error = true)
    {
        Message.Text = text;
        Message.Foreground = (Brush)FindResource(error ? "Danger" : "Muted");
    }
}
