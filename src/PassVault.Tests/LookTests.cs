using PassVault.Core.Config;

namespace PassVault.Tests;

/// <summary>Colour schemes. The promise is that everything can be read, in every scheme and in one made from any colour.</summary>
public class LookTests
{
    /// <summary>The rest of this file measures with Contrast, so that comes first. The last three are the ones UI.md has.</summary>
    [Theory]
    [InlineData("#FFFFFF", "#000000", 21)]
    [InlineData("#767676", "#FFFFFF", 4.54)]
    [InlineData("#D8A249", "#0E0F12", 8.38)]
    [InlineData("#FFFFFF", "#D8A249", 2.29)]
    [InlineData("#5D646E", "#23272E", 2.51)]
    public void Contrast_is_what_WCAG_says(string ink, string background, double expected)
        => Assert.Equal(expected, Rgb.Parse(ink)!.Value.Contrast(Rgb.Parse(background)!.Value), 2);

    public static TheoryData<string> Names => [.. Look.Schemes.Select(s => s.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void Everything_in_a_scheme_can_be_read(string name)
    {
        AssertReadable(name, Look.For(name)!);
        Assert.Equal(name is not ("paper" or "lavender" or "sand"), Look.For(name)!.Dark);
    }

    /// <summary>24 hues, 11 lightnesses and 5 strengths, dark and light: 2640 things somebody could type.</summary>
    [Fact]
    public void Everything_can_be_read_in_a_scheme_made_from_any_colour()
    {
        for (int hue = 0; hue < 360; hue += 15)
            for (int light = 0; light <= 10; light++)
                for (int strength = 0; strength <= 4; strength++)
                {
                    var colour = Rgb.FromHsl(hue, strength / 4.0, light / 10.0);
                    AssertReadable($"{colour}", Look.For($"{colour}")!, dark: true);
                    AssertReadable($"light {colour}", Look.For($"light {colour}")!, dark: false);
                }
    }

    [Fact]
    public void Everything_can_be_read_in_what_Shuffle_makes()
    {
        var any = new Random(1);   // the same codes every time: a test that fails one day in fifty helps nobody
        for (int i = 0; i < 3000; i++)
        {
            var code = new string(any.GetItems("23456789ABCDEFGHJKLMNPQRSTUVWXYZ".AsSpan(), 8)).Insert(4, "-");
            AssertReadable(code, Look.For(code)!, dark: true);
            AssertReadable($"light {code}", Look.For($"light {code}")!, dark: false);
        }
    }

    [Fact]
    public void Shuffle_makes_a_code_that_it_knows_itself_and_never_the_same_one()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => Look.Shuffle()).ToHashSet();
        Assert.Equal(500, codes.Count);
        Assert.All(codes, code => Assert.Equal(code, Look.Own(code)));
        Assert.All(codes, code => Assert.NotNull(Look.For(code)));
    }

    /// <summary>
    /// People keep the look they have, and give its code to others. If this fails, do not change the test: change back
    /// what made it fail, or every shuffled window out there gets other colours with the next version.
    /// </summary>
    [Theory]
    [InlineData("K7Q2-9XWM", "#1F0D1F #F2E3F2 #41FD9E #FF5547 #5CB654")]
    [InlineData("light K7Q2-9XWM", "#F0DEF1 #2C1B2D #076B38 #A51609 #2D6827")]
    [InlineData("AAAA-2222", "#070B2F #E3E5F2 #ECF087 #FD5243 #54B67C")]
    public void A_code_gives_the_same_colours_in_every_version(string code, string expected)
        => Assert.Equal(expected, $"{Look.For(code)!.Void} {Look.For(code)!.TextPrimary} {Look.For(code)!.Accent} {Look.For(code)!.Danger} {Look.For(code)!.Success}");

    [Theory]
    [InlineData("#2FA37C", "#2FA37C")]
    [InlineData(" 2fa37c ", "#2FA37C")]
    [InlineData("k7q2-9xwm", "K7Q2-9XWM")]
    [InlineData("K7Q2 9XWM", null)]
    [InlineData("K7Q2-9XWO", null)]
    [InlineData("#2FA37", null)]
    [InlineData("paper", null)]
    [InlineData("light #2FA37C", null)]
    [InlineData("", null)]
    public void What_somebody_types_is_a_colour_a_code_or_neither(string typed, string? expected) => Assert.Equal(expected, Look.Own(typed));

