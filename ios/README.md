# The iPhone app

Threeward for iPhone. Written on Windows against the frozen format in [../DESIGN.md](../DESIGN.md).
There is no Mac here, so GitHub's Macs do the compiling, on every push and pull request
(`.github/workflows/build.yml`):

- **`ios`** builds the format code (`PassVaultKit`) and runs its tests with `swift test`.
- **`ios-app`** builds the app for the iPhone Simulator and play-tests it there (below). If the app
  crashes, the job fails and its log shows the crash report.
- **`ios-ipa`** builds `Threeward.ipa`, the app for a real iPhone. [INSTALL.md](INSTALL.md) says how to
  put it on yours.

It has never run on a real iPhone yet.

## The play-test

`App/UITests/ThreewardUITests.swift` is a UI test. It starts the app on an iOS 18 iPhone
Simulator and taps through it the way a person would, with the shared test vault
(`tests/fixture-vault.pv` - made-up data, its public 12 words are in `tests/fixture.json`):

1. the first screen, with nothing on the phone yet
2. brings the test vault in; the app says so and asks for the 12 words
3. types the 12 words with a typo in one, which the app quotes. Leaves the app and comes back: the box is
   empty and the message gone, and shaking the phone, which offers to undo typing, does not bring the
   words back
4. types them right, which opens the vault; the app asks what else may open it
5. chooses the PIN 123456, which is refused
6. chooses a better one, and the PIN is on
7. turns Face ID on; iOS asks whether the app may use it
8. says yes and shows a face, and Face ID is on
9. the list: github.com and bank.example, and not the deleted entry
10. searches for "bank"
11. opens bank.example: email and notes show, the password is dots
12. shows the password
13. locks, which goes back to the unlock screen
14. types a wrong PIN, which is counted
15. types the right one, which opens the vault
16. opens the app switcher, where nothing of the vault may show
17. goes to the home screen and back, which has locked the vault
18. shows Face ID a face it does not know, which opens nothing, and presses Cancel
19. shows it the right one, which opens the vault
20. starts the app again, with 45 seconds instead of five minutes until it locks itself, opens the
    vault with the PIN and keeps touching the screen: it stays open
21. lets go, and it locks itself and says why
22. brings over a vault file that was cut off on the way, which still looks like one
23. opens it, which cannot work: the app puts the copy from before back, and that one opens
24. brings over another vault, which is refused
25. brings over a vault older than the newest one the phone has seen, which is refused
26. damages the phone's own record of what it has seen: then no vault is let in
27. presses "Forget this phone", which asks first
28. says yes, and is back at the first screen
29. brings the cut-off file over again, which is the only copy now: the app says what will help
30. looks at **About Threeward**: the version, and whose work is inside
31. goes to the home screen and looks at the app's icon

A second, shorter one runs at the same time in the tightest fit there is: an **iPhone SE**, with its
small screen, home button and Touch ID, and the **largest text** iOS has. It brings the vault over,
turns on Touch ID and a PIN, opens a credential, locks, and opens the vault again with the PIN and with
a finger. Then it opens the Sync page, which has to say that this phone has no Bluetooth: the Simulator
has none. Every button must be within reach, also while the keyboard or the keypad covers half of the
screen.

At each step both save a screenshot, then check the screen shows what it should. If one does
not, the test fails, and so does the build. The screenshots are saved either way.

**Where to see them:** on GitHub, open the run under **Actions**, scroll down to
**Artifacts** and download **iphone-playtest** and **iphone-se-playtest** (kept 30 days). Each is a zip
of pictures named `01-first-screen.png`, `02-unlock-screen.png` and so on, in the order they were
taken. For a step that failed there is a text file too, with everything that was on the screen.

**How the vault gets in:** the test does not drive the iOS file picker. It is Apple's screen,
not ours, and flaky to drive. Instead the test starts the app with `-importVault <path>`, and
"Choose your vault file" takes that file instead of opening the picker. The file still goes
through the same import code and checks as a picked one. `-lockAfter <seconds>` makes it lock sooner
than after five minutes. Both are in Debug builds only (`#if DEBUG`); a Release build does not have
them at all.

