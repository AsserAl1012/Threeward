using System.Globalization;
using System.Text;
using PassVault.Core.Licensing;

namespace PassVault.Core.Config;

/// <summary>
/// Everything a user can set, from one plain text file - config.toml - plus --set overrides on
/// the command line. Every setting has a default and a safe range. A value outside the range is
/// brought back inside it, a typo is pointed out, and neither ever stops PassVault starting:
/// each is listed in <see cref="Problems"/> for the front end to show.
///
/// The file is read as simple TOML: [sections], key = value, "text", numbers, true/false and
/// ["lists", "of text"]. That is all these settings need, and it keeps third-party code away
/// from them.
/// </summary>
public sealed class Settings
{
    /// <summary>Lock after this many minutes without use.</summary>
    public int LockAfterMinutes { get; private set; } = 5;
    public bool LockWhenStickRemoved { get; private set; } = true;
    public bool LockWhenScreenLocks { get; private set; } = true;

    /// <summary>What PassVault copies is wiped from the clipboard after this long.</summary>
    public int ClearClipboardAfterSeconds { get; private set; } = 20;

    public int GeneratorLength { get; private set; } = 20;
    public bool GeneratorSymbols { get; private set; } = true;

    /// <summary>The shortest PIN set-up accepts. It can only make PINs longer than the 4 PassVault always allows.</summary>
    public int MinPinLength { get; private set; } = 4;

    /// <summary>Folders to treat as a stick as well as the ones the desktop mounts.</summary>
    public List<string> ExtraStickPlaces { get; private set; } = [];

    /// <summary>False only when the user turned the chip off: then the secret is kept in a file only they can read. Weaker.</summary>
    public bool UseChip { get; private set; } = true;

    /// <summary>The colours of the window apps: "default" for each app's own, the name of a scheme, or a colour to make one from - see Look.For.</summary>
    public string Scheme { get; private set; } = "default";

    /// <summary>Linux window app, with the default scheme: "system" follows the desktop. Any other scheme is dark or light itself.</summary>
    public string Theme { get; private set; } = "system";
    public int FontSize { get; private set; } = 13;

    /// <summary>Linux window app: "auto" is Wayland, unless a screen reader is on - it can read only X11 windows.</summary>
    public string Backend { get; private set; } = "auto";

    /// <summary>Which side of the vault window the list of credentials is on: "left" or "right".</summary>
    public string ListSide { get; private set; } = "left";

    /// <summary>The rows of that list: "roomy" or "compact".</summary>
    public string Rows { get; private set; } = "roomy";

    /// <summary>Windows: the state band above the list ("top") or below it ("bottom"). In the Linux app it is always at the top.</summary>
    public string Band { get; private set; } = "bottom";

    /// <summary>The window apps, while your PIN is checked: "default" is what each app always had, or the name of a drawing - see UnlockDrawing.All.</summary>
    public string Unlock { get; private set; } = "default";

    /// <summary>The window apps: with "system" things move, unless your desktop asks programs to keep still. With "still" nothing does.</summary>
    public string Motion { get; private set; } = "system";

    /// <summary>Linux: other programs of yours cannot read PassVault's memory, and it leaves no crash dump.</summary>
    public bool HideMemory { get; private set; } = true;

    /// <summary>Linux: PassVault cannot open a network connection - it never needs one.</summary>
    public bool BlockNetwork { get; private set; } = true;

    /// <summary>Everything that was wrong in the file or the overrides, and what was done about it.</summary>
    public List<string> Problems { get; } = [];

    /// <summary>~/.config/passvault/config.toml on Linux ($XDG_CONFIG_HOME); next to this PC's set-up on Windows.</summary>
    public static string DefaultPath =>
        Environment.GetEnvironmentVariable("PASSVAULT_CONFIG") is { Length: > 0 } chosen ? chosen
        : OperatingSystem.IsWindows() ? Path.Combine(Machine.MachineStore.DefaultFolder, "config.toml")
        : Path.Combine(Machine.MachineStore.Known(Environment.SpecialFolder.ApplicationData), "threeward", "config.toml");

