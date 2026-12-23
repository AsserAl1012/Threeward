using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PassVault.Core.Config;

namespace PassVault.App;

/// <summary>A small picture of the vault window in any look, while everything round it keeps the look the app has.</summary>
public partial class LookPreview : UserControl
{
    public LookPreview() => InitializeComponent();

    /// <summary>One credential of the list, with its brushes: they depend on which row it is.</summary>
    private sealed record Row(string Name, string Who, Brush Ink, Brush? Back, Brush? Edge, Thickness Room)
    {
        public string Letter => Name[..1].ToUpperInvariant();
    }

    /// <summary>Call it again after every change on the settings screen.</summary>
    public void Show(Look look, string listSide, string band, string rows, int fontSize)
    {
        foreach (var colour in typeof(Look).GetProperties())
            if (colour.GetValue(look) is Rgb c) Resources[colour.Name] = Paint(c);

        // The settings window is enlarged for the size the app has now, so here only the difference counts.
        double by = fontSize / (double)App.Settings.FontSize;
        Page.LayoutTransform = new ScaleTransform(by, by);

        bool top = band == "top";
        DockPanel.SetDock(Band, top ? Dock.Top : Dock.Bottom);
        Band.Margin = top ? new(0, 0, 0, 10) : new(0, 10, 0, 0);
        Panes.FlowDirection = listSide == "right" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        Row One(string name, string who, int hue, bool picked = false) => new(name, who, SiteMark.Letters(hue, look),
            picked ? Paint(look.Active) : null, picked ? Paint(look.Accent) : null, new(7, rows == "compact" ? 2 : 7, 4, rows == "compact" ? 2 : 7));
        List.ItemsSource = new[] { One("amazon.co.uk", "tester@example.com", 32), One("github.com", "octo-tester", 214, picked: true), One("My bank", "00112233", 268), One("netflix.com", "tester@example.com", 4) };
        Mark.Foreground = SiteMark.Letters(214, look);
    }

    private static SolidColorBrush Paint(Rgb c) => new(Color.FromRgb(c.R, c.G, c.B));
}
