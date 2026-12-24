using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using PassVault.Core.Crypto;
using PassVault.Core.Model;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Core.Machine;

/// <summary>Where a vault was found, and whether it came off a stick.</summary>
public sealed record VaultSource(byte[] Vault, string Where, bool FromStick);

/// <summary>
/// The things you do when something has gone wrong: your stick was stolen, lost or broken.
///
/// All three end the same way - a brand new stick with brand new keys - so there is one
/// flow, not three.
/// </summary>
public static class Recovery
{
    /// <summary>
    /// Get the newest copy of the vault we can reach: the stick if it is plugged in,
    /// otherwise the spare copy kept on this PC. If both are here, take the newer one -
    /// and the stick's when they are two different vaults.
    /// </summary>
    public static VaultSource FindVault(string folder, string? stickRoot)
    {
        // Either copy can be the broken one - a broken stick is half the reason anyone is here.
        // One that cannot be read is passed over; it used to fail the whole search, and with it
        // a recovery the perfectly good other copy could have done.
        bool damaged = false;

        byte[]? onStick = stickRoot is not null && VaultStorage.IsSetUp(stickRoot)
            ? ReadableOrNull(() => VaultStorage.ReadVault(stickRoot), ref damaged)
            : null;

        byte[]? onPc = MachineStore.HasMirrorVault(folder)
            ? ReadableOrNull(() => MachineStore.ReadMirrorVault(folder), ref damaged)
            : null;

        if (onStick is null && onPc is null)
            throw new UnlockException(damaged
                ? "The vault on the stick and the spare copy on this PC are both damaged. "
                  + "If you have a backup file, restore from that instead."
                : "There is nothing to recover from - no vault on a stick, and no spare copy on this PC. "
                  + "If you have a backup file, restore from that instead.");

        if (onStick is null) return new VaultSource(onPc!, "the spare copy on this PC", false);

        var theStick = $"your stick ({stickRoot})";
        if (onPc is null) return new VaultSource(onStick, theStick, true);

        var stick = VaultFile.ReadHeader(onStick);
        var pc = VaultFile.ReadHeader(onPc);

        // Another vault's epoch and saves mean nothing against this one's. Compared all the same, the spare copy
        // of the other vault was offered as "newer than the stick", and nothing here led to the stick's own.
        if (stick.VaultId != pc.VaultId)
            return new VaultSource(onStick, theStick + ". The spare copy on this PC is of another vault: to use that one, "
                                            + "unplug the stick and start again.", true);

        return VaultFile.IsRollback(stick, pc.Epoch, pc.Revision)
            ? new VaultSource(onPc, "the spare copy on this PC, which is newer than the stick", false)
            : new VaultSource(onStick, theStick, true);
    }

    /// <summary>
    /// A warning when a stick or the spare copy here has a newer copy of the vault the new stick will be made from - or
    /// null. Asked when a backup file is picked, and when the new stick is: that one can be the newest copy itself,
    /// plugged in only then. Without it, everything saved since was quietly not on the new stick.
    /// Other vaults do not count: compared with one, a perfectly good file was called older.
    /// </summary>
    public static string? OlderThanHere(byte[] vault, string folder, IEnumerable<string> stickRoots)
    {
        bool damaged = false;   // no reason to warn
        var from = VaultFile.ReadHeader(vault);
        var newest = stickRoots.Select(root => ReadableOrNull(() => VaultStorage.ReadVault(root), ref damaged))
            .Append(ReadableOrNull(() => MachineStore.ReadMirrorVault(folder), ref damaged))
            .OfType<byte[]>().Select(VaultFile.ReadHeader).Where(h => h.VaultId == from.VaultId).MaxBy(h => (h.Epoch, h.Revision));

        return newest is not null && VaultFile.IsRollback(from, newest.Epoch, newest.Revision)
            ? $"Careful: the new stick will be made from an older copy (epoch {from.Epoch}, save {from.Revision}). This PC can see a "
              + $"newer one (epoch {newest.Epoch}, save {newest.Revision}), and what is only in that will not be on the new stick. "
              + "To use the newer one, start again."
            : null;
    }