    /// <summary>Read the file if there is one, then apply overrides like "lock.after_minutes=10".</summary>
    public static Settings Load(string? path = null, IEnumerable<string>? overrides = null)
    {
        var settings = new Settings();
        var values = new Dictionary<string, (string Raw, string Where)>();
        path ??= DefaultPath;

        // A file that cannot be read is one more problem to report, never a reason not to start:
        // every app reads it before its first window, and a throw here would close it right there.
        try
        {
            if (File.Exists(path)) Parse(File.ReadAllLines(path), Path.GetFileName(path), values, settings.Problems);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            settings.Problems.Add($"{Path.GetFileName(path)} could not be read - {ex.Message} Every setting in it is at its default.");
        }

        foreach (var o in overrides ?? [])
        {
            int eq = o.IndexOf('=');
            if (eq < 1) settings.Problems.Add($"--set {o}: write it as key=value, for example lock.after_minutes=10");
            else values[o[..eq].Trim()] = (o[(eq + 1)..].Trim(), $"--set {o}");
        }

        settings.Apply(values);
        return settings;
    }

    private void Apply(Dictionary<string, (string Raw, string Where)> values)
    {
        LockAfterMinutes = Number(values, "lock.after_minutes", LockAfterMinutes, 1, 240);
        LockWhenStickRemoved = YesNo(values, "lock.when_stick_removed", LockWhenStickRemoved);
        LockWhenScreenLocks = YesNo(values, "lock.when_screen_locks", LockWhenScreenLocks);
        ClearClipboardAfterSeconds = Number(values, "clipboard.clear_after_seconds", ClearClipboardAfterSeconds, 5, 300);
        GeneratorLength = Number(values, "generator.length", GeneratorLength, 12, 128);
        GeneratorSymbols = YesNo(values, "generator.symbols", GeneratorSymbols);
        MinPinLength = Number(values, "pin.min_length", MinPinLength, Crypto.KeyWrap.MinPinLength, Crypto.KeyWrap.MaxPinLength);
        ExtraStickPlaces = Texts(values, "sticks.extra_places") ?? ExtraStickPlaces;
        UseChip = Choice(values, "chip.use", "auto", ["auto", "off"]) == "auto";
        Scheme = Choice(values, "look.scheme", Scheme, ["default", .. Look.Schemes.Select(s => s.Name)], orColour: true);
        Theme = Choice(values, "look.theme", Theme, ["system", "dark", "light"]);
        FontSize = Number(values, "look.font_size", FontSize, 9, 32);
        Backend = Choice(values, "look.backend", Backend, ["auto", "wayland", "x11"]);
        ListSide = Choice(values, "look.list_side", ListSide, ["left", "right"]);
        Rows = Choice(values, "look.rows", Rows, ["roomy", "compact"]);
        Band = Choice(values, "look.band", Band, ["top", "bottom"]);
        Unlock = Choice(values, "look.unlock", Unlock, ["default", .. UnlockDrawing.All.Select(d => d.Name)]);
        Motion = Choice(values, "look.motion", Motion, ["system", "still"]);
        HideMemory = YesNo(values, "linux.hide_memory", HideMemory);
        BlockNetwork = YesNo(values, "linux.block_network", BlockNetwork);

        foreach (var (key, (_, where)) in values)
            Problems.Add($"{where}: Threeward has no setting called \"{key}\" - a typo? It was ignored.");
    }

    /// <summary>
    /// The colours both window apps start with; null means each app's own. The default and the free schemes are
    /// for everybody. The other schemes, and one made from a colour you like, come with a licence. Without one
    /// the app keeps its normal colours and says so once, beside whatever else is wrong in the file.
    /// </summary>
    /// <param name="folder">This PC's folder, where the licence is.</param>
    /// <param name="keys">For the tests: see LicenceKey.Verify.</param>
    public Look? Colours(string folder, params string[] keys)
        => Look.IsFree(Scheme) || Licensed(folder, keys, $"look.scheme = \"{Scheme}\"", "these are the normal colours for now - \"paper\" and \"contrast\" are free")
            ? Look.For(Scheme) : null;

