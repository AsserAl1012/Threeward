# The iPhone app

Threeward for iPhone. Written on Windows against the frozen format in [../DESIGN.md](../DESIGN.md).
There is no Mac here, so GitHub's Macs do the compiling, on every push and pull request
(`.github/workflows/build.yml`):

- **`ios`** builds the format code (`PassVaultKit`) and runs its tests with `swift test`.
- **`ios-app`** builds the app for the iPhone Simulator, starts it there, and saves a picture
  of its first screen. Download it as **iphone-screenshot** from the run's page under Actions
  (kept 7 days). If the app crashes on start, the job fails.

It has never run on a real iPhone yet.

## What it does

Version 1 **only reads.** It shows your credentials; it does not change them. You make
changes in the Windows app and bring the vault file over again. That skips the entire
question of what happens when the same entry is edited in two places, which is the thing
that goes wrong in sync.

Three ways in, in the order you will use them:

1. **Face ID** — the master key sits in the Keychain behind `.biometryCurrentSet`.
2. **A 4-digit PIN** — for when Face ID says no.
3. **Your 12 words** — always works, and switches the PIN back on if it locked out.

## No USB, ever

An iPhone can only read a USB drive at all if it is a keypad-unlock model, and even then it
would be awkward. So the phone does not use the stick. It uses a copy of the encrypted vault
file, which you bring over with the **Back up** button in the Windows app.

The USB secret never touches the phone. That is deliberate: the phone is a second, weaker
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
  Tests/                 reads the SAME vectors.json and fixture vault the C# tests read

App/                     the SwiftUI app
  Sources/
    ThreewardApp.swift   locks itself the moment the app goes to the background
    Keychain.swift       the master key behind Face ID, plus this phone's own secret
    PhoneVault.swift     importing a vault, the three ways in, the rollback check
    UnlockView.swift     first run, Face ID, PIN, 12 words
    VaultView.swift      search, list, one credential
  project.yml            XcodeGen spec - there is no .xcodeproj in the repo on purpose
```

## On a Mac

```bash
# 1. The format code and its tests. No Xcode project and no iPhone needed.
cd ios/PassVaultKit
swift test
```

That opens `tests/fixture-vault.pv` — a real vault written by the Windows app — and checks
every credential comes back exactly, plus the shared `vectors.json`.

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

## If the app build fails

The format code already builds and passes its tests with `swift test`. The app is built by
Xcode instead, which is stricter in one known place:

- **`import Clibsodium`** in `Kdf.swift`. That module comes along with swift-sodium's `Sodium`
  product. If Xcode says *"No such module 'Clibsodium'"*, add
  `.product(name: "Clibsodium", package: "swift-sodium")` to the `PassVaultKit` target's
  dependencies in `Package.swift`.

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
