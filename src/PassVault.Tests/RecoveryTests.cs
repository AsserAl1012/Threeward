using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Crypto;
using PassVault.Core.Machine;
using PassVault.Core.Model;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Tests;

public class RecoveryTests : IDisposable
{
    private readonly string _oldStick = NewFolder("old");
    private readonly string _newStick = NewFolder("new");
    private readonly string _pc = NewFolder("pc");
    private readonly string _otherPc = NewFolder("otherpc");
    private readonly byte[] _deviceSecret = RandomNumberGenerator.GetBytes(32);
    private readonly string _phrase;

    private const string Pin = "4821";

    public RecoveryTests()
    {
        (_phrase, _) = VaultStorage.Initialise(_oldStick);

        // A vault with something in it, and this PC set up against it.
        var (_, masterKey) = Enrolment.Enrol(_pc, _oldStick, _phrase, Pin, _deviceSecret, DeviceProtection.Tpm);
        var saved = VaultFile.Save(VaultStorage.ReadVault(_oldStick), masterKey,
        [
            new Entry { Name = "bank.com", Password = "old-bank-password" },
            new Entry { Name = "mail.com", Password = "old-mail-password" },
        ]);
        VaultStorage.WriteVault(_oldStick, saved);
        MachineStore.WriteMirrorVault(_pc, saved);
    }

    public void Dispose()
    {
        foreach (var folder in new[] { _oldStick, _newStick, _pc, _otherPc })
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static string NewFolder(string tag)
    {
        var path = Path.Combine(Path.GetTempPath(), $"pv-{tag}-{Guid.NewGuid().ToString("N")[..8]}");
        Directory.CreateDirectory(path);
        return path;
    }

    // ---- finding a vault to recover from ----

    [Fact]
    public void The_stick_is_used_when_it_is_plugged_in()
    {
        var found = Recovery.FindVault(_pc, _oldStick);

        Assert.True(found.FromStick);
        Assert.Contains(_oldStick, found.Where);
    }

    [Fact]
    public void The_spare_copy_is_used_when_the_stick_is_gone()
    {
        var found = Recovery.FindVault(_pc, stickRoot: null);

        Assert.False(found.FromStick);
        Assert.Contains("spare copy", found.Where);
        Assert.NotNull(VaultFile.UnlockWithPhrase(found.Vault, _phrase));
    }

    [Fact]
    public void The_newer_of_the_two_wins()
    {
        // Save once more to the PC only, so the spare copy is ahead of the stick.
        var masterKey = VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_oldStick), _phrase);
        var newer = VaultFile.Save(VaultStorage.ReadVault(_oldStick), masterKey, [new Entry { Name = "newer.com" }]);
        MachineStore.WriteMirrorVault(_pc, newer);

        var found = Recovery.FindVault(_pc, _oldStick);

