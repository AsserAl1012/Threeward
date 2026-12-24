using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using PassVault.Core.Config;
using PassVault.Core.Vault;

namespace PassVault.Linux;

/// <summary>A vault's crest. Its colours are its own, the same in every scheme: it is there to tell one vault from another.</summary>
public sealed class CrestImage : Image
{
    private Crest? _crest;

    public CrestImage() => IsVisible = false;

    /// <summary>Null for none.</summary>
    public Crest? Crest
    {
        set
        {
            if (value == _crest) return;   // the unlock screen looks every two seconds
            _crest = value;
            IsVisible = value is not null;
            Source = value is null ? null : new DrawingImage(Drawn(value));
            ToolTip.SetTip(this, value?.About);
            AutomationProperties.SetName(this, value?.About);
        }
    }

    private static DrawingGroup Drawn(Crest crest)
    {
        static GeometryDrawing Part(string path, Rgb c) => new() { Brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), Geometry = Geometry.Parse(path) };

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
