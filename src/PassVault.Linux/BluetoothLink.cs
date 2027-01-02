using System.Runtime.CompilerServices;
using PassVault.Core.Sync;
using Tmds.DBus.Protocol;

namespace PassVault.Linux;

/// <summary>
/// A phone nearby that shows Threeward's service, over Bluetooth LE. BlueZ, Linux's own Bluetooth service, does
/// the work, and this asks it over D-Bus. Whose phone it is gets decided on top of it: DESIGN.md, "Sync".
/// </summary>
public sealed class BluetoothLink : Link
{
    private const string Service = "6f800001-d43a-434d-aa74-9483d9ac3c88", ToPhone = "6f800002-d43a-434d-aa74-9483d9ac3c88",
                         FromPhone = "6f800003-d43a-434d-aa74-9483d9ac3c88";
    private const string Adapter = "org.bluez.Adapter1", Device = "org.bluez.Device1", Stream = "org.bluez.GattCharacteristic1";

    private readonly string _adapter, _phone;
    private string _toPhone = "", _fromPhone = "";
    private int _pieceSize;
    private IDisposable? _news;

    private BluetoothLink(string adapter, string phone) => (_adapter, _phone) = (adapter, phone);

    /// <summary>Why this PC cannot look for a phone, in words for whoever sits at it. Null when it can.</summary>
    public static async Task<string?> Problem()
    {
        try
        {
            var adapters = (await All(Adapter)).Values;
            return adapters.Any(IsOn) ? null
                 : adapters.Any(CanDoThis) ? "Bluetooth is off on this PC. Switch it on, then try again."
                 : "This PC has no Bluetooth that can do this.";
        }
        catch (IOException)
        {
            return "This PC has no Bluetooth, or Linux's Bluetooth service (BlueZ) is not running.";
        }
    }

    private static bool CanDoThis(Dictionary<string, VariantValue> adapter)
        => !adapter.TryGetValue("Roles", out var roles) || roles.GetArray<string>().Contains("central");   // an old BlueZ does not say

    private static bool IsOn(Dictionary<string, VariantValue> adapter) => CanDoThis(adapter) && adapter["Powered"].GetBool();

    /// <summary>
    /// Phones that show the service, one after the other, until stop. One that came up already comes up again
    /// only when no other shows itself, so a stranger's phone cannot keep yours from its turn.
    /// </summary>
    public static async IAsyncEnumerable<Link> Phones([EnumeratorCancellation] CancellationToken stop = default)
    {
        var seen = new HashSet<string>();
        while (true)
        {
            var adapter = (await All(Adapter)).FirstOrDefault(a => IsOn(a.Value)).Key
                          ?? throw new IOException("Bluetooth was switched off on this PC.");
            if (await Nearby(adapter, seen, stop) is not { } phone) { seen.Clear(); continue; }
            seen.Add(phone);
            yield return new BluetoothLink(adapter, phone);
        }
    }

