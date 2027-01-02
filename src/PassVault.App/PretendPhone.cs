// Throwaway, for the play-test of the sync window only: a phone that is not there. PRETEND says what it does.
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Sync;

namespace PassVault.App;

[SupportedOSPlatform("windows10.0.19041.0")]
internal static class PretendPhone
{
    private static string Mode => Environment.GetEnvironmentVariable("PRETEND") ?? "";

    public static Task<string?> Problem() => Mode == "" ? BluetoothLink.Problem() : Task.FromResult<string?>(null);

    public static async IAsyncEnumerable<Link> Phones(byte[] masterKey, [EnumeratorCancellation] CancellationToken stop = default)
    {
        if (Mode == "")
            await foreach (var real in BluetoothLink.Phones(stop)) yield return real;
        await Task.Delay(1500, stop);
        if (Mode == "another") yield return Wire.To(link => Phone(link, new byte[32], 1));
        if (Mode is not ("none" or "another"))
            yield return Wire.To(link => Phone(link, [.. masterKey], Mode switch { "older" => 2, "refused" => 3, _ => 1 }));
        await Task.Delay(Timeout.Infinite, stop);
    }

    private static async Task Phone(Wire link, byte[] key, byte answer)
    {
        var log = Environment.GetEnvironmentVariable("PRETEND_OUT")!;
        try
        {
            var noise = new Noise(HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, info: "pv1:sync"u8.ToArray()), [.. "pv1:sync"u8, 1]);
            try { noise.Hear((await link.Read(49, default))[1..]); }
            catch (CryptographicException) { await link.Send([0], default); return; }
            var name = new byte[64];
            Encoding.UTF8.GetBytes(Mode == "long" ? "The phone of somebody with a really long name, longer than most" : "Pixel 8").CopyTo(name, 0);
            await link.Send([1, .. noise.Say(name)], default);
            noise.Open(await link.Read(16, default));
            File.WriteAllText(log + ".txt", "proved");
            var vault = new byte[BinaryPrimitives.ReadInt32BigEndian(noise.Open(await link.Read(20, default)))];
            if (Mode == "gone") { await link.DisposeAsync(); return; }
            for (int at = 0; at < vault.Length; at += 4096)
                noise.Open(await link.Read(Math.Min(4096, vault.Length - at) + 16, default)).CopyTo(vault, at);
            File.WriteAllBytes(log, vault);
            await Task.Delay(1500);
            await link.Send(noise.Seal([answer]), default);
        }
        catch (Exception ex)
        {
            File.WriteAllText(log + ".txt", ex.GetType().Name + ": " + ex.Message);
        }
    }

    private sealed class Wire : Link
    {
        private Wire _other = null!;
        private bool _gone;

        public static Wire To(Func<Wire, Task> phone)
        {
            Wire here = new(), there = new();
            (here._other, there._other) = (there, here);
            _ = phone(there);
            return here;
        }

        public override async Task Send(byte[] bytes, CancellationToken stop)
        {
            await Task.Delay(bytes.Length > 200 ? 2500 : 50, stop);
            if (_gone) throw new IOException("The link dropped.");
            _other.Received(bytes);
        }

        public override ValueTask DisposeAsync()
        {
            foreach (var end in new[] { this, _other }) { end._gone = true; end.Gone(); }
            return ValueTask.CompletedTask;
        }
    }
}
