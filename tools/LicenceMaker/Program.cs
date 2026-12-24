using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Licensing;

// Issues PassVault licences. This is the seller's tool - it is never shipped to anyone.
//
//   dotnet run --project tools/LicenceMaker -- keygen
//   dotnet run --project tools/LicenceMaker -- issue "Asser Moemen"
//   dotnet run --project tools/LicenceMaker -- check licence.txt
//   dotnet run --project tools/LicenceMaker -- shopkey | (Cloudflare's own tool: see DEVELOPING.md)
//
// The private key it writes is the one thing in this project that must never be shared or
// committed. Anyone holding it can mint licences. It is written outside the repository for
// that reason, and .gitignore covers the filename too.

var keyPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ".passvault-signing-key");

return (args.Length == 0 ? "help" : args[0].ToLowerInvariant()) switch
{
    "keygen" => Keygen(),
    "issue" => Issue(args.Length > 1 ? args[1] : ""),
    "check" => Check(args.Length > 1 ? args[1] : ""),
    "shopkey" => ShopKey(),
    _ => Help(),
};

int Help()
{
    Console.WriteLine("""
        Threeward licence maker - the seller's tool, never shipped

          keygen              make the signing key pair, once, and print the public half
          issue "<name>"      make a licence for somebody
          check <file>        verify a licence the way the app would
          shopkey             make a key pair for the shop's licence page

        The private key lives at ~/.passvault-signing-key and must never be shared.
        """);
    return 0;
}

int Keygen()
{
    if (File.Exists(keyPath))
    {
        Console.WriteLine($"A signing key already exists at {keyPath}");
        Console.WriteLine("Delete it only if you are certain - nobody can make it again. And leave its line in");
        Console.WriteLine("LicenceKey.PublicKeys: without it, every licence it ever signed stops verifying.");
        return 1;
    }

    using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    File.WriteAllText(keyPath, Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey()));
    try { File.SetAttributes(keyPath, FileAttributes.Hidden); } catch (IOException) { }

    Console.WriteLine($"Private key written to {keyPath}");
    Console.WriteLine("Back it up somewhere safe and never share it.\n");
    Console.WriteLine("Now add this public key as one more line to LicenceKey.PublicKeys in");
    Console.WriteLine("src/PassVault.Core/Licensing/Licence.cs:\n");
    Console.WriteLine(Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()));
    return 0;
}

int Issue(string name)
{
    if (string.IsNullOrWhiteSpace(name))
    {
        Console.WriteLine("Who is it for?  issue \"Asser Moemen\"");
        return 1;
    }
    if (!File.Exists(keyPath))
    {
        Console.WriteLine("No signing key yet. Run:  keygen");
        return 1;
    }

    using var ecdsa = ECDsa.Create();
    ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(File.ReadAllText(keyPath)), out _);

    var licence = new Licence(
        Name: name.Trim(),
        Id: NewId(),
        Issued: DateOnly.FromDateTime(DateTime.Now),
        Edition: "owner");

    var signature = ecdsa.SignData(Encoding.UTF8.GetBytes(licence.Canonical()), HashAlgorithmName.SHA256);
    var block = LicenceKey.Write(licence, signature);

    Console.WriteLine(block);
    Console.WriteLine($"\nSend that to {licence.Name}. It never expires and never phones home.");
    return 0;
}

int Check(string path)
{
    if (!File.Exists(path))
    {
        Console.WriteLine($"No file at {path}");
        return 1;
    }

    var licence = LicenceKey.Verify(File.ReadAllText(path));
    if (licence is null)
    {
        Console.WriteLine("Not a valid licence for the public keys built into this app.");
        return 1;
    }

    Console.WriteLine($"Valid.  {licence.Name}  ·  {licence.Id}  ·  issued {licence.Issued:d MMMM yyyy}");
    return 0;
}

// A pair for the licence page in shop/. The private half goes to standard output, to be piped into Cloudflare, and is
// written down nowhere: a lost one costs nothing, because another pair is one more line in LicenceKey.PublicKeys.
int ShopKey()
{
    if (!Console.IsOutputRedirected)
    {
        Console.WriteLine("This gives out a private key, and that must not land on a screen. Pipe it into Cloudflare's tool,");
        Console.WriteLine("as DEVELOPING.md shows under \"The shop\".");
        return 1;
    }

    using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    Console.Write(Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey()));
    Console.Error.WriteLine("The public half. DEVELOPING.md says where it goes, in step 5 of \"The shop\". The test shop's never goes into the app:\n");
    Console.Error.WriteLine(Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()));
    return 0;
}

// Readable, unambiguous: no letters that can be mistaken for digits.
static string NewId()
{
    const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    var bytes = RandomNumberGenerator.GetBytes(12);

    var id = new StringBuilder();
    for (int i = 0; i < 12; i++)
    {
        if (i > 0 && i % 4 == 0) id.Append('-');
        id.Append(alphabet[bytes[i] % alphabet.Length]);
    }
    return id.ToString();
}
