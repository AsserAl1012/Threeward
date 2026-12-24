using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using PassVault.Core.Config;
using PassVault.Core.Licensing;

namespace PassVault.Tests;

public class LicenceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pv-lic-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly ECDsa _signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly string _publicKey;

    public LicenceTests()
    {
        Directory.CreateDirectory(_folder);
        _publicKey = Convert.ToBase64String(_signer.ExportSubjectPublicKeyInfo());
    }

    public void Dispose()
    {
        _signer.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private string Issue(string name, ECDsa? signer = null)
    {
        var licence = new Licence(name, "F5WA-2S56-BFET", new DateOnly(2026, 9, 20), "owner");
        var signature = (signer ?? _signer).SignData(
            Encoding.UTF8.GetBytes(licence.Canonical()), HashAlgorithmName.SHA256);

        return LicenceKey.Write(licence, signature);
    }

    [Fact]
    public void A_licence_we_signed_checks_out()
    {
        var licence = LicenceKey.Verify(Issue("Asser Moemen"), _publicKey);

        Assert.NotNull(licence);
        Assert.Equal("Asser Moemen", licence.Name);
        Assert.Equal("F5WA-2S56-BFET", licence.Id);
        Assert.Equal("owner", licence.Edition);
    }

    [Theory]
    [InlineData("th-TH")]   // Thai Buddhist calendar
    [InlineData("fa-IR")]   // Persian calendar
    [InlineData("ar-SA")]   // Hijri calendar
    public void A_licence_checks_out_whatever_language_the_pc_is_in(string culture)
    {
        var block = Issue("Asser Moemen");
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
            Assert.NotNull(LicenceKey.Verify(block, _publicKey));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Changing_the_name_breaks_it()
    {
        // The name is signed, so a licence cannot be passed off as somebody else's.
        var tampered = Issue("Asser Moemen").Replace("Asser Moemen", "Someone Else");

        Assert.Null(LicenceKey.Verify(tampered, _publicKey));
    }

    [Fact]
    public void Changing_any_field_breaks_it()
    {
        foreach (var (from, to) in new[]
                 {
                     ("id: F5WA-2S56-BFET", "id: AAAA-BBBB-CCCC"),
                     ("issued: 2026-09-20", "issued: 2020-01-01"),
                     ("edition: owner", "edition: enterprise"),
                 })
        {
            Assert.Null(LicenceKey.Verify(Issue("Asser Moemen").Replace(from, to), _publicKey));
        }
    }

    [Fact]
    public void Somebody_elses_signing_key_does_not_work()
    {
        using var impostor = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Null(LicenceKey.Verify(Issue("Asser Moemen", impostor), _publicKey));
    }

    /// <summary>The key at home and the shop's own: either may sign, nobody else may, and a damaged line does not spoil the rest.</summary>
    [Fact]
    public void Any_key_on_the_list_may_sign_and_no_other()
    {
        using var shop = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var impostor = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string[] keys = [_publicKey, "a damaged line", Convert.ToBase64String(shop.ExportSubjectPublicKeyInfo())];

        Assert.NotNull(LicenceKey.Verify(Issue("Signed at home"), keys));
        Assert.NotNull(LicenceKey.Verify(Issue("Signed by the shop", shop), keys));
        Assert.Null(LicenceKey.Verify(Issue("Signed by a stranger", impostor), keys));
    }

    /// <summary>A key with a letter lost on its way in signs nothing and says nothing - so it is noticed here, not by a buyer.</summary>
    [Fact]
    public void Every_key_built_in_is_a_whole_key()
    {
        Assert.NotEmpty(LicenceKey.PublicKeys);
        Assert.All(LicenceKey.PublicKeys, key =>
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            Assert.Equal(256, ecdsa.KeySize);
        });
    }

    /// <summary>The play-test key counts in a Debug build, and does nothing at all in a Release one - which is what GitHub tests.</summary>
    [Fact]
    public void Only_a_Debug_build_trusts_the_play_test_key()
    {
        Assert.Null(LicenceKey.Verify(Issue("Play Tester")));
        Environment.SetEnvironmentVariable("PASSVAULT_LICENCE_KEY", _publicKey);
        try
        {
#if DEBUG
            Assert.NotNull(LicenceKey.Verify(Issue("Play Tester")));
#else
            Assert.Null(LicenceKey.Verify(Issue("Play Tester")));
#endif
        }
        finally
        {
            Environment.SetEnvironmentVariable("PASSVAULT_LICENCE_KEY", null);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello")]
    [InlineData("-----BEGIN PASSVAULT LICENCE-----\nname: x\n-----END PASSVAULT LICENCE-----")]
    [InlineData("-----BEGIN PASSVAULT LICENCE-----\nname: x\nid: y\nissued: nonsense\nedition: owner\nsig: AAAA\n-----END PASSVAULT LICENCE-----")]
    [InlineData("name: x\nid: y\nissued: 2026-09-20\nedition: owner\nsig: not-base64!!")]
    public void Rubbish_is_refused_without_throwing(string text)
    {
        // A mistyped licence is an everyday thing, not a crash.
        Assert.Null(LicenceKey.Verify(text, _publicKey));
    }

    [Fact]
    public void Null_is_refused()
    {
        Assert.Null(LicenceKey.Verify(null, _publicKey));
    }

    [Fact]
    public void Extra_whitespace_and_stray_lines_are_forgiven()
    {
        // People paste out of emails. It should still work.
        var messy = "\n\n  " + Issue("Asser Moemen").Replace("\n", "\r\n  ") + "  \n\n";

        Assert.NotNull(LicenceKey.Verify(messy, _publicKey));

        var plain = Issue("Asser Moemen").ReplaceLineEndings("\n");
        var quoted = "> " + plain.Replace("\n", "\n> ");
        Assert.NotNull(LicenceKey.Verify(quoted, _publicKey));
        Assert.NotNull(LicenceKey.Verify(quoted.Replace("sig: ", "sig:\n> "), _publicKey));
        Assert.NotNull(LicenceKey.Verify(plain + "\n\nName: Asser\nID: 1234\n", _publicKey));
        Assert.NotNull(LicenceKey.Verify(plain + "\n" + LicenceKey.Begin + "\nname: half", _publicKey));
    }

    // ---- where it lives on disk ----

    [Fact]
    public void No_file_means_the_free_version()
    {
        Assert.Null(LicenceStore.Load(_folder, _publicKey));
    }

    [Fact]
    public void A_saved_licence_is_there_next_time()
    {
        var saved = LicenceStore.Save(_folder, Issue("Asser Moemen"), _publicKey);

        Assert.NotNull(saved);
        Assert.Equal("Asser Moemen", LicenceStore.Load(_folder, _publicKey)?.Name);
    }

    [Fact]
    public void A_bad_licence_is_never_written_to_disk()
    {
        Assert.Null(LicenceStore.Save(_folder, "not a licence", _publicKey));
        Assert.False(File.Exists(LicenceStore.PathIn(_folder)));
    }

    [Fact]
    public void Removing_it_goes_back_to_the_free_version()
    {
        LicenceStore.Save(_folder, Issue("Asser Moemen"), _publicKey);
        LicenceStore.Remove(_folder);

        Assert.Null(LicenceStore.Load(_folder, _publicKey));
    }

    /// <summary>Both window apps ask before their first window: a throw here would close them right there.</summary>
    [Fact]
    public void A_licence_that_may_not_be_read_means_the_free_version()
    {
        LicenceStore.Save(_folder, Issue("Asser Moemen"), _publicKey);
        var file = new FileInfo(LicenceStore.PathIn(_folder));
        if (OperatingSystem.IsWindows())
        {
            var rules = file.GetAccessControl();
            rules.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny));
            file.SetAccessControl(rules);
        }
        else if (Environment.IsPrivilegedProcess) return;   // root may read everything
        else file.UnixFileMode = UnixFileMode.None;

        Assert.Throws<UnauthorizedAccessException>(() => File.ReadAllText(file.FullName));
        Assert.Null(LicenceStore.Load(_folder, _publicKey));
    }

    [Fact]
    public void The_check_never_reaches_the_network()
    {
        // There is nothing to assert against a socket here, so this is a guard on the shape
        // of the code instead: verifying takes a string and a key and nothing else. If anyone
        // ever adds an online check, this test's name is the reminder that it was deliberate.
        var licence = LicenceKey.Verify(Issue("Asser Moemen"), _publicKey);

        Assert.NotNull(licence);
        Assert.Equal(new DateOnly(2026, 9, 20), licence.Issued);
    }

    // ---- what it opens: the colours ----

    /// <summary>What a window app does as it starts: the colours it may use, and what it says if they are not the ones asked for.</summary>
    private (Look? Look, Settings Settings) Start(string scheme)
    {
        var settings = Settings.Load(Path.Combine(_folder, "no-config.toml"), [$"look.scheme={scheme}"]);
        return (settings.Colours(_folder, _publicKey), settings);
    }

    [Fact]
    public void The_default_and_the_free_schemes_are_for_everybody()
    {
        Assert.Equal(["paper", "contrast"], Look.Schemes.Where(s => s.Free).Select(s => s.Name));
        foreach (var scheme in new[] { "default", "paper", "contrast" })
        {
            var (look, settings) = Start(scheme);
            Assert.Equal(Look.For(scheme), look);
            Assert.Empty(settings.Problems);
            Assert.False(settings.LookWaits);
        }
    }

    public static TheoryData<string> Extras => [.. Look.Schemes.Where(s => !s.Free).Select(s => s.Name), "#2FA37C", "#2fa37c", "light #2FA37C"];

    /// <summary>Never a block and never a nag: the normal colours, and one sentence that says what is free and where a licence goes.</summary>
    [Theory]
    [MemberData(nameof(Extras))]
    public void The_other_schemes_and_your_own_colour_come_with_a_licence(string scheme)
    {
        var (look, settings) = Start(scheme);
        Assert.Null(look);
        Assert.True(settings.LookWaits);
        var said = Assert.Single(settings.Problems);
        Assert.Contains($"look.scheme = \"{scheme}\" comes with a licence", said);
        Assert.All(Look.Schemes.Where(s => s.Free), s => Assert.Contains($"\"{s.Name}\"", said));
        Assert.Contains("\"Free version\" button", said);

        LicenceStore.Save(_folder, Issue("Asser Moemen"), _publicKey);
        (look, settings) = Start(scheme);
        Assert.Equal(Look.For(scheme), look);
        Assert.NotNull(look);
        Assert.Empty(settings.Problems);
        Assert.False(settings.LookWaits);
    }

    /// <summary>The same for a drawing: what you always saw, one sentence, and with a licence the drawing in the colours of the window.</summary>
    [Fact]
    public void Every_drawing_comes_with_a_licence_and_the_normal_one_never_asks()
    {
        Settings Start(string drawing) => Settings.Load(Path.Combine(_folder, "no-config.toml"), [$"look.unlock={drawing}"]);
        var settings = Start("default");
        Assert.Null(settings.Drawing(null, _folder, _publicKey));
        Assert.Empty(settings.Problems);
        Assert.False(settings.LookWaits);

        settings = Start("cat");
        Assert.Null(settings.Drawing(null, _folder, _publicKey));
        Assert.True(settings.LookWaits);
        var said = Assert.Single(settings.Problems);
        Assert.StartsWith("look.unlock = \"cat\" comes with a licence", said);
        Assert.Contains("\"Free version\" button", said);

        // Colours that wait as well: two sentences, and only the first says where the button is.
        settings = Settings.Load(Path.Combine(_folder, "no-config.toml"), ["look.scheme=ocean", "look.unlock=cat"]);
        settings.Drawing(settings.Colours(_folder, _publicKey), _folder, _publicKey);
        Assert.Equal(2, settings.Problems.Count);
        Assert.Contains("\"Free version\" button", settings.Problems[0]);
        Assert.EndsWith("so unlocking looks as it always did for now.", settings.Problems[1]);

        LicenceStore.Save(_folder, Issue("Asser Moemen"), _publicKey);
        foreach (var (name, _) in UnlockDrawing.All)
        {
            settings = Start(name);
            Assert.Equal(new UnlockDrawing(name, Look.For("ocean")).Json, settings.Drawing(Look.For("ocean"), _folder, _publicKey)!.Json);
            Assert.Empty(settings.Problems);
        }
    }

    /// <summary>Names are written in small letters. Another way is a typo, said as one - and nobody is told to buy what paper gives them.</summary>
    [Theory]
    [InlineData("Paper")]
    [InlineData("Midnight")]
    [InlineData("DEFAULT")]
    public void A_name_in_capitals_is_a_typo_and_not_a_matter_for_a_licence(string scheme)
    {
        var (look, settings) = Start(scheme);
        Assert.Null(look);
        Assert.False(settings.LookWaits);
        Assert.Contains("should be one of", Assert.Single(settings.Problems));
    }

    /// <summary>The licence screens promise a number of schemes, and of drawings. So do LICENCE.md, MANUAL.md and the website.</summary>
    [Fact]
    public void What_buying_adds_has_the_schemes_and_the_drawings_counted_right()
    {
        Assert.Contains("eight more colour schemes", LicenceText.Adds);
        Assert.Equal(8, Look.Schemes.Count(s => !s.Free));
        Assert.Contains("eight unlock drawings", LicenceText.Adds);
        Assert.Equal(8, UnlockDrawing.All.Length);
    }

#if DEBUG
    // ---- the terminal app ----

    /// <summary>
    /// "threeward licence ...", run as a program with this test's folder as its PC. Only a Debug build can be
    /// sent there: a Release one would use the real folder of whoever runs the tests.
    /// </summary>
    private (int Exit, string Said) Cli(string? pasted, params string[] args)
    {
        var cli = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PassVault.Cli", "bin", "Debug", "net10.0", "threeward.dll"));
        var start = new ProcessStartInfo("dotnet", [cli, "licence", .. args]) { RedirectStandardInput = true, RedirectStandardOutput = true };
        start.Environment["PASSVAULT_MACHINE"] = _folder;
        start.Environment["PASSVAULT_CONFIG"] = Path.Combine(_folder, "no-config.toml");
        start.Environment["PASSVAULT_LICENCE_KEY"] = _publicKey;
        using var p = Process.Start(start)!;
        p.StandardInput.Write(pasted);
        p.StandardInput.Flush();   // and left open: the END line has to be enough
        if (!p.WaitForExit(60_000)) p.Kill();
        return (p.ExitCode, p.StandardOutput.ReadToEnd());
    }

    [Fact]
    public void The_terminal_app_shows_a_licence_adds_one_and_takes_it_away()
    {
        var (exit, said) = Cli(null);
        Assert.Equal(0, exit);
        Assert.StartsWith("Free version", said);

        var file = Path.Combine(_folder, "from the shop.txt");
        File.WriteAllText(file, Issue("Somebody Else").Replace("Else", "Other"));
        Assert.Equal(1, Cli(null, "add", file).Exit);
        Assert.False(File.Exists(LicenceStore.PathIn(_folder)));

        File.WriteAllText(file, Issue("Asser Moemen"));
        Assert.Equal(0, Cli(null, "add", file).Exit);
        (exit, said) = Cli(null);
        Assert.Equal(0, exit);
        Assert.Contains("Owned by Asser Moemen", said);
        Assert.Contains("F5WA-2S56-BFET", said);

        Assert.Equal(0, Cli(null, "remove").Exit);
        Assert.False(File.Exists(LicenceStore.PathIn(_folder)));

        Assert.Equal(0, Cli($"Dear buyer,\n{Issue("Pasted In")}\nBest wishes\n", "add").Exit);
        Assert.Equal("Pasted In", LicenceStore.Load(_folder, _publicKey)?.Name);

        File.WriteAllText(LicenceStore.PathIn(_folder), "not a licence");
        Assert.Equal(1, Cli(null).Exit);
    }
#endif
}
