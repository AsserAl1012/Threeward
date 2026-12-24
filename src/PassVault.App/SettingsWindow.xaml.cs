using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PassVault.Core.Config;
using PassVault.Core.Licensing;
using PassVault.Core.Machine;

namespace PassVault.App;

/// <summary>
/// How the vault window looks: its colours, where things are in it, and how big. Everything is tried in the preview
/// first, and only Save changes the app. What is picked is kept nowhere but in the switches themselves.
/// </summary>
public partial class SettingsWindow : Window
{
    private const string Own = "your own";

    /// <summary>For the card that picks it: a scheme in its own colours, or a drawing in those the app has now.</summary>
    private sealed record Card(string Of, string Name, string Title, bool Free, Look Look)
    {
        public Brush Back => SiteMark.Ink(Look.Void);
        public Brush Accent => SiteMark.Ink(Look.Accent);
        public Brush Ink => SiteMark.Ink(Look.TextPrimary);
        public Brush QuietInk => SiteMark.Ink(Look.TextSecondary);
        public Visibility Cup => Free ? Visibility.Collapsed : Visibility.Visible;
        public string Spoken => $"{Of}: {Title}{(Free ? "" : ", comes with the licence")}";
    }

    private int _size;

    /// <summary>The slider is on its way to the colour that was typed, and must not write one of its own.</summary>
    private bool _following;

    public SettingsWindow()
    {
        InitializeComponent();
        TextSize.Apply(this);
        ScreenGuard.Protect(this);

        string[] names = ["default", .. Look.Schemes.Select(s => s.Name), Own];
        foreach (var name in names)
            Cards.Children.Add(new RadioButton { Style = (Style)Resources["SchemeCard"], DataContext = new Card("Colours", name, name, Look.IsFree(name), Look.For(name) ?? Look.Standard) });
        foreach (var (name, title) in new[] { ("default", "Default") }.Concat(UnlockDrawing.All))
            Drawings.Children.Add(new RadioButton { Style = (Style)Resources["DrawingCard"], DataContext = new Card("While unlocking", name, title, name == "default", App.Scheme ?? Look.Standard) });
        Hue.Background = new LinearGradientBrush([.. Enumerable.Range(0, 7).Select(i => new GradientStop(SiteMark.Ink(OnRainbow(i * 60)).Color, i / 6.0))], 0);

        // What the app looks like now. A scheme that waits for a licence is not that: the app has its normal colours. A drawing
        // likewise - but once there is a licence it is lit all the same, or Save would write "default" over it.
        var scheme = App.Settings.Scheme;
        var own = Rgb.Parse(scheme.Split(' ')[^1]);
        Put(App.Scheme is null ? "default" : own is null ? scheme : Own,
            App.Drawing is null && LicenceStore.Load(MachineStore.DefaultFolder) is null ? "default" : App.Settings.Unlock, App.Settings);
        (scheme.StartsWith("light ") ? OwnLight : OwnDark).IsChecked = true;
        OwnBox.Text = $"{own ?? new Rgb(0x2FA37C)}";
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DarkTitleBar.Apply(this);
        Picked(Cards).Focus();
    }

    // ---- what is picked ----

    private static RadioButton Picked(Panel group) => group.Children.Cast<RadioButton>().First(c => c.IsChecked == true);

    private static string PickedIn(Panel cards) => ((Card)Picked(cards).DataContext).Name;

    private string PickedCard => PickedIn(Cards);
    private string Unlock => PickedIn(Drawings);
    private string Motion => MotionOff.IsChecked == true ? "still" : "system";
    private string ListSide => ListRight.IsChecked == true ? "right" : "left";
    private string Band => BandTop.IsChecked == true ? "top" : "bottom";
    private string Rows => RowsCompact.IsChecked == true ? "compact" : "roomy";

    /// <summary>The colour in the box - or null, for anything else that is in there.</summary>
    private Rgb? OwnColour => Rgb.Parse($"#{OwnBox.Text.Trim().TrimStart('#')}");

    // Both for look.scheme.
    private string? OwnScheme => OwnColour is not { } colour ? null : OwnLight.IsChecked == true ? $"light {colour}" : $"{colour}";
    private string? Scheme => PickedCard == Own ? OwnScheme : PickedCard;

    /// <summary>Everything on the screen but your own colour, which stays in its box.</summary>
    private void Put(string card, string drawing, Settings settings)
    {
        _size = settings.FontSize;
        foreach (var (cards, name) in new[] { ((Panel)Cards, card), (Drawings, drawing) })
            cards.Children.Cast<RadioButton>().First(c => ((Card)c.DataContext).Name == name).IsChecked = true;
        (settings.Motion == "still" ? MotionOff : MotionOn).IsChecked = true;
        (settings.ListSide == "right" ? ListRight : ListLeft).IsChecked = true;
        (settings.Band == "top" ? BandTop : BandBottom).IsChecked = true;
        (settings.Rows == "compact" ? RowsCompact : RowsRoomy).IsChecked = true;
        Try();
    }

    /// <summary>What is picked, in the preview. Nothing else changes before Save.</summary>
    private void Try()
    {
        Say("");
        SizeText.Text = $"{_size}";
        OwnPart.Visibility = PickedCard == Own ? Visibility.Visible : Visibility.Collapsed;
        if (OwnScheme is { } own) ((RadioButton)Cards.Children[^1]).DataContext = new Card("Colours", Own, Own, false, Look.For(own)!);

        // The preview is as big as the vault window can get here, and this window has grown itself.
        double times = TextSize.Times(_size, 820, 520);
        SizeNote.Visibility = times < TextSize.Times(_size) ? Visibility.Visible : Visibility.Collapsed;
        if (Scheme is { } scheme)
            Preview.Show(Look.For(scheme) ?? Look.Standard, ListSide, Band, Rows, times / ((FrameworkElement)Content).LayoutTransform.Value.M11);
    }

