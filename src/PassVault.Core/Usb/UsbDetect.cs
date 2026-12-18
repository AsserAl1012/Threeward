namespace PassVault.Core.Usb;

/// <summary>A removable drive we can actually read and write.</summary>
public sealed record UsbStick(string Root, string Label, long FreeBytes)
{
    /// <summary>True if this stick already has a PassVault keyfile and vault on it.</summary>
    public bool IsSetUp => VaultStorage.IsSetUp(Root);

    public override string ToString()
    {
        var label = string.IsNullOrWhiteSpace(Label) ? "no label" : Label;
        return $"{Root}  ({label}, {FreeBytes / 1024 / 1024 / 1024.0:0.0} GB free)";
    }
}

public static class UsbDetect
{
    /// <summary>
    /// Every stick Windows can read - see IsStick. A stick whose filesystem Windows cannot read -
    /// a Linux drive, say - has no drive letter and will not show up here at all.
    /// </summary>
    public static List<UsbStick> Find()
    {
        var sticks = new List<UsbStick>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!IsStick(drive.RootDirectory.FullName, drive.DriveType) || !drive.IsReady) continue;
                var label = OperatingSystem.IsWindows() ? drive.VolumeLabel : Path.GetFileName(drive.Name.TrimEnd('/'));
                sticks.Add(new UsbStick(drive.RootDirectory.FullName, label, drive.AvailableFreeSpace));
            }
            catch (IOException)
            {
                // A drive that vanished or went unreadable between listing and asking. Skip it.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        foreach (var place in ExtraPlaces)
        {
            if (!Directory.Exists(place) || sticks.Any(s => s.Root == place)) continue;

            // DriveInfo refuses a network path (\\nas\share) or a relative one. Uncaught, that stopped
            // the Windows app starting at all.
            long free = 0;
            try { free = new DriveInfo(place).AvailableFreeSpace; }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { }
            sticks.Add(new UsbStick(place, Path.GetFileName(place.TrimEnd('/', '\\')), free));
        }

        return sticks;
    }

    /// <summary>
    /// Folders to treat as a stick as well: a stick mounted somewhere unusual, or a test folder.
    /// Set by PASSVAULT_STICKS - folders separated by ':' on Linux, ';' on Windows.
    /// </summary>
    public static List<string> ExtraPlaces { get; set; } =
        (Environment.GetEnvironmentVariable("PASSVAULT_STICKS") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();

    /// <summary>
    /// Windows says which drives are removable - but an external USB hard drive or SSD says "fixed",
    /// as the disk inside the PC does, and was never offered although it is carried like a stick. So
    /// a fixed drive counts when Windows says it is on USB. Linux does not say which drives are
    /// removable, reliably - but desktops mount USB sticks and drives under /media/you (Ubuntu,
    /// Debian) or /run/media/you (Fedora, Arch), and that is what their file managers show as
    /// removable, so that is what counts here. Except a disc (CD, DVD, an installer's ISO): mounted
    /// there too, it was offered as an empty stick to set up.
    /// </summary>
    public static bool IsStick(string root, DriveType type)
    {
        if (OperatingSystem.IsWindows())
            return type == DriveType.Removable || (type == DriveType.Fixed && IsOnUsb(root));

        var user = Environment.UserName;
        return type != DriveType.CDRom && (root.StartsWith($"/media/{user}/") || root.StartsWith($"/run/media/{user}/"));
    }

    /// <summary>
    /// Whether Windows reaches this drive's disk over USB: IOCTL_STORAGE_QUERY_PROPERTY's bus type,
    /// which needs no admin rights and takes well under a millisecond. Anything it cannot answer
    /// counts as not on USB, so an internal disk is never offered as a stick.
    /// </summary>
    public static bool IsOnUsb(string root)
    {
        if (!OperatingSystem.IsWindows() || root.Length < 2 || root[1] != ':') return false;

        using var volume = CreateFile($@"\\.\{root[..2]}", 0, 3 /* share read and write */, IntPtr.Zero, 3 /* open existing */, 0, IntPtr.Zero);
        if (volume.IsInvalid) return false;

        var query = new int[3];   // StorageDeviceProperty, PropertyStandardQuery, no extra parameters
        var descriptor = new byte[1024];
        return DeviceIoControl(volume, 0x2D1400 /* IOCTL_STORAGE_QUERY_PROPERTY */, query, 12, descriptor, descriptor.Length, out var got, IntPtr.Zero)
               && got >= 32
               && BitConverter.ToInt32(descriptor, 28) == 7;   // STORAGE_DEVICE_DESCRIPTOR.BusType == BusTypeUsb
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(
        string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code, int[] input, int inputSize,
                                               byte[] output, int outputSize, out int returned, IntPtr overlapped);

    /// <summary>The plugged-in stick that has a vault on it, if there is exactly one.</summary>
    public static UsbStick? FindTheSetUpOne()
    {
        var withVault = Find().Where(s => s.IsSetUp).ToList();
        return withVault.Count == 1 ? withVault[0] : null;
    }
}
