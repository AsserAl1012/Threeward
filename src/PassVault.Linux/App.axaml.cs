using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using PassVault.Core.Config;
using PassVault.Core.Machine;

namespace PassVault.Linux;

public partial class App : Application
{
    /// <summary>Set once the last net below is telling the user. The vault's own timers stop: see VaultView.Watch.</summary>
    internal static bool Failing { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Paint();

        Dispatcher.UIThread.UnhandledException += OnUnhandled;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();   // it wipes the clipboard as it closes - see MainWindow
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The colours the app has now. Null for its own.</summary>
    internal static Look? Scheme { get; private set; }

    /// <summary>What plays while the PIN is checked. Null for the moving bar alone.</summary>
    internal static UnlockDrawing? Drawing { get; private set; }

    /// <summary>
    /// The look in the settings, on every window that is open and every one still to come. A theme keeps most of
    /// the colours it has handed out, so a new look is a whole new theme object in the old one's place.
    /// Once for each time the settings are read: a missing licence is one more line in their Problems.
    /// </summary>
    internal void Paint()
    {
        Scheme = Program.Settings.Colours(MachineStore.DefaultFolder);
        Drawing = Program.Settings.Drawing(Scheme, MachineStore.DefaultFolder);
        RequestedThemeVariant = VariantFor(Scheme, Program.Settings.Theme);
        Styles[0] = ThemeFor(Scheme);

        // What is not as big as the rest of the text, by its size when that is 13, the normal one. So it follows look.font_size too.
        foreach (var at13 in new[] { 12, 16, 18, 24, 34, 150 }) Resources[$"Size{at13}"] = at13 * Program.Settings.FontSize / 13.0;
    }

    /// <summary>Dark or light. A scheme is one or the other itself, so look.theme does not count with one.</summary>
    internal static ThemeVariant VariantFor(Look? look, string theme) => (look?.Dark, theme) switch
    {
        (true, _) or (null, "dark") => ThemeVariant.Dark,
        (false, _) or (null, "light") => ThemeVariant.Light,
        _ => ThemeVariant.Default,   // follows the desktop
    };

    /// <summary>
    /// Avalonia's theme with this look in it, in the names it has for its colours - or with its own colours, for none.
    /// What is not set here is see-through white or black, and fits any colour. Everything a look brings is in
    /// this one object, so taking it out takes all of it out.
    /// </summary>
    internal static Fluent2Theme ThemeFor(Look? look)
    {
        static Color C(Rgb c) => Color.FromRgb(c.R, c.G, c.B);

        var theme = new Fluent2Theme();
        var own = theme.Resources;

        // Ours, not the theme's: the colour of errors, and how much is left of the main text where it is quieter.
        // Dark text on light loses more when it is faded: "Pick something on the left" was down to 3.1:1 there.
        own["Bad"] = new SolidColorBrush(look is null ? Color.FromRgb(0xE5, 0x53, 0x4B) : C(look.Danger));
        (own["FadeSome"], own["FadeMore"], own["FadeMost"]) = look is { Dark: false } ? (0.8, 0.8, 0.8) : (0.75, 0.7, 0.6);
        // Behind an unlock drawing. It has the scheme's colours, and stands on the window. Without a scheme it is always a dark one.
        own["Night"] = look is null ? new SolidColorBrush(C(Look.Standard.Void)) : Brushes.Transparent;
        if (look is null) return theme;

        theme.Palettes[VariantFor(look, "")] = new ColorPaletteResources
        {
            RegionColor = C(look.Void), BaseHigh = C(look.TextPrimary), Accent = C(look.Accent), ErrorText = C(look.Danger),
            ChromeMediumLow = C(look.Surface),   // the strip along the top of every screen
            ChromeLow = C(look.Surface), ChromeMedium = C(look.Raised), ChromeHigh = C(look.Active), AltHigh = C(look.Void),
        };

        // On dark the theme paints its buttons a paler accent, on light a deeper one, and works both out itself.
        // Ours is right for its background already.
        own["SystemAccentColorLight2"] = own["SystemAccentColorDark1"] = C(look.Accent);

        // What the palette does not reach. Selected text stood on the plain accent: white on yellow, in "contrast".
        own["TextControlSelectionHighlightColor"] = new SolidColorBrush(C(look.Accent), 0.3);
        own["TextControlBackgroundFocused"] = own["MenuFlyoutPresenterBackground"] = own["ScrollBarTrackFillPointerOver"] = new SolidColorBrush(C(look.Raised));

        // A row in a list, picked or under the mouse. The theme has one see-through colour for both, and on "contrast"
        // that was as good as nothing. "Pressed" is also the picked row while the mouse is on it.
        own["ListBoxItemBackgroundPointerOver"] = own["ListBoxItemBackgroundPressed"] = new SolidColorBrush(C(look.Active));

        // On light, a filled button that is off had a white label on pale grey, 1.9:1.
        if (!look.Dark) own["AccentButtonForegroundDisabled"] = new SolidColorBrush(C(look.TextSecondary));

        // Only "contrast" has lines this strong, and they are for the edges of boxes and buttons.
        if (look.Hairline.Contrast(look.Void) > 3)
            foreach (var edge in new[] { "Button", "ToggleButton", "RepeatButton", "TextControl" })
                own[edge + "BorderBrush"] = own[edge + "BorderBrushPointerOver"] = new SolidColorBrush(C(look.Hairline));
        return theme;
    }

    /// <summary>
    /// The last net under everything, as in the Windows app. A password manager that vanishes silently
    /// is worse than one that admits it broke: the user is left wondering whether their vault went with
    /// it. Everything on disk is written through WriteFileSafely, so it did not. What a button's handler
    /// throws lands here, from an async void one too: .NET hands that back to the dispatcher. Without
    /// this the process ended without a word - the window just vanished when the desktop's file picker
    /// refused Threeward.
    ///
    /// Then it ends the process rather than closing the window, which would first save what is being
    /// edited: nothing should be saved from a state nobody understands.
    /// </summary>
    private void OnUnhandled(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (Failing) return;   // a second one while the first is being told
        Failing = true;
        var wiping = GuiClipboard.Wipe();   // now, while the window is still in front: see GuiClipboard.Wipe

        // Avalonia calls a button's Click handler through reflection, which wraps what it throws: the
        // message said only "Exception has been thrown by the target of an invocation".
        var error = e.Exception is TargetInvocationException { InnerException: { } inner } ? inner : e.Exception;

        var ok = new Button { Content = "OK", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
        var message = new Window
        {
            Title = "Threeward", Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            FontSize = Program.Settings.FontSize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16, 16, 16),
                Children =
                {
                    new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = "Threeward has hit a problem and has to close.\n\n" + error.Message
                               + "\n\nYour vault is safe. Nothing is ever written over in place, so the file on your "
                               + "stick is either the last good save or the one before it.",
                    },
                    ok,
                },
            },
        };
        ok.Click += (_, _) => message.Close();
        message.Closed += async (_, _) =>
        {
            await Task.WhenAny(wiping, Task.Delay(3000));   // a clipboard that does not answer never holds the exit
            Environment.Exit(1);
        };

        if ((ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is { IsVisible: true } main)
            _ = message.ShowDialog(main);
        else
            message.Show();
    }
}