**What only a real iPhone can show.** The Simulator runs the same code as a phone, but Apple's
stand-ins answer it. Its security chip is only software. Its Face ID believes whatever the test tells
it. And its Keychain hands the key over without asking, also after the faces on the phone have
changed, where a real one has destroyed it. And it has no Bluetooth at all, so there the sync is only
tested up to the radio. The list in [INSTALL.md](INSTALL.md) goes through these.

On a Mac, after `xcodegen generate`: pick an iPhone Simulator with Face ID in Xcode, tick Features >
Face ID > Enrolled in the Simulator, and run `testMainPath` with the diamond next to it. For
`testSmallIPhone` pick an iPhone SE and tick Touch ID > Enrolled. The screenshots are in the test
report (the Report navigator).

## What it does

Version 1 **only reads.** It shows your credentials; it does not change them. You make
changes on the computer, and **Sync** gets the newest vault from there over Bluetooth. That skips
the entire question of what happens when the same entry is edited in two places, which is the thing
that goes wrong in sync.

Three ways in, the same as in the [Android app](../android/README.md):

1. **Face ID**, or Touch ID on an iPhone with a home button — the master key sits in the Keychain
   behind `.biometryCurrentSet`. If a face or finger is added to the phone, it is gone and the app asks
   for the 12 words.
2. **A PIN of its own**, 6 to 12 digits — tied to the phone's security chip (the Secure Enclave), so it
   can only be guessed on this phone. The tenth wrong PIN in a row deletes it.
3. **Your 12 words** — always work. Right after they open the vault, and only then, the app asks
   whether Face ID or a PIN may open it too. So nobody can add one to a vault you left open.

The phone's own passcode never opens the vault. People see you type that.

It locks when it leaves the screen, and after five minutes without a touch. What was typed but not
used yet, like half of your 12 words, is gone then too, and so is a message that quotes it.

