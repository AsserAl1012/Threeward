using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PassVault.Core.Licensing;

/// <summary>Who owns this copy.</summary>
public sealed record Licence(string Name, string Id, DateOnly Issued, string Edition)
{
    /// <summary>
    /// The exact bytes that get signed. Both sides must build this identically - so the date is
    /// written in the invariant culture. Formatted in the machine's own culture it came out in
    /// that culture's calendar (2569 in Thai, 1405 in Persian, a Hijri year in Saudi Arabic), and
    /// a genuine licence failed its signature check on every PC set up in those languages.
    /// </summary>
    public string Canonical() =>
        string.Create(CultureInfo.InvariantCulture, $"name: {Name}\nid: {Id}\nissued: {Issued:yyyy-MM-dd}\nedition: {Edition}");
}

/// <summary>
/// Reading and checking a licence key.
///
/// The check happens entirely on this machine, against the public keys built into the app. There
/// is no server to contact, no list to be on, and nothing anybody can switch off afterwards -
/// including whoever sold it. That is the whole point: you bought it, so it is yours, and it
/// keeps working even if the person who wrote it disappears.
///
/// It is signed, not copy-protected. A determined person could get around it in an afternoon,
/// and that is deliberate. It exists to be clear about what is yours, not to fight you.
/// </summary>
public static class LicenceKey
{
    public const string Begin = "-----BEGIN PASSVAULT LICENCE-----";
    public const string End = "-----END PASSVAULT LICENCE-----";

    /// <summary>
    /// The public halves of the keys that may sign a licence, as base64 SubjectPublicKeyInfo. A
    /// licence is good if any one of them signed it. The private halves are never shipped.
    ///
    /// It is a list so that the shop has a key pair of its own. If that one ever leaks, only its line
    /// has to change - the key at home, and every licence it signed, stay good.
    ///
    /// LicenceMaker keygen makes the pair at home, once, and refuses while that key is there. Never delete
    /// the key at home to make a pair for the shop: nobody can make it again.
    /// </summary>
    public static readonly string[] PublicKeys =
    [
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEYhgIxG7stOA+LXc4hnnQFo+abWmZbECCClB85ijQHMEfAULJ8gbXXG3ft3vH1xRKrhEjtbSl6V2nJ1GNBegrJg==",   // the key at home
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEmx5Yr5wSDsPLsk6MHmM/iRk/Z9QWKTmk7KdCOd6blA7fW4/sG46NQO/3mXoqMJb99h0DwR7N4KXuKpmMFO73xQ==",   // the shop's key
    ];

    /// <summary>
    /// The keys above. In a Debug build PASSVAULT_LICENCE_KEY adds one more, so that a play-test can use a
    /// licence signed with a throwaway key. A Release build - the one people install - never looks at it.
    /// </summary>
    private static string[] Trusted
    {
        get
        {
#if DEBUG
            if (Environment.GetEnvironmentVariable("PASSVAULT_LICENCE_KEY") is { Length: > 0 } test) return [.. PublicKeys, test];
#endif
            return PublicKeys;
        }
    }

    /// <summary>
    /// Check a pasted licence. Returns null if it is not valid - never throws over bad input,
    /// because a mistyped licence is an everyday thing, not an error.
    /// </summary>
    /// <param name="keys">The public keys that count. None given means the ones built in; the tests give their own.</param>
    public static Licence? Verify(string? text, params string[] keys)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        // Each block on its own, the last one first: what the mail says round a licence is not part of it.
        foreach (var block in text.Split(Begin).Reverse())
        {
            var (licence, signature) = Parse(block.Split(End)[0]);
            if (licence is null || signature is null) continue;

            var signed = Encoding.UTF8.GetBytes(licence.Canonical());
            if ((keys.Length > 0 ? keys : Trusted).Any(key => IsSignedBy(key, signed, signature))) return licence;
        }
        return null;
    }

    private static bool IsSignedBy(string key, byte[] text, byte[] signature)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            return ecdsa.VerifyData(text, signature, HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;   // A damaged key signed nothing. The other keys still count.
        }
    }

    /// <summary>Wrap a licence and its signature into the block a buyer pastes in.</summary>
    public static string Write(Licence licence, byte[] signature) =>
        $"""
        {Begin}
        {licence.Canonical()}
        sig: {Convert.ToBase64String(signature)}
        {End}
        """;

    private static (Licence? Licence, byte[]? Signature) Parse(string text)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimStart('>', ' ', '\t').Trim();   // a reply puts "> " before every line
            var colon = line.IndexOf(':');

            // Mail programs fold long lines, and the signature is the only long one. It has no colon in it.
            if (colon > 0) fields[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            else if (fields.TryGetValue("sig", out var half) && half.Length < 88) fields["sig"] = half + line;
        }

        if (!fields.TryGetValue("name", out var name)
            || !fields.TryGetValue("id", out var id)
            || !fields.TryGetValue("issued", out var issued)
            || !fields.TryGetValue("edition", out var edition)
            || !fields.TryGetValue("sig", out var sig))
            return (null, null);

        if (!DateOnly.TryParse(issued, CultureInfo.InvariantCulture, out var issuedOn))
            return (null, null);

        byte[] signature;
        try { signature = Convert.FromBase64String(sig); }
        catch (FormatException) { return (null, null); }

        return (new Licence(name, id, issuedOn, edition), signature);
    }
}

