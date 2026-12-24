using PassVault.Core.Vault;

namespace PassVault.Core.Usb;

/// <summary>
/// Reading and writing the two files that live on the stick:
/// <c>&lt;drive&gt;\PassVault\keyfile.pvk</c> and <c>&lt;drive&gt;\PassVault\vault.pv</c>
///
/// Everything here works on any folder, so the same code handles a real stick, a stand-in
/// folder in a test, and later the mirror copy kept on each PC.
/// </summary>
public static class VaultStorage
{
    public const string FolderName = "PassVault";
    public const string KeyfileName = "keyfile.pvk";
    public const string VaultName = "vault.pv";

    public static string FolderOn(string root) => Path.Combine(root, FolderName);
    public static string KeyfilePathOn(string root) => Path.Combine(FolderOn(root), KeyfileName);
    public static string VaultPathOn(string root) => Path.Combine(FolderOn(root), VaultName);

    /// <summary>
    /// Only looks - it is asked every two seconds, so it must never finish another app's write.
    /// A copy under .bak counts, for the keyfile as for the vault: a stick pulled out between a
    /// write's two moves has no keyfile.pvk, and was called empty.
    /// </summary>
    public static bool IsSetUp(string root)
        => HasCopy(KeyfilePathOn(root)) && VaultExists(root);

    /// <summary>
    /// Set up a fresh stick: a new vault, a new keyfile, a new 12-word phrase.
    /// The phrase is returned once and never stored - write it down or lose it.
    /// Refuses to run if this stick is already set up.
    /// </summary>
    public static (string Phrase, Keyfile Keyfile) Initialise(string root)
    {
        if (IsSetUp(root))
            throw new InvalidOperationException(
                "This stick is already set up. Setting it up again would throw away the vault on it.");

        // A vault whose keyfile has gone missing is still somebody's vault, and its 12 words
        // still open it. IsSetUp wants both files, so it called this stick empty - and setting
        // it up moved that vault to .bak, where the very next save deleted it.
        if (VaultExists(root))
            throw new InvalidOperationException(
                "This stick already holds a Threeward vault, though its keyfile is missing. Setting it up "
                + "again would throw that vault away - and your 12 words still open it.");

        MakeFolder(root);

        var (file, masterKey, phrase) = VaultFile.Create();
        var keyfile = Keyfile.Create();

        // The keyfile first, the vault last, as Replace stick does. Pulled out in between, the stick has
        // a keyfile and no vault, which counts as empty, so it can simply be set up again. The other way
        // round left a vault with no keyfile, which the check above refused to touch - and its 12 words
        // had never reached the screen.
        WriteFileSafely(KeyfilePathOn(root), keyfile.ToBytes());
        WriteFileSafely(VaultPathOn(root), file);

        Array.Clear(masterKey);
        return (phrase, keyfile);
    }

    /// <summary>
    /// Read the same way as the vault, because it is written the same way. Pulled out between the
    /// two moves, the new keyfile is put in place: Replace stick writes it before the vault, so the
    /// vault beside it is still the old one, the 12 words written down still open it, and a PC set
    /// up before sees a keyfile it does not know and asks to be set up again - no PIN try counted.
    /// </summary>
    public static Keyfile ReadKeyfile(string root)
        => Keyfile.FromBytes(ReadNewestCopy(KeyfilePathOn(root), "There is no Threeward keyfile on this drive."));

    /// <summary>
    /// The folder on a new stick, and on the drive too. Flushing a file waits for the file and for its own folder, but
    /// on FAT not for that folder's place in the one above it: a stick pulled out after its first "Saved" was empty.
    /// </summary>
    internal static void MakeFolder(string root)
    {
        if (Directory.Exists(FolderOn(root))) return;
        Directory.CreateDirectory(FolderOn(root));
        if (OperatingSystem.IsLinux()) sync();
    }

    [System.Runtime.InteropServices.DllImport("libc")] private static extern void sync();

    public static bool VaultExists(string root) => HasCopy(VaultPathOn(root));

    private static bool HasCopy(string path) => File.Exists(path) || File.Exists(path + BackupSuffix);

    /// <summary>
    /// Read the vault. If the stick was pulled out mid-save, the main file can be missing
    /// while the previous copy is still there - so fall back to it rather than failing.
    /// </summary>
    public static byte[] ReadVault(string root)
        => ReadNewestCopy(VaultPathOn(root), "There is no vault on this drive.");

    /// <summary>
    /// Read a file that is only ever written through <see cref="WriteFileSafely"/>, and finish an
    /// interrupted write first.
    /// </summary>
    public static byte[] ReadNewestCopy(string path, string whenMissing)
    {
        FinishInterruptedWrite(path);
        return Read(NewestCopy(path) ?? (File.Exists(path) ? path : throw new FileNotFoundException(whenMissing, path)));
    }

