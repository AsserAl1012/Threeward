# The iPhone app

Threeward for iPhone. Written on Windows against the frozen format in [../DESIGN.md](../DESIGN.md).
There is no Mac here, so GitHub's Macs do the compiling, on every push and pull request
(`.github/workflows/build.yml`):

- **`ios`** builds the format code (`PassVaultKit`) and runs its tests with `swift test`.
- **`ios-app`** builds the app for the iPhone Simulator, starts it there, and saves a picture
  of its first screen. Download it as **iphone-screenshot** from the run's page under Actions
  (kept 7 days). If the app crashes on start, the job fails and its log shows the crash report.
  Then it play-tests the app (below).

It has never run on a real iPhone yet.

## The play-test

`App/UITests/ThreewardUITests.swift` is a UI test. It starts the app on an iOS 18 iPhone
Simulator and taps through it the way a person would, with the shared test vault
(`tests/fixture-vault.pv` - made-up data, its public 12 words are in `tests/fixture.json`):

1. the first screen, with nothing on the phone yet
2. brings the test vault in, which shows the unlock screen
3. types the 12 words
4. opens the vault; the app offers Face ID and a PIN, the test says "Not now"
5. the list: github.com and bank.example, and not the deleted entry
6. searches for "bank"
7. opens bank.example: email and notes show, the password is dots
8. shows the password
9. locks, which goes back to the unlock screen

At each step it saves a screenshot, then checks the screen shows what it should. If one does
not, the test fails, and so does the build. The screenshots are saved either way.

**Where to see them:** on GitHub, open the run under **Actions**, scroll down to
**Artifacts** and download **iphone-playtest** (kept 30 days). It is a zip of pictures named
`01-first-screen.png`, `02-unlock-screen.png` and so on, in the order they were taken. When
the test fails, Xcode also keeps its own pictures from around the failure.

**How the vault gets in:** the test does not drive the iOS file picker. It is Apple's screen,
not ours, and flaky to drive. Instead the test starts the app with `-importVault <path>`, and
"Choose your vault file" takes that file instead of opening the picker. The file still goes
through the same import code and checks as a picked one. This is in Debug builds only
(`#if DEBUG` in `UnlockView.swift`); a Release build does not have it at all.

**Not tested yet:** Face ID and the PIN. The Simulator cannot be relied on to answer Face ID,
and turning the PIN on saves a Face ID key as well.

On a Mac, after `xcodegen generate`: pick an iPhone Simulator in Xcode and press Cmd+U. The
screenshots are in the test report (the Report navigator).

## What it does

Version 1 **only reads.** It shows your credentials; it does not change them. You make
changes on the computer and bring the vault file over again. That skips the entire
question of what happens when the same entry is edited in two places, which is the thing
that goes wrong in sync.

Three ways in, in the order you will use them:

1. **Face ID** — the master key sits in the Keychain behind `.biometryCurrentSet`.
2. **A 4-digit PIN** — for when Face ID says no.
3. **Your 12 words** — always works, and switches the PIN back on if it locked out.

## The stick is not a key here

An iPhone app cannot see a USB stick by itself. Only you can, by picking a file from it. So the
stick is no key on the phone. It only carries a copy of the encrypted vault file over: press
**Back up** in Threeward on the computer, save the file on a stick, and plug the stick into the
phone. An iPhone 15 or newer (USB-C) reads it as it is, an older one needs Apple's Lightning to USB
adapter. Then **Choose your vault file** opens it.

The stick's secret never touches the phone. That is deliberate: the phone is a second, weaker
door into the same vault, so it gets its own protections (Secure Enclave-backed Keychain,
Face ID, device passcode) instead of a copy of the Windows ones.

## Names

- On the phone it is **Threeward**: the app name, the screen titles, the Face ID prompt.
- App id (bundle id): **`io.github.asseral1012.threeward`**. It cannot change after the
  first upload to Apple, so check it before then.
- The Keychain items use the same id as their service name, and the files live in
  `Application Support/Threeward`. No phone has the old PassVault names, so nothing moves.
- The format package keeps the folder and module name `PassVaultKit`. Nobody sees it.

## Layout

```
PassVaultKit/            a Swift package - the format, and nothing to do with screens
  Sources/PassVaultKit/
    Aead.swift           AES-256-GCM via CryptoKit
    Kdf.swift            Argon2id via libsodium
    Mnemonic.swift       the 12-word phrase
    KeyWrap.swift        unlocking the master key
    VaultFile.swift      reading vault.pv
    Entry.swift          one credential
  Tests/                 reads the SAME vectors.json and fixture vaults the C# tests read

App/                     the SwiftUI app
  Sources/
    ThreewardApp.swift   locks itself the moment the app goes to the background
    Keychain.swift       the master key behind Face ID, plus this phone's own secret
    PhoneVault.swift     importing a vault, the three ways in, the rollback check
    UnlockView.swift     first run, Face ID, PIN, 12 words
    VaultView.swift      search, list, one credential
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