    private static void AssertReadable(string scheme, Look look, bool? dark = null)
    {
        Rgb[] under = [look.Void, look.Surface, look.Raised, look.Hover, look.Active, look.IdleWash, look.WorkWash, look.GoodWash, look.BadWash];

        void Reads(string what, double atLeast, Rgb ink, params Rgb[] on)
        {
            foreach (var b in on)
                Assert.True(ink.Contrast(b) >= atLeast, $"{scheme}: {what} {ink} on {b} is only {ink.Contrast(b):0.00}:1");
        }
        Reads("text", 7, look.TextPrimary, under);
        Reads("secondary text", 4.5, look.TextSecondary, under);
        Reads("accent", 4.5, look.Accent, under);
        Reads("danger", 4.5, look.Danger, under);
        Reads("success", 4.5, look.Success, under);
        Reads("ink on the accent", 4.5, look.InkOnAccent, look.Accent, look.AccentHover, look.AccentPress);

        // Switched off, and it shows - but it is still there. Whoever picks "contrast" has to be able to read it.
        Reads("disabled text", scheme == "contrast" ? 4.5 : 2.5, look.TextDisabled, under);
        foreach (var b in under)
            Assert.True(look.TextDisabled.Contrast(b) < 0.7 * look.TextSecondary.Contrast(b), $"{scheme}: disabled text does not look disabled on {b}");

        // The Linux app fades its main text for the quieter ones: down to 60% on dark, and on light to 80% of the
        // 89% the theme draws text with. See FadeMost in its App.axaml, and App.Paint.
        foreach (var b in new[] { look.Void, look.Surface, look.Active })
            Assert.True(b.Mix(look.TextPrimary, look.Dark ? 0.6 : 0.8 * 0.89).Contrast(b) >= 4.5, $"{scheme}: faded text on {b}");

        // A panel comes towards you, on a light background too. A step darker looks dirty there.
        Assert.True(look.Raised.Luminance > look.Surface.Luminance && look.Surface.Luminance > look.Void.Luminance, $"{scheme}: panels");

        // It answers the mouse: a row, a button and a filled button, each under it and then picked or pressed. A white
        // Save stayed white. Most change by 1.1:1 or more. The faintest is Save under the mouse in "#FF00FF".
        (Rgb Before, Rgb After)[] steps =
        [
            (look.Surface, look.Hover), (look.Hover, look.Active),
            (look.Raised, look.Active), (look.Active, look.Press),
            (look.Accent, look.AccentHover), (look.AccentHover, look.AccentPress), (look.AccentPress, look.Accent),
        ];
        foreach (var (before, after) in steps)
            Assert.True(before.Contrast(after) >= 1.03, $"{scheme}: {before} and {after} look the same");

        // Save and Delete stand side by side. A grey accent has no hue to mix up.
        if (look.Accent.Hue is { } accent && look.Danger.Hue is { } danger)
            Assert.True(Math.Abs((danger - accent + 540) % 360 - 180) > 25, $"{scheme}: accent {look.Accent} and danger {look.Danger} look alike");

        if (dark is not null) Assert.Equal(dark, look.Dark);
    }

    /// <summary>Null is "leave the app's own colours alone" - which is all that "default" may ever do.</summary>
    [Theory]
    [InlineData("default")]
    [InlineData("")]
    [InlineData("Paper")]
    [InlineData("2FA37C")]
    [InlineData("#2FA37")]
    [InlineData("#2FA37G")]
    [InlineData("light")]
    [InlineData("light paper")]
    [InlineData("#C2456B ")]
    [InlineData("light #C2456B ")]
    [InlineData("light \t#C2456B")]
    [InlineData("K7Q2-9XW")]
    [InlineData("k7q2-9xwm")]
    [InlineData("K7Q2-9XW1")]
    [InlineData("K7Q2-9XWM\n")]
    public void The_default_and_anything_unknown_change_no_colour(string scheme) => Assert.Null(Look.For(scheme));

    /// <summary>The Windows app's own look is the only one picked by hand, colour by colour. It keeps the same promise.</summary>
    [Fact]
    public void Everything_in_the_default_look_can_be_read() => AssertReadable("default", Look.Standard, dark: true);
}
