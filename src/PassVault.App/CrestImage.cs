using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using PassVault.Core.Config;
using PassVault.Core.Vault;

namespace PassVault.App;

/// <summary>A vault's crest. Its colours are its own, the same in every scheme: it is there to tell one vault from another.</summary>
public sealed class CrestImage : Image
{
    private Crest? _crest;

    public CrestImage() => Visibility = Visibility.Collapsed;

    /// <summary>Null for none.</summary>
    public Crest? Crest
    {
        set
        {
            if (value == _crest) return;   // the unlock screen looks every two seconds
            _crest = value;
            Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            Source = value is null ? null : new DrawingImage(Drawn(value));
            ToolTip = value?.About;
            AutomationProperties.SetName(this, value?.About ?? "");
        }
    }

    private static DrawingGroup Drawn(Crest crest)
    {
        // F1 is the non-zero rule. Without it, the places where two petals of the flower overlap are holes.
        static GeometryDrawing Part(string path, Rgb c) => new(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), null, Geometry.Parse("F1 " + path));

        return new()
        {
            Children =
            {
                Part(Crest.Shield, crest.Metal),
                Part(Crest.Inside, crest.Field),
                new DrawingGroup { ClipGeometry = Geometry.Parse(Crest.Inside), Children = { Part(crest.Parting, crest.Other) } },
                Part(crest.Figure, crest.Metal),
            },
        };
    }
}
