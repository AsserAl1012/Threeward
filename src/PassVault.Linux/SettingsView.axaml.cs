using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PassVault.Core.Config;

namespace PassVault.Linux;

/// <summary>The settings screen: how the vault window looks. Everything is tried in the preview first, and only Save changes the app.</summary>
public partial class SettingsView : UserControl
{
    /// <summary>What is being tried. Own and Light count only while the scheme is "own".</summary>
    private sealed record Draft(string Scheme, string Own, bool Light, string Theme, string Side, string Rows, int Size)
    {
        /// <summary>By the names config.toml has.</summary>
        public (string Key, object Value)[] Values =>
        [
            ("look.scheme", Scheme == "own" ? (Light ? "light " : "") + Own : Scheme),
            ("look.theme", Theme), ("look.list_side", Side), ("look.rows", Rows), ("look.font_size", Size),
        ];

        /// <summary>What the app looks like now: its normal colours while the ones in the file wait for a licence.</summary>
        public static Draft Of(Settings s) => new(
            s.ColoursWait || s.Scheme == "default" ? "default" : Look.Schemes.Any(x => x.Name == s.Scheme) ? s.Scheme : "own",
            Rgb.Parse(s.Scheme.Replace("light ", ""))?.ToString() ?? "#2FA37C", s.Scheme.StartsWith("light "), s.Theme, s.ListSide, s.Rows, s.FontSize);
    }

    private Draft _draft = Draft.Of(Program.Settings);

    /// <summary>The radio buttons, each with what it looks for in the draft.</summary>
    private readonly List<(RadioButton Button, Func<Draft, bool> IsOn)> _choices = [];

    /// <summary>The screen can go. With what to say, when something was saved.</summary>
    public event Action<string?>? Done;

    public SettingsView()
    {
        InitializeComponent();
        foreach (var name in new[] { "default" }.Concat(Look.Schemes.Select(s => s.Name)))
            Cards.Children.Add(Choice("Colours", name, d => d.Scheme == name, d => d with { Scheme = name }, Card(name, Look.For(name))));
        Cards.Children.Add(Choice("Colours", "your own", d => d.Scheme == "own", d => d with { Scheme = "own" }, _own));
        foreach (var card in Cards.Children.Cast<RadioButton>())
            (card.Padding, card.Margin, card.HorizontalAlignment, card.HorizontalContentAlignment) = (new(3), new(0, 0, 4, 4), HorizontalAlignment.Stretch, HorizontalAlignment.Stretch);

        Own.Children.Add(Choice("Your own colour, on a window that is", "dark", d => !d.Light, d => d with { Light = false }));
        Own.Children.Add(Choice("Your own colour, on a window that is", "light", d => d.Light, d => d with { Light = true }));
        foreach (var (text, theme) in new[] { ("as the desktop", "system"), ("dark", "dark"), ("light", "light") })
            Shade.Children.Add(Choice("Window", text, d => d.Theme == theme, d => d with { Theme = theme }));
        foreach (var side in new[] { "left", "right" })
            Side.Children.Add(Choice("List of credentials", side, d => d.Side == side, d => d with { Side = side }));
        foreach (var rows in new[] { "roomy", "compact" })
            RowSize.Children.Add(Choice("Rows", rows, d => d.Rows == rows, d => d with { Rows = rows }));

        // Not before it is in the window: only then can the theme ask the desktop for its accent colour, for "default".
        Preview.AttachedToVisualTree += (_, _) => Show(_draft);
    }

    private RadioButton Choice(string of, string text, Func<Draft, bool> isOn, Func<Draft, Draft> pick, Control? card = null)
    {
        var button = new RadioButton { Content = card ?? (object)text, GroupName = of };
        AutomationProperties.SetName(button, $"{of}: {text}");   // on its own "left" says nothing
        button.IsCheckedChanged += (_, _) =>
        {
            if (button.IsChecked != true) return;
            KeyboardNavigation.SetTabOnceActiveElement((InputElement)button.Parent!, button);   // Tab comes back to the one that is on
            Try(pick(_draft));
        };
        _choices.Add((button, isOn));
        return button;
    }

