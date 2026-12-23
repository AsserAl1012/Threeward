using System.Windows;
using System.Windows.Media;

namespace PassVault.App;

/// <summary>
/// look.font_size. Everything in a window grows together, and the window with it, as far as the screen has room.
/// Past that nothing grows: a window that cannot be made bigger would push its last button out of sight.
/// </summary>
internal static class TextSize
{
    /// <summary>Every window is drawn for text of this size.</summary>
    private const double Drawn = 13;

    /// <summary>Call straight after InitializeComponent, which puts back everything this changes.</summary>
    public static void Apply(Window window)
    {
        var room = SystemParameters.WorkArea;
        var frame = SystemParameters.WindowNonClientFrameThickness;   // the title bar and the edges never grow
        double across = frame.Left + frame.Right, down = frame.Top + frame.Bottom;

        // The least a window needs: its minimum, or all of it when it has none. The import window is as high as its text: 520 will do.
        double wide = window.MinWidth > 0 ? window.MinWidth : window.Width;
        double high = window.MinHeight > 0 ? window.MinHeight : double.IsNaN(window.Height) ? 520 : window.Height;
        double by = Math.Min(App.Settings.FontSize / Drawn, Math.Min((room.Width - across) / (wide - across), (room.Height - down) / (high - down)));
        if (by == 1) return;

        ((FrameworkElement)window.Content).LayoutTransform = new ScaleTransform(by, by);
        // Display puts every letter on whole pixels for the size it was drawn at: enlarged after that, it is a blur.
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
        // Rounding too comes before the enlargement: it cut the last line of pixels off the right edge. SnapsToDevicePixels comes after it.
        window.UseLayoutRounding = false;

        bool inside = window.IsLoaded && room.Contains(new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight));
        (window.MinWidth, window.MinHeight) = (Grown(window.MinWidth, across), Grown(window.MinHeight, down));
        // Redrawn while it is open, it keeps the size and the place its user gave it. But one that is too small now grows, to
        // the right and down - so it moves back by what would be over the edge of the screen.
        if (inside)
            (window.Left, window.Top) = (Math.Min(window.Left, room.Right - Math.Max(window.ActualWidth, window.MinWidth)),
                                         Math.Min(window.Top, room.Bottom - Math.Max(window.ActualHeight, window.MinHeight)));
        if (window.IsLoaded) return;
        (window.Width, window.Height) = (Math.Min(Grown(window.Width, across), room.Width), Math.Min(Grown(window.Height, down), room.Height));

        double Grown(double size, double edge) => size > 0 ? (size - edge) * by + edge : size;   // NaN stays NaN
    }
}
