using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Runtime.Versioning;
using PassVault.Core.Sync;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;

namespace PassVault.App;

/// <summary>
/// A phone nearby that shows Threeward's service, over Bluetooth LE. This finds phones, connects to one and
/// carries bytes. Whose phone it is gets decided on top of it: DESIGN.md, "Sync".
/// Needs Windows 10 version 2004: older ones do not say what kind of address a phone has.
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public sealed class BluetoothLink : Link
{
    private static readonly Guid Service = Id(1), ToPhone = Id(2), FromPhone = Id(3);
    private static Guid Id(int n) => new($"6f80000{n}-d43a-434d-aa74-9483d9ac3c88");

    // Windows has no "disconnect": the link ends once everything that was opened for it is closed.
    private readonly Stack<IDisposable> _open = new();
    private readonly BluetoothLEAdvertisementReceivedEventArgs _phone;
    private GattSession _session = null!;
    private GattCharacteristic _toPhone = null!, _fromPhone = null!;
    private bool _subscribed;

    private BluetoothLink(BluetoothLEAdvertisementReceivedEventArgs phone) => _phone = phone;

    /// <summary>Why this PC cannot look for a phone, in words for whoever sits at it. Null when it can.</summary>
    public static async Task<string?> Problem()
    {
        if (await BluetoothAdapter.GetDefaultAsync() is not { IsLowEnergySupported: true, IsCentralRoleSupported: true } adapter)
            return "This PC has no Bluetooth that can do this.";
        return await adapter.GetRadioAsync() is { State: not RadioState.On }
            ? "Bluetooth is off on this PC. Switch it on in Windows, then try again."
            : null;
    }

    /// <summary>
    /// Phones that show the service, one after the other, until stop. One that came up already comes up again
    /// only when no other shows itself, so a stranger's phone cannot keep yours from its turn.
    /// </summary>
    public static async IAsyncEnumerable<Link> Phones([EnumeratorCancellation] CancellationToken stop = default)
    {
        var seen = new HashSet<ulong>();
        while (true)
        {
            if (await Nearby(seen, stop) is not { } phone) { seen.Clear(); continue; }
            seen.Add(phone.BluetoothAddress);
            yield return new BluetoothLink(phone);
        }
    }

    /// <summary>The first one that shows itself and was not seen yet. Null when none does for three seconds.</summary>
    private static async Task<BluetoothLEAdvertisementReceivedEventArgs?> Nearby(HashSet<ulong> seen, CancellationToken stop)
    {
        var found = new TaskCompletionSource<BluetoothLEAdvertisementReceivedEventArgs>();
        var watcher = new BluetoothLEAdvertisementWatcher();
        watcher.AdvertisementFilter.Advertisement.ServiceUuids.Add(Service);
        watcher.Received += (_, phone) => { if (!seen.Contains(phone.BluetoothAddress)) found.TrySetResult(phone); };
        watcher.Stopped += (_, why) =>
        {
            if (why.Error != BluetoothError.Success) found.TrySetException(new IOException($"Windows stopped looking for phones ({why.Error})."));
        };
        try
        {
            watcher.Start();
            return await found.Task.WaitAsync(TimeSpan.FromSeconds(3), stop);
        }
        catch (COMException ex)
        {
            throw Failed(ex);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            watcher.Stop();
        }
    }

    public override async Task Connect(CancellationToken stop)
    {
        try
        {
            var device = await BluetoothLEDevice.FromBluetoothAddressAsync(_phone.BluetoothAddress, _phone.BluetoothAddressType).AsTask(stop)
                         ?? throw new IOException("The phone is gone again.");
            _open.Push(device);
            device.ConnectionStatusChanged += (_, _) => { if (device.ConnectionStatus == BluetoothConnectionStatus.Disconnected) Gone(); };

            _session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(stop);
            _open.Push(_session);
            _session.MaintainConnection = true;   // this is what connects

            // Uncached: what a phone offered last time says nothing about now.
            var services = await device.GetGattServicesForUuidAsync(Service, BluetoothCacheMode.Uncached).AsTask(stop);
            foreach (var one in services.Services) _open.Push(one);
            Reached(services.Status, services.Services.Count);

            _toPhone = await Stream(services.Services[0], ToPhone, stop);
            _fromPhone = await Stream(services.Services[0], FromPhone, stop);
            _fromPhone.ValueChanged += (_, came) => Received(came.CharacteristicValue.ToArray());
            Reached(await _fromPhone.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Indicate).AsTask(stop));
            _subscribed = true;
        }
        catch (COMException ex)
        {
            throw Failed(ex);
        }
    }

    private static async Task<GattCharacteristic> Stream(GattDeviceService service, Guid id, CancellationToken stop)
    {
        var found = await service.GetCharacteristicsForUuidAsync(id, BluetoothCacheMode.Uncached).AsTask(stop);
        Reached(found.Status, found.Characteristics.Count);
        return found.Characteristics[0];
    }

    private static void Reached(GattCommunicationStatus status, int found = 1)
    {
        if (status != GattCommunicationStatus.Success || found == 0)
            throw new IOException($"The phone could not be reached ({status}, {found}).");
    }

    public override async Task Send(byte[] bytes, CancellationToken stop)
    {
        try
        {
            foreach (var piece in bytes.Chunk(Math.Min(_session.MaxPduSize - 3, 512)))
                Reached(await _toPhone.WriteValueAsync(piece.AsBuffer(), GattWriteOption.WriteWithResponse).AsTask(stop));
        }
        catch (COMException ex)
        {
            throw Failed(ex);
        }
    }

    /// <summary>What Windows throws when Bluetooth is switched off in between, for one. It has a number and no words.</summary>
    private static IOException Failed(COMException ex) => new($"Bluetooth stopped working on this PC ({ex.HResult:X8}).", ex);

    /// <summary>Unsubscribes first. It is how the phone hears that this is over: Windows keeps the link itself for a while.</summary>
    public override async ValueTask DisposeAsync()
    {
        Gone();
        try
        {
            if (_subscribed)
                await _fromPhone.WriteClientCharacteristicConfigurationDescriptorAsync(
                    GattClientCharacteristicConfigurationDescriptorValue.None).AsTask().WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex) when (ex is COMException or TimeoutException or ObjectDisposedException)
        {
            // The phone is gone already, and then it knows.
        }
        while (_open.TryPop(out var part)) part.Dispose();
    }
}
