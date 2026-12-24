using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PassVault.Core.Config;

/// <summary>One colour, written #RRGGBB.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Black = new(0x000000), White = new(0xFFFFFF);

    public Rgb(int rgb) : this((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) { }

    /// <summary>"#2FA37C", or null for anything else.</summary>
    public static Rgb? Parse(string text)
        => text.Length == 7 && text[0] == '#' && int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
            ? new Rgb(rgb) : null;

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>With some of another colour mixed in: 0 is none of the other one, 1 is only the other one.</summary>
    public Rgb Mix(Rgb other, double part)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
        return new(Channel(R, other.R), Channel(G, other.G), Channel(B, other.B));
    }

    /// <summary>How light it looks to an eye, 0 to 1, as WCAG works it out.</summary>
    public double Luminance => 0.2126 * Light(R) + 0.7152 * Light(G) + 0.0722 * Light(B);

    private static double Light(byte c) => c <= 10 ? c / 255.0 / 12.92 : Math.Pow((c / 255.0 + 0.055) / 1.055, 2.4);

    /// <summary>How well it reads on another colour, 1 to 21. WCAG asks 4.5 of small text.</summary>
    public double Contrast(Rgb other)
        => (Math.Max(Luminance, other.Luminance) + 0.05) / (Math.Min(Luminance, other.Luminance) + 0.05);

    /// <summary>
    /// This colour, moved just far enough to read well on all of these: lighter when they are dark, darker when
    /// they are light. Lighter is brighter first and paler only after that, so navy turns blue and not grey.
    /// </summary>
    public Rgb ReadableOn(double contrast, params Rgb[] backgrounds)
    {
        Rgb[] way = backgrounds[0].Luminance < 0.18 ? [this, Brightest, White] : [this, Black, Black];
        for (int i = 0; i < 200; i++)
        {
            var moved = way[i / 100].Mix(way[i / 100 + 1], i % 100 / 100.0);
            if (backgrounds.All(b => moved.Contrast(b) >= contrast)) return moved;
        }
        return way[2];
    }

    private int Top => Math.Max(R, Math.Max(G, B));

    /// <summary>The same colour with all the light it can have. For black that is white.</summary>
    public Rgb Brightest => Top == 0 ? White : new((byte)(R * 255 / Top), (byte)(G * 255 / Top), (byte)(B * 255 / Top));

    /// <summary>Where it is on the colour wheel, in degrees: 0 red, 120 green, 240 blue. Null when it is too grey to say.</summary>
    public double? Hue
    {
        get
        {
            double range = Top - Math.Min(R, Math.Min(G, B));
            if (range <= Top / 10.0) return null;
            return 60 * (Top == R ? (G - B) / range + 6 : Top == G ? (B - R) / range + 2 : (R - G) / range + 4) % 360;
        }
    }

    /// <summary>The colour at this place on the wheel, with this strength and lightness from 0 to 1.</summary>
    public static Rgb FromHsl(double hue, double strength, double lightness)
    {
        byte Channel(int n)
        {
            var k = (n + (hue + 360) / 30) % 12;
            return (byte)Math.Round(255 * (lightness - strength * Math.Min(lightness, 1 - lightness) * Math.Clamp(Math.Min(k - 3, 9 - k), -1, 1)));
        }
        return new(Channel(0), Channel(8), Channel(4));
    }
}

