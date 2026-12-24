using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PassVault.Core.Crypto;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Core.Machine;

/// <summary>
/// machine.pvm - what this one PC knows. It NEVER goes on the stick and NEVER goes in the
/// cloud. Keeping it here is what makes a stolen stick safe: the thief has no blob to test
/// PIN guesses against.
/// </summary>
public sealed class MachineFile
{
    public int FormatVersion { get; set; } = 1;

    /// <summary>Base64, 16 random bytes. Part of what the PIN slot is authenticated against.</summary>
    public string MachineId { get; set; } = "";

    /// <summary>Which vault this machine is set up for.</summary>
    public string VaultId { get; set; } = "";

    /// <summary>Only for the friendly "that is not your stick" message.</summary>
    public string StickShortId { get; set; } = "";

    /// <summary>The master key, locked behind USB secret + this machine's secret + the PIN.</summary>
    public KeySlot PinSlot { get; set; } = new();

    /// <summary>Kept here so the stick cannot dictate how hard the PIN is to attack.</summary>
    public KdfSettings Kdf { get; set; } = KdfSettings.Default;

    /// <summary>A re-key makes this machine's PIN slot useless, so we notice and say so.</summary>
    public int EpochAtEnrolment { get; set; } = 1;

    public int FailedAttempts { get; set; }

    public bool PinDisabled { get; set; }

    public int HighestEpochSeen { get; set; } = 1;
    public long HighestRevisionSeen { get; set; } = 1;

    public DeviceProtection Protection { get; set; }

    /// <summary>
    /// So the unlock screen can open the moment the last digit lands, as it always has. Files
    /// from before longer PINs have no value here, and those PINs are all 4 digits.
    /// </summary>
    public int PinLength { get; set; } = 4;

    /// <summary>
    /// This PC's secret, sealed - see DeviceSecret. Kept in this file, not one of its own, so the
    /// PIN slot and the secret it needs are always written together. As two files, a crash between
    /// the two writes could leave them from two different set-ups, and then no PIN ever opened.
    /// Set-ups from before 1.0.2 have it in device.bin until their first unlock moves it here.
    /// </summary>
    public byte[]? Device { get; set; }
}

public static class MachineStore
{
    public const string FileName = "machine.pvm";
    public const string MirrorVaultName = "vault.pv";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// C:\Users\you\PassVault. Not AppData: the Microsoft Store version of an app has everything it
    /// creates in AppData redirected into a private folder that is deleted on uninstall - and the
    /// spare copy of the vault is exactly what must survive that. Not Documents either: Windows 11
    /// backs Documents up to OneDrive by default. Not roaming, because this belongs to one PC.
    ///
    /// On Linux: ~/.local/share/passvault ($XDG_DATA_HOME), where Linux keeps each program's data.
    /// </summary>
    public static string DefaultFolder => TestFolder ?? (OperatingSystem.IsWindows()
        ? FolderToUse(HomeFolder, OldDefaultFolder)
        : Path.Combine(Known(Environment.SpecialFolder.LocalApplicationData), "threeward"));

    /// <summary>
    /// Debug builds only: PASSVAULT_MACHINE names a folder to use as this PC's folder instead, so a
    /// build from the source can be play-tested without going near the owner's own set-up. The
    /// PIN slot, the spare copy, the licence and, on Windows, config.toml all follow it. A Release
    /// build - the one people install - never looks: a variable left set would make it use another
    /// folder, say "set this PC up" and ask for the 12 words, with the real set-up where it always was.
    /// </summary>
    internal static string? TestFolder
    {
        get
        {
#if DEBUG
            if (Environment.GetEnvironmentVariable("PASSVAULT_MACHINE") is { Length: > 0 } folder) return Path.GetFullPath(folder);
#endif
            return null;
        }
    }

    private static string HomeFolder =>
        Path.Combine(Known(Environment.SpecialFolder.UserProfile), "PassVault");

    /// <summary>Where versions before 1.0.2 kept it.</summary>
    public static string OldDefaultFolder =>
        Path.Combine(Known(Environment.SpecialFolder.LocalApplicationData), "PassVault");

    /// <summary>
    /// A standard folder, whether or not it exists yet. Plain GetFolderPath answers "" for one that
    /// does not - and on a fresh Linux account ~/.local/share may not, which made this PC's folder
    /// the relative path "passvault": machine.pvm written into whatever folder you were in.
    /// </summary>
    public static string Known(Environment.SpecialFolder folder)
        => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    /// <summary>
    /// The new place - unless this PC is still set up in the old one and not in the new: the move
    /// failed because a file was open, or a folder of that name was already there. Asking for the
    /// 12 words then set the PC up a second time, and left the first set-up, the spare copy and
    /// the licence where nothing looks.
    /// </summary>
    public static string FolderToUse(string home, string old)
        => !IsEnrolled(home) && IsEnrolled(old) ? old : home;