    /// <summary>The drawing that plays while the PIN is checked. Null means what each app always had: all drawings come with a licence.</summary>
    /// <param name="look">The colours the app really uses: what Colours gave it.</param>
    public UnlockDrawing? Drawing(Look? look, string folder, params string[] keys)
        => Unlock != "default" && Licensed(folder, keys, $"look.unlock = \"{Unlock}\"", "unlocking looks as it always did for now")
            ? new(Unlock, look) : null;

    /// <summary>What of these comes with the licence, by the names on the settings screens. Empty when all of it is free.</summary>
    public static string NeedsLicence(string scheme, string unlock) => string.Join(" and ", new[]
    {
        Look.IsFree(scheme) ? null : Look.Schemes.Any(s => s.Name == scheme) ? $"\"{scheme}\"" : "your own colour",
        UnlockDrawing.All.Where(d => d.Name == unlock).Select(d => $"\"{d.Title}\"").FirstOrDefault(),
    }.OfType<string>());

    private bool Licensed(string folder, string[] keys, string asked, string instead)
    {
        if (LicenceStore.Load(folder, keys) is not null) return true;
        var how = LookWaits ? "" : ", and you can add a licence with the \"Free version\" button once your vault is open";   // said once is enough
        Problems.Add($"{asked} comes with a licence, so {instead}{how}.");
        LookWaits = true;
        return false;
    }

    /// <summary>Something asked for in [look] needed a licence, and there was none yet.</summary>
    public bool LookWaits { get; private set; }

    // ---- reading one value: each takes its key out of the dictionary, so what is left over is unknown ----

