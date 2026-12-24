using System.Diagnostics;
using System.Security.Cryptography;
using PassVault.Core.Crypto;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Core.Machine;

/// <summary>What the start screen should offer.</summary>
public enum Situation { NoStick, NewStick, SetUpThisPc, SetupDamaged, Rekeyed, PinOff, Pin }

/// <param name="OtherStick">A second stick with a vault on it - the screen says which one is in use.</param>
public sealed record Arrival(Situation Situation, UsbStick? Stick, UsbStick? OtherStick = null,
                             int PinLength = 4, int FailedAttempts = 0);

/// <summary>
/// This PC's own secret can never be opened here again: the chip was cleared, the board replaced,
/// or the secret is damaged. Only setting the PC up again with the 12 words helps.
/// </summary>
public sealed class ChipLostException(Exception inner) : Exception(
    "This PC's own secret can no longer be opened - its chip was cleared, or this is another PC. "
    + "Type your 12 words to set it up again.", inner);

/// <summary>
/// The way into a vault, worked out once for every front end - the terminal app and the Linux
/// window app. Each had its own copy of these rules, and each copy missed some: the re-keyed
/// stick, the second stick, which failures mean "set this PC up again".
/// </summary>
public static class Unlocker
{
    /// <summary>What is plugged in, and how this PC is set up. Throws IOException when this PC's file is busy - look again shortly.</summary>
    /// <param name="sticks">Tests pass their own, so a real stick plugged into the PC never comes into it.</param>
    public static Arrival Look(string folder, List<UsbStick>? sticks = null)
    {
        sticks ??= UsbDetect.Find();
        var setUp = sticks.Where(s => s.IsSetUp).ToList();
        if (setUp.Count == 0)
            return new(sticks.Count > 0 ? Situation.NewStick : Situation.NoStick, sticks.FirstOrDefault());

        var (stick, other) = (setUp[0], setUp.Count > 1 ? setUp[1] : null);
        if (!MachineStore.IsEnrolled(folder)) return new(Situation.SetUpThisPc, stick, other);

        MachineFile machine;
        try
        {
            machine = MachineStore.Read(folder);
        }
        catch (FileNotFoundException)
        {
            return new(Situation.SetupDamaged, stick, other);   // there, but no copy of it can be read
        }

        if (RekeyedSinceSetUp(stick.Root, machine)) return new(Situation.Rekeyed, stick, other);
        // A PIN slot that cannot even be read: no PIN opens it, so a PIN box was a dead end that
        // only the 12 words got past, and set-up was never offered. No try is counted for it.
        if (!KeyWrap.CanTry(machine.PinSlot, KeyWrap.PinSlot, machine.Kdf)) return new(Situation.SetupDamaged, stick, other);
        if (machine.PinDisabled) return new(Situation.PinOff, stick, other);
        return new(Situation.Pin, stick, other, machine.PinLength, machine.FailedAttempts);
    }