    private static byte[]? ReadableOrNull(Func<byte[]> read, ref bool damaged)
    {
        try
        {
            var bytes = read();
            VaultFile.ReadHeader(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;   // Gone since we looked - unplugged, say. Not damage.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            damaged = true;
            return null;
        }
    }

    /// <summary>
    /// Whether these 12 words open this vault. If not, throws the sentence to show. Asked as soon as they are typed:
    /// left to ReplaceStick, wrong ones came out only after the stick and the PIN were chosen, and the Windows
    /// app had no way back to the words from there. Takes a moment - Argon2.
    /// </summary>
    public static void CheckWords(byte[] vault, string phrase)
    {
        var masterKey = Enrolment.OpenWithPhraseOrExplain(vault, phrase);
        bool opens = VaultFile.IsAuthentic(vault, masterKey);
        CryptographicOperations.ZeroMemory(masterKey);
        if (!opens) throw new UnlockException(KeyWrap.DamagedVault);
    }

    /// <summary>
    /// Mint a brand new master key, USB secret and 12-word phrase onto a stick, and move the
    /// vault to the next epoch. Nothing that knew the old keys - the old stick, the old words,
    /// a PC set up against them - opens what is saved from then on.
    ///
    /// It does not reach the old copy that is still on the old stick: the old words go on opening
    /// that on any PC, and so does the PIN on a PC not yet set up again. Both walk-throughs say so.
    /// They once called the old stick "a dead key", which was a promise nothing kept.
    ///
    /// Returns the new vault bytes, the new phrase to write down, and everything that was in
    /// the vault when the old stick went missing, because those passwords should be changed.
    /// </summary>
    /// <param name="folder">This PC's own folder, for the copies the old words open - see below.</param>
    public static (byte[] Vault, string NewPhrase, List<Entry> ToChange) ReplaceStick(
        string folder, byte[] currentVault, string oldPhrase, string newStickRoot)
    {
        if (!Directory.Exists(newStickRoot))
            throw new UnlockException($"{newStickRoot} is not there. Plug the new stick in first.");

        var header = VaultFile.ReadHeader(currentVault);

        // Never write over somebody else's vault. Writing onto the same vault's stick is
        // fine - that is just re-keying in place. A vault whose keyfile is gone counts: its
        // 12 words still open it. Asking IsSetUp, which wants both files, wrote over it.
        // An empty file is nobody's.
        if (VaultStorage.NewestCopy(VaultStorage.VaultPathOn(newStickRoot)) is not null)
        {
            bool damaged = false;
            if (ReadableOrNull(() => VaultStorage.ReadVault(newStickRoot), ref damaged) is not { } there)
                throw new UnlockException(
                    $"The vault on {newStickRoot} is damaged, so Threeward cannot tell whose it is. Use another stick, or "
                    + $"move the folder {VaultStorage.FolderName} off this one first.");
            if (VaultFile.ReadHeader(there).VaultId != header.VaultId)
                throw new UnlockException(
                    $"{newStickRoot} already holds a different Threeward vault. Use an empty stick so nothing is lost.");
        }

        var oldMasterKey = Enrolment.OpenWithPhraseOrExplain(currentVault, oldPhrase);

        try
        {
            var (fresh, newMasterKey, newPhrase) = VaultFile.ReKey(currentVault, oldMasterKey);

            try
            {
                var toChange = VaultFile.ReadEntries(fresh, newMasterKey)
                    .Where(e => !e.Deleted)
                    .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // First this PC gets a spare copy of what the new vault is made from. Should the power go before the
                // new words are on the screen, the old ones still open that. And what the stick holds is put aside if
                // it has more in it: a stick saved to on another PC lost those saves when an older copy went onto it.
                // A later spare copy stays: should the stick fail now, that is the one to start again from.
                if (!MachineStore.SpareCopyIsLater(folder, currentVault)) MachineStore.WriteMirrorVault(folder, currentVault);
                MachineStore.PutAside(folder, VaultStorage.VaultPathOn(newStickRoot), currentVault);

                // The keyfile first, the vault last. Stopped in between - the stick pulled - the vault is
                // still the old one, and the 12 words already written down still open it; a PC set up
                // before sees the keyfile changed and asks to be set up again. The other way round left
                // a new vault behind, under new words that never reached the screen. The vault goes in
                // under a name no read finishes: stopped between its own two moves, the old one is read.
                VaultStorage.MakeFolder(newStickRoot);
                VaultStorage.WriteFileSafely(VaultStorage.KeyfilePathOn(newStickRoot), Keyfile.Create().ToBytes());
                VaultStorage.WriteFileSafely(VaultStorage.VaultPathOn(newStickRoot), fresh, VaultStorage.NewKeysSuffix);

                return (fresh, newPhrase, toChange);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(newMasterKey);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldMasterKey);
        }
    }

    /// <summary>
    /// Write a spare copy of the encrypted vault somewhere the user chooses. This file plus
    /// the 12 words is a complete recovery - it needs no stick and no PC. It is safe to keep
    /// in a cloud folder because it is encrypted, but do NOT copy the whole stick there:
    /// that hands over the USB secret as well.
    /// </summary>
    public static void ExportBackup(byte[] vault, string path)
    {
        using var file = File.Create(path);
        file.Write(vault);
        file.Flush(flushToDisk: true);   // it may well go onto another stick, that is pulled out next
    }

    public static string SuggestBackupName(byte[] vault, DateTime today)
    {
        var header = VaultFile.ReadHeader(vault);
        return string.Create(CultureInfo.InvariantCulture,
            $"threeward-backup-{today:yyyy-MM-dd}-epoch{header.Epoch}-rev{header.Revision}.pv");
    }

    /// <summary>
    /// Read a backup file back. Only checks that it really is a vault and that the phrase
    /// opens it - restoring it onto a stick is <see cref="ReplaceStick"/>.
    /// </summary>
    public static byte[] OpenBackup(string path, string phrase)
    {
        if (!File.Exists(path)) throw new UnlockException($"There is no file at {path}.");

        byte[] vault;
        try
        {
            vault = File.ReadAllBytes(path);
            VaultFile.ReadHeader(vault);
        }
        catch (InvalidDataException)
        {
            throw new UnlockException("That file is not a Threeward backup.");
        }

        CheckWords(vault, phrase);
        return vault;
    }
}
