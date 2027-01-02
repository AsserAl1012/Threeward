using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PassVault.Core.Model;
using PassVault.Core.Sync;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Tests;

/// <summary>The computer's side of the sync, with pretend phones in memory: good ones, wrong ones and broken ones.</summary>
public class PhoneSyncTests
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32), Vault = RandomNumberGenerator.GetBytes(10_000);
    private readonly List<string> _said = [];
    private string? _asked;

    /// <summary>Syncs with the phones behind these links, one after the other. Then no other comes.</summary>
    private Task<string?> Sync(IEnumerable<Link> phones, byte[]? key = null, byte[]? privateKey = null, bool allow = true, byte[]? vault = null)
        => new PhoneSync(OneByOne(phones), key ?? Key)
        {
            // Long enough for a computer that is busy with other tests too.
            ToFind = TimeSpan.FromSeconds(1), ToProve = TimeSpan.FromSeconds(3), ToAnswer = TimeSpan.FromSeconds(5),
            PrivateKey = privateKey,
        }.Run(_said.Add, name => { _asked = name; return Task.FromResult(allow); }, () => vault ?? Vault, default);

    private static async IAsyncEnumerable<Link> OneByOne(IEnumerable<Link> phones, [EnumeratorCancellation] CancellationToken stop = default)
    {
        foreach (var phone in phones) yield return phone;
        await Task.Delay(Timeout.Infinite, stop);
    }

    /// <summary>What the phone apps do, without any of their care. Returns the vault it got. No answer: it says nothing at the end.</summary>
    private static async Task<byte[]> Phone(Link link, byte[] key, byte? answer = 1, string name = "Pixel 8", byte[]? privateKey = null)
    {
        var noise = new Noise(HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, info: "pv1:sync"u8.ToArray()), [.. "pv1:sync"u8, 1], privateKey);
        var first = await link.Read(49, default);
        Assert.Equal(1, first[0]);
        try
        {
            Assert.Empty(noise.Hear(first[1..]));
        }
        catch (CryptographicException)
        {
            await link.Send([0], default);
            await link.DisposeAsync();
            throw;
        }
        var padded = new byte[64];
        Encoding.UTF8.GetBytes(name).CopyTo(padded, 0);
        await link.Send([1, .. noise.Say(padded)], default);
        Assert.Empty(noise.Open(await link.Read(16, default)));

        var vault = new byte[BinaryPrimitives.ReadInt32BigEndian(noise.Open(await link.Read(4 + 16, default)))];
        for (int at = 0; at < vault.Length; at += 4096)
            noise.Open(await link.Read(Math.Min(4096, vault.Length - at) + 16, default)).CopyTo(vault, at);
        if (answer is { } said) await link.Send(noise.Seal([said]), default);
        return vault;
    }

    [Fact]
    public async Task One_whole_sync_goes_over_byte_for_byte_as_the_shared_file_says()
    {
        var file = JsonDocument.Parse(File.ReadAllText("sync-vectors.json")).RootElement.GetProperty("sync");
        byte[] Hex(string name) => Convert.FromHexString(file.GetProperty(name).GetString()!);
        var name = file.GetProperty("name").GetString()!;
        var vault = Enumerable.Range(0, file.GetProperty("vaultSize").GetInt32()).Select(i => (byte)(i % 251)).ToArray();

        var (computer, phone) = Wire.Pair();
        var got = Phone(phone, Hex("masterKey"), 1, name, Hex("phonePrivateKey"));
        Assert.Equal($"{name} has the newest vault now.", await Sync([computer], Hex("masterKey"), Hex("computerPrivateKey"), vault: vault));

        Assert.Equal(vault, await got);
        Assert.Equal(name, _asked);
        Assert.Equal(Hex("computerSends"), computer.Sent);
        Assert.Equal(Hex("phoneSends"), phone.Sent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4096)]
    [InlineData(4097)]
    public async Task A_vault_of_any_size_arrives_whole(int size)
    {
        var (computer, phone) = Wire.Pair(512);
        var got = Phone(phone, Key);
        await Sync([computer], vault: Vault[..size]);
        Assert.Equal(Vault[..size], await got);
    }

    [Theory]
    [InlineData(2, "newer vault than the one on this stick")]
    [InlineData(3, "did not take the vault")]
    [InlineData(77, "did not take the vault")]
    public async Task Says_what_the_phone_answered(byte answer, string expected)
    {
        var (computer, phone) = Wire.Pair();
        _ = Phone(phone, Key, answer);
        Assert.Contains(expected, (await Assert.ThrowsAsync<IOException>(() => Sync([computer]))).Message);
    }

    [Fact]
    public async Task Nothing_goes_over_without_a_yes()
    {
        var (computer, phone) = Wire.Pair();
        var got = Phone(phone, Key);
        Assert.Null(await Sync([computer], allow: false));
        Assert.Equal(49 + 16, computer.Sent.Count);
        await Assert.ThrowsAsync<IOException>(() => got);
    }

    [Fact]
    public async Task Goes_past_every_wrong_phone_to_the_right_one()
    {
        var links = Enumerable.Range(0, 6).Select(_ => Wire.Pair()).ToArray();
        var stranger = Phone(links[0].Phone, RandomNumberGenerator.GetBytes(32));   // another vault
        await links[1].Phone.Send([9], default);                                    // another version
        await links[2].Phone.Send(RandomNumberGenerator.GetBytes(113), default);    // rubbish
        await links[3].Phone.DisposeAsync();                                        // gone at once
        /* links[4] never says anything */
        var mine = Phone(links[5].Phone, Key);

        Assert.Equal("Pixel 8 has the newest vault now.", await Sync(links.Select(l => l.Computer)));
        Assert.Equal(Vault, await mine);
        await Assert.ThrowsAnyAsync<CryptographicException>(() => stranger);
        Assert.Contains(_said, s => s.Contains("another vault"));
        Assert.Contains(_said, s => s.Contains("another version"));
        foreach (var (computer, _) in links[..5]) Assert.Equal(49, computer.Sent.Count);   // they got the first message and no more
    }

    [Fact]
    public async Task Says_so_when_there_is_no_phone()
        => Assert.Contains("was not found", (await Assert.ThrowsAsync<IOException>(() => Sync([]))).Message);

    [Fact]
    public async Task Its_own_message_sent_back_proves_nothing()
    {
        var (computer, phone) = Wire.Pair();
        var sync = Sync([computer]);
        var first = await phone.Read(49, default);
        await phone.Send([.. first, .. new byte[64]], default);
        await Assert.ThrowsAsync<IOException>(() => sync);
        Assert.Null(_asked);
    }

    [Fact]
    public async Task An_old_recording_proves_nothing()
    {
        var (computer, phone) = Wire.Pair();
        _ = Phone(phone, Key);
        await Sync([computer]);

        _asked = null;
        var (again, recording) = Wire.Pair();
        await recording.Send([.. phone.Sent], default);
        await Assert.ThrowsAsync<IOException>(() => Sync([again]));
        Assert.Null(_asked);
    }

    [Theory]
    [InlineData(0)]     // the version
    [InlineData(1)]     // the phone's public key
    [InlineData(40)]    // its name
    [InlineData(112)]   // the end of that message
    public async Task A_changed_byte_in_the_proof_gets_no_vault(int at)
    {
        var (computer, phone) = Wire.Pair();
        phone.Changes = at;
        _ = Phone(phone, Key);
        await Assert.ThrowsAsync<IOException>(() => Sync([computer]));
        Assert.Null(_asked);
    }

    [Theory]
    [InlineData(113)]
    [InlineData(113 + 16)]
    public async Task A_changed_answer_is_none(int at)
    {
        var (computer, phone) = Wire.Pair();
        phone.Changes = at;
        _ = Phone(phone, Key);
        Assert.Contains("Look at its screen", (await Assert.ThrowsAsync<IOException>(() => Sync([computer]))).Message);
    }

    [Theory]
    [InlineData(49 + 16)]               // before the vault
    [InlineData(49 + 16 + 20 + 4112)]   // in the middle of it
    public async Task A_link_that_drops_on_the_way_has_changed_nothing(int after)
    {
        var (computer, phone) = Wire.Pair();
        computer.DropsAfter = after;
        var got = Phone(phone, Key);
        Assert.Contains("nothing has changed", (await Assert.ThrowsAsync<IOException>(() => Sync([computer]))).Message);
        await Assert.ThrowsAsync<IOException>(() => got);
    }

    [Fact]
    public async Task Without_an_answer_only_the_phone_knows()
    {
        var (computer, phone) = Wire.Pair();
        _ = Phone(phone, Key, answer: null);
        Assert.Contains("Look at its screen", (await Assert.ThrowsAsync<IOException>(() => Sync([computer]))).Message);
    }

    [Fact]
    public void Only_the_vault_that_is_open_here_goes_to_the_phone()
    {
        var stick = Directory.CreateTempSubdirectory("pv-sync-").FullName;
        try
        {
            string Refused(byte[] key, long revision) => Assert.Throws<IOException>(() => PhoneSync.FromStick(stick, key, revision)).Message;
            var (first, key, _) = VaultFile.Create();
            var second = VaultFile.Save(first, key, [new Entry { Name = "bank.com" }]);
            Assert.Contains("could not be read", Refused(key, 1));   // nothing there

            Directory.CreateDirectory(Path.GetDirectoryName(VaultStorage.VaultPathOn(stick))!);
            VaultStorage.WriteVault(stick, second);
            long open = VaultFile.ReadHeader(second).Revision;
            Assert.Equal(second, PhoneSync.FromStick(stick, key, open));
            Assert.Equal(second, PhoneSync.FromStick(stick, key, open - 1));   // somebody saved something newer
            Assert.Contains("not the one you have open", Refused(key, open + 1));   // an old one put back
            Assert.Contains("not the one you have open", Refused(VaultFile.Create().MasterKey, open));   // another vault
            VaultStorage.WriteVault(stick, [.. second[..^1], (byte)(second[^1] ^ 1)]);
            Assert.Contains("nothing was sent", Refused(key, open));   // a damaged one
        }
        finally
        {
            Directory.Delete(stick, recursive: true);
        }
    }

    [Fact]
    public async Task An_open_vault_sends_what_is_on_its_stick_and_nothing_once_it_is_locked()
    {
        var stick = Directory.CreateTempSubdirectory("pv-sync-").FullName;
        try
        {
            var (file, key, _) = VaultFile.Create();
            Directory.CreateDirectory(Path.GetDirectoryName(VaultStorage.VaultPathOn(stick))!);
            VaultStorage.WriteVault(stick, file);
            var open = new OpenVault(stick, stick, [.. key]);
            open.Add(new Entry { Name = "bank.com" });

            var (computer, phone) = Wire.Pair();
            var got = Phone(phone, key);
            Assert.Contains("has the newest vault", await open.Sync(OneByOne([computer]), _said.Add, _ => Task.FromResult(true), default));
            Assert.Equal("bank.com", Assert.Single(VaultFile.ReadEntries(await got, key)).Name);

            (computer, phone) = Wire.Pair();
            _ = Phone(phone, key);
            await Assert.ThrowsAsync<IOException>(() => open.Sync(OneByOne([computer]), _said.Add, _ =>
            {
                open.Close();
                return Task.FromResult(true);
            }, default));
            Assert.Equal(49 + 16, computer.Sent.Count);
        }
        finally
        {
            Directory.Delete(stick, recursive: true);
        }
    }

    [Fact]
    public async Task Cancel_ends_it_at_once()
    {
        using var stop = new CancellationTokenSource(50);
        var sync = new PhoneSync(OneByOne([Wire.Pair().Computer]), Key).Run(_ => { }, _ => Task.FromResult(true), () => Vault, stop.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sync);
    }
}
