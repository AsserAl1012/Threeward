using System.Windows;
using System.Windows.Media;

namespace PassVault.App;

/// <summary>
/// look.font_size. Everything in a window grows together, and the window with it, as far as the screen has room.
/// Past that nothing grows: a window that cannot be made bigger would push its last button out of sight.
/// </summary>
internal static class TextSize
{
    // The title bar and the edges of a window. They never grow. Windows has 4 more on every side than WPF says.
    private static double Across => SystemParameters.WindowNonClientFrameThickness.Left + SystemParameters.WindowNonClientFrameThickness.Right + 8;
    private static double Down => SystemParameters.WindowNonClientFrameThickness.Top + SystemParameters.WindowNonClientFrameThickness.Bottom + 8;

    /// <summary>How many times bigger than it is drawn, for text of this size. Every window is drawn for 13.</summary>
    public static double Times(int size) => size / 13.0;

    /// <summary>The same for a window that needs at least this much room: never more than the screen has.</summary>
    public static double Times(int size, double wide, double high)
        => Math.Min(Times(size), Math.Min((SystemParameters.WorkArea.Width - Across) / (wide - Across), (SystemParameters.WorkArea.Height - Down) / (high - Down)));

    /// <summary>Call straight after InitializeComponent, which puts back everything this changes.</summary>
    public static void Apply(Window window)
    {
        // The least a window needs: its minimum, or all of it when it has none. The import window is as high as its text: 540 will do.
        double by = Times(App.Settings.FontSize, window.MinWidth > 0 ? window.MinWidth : window.Width,
                          window.MinHeight > 0 ? window.MinHeight : double.IsNaN(window.Height) ? 540 : window.Height);
        if (by == 1) return;

        var all = (FrameworkElement)window.Content;
        all.LayoutTransform = new ScaleTransform(by, by);
        // The space round it is not in that. At 9 it took so much of the smaller licence window that the last button was cut off.
        all.Margin = new Thickness(all.Margin.Left * by, all.Margin.Top * by, all.Margin.Right * by, all.Margin.Bottom * by);
        // Display puts every letter on whole pixels for the size it was drawn at: enlarged after that, it is a blur.
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
        // Rounding too comes before the enlargement: it cut the last line of pixels off the right edge. SnapsToDevicePixels comes after it.
        window.UseLayoutRounding = false;

        var room = SystemParameters.WorkArea;
        var (wide, high) = (window.ActualWidth, window.ActualHeight);
        (window.MinWidth, window.MinHeight) = (Grown(window.MinWidth, Across), Grown(window.MinHeight, Down));
        if (!window.IsLoaded)
            (window.Width, window.Height) = (Math.Min(Grown(window.Width, Across), room.Width), Math.Min(Grown(window.Height, Down), room.Height));
        // Redrawn while it is open, it keeps the size and the place its user gave it. But one that is too small now grows, to
        // the right and down - so it moves back by as much of that as would be over the edge of the screen. One on another
        // screen, past that edge, stays where it is.
        else if (window.WindowState == WindowState.Normal)
            (window.Left, window.Top) = (Back(window.Left, wide, window.MinWidth, room.Right), Back(window.Top, high, window.MinHeight, room.Bottom));

        double Grown(double size, double edge) => size > 0 ? (size - edge) * by + edge : size;   // NaN stays NaN
        static double Back(double at, double was, double least, double edge) => at >= edge ? at : at - Math.Clamp(at + least - edge, 0, Math.Max(0, least - was));
    }
}