    private void Say(string text)
    {
        Message.Text = text;
        Message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (text.Length > 0) UIElementAutomationPeer.CreatePeerForElement(Message).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);   // a screen reader reads it out
    }

    private async void OnPicked(object sender, RoutedEventArgs e)
    {
        Try();
        if (!IsLoaded || (e.OriginalSource as FrameworkElement)?.Parent is not Panel group || group != Drawings && group != MotionOn.Parent) return;
        try
        {
            var look = Scheme is { } scheme ? Look.For(scheme) : null;
            await Preview.Unlock(Unlock == "default" ? null : new(Unlock, look), still: Motion == "still" || !SystemParameters.ClientAreaAnimation);
        }
        catch (Exception ex)
        {
            Say($"The unlock drawings cannot be shown on this PC. libSkiaSharp.dll: {ex.GetBaseException().Message}");   // see UnlockWindow.OnLoaded
        }
    }

    private void OnDefault(object sender, RoutedEventArgs e) => Put("default", "default", Settings.Load(""));

    // look.font_size goes from 9 to 32: see Settings.
    private void OnSmaller(object sender, RoutedEventArgs e) { _size = Math.Max(9, _size - 1); Try(); }
    private void OnBigger(object sender, RoutedEventArgs e) { _size = Math.Min(32, _size + 1); Try(); }

    // ---- your own colour ----

    private static Rgb OnRainbow(double hue) => Rgb.FromHsl(hue, 0.55, 0.41);

    private void OnHueMoved(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_following) return;
        OwnBox.Text = $"{OnRainbow(Hue.Value)}";
        Hue.UpdateLayout();   // the thumb works out from where it is itself how far the mouse has gone: it has to be there before the next move
    }

    private void OnOwnTyped(object sender, TextChangedEventArgs e)
    {
        _following = true;
        if (OwnColour?.Hue is { } hue) Hue.Value = hue;   // a grey is nowhere on the rainbow
        _following = false;
        Try();
    }

    /// <summary>
    /// Pressed beside the thumb, it jumps under the mouse, and goes on as if it had been pressed itself: you can press
    /// anywhere on the rainbow and drag. WPF alone only jumps, or pages.
    /// </summary>
    private void OnRainbowPressed(object sender, MouseButtonEventArgs e)
    {
        var track = (Track)Hue.Template.FindName("PART_Track", Hue);
        if (track.Thumb.IsMouseOver) return;

        Hue.Value = track.ValueFromPoint(e.GetPosition(track));
        track.Thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent });
        e.Handled = true;
    }

    // ---- the keyboard ----

    /// <summary>
    /// Tab comes to the choice that is on, and the arrow keys pick as they go. WPF alone would come to the first one
    /// of a group, and go from one to the next without picking it.
    /// </summary>
    private void OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (InputManager.Current.MostRecentInputDevice is not KeyboardDevice || e.NewFocus is not RadioButton to) return;

        var group = (Panel)to.Parent;
        if (e.OldFocus is RadioButton from && from.Parent == group) to.IsChecked = true;
        else if (Keyboard.IsKeyDown(Key.Tab)) Picked(group).Focus();   // a screen reader comes to the choice that it is about to pick
    }

    // ---- saving ----

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (Scheme is not { } scheme)
        {
            Say("Nothing was saved: that is not a colour. Write it like #2FA37C.");
            OwnBox.Focus();
            return;
        }

        var paid = Settings.NeedsLicence(scheme, Unlock);
        bool Waits() => paid.Length > 0 && LicenceStore.Load(MachineStore.DefaultFolder) is null;
        if (Waits())
        {
            var licence = new LicenceWindow { Owner = this };
            licence.Say($"Nothing is saved yet: you need the licence for {paid}. Paste one here, or close this to pick another look.", error: false);
            ((MainWindow)Owner).ShowOver(licence);

            if (PresentationSource.FromVisual(this) is null) return;   // the vault has locked, and this window went with it
            if (Waits())
            {
                Say($"Nothing was saved: you need the licence for {paid}. \"default\", {string.Join(" and ", Look.Schemes.Where(s => s.Free).Select(s => $"\"{s.Name}\""))} are free, and so is unlocking without a drawing.");
                return;
            }
        }

        try
        {
            // The new file takes the place of the old one, and Windows allows that for a read-only one too. With a link in
            // that place, the file behind it is the one that counts: that is what Save writes.
            var file = new FileInfo(Settings.DefaultPath);
            if (file.Exists && (file.ResolveLinkTarget(true) ?? file) is FileInfo { Exists: true, IsReadOnly: true }) throw new UnauthorizedAccessException();
            Settings.Save(Settings.DefaultPath, ("look.scheme", scheme), ("look.unlock", Unlock), ("look.motion", Motion),
                ("look.font_size", _size), ("look.list_side", ListSide), ("look.rows", Rows), ("look.band", Band));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say("Nothing was saved: Windows would not let Threeward write config.toml. It may be read-only, or open in another program.");
            return;
        }
        DialogResult = true;
    }
}