    /// <summary>A scheme in its own colours. The button round it is what lights up.</summary>
    private static Border Card(string name, Look? look)
    {
        var card = new Border
        {
            Padding = new(5, 7), CornerRadius = new(3),
            Child = new StackPanel
            {
                Children =
                {
                    new Border { Width = 22, Height = 6, CornerRadius = new(2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new(0, 0, 0, 6) },
                    new TextBlock { Text = name },
                },
            },
        };
        PaintCard(card, look);
        return card;
    }

    private static void PaintCard(Border card, Look? look)
    {
        static SolidColorBrush Brush(Rgb c) => new(Color.FromRgb(c.R, c.G, c.B));
        var parts = ((StackPanel)card.Child!).Children;
        // The app's own look: the theme's dark grey, and the accent colour picked in the desktop's settings.
        card.Background = look is null ? new SolidColorBrush(0xFF202020) : Brush(look.Void);
        ((Border)parts[0]).Background = look is null ? new SolidColorBrush(Application.Current!.PlatformSettings!.GetColorValues().AccentColor1) : Brush(look.Accent);
        ((TextBlock)parts[1]).Foreground = look is null ? Brushes.White : Brush(look.TextPrimary);
    }

    private readonly Border _own = Card("your own", null);

    /// <summary>From the settings in force.</summary>
    internal void Open() => Show(Draft.Of(Program.Settings));

    private void Try(Draft draft) { if (draft != _draft) Show(draft); }

    /// <summary>Every control and the preview, from what is being tried.</summary>
    private void Show(Draft draft)
    {
        _draft = draft;
        foreach (var (button, isOn) in _choices) button.IsChecked = isOn(draft);
        (OwnBox.Text, Size.Value) = (draft.Own, draft.Size);
        (OwnLine.IsVisible, ThemeLine.IsVisible) = (draft.Scheme == "own", draft.Scheme == "default");
        PaintCard(_own, Look.For((draft.Light ? "light " : "") + draft.Own));

        var tried = Settings.Load("", draft.Values.Select(v => $"{v.Key}={v.Value}"));
        var look = Look.For(tried.Scheme);
        Preview.Styles[0] = App.ThemeFor(look);
        Preview.RequestedThemeVariant = App.VariantFor(look, tried.Theme);
        TextElement.SetFontSize(Preview, tried.FontSize);
        bool right = tried.ListSide == "right";
        Grid.SetColumn(List, right ? 1 : 0);
        Grid.SetColumn(Details, right ? 0 : 1);
        Rows.Classes.Set("compact", tried.Rows == "compact");
    }

    private void OnOwnChanged(object? sender, TextChangedEventArgs e) { if (Rgb.Parse(OwnBox.Text ?? "") is { } own) Try(_draft with { Own = own.ToString() }); }
    private void OnSizeChanged(object? sender, NumericUpDownValueChangedEventArgs e) { if (Size.Value is { } size) Try(_draft with { Size = (int)size }); }
    private void OnDefaults(object? sender, RoutedEventArgs e) => Show(Draft.Of(Settings.Load("")));
    private void OnCancel(object? sender, RoutedEventArgs e) => Done?.Invoke(null);

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        try
        {
            Settings.Save(Settings.DefaultPath, _draft.Values);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            (Message.Text, Message.IsVisible) = ($"Could not write your settings - {ex.Message}", true);
            return;
        }
        (TopLevel.GetTopLevel(this) as MainWindow)?.ShowSettings();
        Done?.Invoke("Saved.");
    }
}

/// <summary>The small window in it. To a screen reader it is one thing with a name, not a second vault with boxes of its own.</summary>
public sealed class Preview : ThemeVariantScope
{
    protected override AutomationPeer OnCreateAutomationPeer() => new OneThing(this);

    private sealed class OneThing(Control owner) : ControlAutomationPeer(owner)
    {
        protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => [];
    }
}