        Assert.False(found.FromStick);
        Assert.Equal(VaultFile.ReadHeader(newer).Revision, VaultFile.ReadHeader(found.Vault).Revision);
    }

    /// <summary>
    /// The other vault has fewer saves than the one here. That made its stick look older than the spare copy,
    /// which was then offered instead, and there was no way to get at the stick's.
    /// </summary>
    [Fact]
    public void A_stick_with_another_vault_is_offered_and_the_spare_copy_is_mentioned()
    {
        VaultStorage.Initialise(_newStick);

        var found = Recovery.FindVault(_pc, _newStick);

        Assert.True(found.FromStick);
        Assert.Equal(VaultStorage.ReadVault(_newStick), found.Vault);
        Assert.Contains("of another vault: to use that one, unplug the stick", found.Where);
    }

    [Fact]
    public void A_damaged_stick_does_not_stop_recovery_from_the_spare_copy()
    {
        File.WriteAllBytes(VaultStorage.VaultPathOn(_oldStick), new byte[900]);

        var found = Recovery.FindVault(_pc, _oldStick);

        Assert.False(found.FromStick);
        Assert.NotNull(VaultFile.UnlockWithPhrase(found.Vault, _phrase));
    }

    [Fact]
    public void Nothing_anywhere_says_so_plainly()
    {
        var emptyPc = NewFolder("bare");
        try
        {
            var error = Assert.Throws<UnlockException>(() => Recovery.FindVault(emptyPc, stickRoot: null));
            Assert.Contains("nothing to recover from", error.Message);
        }
        finally
        {
            Directory.Delete(emptyPc, recursive: true);
        }
    }

    // ---- replacing a stolen stick ----

    [Fact]
    public void Replacing_a_stick_keeps_the_credentials()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;

        var (fresh, newPhrase, toChange) = Recovery.ReplaceStick(_pc, vault, _phrase, _newStick);

        Assert.True(VaultStorage.IsSetUp(_newStick));
        var entries = VaultFile.ReadEntries(fresh, VaultFile.UnlockWithPhrase(fresh, newPhrase));
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Name == "bank.com");
        Assert.Equal(2, toChange.Count);
    }

    [Fact]
    public void The_old_phrase_and_the_old_stick_do_not_fit_the_new_one()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        var oldKeyfile = VaultStorage.ReadKeyfile(_oldStick);

        var (fresh, newPhrase, _) = Recovery.ReplaceStick(_pc, vault, _phrase, _newStick);

        Assert.NotEqual(_phrase, newPhrase);
        Assert.ThrowsAny<CryptographicException>(() => VaultFile.UnlockWithPhrase(fresh, _phrase));

        // The new stick carries a brand new USB secret.
        var newKeyfile = VaultStorage.ReadKeyfile(_newStick);
        Assert.False(oldKeyfile.IsSameStick(newKeyfile));
        Assert.NotEqual(oldKeyfile.UsbSecret, newKeyfile.UsbSecret);
    }

    /// <summary>
    /// What both walk-throughs say about the old stick. "A dead key from this moment" was not true: the old copy
    /// on it still opens, with the old words and with the PIN on a PC that is still set up for it.
    /// </summary>
    [Fact]
    public void The_old_stick_still_opens_its_old_copy_except_on_a_pc_set_up_with_the_new_one()
    {
        SetUp(_otherPc, _oldStick, _phrase);
        var newPhrase = MakeNewStick(_pc, MachineStore.ReadMirrorVault(_pc), _phrase);

        Assert.True(Opens(VaultStorage.ReadVault(_oldStick), _phrase));
        Assert.NotNull(Enrolment.UnlockWithPin(_otherPc, _oldStick, Pin, _deviceSecret).MasterKey);

        SetUp(_otherPc, _newStick, newPhrase);
        foreach (var pc in new[] { _pc, _otherPc })
            Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(pc, _oldStick, Pin, _deviceSecret));
    }

    [Fact]
    public void Replacing_a_stick_moves_to_the_next_epoch()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        var before = VaultFile.ReadHeader(vault).Epoch;

        var (fresh, _, _) = Recovery.ReplaceStick(_pc, vault, _phrase, _newStick);

        Assert.Equal(before + 1, VaultFile.ReadHeader(fresh).Epoch);
    }

    [Fact]
    public void The_old_pin_stops_working_until_the_pc_is_set_up_again()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        var (_, newPhrase, _) = Recovery.ReplaceStick(_pc, vault, _phrase, _newStick);

        // The PC still holds the old epoch's PIN slot, so it must refuse and say why.
        var error = Assert.Throws<UnlockException>(
            () => Enrolment.UnlockWithPin(_pc, _newStick, Pin, _deviceSecret));
        Assert.Contains("re-keyed", error.Message);

        // Setting the PC up again against the new stick fixes it.
        Enrolment.Enrol(_pc, _newStick, newPhrase, "1357", _deviceSecret, DeviceProtection.Tpm);
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _newStick, "1357", _deviceSecret).MasterKey);
    }

    [Fact]
    public void It_refuses_to_write_over_somebody_elses_vault()
    {
        VaultStorage.Initialise(_newStick);   // a different vault already living there
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;

        var error = Assert.Throws<UnlockException>(() => Recovery.ReplaceStick(_pc, vault, _phrase, _newStick));

        Assert.Contains("already holds a different Threeward vault", error.Message);
    }

    /// <summary>A vault whose keyfile is gone is still somebody's vault, and its 12 words still open it.</summary>
    [Fact]
    public void It_refuses_to_write_over_somebody_elses_vault_with_no_keyfile()
    {
        VaultStorage.Initialise(_newStick);
        File.Delete(VaultStorage.KeyfilePathOn(_newStick));
        var theirs = VaultStorage.ReadVault(_newStick);
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;

        var error = Assert.Throws<UnlockException>(() => Recovery.ReplaceStick(_pc, vault, _phrase, _newStick));

        Assert.Contains("already holds a different Threeward vault", error.Message);
        Assert.Equal(theirs, VaultStorage.ReadVault(_newStick));
    }

    /// <summary>
    /// A stick with a broken vault is what brings people here, and the PC still has a good copy. Chosen as the new stick,
    /// it was refused at the last step with "That is not a Threeward file" - also when its files were only empty.
    /// </summary>
    [Fact]
    public void A_damaged_vault_on_the_chosen_stick_says_what_to_do_and_an_empty_one_is_in_nobodys_way()
    {
        var (vault, path) = (MachineStore.ReadMirrorVault(_pc), VaultStorage.VaultPathOn(_oldStick));
        File.WriteAllText(path, "no vault at all");

        var error = Assert.Throws<UnlockException>(() => Recovery.ReplaceStick(_pc, vault, _phrase, _oldStick));
        Assert.Contains("move the folder PassVault off this one first", error.Message);

        File.WriteAllBytes(path, []);
        File.Delete(path + VaultStorage.BackupSuffix);
        var newPhrase = Recovery.ReplaceStick(_pc, vault, _phrase, _oldStick).NewPhrase;
        Assert.True(Opens(VaultStorage.ReadVault(_oldStick), newPhrase));
    }

    [Fact]
    public void Re_keying_onto_the_same_stick_is_allowed()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;

        var (fresh, newPhrase, _) = Recovery.ReplaceStick(_pc, vault, _phrase, _oldStick);

        Assert.NotNull(VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_oldStick), newPhrase));
        Assert.Equal(2, VaultFile.ReadHeader(fresh).Epoch);
    }

    /// <summary>
    /// The stick pulled after the new keyfile, before the new vault. The right PIN used to come back
    /// "Wrong PIN", each try counted, until the PIN switched itself off - and only the old words,
    /// the ones written down, can open that vault.
    /// </summary>
    [Fact]
    public void A_re_key_cut_short_after_the_keyfile_asks_for_set_up_with_the_old_words()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        Directory.CreateDirectory(VaultStorage.VaultPathOn(_oldStick) + VaultStorage.NewKeysSuffix);   // the new vault cannot land

        var failed = Record.Exception(() => Recovery.ReplaceStick(_pc, vault, _phrase, _oldStick));
        Assert.True(failed is IOException or UnauthorizedAccessException, failed?.ToString());

        for (int i = 0; i < Enrolment.MaxAttempts; i++)
        {
            var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret));
            Assert.Equal(Enrolment.Rekeyed, error.Message);
        }
        var machine = MachineStore.Read(_pc);
        Assert.Equal((0, false), (machine.FailedAttempts, machine.PinDisabled));
        Assert.Equal(Situation.Rekeyed, Unlocker.Look(_pc, [new UsbStick(_oldStick, "old", 0)]).Situation);

        // The old words open it, and set this PC up again.
        Assert.NotNull(Enrolment.UnlockWithPhrase(_pc, _oldStick, _phrase));
        Enrolment.Enrol(_pc, _oldStick, _phrase, Pin, _deviceSecret, DeviceProtection.Tpm);
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret).MasterKey);
    }

    /// <summary>
    /// The same, pulled out between the keyfile's own two moves - the stick used to look empty. The new
    /// keyfile is put in place and it goes as above, except that the first PIN try is what finds out:
    /// the two-second look must not finish another app's write. That try is not counted.
    /// </summary>
    [Fact]
    public void A_re_key_cut_between_the_keyfiles_two_moves_asks_for_set_up_too()
    {
        var keyfile = VaultStorage.KeyfilePathOn(_oldStick);
        File.WriteAllBytes(keyfile + VaultStorage.TempSuffix, Keyfile.Create().ToBytes());
        File.Move(keyfile, keyfile + VaultStorage.BackupSuffix);
        List<UsbStick> sticks = [new UsbStick(_oldStick, "old", 0)];

        Assert.Equal(Situation.Pin, Unlocker.Look(_pc, sticks).Situation);
        Assert.False(File.Exists(keyfile));

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret));
        Assert.Equal(Enrolment.Rekeyed, error.Message);
        Assert.Equal(0, MachineStore.Read(_pc).FailedAttempts);
        Assert.Equal(Situation.Rekeyed, Unlocker.Look(_pc, sticks).Situation);

        Enrolment.Enrol(_pc, _oldStick, _phrase, Pin, _deviceSecret, DeviceProtection.Tpm);
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret).MasterKey);
    }

    /// <summary>
    /// Pulled out between the new vault's own two moves: the old vault under .bak, the new one beside it
    /// under words that never reached the screen. That one used to be put in place, and the words
    /// written down no longer opened the stick.
    /// </summary>
    [Fact]
    public void A_re_key_cut_between_the_vaults_two_moves_still_opens_with_the_old_words()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        var path = VaultStorage.VaultPathOn(_oldStick);
        VaultStorage.WriteFileSafely(VaultStorage.KeyfilePathOn(_oldStick), Keyfile.Create().ToBytes());
        File.WriteAllBytes(path + VaultStorage.NewKeysSuffix, VaultFile.ReKey(vault, VaultFile.UnlockWithPhrase(vault, _phrase)).File);
        File.Move(path, path + VaultStorage.BackupSuffix, overwrite: true);

        Assert.Equal(Situation.Rekeyed, Unlocker.Look(_pc, [new UsbStick(_oldStick, "old", 0)]).Situation);
        Assert.NotNull(Enrolment.UnlockWithPhrase(_pc, _oldStick, _phrase));

        var (_, newPhrase, _) = Recovery.ReplaceStick(_pc, Recovery.FindVault(_pc, _oldStick).Vault, _phrase, _oldStick);
        Assert.NotNull(VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_oldStick), newPhrase));
    }

    [Fact]
    public void A_re_key_that_cannot_write_the_keyfile_changes_nothing()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        Directory.CreateDirectory(VaultStorage.KeyfilePathOn(_oldStick) + VaultStorage.TempSuffix);   // the new keyfile cannot land

        var failed = Record.Exception(() => Recovery.ReplaceStick(_pc, vault, _phrase, _oldStick));
        Assert.True(failed is IOException or UnauthorizedAccessException, failed?.ToString());

        Assert.NotNull(VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_oldStick), _phrase));
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret).MasterKey);
    }

    /// <summary>
    /// The recovery screens show the message as it comes. A damaged slot used to show .NET's own
    /// words - "The input is not a valid Base-64 string..." - and the words must change nothing.
    /// </summary>
    [Theory, MemberData(nameof(MachineTests.SlotDamage), MemberType = typeof(MachineTests))]
    public void A_damaged_key_slot_in_the_vault_says_the_file_is_damaged(string how)
    {
        var vault = VaultStorage.ReadVault(_oldStick);
        var damaged = MachineTests.Damage(vault, VaultFile.ReadHeader(vault).Slots.Single(), how);
        VaultStorage.WriteVault(_oldStick, damaged);
        var machine = MachineStore.Read(_pc);
        machine.FailedAttempts = 3;
        MachineStore.Write(_pc, machine);

        var error = Assert.Throws<InvalidDataException>(() => Recovery.ReplaceStick(_pc, damaged, _phrase, _newStick));
        Assert.Equal(KeyWrap.DamagedVault, error.Message);
        Assert.False(VaultStorage.IsSetUp(_newStick));

        Assert.Equal(KeyWrap.DamagedVault, Assert.Throws<InvalidDataException>(() => Enrolment.UnlockWithPhrase(_pc, _oldStick, _phrase)).Message);
        Assert.Equal(3, MachineStore.Read(_pc).FailedAttempts);
    }

    [Fact]
    public void The_wrong_phrase_changes_nothing()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;

        Assert.Throws<UnlockException>(
            () => Recovery.ReplaceStick(_pc, vault, PassVault.Core.Crypto.Mnemonic.Generate(), _newStick));

        Assert.False(VaultStorage.IsSetUp(_newStick));
    }

    /// <summary>
    /// Both walk-throughs ask this as soon as the words are typed. Left to ReplaceStick, wrong ones came out only
    /// after the stick and the PIN were chosen - and so did a file damaged past its header, in .NET's own words.
    /// </summary>
    [Fact]
    public void The_words_are_checked_before_a_stick_is_asked_for()
    {
        var vault = VaultStorage.ReadVault(_oldStick);
        Recovery.CheckWords(vault, _phrase);

        var wrong = Assert.Throws<UnlockException>(() => Recovery.CheckWords(vault, Mnemonic.Generate()));
        Assert.Contains("do not open this vault", wrong.Message);

        vault[^1] ^= 1;
        Assert.Equal(KeyWrap.DamagedVault, Assert.Throws<UnlockException>(() => Recovery.CheckWords(vault, _phrase)).Message);
    }

    // ---- two PCs, one lost stick ----

    private void SetUp(string pc, string stick, string phrase)
        => Enrolment.Enrol(pc, stick, phrase, Pin, _deviceSecret, DeviceProtection.Tpm);

    /// <summary>One more credential, saved on this stick from this PC.</summary>
    private static void Add(string pc, string stick, string phrase, string name)
    {
        var vault = VaultStorage.ReadVault(stick);
        var key = VaultFile.UnlockWithPhrase(vault, phrase);
        Enrolment.SaveVault(pc, stick, VaultFile.Save(vault, key, [.. VaultFile.ReadEntries(vault, key), new Entry { Name = name }]));
    }

    /// <summary>The walk-through on this PC, and two days of opening the vault with the PIN after it. Returns the new words.</summary>
    private string MakeNewStick(string pc, byte[] from, string phrase)
    {
        var newPhrase = Recovery.ReplaceStick(pc, from, phrase, _newStick).NewPhrase;
        Enrolment.Enrol(pc, _newStick, newPhrase, Pin, _deviceSecret, DeviceProtection.Tpm, madeFrom: from);
        OpenTwice(pc);
        return newPhrase;
    }

    /// <summary>Every unlock writes the spare copy again. After two, the copy that was there first is not under .bak either.</summary>
    private void OpenTwice(string pc)
    {
        for (int i = 0; i < 2; i++) Enrolment.UnlockWithPin(pc, _newStick, Pin, _deviceSecret);
    }

    private static List<byte[]> PutAside(string pc) => Directory.GetFiles(pc, "vault-*.pv").Select(File.ReadAllBytes).ToList();

    private static List<string> Names(byte[] vault, string phrase)
        => VaultFile.ReadEntries(vault, VaultFile.UnlockWithPhrase(vault, phrase)).Select(e => e.Name).ToList();

    private static bool Opens(byte[] vault, string phrase)
        => Record.Exception(() => VaultFile.UnlockWithPhrase(vault, phrase)) is null;

    /// <summary>
    /// The PC used last has the newest spare copy, and the new stick was made on the other PC from its older
    /// one. Set up again with that stick, the PC used last wrote over its own copy - the VaultId was the
    /// same - and the passwords only that copy had were gone for good.
    /// </summary>
    [Fact]
    public void The_pc_used_last_keeps_its_newer_copy_when_it_is_set_up_with_the_new_stick()
    {
        SetUp(_otherPc, _oldStick, _phrase);
        Add(_otherPc, _oldStick, _phrase, "only-here.com");

        var newPhrase = MakeNewStick(_pc, MachineStore.ReadMirrorVault(_pc), _phrase);
        SetUp(_otherPc, _newStick, newPhrase);
        OpenTwice(_otherPc);

        var kept = Assert.Single(PutAside(_otherPc));
        Assert.Contains("only-here.com", Names(kept, _phrase));
        Assert.Contains("Passwords are missing", Unlocker.Notice(_otherPc, _newStick, null));

        // The way back on the help page: the walk-through again, from that copy, with the old words.
        newPhrase = MakeNewStick(_otherPc, kept, _phrase);
        Assert.Contains("only-here.com", Names(VaultStorage.ReadVault(_newStick), newPhrase));
        Assert.Null(Unlocker.Notice(_otherPc, _newStick, null));
    }

    /// <summary>
    /// One stick made on one PC, the next from the copy the other PC had put aside: both are epoch 2, and
    /// their words differ. Told apart by the epoch, the second stick's vault would be an older save of the
    /// third's. With one file a vault, putting it aside would push the first copy out.
    /// </summary>
    [Fact]
    public void A_copy_put_aside_later_does_not_push_out_one_with_other_words()
    {
        SetUp(_otherPc, _oldStick, _phrase);
        Add(_otherPc, _oldStick, _phrase, "only-here.com");
        Add(_otherPc, _oldStick, _phrase, "here-too.com");

        var second = MakeNewStick(_pc, MachineStore.ReadMirrorVault(_pc), _phrase);
        SetUp(_otherPc, _newStick, second);
        Add(_otherPc, _newStick, second, "on-the-second-stick.com");
        MakeNewStick(_otherPc, Assert.Single(PutAside(_otherPc)), _phrase);

        var kept = PutAside(_otherPc);
        Assert.Equal(2, kept.Count);
        Assert.Contains("only-here.com", Names(kept.Single(file => Opens(file, _phrase)), _phrase));
        Assert.Contains("on-the-second-stick.com", Names(kept.Single(file => Opens(file, second)), second));
    }

    /// <summary>Somebody who re-keys because their 12 words were seen must not be left with a copy those words open.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void The_pc_that_makes_the_new_stick_keeps_nothing_the_old_words_open(bool oldStickIsNewer)
    {
        SetUp(_otherPc, _oldStick, _phrase);
        if (oldStickIsNewer) Add(_otherPc, _oldStick, _phrase, "not-in-the-spare-copy.com");

        MakeNewStick(_pc, Recovery.FindVault(_pc, _oldStick).Vault, _phrase);

        Assert.All(Directory.GetFiles(_pc, "vault*"), file => Assert.False(Opens(File.ReadAllBytes(file), _phrase), file));
        Assert.Null(Unlocker.Notice(_pc, _newStick, null));
    }

    /// <summary>
    /// The spare copy has saves the backup does not, so it is put aside - and beside a file 1.2.2 put aside,
    /// named after the vault alone, which stays as it was.
    /// </summary>
    [Fact]
    public void A_new_stick_made_from_an_older_backup_file_keeps_the_newer_spare_copy()
    {
        var backup = MachineStore.ReadMirrorVault(_pc);
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(VaultFile.ReadHeader(backup).VaultId)))[..16].ToLowerInvariant();
        var from122 = Path.Combine(_pc, $"vault-{name}.pv");
        File.WriteAllBytes(from122, backup);
        Add(_pc, _oldStick, _phrase, "after-the-backup.com");

        MakeNewStick(_pc, backup, _phrase);

        Assert.Equal(2, PutAside(_pc).Count);
        Assert.Contains(PutAside(_pc), file => Names(file, _phrase).Contains("after-the-backup.com"));
        Assert.Equal(backup, File.ReadAllBytes(from122));
        Assert.Contains("Passwords are missing", Unlocker.Notice(_pc, _newStick, null));
    }

    /// <summary>
    /// The stick chosen as the new one can hold the newest copy itself: saved to on another PC, and plugged in only when
    /// the walk-through asked for a stick. The older copy went over it, and the next save took the last trace of it.
    /// </summary>
    [Fact]
    public void A_newer_copy_on_the_chosen_stick_is_put_aside()
    {
        var older = MachineStore.ReadMirrorVault(_pc);
        Add(_otherPc, _oldStick, _phrase, "only-on-the-stick.com");
        Assert.Contains("newer one (epoch 1, save 3)", Recovery.OlderThanHere(older, _pc, [_oldStick]));

        var newPhrase = Recovery.ReplaceStick(_pc, older, _phrase, _oldStick).NewPhrase;
        Enrolment.Enrol(_pc, _oldStick, newPhrase, Pin, _deviceSecret, DeviceProtection.Tpm, madeFrom: older);
        Add(_pc, _oldStick, newPhrase, "later.com");

        Assert.Contains("only-on-the-stick.com", Names(Assert.Single(PutAside(_pc)), _phrase));
    }

    /// <summary>
    /// The power goes when the new keys are on the stick, and their words not yet on the screen. Nobody has those, so
    /// the old words must open everything here - also what only the stick had - and make the stick once more.
    /// </summary>
    [Fact]
    public void Until_the_new_words_are_shown_the_old_ones_open_it_all_on_this_pc()
    {
        Add(_otherPc, _oldStick, _phrase, "only-on-the-stick.com");
        Recovery.ReplaceStick(_pc, Recovery.FindVault(_pc, _oldStick).Vault, _phrase, _oldStick);

        var spare = Recovery.FindVault(_pc, stickRoot: null).Vault;
        Assert.Contains("only-on-the-stick.com", Names(spare, _phrase));

        var newPhrase = Recovery.ReplaceStick(_pc, spare, _phrase, _oldStick).NewPhrase;
        Assert.Contains("only-on-the-stick.com", Names(VaultStorage.ReadVault(_oldStick), newPhrase));
    }

    /// <summary>A copy with fewer saves than the vault may have nothing the vault lacks. Nobody is alarmed for that.</summary>
    [Fact]
    public void An_older_copy_is_put_aside_without_a_word()
    {
        SetUp(_otherPc, _oldStick, _phrase);
        Add(_pc, _oldStick, _phrase, "saved-here-since.com");

        var newPhrase = MakeNewStick(_pc, MachineStore.ReadMirrorVault(_pc), _phrase);
        SetUp(_otherPc, _newStick, newPhrase);

        Assert.True(Opens(Assert.Single(PutAside(_otherPc)), _phrase));
        Assert.Equal("a weak chip", Unlocker.Notice(_otherPc, _newStick, "a weak chip"));
    }

    /// <summary>
    /// A save that was only on this PC - up to 1.2.2 it could miss the stick - and the next two made on another PC. By its
    /// number the stick's vault is the later one, and it was written over the only copy of that save without a word.
    /// </summary>
    [Fact]
    public void A_save_that_missed_the_stick_is_put_aside_when_the_vault_went_on_without_it()
    {
        SetUp(_otherPc, _oldStick, _phrase);
        var before = VaultStorage.ReadVault(_oldStick);
        Add(_pc, _oldStick, _phrase, "only-here.com");
        VaultStorage.WriteVault(_oldStick, before);
        Add(_otherPc, _oldStick, _phrase, "saved-there.com");
        Add(_otherPc, _oldStick, _phrase, "and-there.com");

        for (int i = 0; i < 2; i++) Enrolment.UnlockWithPin(_pc, _oldStick, Pin, _deviceSecret);
        Assert.Contains("only-here.com", Names(Assert.Single(PutAside(_pc)), _phrase));
        Assert.Contains("Passwords are missing", Unlocker.Notice(_pc, _oldStick, null));

        // The other PC only has a copy that the vault went on from. There is nothing to put aside.
        Add(_pc, _oldStick, _phrase, "and-one-more.com");
        Enrolment.UnlockWithPin(_otherPc, _oldStick, Pin, _deviceSecret);
        Assert.Empty(PutAside(_otherPc));
        Assert.Null(Unlocker.Notice(_otherPc, _oldStick, null));
    }

    /// <summary>An older backup file, and a stick that fails: the spare copy was the older one by then, and starting again took it.</summary>
    [Fact]
    public void A_stick_that_fails_leaves_the_newer_spare_copy_in_its_place()
    {
        var backup = MachineStore.ReadMirrorVault(_pc);
        Add(_pc, _oldStick, _phrase, "after-the-backup.com");
        Directory.CreateDirectory(VaultStorage.KeyfilePathOn(_newStick) + VaultStorage.TempSuffix);   // the new keyfile cannot land

        Assert.NotNull(Record.Exception(() => Recovery.ReplaceStick(_pc, backup, _phrase, _newStick)));
        Assert.Contains("after-the-backup.com", Names(MachineStore.ReadMirrorVault(_pc), _phrase));
        Assert.Contains("newer", Recovery.OlderThanHere(backup, _pc, []));
    }

    // ---- backup files ----

    [Fact]
    public void A_backup_file_plus_the_phrase_is_a_full_recovery()
    {
        var vault = Recovery.FindVault(_pc, _oldStick).Vault;
        var path = Path.Combine(_pc, "backup.pv");

        Recovery.ExportBackup(vault, path);
        var restored = Recovery.OpenBackup(path, _phrase);

        var entries = VaultFile.ReadEntries(restored, VaultFile.UnlockWithPhrase(restored, _phrase));
        Assert.Contains(entries, e => e.Name == "bank.com");
    }

    [Fact]
    public void A_backup_can_be_put_onto_a_fresh_stick()
    {
        var path = Path.Combine(_pc, "backup.pv");
        Recovery.ExportBackup(Recovery.FindVault(_pc, _oldStick).Vault, path);

        // Pretend the stick and this PC are both gone.
        var restored = Recovery.OpenBackup(path, _phrase);
        var (_, newPhrase, toChange) = Recovery.ReplaceStick(_pc, restored, _phrase, _newStick);

        Assert.True(VaultStorage.IsSetUp(_newStick));
        Assert.Equal(2, toChange.Count);
        Assert.NotNull(VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_newStick), newPhrase));
    }

    [Fact]
    public void A_backup_holds_no_usb_secret()
    {
        var path = Path.Combine(_pc, "backup.pv");
        Recovery.ExportBackup(Recovery.FindVault(_pc, _oldStick).Vault, path);

        var bytes = File.ReadAllBytes(path);
        var usbSecret = VaultStorage.ReadKeyfile(_oldStick).UsbSecret;

        Assert.DoesNotContain(Convert.ToHexString(usbSecret), Convert.ToHexString(bytes));
    }

    [Fact]
    public void The_wrong_phrase_will_not_open_a_backup()
    {
        var path = Path.Combine(_pc, "backup.pv");
        Recovery.ExportBackup(Recovery.FindVault(_pc, _oldStick).Vault, path);

        Assert.Throws<UnlockException>(() => Recovery.OpenBackup(path, PassVault.Core.Crypto.Mnemonic.Generate()));
    }

    [Fact]
    public void A_file_that_is_not_a_backup_says_so()
    {
        var path = Path.Combine(_pc, "holiday-photo.jpg");
        File.WriteAllBytes(path, RandomNumberGenerator.GetBytes(500));

        var error = Assert.Throws<UnlockException>(() => Recovery.OpenBackup(path, _phrase));
        Assert.Contains("not a Threeward backup", error.Message);
    }

    /// <summary>The other vault's file has fewer saves than the vault here. It was called older all the same.</summary>
    [Fact]
    public void A_backup_of_another_vault_is_not_called_older()
    {
        VaultStorage.Initialise(_newStick);

        Assert.Null(Recovery.OlderThanHere(VaultStorage.ReadVault(_newStick), _pc, [_oldStick]));
    }

    /// <summary>Only the copy the walk-through offers was asked. With another vault's stick in, that is not this vault's.</summary>
    [Fact]
    public void A_backup_older_than_the_stick_or_the_spare_copy_is_called_older()
    {
        var backup = VaultStorage.ReadVault(_oldStick);
        VaultStorage.Initialise(_newStick);
        Assert.Null(Recovery.OlderThanHere(backup, _pc, [_newStick, _oldStick]));

        // Saved on another PC: the stick is ahead of the spare copy here.
        Add(_otherPc, _oldStick, _phrase, "newer.com");
        Assert.Contains("epoch 1, save 3", Recovery.OlderThanHere(backup, _pc, [_newStick, _oldStick]));
        Assert.Null(Recovery.OlderThanHere(backup, _pc, [_newStick]));

        MachineStore.WriteMirrorVault(_pc, VaultStorage.ReadVault(_oldStick));
        Assert.Contains("epoch 1, save 3", Recovery.OlderThanHere(backup, _pc, [_newStick]));
    }

    [Fact]
    public void The_suggested_backup_name_says_when_and_which_version()
    {
        var name = Recovery.SuggestBackupName(Recovery.FindVault(_pc, _oldStick).Vault, new DateTime(2026, 9, 19));

        Assert.Equal("threeward-backup-2026-09-19-epoch1-rev2.pv", name);
    }
}
