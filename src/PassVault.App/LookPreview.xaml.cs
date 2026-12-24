using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using PassVault.Core.Config;
using PassVault.Core.Vault;

namespace PassVault.App;

/// <summary>A small picture of the vault window, or of the unlock window, in any look. Everything round it keeps the look the app has.</summary>
public partial class LookPreview : UserControl
{
    public LookPreview()
    {
        InitializeComponent();
        CrestOnTheWay.Crest = CrestAtTheEnd.Crest = Crest.Of("preview");   // made up, as everything in here
    }

    /// <summary>One credential of the list, with its brushes: they depend on which row it is.</summary>
    private sealed record Row(string Name, string Who, Brush Ink, Brush? Back, Brush? Edge, Thickness Room)
    {
        public string Letter => Name[..1].ToUpperInvariant();
    }

    /// <summary>To a screen reader it is one picture with a name, and not a second vault to read out.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new OnePicture(this);

    private sealed class OnePicture(LookPreview owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override List<AutomationPeer>? GetChildrenCore() => null;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    }

    /// <summary>Call it again after every change on the settings screen.</summary>
    /// <param name="times">How many times bigger than it is drawn.</param>
    public void Show(Look look, string listSide, string band, string rows, double times)
    {
        foreach (var colour in typeof(Look).GetProperties())
            if (colour.GetValue(look) is Rgb c)
            {
                var ink = SiteMark.Ink(c);
                (Resources[colour.Name], Resources[colour.Name + "Color"]) = (ink, ink.Color);
            }
        Resources["Muted"] = Resources["TextSecondary"];   // the name that the pins know it by

        _unlocking = null;
        (Page.Visibility, Locked.Visibility) = (Visibility.Visible, Visibility.Collapsed);
        Page.LayoutTransform = new ScaleTransform(times, times);

        bool top = band == "top";
        DockPanel.SetDock(Band, top ? Dock.Top : Dock.Bottom);
        Band.Margin = top ? new(0, 0, 0, 10) : new(0, 10, 0, 0);
        Panes.FlowDirection = listSide == "right" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        Row One(string name, string who, int hue, bool picked = false) => new(name, who, SiteMark.Letters(hue, look),
            picked ? SiteMark.Ink(look.Active) : null, picked ? SiteMark.Ink(look.Accent) : null, new(7, rows == "compact" ? 2 : 7, 4, rows == "compact" ? 2 : 7));
        List.ItemsSource = new[] { One("amazon.co.uk", "tester@example.com", 32), One("github.com", "octo-tester", 214, picked: true), One("My bank", "00112233", 268), One("netflix.com", "tester@example.com", 4) };
        Mark.Foreground = SiteMark.Letters(214, look);
    }

    private object? _unlocking;

    /// <summary>The second in which your vault opens, once: with the pins, or with a drawing. In the look that Show was last called with.</summary>
    public async Task Unlock(UnlockDrawing? drawing, bool still)
    {
        var mine = _unlocking = new();   // the next one that is picked ends this one
        (Page.Visibility, Locked.Visibility) = (Visibility.Collapsed, Visibility.Visible);
        (Mechanism.Pins.Visibility, Film.Visibility) = drawing is null ? (Visibility.Visible, Visibility.Collapsed) : (Visibility.Collapsed, Visibility.Visible);
        (Mechanism.Still, Film.Still) = (still, still);
        Mechanism.Reset();
        Film.Rest();
        if (drawing is not null) await Film.Load(drawing);
        if (_unlocking != mine) return;

        // The steps are those of UnlockWindow.Stage. There they are not on a timer.
        Mechanism.Seat(1, "Your stick");
        Mechanism.Seat(2, "This PC's chip");
        Mechanism.Breathe(3, "Deriving your key");
        _ = Film.Play("wait");
        await Task.Delay(2000);
        if (_unlocking != mine) return;
        Mechanism.Seat(3, "Your key");
        Mechanism.Seat(4, "Your vault");
        await Task.WhenAll(Film.Play("open"), Task.Delay(1500));
        if (_unlocking != mine) return;
        Mechanism.Reset();
        Film.Rest();
    }
}
