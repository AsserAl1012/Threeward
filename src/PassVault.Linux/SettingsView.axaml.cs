using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using PassVault.Core.Config;
using PassVault.Core.Vault;

namespace PassVault.Linux;

/// <summary>
/// The settings screen: how the vault window looks. Everything is tried in the preview first, and only Save
/// changes the app. The vault screen does the saving, because a licence may have to come first: see
/// VaultView.SaveSettings.
/// </summary>
public partial class SettingsView : UserControl
{
    /// <summary>What is being tried. Own and Light count only while the scheme is "own".</summary>
    private sealed record Draft(string Scheme, string Own, bool Light, string Theme, string Side, string Rows, int Size)
    {
        /// <summary>look.scheme, as config.toml has it.</summary>
        public string InFile => Scheme == "own" ? (Light ? "light " : "") + Own : Scheme;

        /// <summary>
        /// What the app looks like now: its normal colours while the ones in the file wait for a licence. Once there is
        /// one it is the ones in the file, or Save would write "default" over them.
        /// </summary>
        public static Draft Of(Settings s) => new(
            (s.ColoursWait && !VaultView.Allowed(s.Scheme)) || s.Scheme == "default" ? "default" : Look.Schemes.Any(x => x.Name == s.Scheme) ? s.Scheme : "own",
            Look.Own(s.Scheme.Split(' ')[^1]) ?? "#2FA37C", s.Scheme.StartsWith("light "), s.Theme, s.ListSide, s.Rows, s.FontSize);
    }

    private Draft _draft = Draft.Of(Program.Settings);

    /// <summary>The radio buttons, each with what it looks for in the draft.</summary>
    private readonly List<(RadioButton Button, Func<Draft, bool> IsOn)> _choices = [];

    private readonly Card _default = new("default", free: true), _own = new("your own", free: false);

    /// <summary>The controls are being set from the draft: what they say then is nobody's choice.</summary>
    private bool _showing;

    /// <summary>Picked is for anything on the screen, and for opening it: what was said about the look before is over.</summary>
    public event Action? Picked, Cancelled, SaveAsked;

    public SettingsView()
    {
        InitializeComponent();
        Card Painted(Look.Scheme s)
        {
            var (card, look) = (new Card(s.Name, s.Free), Look.For(s.Name)!);
            card.Paint(look.Void, look.TextPrimary, look.Accent);
            return card;
        }
        Add(Cards, "Colours", "default", d => d.Scheme == "default", d => d with { Scheme = "default" }, _default);
        foreach (var s in Look.Schemes) Add(Cards, "Colours", s.Name, d => d.Scheme == s.Name, d => d with { Scheme = s.Name }, Painted(s));
        Add(Cards, "Colours", "your own", d => d.Scheme == "own", d => d with { Scheme = "own" }, _own);

        Add(OwnShade, "Your own colours, window", "Dark", d => !d.Light, d => d with { Light = false });
        Add(OwnShade, "Your own colours, window", "Light", d => d.Light, d => d with { Light = true });
        foreach (var (text, theme) in new[] { ("As the desktop", "system"), ("Dark", "dark"), ("Light", "light") })
            Add(WindowShade, "Window", text, d => d.Theme == theme, d => d with { Theme = theme });
        foreach (var (text, side) in new[] { ("Left", "left"), ("Right", "right") })
            Add(Side, "List of credentials", text, d => d.Side == side, d => d with { Side = side });
        foreach (var (text, rows) in new[] { ("Roomy", "roomy"), ("Compact", "compact") })
            Add(RowSize, "Rows", text, d => d.Rows == rows, d => d with { Rows = rows });

        // Between two of these, one part of the colour changes evenly: so this is every place on the slider, exactly.
        var rainbow = new LinearGradientBrush { EndPoint = new(1, 0, RelativeUnit.Relative) };
        for (int hue = 0; hue <= 360; hue += 60) rainbow.GradientStops.Add(new(Paint(FromHue(hue)).Color, hue / 360.0));
        Rainbow.Background = rainbow;
        CrestPicture.Crest = Crest.Of("preview");   // made up, as everything in the preview
    }