The first time, you bring the vault over as a file (below). After that, press **Sync** on the phone and
**Sync phone** on the computer, with the vault open on both. [The manual](../MANUAL.md#your-phone) says how
it goes, and [../DESIGN.md](../DESIGN.md), "Sync", how it is kept safe. The app uses Bluetooth only while
that page is open. iOS asks you about it the first time.

When you bring a vault file over, the copy from before stays until the new one has opened. A file that
was cut off on the way cannot cost you your vault: the app puts the old copy back and says so. If you
changed your 12 words in between, the old copy still opens with the old ones. Another vault than the one
on the phone is refused until you press **Forget this phone**.

It remembers the newest copy of each vault it has opened, and refuses an older one: an old copy put
back would quietly undo a password change. If that record is ever damaged, it says so and lets
nothing in until you press **Forget this phone** and bring your vault over again.

It never goes online: there is no code for that in it. Its copy of your vault stays out of iCloud, and out of
the backups a computer makes of the phone.

The app takes only Apple's own keyboard. Others can send what you type to whoever made them.

The app switcher shows an empty card instead of your vault. Screenshots are another matter: an iPhone
app cannot forbid them, as the Android app does. So a password only shows while you ask for it.

## The stick is not a key here

An iPhone app cannot see a USB stick by itself. Only you can, by picking a file from it. So the
stick is no key on the phone. It only carries a copy of the encrypted vault file over: press
**Back up** in Threeward on the computer, save the file on a stick, and plug the stick into the
phone. An iPhone 15 or newer (USB-C) reads it as it is, an older one needs Apple's Lightning to USB
adapter. Then **Choose your vault file** opens it.

The stick's secret never touches the phone. That is deliberate: the phone is a second, weaker
door into the same vault, so it gets its own protections (the Secure Enclave, Face ID, a PIN of its
own) instead of a copy of the Windows ones.

## Names

- On the phone it is **Threeward**: the app name, the screen titles, the Face ID prompt.
- App id (bundle id): **`io.github.asseral1012.threeward`**. It cannot change after the
  first upload to Apple, so check it before then.
- The Keychain item uses the same id as its service name, and the files live in
  `Application Support/Threeward`. No phone has the old PassVault names, so nothing moves.
- The format package keeps the folder and module name `PassVaultKit`. Nobody sees it.

## Layout

```
PassVaultKit/            a Swift package - the format, and nothing to do with screens
  Sources/PassVaultKit/
    Aead.swift           AES-256-GCM via CryptoKit
    Kdf.swift            Argon2id via libsodium
    Mnemonic.swift       the 12-word phrase
    KeyWrap.swift        unlocking the master key with the 12 words
    PinKey.swift         unlocking it with the phone's PIN, and the count of wrong PINs
    VaultFile.swift      reading vault.pv
    VaultCopy.swift      the phone's copy of vault.pv, and the rules for bringing one over
    Records.swift        the newest copy this phone has opened: older ones are refused
    SyncFromComputer.swift   the phone's side of a sync, without the Bluetooth
    SyncNoise.swift      the handshake and the sealing: Noise, with CryptoKit
    SyncLink.swift       the computer, as two plain streams of bytes
    SyncRules.swift      what a vault from the computer has to pass before it is taken
    Entry.swift          one credential
  Tests/                 reads the SAME vectors.json, sync-vectors.json and fixture vaults the C# tests read

App/                     the SwiftUI app
  Sources/
    ThreewardApp.swift   locks when the app leaves the screen, or nobody touches it for five minutes
    Keychain.swift       the master key behind Face ID
    PhoneVault.swift     importing a vault, the three ways in, the lock
    UnlockView.swift     first run, the ways in, "Forget this phone"
    VaultView.swift      search, list, one credential
    SyncView.swift       gets the newest vault from the computer
    BluetoothPeripheral.swift   the phone's Bluetooth, for the sync
    AboutView.swift      the version, and whose work is inside
    Look.swift           the buttons and boxes, brass on near-black
  NOTICES.txt            what AboutView shows: the names and licences of what is inside, and the app's own
  Assets.xcassets/       the colours, the logo, and the app icon: the same shapes as tools/IconMaker
                         draws, but square, because iOS rounds the corners itself
  UITests/
    ThreewardUITests.swift   the play-test
  project.yml            XcodeGen spec - there is no .xcodeproj in the repo on purpose
```

## On a Mac

```bash
# 1. The format code and its tests. No Xcode project and no iPhone needed.
cd ios/PassVaultKit
swift test
```

That opens `tests/fixture-vault.pv` and `tests/fixture-vault-2.pv` — real vaults written by the
Windows app — and checks every credential comes back exactly, plus the shared `vectors.json`.

```bash
# 2. The app itself.
brew install xcodegen
cd ios/App
xcodegen generate
open Threeward.xcodeproj
```

Pick an iPhone Simulator and press Run; the Simulator needs no Apple account. For your own
phone, set your team under Signing & Capabilities first.

## Settings worth knowing

- **iOS 16** and up, iPhone only, portrait only.
- **Swift 5 language mode** (`SWIFT_VERSION: "5.0"`). Swift 6 mode turns every concurrency
  warning into an error. Move to it once the app has built cleanly in 5. (Xcode only takes
  4.0, 4.2, 5.0 or 6.0 there, which is why the old "5.9" had to go.)
- `Info.plist` and `Threeward.xcodeproj` are made by `xcodegen generate` and are in
  `.gitignore`. Change `project.yml`, never them.

## libsodium

`Kdf.swift` calls libsodium directly with `import Clibsodium`. So `Package.swift` asks
swift-sodium for its `Clibsodium` product (just libsodium), not its `Sodium` product (a Swift
wrapper nothing here uses). Asking for `Sodium` would only bring `Clibsodium` in by luck, and
Xcode would compile the unused wrapper too.

`Package.swift` names one commit of it, so every build has the same one inside, and nobody can put
another in its place. To take a newer one, change it there.

## Watch the memory units

libsodium takes memory in **bytes** (67108864). The header stores **KiB** (65536), because
that is what the Windows library wants. Mixing them up still "works" on both sides while
being a thousand times weaker, so it is converted in exactly one place:
`KdfSettings.memoryBytes`. The test `testArgon2idGivesTheSameKeyAsTheFrozenVector` checks it.

## Costs, honestly

Building and the Simulator are free on GitHub. A real iPhone is where money starts:

- A free Apple ID signs the app onto your own phone for 7 days at a time. A paid developer
  account ($99/year) makes that permanent and is the only way to TestFlight and the App Store.
- **Rent a Mac by the hour** — Scaleway M1 is roughly €0.10/hour — for anything that needs
  Xcode in front of you.
- **A used Mac mini M1** — around $300–400 if you will keep updating the app for years.

## Before the first real version

- [ ] Try it on a real iPhone, with the list in [INSTALL.md](INSTALL.md)
- [ ] A paid Apple developer account, then TestFlight and the App Store