    private int Number(Dictionary<string, (string Raw, string Where)> values, string key, int fallback, int min, int max)
    {
        if (!values.Remove(key, out var v)) return fallback;
        if (!int.TryParse(v.Raw.Replace("_", ""), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
        {
            Problems.Add($"{v.Where}: {key} should be a whole number from {min} to {max}. Using {fallback}.");
            return fallback;
        }
        if (n >= min && n <= max) return n;

        int kept = Math.Clamp(n, min, max);
        Problems.Add($"{v.Where}: {key} = {n} is outside {min} to {max}. Using {kept}.");
        return kept;
    }

    private bool YesNo(Dictionary<string, (string Raw, string Where)> values, string key, bool fallback)
    {
        if (!values.Remove(key, out var v)) return fallback;
        if (v.Raw is "true" or "false") return v.Raw == "true";
        Problems.Add($"{v.Where}: {key} should be true or false. Using {(fallback ? "true" : "false")}.");
        return fallback;
    }

    /// <param name="orColour">A colour of your own counts too - as Look.For reads it.</param>
    private string Choice(Dictionary<string, (string Raw, string Where)> values, string key, string fallback, string[] allowed, bool orColour = false)
    {
        if (!values.Remove(key, out var v)) return fallback;
        // Quoted as TOML has it, or bare: on a command line nobody types --set look.theme='"dark"'.
        if ((Text(v.Raw) ?? v.Raw.Trim()) is var s && (allowed.Contains(s) || (orColour && Look.For(s) is not null))) return s;
        // The quotes matter in the file: without them a # starts a comment, and the colour is gone.
        var colour = orColour ? ", or a colour of your own, in quotes: \"#2FA37C\" or \"light #2FA37C\"" : "";
        Problems.Add($"{v.Where}: {key} should be one of {string.Join(", ", allowed.Select(a => $"\"{a}\""))}{colour}. Using \"{fallback}\".");
        return fallback;
    }

    private List<string>? Texts(Dictionary<string, (string Raw, string Where)> values, string key)
    {
        if (!values.Remove(key, out var v)) return null;
        var raw = v.Raw.Trim();
        if (raw.StartsWith('[') && raw.EndsWith(']'))
        {
            var items = SplitList(raw[1..^1]).Select(Text).ToList();
            if (items.All(i => i is not null)) return items!;
        }
        Problems.Add($"{v.Where}: {key} should be a list of text, for example [\"/mnt/usb\"] - for a path with \\ in it, "
                     + "use single quotes: ['D:\\Sticks']. It was ignored.");
        return null;
    }

    // ---- the file ----

    private static void Parse(string[] lines, string file, Dictionary<string, (string, string)> values, List<string> problems)
    {
        var section = "";
        for (int i = 0; i < lines.Length; i++)
        {
            var line = WithoutComment(lines[i]).Trim();
            var where = $"{file} line {i + 1}";
            if (line.Length == 0) continue;

            if (SectionIn(line) is { } name)
            {
                section = name;
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq < 1)
            {
                problems.Add($"{where}: Threeward reads lines like  key = value  and  [section]. This one was ignored.");
                continue;
            }

            var full = FullKey(section, line[..eq]);
            if (values.TryGetValue(full, out var earlier))
                problems.Add($"{where}: {full} is set twice - this line wins over {earlier.Item2}.");
            values[full] = (line[(eq + 1)..].Trim(), where);
        }
    }

    /// <summary>
    /// Change settings in the file and leave everything else in it alone, comments too. One that is not in
    /// there yet goes right under its [section], and a section that is not there goes at the end.
    /// </summary>
    /// <param name="changes">The key as --set has it, and its new value: a text or a whole number.</param>
    public static void Save(string path, params (string Key, object Value)[] changes)
    {
        bool exists = File.Exists(path);
        // Linux people keep such files as links into a folder of their own. The link stays a link.
        if (exists) path = File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? path;
        // The new file takes the place of the old one, and that works for a read-only one too.
        if (exists && new FileInfo(path).IsReadOnly) throw new UnauthorizedAccessException("It is read-only.");

        // Byte for byte, unless the file starts with a mark that says how it is written: so every note comes out as it went in.
        using var reader = new StreamReader(new MemoryStream(exists ? File.ReadAllBytes(path) : []), Encoding.Latin1);
        var text = reader.ReadToEnd();
        var lines = new List<string>();
        for (var rest = new StringReader(text); rest.ReadLine() is { } each;) lines.Add(each);

        foreach (var (key, value) in Enumerable.Reverse(changes))   // each goes above the one before it
        {
            var raw = value is string ? $"\"{value}\"" : $"{value}";
            var home = key[..key.IndexOf('.')];
            var section = "";
            int homeLine = -1;
            bool found = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = WithoutComment(lines[i]);
                if (SectionIn(line.Trim()) is { } name)
                {
                    section = name;
                    if (section == home) homeLine = i;
                }
                else if (line.IndexOf('=') is > 0 and var eq && FullKey(section, line[..eq]) == key)
                {
                    found = true;
                    var changed = $"{line[..eq].TrimEnd()} = {raw}";
                    // The comment behind it stays where it was, if the new value leaves room for that.
                    lines[i] = line.Length == lines[i].Length ? changed : $"{changed} ".PadRight(line.Length) + lines[i][line.Length..];
                }
            }
            if (found) continue;

            if (homeLine < 0)
            {
                if (lines.Count > 0) lines.Add("");
                homeLine = lines.Count;
                lines.Add($"[{home}]");
            }
            lines.Insert(homeLine + 1, $"{key[(home.Length + 1)..]} = {raw}");
        }

        var newLine = text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : Environment.NewLine;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        Usb.VaultStorage.WriteFileSafely(path, [.. reader.CurrentEncoding.Preamble, .. reader.CurrentEncoding.GetBytes(string.Join(newLine, lines) + newLine)]);
    }

    /// <summary>The name in a line like [name], or null.</summary>
    private static string? SectionIn(string line)
        => line.StartsWith('[') && line.EndsWith(']') && !line.StartsWith("[[") ? line[1..^1].Trim() : null;

    private static string FullKey(string section, string key) => section.Length == 0 ? key.Trim() : $"{section}.{key.Trim()}";

    /// <summary>
    /// "text" with \" \\ \n \t, or 'text' taken exactly as written. Null when it is neither - including
    /// "D:\Sticks", where \S is no escape: read as written it became "D:Sticks" and was never found.
    /// </summary>
    private static string? Text(string raw)
    {
        raw = raw.Trim();
        if (raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\'') return raw[1..^1];
        if (raw.Length < 2 || raw[0] != '"' || raw[^1] != '"') return null;

        var s = new StringBuilder();
        for (int i = 1; i < raw.Length - 1; i++)
        {
            if (raw[i] != '\\' || i + 1 >= raw.Length - 1) { s.Append(raw[i]); continue; }
            var c = raw[++i] switch { 'n' => '\n', 't' => '\t', '\\' => '\\', '"' => '"', _ => '\0' };
            if (c == '\0') return null;
            s.Append(c);
        }
        return s.ToString();
    }

    /// <summary>A # starts a comment, unless it is inside quotes.</summary>
    private static string WithoutComment(string line)
    {
        char? quote = null;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quote is null && c == '#') return line[..i];
            if (quote is null && c is '"' or '\'') quote = c;
            else if (c == quote && (c == '\'' || line[i - 1] != '\\')) quote = null;
        }
        return line;
    }

    /// <summary>Split a list's inside on the commas that are not inside quotes.</summary>
    private static IEnumerable<string> SplitList(string inside)
    {
        var item = new StringBuilder();
        char? quote = null;
        bool escaped = false;
        foreach (char c in inside)
        {
            if (quote is null && c == ',') { if (item.ToString().Trim().Length > 0) yield return item.ToString(); item.Clear(); continue; }
            if (escaped) escaped = false;   // \" inside "..." does not end it
            else if (quote == '"' && c == '\\') escaped = true;
            else if (quote is null && c is '"' or '\'') quote = c;
            else if (c == quote) quote = null;
            item.Append(c);
        }
        if (item.ToString().Trim().Length > 0) yield return item.ToString();
    }

    /// <summary>What "passvault config init" writes: every setting, at its default, explained.</summary>
    public const string Template = """
        # Threeward settings. Every line here is the default - change what you like, delete
        # what you do not. A wrong value is put back to the nearest safe one and Threeward says so.
        # Any setting can also be given once on the command line:  --set lock.after_minutes=10

        [lock]
        after_minutes = 5             # lock after this long without use: 1 to 240
        when_stick_removed = true     # lock the moment the stick is pulled out
        when_screen_locks = true      # lock when your desktop locks the screen

        [clipboard]
        clear_after_seconds = 20      # wipe a copied password after this long: 5 to 300

        [generator]
        length = 20                   # 12 to 128 characters
        symbols = true                # include !#$%&*+-=?@_ (a few sites refuse them)

        [pin]
        min_length = 4                # the shortest PIN set-up accepts: 4 to 12

        [sticks]
        extra_places = []             # folders to treat as a stick too, e.g. ["/mnt/usb"]

        [chip]
        use = "auto"                  # "auto": this PC's TPM chip checks your PIN when there is one
                                      # "off": never use it - your secret is then only as safe as your files

        [look]
        scheme = "default"            # the colours of the window apps: "default", "paper" or "contrast". With a
                                      # licence also "midnight", "forest", "rose", "ocean", "lavender", "sand",
                                      # "ember" or "mono" - or made from one colour you like: "#2FA37C", or
                                      # "light #2FA37C" for a light window
        theme = "system"              # the Linux window app, while scheme is "default": "system", "dark" or "light"
        font_size = 13                # 9 to 32
        backend = "auto"              # the Linux window app: "auto" is Wayland, which keeps other programs from
                                      # seeing its window and your keys - unless a screen reader is on, which can
                                      # only read X11 windows. "wayland" or "x11" to choose yourself.
        list_side = "left"            # the list of credentials on the "left" or the "right" of the vault window
        rows = "roomy"                # the rows of that list: "roomy", or "compact" to see more of them at once
        band = "bottom"               # Windows only: the status bar at the "bottom" of the vault window, or the "top"
        unlock = "default"            # what you see while your PIN is checked. With a licence also "bunny", "cat", "dog",
                                      # "owl", "dial", "clockwork", "lantern" or "envelope"
        motion = "system"             # "system": things move, unless your desktop asks programs to keep still.
                                      # "still": nothing moves while your vault opens, nor in the Windows app after that

        [linux]
        hide_memory = true            # your other programs cannot read Threeward's memory or attach to it,
                                      # and it never leaves a crash dump (which would hold your passwords).
                                      # Not covered: the clipboard tools it starts, while they run.
        block_network = true          # Threeward cannot open network connections itself - it never needs to.
                                      # Programs it talks to over local sockets (D-Bus, your desktop) still
                                      # can: this stops mistakes, not code that sets out to steal.
        """;
}