/// <summary>
/// What is free, what a licence adds, what it costs and what an owner reads. The licence screens of both window
/// apps say these very words, so they cannot promise different things. When an extra is built, Adds changes.
/// </summary>
public static class LicenceText
{
    public const string Free = "As many credentials as you like · the full strength of the encryption · your 12-word recovery phrase · "
                               + "backups · re-keying after a theft · importing from other password managers · getting your data back out";

    public const string Adds = "Your name in the app · eight more colour schemes, and one made from any colour you like · "
                               + "eight unlock drawings that move while your vault opens · "
                               + "sync, which brings your vault to your phone over Bluetooth · "
                               + "and, as they are built: more ways to make it yours, auto-type, "
                               + "more than one vault and the browser extension";

    /// <summary>What the licence screens say when somebody presses Sync phone without one.</summary>
    public const string ForSync = "Sync comes with the licence. Once yours is added here, press Sync phone again.";

    public const string Price = "One payment of £5 including VAT - about the price of a coffee - or more if you like. Not a subscription. "
                                + "It never expires, works offline, and pays for what is built next. "
                                + "Threeward is open source under the GPL, so it cannot die on you.";

    /// <summary>
    /// Where a licence is bought: the price box on the website, which has the link to the shop. Not the shop itself -
    /// so the shop can move without a new version of the app.
    /// </summary>
    public const string Page = "asseral1012.github.io/Threeward/#licence";

    /// <summary>
    /// What stands before Page on Linux and in the terminal. There it is an address to copy and not a button: a browser
    /// that Threeward starts on Linux is cut off from the internet too, like Threeward itself.
    /// </summary>
    public const string Buy = "To buy a licence, open this page in your browser:";

    public const string Owned = "Thank you. This copy is yours: it never expires, it has no account, and it never contacts anything. "
                                + "Nobody can switch it off, including me. If the shop's signing key is ever stolen, you may have "
                                + "to swap your licence for a fresh one when you update. That is free.";
}

/// <summary>Where the licence lives on this machine, and whether there is one.</summary>
public static class LicenceStore
{
    public const string FileName = "licence.txt";

    public static string PathIn(string folder) => Path.Combine(folder, FileName);

    /// <summary>
    /// The licence on this machine, or null if this is the free version. This is the one question
    /// everything that comes with a licence asks - and nothing about safety ever may.
    ///
    /// A file that cannot be read is no licence, never an error: the window apps ask this before
    /// their first window, and a throw there would close them.
    /// </summary>
    public static Licence? Load(string folder, params string[] keys)
    {
        var path = PathIn(folder);
        if (!File.Exists(path)) return null;

        try { return LicenceKey.Verify(File.ReadAllText(path), keys); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Save a pasted licence, but only if it actually checks out.</summary>
    public static Licence? Save(string folder, string text, params string[] keys)
    {
        var licence = LicenceKey.Verify(text, keys);
        if (licence is null) return null;

        Machine.MachineStore.CreatePrivateFolder(folder);
        File.WriteAllText(PathIn(folder), text.Trim());
        return licence;
    }

    public static void Remove(string folder)
    {
        var path = PathIn(folder);
        if (File.Exists(path)) File.Delete(path);
    }
}
