using System.Security.Cryptography;
using System.Text.Json;
using PassVault.Core.Sync;

namespace PassVault.Tests;

/// <summary>The sync's handshake against values that others made: tests/sync-vectors.json says where they are from.</summary>
public class NoiseTests
{
    private static readonly JsonElement Public = JsonDocument.Parse(File.ReadAllText("sync-vectors.json")).RootElement.GetProperty("noise");

    private static byte[] Hex(JsonElement of, string name) => Convert.FromHexString(of.GetProperty(name).GetString()!);

    private static Noise Side(string privateKey) => new(Hex(Public, "psk"), Hex(Public, "prologue"), Hex(Public, privateKey));

    [Fact]
    public void Says_and_hears_what_the_public_values_say()
    {
        Noise starter = Side("starterPrivateKey"), other = Side("otherPrivateKey");
        int number = 0;
        foreach (var message in Public.GetProperty("messages").EnumerateArray())
        {
            var (from, to) = number % 2 == 0 ? (starter, other) : (other, starter);
            byte[] payload = Hex(message, "payload"), expected = Hex(message, "sent");
            var sent = number < 2 ? from.Say(payload) : from.Seal(payload);
            Assert.Equal(expected, sent);
            Assert.Equal(payload, number < 2 ? to.Hear(sent) : to.Open(sent));
            number++;
        }
        Assert.Equal(6, number);
    }

    [Fact]
    public void Another_key_does_not_open_the_handshake()
    {
        Noise starter = new(new byte[32], []), other = new([.. new byte[31], 1], []);
        Assert.ThrowsAny<CryptographicException>(() => other.Hear(starter.Say([])));
    }

    [Fact]
    public void Nothing_too_short_gets_through()
    {
        foreach (int length in new[] { 0, 31, 32, 47 })
            Assert.ThrowsAny<CryptographicException>(() => new Noise(new byte[32], []).Hear(new byte[length]));
    }
}
