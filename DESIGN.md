# Threeward — how it works

Plain-words spec. Every app — Windows, Linux, the iPhone and Android — must follow the file format here
exactly, or a vault saved on one won't open on another. **The file format is frozen** — changing
it later means breaking every app at once, at the worst possible moment (someone's recovery).
The Linux part near the end describes how this PC's side works there; that can change with the
code, as long as the format does not.

---

## The name

Threeward was called **PassVault** until version 1.0.2. Version 1.1.0 is the first under the new
name. Threeward means "three guards": your USB stick, your PC's security chip (TPM) and your PIN.

Only what people see changed. **Threeward keeps its files in a folder called PassVault — its
first name** — so nothing breaks for anyone who already uses it:

- the `PassVault` folder on every stick, and the file names inside it;
- `%USERPROFILE%\PassVault` on Windows — this PC's set-up and the spare copy of the vault;
- the chip key names on Windows (`PassVault.DeviceKey`, `PassVault.Making.…`);
- the licence's text markers (`-----BEGIN PASSVAULT LICENCE-----`), so every licence already
  issued still verifies;
- the magic bytes (`PVLT`, `PVKF`, `PVDS`) and the `pv1:` strings below — they are the format;
- the code's own name: namespaces (`PassVault.Core`…), project folders (`src/PassVault.*`),
  `PassVault.sln`, `installer/PassVault.iss`, the brand files (`brand/passvault*`), and the
  variables `PASSVAULT_CONFIG`, `PASSVAULT_STICKS`, `PASSVAULT_MACHINE` and
  `PASSVAULT_LICENCE_KEY`.

Linux was not released before the new name, so its folders use it: `~/.config/threeward` and
`~/.local/share/threeward`.

---

## The short version

There is one **master key**. The vault of passwords is encrypted with it. The master key
itself is never stored in the clear — it's locked away twice, so there are two ways in:

1. **Daily way**: your USB stick + a secret held by your PC's chip + your PIN (4 to 12 digits).
2. **Recovery way**: your 12-word phrase. Works on any machine, even with the stick gone.

Lose the stick, use the words. Lose the PC, use the words. Lose the words *and* the stick,
you lose everything — that's the whole point.

Nothing is ever sent anywhere. No accounts, no telemetry, no cloud. The vault lives on your stick
and on the PCs you set up, and nowhere else.

---

## The three ingredients for the daily unlock

| Ingredient | Size | Where it lives | Can a thief get it? |
|---|---|---|---|
| USB secret | 32 bytes | plain file on the stick | Yes, if they hold the stick |
| Device secret | 32 bytes | sealed in your PC's TPM chip | No — it can't leave that machine |
| PIN | 4 to 12 digits | your head | No |

All three are needed. The USB secret is stored in plain sight on the stick on purpose —
we assume a thief who holds the stick for one minute has it. It's a *token you carry*,
not a secret. The real protection is that it's useless without the other two.

**Why the TPM matters:** without it, a thief who steals your laptop bag (stick *and* PC
together) only needs to guess 4 digits — 10,000 tries, done offline, same afternoon. With
the TPM, the unlock can only happen on that physical machine, so copying the folder or
imaging the disk gets them nothing.

**The chip also checks the PIN** (since 1.0.2). The device secret is sealed with a chip key
that will only work when given the PIN, and the chip counts wrong PINs itself — on a normal
Windows PC, 32, then one more every two hours. So even with the PC and the stick in hand, a
thief cannot just try the 10,000 PINs: that takes years. Before 1.0.2 the chip released the
secret without asking and only the app counted wrong tries, so skipping the app made it a few
hours' work. The limit that remains: someone with admin rights on that PC can reset the chip's
count, and then only the PIN's length stands in their way — which is why it can be up to 12
digits.

**On Linux the chip does the same job** (since 1.1.0), and Threeward speaks to it directly — see
[Linux](#linux) below. One difference: Windows gives the chip a lockout password, and Linux
distributions do not. So on a PC that only ever ran Linux, anyone who can reach the chip (root,
or someone who boots another system on that PC) can wipe its count of wrong PINs. Threeward
checks for this and says so.

**The cost:** if the TPM is cleared, the motherboard is replaced, or Windows (or Linux) is
reinstalled, that machine's PIN slot is dead. You then use your 12 words to set the machine up again.

---

## Files

### `vault.pv` — the vault itself

Lives on the USB stick **and** is mirrored onto every PC you set up. Also exportable as a
backup file. It's encrypted, so extra copies are safe copies.

```
"PVLT"            4 bytes, magic
formatVersion     uint16, little-endian, = 1
headerLength      uint32, little-endian
header            headerLength bytes of UTF-8 JSON
body              nonce(12) || ciphertext || tag(16)
```

The header JSON:

```json
{
  "formatVersion": 1,
  "vaultId": "<base64, 16 random bytes, never changes>",
  "epoch": 1,
  "revision": 1,
  "kdf": { "algo": "argon2id", "iterations": 3, "memoryKiB": 65536, "parallelism": 1, "outputBytes": 32 },
  "slots": [ { "name": "recovery", "salt": "<base64, 16 bytes>", "blob": "<base64>" } ]
}
```

- **epoch** goes up by 1 every time you re-key after a theft.
- **revision** goes up by 1 every time you save.
- Every PC and phone remembers the highest epoch and revision it has ever seen, and
  **refuses anything lower**. Without this, anyone with 20 seconds at your stick can put
  an old vault back — and the password you rotated after a breach is quietly the old one again.

The body, once opened, is a JSON list of credentials: `id`, `name`, `username`, `email`,
`password`, `notes`, `updatedAt` (Unix milliseconds) and `deleted`. A field set to nothing
(null) is left out.

- **Keep the fields you do not know.** A newer version may add fields to a credential (files
  on a credential, say). Every app must keep any field it does not know and write it back
  unchanged — also when that same credential is edited. Otherwise the first save by an older
  app quietly deletes the newer app's data. The one exception is deleting: a tombstone is
  empty, unknown fields included, so a deleted credential's files do not stay behind unseen.
  The phone ports (Swift, Kotlin) only read today; when phone work picks up again and they
  start saving, they must follow this rule too.
- **The header has no such room.** Apps rebuild the header on every save, so a field they do
  not know would be dropped there. A change to the header needs a new `formatVersion`, and
  older apps refuse to open any format but their own.

### How a file is written, and when a save counts

Every file here is written the same way, by `VaultStorage.WriteFileSafely`: the new one goes under
`.tmp`, the old one moves to `.bak`, the new one moves in. So there is one good copy at every moment, and
the next read finishes what was cut short.

- **Each step waits until it is on the drive**, and only then does the app say "Saved". A plain write
  only hands the bytes to the system. Linux puts them on a stick up to half a minute later, and a stick
  pulled out before that, as people do to lock the vault, still had the save before. On a FAT stick it
  could be worse: Linux notes a renamed file there as empty first, so `vault.pv` and `.bak` could both be
  empty, with the whole save under `.tmp`. So on Linux each renamed file is waited for before the next
  step. Windows does all this by itself on a drive set to "Quick removal", which is how it sets sticks,
  but not on one set to "Better performance".
- **An empty file is not a copy.** A read passes over it and takes the next one.
- **How it was tested:** by saving again and again, and opening pictures of the whole drive. On Linux, one
  at each "Saved" and hundreds from the moments in between (FAT, exFAT, NTFS; ext4 only at each "Saved").
  On Windows, one at each "Saved" (FAT32, exFAT, NTFS, with both settings).

### The spare copy on each PC, and when it is put aside

Every unlock and every save writes this PC's spare copy again. Only a **later save of the same line**
may go over it: the same `vaultId` and the same recovery slot. A save carries that slot forward byte for
byte; a re-key and a new vault always make a new one. So a line is one vault under one set of 12 words.
Anything else is put aside first, in the same folder, as `vault-` and 16 hex digits of SHA-256 over the
two: one file for each line, holding its newest copy. It is an ordinary vault file. Up to 1.2.2 the name
came from the `vaultId` alone; such files stay as they are.

A later number alone is not enough either. Up to 1.2.2 a save could miss the stick, and then the vault went
on without it on another PC; or somebody puts an old backup back and saves. Two copies of one line have
parted then. So an unlock looks into both, which its key opens, and puts the spare copy aside if it has an
entry that the vault lacks, or a later one.

- **Why the same vault is not enough.** Two PCs, one lost stick. The new stick is made on PC A, from an
  older copy than PC B has. It has the same `vaultId` and a higher epoch. Set up with it, PC B wrote it
  over its own newer copy, and the passwords only that one had were gone.
- **Why not the epoch.** Two sticks made from two copies of one vault are both epoch 2, with different
  words.
- **Not on the PC that makes the new stick.** What the new vault was made from, and older saves of it,
  are all in the new vault. Somebody who re-keys because their 12 words were seen must not be left with
  a copy those words open. If a backup file was used that is older than the spare copy, the spare copy
  has more in it and is put aside.
- **Replace stick puts two things aside before it writes to the stick.** The spare copy gives way to
  what the new vault is made from. Should the power go when the new vault is on the stick and its words
  are not on the screen yet, the old words still open everything here. And what the chosen stick holds is
  put aside if it has more in it: it was saved to on another PC, say, and this one has an older copy.
- **When the person is told.** When the copy may well have changes the vault does not: the same
  `vaultId`, another line, and as many saves or more. A re-key counts as a save, so a new vault is one
  ahead of what it was made from. That is not proof. Two new sticks made from the very same copy look
  just the same, and Threeward cannot look inside, because the copy only opens with its own 12 words. So
  the message says that there is another copy, not that something is missing. It ends when the vault has
  been saved more often than the copy. With fewer saves the copy may have something the vault lacks as
  well, but a message each time would teach people to ignore it.

### `keyfile.pvk` — on the USB stick

```
"PVKF" (4) || stickId (16 random bytes) || usbSecret (32 random bytes)
```

Not encrypted. The stick ID is only used to print a friendly "that is not your stick"
message — **never** as key material.

### `machine.pvm` — on each PC (never on the stick, never in the cloud)

In `%USERPROFILE%\PassVault` on Windows and `~/.local/share/threeward` on Linux, next to the
spare copy of the vault. Holds that machine's PIN slot, the failed-attempt count, the PIN's
length (so the unlock screen opens on the last digit), the highest epoch/revision seen, and the
device secret, sealed (`device`, base64). Keeping this off the stick is what makes stick-theft safe: the
thief has no blob to test PIN guesses against.

The PIN slot and the sealed secret it needs are in **one file, written in one go**. Until
1.0.2 the secret had a file of its own, `device.bin`: a crash between writing the two could
leave them from two different set-ups, and then no PIN would ever open.

### The sealed device secret

`"PVDS" || kind(1) || payload`:

| kind | payload | |
|---|---|---|
| 2 | keyLength(2) \|\| chip-wrapped key \|\| sealed secret | 1.0.2 on: the chip's key travels with it and needs the PIN |
| 1 | the secret sealed by Windows (DPAPI) for this account | a PC with no TPM 2.0 |
| 0 | the secret sealed with the named key `PassVault.DeviceKey`, no PIN | before 1.0.2 only |
| 3 | pubLength(2) \|\| public part \|\| private part | Linux, 1.1.0 on: an object sealed by this PC's chip; it needs the PIN |
| 4 | the secret itself | Linux with no TPM, or `chip.use = "off"`: kept in a folder only you can read |

Lengths are little-endian, as everywhere else. Kinds 3 and 4 are explained under [Linux](#linux).
A sealed secret made on one kind of PC does not open on the other — and never has to, because
`machine.pvm` never leaves the PC it was made on.

The chip-wrapped key (`OpaqueKeyBlob`) only loads on the chip that made it. Keeping it here,
not in Windows' own key folder under AppData, is what lets a Microsoft Store install survive
uninstalling: the Store deletes an app's AppData on uninstall.

**Set-ups from before 1.0.2** keep it in `device.bin`, as kind 0 — or kind 1 where 1.0.1 failed
to use a chip that was there. The first right PIN moves it into `machine.pvm`, seals it with
the chip if the PC has one, deletes `device.bin`, and deletes the no-PIN key
`PassVault.DeviceKey`. While that key exists, any old `device.bin` — in the old folder, or in a
backup — still opens without a PIN. If any step fails, the vault opens anyway and the next
unlock tries again.

**When the chip says no.** A wrong PIN comes back as `NTE_PERM`, and the chip counts it. Any
other refusal *after the key has loaded* means the chip is there but will not check just now
(resting after too many wrong PINs, or busy): the app gives that try back and suggests the
12 words. Only a key that will not load at all (chip cleared, board replaced) or a damaged
secret means "set this PC up again".

The files live in `%USERPROFILE%\PassVault` — not AppData, for the same reason, and not
Documents, which Windows 11 backs up to OneDrive. Versions before 1.0.2 used
`%LOCALAPPDATA%\PassVault`; the app moves it across once. While this PC is still set up only
in the old folder (the move failed, or a folder with the new name was already there), the old
one is used.

On Linux the files live in `~/.local/share/threeward` (`$XDG_DATA_HOME`), where Linux keeps each
program's data. Linux never had an old place, so nothing moves. Linux makes a new folder
readable by everyone unless told otherwise, so Threeward makes this one yours alone (`0700`) —
and puts it right if it already exists.

---

## Encryption

**AES-256-GCM**, always. Every sealed blob is `nonce(12) || ciphertext || tag(16)` —
this matches Apple CryptoKit's combined format, so iOS needs no byte-shuffling.

- A **fresh random 12-byte nonce on every single encryption.** Never a counter. A counter
  plus any backup or restore repeats a nonce, and a repeated nonce with the same key leaks
  the contents of both files and lets someone forge a fake vault.
- On .NET 9 and later, always `new AesGcm(key, tagSizeInBytes: 16)`.

### What gets authenticated alongside what (the "AAD")

| Sealed thing | AAD |
|---|---|
| vault body | the exact header bytes, as read from the file |
| recovery slot | `pv1:slot:recovery:<vaultId>` |
| PIN slot | `pv1:slot:pin:<vaultId>:<machineId>` |

The header is authenticated **as the exact bytes on disk**, never re-encoded — .NET and
Swift do not write identical JSON. This is what stops someone editing `memoryKiB` from
65536 down to 8 and making your PIN guessable at a speed we assumed was impossible.

Each unlock path opens **exactly one named slot**. We never loop over slots trying each
one until something works — that's how wrong-key-still-decrypts bugs get in.

---

## Key derivation — Argon2id

Settings are read from the header, not from constants in the code:

```
algo = argon2id, iterations = 3, memory = 65536 KiB (64 MiB), parallelism = 1,
salt = 16 bytes, output = 32 bytes
```

> **Watch the units.** Konscious on Windows and Linux takes memory in **KiB** (65536).
> libsodium on iOS takes it in **bytes** (67108864). Get this wrong and both sides still
> "work" while one is a thousand times weaker. `parallelism` must be 1 and the salt
> exactly 16 bytes, or libsodium can't reproduce the key at all.

**Limits — the same in every app.** A slot is only tried when its settings are:

```
algo = argon2id, parallelism = 1, output = 32 bytes,
iterations = 1 to 10, memory = 8 to 262144 KiB (256 MiB)
```

Anything else is a damaged file. The app refuses the slot before Argon2 runs and says the file
is damaged — never "wrong words" or "wrong PIN", which a PIN count would hold against you. The
header is only checked *after* a slot opens, so without the upper limits someone who edits it
could make a phone run out of memory, or work for hours, before the key is even tried. Every
vault so far uses 3 and 65536, well inside; the room above is for raising the cost one day.
`tests/vectors.json` (`kdfLimits`) holds the edges.

### Recovery slot

```
key   = Argon2id(password = UTF-8 of the normalised phrase, salt = slot salt)
blob  = Seal(key, masterKey, aad = "pv1:slot:recovery:<vaultId>")
```

### PIN slot

```
input = usbSecret(32) || deviceSecret(32) || pin as 4 to 12 ASCII digits   <- 68 to 76 bytes, plain concatenation
key   = Argon2id(password = input, salt = slot salt)
blob  = Seal(key, masterKey, aad = "pv1:slot:pin:<vaultId>:<machineId>")
```

Plain concatenation still reads back only one way: both secrets are always exactly 32 bytes, so
the PIN is everything after them. A 4-digit PIN gives exactly the 68 bytes it always did, so
every PIN slot made before longer PINs, and `tests/vectors.json`, are unchanged.

Plain concatenation of fixed-length parts, **not** Argon2's "secret" parameter —
libsodium on iOS doesn't have that parameter, so it isn't portable.

### The phone's own PIN slot

A phone has no stick, so its PIN works differently. The slot lives only on that phone and never goes
into `vault.pv`.

```
stretched = Argon2id(password = pin as 6 to 12 ASCII digits, salt = 16 random bytes,
                     iterations = 3, memory = 65536 KiB, parallelism = 1)
key       = the answer of the phone's security chip to stretched
blob      = Seal(key, masterKey, aad = "pv1:slot:phone-pin:<vaultId>")
```

The chip answers with a key of its own that nobody can read or copy out of it:

- **Android:** `HMAC-SHA256(chip key, stretched)`, in the Android Keystore, in StrongBox (a separate
  security chip) when the phone has one.
- **iPhone:** a key in the Secure Enclave. What comes out of it is a copy that only this Enclave can use,
  and that lies in the slot's own file. The Enclave has no HMAC, only keys on the P-256 curve, so:

  ```
  x     = SHA-256(stretched || n)     n is one byte, the first of 0, 1, 2 ... whose x is on the curve
  point = the one with this x and an even y
  key   = HKDF-SHA256(ECDH(chip key, point), salt = slot salt, info = "pv1:phone-pin", 32 bytes)
  ```

  The point **must** come from a hash like this. If `stretched` were a private key instead, and its
  public key the point, anyone who knows the *public* half of the chip key could work out the answer
  to every PIN without the chip.

The rules around it, the same on both phones:

- **Every guess needs that phone's chip.** Without it, the app's files copied to a PC would give up a
  6-digit PIN within a day.
- **The app counts the wrong tries.** Phone chips do not do that for apps. A try is written down
  *before* it is made, so closing the app in the middle wins nothing back. The tenth wrong one in a
  row deletes the slot and the chip key. After that it takes the 12 words, and a new PIN.
- **Only the 12 words let you set up or change a way in.** The screen for it comes right after they
  open the vault, and nowhere else. So someone who gets hold of your open phone cannot add a PIN or a
  finger of their own.
- **A PIN needs at least 4 different digits and must not be a run** like 123456 or 987654. Thieves try
  those first, and they have ten tries. `tests/vectors.json` (`phonePins`) holds examples.
- **Digits are digits.** An Arabic or Persian keypad types other characters for 0 to 9. They count as
  the same digits.
- **A try counts only when a PIN was judged.** The count is safe on the phone's storage before the chip
  is asked, or a forced restart would bring the old one back. But when the chip reports a fault instead
  of giving an answer, the try is given back. (Not in the iPhone app yet.)

### A phone's copy of the vault

You bring `vault.pv` over to the phone as a file. The rules for that, the same on both phones (the
second and the third are not in the iPhone app yet):

- **An older copy is refused**, as on a PC. The phone writes down the newest epoch and revision only
  after the contents have opened. Until then nothing in the header is proven.
- **The new file has to open before the old one goes.** A file that was cut off on the way still has a
  good header. So the app keeps the copy from before until the new one has opened. If the contents do
  not open, it puts the old copy back and says so.
- **Nothing goes without a question.** If the copy from before has an entry that the new file lacks, or a
  later one, the phone names it and asks whether to take the new file anyway. A sync asks the same. If the
  phone locks while it asks, both files stay, and it asks again at the next unlock. After a re-key the copy
  from before does not open any more, so there is nothing to compare.
- **One vault at a time.** A file with another `vaultId` is refused, or one wrong tap would replace your
  vault. **Forget this phone** makes room for it. A higher `epoch` is your own vault after a re-key: it
  is let in, and ends the PIN and the fingerprint or face, because the master key is a new one. If the
  copy on the phone is too damaged to say whose it is, any vault may take its place.
- **What you typed goes when the app leaves the screen**, whether the vault was open or not. Half of
  your 12 words must not wait there for the next person, and the undo of the text box must not bring
  them back.

---

## The 12-word phrase

Standard **BIP-39, 12 words, English**. 128 bits of entropy. The app generates it —
**the user never picks their own words**, because twelve self-chosen English words are
weak enough to guess.

The phrase is turned into a key from **the typed text**, not from the raw bits. The text is
cleaned up in exactly these steps, in this order. Every app must give the same bytes, or the
right words will not open the vault on another device:

1. **Drop invisible characters.** Go through the text one UTF-16 code unit at a time and drop
   every one in Unicode category Cf ("format"): zero-width space U+200B, zero-width non-joiner
   and joiner U+200C and U+200D, soft hyphen U+00AD, byte-order mark U+FEFF and the like. They
   come along when a phrase is pasted from a web page, a PDF or a Word document. A Cf character
   above U+FFFF is two code units, neither of them Cf, so it stays.
2. **Blanks become spaces.** Every code unit that is a space (Zs — this includes the no-break
   space U+00A0), a line or paragraph separator (Zl, Zp) or a control character (Cc: tab, line
   breaks, U+0000–U+001F, U+007F–U+009F) becomes a plain space, U+0020.
3. **Lowercase** each character on its own, with Unicode's simple one-to-one lowercase mapping
   and nothing that looks at the letters around it: a Greek capital sigma always becomes σ,
   never ς. One exception: the capital I with a dot, U+0130, stays as it is. This is what .NET's
   `ToLowerInvariant` does.
4. **Split on spaces and join the words with one space.** No space at either end.
5. **NFKD**, last of all: `é` becomes `e` + U+0301, a full-width `ｚ` becomes `z`, and `İ`
   (kept in step 3) becomes `I` + U+0307.
6. **UTF-8.** These bytes are the Argon2 password.

Then the checks, in this order, each with its own message: the number of words (12, 15, 18, 21
or 24), then each word against the 2048 (the first that is not one is named, by its number),
then the checksum. A word holding half a surrogate pair or U+FFFE cannot go through NFKD (.NET
refuses it) and is never one of the 2048: the app names it like any other wrong word. It must
never crash.

`tests/vectors.json` holds examples of every step (`normalise`) and of every check (`phrases`).

Example: `abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about`

**Why 12 and not 10:** BIP-39 only defines 12/15/18/21/24 words. At 12 there's a built-in
checksum, so if you mistype one word the app can tell you *"word 7 isn't a real word"*.
At 10 there is no checksum — a typo and a wrong phrase look identical, so the app can only
say "wrong", and you'd give up on a vault that was perfectly recoverable. Also 12 words
means standard test vectors and a ready-made library on both platforms instead of
hand-rolled bit-packing written twice.

---

## Sync: a phone and a computer, over Bluetooth

It brings the newest vault from the computer to the phone, so nobody has to carry a file over. The
rules are the same for every pair: an iPhone or an Android phone on one side, Windows, Linux or macOS
on the other. **Version 1 goes one way, from the computer to the phone.** The phone apps only read, so
there is nothing to merge.

There is no server, no internet and no pairing in the Bluetooth settings. While the vault is open on
both, both hold the same master key, and that is what they prove to each other.

### What the person does

1. Open the vault on both. Press **Sync phone** on the computer and **Sync** on the phone.
2. The computer finds the phone. The phone says "Press Allow on your computer", and the computer asks:
   "Pixel 8 wants to sync. Allow it only if your phone says so now."
3. **Allow**: the phone gets the computer's copy. **Cancel**: nothing changes on either side.

Sync comes with the licence ([LICENCE.md](LICENCE.md)). The computer asks for it: without one, **Sync phone**
opens the licence screen. The phone never asks. Carrying the vault over as a file is free.

### The radio

| | |
|---|---|
| The phone | offers one Bluetooth LE service (it is the *peripheral* and the *GATT server*), only while its Sync screen is on and the vault is open. It shows the service's id and nothing else: no name, nothing about the vault. |
| The computer | looks for that id and connects (it is the *central* and the *GATT client*), only after **Sync phone** is pressed, and for two minutes at most. |
| The service | `6f800001-d43a-434d-aa74-9483d9ac3c88` |
| To the phone | `6f800002-d43a-434d-aa74-9483d9ac3c88` — the computer writes here, always with a response. |
| From the phone | `6f800003-d43a-434d-aa74-9483d9ac3c88` — the phone indicates here, once the computer has subscribed. |

This way round, because any computer with Bluetooth LE can look for a device, but not every one can be
found by others.

Each of the two is a plain stream of bytes. The sender cuts it into pieces of at most MTU − 3 bytes, and
never more than 512. It sends the next piece once the last one was answered, and the receiver answers
before it looks at what is in it. The receiver joins them in order. Where the cuts are means nothing. The
faster ways without an answer (writes without response, notifications) are left out: Bluetooth lets a
device drop those, and one lost piece spoils all that comes after it.

**Start and end.** An iPhone app is never told that a computer has connected, and no phone app can end a
connection the computer made. So both go by the subscription. The computer subscribes to what the phone
says, waits for the answer, and then writes its first message. It is over when the computer unsubscribes, which it
always does before it goes, or when the link drops. A phone that is done with a computer, or busy with
another one, answers what it writes with the error 0x0E.

### The messages

How the two prove themselves and seal what they say is not our own invention. It is a published handshake
for two devices that hold the same secret key: **`Noise_NNpsk0_25519_AESGCM_SHA256`**, from
[noiseprotocol.org](https://noiseprotocol.org/noise.html), revision 34. People who do this for a living have
examined it, [message by message](https://noiseexplorer.com/patterns/NNpsk0/), and there are public test
values. The computer is the one who starts.

- The key they both hold (the `psk`) is not the master key itself but one made from it:
  `HKDF-SHA256(masterKey, no salt, info = "pv1:sync", 32 bytes)`.
- The `prologue`, which both must have the same: `"pv1:sync" || 0x01`. The 0x01 is the version.
- Each side makes a new key pair for every connection and forgets it when that ends.

```
computer -> phone    0x01 || the first message of the handshake, with nothing in it             49 bytes
phone -> computer    0x01 || the second one, with the phone's name in it                       113 bytes
computer -> phone    "I am real, and I am asking now": a message with nothing in it             16 bytes
                     -- here the computer asks: Allow? --
computer -> phone    how long the vault is: 4 bytes, big-endian                                 20 bytes
computer -> phone    vault.pv, byte for byte as on the stick, in messages of 4096 bytes       4112 bytes each
                     and a last one with what is left
phone -> computer    1 byte: 1 saved, 2 older, 3 refused                                         17 bytes
```

The name is 64 bytes: UTF-8, cut at a whole character, with zeros after it. **Both sides always know how
many bytes come next**, so no length goes over that somebody could lie about. The vault's own length comes
sealed, from a computer that has proved itself, and the phone refuses more than 16 MiB before it sets memory
aside.

The first byte is for the two cases in which there is nothing to prove:

- **Another version.** The computer's first message stays 49 bytes in every version. A phone that does not
  know the version in front answers with its own and nothing else. So the computer can say which of the two
  needs an update.
- **Another vault.** If the computer's first message does not open, the phone answers 0x00 and nothing else.

**What this gives:**

- **Only a device with the master key gets any further.** The phone's message opens only if the phone holds
  the key and is answering this very computer, now. For the phone it is the computer's third message that
  says so: the first one could be an old recording.
- **Nothing can be changed, repeated, left out, moved, or sent back to its sender.** Every message has a
  number and a direction, and the keys are new for every connection. That is also what keeps an old, genuine
  vault from being slipped in.
- **A recording stays shut.** Somebody who records a sync and learns the master key later still cannot open
  the name or the vault in it: that also takes one of the two private keys, and they are gone.
- **A stranger gets nothing first.** A stranger's phone or computer sees a public key, a version, and that
  its own key is the wrong one.

The code is tested against the public values, and against one whole sync worked out by somebody else's Noise
library: both are in `tests/sync-vectors.json`, and C#, Kotlin and Swift all read it. Nobody outside has
checked yet how it is used here.

### What each side checks

**Until the other side has proved itself, anything that is wrong only drops that connection.** Both go on
without a question: the computer looks for the next phone, others before this one, and the phone waits for
the next computer. A stranger must not be able to end your sync. A computer keeps no phone's address.

**The computer**

1. The phone's message opens. If not, it is no phone with this vault. While it goes on looking, the computer
   says what it did meet: a phone with another vault ("after **Replace stick**, bring the vault over as a
   file first"), or one that needs another version of Threeward. Anybody could have sent those, so they
   change nothing else.
2. The name is what the phone says about itself, so it proves nothing. Show it without control
   characters. An iPhone says only "iPhone": Apple tells apps no more. What tells your phone from a stolen
   one is that yours says "Press Allow" at that moment.
3. After **Allow** it reads the vault from the stick once more. It only sends it if it opens with the
   master key and is not older than the one that is open here.

**The phone**

1. The computer's third message, the empty one, opens. Only then does the phone say "Press Allow on your
   computer".
2. The vault is whole, it is one with the same `vaultId` and `epoch` as the one here, and its body
   opens with the master key.
3. It is not older than the newest copy this phone has opened (`IsRollback`). Otherwise the answer is
   `older`, and both say that somebody may have put an old vault back.
4. It has everything the copy here has. A higher revision alone does not say so (see
   [the spare copy](#the-spare-copy-on-each-pc-and-when-it-is-put-aside)). If the copy here has an entry
   that the new one lacks, or a later one, the phone names it and asks whether to take the new copy anyway.
   One that was deleted here and comes back is nothing lost, so it does not ask about that.
5. Then it is written whole, as every file here. Only after that its number is remembered as the newest,
   and only then the answer is `saved`. Whatever else is wrong is `refused`, and the phone's screen says what.

### Limits

- **Size.** A vault of at most 16 MiB. Everything else has a fixed size.
- **Time.** The computer looks for two minutes. Ten seconds to connect, and ten more until the other side has
  proved itself. After that, two minutes for each message, and that is also how long **Allow?** waits. The
  Sync screen keeps the phone awake: a phone that switches its screen off locks the vault.
- **One at a time.** The phone talks to one computer, and the computer to one phone.

### When the link drops

There is no picking up where it stopped: the next sync starts from the beginning. Until the phone has
the whole vault and it has passed every check, nothing has changed on either side. If the link drops
after that, the phone has the new copy and the computer has not heard so. It says to look at the phone.
Syncing again does no harm. The sync also ends when the vault is locked on either side, and when the
phone's app leaves the screen.

### What it does not do

- **The first copy, and the first one after Replace stick, still come over as a file.** A phone without
  the vault, or with the master key from before, can prove nothing.
- **It does not hide that a sync is going on.** Anybody nearby can see that there is a phone with
  Threeward and its vault open, the computer's Bluetooth address, and about how big the vault is. Android
  13 and older also tell the phone's name to anybody who connects. They can jam it, too. Then nothing
  changes.
- **It cannot tell a lost phone from yours.** Somebody who can open the vault on it can sync, once you
  press **Sync phone** near them and allow it. **Replace stick** keeps anything newer from that phone.
  What is on it already stays there, so change those passwords after that.
- **It never pairs. Linux does.** Once connected to an iPhone, or to some Android phones, Linux itself asks
  the phone to pair, to read its battery. No app can stop that. The phone should ask once: press **Pair**,
  or Linux ends the connection. Anywhere else press Cancel. (From the source of Linux's Bluetooth. Not
  tried on a real iPhone yet.)

---

## Things we deliberately do NOT build

These sound protective and aren't. Each was considered and dropped on purpose:

- **Deleting a stolen USB's contents remotely.** A USB stick has no processor, no clock
  and no radio. Nothing runs on it. This is not possible for anyone, at any price.
- **Locking the keyfile to the drive's serial number.** The serial is readable by anyone
  holding the drive and sits in any disk image, so it hides nothing. Meanwhile cheap sticks
  ship with blank or duplicate serials, so it would push real owners into recovery.
- **An expiry date on the stick ("dead-man switch").** We'd check it inside our own app,
  against a clock the thief controls. A thief simply never runs our app — he reads the
  bytes directly. The only person it ever locks out is you, back from a long trip.
- **Wiping a revoked stick on sight.** It can only ever fire on *your* machines, never the
  thief's, and it destroys data on a trigger an attacker can pull.
- **"Securely erasing" anything on disk.** Wear levelling, the NTFS journal, shadow copies,
  File History, and on Linux the file system's journal and snapshots all make that claim false.
  Destruction only means something when it's a key the hardware really erases — which is what
  the TPM gives us.

### What we do instead when a stick is stolen: re-key

Enter your 12 words on a machine you still have. The app mints a brand-new master key, a
new USB secret and a new 12-word phrase, writes them to a fresh stick, and bumps the epoch.
The new keyfile goes on first and the new vault last: a stick pulled out in between still holds
the old vault, which the 12 words already written down still open. Pulled out between the
keyfile's own two moves, the new keyfile is put in place, just as a save cut short is finished,
and it comes to the same.

From the moment the new vault lands, nothing you save opens with the old stick, and this PC no
longer accepts it. But a re-key does not reach the old copy that is on it: the old 12 words still
open that on any PC, and so does the PIN on another PC that is still set up for the old stick. The
app says so, and shows you every entry with a tick-box, so you can work through changing those
passwords — because the honest truth is a thief who held your stick may have copied the ciphertext,
and if he ever gets your old words, or your PIN and such a PC, those old passwords are exposed. So
set the other PCs up again with the new stick as well.

---

## Linux

New in 1.1.0. Two programs, both built on the same core as the Windows app
(`src/PassVault.Core`), so the vault, the stick, the crypto and the 12 words above are the very
same code. A stick set up on Windows opens on Linux and back, as long as both can read its file
system. Only this PC's side is different: the chip, the folders, the clipboard and the
protections.

| Program | Project | What it is |
|---|---|---|
| `threeward` | `src/PassVault.Cli` | The terminal app. Commands (`init`, `enrol`, `status`, `list`, `add`, `find`, `forget`, `generate`, `config`, `config init`, `licence`, `--set key=value`), and full screen (Terminal.Gui) when run with nothing after it. Also runs on Windows. |
| `threeward-gui` | `src/PassVault.Linux` | The window app. Avalonia, on Wayland first. |

Both need the user in the `tss` group to reach the chip, and wl-clipboard (Wayland) or xclip
(X11) for the clipboard.

### Where things live

| | |
|---|---|
| `~/.local/share/threeward/` (`$XDG_DATA_HOME`) | This PC's set-up (`machine.pvm`), the spare copy of the vault, and `licence.txt` if you have a licence. Yours alone (`0700`). |
| `~/.config/threeward/config.toml` (`$XDG_CONFIG_HOME`) | The settings, once any are saved. `PASSVAULT_CONFIG` points elsewhere. |
| `PassVault/` on the stick | Exactly as on Windows. |

**Finding sticks.** Windows says which drives are removable. An external USB hard drive or SSD
says "fixed", as the disk inside the PC does, so a fixed drive counts too when Windows says its
disk is on USB (`IOCTL_STORAGE_QUERY_PROPERTY`'s bus type; no admin rights needed) — and never
when it cannot say. Linux does not say which drives are removable, reliably — but
desktops mount USB sticks under `/media/USER` (Ubuntu, Debian) or `/run/media/USER` (Fedora,
Arch), and that is what their file managers show as removable, so that is what counts. Discs
are skipped: a CD, a DVD or an installer's ISO is mounted there too, and was once offered as an
empty stick to set up. Anything else — a stick mounted somewhere unusual, a test folder — goes
in `sticks.extra_places` (or `PASSVAULT_STICKS`, folders separated by `:`).

### The chip: `LinuxChip`, spoken to directly

Same job as on Windows: the secret is sealed so the chip only gives it back for the right PIN,
and the chip counts wrong PINs itself. Threeward **speaks to the chip itself**: it opens
`/dev/tpmrm0` and writes TPM 2.0 commands to it — six kinds, built by a few dozen lines in
`LinuxChip`. No other program is started, so the PIN and the secret pass through nothing but
Threeward and the chip.

Up to 1.1.0 this went through tpm2-tools, the standard command-line tools. While one of them
ran, your other programs could read the PIN passing through it — `hide_memory` covered Threeward,
not the programs it started — and while a PC was being set up, the PIN sat for a moment in a
private file. Both are gone.

**Setting up (sealing):**

1. **Make the parent key.** `TPM2_CreatePrimary` under the owner hierarchy: an elliptic-curve
   key (ECC, curve NIST P-256), SHA-256, with these attributes:
   `restricted|decrypt|fixedtpm|fixedparent|sensitivedataorigin|userwithauth|noda`.
   - It is **made again from the chip's own seed every time**. The same template always gives
     the same key, so nothing has to be kept for it — no key file on disk, no key stored in the
     chip. Clearing the chip changes the seed, and everything sealed under the old one is gone,
     which is the point.
   - The template is **byte for byte the one tpm2-tools sent** for 1.1.0, so set-ups made then
     still open. A test seals with the tools and opens with Threeward to prove it.
   - **ECC, not RSA**, because an RSA parent takes seconds to make on a real chip.
   - **`noda`** ("no dictionary attack") puts the parent outside the chip's lockout. The parent
     has no password, so lockout guards nothing on it. Without `noda`, a chip resting after too
     many wrong PINs refused to make the parent at all — and that read as "the chip was cleared,
     set this PC up again". The secret under it, which needs the PIN, stays inside the lockout.
2. **Seal the secret.** `TPM2_Create` under that parent, with the 32-byte secret as the object's
   data and **the PIN as the sealed object's own password** (its "auth value"). Its attributes
   are `fixedtpm|fixedparent|userwithauth`, as tpm2-tools made it. It is not `noda`, so every
   wrong PIN given to it is counted by the chip.
3. **Keep the two halves.** The chip hands back a public part and a private part. The private
   part is encrypted by the parent, so only this chip can load it. Both go into `machine.pvm` as
   kind 3: `pubLength(2) || public part || private part` — the same bytes tpm2-tools wrote to its
   two files, so the format did not change.
4. **Prove it.** The secret is opened again with the PIN before it is trusted. As on Windows, a
   PC with a chip never falls back to something weaker: a failure is an error to show.

**Every unlock (opening):** make the parent again, `TPM2_Load` the two halves under it, then
`TPM2_Unseal` with the PIN. Then `TPM2_FlushContext` for both. `/dev/tpmrm0` would drop them anyway
when Threeward lets go of it; a chip with no resource manager in front — the tests' software
TPM — would not.

**The PIN goes in a password session** (`TPM_RS_PW`): inside the command itself, from Threeward's
memory straight to the chip. tpm2-tools sent it the same way.

**What the chip's answers mean.** Every answer carries the TPM's own response code. Three
warnings — yielded (`0x908`), testing (`0x90A`) and retry (`0x922`) — mean "I did nothing, send it
again", so Threeward does, up to five times in all, as the library under tpm2-tools did. (swtpm
answers "retry" to the first unseal after it starts; before Threeward sent it again, that read as
"not now".) Any other code decides:

| Where it stops | What it means | What the user gets |
|---|---|---|
| Making the parent | The chip will not answer just now. Never "cleared": the parent is made from the seed even on a cleared chip. | "Not now" — the PIN try is given back |
| `TPM2_Load`, a TPM warning (`0x9xx` — lockout `0x921`, busy) | The chip is fine and will answer later | "Not now" — try given back |
| `TPM2_Load`, any other refusal | Only the chip that sealed it can load it. This one was cleared, or it is another PC. | "Set this PC up again with your 12 words" |
| `TPM2_Unseal`, `TPM_RC_AUTH_FAIL` (`0x8E`) or `TPM_RC_BAD_AUTH` (`0xA2`) | A wrong PIN, counted by the chip | "Wrong PIN", with the tries left |
| `TPM2_Unseal`, anything else | Resting after too many wrong PINs, or busy. The object loaded, so it is the right chip — never "set up again". | "Not now" — try given back |
| `/dev/tpmrm0` will not open: permission denied | You are not in the `tss` group | `sudo usermod -aG tss $USER`, then log out and in — no try spent |
| `/dev/tpmrm0` will not open for another reason, or stops answering | Nothing reached the chip, or it did not answer | What Linux said — no try spent |

The two wrong-PIN codes are "format-one" codes (bit 7 set), where the low byte holds the error
whichever session or handle it was reported against — so only the low byte is compared.

**Nothing on disk.** There are no working files: each command is built in Threeward's memory,
written to the chip in one piece, and the answer read back the same way.

**Why `/dev/tpmrm0`.** It is the kernel's resource manager for the chip: several programs can
share it, and it tidies up after each one. Threeward opens it and nothing else. tpm2-tools, left
to themselves, tried one place after another — after this PC's chip, a software TPM on
`127.0.0.1:2321`, where any other account on the PC could listen — so 1.1.0 had to pin them to
the device with `TPM2TOOLS_TCTI`. That setting means nothing to Threeward now.

**The lockout password.** Threeward asks the chip (`TPM2_GetCapability`, property
`TPM_PT_PERMANENT`, its `lockoutAuthSet` bit) whether it has one. With none — usual on a PC that only ever ran Linux — it says so after set-up and in
`threeward status`: someone who boots another system on this PC could wipe the count of wrong
PINs, and a PIN of 6 or more digits protects far better. Said, never hidden.

**No chip.** With no `/dev/tpmrm0`, or with `chip.use = "off"`, the secret is kept as it is
(kind 4) in `machine.pvm`, in the folder only you can read. Anyone who can read your files —
logged in as you, or holding your disk — gets it, and nothing but the app limits PIN guesses.
That is weaker, and Threeward says so at set-up and in `status`.

Set-ups made on Linux start out in today's format, so there is nothing to upgrade.

### One set of unlock rules: `Unlocker`

Both Linux programs — and the terminal app on Windows — decide the way into a vault with the
same code, `Unlocker` in `src/PassVault.Core/Machine/Unlocker.cs`. Each front end once had its
own copy of these rules, and each copy missed something: the re-keyed stick, the second stick,
which failures mean "set this PC up again". (The Windows window app still has its own, apart
from the re-key check, the damaged PIN slot check and the notice about a copy put aside.)

- **What to offer.** `Look` checks what is plugged in and how this PC is set up, and answers one
  of: no stick, a new stick, set this PC up, the set-up is damaged, the stick was re-keyed since,
  the PIN is switched off, or ask for the PIN. A second stick with a vault on it is named, so the
  screen can say which one is in use. "Damaged" covers a PIN slot that cannot even be read, too
  (`KeyWrap.CanTry`, which needs no PIN): no PIN opens it, so the PIN box was a dead end, and on
  Windows, which has no `forget`, the PC could never be set up again.
- **The re-key check reads the vault file's header and the keyfile, and nothing else.** Reading
  either the full way also finishes a write left half-done — and asked every two seconds, it
  finished another app's save in the middle of it, which that app then reported as failed. A
  keyfile that is not the one this PC was set up with counts as re-keyed too: a re-key stopped
  between its two writes leaves that, and the PIN unlock refuses it before a try is counted.
- **The PIN.** `WithPin` counts the try before asking the chip (pulling the plug cannot rewind
  the count), then sorts out what came back. A wrong PIN says how many tries are left. "Not now"
  and "the chip cannot be reached" give the try back. Only what the chip's own step throws means
  the secret is gone for good, and only that says "set this PC up again" — a missing tool or a
  vault from a newer version once said it too, and setting up again then failed the same way,
  round and round. A key slot that cannot even be read says its file is damaged — never wrong
  words or a wrong PIN — and a damaged PIN slot gives the try back.
- **The honest notice.** `Weakness` says what the user should know about how well this PC
  guards the PIN: no chip, or a chip without a lockout password. `Notice` puts something more
  important before it, when it is so: a copy this PC
  [put aside](#the-spare-copy-on-each-pc-and-when-it-is-put-aside) may have changes the vault does not.
- **The screen lock.** GNOME and KDE tell logind when they lock the screen. Threeward asks about
  your desktop session — the one with the display — not whatever session started it. One started
  from SSH used to watch that session, and the vault stayed open behind a locked screen.

### Settings

One plain text file, `config.toml`, plus `--set key=value` on the command line for one run. The
terminal app (on both systems) and the Linux window app read all of it. The Windows window app uses
only what is on its settings screen for now — `look.scheme`, `look.unlock`, `look.motion`,
`look.font_size`, `look.list_side`, `look.rows` and `look.band`: there the clipboard always clears after
20 seconds and the other values are fixed. What is wrong in the file is said on the first screen of both
window apps, once a run.

- **Where:** `~/.config/threeward/config.toml` on Linux; next to this PC's set-up on Windows
  (`%USERPROFILE%\PassVault\config.toml`); or wherever `PASSVAULT_CONFIG` says.
- **Read as simple TOML** — `[sections]`, `key = value`, text, numbers, true/false and lists of
  text — by Threeward's own small reader. That is all these settings need, and it keeps
  third-party code away from them.
- **Nothing in it ever stops Threeward starting.** Every setting has a default and a safe range.
  A value outside the range is put back to the nearest safe one, a key Threeward does not know
  is pointed out as a likely typo, a key set twice says which line wins — and each is reported.
- `threeward config` shows every setting, where the file is, and anything wrong in it.
  `threeward config init` writes the file with every setting at its default and explained, and
  never writes over one that is there. The exact wording is `Settings.Template` in
  `src/PassVault.Core/Config/Settings.cs`.
- **The settings screen of the window apps writes it too**, with `Settings.Save`. Only the lines of the
  settings on that screen change: comments, order, the encoding and everything else stay, and a setting
  that was not in the file goes right under its `[section]`. The new file is written beside the old one
  and then takes its place, as with the vault. That works for a read-only file too, so `Settings.Save`
  looks for that first and leaves the file alone, and both screens say so.
- **It is read as the app starts**, and by the window apps again when their settings screen has
  written it. A change made by hand counts from the next start. On Linux most of them already count from
  the next Save on the settings screen, because that app uses the whole file: only `sticks.extra_places`,
  `chip.use`, `look.backend` and `[linux]` are things it does once, as it starts.

| Setting | Default | Allowed | What it does |
|---|---|---|---|
| `lock.after_minutes` | 5 | 1 to 240 | Lock after this long without use |
| `lock.when_stick_removed` | true | true/false | Lock the moment the stick is pulled out |
| `lock.when_screen_locks` | true | true/false | Lock when your desktop locks the screen |
| `clipboard.clear_after_seconds` | 20 | 5 to 300 | Wipe a copied password after this long |
| `generator.length` | 20 | 12 to 128 | Length of a made password |
| `generator.symbols` | true | true/false | Include `!#$%&*+-=?@_` (a few sites refuse them) |
| `pin.min_length` | 4 | 4 to 12 | The shortest PIN set-up accepts — it can only ask for longer |
| `sticks.extra_places` | `[]` | list of folders | Folders to treat as a stick too, e.g. `["/mnt/usb"]` |
| `chip.use` | `"auto"` | `"auto"`, `"off"` | `"off"` never uses the chip — weaker |
| `look.scheme` | `"default"` | `"default"`, a scheme's name, `"#RRGGBB"`, `"light #RRGGBB"` | The colours of both window apps. The names and the colours are in `src/PassVault.Core/Config/Look.cs`. `"default"`, `"paper"` and `"contrast"` are for everybody; the rest need a licence, and without one the app keeps its normal colours and says so |
| `look.theme` | `"system"` | `"system"`, `"dark"`, `"light"` | The Linux window app, while `look.scheme` is `"default"` |
| `look.font_size` | 13 | 9 to 32 | Text size. Both window apps |
| `look.backend` | `"auto"` | `"auto"`, `"wayland"`, `"x11"` | The Linux window app — see below |
| `look.list_side` | `"left"` | `"left"`, `"right"` | Which side of the vault window the list is on. Both window apps |
| `look.rows` | `"roomy"` | `"roomy"`, `"compact"` | How much room each row of that list gets. Both window apps |
| `look.band` | `"bottom"` | `"top"`, `"bottom"` | Where the state band is in the vault window. Windows only: in the Linux window app it is always at the top |
| `look.unlock` | `"default"` | `"default"`, the name of a drawing | What both window apps show while the PIN is checked. The names are in `src/PassVault.Core/Config/UnlockDrawing.cs`. Every drawing needs a licence; without one the app keeps the normal one and says so — see [The unlock drawings](#the-unlock-drawings) |
| `look.motion` | `"system"` | `"system"`, `"still"` | `"system"`: things move, unless the computer asks programs to keep still. `"still"`: they do not. Both window apps |
| `linux.hide_memory` | true | true/false | See Linux protections |
| `linux.block_network` | true | true/false | See Linux protections |

### The settings screen, and a new look without a restart

From 1.3.0, the gear in the vault window of both window apps opens a screen for the `look` settings.
On Windows it is a window over the vault window. On Linux it takes the place of the list and the
details, in the one window there is. The rules are the same in both:

- **It opens with what the app looks like now.** While a scheme waits for a licence the app has its
  normal colours, so then the card that is lit is `default`. With a drawing it is the same. Once the
  licence is there, what waited is lit, although the app has not put it on yet: or Save would write
  `default` over it.
- **Only the preview changes before Save**, and Save writes everything on the screen in one go.
- **A look that comes with the licence, without one:** nothing is written, and the licence comes up
  first. What was picked is still there after it, with a licence or without. The question is
  `Settings.NeedsLicence` and `LicenceStore.Load`. What is free is asked of `Look.IsFree`, as in
  `Settings.Colours`: there is no second list of it. Of the drawings, none is.
- **It is no way round the lock.** The vault still locks behind it — after the time without use, when
  the stick is pulled out, when the screen locks — and then the screen is gone as well, with whatever
  was not saved on it. What is done on it counts as use.
- **The preview shows made-up text**, never a credential.

The lock needed work on Windows. There the countdown used to stand still while any window was open
over the vault window. That is right for Windows' own file windows, which do not tell Threeward that
somebody is using them, so for **Back up** and **Import** it still does. The settings and the licence
are our own windows: the countdown goes on, and the mouse and the keys in them reset it. Locking
closes them itself, the newest first, before the vault window. Left to Windows, they went with the
vault window, but the code that had opened them waited for ever, and kept the vault window in memory
with every password in it.

**How a new look is put on.** Neither toolkit repaints what has already taken its colours. So neither
app changes the old look; it makes a new one:

- **Windows.** A WPF style takes its colours once, as it is read. `App.Paint` starts an empty resource
  dictionary, puts the colours of the look in it, and only then reads `Styles.xaml` into it. The
  default look goes the same way: it is `Look.Standard`, beside the others in `Look.cs`. Then
  `MainWindow.Redraw` throws away what is in the open vault window and builds it again from its XAML.
  The window itself stays, with the vault, the search, the place in the list, the credential on
  screen and the countdown. The result is the same as a fresh start in that look. An edit that is not
  saved would be lost, so the gear asks about that first.
- **Linux.** An Avalonia theme keeps most of the colours it has handed out. `App.Paint` makes a whole
  new theme with the look in it, and puts it in the old one's place. Everything on screen stays, and
  so does an edit.
- **The size of the text.** On Linux every text follows `look.font_size`, and the window stays as it
  is. On Windows everything in a window is enlarged, and the window with it, as far as the screen has
  room (`TextSize.cs`). Past that nothing grows: most of these windows cannot be made bigger by hand,
  and the last button would be out of reach.

### The unlock drawings

From 1.3.0, `look.unlock` puts a drawing where the four pins are on Windows and the moving bar is on
Linux. Both window apps play the same eight files. `UnlockDrawing`, in Core, is what they share: the file
in the right colours, and which picture belongs to which moment. `Film.cs`, one in each app, puts the
pictures on the screen.

- **A drawing is one Lottie file** (`src/PassVault.Core/Resources/drawings`), built into the program. It
  has three parts one after the other on one timeline, and a marker with the name of each: **`wait`** goes
  round and round while the key is worked out, **`open`** plays once after a right PIN, **`fail`** once
  after a wrong one. The last two take a second at most. Beside the PIN box the drawing stands still on the
  first picture of `wait`, and `fail` ends there. Tests see to both. What the files are made from, and how
  to add one, is in [DEVELOPING.md](DEVELOPING.md#the-unlock-drawings).
- **It takes the colours of the look by their exact value.** The drawings are made in 17 colours of the
  default look. For another look each of them is swapped in the file, before it is played, for the one that
  has its place there. So a drawing stands on the window's own background, in every scheme. Any other
  colour — fur, glass, flames — stays as it is. Linux without a scheme has none of our colours, and its
  window can be light: there the drawing keeps the colours it was made in, on a small dark card.
- **Skottie plays it**, the part of Skia for Lottie files. In the Linux app Skia is there already, because
  Avalonia draws everything with it: the drawing goes straight onto the window's own canvas. WPF has no
  use for Skia. So the Windows app brings it (`libSkiaSharp.dll`), and draws into a bitmap with it. The
  library is loaded when there is a drawing to show, and not before: without one the app is as it was.
- **On Windows it is loaded from the app's own folder, or not at all** (Windows' own system folder counts
  too). Asked for by its name alone, Windows looks for a missing library in every folder on the `PATH`. In
  a test it found one there, another program's copy, and loaded it into Threeward. Whatever happens to have
  the right name has no business inside a password manager. `Film.Load` says where to look, before anything
  else touches Skia.
- **No drawing holds up an unlock, or changes one.** The key is worked out by the same code, on a thread
  of its own, with a drawing or without. The vault is read before `open` begins, so a drawing never opens
  a door over a vault that does not. A clock ends `open`, and not its last picture: nothing is drawn for a
  window that nobody can see, and a right PIN would wait for ever. A key or a click ends it at once. Then
  the stick is looked at once more: pulled out in that second, the vault does not come up. And `fail` plays
  beside a PIN box that can be typed in again already.
- **When Skia cannot be loaded** on Windows — the file is gone, or something on the PC blocks it — the
  unlock screen says so with the reason, and shows the pins. The settings screen says it too. In the Linux
  app there would be no window at all without it.
- **Nothing moves for somebody who does not want it to.** That is `look.motion = "still"`, or what the
  computer asks of every program: in Windows the switch "Animation effects"; on Linux the desktop's own,
  read through its settings portal (`reduced-motion`, and GNOME's older `enable-animations`). The portal may
  have to be started first, so it is asked in the background and nothing waits for the answer. Both apps
  have one place that knows it, `App.Still` and `Program.Still`. A drawing is then its first picture, and
  the vault opens without the second that `open` takes. The Windows app shows the last picture of `open`
  for as long as its vault window needs to come.

### Linux protections: `LinuxProtection`

What Linux itself can add, both on unless switched off in `[linux]`. What could not be done is
said plainly on the first screen (or in the terminal) — none of it stops Threeward starting.

**`hide_memory`** — your other programs cannot read Threeward's memory or attach to it, and it
never leaves a crash dump (which would hold your passwords, in a folder you can read).

1. .NET opens a debugging socket, through which any program of yours can load code into a .NET
   program (a "profiler"). Only the environment turns it off (`DOTNET_EnableDiagnostics=0`) — no
   setting built into the program does (tested). So the very first thing both programs do is
   **start themselves again, in place**, with that set. The menu entry sets it from the start,
   so started from there no restart is needed.
2. Then Threeward **marks itself undumpable** (`prctl(PR_SET_DUMPABLE, 0)`): your other
   programs cannot read its memory or attach a debugger, and Linux writes no crash dump.
   The desktop's file picker (the XDG portal) is shut out too — it opens `/proc/PID/root` to
   see who is asking, and refuses when it cannot. So the window app uses Avalonia's own file
   picker, drawn inside Threeward: nothing outside learns which file was picked either.
3. Once the settings are read it tidies away the socket files the first start left behind, and
   reports anything that went wrong: the restart failed, Linux refused, a program is already
   attached (hiding does not throw out one that is already in), or `LD_PRELOAD`,
   `DOTNET_STARTUP_HOOKS` or `CORECLR_ENABLE_PROFILING` is set, which loads other code at start.

`hide_memory = false` gives the memory back after the settings are read. The debugging socket
stays shut either way.

**`block_network`** — Threeward cannot open network connections itself. It never needs to.
A seccomp filter (a list of rules the kernel checks on every system call) goes on every thread,
now and later, and the clipboard tools Threeward starts inherit it:

- `socket()` is refused for anything but local sockets (`AF_UNIX`: the desktop, D-Bus) and kernel
  ones (`AF_NETLINK`);
- `io_uring`, which can open sockets past the filter, answers "not there";
- calls made the 32-bit or x32 way, which would get round the rules, are refused.

It works on x86-64 and ARM64. It is left off, with the reason, when the screen is really reached
over the network: an X display forwarded over SSH (`DISPLAY=localhost:10.0`).

**What they do not cover — said in the settings file, in `status` and here:**

- **The clipboard tools Threeward starts** (wl-clipboard or xclip). They are ordinary programs.
  While one runs, your other programs can read what passes through it — the password on its way
  to the clipboard. The PIN is not among them: Threeward speaks to the chip itself (see
  [The chip](#the-chip-linuxchip-spoken-to-directly)). Up to 1.1.0 it went through tpm2-tools,
  and this gap covered the PIN too.
- **A program running as root**, or one that **already controls your desktop session** — it can
  read your keys, your screen and your clipboard whatever Threeward does.
- **`block_network` stops mistakes, not theft.** Programs Threeward talks to over local sockets
  (D-Bus, systemd, your desktop, the name lookup service) can still make connections for it.
  It stops careless code and accidents, not code that sets out to steal.

**`threeward status`** shows how it stands right now — asked of Linux, not taken from the
settings: whether the memory is hidden, whether a network socket can be opened, and whether your
other programs may attach to programs of yours (`kernel.yama.ptrace_scope`; at `0` they may
attach to any of them, Threeward's helper tools included).

### The clipboard

The promise is the same everywhere: what Threeward copies is gone after
`clipboard.clear_after_seconds`, and nothing else you copied is touched.

- **Only Threeward's copy is wiped.** At the set time the clipboard is read back, and cleared
  only if it still holds exactly what Threeward put there.
- **Cleared by copying nothing.** `wl-copy --clear` did nothing under WSL, whose bridge to the
  Windows clipboard kept the text; an empty copy works on every desktop.
- **The timer lives on the application, not the vault screen.** Copy a password, lock, go and
  paste it is the normal way to work. Closing the window waits for the wipe. A newer copy's timer
  replaces an older one's, so an old timer never wipes a new copy early.
- **Marked as a secret.** The window app marks every copy with `x-kde-passwordManagerHint`, which
  KDE's Klipper and GNOME's clipboard managers honour by not keeping it in their history. (The
  Windows app does the same with Windows' own three formats, which also keep it out of Win+V
  history and the cloud clipboard.) The terminal app always copies with `wl-copy` or `xclip`,
  which cannot mark it, and says once that a clipboard history tool may keep its own copy.

**The Wayland rule.** Under Wayland a window can change the clipboard only while it is in front
*and* has had a click or key since it came there (GNOME ignored a change made right after the
user came back with Alt+Tab). After a copy, Threeward is not in front — you are pasting somewhere
else. And Avalonia does not say so: it reads back its own copy, "clears" it, and the desktop goes
on handing the password out. Tested on GNOME, it stayed pasteable until Threeward was closed.

So when the time is up:

1. **In front, and clicked or typed in since** — Threeward clears it itself.
2. **Otherwise, the desktop's own tools** — `wl-paste` and `wl-copy` on Wayland, `xclip` on X11 —
   which can do it from behind. On Wayland, if they are there but fail (behind the lock screen,
   say), it tries again every few seconds. On X11, if `xclip` fails, Avalonia's own clear takes
   over, which works from behind there.
3. **On Wayland without wl-clipboard**, nothing can clear it from behind. The wipe waits for your
   next click or key in Threeward, and the copy message says so and suggests installing
   wl-clipboard.
4. **On X11 without xclip**, Avalonia's own clear works from behind.

Two details: "on Wayland" means `WAYLAND_DISPLAY` is set *and* its socket is really there — under
WSL with systemd the variable is set while the socket is hidden, and the window app runs on X11.
And the tools run through `sh -c "exec …"`, two seconds at most, so `wl-copy`'s background copy
(it stays running to hand the text over) does not hold a pipe Threeward is waiting on.

### Wayland first, X11 for screen readers

`look.backend = "auto"` uses Wayland when there is one. Wayland keeps other programs from seeing
Threeward's window or the keys you type; on X11, any program on the same display can.

But Avalonia talks to screen readers (through AT-SPI) only from X11 — on Wayland, Threeward was
silent to them. So when a screen reader is on (the desktop's `org.a11y.Status`, which GNOME's
Orca and KDE's alike set) and there is an X display to go to, `"auto"` uses X11 and says on the
first screen what that costs: other programs can see its window and your keys. `"wayland"` keeps
them hidden (and the screen reader silent); `"x11"` always uses X11. With no Wayland at all,
Threeward runs on X11 anyway.

In the Linux window app every box and button has a spoken name, and the app announces itself as
Threeward (unset, screen readers said "Avalonia Application"). On Windows, screen readers work
through UI Automation; the 12-word lists read "Word 1 of 12: half".

### Tested on

Ubuntu 24.04, Debian 13, Fedora 45, Arch, openSUSE Tumbleweed, and a real GNOME desktop with a
TPM. The Linux chip tests run against swtpm, a software TPM, which can be given wrong PINs,
locked out and cleared as often as a test likes — sent the very commands Threeward writes to
`/dev/tpmrm0`, over a socket. No test ever gives a real chip a wrong PIN.
How to run them is in [DEVELOPING.md](DEVELOPING.md#the-tests-on-linux).

---

## The crest

Every vault has a small shield of its own. The unlock screen shows it as soon as the stick is in, so somebody
with two vaults sees which one it is. It is worked out from the vault's id. So nothing is stored for it, every
app on every PC and phone comes to the same one, and it stays the same after a re-key.

**It is a decoration and protects nothing.** The id is in the part of `vault.pv` that anybody can read, and a
copy of the stick shows the same crest. The right crest does not prove that a stick or an app is genuine.

1. Take the SHA-256 of `threeward crest:` followed by the vault's id, as UTF-8. Take the id as text, after the
   JSON of the header has been read: in the file itself, a `+` in it is written as `\u002B`.
2. Its first five bytes each choose from a list. The lists are in `src/PassVault.Core/Vault/Crest.cs`:

   | Byte | What it chooses | Which one |
   |---|---|---|
   | 0 | the colour of the shield | `byte mod 8` |
   | 1 | the second colour, always another one | `(the first + 1 + byte mod 7) mod 8` |
   | 2 | the metal, gold or silver | `byte mod 2` |
   | 3 | the shape the second colour has | `byte mod 16` |
   | 4 | the figure | `byte mod 24` |

3. Draw it in a box 40 wide and 48 high: the whole shield in the metal, the inside of it in the first colour,
   the shape in the second colour and cut off where the inside ends, and the figure in the metal. Fill every drawing by
   the non-zero rule, or the places where two petals of the flower overlap become holes.
4. In words, for the mouse and for a screen reader: "a {metal} {figure} on {first colour} and {second colour},
   {shape}".

That makes 43,008 crests (8 × 7 × 2 × 16 × 24). **The lists are frozen.** One more figure at the end of its list
would already give nearly everybody another crest. `tests/vectors.json` has some to check a new app with.

---

## Honest limits

1. A thief who takes **your PC and your stick together** can try PINs — but only as fast as the
   chip allows (on Windows, 32, then one every two hours), which is years for 4 digits. Someone
   with admin rights on that PC can reset the chip's count; then only the PIN's length protects
   you. On Linux the chip usually has no lockout password, so anyone who can reach it can reset
   the count — Threeward tells you, and a longer PIN is the answer.
2. **Malware on your machine while the vault is unlocked** reads everything. Every password
   manager on earth shares this. On Linux, `hide_memory` keeps your *other* programs out of
   Threeward's memory — but not out of the clipboard tools it starts, and not a program
   running as root or one that already controls your desktop.
3. Anyone holding the stick can copy the encrypted vault and attack the 12-word phrase
   forever. 128 bits means "forever" is the right word — but re-keying after a theft is
   still the correct move. It protects what you save from then on. The copy on the old stick, and
   any copy made of it, still opens with the old words, and with the PIN on a PC still set up for
   that stick. So change those passwords too, and set the other PCs up again.
4. **No chip, no chip-counted PINs.** On a PC without a TPM (or with `chip.use = "off"`), this
   PC's secret is only as safe as your files, and only the app counts wrong PINs. Threeward says
   so.
5. **`block_network` stops mistakes, not theft.** Local services Threeward talks to can still
   reach the network for it.
6. **With a screen reader on Linux, Threeward runs on X11**, where other programs can see its
   window and your keys — unless you choose `look.backend = "wayland"`.
7. **On Wayland without wl-clipboard**, a copied password stays on the clipboard until your next
   click or key in Threeward. The terminal app's copies are never marked secret, so a clipboard
   history tool may keep them.
8. **A phone is a weaker door than a PC.** A PC needs its stick too. On a phone, the phone itself and
   your finger, or your PIN, are enough. And the app counts the wrong PINs there, not the chip, so
   someone who can run their own code on your unlocked phone can get round that count. A lost phone
   keeps its copy of the vault, and nothing can take that back. If you think someone can open it,
   change the passwords that matter, and re-key from your PC, so that what they have opens no newer copy.
9. **Nobody has audited Threeward yet.** It is open source (GPL-3.0) from 1.1.0, so anyone can
   check this file against the code — but no independent review has been done so far.

---

## Cross-platform notes

- **On a phone the stick is not a key.** A phone app cannot see a stick by itself, only a file
  you pick from it, so the stick just carries a backup file over and its secret never goes to
  the phone. On iOS the master key is held in the Keychain with access control
  `.biometryCurrentSet` and accessibility `WhenPasscodeSetThisDeviceOnly`, sync off. On Android a
  chip key that only a strong fingerprint or face can use locks it. Either way, adding a face or a
  finger to the phone ends it, and the phone's own passcode never opens the vault.
- **The phone's PIN slot is its own thing** (see [The phone's own PIN slot](#the-phones-own-pin-slot)).
  Only the **recovery slot** travels inside `vault.pv`, so all apps agree on the one thing that has to
  be shared and nothing more.
- **Both phone apps only read in version 1.** They show credentials; they don't edit them. So the
  [sync](#sync-a-phone-and-a-computer-over-bluetooth) goes one way, and there is nothing to merge.
- Every entry carries a UUID, a last-changed time in milliseconds, and deletions are kept
  as tombstones rather than removed — so a sync both ways can be added later without a format change.
- `tests/vectors.json` holds fixed inputs and expected outputs. The C#, Swift and Kotlin
  tests all read that same file. If the platforms ever drift apart, that file catches it.