    private void Add(Panel group, string of, string text, Func<Draft, bool> isOn, Func<Draft, Draft> pick, Card? card = null)
    {
        var button = new RadioButton { Content = card ?? (object)text, GroupName = of };
        if (card is not null) button.Classes.Add("Card");
        // On its own "Left" says nothing. And the cup is only a drawing.
        AutomationProperties.SetName(button, $"{of}: {text.ToLowerInvariant()}{(card is { Free: false } ? ", comes with the licence" : "")}");
        button.IsCheckedChanged += (_, _) =>
        {
            if (button.IsChecked != true) return;
            KeyboardNavigation.SetTabOnceActiveElement(group, button);   // Tab comes back to the one that is on
            if (!_showing) Show(pick(_draft));
        };
        _choices.Add((button, isOn));
        group.Children.Add(button);
    }

    // ---- for the vault screen ----

    /// <summary>From what the app looks like now. Once it is on screen: only there can the preview ask the desktop for its accent colour.</summary>
    internal void Open()
    {
        UpdateLayout();
        Scroller.Offset = default;
        Show(Draft.Of(Program.Settings));
    }

    internal RadioButton PickedCard => _choices.First(c => c.Button.IsChecked == true).Button;   // the cards come first
    internal string PickedName => _draft.Scheme == "own" ? "a look of your own" : $"\"{_draft.Scheme}\"";

    /// <summary>look.scheme, or null while what is in the box for your own colours is neither a colour nor a code.</summary>
    internal string? Scheme => _draft.Scheme == "own" && Typed is null ? null : _draft.InFile;
    internal (string Key, object Value)[] Values =>
    [
        ("look.scheme", _draft.InFile), ("look.list_side", _draft.Side), ("look.rows", _draft.Rows), ("look.font_size", _draft.Size),
        .. ThemeLine.IsVisible ? [("look.theme", _draft.Theme)] : Array.Empty<(string, object)>(),
    ];

    // ---- from what is being tried to the screen ----

    private static SolidColorBrush Paint(Rgb c) => new(Color.FromRgb(c.R, c.G, c.B));

    /// <summary>The colour at a place on the slider: as strong and as light as the first one here, #2FA37C, which reads well on dark and on light.</summary>
    private static Rgb FromHue(double hue) => Rgb.FromHsl(hue, 0.55, 0.41);

    /// <summary>Every control and the preview.</summary>
    private void Show(Draft draft)
    {
        _draft = draft;
        _showing = true;
        foreach (var (button, isOn) in _choices) button.IsChecked = isOn(draft);
        if (Typed != draft.Own || !OwnBox.IsFocused) OwnBox.Text = draft.Own;   // while you type it stays the way you write it
        var mine = Look.For((draft.Light ? "light " : "") + draft.Own)!;
        var own = Rgb.Parse(draft.Own) ?? mine.Accent;
        if (own.Hue is { } hue) Hue.Value = hue;   // a grey is nowhere on the rainbow
        _showing = false;
        Size.Text = $"{draft.Size}";
        (OwnLines.IsVisible, ThemeLine.IsVisible) = (draft.Scheme == "own", draft.Scheme == "default");

        // The app's own look: the theme's grey, and the accent colour picked in the desktop's settings.
        var desktop = Application.Current!.PlatformSettings!.GetColorValues();
        bool dark = draft.Theme == "dark" || draft.Theme == "system" && desktop.ThemeVariant == PlatformThemeVariant.Dark;
        var accent = desktop.AccentColor1;
        _default.Paint(new(dark ? 0x202020 : 0xF3F3F3), dark ? Rgb.White : new(0x1B1B1B), new(accent.R, accent.G, accent.B));
        _own.Paint(mine.Void, mine.TextPrimary, mine.Accent);
        foreach (var part in new[] { "", "PointerOver", "Pressed" }) Hue.Resources["SliderThumbBackground" + part] = Paint(own);

        var look = Look.For(draft.InFile);
        Preview.Styles.Clear();
        Preview.Styles.Add(App.ThemeFor(look));
        // Never "as the desktop" in here: that would be as the window round it.
        Preview.RequestedThemeVariant = look?.Dark ?? dark ? ThemeVariant.Dark : ThemeVariant.Light;
        TextElement.SetFontSize(Preview, draft.Size);
        CrestPicture.Height = 34 * draft.Size / 13.0;   // as App.Paint has it
        bool right = draft.Side == "right";
        Grid.SetColumn(List, right ? 1 : 0);
        Grid.SetColumn(Details, right ? 0 : 1);
        Rows.Classes.Set("compact", draft.Rows == "compact");
        Picked?.Invoke();
    }