    /// <summary>The first one that shows itself and was not seen yet. Null when none does for three seconds.</summary>
    private static async Task<string?> Nearby(string adapter, HashSet<string> seen, CancellationToken stop)
    {
        await Ask(adapter, Adapter, "SetDiscoveryFilter", stop, "a{sv}", (ref MessageWriter to) => to.WriteDictionary(
            new Dictionary<string, VariantValue> { ["Transport"] = "le", ["UUIDs"] = VariantValue.Array(new[] { Service }) }));
        await Ask(adapter, Adapter, "StartDiscovery", default);   // not given up halfway, or nothing below would end the search
        try
        {
            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(300, stop);
                // With a signal strength: heard in this search. BlueZ still knows others from before.
                foreach (var (path, device) in await All(Device))
                    if (device.ContainsKey("RSSI") && !seen.Contains(path) && device["UUIDs"].GetArray<string>().Contains(Service))
                        return path;
            }
            return null;
        }
        finally
        {
            // Switched off meanwhile, it has stopped by itself.
            if ((await All(Adapter)).TryGetValue(adapter, out var now) && IsOn(now)) await Ask(adapter, Adapter, "StopDiscovery", default);
        }
    }

    public override async Task Connect(CancellationToken stop)
    {
        try
        {
            // Of every device, and sorted out below: "only from this path on" comes out of the library with a word D-Bus does not know.
            _news = await Bus.AddMatchAsync(
                new MatchRule { Type = MessageType.Signal, Sender = "org.bluez" },
                static (message, _) =>
                {
                    var reader = message.GetBodyReader();
                    switch (message.MemberAsString)
                    {
                        case "PropertiesChanged":
                            reader.ReadString();
                            return (Path: message.PathAsString, Changed: reader.ReadDictionaryOfStringToVariantValue());
                        case "InterfacesRemoved":   // off the list of devices. Nothing else comes when Bluetooth is switched off.
                            var path = reader.ReadObjectPathAsString();
                            return reader.ReadArrayOfString().Contains(Device) ? (path, new() { ["Connected"] = false }) : default;
                        default:
                            return default;
                    }
                },
                news =>
                {
                    if (!news.HasValue) { Gone(); return; }   // D-Bus itself ended
                    var (path, changed) = news.Value;
                    if (path == _phone && changed.TryGetValue("Connected", out var connected) && !connected.GetBool()) Gone();
                    else if (path == _fromPhone && changed.TryGetValue("Value", out var came)) Received(came.GetArray<byte>());
                }, emitOnCapturedContext: false);
        }
        catch (DBusExceptionBase ex)
        {
            throw Failed(ex);
        }

        await Ask(_phone, Device, "Connect", stop);
        while (!(await Phone() ?? throw new IOException("The phone is gone again."))["ServicesResolved"].GetBool())
            await Task.Delay(100, stop);

        var streams = (await All(Stream)).Where(s => s.Key.StartsWith(_phone + "/")).ToDictionary(s => s.Value["UUID"].GetString());
        if (!streams.TryGetValue(ToPhone, out var to) || !streams.TryGetValue(FromPhone, out var from))
            throw new IOException("The phone does not offer what it said.");
        (_toPhone, _fromPhone) = (to.Key, from.Key);
        _pieceSize = Math.Min(to.Value.TryGetValue("MTU", out var mtu) ? mtu.GetUInt16() - 3 : 20, 512);   // an old BlueZ does not say
        await Ask(_fromPhone, Stream, "StartNotify", stop);
    }

    private async Task<Dictionary<string, VariantValue>?> Phone() => (await All(Device)).GetValueOrDefault(_phone);

    public override async Task Send(byte[] bytes, CancellationToken stop)
    {
        foreach (var piece in bytes.Chunk(_pieceSize))
            // BlueZ may never answer a piece that was on its way when the phone went, or when Bluetooth was switched off.
            await await Task.WhenAny(UntilGone, Ask(_toPhone, Stream, "WriteValue", stop, "aya{sv}", (ref MessageWriter to) =>
            {
                to.WriteArray(piece);
                to.WriteDictionary(new Dictionary<string, VariantValue>());
            }));
    }

    /// <summary>
    /// Takes the phone off Linux's list of devices, which also ends the link. Left there, every sync would add one:
    /// a phone shows itself with a new address each time. Not one that is paired with this PC, that would end the
    /// pairing. Such a phone hears that this is over, and hangs up.
    /// </summary>
    public override async ValueTask DisposeAsync()
    {
        Gone();
        try
        {
            using var time = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            if (await Phone() is not { } phone) return;
            if (!phone["Paired"].GetBool()) await Ask(_adapter, Adapter, "RemoveDevice", time.Token, "o", (ref MessageWriter to) => to.WriteObjectPath(_phone));
            else if (_fromPhone != "") await Ask(_fromPhone, Stream, "StopNotify", time.Token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            // The phone is gone already, and then it knows.
        }
        finally
        {
            _news?.Dispose();
        }
    }

    // ---- BlueZ ----

    private static DBusConnection Bus => DBusConnection.System;

    private delegate void Arguments(ref MessageWriter to);

    private static MessageBuffer Message(string path, string on, string method, string? signature = null, Arguments? write = null)
    {
        var writer = Bus.GetMessageWriter();
        try
        {
            // Not started for this: without a Bluetooth chip, Linux tries that for 25 seconds.
            writer.WriteMethodCallHeader("org.bluez", path, on, method, signature, MessageFlags.NoAutoStart);
            write?.Invoke(ref writer);
            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private static async Task Ask(string path, string on, string method, CancellationToken stop, string? signature = null, Arguments? write = null)
    {
        try
        {
            await Bus.CallMethodAsync(Message(path, on, method, signature, write)).WaitAsync(stop);
        }
        catch (DBusExceptionBase ex)
        {
            throw Failed(ex);
        }
    }

    /// <summary>All adapters, devices or streams that BlueZ knows now: the path of each, and what it says about it.</summary>
    private static async Task<Dictionary<string, Dictionary<string, VariantValue>>> All(string kind)
    {
        try
        {
            return await Bus.CallMethodAsync(Message("/", "org.freedesktop.DBus.ObjectManager", "GetManagedObjects"), static (message, kind) =>
            {
                var all = new Dictionary<string, Dictionary<string, VariantValue>>();
                var reader = message.GetBodyReader();
                for (var objects = reader.ReadDictionaryStart(); reader.HasNext(objects);)
                {
                    var path = reader.ReadObjectPathAsString();
                    for (var interfaces = reader.ReadDictionaryStart(); reader.HasNext(interfaces);)
                    {
                        var name = reader.ReadString();
                        var properties = reader.ReadDictionaryOfStringToVariantValue();
                        if (name == (string)kind!) all[path] = properties;
                    }
                }
                return all;
            }, kind);
        }
        catch (DBusExceptionBase ex)
        {
            throw Failed(ex);
        }
    }

    private static IOException Failed(DBusExceptionBase ex) => new($"Bluetooth stopped working on this PC ({ex.Message}).", ex);
}