/// <summary>
/// Every colour in a window, by name. look.scheme picks the set. A scheme is only five colours. The rest is worked
/// out here, and so is that all of it can be read - in the schemes below, and in one made from any colour somebody
/// types. Only the default look of the Windows app was picked by hand, colour by colour.
/// </summary>
public sealed partial record Look(
    bool Dark,
    Rgb Void, Rgb Surface, Rgb Raised, Rgb Hover, Rgb Active, Rgb Press,
    Rgb Hairline, Rgb HairStrong, Rgb Bevel,
    Rgb TextPrimary, Rgb TextSecondary, Rgb TextDisabled,
    Rgb Accent, Rgb AccentHover, Rgb AccentPress, Rgb AccentBevel, Rgb InkOnAccent,
    Rgb Danger, Rgb Success,
    Rgb IdleWash, Rgb WorkWash, Rgb GoodWash, Rgb BadWash)
{
    /// <summary>
    /// The look the Windows app was made in, and what "default" is there. UI.md says what each colour is for. Four flat
    /// surfaces, no gradients except the 1px top bevel, and one brass: this is live, or this commits. The washes are
    /// the only backgrounds in the product that ever animate: the state band.
    /// </summary>
    public static readonly Look Standard = new(Dark: true,
        Void: new(0x0E0F12), Surface: new(0x15171B), Raised: new(0x1C1F24), Hover: new(0x1C1F24), Active: new(0x23272E), Press: new(0x121419),
        Hairline: new(0x2A2E35), HairStrong: new(0x343941), Bevel: new(0x3E444D),
        TextPrimary: new(0xE8EAED), TextSecondary: new(0x9AA1AB), TextDisabled: new(0x5D646E),
        Accent: new(0xD8A249), AccentHover: new(0xE2AE58), AccentPress: new(0xB8873A), AccentBevel: new(0xE6BA6E), InkOnAccent: new(0x0E0F12),
        Danger: new(0xEC6A60), Success: new(0x4FB286),
        IdleWash: new(0x191B20), WorkWash: new(0x241D10), GoodWash: new(0x10201A), BadWash: new(0x261518));

    /// <param name="Free">For everybody. The others come with a licence: see Settings.Colours.</param>
    public sealed record Scheme(string Name, bool Free, int Background, int Text, int Accent, int Danger, int Success);

    public static readonly Scheme[] Schemes =
    [
        //  name       free   background text      accent    danger    success
        new("paper",    true,  0xF3EDE1, 0x2B261E, 0x7E560F, 0xB3261E, 0x2C6B46),   // light: warm paper, dark brass
        new("contrast", true,  0x000000, 0xFFFFFF, 0xFFD60A, 0xFF8080, 0x3DDC84),   // black, white and yellow
        new("midnight", false, 0x0B1020, 0xE6EBF7, 0x8CB4FF, 0xFF7A85, 0x5FCB9A),   // deep navy, soft blue
        new("forest",   false, 0x0A1A12, 0xE5EDE3, 0xCCC25F, 0xEE7063, 0x54C08A),   // green-black, lichen gold: green means success
        new("rose",     false, 0x1C0D17, 0xF6E9F1, 0xF08DB5, 0xFF7A59, 0x5FC598),   // plum-black, pink
        new("ocean",    false, 0x07161A, 0xE3F0F2, 0x4FD1D9, 0xFF7B72, 0x6CCB7E),   // teal-black, aqua
        new("lavender", false, 0xEFECF8, 0x25203A, 0x6B46C1, 0xB42341, 0x1E6D46),   // light: violet
        new("sand",     false, 0xF0DCC5, 0x35241A, 0x9C3808, 0x9C1040, 0x2B6537),   // light: desert sand, burnt orange
        new("ember",    false, 0x1B0F08, 0xF6EBE2, 0xFF8C42, 0xFF6B81, 0x6CC08B),   // warm black, orange
        new("mono",     false, 0x111111, 0xDEDEDE, 0xFFFFFF, 0xEC6A60, 0x4FB286),   // greys: only danger and success have a colour
    ];

    /// <summary>Whether a look.scheme value is for everybody: the default and the free schemes. A colour of your own is not.</summary>
    public static bool IsFree(string scheme) => scheme == "default" || Schemes.Any(s => s.Free && s.Name == scheme);

    /// <summary>
    /// The colours for a look.scheme value: the name of a scheme, or colours of your own - "#RRGGBB" for a dark one made
    /// from that colour, a code from Shuffle, or either of them after "light ". Null means the app keeps its own - for
    /// "default", and for anything else.
    /// </summary>
    public static Look? For(string scheme)
    {
        if (Schemes.FirstOrDefault(s => s.Name == scheme) is { } s)
            return From(new(s.Background), new(s.Text), new(s.Accent), new(s.Danger), new(s.Success));
        bool dark = !scheme.StartsWith("light ");
        var own = dark ? scheme : scheme[6..].TrimStart(' ');
        return Rgb.Parse(own) is { } colour ? FromOne(colour, dark) : Code().IsMatch(own) ? FromCode(own, dark) : null;
    }

    /// <summary>
    /// What somebody typed for colours of their own, the way look.scheme has it: "2fa37c" is "#2FA37C", and "k7q2-9xwm" is
    /// "K7Q2-9XWM". Null when it is neither a colour nor a code.
    /// </summary>
    public static string? Own(string typed)
    {
        typed = typed.Trim().TrimStart('#').ToUpperInvariant();
        return Rgb.Parse($"#{typed}") is not null ? $"#{typed}" : Code().IsMatch(typed) ? typed : null;
    }

    /// <summary>A code for colours nobody chose. No 0, 1, I or O in it: people read these out to each other.</summary>
    public static string Shuffle()
    {
        var code = RandomNumberGenerator.GetString("23456789ABCDEFGHJKLMNPQRSTUVWXYZ", 8);
        return $"{code[..4]}-{code[4..]}";
    }

    [GeneratedRegex(@"^[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}\z")]
    private static partial Regex Code();

    /// <summary>
    /// A scheme from a code. The code picks one place on the colour wheel for the window and one for the accent, and how
    /// strong each is. It has to give the same colours in every version: people keep the look they have, and share it.
    /// </summary>
    private static Look FromCode(string code, bool dark)
    {
        var chance = SHA256.HashData(Encoding.ASCII.GetBytes(code));
        double Pick(int n, double from, double to) => from + (to - from) * chance[n] / 255;
        double window = Pick(0, 0, 360), accent = Pick(1, 0, 360);
        return dark
            // Green looks lighter than blue does with the same number. So it is measured how dark a window has to be at
            // least: any lighter, and the faintest text of the Linux app would be hard to read on it.
            ? FromAccent(Rgb.FromHsl(window, Pick(2, 0.35, 0.80), Pick(3, 0.055, 0.125)).ReadableOn(15.4, Rgb.White), Rgb.FromHsl(window, 0.35, 0.92),
                         Rgb.FromHsl(accent, Pick(4, 0.55, 1), Pick(5, 0.60, 0.74)), dark)
            : FromAccent(Rgb.FromHsl(window, Pick(2, 0.35, 0.65), Pick(3, 0.87, 0.95)), Rgb.FromHsl(window, 0.25, 0.14),
                         Rgb.FromHsl(accent, Pick(4, 0.50, 0.90), Pick(5, 0.28, 0.42)), dark);
    }

    /// <summary>A scheme from one colour. It becomes the accent, with a breath of it in the background and the text.</summary>
    private static Look FromOne(Rgb colour, bool dark) => dark
        ? FromAccent(new Rgb(0x0B0C0E).Mix(colour.Brightest, 0.07), new Rgb(0xE8EAED).Mix(colour.Brightest, 0.05), colour, dark)
        : FromAccent(new Rgb(0xF6F5F3).Mix(colour.Brightest, 0.07), new Rgb(0x1E1F22).Mix(colour, 0.10), colour, dark);

    /// <summary>A scheme whose accent nobody checked by eye: this finds the red and the green that go with it.</summary>
    private static Look FromAccent(Rgb background, Rgb text, Rgb accent, bool dark)
    {
        // Red still means danger and green still means success. When the colour is red or green itself, they step
        // aside: a red Save beside a red Delete is asking for the wrong click. Danger by 30 degrees and no further:
        // at 35 it is nearly the brass of the default look, and that is the colour of Save there.
        double Clear(double hue, double step)
        {
            if (accent.Hue is not { } own) return hue;
            var apart = (hue - own + 540) % 360 - 180;
            return Math.Abs(apart) >= step ? hue : own + (apart < 0 ? -step : step);
        }

        return From(background, text, accent,
            Rgb.FromHsl(Clear(5, 30), dark ? 0.95 : 0.90, dark ? 0.62 : 0.34),
            Rgb.FromHsl(Clear(145, 35), dark ? 0.40 : 0.45, dark ? 0.52 : 0.28));
    }

    private static Look From(Rgb background, Rgb text, Rgb accent, Rgb danger, Rgb success)
    {
        bool dark = background.Luminance < 0.18;       // darker than this, white reads better on it than black
        bool strong = background.Contrast(text) > 20;  // black and white themselves: "contrast", whose edges must show too

        // Steps from the background towards the text, measured off the default look. On a light background a panel
        // goes the other way, towards white: a step darker looks dirty there, not raised.
        Rgb Step(double part) => background.Mix(text, part);
        var surface = dark ? Step(0.036) : background.Mix(Rgb.White, 0.55);
        var raised = dark ? Step(0.073) : background.Mix(Rgb.White, 0.9);
        var active = dark ? Step(strong ? 0.18 : 0.11) : Step(0.035).Mix(accent, 0.06);
        var hover = dark ? raised : surface.Mix(active, 0.45);   // a row under the mouse. On light, raised hardly shows on a panel
        var line = strong ? 0.45 : dark ? 0.143 : 0.17;

        Rgb Wash(Rgb of) => dark ? background.Mix(Rgb.Black, 0.5).Mix(of.Brightest, 0.14) : surface.Mix(of.Brightest, 0.12);
        Rgb idle = surface.Mix(raised, 0.5), work = Wash(accent), good = Wash(success), bad = Wash(danger);

        // Whatever is written has to read on whatever it is written on.
        Rgb[] under = [background, surface, raised, active, idle, work, good, bad];
        text = text.ReadableOn(7, under);
        accent = accent.ReadableOn(4.5, under);

        // The label on the accent: near-black or white, whichever reads better.
        Rgb nearBlack = new(0x0E0F12);
        bool darkInk = nearBlack.Contrast(accent) > Rgb.White.Contrast(accent);
        var ink = darkInk ? nearBlack : Rgb.White;

        // An accent button answers the mouse as the brass one does: lighter under it, darker when pressed. A very bright
        // one, or one with a white label, goes darker and then darker still. One that is nearly black goes lighter twice.
        bool lift = accent.Luminance < (darkInk ? 0.6 : 0.03);
        var away = lift ? Rgb.White : Rgb.Black;

        return new Look(dark,
            background, surface, raised, hover, active, Press: Step(dark ? 0.024 : 0.17),
            Hairline: Step(line), HairStrong: Step(line * 1.35), Bevel: Step(line * (dark ? 1.7 : 0.6)),
            text, TextSecondary: Step(strong ? 0.85 : 0.67).ReadableOn(4.5, under),
            TextDisabled: Step(strong ? 0.55 : 0.39).ReadableOn(strong ? 4.5 : 2.5, under),
            accent, AccentHover: accent.Mix(away, 0.13),
            AccentPress: (lift && darkInk ? accent.Mix(Rgb.Black, 0.15) : accent.Mix(away, 0.25)).ReadableOn(4.5, ink),
            AccentBevel: accent.Mix(Rgb.White, 0.24), ink,
            danger.ReadableOn(4.5, under), success.ReadableOn(4.5, under),
            idle, work, good, bad);
    }
}