    /// <summary>
    /// Move the folder from where older versions kept it, once. Only when there is nothing at
    /// the new place yet - two folders are never merged, because picking wrongly between two
    /// spare copies is worse than leaving the old one where it is.
    /// </summary>
    public static void MoveFromOldPlace(string? oldFolder = null, string? newFolder = null)
    {
        // Linux never had an old place. And a play-test must leave the owner's real folders where they are.
        if (oldFolder is null && (!OperatingSystem.IsWindows() || TestFolder is not null)) return;
        oldFolder ??= OldDefaultFolder;
        newFolder ??= HomeFolder;
        if (!Directory.Exists(oldFolder) || Directory.Exists(newFolder)) return;

        try
        {
            Directory.Move(oldFolder, newFolder);   // same drive, so a rename: all or nothing
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something had a file open. Nothing moved; the next start tries again, and until
            // then FolderToUse keeps using the old folder. Starting up matters more than moving today.
        }
    }

    /// <summary>
    /// This folder holds the PIN slot and the spare copy of the vault. On Linux a new folder is
    /// readable by everyone unless told otherwise, so it is made yours alone - and put right if
    /// it already exists. Windows' profile folder is private already.
    /// </summary>
    public static void CreatePrivateFolder(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
            return;
        }

        const UnixFileMode yoursAlone = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        Directory.CreateDirectory(folder, yoursAlone);
        File.SetUnixFileMode(folder, yoursAlone);
    }

    public static string PathIn(string folder) => Path.Combine(folder, FileName);
    public static string MirrorVaultPathIn(string folder) => Path.Combine(folder, MirrorVaultName);

    /// <summary>
    /// Is this PC set up? Asking only about machine.pvm was a bug: this file is rewritten
    /// twice on every unlock, and if the app dies mid-write the only copy left is the .bak
    /// sitting right next to it. The PC would then claim it had never been set up and ask
    /// for the 12 words, with a perfectly good file one rename away.
    /// </summary>
    public static bool IsEnrolled(string folder)
        => File.Exists(PathIn(folder))
           || File.Exists(PathIn(folder) + VaultStorage.TempSuffix)
           || File.Exists(PathIn(folder) + VaultStorage.BackupSuffix);

    public static MachineFile Read(string folder)
    {
        var path = PathIn(folder);

        foreach (var candidate in new[] { path, path + VaultStorage.TempSuffix, path + VaultStorage.BackupSuffix })
        {
            if (!File.Exists(candidate)) continue;

            try
            {
                var machine = JsonSerializer.Deserialize<MachineFile>(VaultStorage.Read(candidate), Json);
                if (machine is not null) return machine;
            }
            catch (JsonException)
            {
                // Half-written. Try the next copy.
            }
        }

        throw new FileNotFoundException("This machine is not set up for Threeward.", path);
    }

    public static void Write(string folder, MachineFile machine)
    {
        CreatePrivateFolder(folder);
        VaultStorage.WriteFileSafely(PathIn(folder), JsonSerializer.SerializeToUtf8Bytes(machine, Json));
    }

    /// <summary>
    /// The spare copy of the encrypted vault kept on this PC, so a dead stick is not the end.
    ///
    /// Only a later save of the same vault under the same 12 words is written over it. Anything else is put
    /// aside first, because it can be the last copy anywhere of what is in it. "Set up this stick" on a PC
    /// whose own stick had just been lost replaced it with the new, empty vault. And with two PCs and one
    /// lost stick, the new stick made from the older spare copy replaced the newer one on the other PC, and
    /// the passwords only that one had were gone.
    /// </summary>
    /// <param name="madeFrom">
    /// What Replace stick made this vault from, on the PC where it did. All of that is in the new vault, so a
    /// spare copy with no more in it is not put aside: somebody who re-keys because their 12 words were seen
    /// must not be left with a copy those words open.
    /// </param>
    /// <param name="key">What opens this vault, when it came off a stick that may have been saved to elsewhere.</param>
    public static void WriteMirrorVault(string folder, byte[] vault, byte[]? madeFrom = null, byte[]? key = null)
    {
        CreatePrivateFolder(folder);
        if (key is not null && ReadCopy(MirrorVaultPathIn(folder)) is { } spare && HasMore(spare.Vault, vault, key))
            PutAside(folder, MirrorVaultPathIn(folder));
        else
            PutAside(folder, MirrorVaultPathIn(folder), vault, madeFrom);
        VaultStorage.WriteFileSafely(MirrorVaultPathIn(folder), vault);
    }

    /// <summary>
    /// One line of saves: a vault under one set of 12 words. A save carries the recovery slot forward as it is,
    /// a re-key or a new vault makes a new one. The epoch does not tell lines apart: a stick made on one PC
    /// and one made from the copy another PC had put aside are both epoch 2.
    /// </summary>
    private static string Line(VaultHeader header)
        => header.VaultId + string.Concat(header.Slots.Where(s => s.Name == KeyWrap.RecoverySlot).Select(s => s.Salt + s.Blob));

    /// <summary>
    /// Where a copy is put aside - the newest of each line, in a file of its own, so each file belongs to
    /// one set of 12 words and no other copy pushes it out. It is an ordinary vault file: the walk-through for a
    /// lost stick opens it with "Use a backup file instead". Up to 1.2.2 the name came from the VaultId alone.
    /// A file with such a name is left as it is.
    /// </summary>
    public static string KeptSparePathIn(string folder, VaultHeader header)
        => Path.Combine(folder, $"vault-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Line(header))))[..16].ToLowerInvariant()}.pv");

    /// <summary>
    /// Put a copy where nothing writes over it, before something is about to: this PC's spare copy, or the vault on
    /// a stick. Keeps the newest copy per line: an older one never replaces a kept newer one.
    /// </summary>
    /// <param name="unlessIn">Vaults that make it unnecessary, when one is the same file or a later save of its line.</param>
    public static void PutAside(string folder, string path, params byte[]?[] unlessIn)
    {
        if (ReadCopy(path) is not { } copy) return;

        foreach (var vault in unlessIn.OfType<byte[]>())
        {
            var header = VaultFile.ReadHeader(vault);
            if (Line(header) == Line(copy.Header)
                && (header.Revision > copy.Header.Revision || vault.AsSpan().SequenceEqual(copy.Vault))) return;
        }

        var keep = KeptSparePathIn(folder, copy.Header);
        if (ReadCopy(keep) is { } kept && kept.Header.Revision > copy.Header.Revision) return;
        VaultStorage.WriteFileSafely(keep, copy.Vault);
    }

    /// <summary>
    /// Whether a copy put aside here may have something the vault on the stick does not: the same vault, another
    /// line, and as many saves or more. A re-key counts as one, so a new stick is one save ahead of the copy it was
    /// made from. A copy that is just as far was saved once more - or is a new stick's too, with nothing more in it.
    /// One under the same words always may: it is only put aside when it had more in it, or was newer.
    /// </summary>
    public static bool KeptCopyMayHaveMore(string folder, string stickRoot)
        => ReadCopy(VaultStorage.VaultPathOn(stickRoot)) is { Header: var vault }
           && Directory.GetFiles(folder, "vault-*.pv").Any(path => ReadCopy(path) is { Header: var kept }
               && kept.VaultId == vault.VaultId && (Line(kept) == Line(vault) || kept.Revision >= vault.Revision));

    /// <summary>
    /// Whether a copy under the same words has an entry the vault does not, or a later one. A later number does not say the
    /// vault has it all: a save that never reached the stick (up to 1.2.2), then one on another PC, and the two had parted.
    /// </summary>
    private static bool HasMore(byte[] copy, byte[] vault, byte[] key)
    {
        if (!VaultFile.IsAuthentic(copy, key)) return false;   // other words, or damaged

        var there = VaultFile.ReadEntries(vault, key).ToLookup(e => e.Id, e => e.UpdatedAt);
        return VaultFile.ReadEntries(copy, key).Any(e => !there[e.Id].Any(at => at >= e.UpdatedAt));
    }

    /// <summary>A vault file and what it says about itself - or null when there is none, or it is damaged.</summary>
    private static (byte[] Vault, VaultHeader Header)? ReadCopy(string path)
    {
        try
        {
            var vault = VaultStorage.ReadNewestCopy(path, "");
            return (vault, VaultFile.ReadHeader(vault));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether the spare copy is a later save under the same 12 words. Then the words that open this vault open it too.</summary>
    public static bool SpareCopyIsLater(string folder, byte[] vault)
    {
        var header = VaultFile.ReadHeader(vault);
        return ReadCopy(MirrorVaultPathIn(folder)) is { Header: var spare } && Line(spare) == Line(header) && spare.Revision > header.Revision;
    }

    public static bool HasMirrorVault(string folder)
    {
        var path = MirrorVaultPathIn(folder);
        return File.Exists(path)
               || File.Exists(path + VaultStorage.TempSuffix)
               || File.Exists(path + VaultStorage.BackupSuffix);
    }

    /// <summary>
    /// Read the spare copy by the same rules as the stick: finish a write that was interrupted
    /// between its two moves rather than falling back to the .bak, which is a save behind.
    /// </summary>
    public static byte[] ReadMirrorVault(string folder)
        => VaultStorage.ReadNewestCopy(MirrorVaultPathIn(folder), "There is no spare copy of the vault on this machine.");

    /// <summary>Undo the setup on this machine. The vault and the stick are untouched.</summary>
    public static void Forget(string folder)
    {
        foreach (var path in new[] { PathIn(folder), PathIn(folder) + VaultStorage.BackupSuffix,
                                     PathIn(folder) + VaultStorage.TempSuffix })
            if (File.Exists(path)) File.Delete(path);
    }
}