    /// <summary>
    /// Not File.ReadAllBytes. That lets nobody move the file while it reads, which made another app's save fail now
    /// and then, and it is refused itself while another app's save still waits for the drive.
    /// </summary>
    internal static byte[] Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// The file itself, else the one that was about to take its place, else the one before it. An empty one does not
    /// count: up to 1.2.2, a stick pulled out of a Linux PC just after a save could be left with an empty vault.pv and
    /// an empty .bak, and the whole save under .tmp.
    /// </summary>
    internal static string? NewestCopy(string path) =>
        new[] { path, path + TempSuffix, path + BackupSuffix }.FirstOrDefault(copy => new FileInfo(copy) is { Exists: true, Length: > 0 });

    /// <summary>
    /// Pick up where WriteFileSafely was interrupted.
    ///
    /// If the stick was pulled between moving the old file aside and moving the new one into
    /// place, the newest save is sitting there complete, under .tmp. Putting it back is not
    /// just tidiness: falling through to the .bak instead hands back a vault one save older
    /// than this machine has already seen, and the rollback check then accuses the user of
    /// putting an old copy back. Two safety features were fighting each other.
    ///
    /// The .tmp is only ever consulted when the real file is missing, and nothing moves until it
    /// is written in full - so it is complete. A half-written one can only be a very first write
    /// cut short, when there is nothing else to read anyway: this puts the .bak back in place too,
    /// before the next write starts a .tmp.
    /// </summary>
    private static void FinishInterruptedWrite(string path)
    {
        // Asked first, and only an empty file is ever written over: another app can be saving just now. Its new file came in
        // place between two of the looks in NewestCopy, and the .bak went over it.
        bool empty = new FileInfo(path) is { Exists: true, Length: 0 };
        if (NewestCopy(path) is not { } newest || newest == path) return;

        try
        {
            using (File.Open(newest, FileMode.Open, FileAccess.Read, FileShare.None)) { }   // refused while another app still writes it
            Move(newest, path, overwrite: empty);
        }
        catch (IOException) { /* Read-only stick. It still opens where it is. */ }
        catch (UnauthorizedAccessException) { }
    }

    public static void WriteVault(string root, byte[] file) => WriteFileSafely(VaultPathOn(root), file);

    public const string BackupSuffix = ".bak";
    public const string TempSuffix = ".tmp";

    /// <summary>
    /// Where a new vault from Replace stick is written before it moves in. No read ever finishes it:
    /// its 12 words reach the screen only once the move is done, so a vault left here by a cut is one
    /// nobody can open. The old vault under .bak is read instead, and the words written down open it.
    /// </summary>
    public const string NewKeysSuffix = ".new";

    /// <summary>
    /// Never write straight over the vault. Write a new file first, move the old one aside,
    /// then put the new one in place - so pulling the stick out at the wrong moment leaves
    /// you with one good copy instead of half a file.
    ///
    /// Not one rename over the old file: on Windows that is refused whenever anything else has the
    /// file open for a moment - an Explorer window, say. With a test looking at the file over and
    /// over, about one save in nine failed.
    ///
    /// And each step waits until it is on the drive. Without that a write only hands the bytes to the
    /// system, which writes them when it gets round to it - Linux up to half a minute later. "Saved"
    /// was on the screen, the stick was pulled out to lock the vault, and the save was not on it.
    /// </summary>
    public static void WriteFileSafely(string path, byte[] bytes, string tempSuffix = TempSuffix)
    {
        // A .tmp a cut write left complete is the newest copy, so it goes in place first: the write
        // below starts the .tmp again, and cut while it did, a half-written one went in place instead.
        FinishInterruptedWrite(path);

        var temp = path + tempSuffix;
        var backup = path + BackupSuffix;

        // Open until the end, for the last line. Opened again there, it could be busy, and a save that worked would fail.
        using var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete);
        file.Write(bytes);
        file.Flush(flushToDisk: true);

        if (File.Exists(path))
        {
            if (File.Exists(backup)) File.Delete(backup);
            Move(path, backup);
        }

        File.Move(temp, path);
        file.Flush(flushToDisk: true);   // now its new name is on the drive too
    }

    /// <summary>
    /// Give a file its new name. On Linux, wait until that is on the drive before anything else happens: on a FAT stick
    /// it notes a renamed file as empty first, and how long it is only later. Pulled out in between, both the vault and
    /// the copy before it were empty.
    /// </summary>
    private static void Move(string from, string to, bool overwrite = false)
    {
        File.Move(from, to, overwrite);
        if (!OperatingSystem.IsLinux()) return;

        using var moved = File.OpenHandle(to);
        RandomAccess.FlushToDisk(moved);
    }
}
