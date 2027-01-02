# The Android app

Threeward for Android 8 and newer, in Kotlin, against the frozen format in
[../DESIGN.md](../DESIGN.md). It is built and tested on an ordinary PC and on GitHub.

**It is a test version.** It has only run in the Android emulator so far, never on a real phone.
Try it with a made-up vault first, not with your real one. Press **Forget this phone** in between.

## What it does

Version 1 **only reads.** You bring over a copy of your vault, open it, search, show and copy. You
make changes on the computer, and **Sync** gets the newest vault from there over Bluetooth.

Three ways in:

1. **Fingerprint or face** — the master key is locked by a key inside the phone's security chip,
   which only a strong fingerprint or face can use. If a finger or face is added to the phone, that
   key destroys itself and the app asks for the 12 words.
2. **A PIN of its own**, 6 to 12 digits — also tied to the security chip, so it can only be guessed
   on this phone. The tenth wrong PIN in a row deletes it.
3. **Your 12 words** — always work. Right after they open the vault, and only then, the app asks
   whether a fingerprint or a PIN may open it too. So nobody can add one to a vault you left open.

The phone's own PIN, pattern or password never opens the vault. People see you type that.

## Bringing your vault over

Press **Back up** in Threeward on the computer. Then copy that file to the phone with a USB cable, or
open it from a USB stick with an adapter. In the app, press **Choose your vault file**. The file is
encrypted, but do not send it by email or put it in a cloud: then somebody else has a copy to try
words on.

To get newer passwords on the phone, press **Sync** there and **Sync phone** on the computer, with the
vault open on both. [The manual](../MANUAL.md#your-phone) says how it goes, and what to do when it does not.
Or bring the file over again.

The app refuses a copy that is older than one it has already opened. It keeps the copy from before until
the new one has opened, in case the file was cut off on the way. It also refuses a different vault, so that
a wrong tap cannot replace yours: press **Forget this phone** first if you want that.

## What protects it on the phone

- **No internet.** The app does not have the permission, and GitHub fails the build if a library
  brings it along.
- **Bluetooth only on the Sync page.** Android asks you the first time. Only a computer that has your vault
  open gets any further than finding the phone: [../DESIGN.md](../DESIGN.md), "Sync".
- **No backups.** The vault copy stays out of Google's cloud backup and does not move to a new phone.
- **It locks** when it leaves the screen, and after five minutes without a touch. What was typed but
  not used yet, like half of your 12 words, goes when the app leaves the screen.
- **A copied password is wiped from the clipboard** within a minute, also when you have left the app.
- **No screenshots**, and a blank card in the list of recent apps.
- **Other apps stay out of the screen.** From Android 12 on they cannot lay a window over it. From
  Android 14 on only apps that say they are an accessibility tool, like a screen reader, can read it.
  Android asks you before an app gets that right. Say no to one you do not know.
- The keyboard is asked not to learn your words, and the phone's own password saver does not see them.
  The keyboard itself does see what you type. Use the one that came with the phone.

A phone is still a **weaker second door** than the computer. There it takes the stick, that one PC and
the PIN. On the phone, the phone itself and your finger or your PIN are enough.

## Try it

1. Open the latest **Build** run on `main`:
   https://github.com/AsserAl1012/Threeward/actions/workflows/build.yml?query=branch%3Amain
2. Under **Artifacts**, download **threeward-android-test** and unzip it (you need to be signed in to
   GitHub). Each one is kept for 30 days.
3. Copy `app-release.apk` to the phone and tap it. Android asks whether you allow apps from this place.

Each download is signed with a new throwaway key, so Android will not put it over an older one.
Uninstall the old one first. That deletes the vault copy in it, but nothing on your computer or stick.

## Layout

```
format/        the vault format in plain Kotlin, no Android in it - reads the SAME vectors.json
               and fixture vaults as the C# and Swift tests
sync/          the phone's side of the sync in plain Kotlin, no Android and no Bluetooth in it - reads
               the same sync-vectors.json as C# and Swift
app/           the app
  MainActivity.kt      the start, the lock when it leaves the screen, the colours
  PhoneVault.kt        the vault copy, the ways in, the check for older copies
  Chip.kt              keys in the phone's security chip
  FingerprintKey.kt    the master key, locked by the chip and a finger
  PinKey.kt            the master key, locked by the chip and a PIN, and the count of wrong PINs
                       (PinKeyTests.kt)
  Rules.kt             the app's own rules, tested on any PC (RulesTests.kt)
  UnlockScreen.kt      first run, the ways in, "Forget this phone"
  VaultScreen.kt       search, the list, one credential, the clipboard
  SyncScreen.kt        gets the newest vault from the computer
  SyncRules.kt         what a vault from the computer has to pass first, tested on any PC (SyncRulesTests.kt)
  BluetoothServer.kt   the phone's Bluetooth, for the sync
  AboutScreen.kt       the version, and whose work is inside (assets/NOTICES.txt, with the licences)
playtest/      a second app that taps through the first one and checks every screen (PlayTest.kt)
playtest.sh    runs it on a test phone and fetches the pictures
```

## Build it

You need JDK 21 and the Android SDK (platform 37), with `ANDROID_HOME` pointing at it.

```bash
cd android
./gradlew test lintDebug assembleRelease      # gradlew.bat on Windows
```

The app is then in `app/build/outputs/apk/release/app-release.apk`. To try it in the emulator:
`adb install -r` that file. For the fingerprint, add one in the phone's settings and press the
pretend finger with `adb emu finger touch 1`.

`assembleDebug` makes a version for working on the app: screenshots work in it, and its files can be
reached with a cable. Never put a real vault in that one.

## The play-test

It does what a person would do: bring a vault over, type the 12 words, choose a PIN, search, make the
mistakes people make, try ten wrong PINs, and forget the phone. It checks what every screen says and
takes a picture of each step. The vault in it is the made-up one from `../tests`.

Start an emulator, then:

```bash
./gradlew :app:assembleDebug :playtest:assembleDebug
./playtest.sh app/build/outputs/apk/debug/app-debug.apk pictures
```

It wipes Threeward on that emulator first. It stops when it finds a real phone and no emulator.

GitHub runs it for every change on five test phones, from Android 8 to 16: one is very small, one has
the biggest text, and one is a tablet. The pictures are in the downloads **android-playtest-…** of each
**Build** run.

## Before the first real version

- [ ] Try it on real phones, old and new: the security chip, the fingerprint, and a forced restart in the
      middle of wrong PINs are not the same in an emulator
- [ ] On a Samsung phone: does its own clipboard history keep a copied password?
- [ ] A signing key that is kept for good: every update needs the same one
- [ ] F-Droid and a download on GitHub