    /// <summary>
    /// Side by side while there is room for it, with as many cards beside each other as their names allow. With
    /// large text in a small window the preview goes under the rest.
    /// </summary>
    protected override Size MeasureOverride(Size available)
    {
        double width = available.Width - Halves.Margin.Right, half = (width - 28) / 2;
        bool beside = half >= 17 * FontSize;
        (Halves.ColumnDefinitions[1].Width, Halves.ColumnSpacing) = beside ? (GridLength.Star, 28) : (new(0), 0);
        Grid.SetColumn(PreviewHalf, beside ? 1 : 0);
        Grid.SetRow(PreviewHalf, beside ? 0 : 1);
        Cards.Columns = Math.Clamp((int)((beside ? half : width) / (4.6 * FontSize + 24)), 1, 4);
        return base.MeasureOverride(available);
    }

    // ---- from the screen to what is being tried ----

    private string? Typed => Look.Own(OwnBox.Text ?? "");

    private void OnOwnTyped(object? sender, TextChangingEventArgs e) { if (!_showing && Typed is { } own) Show(_draft with { Own = own }); }
    /// <summary>Colours nobody chose. The code in the box is all there is to them: it gives the same look on every PC.</summary>
    private void OnShuffle(object? sender, RoutedEventArgs e) => Show(_draft with { Scheme = "own", Own = Look.Shuffle() });
    private void OnHueMoved(object? sender, RangeBaseValueChangedEventArgs e) { if (!_showing) Show(_draft with { Own = FromHue(Hue.Value).ToString() }); }
    private void OnSmaller(object? sender, RoutedEventArgs e) => Resize(-1);
    private void OnBigger(object? sender, RoutedEventArgs e) => Resize(+1);
    private void Resize(int by) => Show(_draft with { Size = Math.Clamp(_draft.Size + by, 9, 32) });
    private void OnDefaults(object? sender, RoutedEventArgs e) => Show(Draft.Of(Settings.Load("")));
    private void OnCancel(object? sender, RoutedEventArgs e) => Cancelled?.Invoke();
    private void OnSave(object? sender, RoutedEventArgs e) => SaveAsked?.Invoke();

    /// <summary>The arrow keys go from one choice to the next and pick it, as in every group of radio buttons.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Source is not RadioButton { Parent: Panel group } from) return;
        int row = group == Cards ? Cards.Columns : 1;
        int step = e.Key switch { Key.Left => -1, Key.Right => 1, Key.Up => -row, Key.Down => row, _ => 0 };
        if (step == 0) return;
        e.Handled = true;
        if (group.Children.ElementAtOrDefault(group.Children.IndexOf(from) + step) is not RadioButton to) return;
        to.Focus(NavigationMethod.Directional);
        to.IsChecked = true;
    }

    /// <summary>A scheme in its own colours. The button round it is what lights up.</summary>
    private sealed class Card : Border
    {
        private readonly Border _bar = new() { Width = 22, Height = 6, CornerRadius = new(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        public readonly bool Free;

        public Card(string name, bool free)
        {
            Free = free;
            (Padding, CornerRadius) = (new(6, 5), new(3));
            // There on the free ones too, only not to be seen: so the names in a row are all at the same height.
            var cup = new PathIcon { Data = (Geometry)Application.Current!.Resources["Cup"]!, Opacity = free ? 0 : 0.65, HorizontalAlignment = HorizontalAlignment.Right };
            cup[!WidthProperty] = cup[!HeightProperty] = new DynamicResourceExtension("Size12");
            Child = new StackPanel { Spacing = 3, Children = { new Panel { Children = { _bar, cup } }, new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis } } };
        }

        public void Paint(Rgb background, Rgb text, Rgb accent)
        {
            (Background, _bar.Background) = (SettingsView.Paint(background), SettingsView.Paint(accent));
            TextElement.SetForeground(this, SettingsView.Paint(text));
        }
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
