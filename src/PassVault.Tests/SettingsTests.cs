using System.Reflection;
using System.Text;
using PassVault.Core.Config;
using PassVault.Core.Crypto;

namespace PassVault.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"pv-config-{Guid.NewGuid().ToString("N")[..8]}.toml");

    public void Dispose()
    {
        foreach (var file in new[] { _file, _file + ".bak" })
            if (File.Exists(file)) File.Delete(file);
        GC.SuppressFinalize(this);
    }

    private Settings Load(string text, params string[] overrides)
    {
        File.WriteAllText(_file, text);
        return Settings.Load(_file, overrides);
    }

    [Fact]
    public void With_no_file_everything_is_the_default()
    {
        var s = Settings.Load(_file);

        Assert.Empty(s.Problems);
        Assert.Equal(5, s.LockAfterMinutes);
        Assert.Equal(20, s.ClearClipboardAfterSeconds);
        Assert.True(s.UseChip);
    }

    /// <summary>The file "config init" writes documents every setting. It must say exactly what the code does.</summary>
    [Fact]
    public void The_template_is_exactly_the_defaults_with_nothing_to_complain_about()
    {
        var fromTemplate = Load(Settings.Template);
        var defaults = Settings.Load(_file + ".none");

        Assert.Empty(fromTemplate.Problems);
        Assert.Equal(All(defaults), All(fromTemplate));
    }

    /// <summary>Every setting as text, one a line. Not the static DefaultPath: it is no setting, and it changes for a moment while FolderMoveTests runs.</summary>
    private static string All(Settings s) => string.Join("\n", typeof(Settings).GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(p => p.Name != nameof(Settings.Problems)).Select(p => $"{p.Name} = {System.Text.Json.JsonSerializer.Serialize(p.GetValue(s))}"));

    /// <summary>Every key the template names is one the code reads - a changed value for each comes through.</summary>
    [Fact]
    public void Every_setting_can_be_changed()
    {
        var s = Load("""
            [lock]
            after_minutes = 30
            when_stick_removed = false
            when_screen_locks = false
            [clipboard]
            clear_after_seconds = 45
            [generator]
            length = 32
            symbols = false
            [pin]
            min_length = 8
            [sticks]
            extra_places = ["/mnt/usb", '/media/C:\odd']
            [chip]
            use = "off"
            [look]
            scheme = "midnight"
            theme = "light"
            font_size = 16
            list_side = "right"
            rows = "compact"
            band = "top"
            unlock = "owl"
            motion = "still"
            """);

        Assert.Empty(s.Problems);
        Assert.Equal((30, false, false, 45, 32, false, 8, false, "light", 16),
                     (s.LockAfterMinutes, s.LockWhenStickRemoved, s.LockWhenScreenLocks, s.ClearClipboardAfterSeconds,
                      s.GeneratorLength, s.GeneratorSymbols, s.MinPinLength, s.UseChip, s.Theme, s.FontSize));
        Assert.Equal(["/mnt/usb", "/media/C:\\odd"], s.ExtraStickPlaces);
        Assert.Equal(("midnight", "right", "compact", "top", "owl", "still"), (s.Scheme, s.ListSide, s.Rows, s.Band, s.Unlock, s.Motion));
    }

    /// <summary>Left out of the template, these would still read as their defaults above - and nobody would learn they exist.</summary>
    [Fact]
    public void The_template_has_the_layout_every_scheme_and_every_drawing()
    {
        Assert.Contains("list_side = \"left\"", Settings.Template);
        Assert.Contains("rows = \"roomy\"", Settings.Template);
        Assert.Contains("band = \"bottom\"", Settings.Template);
        Assert.Contains("scheme = \"default\"", Settings.Template);
        Assert.All(Look.Schemes, s => Assert.Contains($"\"{s.Name}\"", Settings.Template));
        Assert.Contains("motion = \"system\"", Settings.Template);
        Assert.Contains("unlock = \"default\"", Settings.Template);
        Assert.All(UnlockDrawing.All, d => Assert.Contains($"\"{d.Name}\"", Settings.Template));
    }

    [Theory]
    [InlineData("scheme = \"ember\"", "ember")]
    [InlineData("scheme = \"#2FA37C\"   # my green", "#2FA37C")]
    [InlineData("scheme = \"light #c2456b\"", "light #c2456b")]
    public void A_scheme_is_a_name_or_a_colour(string line, string expected)
    {
        var s = Load($"[look]\n{line}\n");

        Assert.Empty(s.Problems);
        Assert.Equal(expected, s.Scheme);
    }

    /// <summary>The third is the likely slip: with no quotes the # starts a comment, and nothing is left of the colour.</summary>
    [Theory]
    [InlineData("scheme = \"plaid\"")]
    [InlineData("scheme = \"#2FA3\"")]
    [InlineData("scheme = #2FA37C")]
    public void A_scheme_it_does_not_know_keeps_the_default_and_says_what_there_is(string line)
    {
        var s = Load($"[look]\n{line}\n");

        Assert.Equal("default", s.Scheme);
        var said = Assert.Single(s.Problems);
        Assert.Contains("line 2: look.scheme should be one of \"default\", \"paper\"", said);
        Assert.All(Look.Schemes, scheme => Assert.Contains($"\"{scheme.Name}\"", said));
        Assert.Contains("in quotes: \"#2FA37C\"", said);
        Assert.EndsWith("Using \"default\".", said);
    }

    /// <summary>Bare on a command line, where nobody types the inner quotes.</summary>
    [Fact]
    public void A_colour_works_on_the_command_line_too()
        => Assert.Equal("light #C2456B", Load("", "look.scheme=light #C2456B").Scheme);

    [Fact]
    public void A_layout_it_does_not_know_keeps_the_default_and_says_so()
    {
        var s = Load("[look]\nlist_side = \"middle\"\nband = \"left\"\nrows = \"tiny\"\n");

        Assert.Equal(("left", "bottom", "roomy"), (s.ListSide, s.Band, s.Rows));
        Assert.Equal(3, s.Problems.Count);
        Assert.Contains(s.Problems, p => p.Contains("line 4") && p.Contains("look.rows") && p.Contains("\"roomy\", \"compact\""));
        Assert.Contains(s.Problems, p => p.Contains("line 2") && p.Contains("look.list_side") && p.Contains("\"left\", \"right\""));
        Assert.Contains(s.Problems, p => p.Contains("line 3") && p.Contains("look.band") && p.Contains("\"top\", \"bottom\""));
    }

    /// <summary>Open in a program that shares it with nobody. Every app reads the file before its first window.</summary>
    [Fact]
    public void A_file_that_cannot_be_read_is_reported_and_everything_is_the_default()
    {
        File.WriteAllText(_file, "[look]\nlist_side = \"right\"\n");
        using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var s = Settings.Load(_file, ["look.band=top"]);

            Assert.Equal(("left", "top"), (s.ListSide, s.Band));   // the --set still counts
            Assert.Contains(s.Problems, p => p.Contains("could not be read"));
        }
    }

    /// <summary>A setting can make things stricter or looser within its range, never past a safe floor.</summary>
    [Fact]
    public void A_value_outside_its_range_is_brought_back_inside_and_the_line_is_named()
    {
        var s = Load("[clipboard]\nclear_after_seconds = 0\n[pin]\nmin_length = 2\n");

        Assert.Equal(5, s.ClearClipboardAfterSeconds);
        Assert.Equal(4, s.MinPinLength);
        Assert.Contains(s.Problems, p => p.Contains("line 2") && p.Contains("clipboard.clear_after_seconds") && p.Contains("Using 5"));
    }

    [Fact]
    public void A_typo_is_pointed_out_and_ignored_and_the_rest_still_counts()
    {
        var s = Load("[lock]\naftr_minutes = 30\nafter_minutes = 10\n");

        Assert.Equal(10, s.LockAfterMinutes);
        Assert.Contains(s.Problems, p => p.Contains("\"lock.aftr_minutes\"") && p.Contains("typo"));
    }

    [Theory]
    [InlineData("[lock]\nafter_minutes = soon\n")]
    [InlineData("[lock]\nwhen_stick_removed = yes\n")]
    [InlineData("[look]\ntheme = \"blue\"\n")]
    [InlineData("[sticks]\nextra_places = \"/mnt/usb\"\n")]
    [InlineData("this is not a setting\n")]
    public void A_value_of_the_wrong_kind_keeps_the_default_and_says_so(string text)
    {
        var s = Load(text);

        Assert.Single(s.Problems);
        Assert.Equal(5, s.LockAfterMinutes);
        Assert.Equal("system", s.Theme);
    }

    [Fact]
    public void Comments_are_skipped_but_a_hash_inside_quotes_is_kept()
    {
        var s = Load("# my settings\n[sticks]   # where\nextra_places = [\"/mnt/usb#2\"]  # the second one\n");

        Assert.Empty(s.Problems);
        Assert.Equal(["/mnt/usb#2"], s.ExtraStickPlaces);
    }

    [Fact]
    public void A_set_on_the_command_line_beats_the_file()
    {
        var s = Load("[lock]\nafter_minutes = 30\n", "lock.after_minutes=2", "look.theme=\"dark\"", "nonsense");

        Assert.Equal(2, s.LockAfterMinutes);
        Assert.Equal("dark", s.Theme);
        Assert.Contains(s.Problems, p => p.StartsWith("--set nonsense"));
    }

    // ---- saving, for the Settings screen ----

    private string Saved(string text, params (string, object)[] changes)
    {
        File.WriteAllText(_file, text);
        Settings.Save(_file, changes);
        return File.ReadAllText(_file);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Saving_changes_what_it_was_told_to_and_leaves_the_rest_of_the_file_alone(string newLine)
    {
        var template = Settings.Template.ReplaceLineEndings(newLine) + newLine;

        var saved = Saved(template, ("look.scheme", "light #2FA37C"), ("look.font_size", 9), ("look.list_side", "right"));

        Assert.Equal(template.Replace("scheme = \"default\"            # the", "scheme = \"light #2FA37C\"      # the")
                             .Replace("font_size = 13 ", "font_size = 9  ")
                             .Replace("list_side = \"left\"  ", "list_side = \"right\" "), saved);
        Assert.Equal(template, File.ReadAllText(_file + ".bak"));
    }

    [Theory]
    [InlineData("", "[look]\nscheme = \"rose\"\nband = \"top\"\n")]
    [InlineData("[lock]\nafter_minutes = 9", "[lock]\nafter_minutes = 9\n\n[look]\nscheme = \"rose\"\nband = \"top\"\n")]
    [InlineData("[look]  # mine\n# scheme = \"sand\"\n\n[lock]\n", "[look]  # mine\nscheme = \"rose\"\nband = \"top\"\n# scheme = \"sand\"\n\n[lock]\n")]
    [InlineData("look.scheme='sand' # warm\n[look]\nband=\"bottom\"\n", "look.scheme = \"rose\" # warm\n[look]\nband = \"top\"\n")]
    public void A_setting_that_is_not_in_the_file_yet_gets_a_line(string text, string expected)
        => Assert.Equal(expected, Saved(text, ("look.scheme", "rose"), ("look.band", "top")).ReplaceLineEndings("\n"));

    /// <summary>People write all sorts of things. What is saved must be what is read back, and no other setting may move.</summary>
    [Fact]
    public void Whatever_the_file_looks_like_only_the_saved_setting_changes()
    {
        string[] lines =
        [
            "[look]", "  [ look ]   # colours", "[look", "[[look]]", "[lock]", "[sticks]", "[]", "", "# scheme = \"sand\"", "it's a \"note",
            "scheme = \"ember\"   # warm", "scheme='mono'", "\tscheme   =   \"sand", "scheme = #2FA37C", "scheme = \"#2FA37C\"#green", "scheme", "= 3",
            "look.scheme = \"rose\"", "\"scheme\" = \"rose\"", "list_side = \"right\"", "font_size = 99", "band = \"top\" # = up", "after_minutes = 9",
            "extra_places = [\"a#b\", 'look.scheme = 1']",
        ];
        var random = new Random(1);
        for (int round = 0; round < 150; round++)
        {
            var text = string.Join(random.Next(2) == 0 ? "\n" : "\r\n", random.GetItems(lines, random.Next(12)));
            var before = Load(text);

            var after = Load(Saved(text, ("look.scheme", "ocean"), ("look.font_size", 17)));

            Assert.True(("ocean", 17) == (after.Scheme, after.FontSize), text);
            string Rest(Settings s) => string.Join("\n", All(s).Split('\n').Where(l => !l.StartsWith("Scheme") && !l.StartsWith("FontSize")));
            Assert.True(Rest(before) == Rest(after), text);
        }
    }

    /// <summary>Not every program writes UTF-8. And 0x85, which some take for the end of a line, is in the middle of an Å, a х and a م.</summary>
    [Fact]
    public void Notes_come_out_as_they_went_in_whatever_the_file_was_written_with()
    {
        foreach (var encoding in new Encoding[] { new UTF8Encoding(false), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.Latin1 })
        {
            byte[] With(string scheme) => [.. encoding.Preamble, .. encoding.GetBytes($"# Größe, Åse, хлеб, اسم \u0085\n[look]\nscheme = \"{scheme}\"\n\n\n")];
            File.WriteAllBytes(_file, With("paper"));

            Settings.Save(_file, ("look.scheme", "rose"));

            Assert.Equal(With("rose"), File.ReadAllBytes(_file));
        }
    }

    [Fact]
    public void A_read_only_file_is_left_alone()
    {
        File.WriteAllText(_file, "# mine");
        File.SetAttributes(_file, FileAttributes.ReadOnly);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => Settings.Save(_file, ("look.scheme", "rose")));
            Assert.Equal("# mine", File.ReadAllText(_file));
        }
        finally { File.SetAttributes(_file, FileAttributes.Normal); }
    }

    [Fact]
    public void On_Linux_a_link_to_the_file_stays_a_link()
    {
        if (OperatingSystem.IsWindows()) return;   // there it takes an administrator to make one
        var link = _file + ".link";
        File.WriteAllText(_file, "");
        File.CreateSymbolicLink(link, _file);
        try
        {
            Settings.Save(link, ("look.scheme", "rose"));

            Assert.Equal(_file, new FileInfo(link).LinkTarget);
            Assert.Equal("rose", Settings.Load(_file).Scheme);
        }
        finally { File.Delete(link); }
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(64, false)]
    public void The_generator_follows_its_settings(int length, bool symbols)
    {
        var made = PasswordGenerator.Make(length, symbols);

        Assert.Equal(length, made.Length);
        Assert.Equal(symbols, made.Any(c => PasswordGenerator.Symbols.Contains(c)));   // with symbols on, there is always one
    }
}
