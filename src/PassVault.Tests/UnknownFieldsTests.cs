using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PassVault.Core.Crypto;
using PassVault.Core.Machine;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Tests;

/// <summary>
/// A vault saved by a newer version can hold credential fields this one has never heard of -
/// files on a credential, say. Saving here must write them back exactly as they were. Dropping
/// them deleted the newer version's data the first time this one saved.
/// </summary>
public class UnknownFieldsTests : IDisposable
{
    // What a newer version might write: a list of files, and something nested nobody can guess.
    private const string Files = """[{"id":"x","name":"key.txt","size":12}]""";
    private const string Later = """{"nested":{"list":[1,2.50,true,null,"a"]},"empty":{}}""";

    private const string Body = $$"""
        [{"id":"one","name":"github.com","password":"before","updatedAt":1,"files":{{Files}},"later":{{Later}},"who":"x"},
         {"id":"two","name":"bank","updatedAt":1}]
        """;

    private readonly string _stick = NewFolder("stick");
    private readonly string _pc = NewFolder("pc");
    private readonly byte[] _masterKey;

    public UnknownFieldsTests()
    {
        var (phrase, _) = VaultStorage.Initialise(_stick);
        _masterKey = Enrolment.Enrol(_pc, _stick, phrase, "4821", RandomNumberGenerator.GetBytes(32), DeviceProtection.Tpm).MasterKey;
        VaultStorage.WriteVault(_stick, WithBody(VaultStorage.ReadVault(_stick), Body));
    }

    private static string NewFolder(string tag)
    {
        var path = Path.Combine(Path.GetTempPath(), $"pv-{tag}-{Guid.NewGuid().ToString("N")[..8]}");
        Directory.CreateDirectory(path);
        return path;
    }

    public void Dispose()
    {
        foreach (var folder in new[] { _stick, _pc })
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private OpenVault Open() => new(_pc, _stick, (byte[])_masterKey.Clone());

    private byte[] OnStick() => VaultStorage.ReadVault(_stick);

    // "PVLT" || format(2) || headerLength(4) || header || body, and the body is sealed under the header bytes.
    private static (byte[] Header, int End) Split(byte[] file)
    {
        int end = 10 + (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(6));
        return (file[10..end], end);
    }

    /// <summary>The same vault, with the credentials a newer version would have written.</summary>
    private byte[] WithBody(byte[] file, string json)
    {
        var (header, end) = Split(file);
        return [.. file[..end], .. Aead.Seal(_masterKey, Encoding.UTF8.GetBytes(json), header)];
    }

    /// <summary>One credential exactly as the file holds it, read without going through Entry.</summary>
    private JsonElement Saved(byte[] file, string id, byte[]? key = null)
    {
        var (header, end) = Split(file);
        var body = JsonDocument.Parse(Aead.Open(key ?? _masterKey, file[end..], header)).RootElement;
        return body.EnumerateArray().Single(e => e.GetProperty("id").GetString() == id);
    }

    private void AssertKept(byte[] file, byte[]? key = null)
    {
        var entry = Saved(file, "one", key);
        Assert.Equal(Files, entry.GetProperty("files").GetRawText());
        Assert.Equal(Later, entry.GetProperty("later").GetRawText());
        Assert.Equal("x", entry.GetProperty("who").GetString());   // Entry.Who, only for the screen, must not swallow it
    }

    [Fact]
    public void Reading_and_saving_keeps_them()
    {
        var file = OnStick();
        AssertKept(VaultFile.Save(file, _masterKey, VaultFile.ReadEntries(file, _masterKey)));
    }

    [Fact]
    public void Changing_another_credential_keeps_them()
    {
        var vault = Open();
        vault.Change(vault.Find("bank")[0], e => e.Password = "new");
        AssertKept(OnStick());
    }

    [Fact]
    public void Changing_that_credential_keeps_them()
    {
        var vault = Open();
        vault.Change(vault.Find("github")[0], e => e.Password = "after");

        AssertKept(OnStick());
        Assert.Equal("after", Saved(OnStick(), "one").GetProperty("password").GetString());
    }

    /// <summary>A new stick after a theft re-seals every credential. There is no sync or merge yet; this is the other rewrite.</summary>
    [Fact]
    public void Moving_to_a_new_stick_keeps_them()
    {
        var (file, masterKey, _) = VaultFile.ReKey(OnStick(), _masterKey);
        AssertKept(file, masterKey);
    }

    /// <summary>A tombstone is empty: a deleted credential's files must not stay behind, unseen, in the vault.</summary>
    [Fact]
    public void Deleting_the_credential_empties_them_and_a_delete_that_failed_puts_them_back()
    {
        var vault = Open();
        var github = vault.Find("github")[0];

        Directory.Move(_stick, _stick + "-pulled-out");
        try { Assert.Throws<SaveRefusedException>(() => vault.Delete(github)); }
        finally { Directory.Move(_stick + "-pulled-out", _stick); }

        vault.Change(vault.Find("bank")[0], e => e.Password = "new");
        AssertKept(OnStick());

        vault.Delete(github);
        var tombstone = Saved(OnStick(), "one");
        Assert.False(tombstone.TryGetProperty("files", out _));
        Assert.False(tombstone.TryGetProperty("later", out _));
    }
}
