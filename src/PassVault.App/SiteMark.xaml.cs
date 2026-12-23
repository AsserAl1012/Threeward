using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PassVault.Core.Config;

namespace PassVault.App;

/// <summary>
/// The little square next to a credential. A real brand mark where we have one, and a
/// generated letter mark where we do not - so a list of forty can be scanned by shape
/// instead of read line by line.
/// </summary>
public partial class SiteMark : UserControl
{
    public SiteMark()
    {
        InitializeComponent();
        Resize(Size);
    }

    public static readonly DependencyProperty SiteProperty = DependencyProperty.Register(
        nameof(Site), typeof(string), typeof(SiteMark),
        new PropertyMetadata("", (d, e) => ((SiteMark)d).Draw((string?)e.NewValue)));

    public string Site
    {
        get => (string)GetValue(SiteProperty);
        set => SetValue(SiteProperty, value);
    }

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(SiteMark),
        new PropertyMetadata(28.0, (d, e) => ((SiteMark)d).Resize((double)e.NewValue)));

    /// <summary>Tile size. The artwork and the letter scale with it.</summary>
    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    private void Resize(double size)
    {
        Tile.Width = size;
        Tile.Height = size;
        Art.Width = size * 0.54;
        Art.Height = size * 0.54;
        Letter.FontSize = size * 0.46;
    }

    private void Draw(string? site)
    {
        var mark = SiteIcons.For(site);

        if (mark is not null)
        {
            Brand.Data = Geometry.Parse(mark.Path);
            Brand.Fill = Readable(mark.Hex);
            Art.Visibility = Visibility.Visible;
            Letter.Text = "";
            return;
        }

        Art.Visibility = Visibility.Collapsed;

        var token = SiteIcons.Token(site);
        Letter.Text = token.Length > 0 ? token[..1].ToUpperInvariant() : "?";
        Letter.Foreground = FromToken(token);
    }

    /// <summary>
    /// Plenty of brands are black or near-black - GitHub, Apple, X. Painted as-is they are
    /// invisible on a dark tile, as the white ones and Snapchat's yellow are on a light one.
    /// So a mark that would vanish is painted like the text. Those brands are monochrome
    /// anyway, or known by their shape, so nothing recognisable is lost.
    /// </summary>
    private Brush Readable(string hex)
    {
        var brand = Rgb.Parse("#" + hex)!.Value;
        var tile = (Color)FindResource("RaisedColor");
        return brand.Contrast(new Rgb(tile.R, tile.G, tile.B)) < 1.7 ? (Brush)FindResource("Text") : Ink(brand);
    }

    /// <summary>
    /// A stable colour per name, so the same site always looks the same. Fixed saturation and
    /// lightness keep every letter mark at the same weight as its neighbours - only the hue
    /// moves, which is what makes them tellable apart without any one shouting.
    /// </summary>
    private Brush FromToken(string token)
    {
        if (token.Length == 0) return (Brush)FindResource("Muted");

        int hash = 17;
        foreach (var c in token) hash = hash * 31 + c;

        // Widen before Math.Abs. The hash wraps, and a name that lands exactly on int.MinValue
        // ("b1oeurs" is one) made Math.Abs throw - while typing the name, and then on every
        // unlock once it was saved, so the vault could not be opened in the app at all. As a
        // long every other name keeps exactly the colour it had.
        return Letters(Math.Abs((long)hash) % 360, App.Scheme ?? Look.Standard);
    }

    /// <summary>
    /// Letters at this place on the colour wheel. A look whose accent is a grey gets grey ones. A light one gets
    /// darker ones: yellow was 3.5:1 on its tile. The preview in the settings screen asks for them too.
    /// </summary>
    internal static SolidColorBrush Letters(double hue, Look look)
        => Ink(Rgb.FromHsl(hue, look.Accent.Hue is null ? 0 : 0.52, look.Dark ? 0.66 : 0.31));

    internal static SolidColorBrush Ink(Rgb c)
    {
        var ink = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        ink.Freeze();   // one that can still change keeps hold of what is painted with it: a whole closed settings screen
        return ink;
    }
}