    /// <summary>
    /// How long to wait before the next PIN try, after earlier wrong ones. Null when this PC's file
    /// cannot be read just now - forgotten from a terminal, or mid-save - so look again instead.
    /// </summary>
    public static TimeSpan? WaitBeforeTry(string folder)
    {
        try
        {
            return Enrolment.DelayBeforeNextTry(MachineStore.Read(folder).FailedAttempts);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether wrong PINs have switched the PIN off - false when this PC's file cannot be read.</summary>
    public static bool PinSwitchedOff(string folder)
    {
        try
        {
            return MachineStore.IsEnrolled(folder) && MachineStore.Read(folder).PinDisabled;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// The daily unlock - the chip checks the PIN. Throws UnlockException for a wrong PIN or a stick
    /// problem (with the sentence to show), ChipUnavailableException when the chip cannot be reached
    /// (no try spent), and ChipLostException only when this PC's own secret will never open again.
    /// </summary>
    public static byte[] WithPin(string folder, string stickRoot, string pin)
    {
        var key = Enrolment.UnlockWithPin(folder, stickRoot, pin, typed =>
        {
            try
            {
                return DeviceSecret.Open(folder, typed).Secret;
            }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or CryptographicException)
            {
                // Only what the chip's own step throws means the secret is gone. A vault from a newer
                // version, a missing tool - those were once all read as "chip cleared, set up again",
                // and setting up again then failed the same way, round and round.
                throw new ChipLostException(ex);
            }
        }).MasterKey;

        DeviceSecret.UpgradeIfOld(folder, pin);
        return key;
    }

    /// <summary>Set this PC up against a stick that has a vault: the 12 words once, then a PIN.</summary>
    /// <param name="madeFrom">What Replace stick just made this stick's vault from - see MachineStore.WriteMirrorVault.</param>
    public static (byte[] MasterKey, DeviceProtection Protection) SetUpThisPc(
        string folder, string stickRoot, string phrase, string pin, byte[]? madeFrom = null)
    {
        var device = DeviceSecret.Create(pin);
        return (Enrolment.Enrol(folder, stickRoot, phrase, pin, device.Secret, device.Protection, device.Sealed, madeFrom).MasterKey,
                device.Protection);
    }

    /// <summary>What the user should know about how well this PC guards the PIN - or null when nothing.</summary>
    public static string? Weakness(DeviceProtection protection)
    {
        if (protection != DeviceProtection.Tpm)
            return "No TPM chip checks your PIN on this PC - its secret is only as safe as your files. That is weaker.";
        if (OperatingSystem.IsLinux() && LinuxChip.LockoutCanBeReset())
            return "This PC's chip has no lockout password, so someone who boots another system on this PC could wipe "
                   + "its count of wrong PINs. A PIN of 6 or more digits protects you far better.";
        return null;
    }

    /// <summary>
    /// What to say once the vault is open, or null for nothing: that a copy this PC put aside may have more in it (see
    /// MachineStore.WriteMirrorVault), then how well this PC guards the PIN. The help page has the words in quotes.
    /// It is not sure that something is missing, so this does not say it is.
    /// </summary>
    public static string? Notice(string folder, string stickRoot, string? weakness)
        => MachineStore.KeptCopyMayHaveMore(folder, stickRoot)
            ? $"This PC kept another copy of this vault. If something is missing here, read \"Passwords are missing\" on the help page. {weakness}".TrimEnd()
            : weakness;

    /// <summary>
    /// A re-key on another PC leaves this PC's PIN slot fitting keys that no longer exist. Unnoticed,
    /// the PIN said "set this machine up again" on every try and nothing offered set-up. So does a
    /// re-key cut short after its new keyfile was written: the vault is the old one, the keyfile is not.
    /// The Windows app asks this too.
    /// </summary>
    public static bool RekeyedSinceSetUp(string stickRoot, MachineFile machine)
        => Peek(stickRoot, header => header.VaultId == machine.VaultId
               && (header.Epoch > machine.EpochAtEnrolment
                   || Keyfile.FromBytes(VaultStorage.Read(VaultStorage.KeyfilePathOn(stickRoot))).ShortId != machine.StickShortId));

    /// <summary>The crest of the vault on a stick. Null when there is no vault that can be read.</summary>
    public static Crest? CrestOn(string stickRoot) => Peek(stickRoot, header => Crest.Of(header.VaultId));

    /// <summary>
    /// A look at the plain part of the vault on a stick, for the screens that look every two seconds.
    /// Reads and nothing else: ReadVault and ReadKeyfile also finish a write left half-done, and asked
    /// every two seconds that finished another app's save in the middle of it, which that app then
    /// reported as failed although the stick held it.
    /// It looks at the copy that a read opens. With no vault.pv - a re-key cut between its vault's two
    /// moves - that is the one under .bak. Without it this said "not re-keyed", and the PIN box stayed up
    /// while every try said "set this PC up again".
    /// </summary>
    private static T? Peek<T>(string stickRoot, Func<VaultHeader, T> look)
    {
        try
        {
            return VaultStorage.NewestCopy(VaultStorage.VaultPathOn(stickRoot)) is { } path ? look(VaultFile.ReadHeader(VaultStorage.Read(path))) : default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                       or System.Text.Json.JsonException)
        {
            return default;   // the unlock itself will say what is wrong with it
        }
    }
}

/// <summary>Whether this desktop session's screen is locked - for lock.when_screen_locks.</summary>
public static class ScreenLock
{
    /// <summary>
    /// GNOME and KDE tell logind when they lock the screen (its LockedHint). Asked of the user's
    /// desktop session - the one with the display - not of whatever session started PassVault: one
    /// started from an SSH or script session watched that, and the vault stayed open behind a locked
    /// screen. With no desktop at all this is false. Asked every couple of seconds while a vault is open.
    /// </summary>
    public static bool IsLocked()
    {
        if (!OperatingSystem.IsLinux()) return false;
        _desktop ??= Loginctl("show-user", Environment.UserName, "-p", "Display", "--value") is { Length: > 0 } display ? display
                   : Environment.GetEnvironmentVariable("XDG_SESSION_ID") ?? "";
        return _desktop.Length > 0 && Loginctl("show-session", _desktop, "-p", "LockedHint", "--value") == "yes";
    }

    private static string? _desktop;

    private static string Loginctl(params string[] args)
    {
        try
        {
            using var loginctl = Process.Start(new ProcessStartInfo("loginctl", args) { RedirectStandardOutput = true, RedirectStandardError = true })!;
            var said = loginctl.StandardOutput.ReadToEnd();
            loginctl.WaitForExit(2000);
            return said.Trim();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "";   // no loginctl: not a systemd desktop
        }
    }
}
