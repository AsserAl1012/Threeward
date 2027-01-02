using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Core.Sync;

/// <summary>
/// The computer's side of a sync: finds the phone that holds the same master key, asks whether it may have the
/// vault, and sends it. The same on every computer, only the <see cref="Link"/> differs.
/// What goes over, and why: DESIGN.md, "Sync".
/// </summary>
public sealed class PhoneSync(IAsyncEnumerable<Link> phones, byte[] masterKey)
{
    private const byte Version = 1;
    private const int NameSize = 64, PieceSize = 4096;

    public TimeSpan ToFind { get; init; } = TimeSpan.FromMinutes(2);
    public TimeSpan ToProve { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan ToAnswer { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>For the tests only. Otherwise a new one for every connection.</summary>
    public byte[]? PrivateKey { get; init; }

    /// <summary>
    /// Returns once the phone has the vault, with what to tell the person. Null when they did not allow it.
    /// IOException, with words for the person too, when it did not work.
    /// </summary>
    /// <param name="say">Gets what to show meanwhile.</param>
    /// <param name="allow">Asks whether the phone with this name may have the vault.</param>
    /// <param name="vault">Reads it from the stick, once that is allowed.</param>
    public async Task<string?> Run(Action<string> say, Func<string, Task<bool>> allow, Func<byte[]> vault, CancellationToken stop)
    {
        say("Looking for your phone. Open Threeward on it and press Sync there.");
        using var search = CancellationTokenSource.CreateLinkedTokenSource(stop);
        search.CancelAfter(ToFind);
        try
        {
            await foreach (var link in phones.WithCancellation(search.Token))
            {
                await using var _ = link;
                if (await Meet(link, say, stop) is not var (noise, name)) continue;
                return await allow(name) ? await HandOver(link, noise, name, vault(), say, stop) : null;
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
        }
        throw new IOException("Your phone was not found. Open Threeward on it, press Sync there, and keep it near this computer.");
    }

    /// <summary>
    /// The vault as it is on the stick now. IOException when it is not the one that is open here any more:
    /// somebody can have put an old one there meanwhile, and the phone would get that.
    /// </summary>
    /// <param name="revision">How new the one is that is open here.</param>
    public static byte[] FromStick(string stickRoot, byte[] masterKey, long revision)
    {
        byte[] vault;
        bool same;
        try
        {
            vault = VaultStorage.ReadVault(stickRoot);
            same = VaultFile.IsAuthentic(vault, masterKey) && VaultFile.ReadHeader(vault).Revision >= revision;
        }
        catch (Exception ex)
        {
            // Every failure: a damaged vault file does not fail with an IOException.
            throw new IOException("The vault on your stick could not be read, so nothing was sent.", ex);
        }
        return same ? vault
            : throw new IOException("The vault on your stick is not the one you have open, so nothing was sent. Lock and unlock, then try again.");
    }

    /// <summary>
    /// Both sides prove that they hold the same key. Null when that fails, whatever the reason is: it was
    /// not your phone then, and the search goes on.
    /// </summary>
    private async Task<(Noise, string Name)?> Meet(Link link, Action<string> say, CancellationToken stop)
    {
        using var time = CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            time.CancelAfter(ToProve);
            await link.Connect(time.Token);

            time.CancelAfter(ToProve);
            var noise = new Noise(
                HKDF.DeriveKey(HashAlgorithmName.SHA256, masterKey, 32, info: "pv1:sync"u8.ToArray()),
                [.. "pv1:sync"u8, Version], PrivateKey);
            await link.Send([Version, .. noise.Say([])], time.Token);
            switch ((await link.Read(1, time.Token))[0])
            {
                case Version:
                    var name = noise.Hear(await link.Read(Noise.KeySize + NameSize + Noise.Tag, time.Token));
                    await link.Send(noise.Seal([]), time.Token);
                    return (noise, Readable(name));
                case 0:
                    say("There is a phone with another vault nearby. If it is yours and you have replaced the stick, "
                        + "bring the vault over as a file first. Still looking.");
                    return null;
                default:
                    say("There is a phone nearby that needs another version of Threeward on this computer. Still looking.");
                    return null;
            }
        }
        catch (Exception ex) when (Lost(ex, stop))
        {
            return null;
        }
    }

    private async Task<string> HandOver(Link link, Noise noise, string name, byte[] vault, Action<string> say, CancellationToken stop)
    {
        byte answer;
        var lost = "The connection to the phone was lost, and nothing has changed on it. Try again.";
        using var time = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Task Send(byte[] message)
        {
            time.CancelAfter(ToAnswer);
            return link.Send(noise.Seal(message), time.Token);
        }
        try
        {
            var size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size, vault.Length);
            await Send(size);
            for (int at = 0; at < vault.Length; at += PieceSize)
            {
                say($"Sending the vault to {name}: {100L * at / vault.Length} %");
                await Send(vault[at..Math.Min(at + PieceSize, vault.Length)]);
            }
            say($"Look at {name}: it checks the vault now.");
            lost = "The phone has not said whether it took the vault. Look at its screen.";
            time.CancelAfter(ToAnswer);
            answer = noise.Open(await link.Read(1 + Noise.Tag, time.Token))[0];
        }
        catch (Exception ex) when (Lost(ex, stop))
        {
            throw new IOException(lost, ex);
        }
        return answer switch
        {
            1 => $"{name} has the newest vault now.",
            2 => throw new IOException($"{name} has already had a newer vault than the one on this stick, so it did not take this one. "
                                       + "Someone may have put an old copy back on the stick."),
            _ => throw new IOException($"{name} did not take the vault. Its screen says why."),
        };
    }

    /// <summary>The other side went, said nothing in time, or said something wrong. Not when somebody pressed Cancel here.</summary>
    private static bool Lost(Exception ex, CancellationToken stop)
        => ex is IOException or CryptographicException || (ex is OperationCanceledException && !stop.IsCancellationRequested);

    private static string Readable(byte[] name)
    {
        var text = string.Concat(Encoding.UTF8.GetString(name).Where(c => !char.IsControl(c))).Trim();
        return text.Length > 0 ? text : "A phone";
    }
}
