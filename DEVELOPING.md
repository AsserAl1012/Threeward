# Building, running and shipping Threeward

Your side of it. Every command you need, on Windows and on Linux, and what each one is for.

The user-facing manual is [MANUAL.md](MANUAL.md). How it works underneath is
[DESIGN.md](DESIGN.md). How it looks and why is [UI.md](UI.md).

**About the name.** Threeward was called PassVault until version 1.0.2. Version 1.1.0 is the
first under the new name. Only what people see changed: the programs, the windows, the
installer. **The code keeps its first name** — the namespaces (`PassVault.Core`…), the project
folders (`src/PassVault.*`), `PassVault.sln`, `installer/PassVault.iss`, the brand files
(`brand/passvault*`), and the variables `PASSVAULT_CONFIG`, `PASSVAULT_STICKS`,
`PASSVAULT_MACHINE` and `PASSVAULT_LICENCE_KEY`. So do the data folders: Threeward keeps its files
in a folder called PassVault — its first name — on every stick and in `%USERPROFILE%\PassVault` on
Windows, so nothing breaks for anyone who already uses it. Do not "tidy" any of these to the new name. The full list, and why, is in
[DESIGN.md](DESIGN.md#the-name).

---

## What you need installed

| | | |
|---|---|---|
| **.NET 10 SDK** | required, on both systems | `dotnet --list-sdks` should show 10.x. (.NET 9 lost Microsoft's support on 10 November 2026.) On Linux, your distribution's package if it has 10, or Microsoft's `dotnet-install.sh --channel 10.0`. |
| **Inno Setup 6** | Windows, to build the installer | `winget install JRSoftware.InnoSetup` |
| **the `tss` group** | Linux, so the chip can check the PIN | `sudo usermod -aG tss $USER`, then log out and in |
| **wl-clipboard** or **xclip** | Linux, for the clipboard | wl-clipboard on Wayland, xclip on X11 |
| **swtpm, tpm2-tools** | Linux, for the chip tests | see [The tests on Linux](#the-tests-on-linux) |
| **A USB stick** | to test properly | any spare one |
| **A Mac** | only for the iPhone app | see [ios/README.md](ios/README.md) |
| **JDK 21, Android SDK** | only for the Android app | see [android/README.md](android/README.md) |

---

## Everyday commands

Run all of these from the repository root.

### Run the apps

```bash
dotnet run --project src/PassVault.App      # Windows: the window app, Threeward.exe
dotnet run --project src/PassVault.Linux    # Linux: the window app, threeward-gui
dotnet run --project src/PassVault.Cli      # both: the terminal app, threeward - full screen
```

### Try the Windows app without touching your own set-up

Run plainly, a build from the source uses this PC's real set-up in `%USERPROFILE%\PassVault`. Two
variables point it at test folders instead (PowerShell, both on the D: drive here):

```powershell
mkdir D:\play\stick, D:\play\pc -Force
$env:PASSVAULT_STICKS  = "D:\play\stick"   # this folder counts as a stick
$env:PASSVAULT_MACHINE = "D:\play\pc"      # and this one as the PC's own folder
dotnet run --project src/PassVault.App
```

`PASSVAULT_MACHINE` moves the PIN slot, the spare copy of the vault, `licence.txt` and
`config.toml`, and stops the move out of the old AppData folder. **It works in Debug builds only**,
which is what `dotnet run` makes. A Release build — the one people install — never looks at it.

- **Unplug your real stick first.** Real sticks are still found, and are used before the test folder.
- **Close the installed Threeward first.** Only one runs at a time: a second one just brings the
  first to the front, and that would be your real vault.
- **Clear `PASSVAULT_CONFIG`** if you have set it. It still decides where `config.toml` is.
- **Type right PINs only.** The set-up is a test one but the chip is this PC's real one: it counts
  every wrong PIN, shares the count with Windows Hello, and at 32 both lock for hours.

### Try what comes with a licence

Never sign a test licence with the real key. A Debug build trusts one key more than a Release build
does: the public key in `PASSVAULT_LICENCE_KEY`. This little program makes a throwaway key, and a
licence signed with it. Save it as `D:\play\throwaway.cs`, with the path to your copy of the source
in its first line:

```csharp
#:project D:\code\Threeward\src\PassVault.Core
using System.Security.Cryptography;
using System.Text;
using PassVault.Core.Licensing;

using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var licence = new Licence("Play Tester", "TEST-TEST-TEST", new DateOnly(2026, 12, 1), "owner");
var signature = key.SignData(Encoding.UTF8.GetBytes(licence.Canonical()), HashAlgorithmName.SHA256);
File.WriteAllText("test-licence.txt", LicenceKey.Write(licence, signature));
Console.WriteLine(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
```

Run it, then the app, in the window where the two variables above are set. **Without
`PASSVAULT_MACHINE` the test licence would be written over your real one.**

```powershell
cd D:\play
$env:PASSVAULT_LICENCE_KEY = dotnet run throwaway.cs   # writes test-licence.txt, gives back the public key
Get-Content test-licence.txt | Set-Clipboard           # ready to paste into the app
cd D:\code\Threeward
dotnet run --project src/PassVault.App
```

Every run makes a new key, so the licence of the run before stops counting. On Linux it is the same,
with `export PASSVAULT_LICENCE_KEY=$(dotnet run throwaway.cs)`.

### Run the tests

```bash
dotnet test
```

More than 400 tests. Most of the time goes on Argon2 and the TPM doing real work on purpose.

`DeviceSecretTests` use this PC's real TPM and never give it a wrong PIN: the chip counts every
wrong one, the count is shared with Windows Hello, and at 32 both lock for hours. Test refusals
with a stand-in, as `ChipPinTests` does — or, on Linux, with the software TPM below.

Some tests are for one system only. On the other system they return at once and show as passed,
so a green run on Windows says nothing about Linux. Run them on both. And one, `threeward licence` run
as a program, is only in a Debug build — a Release one would use your own folder. GitHub tests the
Release build, so run the tests here too.

The Android app has its own tests. The ones of its format code read the same shared files:

```bash
cd android && ./gradlew test      # gradlew.bat test on Windows
```

### Build everything

```bash
dotnet build
```

On Windows this builds every project. On Linux, name the project — see the next part.

---

## On Linux

Everything builds and runs on Linux except the Windows app (`src/PassVault.App`) and
`tools/IconMaker`, which are Windows only. The solution holds those two as well, so on Linux
name the project instead of building the whole solution:

```bash
dotnet build src/PassVault.Linux
dotnet build src/PassVault.Cli
dotnet test  src/PassVault.Tests
```

Under WSL, copy the repository into the Linux file system first (`~/…`, not `/mnt/d/…`).
Building on a Windows drive from WSL is slow.

### The tests on Linux

The tests run on Linux as they are. Two groups need more than the SDK.

**The chip tests** (`LinuxChipTests`) run against **swtpm**, a software TPM. Unlike a real chip,
it can be given wrong PINs, locked out and cleared as often as a test likes. Each run gets a
fresh one, set up with the lockout a Windows PC uses (32 wrong PINs, then one forgiven every two
hours), and it is stopped and deleted afterwards. These tests never touch a real chip.

- Threeward speaks to it over a **Unix socket**, with the very commands it writes to
  `/dev/tpmrm0` on a real PC. A device would take root to make (swtpm's CUSE or vTPM-proxy
  modes; WSL has no vTPM proxy at all), so the socket is the one difference. The tests point
  `LinuxChip.Device` at it.
- Nothing tidies up after Threeward there, as the kernel does behind `/dev/tpmrm0`. swtpm holds
  only three objects, so a command Threeward forgot to clear up after makes the tests that
  follow fail.
- The tests' own checks — the count of wrong PINs, the lockout, clearing the chip, an owner or
  lockout password — go through **tpm2-tools**, over the same socket
  (`TPM2TOOLS_TCTI=swtpm:path=…`). One test also seals with the tools exactly as 1.1.0 did and
  opens the result with Threeward, so set-ups made by 1.1.0 keep opening.
- They are in the "chip" collection, so nothing else runs while Threeward points at swtpm.

What to install for them:

| | |
|---|---|
| Ubuntu, Debian | `sudo apt install swtpm swtpm-tools tpm2-tools libtss2-tcti-swtpm0t64` (before Ubuntu 24.04 and Debian 13: `libtss2-tcti-swtpm0`) |
| Fedora | `sudo dnf install swtpm swtpm-tools tpm2-tools` |
| Arch | `sudo pacman -S swtpm tpm2-tools` |
| openSUSE | `sudo zypper install swtpm tpm2.0-tools libtss2-tcti-swtpm0` |

The tests look for `/usr/bin/swtpm` and `/usr/bin/tpm2_getcap`. **Where those are not
installed, the chip tests have nothing to run against and pass without checking anything** —
the run is green, and says nothing about the chip. Where they are installed but the software
TPM does not start, one test (`Where_the_software_TPM_is_installed_it_runs`) fails loudly and
says why, instead of a row of green ticks for nothing. So install them before you trust a run.

**The protection tests** (`LinuxProtectionTests`) run the terminal app as a program of its own,
in a fresh home folder, and read what `threeward status` says. Once switched on, the protections
cannot be undone, so they cannot be tried inside the test run itself. `dotnet test` builds the
terminal app for them.

If this PC has a real chip (`/dev/tpmrm0`), `DeviceSecretTests` use it — with the right PIN
only, as on Windows. You need to be in the `tss` group for that, or they fail with the message
that tells you to join it.

### Trying the apps without a stick

On Linux only what the desktop mounts under `/media/you` or `/run/media/you` counts as a stick.
For testing, any folder can be one:

```bash
mkdir -p "$HOME/fake-stick"
PASSVAULT_STICKS="$HOME/fake-stick" dotnet run --project src/PassVault.Linux
```

`PASSVAULT_STICKS` takes folders separated by `:` (`;` on Windows). The setting
`sticks.extra_places` does the same from the settings file. The terminal app's commands take any
folder anyway: `threeward init "$HOME/fake-stick"`.

### Publishing the Linux builds

The tarball script below does this for you. By hand, each program becomes one self-contained
file:

```bash
dotnet publish src/PassVault.Cli   -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/linux
dotnet publish src/PassVault.Linux -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/linux
```

Out come `threeward` and `threeward-gui`. Self-contained means .NET is inside each one, so
nobody has to install .NET. `IncludeNativeLibrariesForSelfExtract` puts the native libraries
that Avalonia and Terminal.Gui bring inside the file too, so each program really is one file.
They need glibc 2.27 or newer.

### The tarball

```bash
sh packaging/linux/make-tarball.sh
```

Run it on Linux with the .NET 10 SDK, from any folder. It publishes both programs as above, adds
the files below, and writes `dist/threeward-<version>-linux-x64.tar.gz` — about 75MB. It reads
the version from `src/Directory.Build.props`.

| In the tarball | |
|---|---|
| `threeward` | the terminal app |
| `threeward-gui` | the window app |
| `install.sh` | installs for you alone, no root: the programs into `~/.local/bin`, the menu entry into `~/.local/share/applications`, the icon into `~/.local/share/icons`. Then it says what the system still needs — the `tss` group, wl-clipboard or xclip — with the command for that family of distributions, and whether `~/.local/bin` is in your PATH yet. |
| `uninstall.sh` | removes the programs, the menu entry and the icon. Never the vault (it is on the stick), this PC's set-up (`~/.local/share/threeward`) or the settings (`~/.config/threeward`). |
| `threeward.desktop` | the menu entry. It starts the window app with `DOTNET_EnableDiagnostics=0` already set, so the app does not have to restart itself to shut .NET's debugging socket (see [DESIGN.md](DESIGN.md#linux-protections-linuxprotection)). |
| `threeward.png` | the icon — `brand/passvault-256.png`, renamed |
| `README.txt` | what it is, how to install it, what it needs |
| `LICENSE` | the GPL-3.0 |
| `NOTICES.txt` | whose work is inside the programs, and its licences |

Running a newer tarball's `install.sh` over an older install upgrades it: the same places, and
the vault and settings are left alone.

**Check a tarball before shipping it.** Unpack it in a fresh account or a fresh VM, run
`./install.sh`, open Threeward from the menu, then run `./uninstall.sh` and check
`~/.local/share/threeward` and `~/.config/threeward` are **still there**.

1.1.0 was tested on Ubuntu 24.04, Debian 13, Fedora 45, Arch, openSUSE Tumbleweed, and a real
GNOME desktop with a TPM.

---

## The terminal app

`threeward` (`src/PassVault.Cli`) does the everyday work of the window apps without a window, on
Windows and on Linux: set up a stick and a PC, open the vault, add, change and delete, import and
back up. Replacing a stick is in the window apps only. Useful for testing, scripting and setting
up a stick quickly.

```bash
dotnet run --project src/PassVault.Cli -- find              # list the sticks Threeward can see
dotnet run --project src/PassVault.Cli -- init   "E:\"      # set up a stick, prints the 12 words
dotnet run --project src/PassVault.Cli -- enrol  "E:\"      # set this PC up: 12 words, then a PIN
dotnet run --project src/PassVault.Cli -- status "E:\"      # what is on the stick and on this PC
dotnet run --project src/PassVault.Cli -- list   "E:\"      # show credentials
dotnet run --project src/PassVault.Cli -- add    "E:\"      # add one
dotnet run --project src/PassVault.Cli -- import "E:\" passwords.csv   # bring in a browser's export
dotnet run --project src/PassVault.Cli -- backup "E:\" D:\backups      # save a backup file, no PIN
dotnet run --project src/PassVault.Cli -- forget            # undo this PC's setup
dotnet run --project src/PassVault.Cli -- generate          # print a new strong password
dotnet run --project src/PassVault.Cli -- config            # every setting, where the file is, anything wrong in it
dotnet run --project src/PassVault.Cli -- config init       # write the settings file, every setting explained
dotnet run --project src/PassVault.Cli -- licence           # whose copy this is
dotnet run --project src/PassVault.Cli -- licence add licence.txt   # add one - without a file, it is pasted in
dotnet run --project src/PassVault.Cli -- licence remove    # take it off this PC
```

On Linux the stick is a folder, such as `"/media/you/STICK"`. There, `status` also says how the
protections stand right now, asked of Linux itself.

`list`, `add` and `import` use your PIN if the PC is set up, and your 12 words if it is not.
`import` reads the file before it asks, so a wrong file never costs a PIN try.

`licence` never needs the stick or the PIN. It ends with 0 when all is well — the free version is all
well too — and with 1 when the licence is not a valid one, so a script can tell.

`--set key=value` changes one setting for one run. It can go anywhere on the line, as many
times as you like: `--set generator.length=32`. The settings, their defaults and their safe
ranges are in [DESIGN.md](DESIGN.md#settings).

**With nothing after it**, in a terminal, it opens full screen. Keys: `/` search, `c` copy
password, `u` copy username, `r` show, `n` new, `e` edit, `d` delete, Ctrl+L lock, `q` quit. In
the edit screen Ctrl+S saves, Esc only says how to leave (it is Terminal.Gui's quit key, and
once closed Threeward from there), and Cancel leaves. Piped or run from a script, it prints its
help instead.

### Starting from a clean slate

To wipe everything and test the first-run experience, on Windows:

```bash
dotnet run --project src/PassVault.Cli -- forget
```
```bash
rm -r "E:\PassVault"
```
```bash
rm -r "$env:USERPROFILE\PassVault"
```

On Linux:

```bash
dotnet run --project src/PassVault.Cli -- forget
```
```bash
rm -r "/media/you/STICK/PassVault"
```
```bash
rm -r ~/.local/share/threeward ~/.config/threeward
```

> `forget` deletes this PC's set-up, `machine.pvm`, and the chip-sealed secret inside it goes
> with it. On Windows it also deletes the old no-PIN chip key from before 1.0.2, if one is left.
> It keeps the spare copy of the vault, because that is a backup. The vault on the stick is
> untouched — you just need your 12 words to set the PC up again.

---

## The logo and the icon

The logo is real geometry in `tools/IconMaker`, not a picture file. Every size is drawn
fresh rather than scaled from one bitmap. IconMaker runs on Windows only.

```bash
dotnet run --project tools/IconMaker
```

Writes into `brand/` (the file names keep the first name):

- `passvault.ico` — 16 through 256, what the Windows app and installer use
- `passvault-16/32/48/256.png` — the Linux tarball ships the 256 one as `threeward.png`
- `passvault-wordmark.png` — the logo with the name, Threeward
- `installer-large*.bmp`, `installer-small*.bmp` — the wizard artwork at 100/125/150/200%

Change the shape by editing the `Mark()` function, then run it again. **The scaled BMPs
matter** — without them Inno draws the artwork at 100% into a slot sized for the user's
actual scaling and clips it.

---

## The unlock drawings

What plays while a vault opens (`look.unlock`) is made in two steps. `tools/drawings/scenes` has the
drawings themselves, one file each: SVG that CSS moves, to open in a browser and change by hand.
`tools/drawings/bake.mjs` turns them into the Lottie files that both window apps play. Those are built into
the programs. **Never change a Lottie file by hand**: the next run would write over it.

```bash
node tools/drawings/bake.mjs cat
```

[tools/drawings/README.md](tools/drawings/README.md) says how to draw one: the size, the three parts, and
the colours that change with the colour scheme. How the apps play them is in
[DESIGN.md](DESIGN.md#the-unlock-drawings).

A new drawing also needs:

- a line in `UnlockDrawing.All` (`src/PassVault.Core/Config/UnlockDrawing.cs`): its name in `config.toml`,
  and the one on the settings screens. Both settings screens and the check of `config.toml` take their list
  from there, and so do the tests;
- its name in `Settings.Template`, which is what `config init` writes. A test looks for it;
- a line in the manual's table, under "While your vault opens";
- the new number, wherever it says "eight": `LicenceText.Adds`, LICENCE.md, the manual and `index.md`. A
  test compares the first one with the list;
- a look at it in both apps, in a dark scheme and a light one. `UnlockDrawingTests` checks the rules, for
  example that no colour of the default look is left over in another scheme. It cannot see.

---

## Building the Windows installer

Two commands, in this order.

**1. Publish the app, self-contained:**

```bash
dotnet publish src/PassVault.App/PassVault.App.csproj -c Release -r win-x64 --self-contained true -o dist/app -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:SatelliteResourceLanguages=en
```

Self-contained means .NET is inside the app, so there is no runtime for the user to install
and nothing to agree to. Single-file with compression takes it from 151MB across 253 files to
78MB across 9. The leftover DLLs are native ones, WPF's and Skia's (it plays the unlock drawings), which
cannot go in the bundle. The two text files are the licence and [NOTICES.txt](NOTICES.txt).

**2. Compile the installer:**

```bash
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\PassVault.iss
```

Out comes `dist/Threeward-1.3.0-setup.exe`, about 59MB. It installs for the current user only,
so there is no administrator prompt.

> Inno Setup installs per-user via winget, so it is under `%LOCALAPPDATA%\Programs`, not
> Program Files. If you installed it another way, adjust the path.

### Testing the installer without clicking through it

```bash
.\dist\Threeward-1.3.0-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```
```bash
& "$env:LOCALAPPDATA\Programs\Threeward\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES
```

A fresh install goes in `%LOCALAPPDATA%\Programs\Threeward`. Installed over 1.0.2, it stays in
the folder PassVault was in, `%LOCALAPPDATA%\Programs\PassVault` — Inno keeps an upgrade where
it was — so the uninstaller is there too.

After uninstalling, check `%USERPROFILE%\PassVault` is **still there**. The uninstaller is
meant to leave vault data alone, and that is worth re-checking whenever the script changes.

### Releasing a new version

```powershell
powershell -File packaging\launch.ps1 release 1.3.0
```

It changes the version in the **two** places it lives, and in the download names README, MANUAL
and DEVELOPING show, then commits, tags `v1.3.0` and pushes. GitHub builds the downloads from
that tag and drafts the release (see [Building on GitHub](#building-on-github)). By hand, the two
places are:

- `src/Directory.Build.props` — `Version`. Every program takes its version from here: the
  Windows app (its file and assembly versions follow it), the terminal app, the Linux window
  app, and the Linux tarball's name.
- `installer/PassVault.iss` — `AppVersion`.

The build refuses to go on if they disagree, or if a tag is not the version they say.

**The "Known problems" in [HELP.md](HELP.md) are yours to keep right.** They name the version people can
download, and what the next one fixes. Once the release is out, take out what it fixed.

Leave `AppId` alone. It is how Windows knows an install is an upgrade rather than a second
copy.

### Building on GitHub

`.github/workflows/build.yml` runs on every push to `main`, every pull request and every
version tag, on GitHub's own Windows, Linux and Mac machines:

- **Windows:** builds everything, runs the tests, publishes the app, builds the installer with
  Inno Setup, and checks the Store package still builds with `make-msix.ps1`. Three `DeviceSecretTests` are left
  out: they only check something on a PC with a TPM chip, the machines have none, and they
  would show as passed without checking anything.
- **Linux:** installs swtpm and tpm2-tools first, so the chip tests really run (on Ubuntu 24.04
  the swtpm library is called `libtss2-tcti-swtpm0t64`), then runs the tests and builds the
  tarball.
- **The iPhone app, on Macs:** `ios` builds the format code in `ios/PassVaultKit` and runs its
  tests, which read the same `tests/vectors.json` and fixture vault the C# tests read. `ios-app`
  builds the app for the iPhone Simulator. Two UI tests then play through the app there with
  the fixture vault, one of them on a small iPhone with the largest text. They check each screen
  and save a picture of each step (the `iphone-playtest` and `iphone-se-playtest` downloads, kept
  30 days). See [ios/README.md](ios/README.md).
- **The Android app:** `android` runs its tests, builds it and checks that it has no right to use the
  internet (the `threeward-android-test` download, kept 30 days). `android-phones` then plays through
  it on five emulators, from Android 8 to 16 (the `android-playtest-...` downloads, kept 30
  days). See [android/README.md](android/README.md).
- **The website:** builds it the way GitHub Pages does, so a page that would not build shows up
  here first.
- **A version tag** (`v1.3.0`) also drafts the GitHub release: the installer, the tarball and
  `SHA256SUMS.txt`, with notes listing the pull requests since the last release. Nobody sees a
  draft until you publish it. Not the Store package: the one the build makes has the local test
  identity, so Partner Center would refuse it. The package for Partner Center is built with
  `packaging\launch.ps1 store` and the Store's own identity (LAUNCH.md, the checklist).

The downloads are built on every run, not only for releases, so a release is never the first
time they are built. Each run's files can be downloaded from its page under Actions.

**Code signing.** On a version tag, once the repository has the SignPath variables
(`SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`) and secret (`SIGNPATH_API_TOKEN`), the
build signs `Threeward.exe`, builds the installer from it, then signs the installer: two
requests, because SignPath cannot reach inside an Inno Setup installer. Each waits up to an hour
for you to approve it in SignPath. The two artifact configurations SignPath needs are in
`packaging/signpath/`. Without the variables those steps are skipped, and the downloads are
unsigned, as before.

### Upgrades, and what must survive one

Running a newer setup over an older install upgrades it in place. No uninstall first.

**Tested end to end, not assumed** - installed 1.0.0, set up a stick, a PIN, a credential and
a licence, then installed 1.0.1 over the top:

| | |
|---|---|
| Installed Apps | one entry, 1.0.1 - not two copies |
| `vault.pv`, `machine.pvm`, `device.bin` (before 1.0.2) | untouched |
| `licence.txt` | untouched, still verifies |
| The PIN | still opens the vault |
| The credential | still there, password intact |

Re-run that check whenever the installer script changes. The failure mode is silent and
severe: a user who loses `machine.pvm` (or, before 1.0.2, `device.bin`) loses their PIN, and
one who loses `licence.txt` looks unlicensed. Both would be blamed on the update, correctly.

**1.1.0 has one more job: the new name.** The program is now `Threeward.exe`. Installed over
1.0.2, the installer deletes the old `PassVault.exe` and the PassVault shortcuts (the Start menu
folder and the desktop one) — otherwise they would sit beside the new ones, one of them out of
date. The data folders keep their name, so nothing in `%USERPROFILE%\PassVault` moves. When you
test the upgrade from 1.0.2, also check that Installed Apps shows one Threeward entry, that no
`PassVault.exe` is left in the install folder, and that no PassVault shortcut is left in Start
or on the desktop.

### How users actually get updates

The app never checks for updates, because it never contacts anything - that is the same
promise that keeps the vault private. So the channel does it instead:

- **Microsoft Store** (planned) - Windows updates it automatically. The Store does the network,
  not Threeward, so the promise holds exactly as written.
- **winget** (planned, alongside the Store) - `winget upgrade`. Same: the package manager does
  the network.
- **Direct download** - they run the new setup over the old install.
- **Linux** - they download the new tarball and run its `install.sh`. It replaces the programs
  and leaves the vault and settings alone.

**Do not add an update checker to the app.** It would be the only outbound connection in the
product and it would undo the one claim that makes Threeward different. On Linux,
`linux.block_network` would refuse it anyway. If you ever want one, it has to be opt-in, off by
default, and triggered by a button - and the Store route already covers it for free.

---

## Licences

Threeward is open source under the GPL-3.0 from 1.1.0 ([LICENSE](https://github.com/AsserAl1012/Threeward/blob/main/LICENSE)), and the free
version is complete. A licence is a one-time purchase (£5, or more if the buyer chooses) for the paid features —
a sale, not a donation. What it buys is in [LICENCE.md](LICENCE.md). Never call help or support a part
of it: help is the same for everybody ([HELP.md](HELP.md)), and Polar, the shop it is planned for, does
not allow selling support. These commands make and check licences.

### Once, ever

```bash
dotnet run --project tools/LicenceMaker -- keygen
```

Writes your private key to `~/.passvault-signing-key` and prints the public half. Add that
public half as one line of `LicenceKey.PublicKeys` in `src/PassVault.Core/Licensing/Licence.cs`. The
key file and the licence's text markers (`-----BEGIN PASSVAULT LICENCE-----`) keep the first name,
so every licence already issued still verifies.

> **Back up that private key.** Lose it and you can never sign another licence with it. Its line stays
> in the list all the same: take it out, and every licence it signed stops verifying. It is outside
> the repository on purpose and `.gitignore` covers the filename.

### More than one key

A licence is good if any key in `LicenceKey.PublicKeys` signed it. The list has two: the key at home, and
the shop's own (from step 5 under [The shop](#the-shop)). That way a leak at the shop never touches the key
at home. If the shop's key leaks:

1. Make a new pair for the shop, as in step 5, and put its public half where the leaked one was. Not
   with `keygen`: that is only for the key at home. **Never delete the key at home to make another** —
   nobody can make it again.
2. Release the next version the same day, and put its number on the licence page (in `shop/worker.js`).
   Until it is out, the page gives out licences that no version takes.
3. From that version on, licences signed with the leaked key stop counting. Its buyers get a fresh
   one from the licence page, with the key they already have. Every licence signed at home goes on
   working.

Until they have it, those buyers are back on the free version, which is complete: a licence never has
anything to do with opening a vault.

LICENCE.md, HELP.md, the manual, both licence screens and the licence page tell buyers about this swap, and
that it is free. Never promise more than that anywhere.

### The shop

[Polar](https://polar.sh) sells the licence. It takes the payment, the VAT and the refunds, and gives every
buyer a key. The **licence page** (`shop/worker.js`) turns that key into a Threeward licence: it asks Polar
if the key is real, and signs a licence with the name the buyer types. It runs on Cloudflare Workers, free
for 100,000 requests a day. One licence takes two.

So nobody sends licences by hand. The page keeps nothing, and the same key always gives a licence with the
same number, in whatever name is typed: a buyer who lost theirs comes back and gets it again. If Polar or
Cloudflare ever closes, sign them by hand, as below. Every licence already sold goes on working.

If somebody puts their key on the internet, disable it in Polar: Catalog, Benefits, License Keys. The page
then refuses it. Licences already made with it go on working. The page takes any key of this shop, so
before you ever sell a second thing with keys, make it ask Polar for this one's `benefit_id` too.

Try the page with a made-up Polar and a throwaway key. GitHub does the same for every change:

```bash
node shop/test.mjs
```

There are two of everything. `shop/wrangler.toml` has the settings of both:

| | Test shop | Real shop |
|---|---|---|
| Polar | [sandbox.polar.sh](https://sandbox.polar.sh), where no money moves | [polar.sh](https://polar.sh) |
| Licence page | [threeward-licence-test.threeward.workers.dev](https://threeward-licence-test.threeward.workers.dev) | [licence.threeward.workers.dev](https://licence.threeward.workers.dev) |
| Who takes its licences | a Debug build that is told to (step 5) | every version with the shop's line in `LicenceKey.PublicKeys` |

**How it was set up**, and how to do it again. Do steps 1 to 6 for the test shop first. Then do them for the real
one, **with `live` in place of `test` in every command**, and step 7. You need [Node](https://nodejs.org) and two
free accounts, at Polar and at Cloudflare. Turn on two-step login at both.

1. **What a buyer gets.** In Polar: Catalog, Benefits, Create Benefit. Make two, and **set Visibility to Visible
   on both**. Polar starts on Hidden, and then buyers pay and never see their key.
   - Type **License Keys**. Description: "Your key". Key prefix: `THREEWARD`. Leave the expiry and the limits off.
   - Type **Custom**. Description: "Get your licence". Private note, with the address of this shop's page:

     ```markdown
     Open [licence.threeward.workers.dev](https://licence.threeward.workers.dev), paste your key and type your name. You get your licence straight away. Lost it? Do the same again, any time.
     ```
2. **The licence.** First Settings, Payments: Default payment currency **British Pound**, Default tax behavior
   **Inclusive**. Without the second, Polar adds the tax on top in some countries. Then Catalog, Products:
   "Threeward licence", a one-time purchase, **Pay what you want**, at least £5, and £5 suggested. Attach both
   benefits, the key first. Under Checkout Page, say what the licence brings and which version it needs. Then
   Catalog, Checkout Links: make a link for it, with the website as Return URL. That link is the Buy button on
   the website.
3. **The page's settings.** Fill in `shop/wrangler.toml`. `POLAR_ORG` is in Polar under Settings, General,
   "Organization ID". Then look at your address in Cloudflare, under Workers & Pages: Cloudflare makes one from your
   email address, and every buyer would see it. Ours is `threeward`. Change it **before** you give
   the address to anybody, because the old one stops working.
4. **The page.** The login asks Cloudflare for the rights it needs, and no more. The second command prints the
   page's address. A new address can take a minute before it answers:

   ```bash
   npx wrangler login --scopes account:read user:read workers_scripts:write
   npx wrangler deploy -c shop/wrangler.toml --env test
   ```
5. **Its signing key.** First run `node shop/test.mjs` once more: it stops if anything but the key would go to
   Cloudflare. Then this makes the key and hands it straight over. It is never on the screen or on the disk, and
   Cloudflare never shows it to anyone. If it gets lost, make another:

   ```bash
   dotnet run --project tools/LicenceMaker -- shopkey | npx wrangler secret put SIGNING_KEY -c shop/wrangler.toml --env test
   ```

   It prints the public half:
   - For the **test** shop: put it in the environment variable `PASSVAULT_LICENCE_KEY` and start a Debug build
     with `PASSVAULT_MACHINE` set, as under [Try what comes with a licence](#try-what-comes-with-a-licence).
     That build takes the licence you buy in step 6. **Never put this one in the app's list**: anybody can "buy"
     in the test shop without money.
   - For the **real** shop: the command ends in `--env live`, and Cloudflare's tool must answer with the name
     `licence`. Only then add the public half as one line to `LicenceKey.PublicKeys`. Release that
     version **before** the first sale, because older versions refuse the shop's licences. The page tells buyers
     which version they need: if it is not 1.3.0, change the number in `shop/worker.js` and deploy again.

   When you are done: `npx wrangler logout`. Until then, your login at Cloudflare is in a file on this PC.
6. **Buy one.** Make a discount code of 100% (Catalog, Discounts), open the checkout link and buy with it. Polar
   then asks for no card. In the test shop, use the email address you sign in to Polar with: it sends mail to
   nobody else. If Polar refuses an address, load the page again before you type another one, because its button
   does nothing after that. Then do what the note says, and add the licence to the app.
7. **Only for the real shop.** In Polar: Finance, Account, Submit for review. It asks for your ID, a bank account,
   the website and an email address, which every buyer can see. Polar sends that address a code, and the button
   stays grey until you type it in. Nobody can pay before Polar says yes: it took a minute. **Never buy
   with your own card**: Polar can block your account for that. Buy as in step 6, and put the licence into the
   version you released. Only then does the Buy button go on the website.

After a change to `shop/worker.js` or `shop/wrangler.toml`, run the deploy command again. The key stays.

### By hand

```bash
dotnet run --project tools/LicenceMaker -- issue "Their Name"
```

For a gift, or without the shop. It prints a block. Send it to them. They paste it into the window app, on Windows or on Linux, or add it
with `threeward licence add`. It never expires and never contacts anything.

### Checking one

```bash
dotnet run --project tools/LicenceMaker -- check path\to\licence.txt
```

Verifies it exactly the way the app does.

### What the code asks

One question, for everything that comes with a licence:
`LicenceStore.Load(MachineStore.DefaultFolder)` gives the licence, or null for the free version. It
never throws, not even over a file it may not read. **Nothing about safety may ever ask it**, and
nothing may nag: the button in the top bar is the only place that brings it up. The exceptions are for
somebody who has asked for colours or a drawing that come with a licence. In `config.toml`: then they are
told on the first screen, once a run, why they do not see them (`Settings.Colours` and
`Settings.Drawing`). And with **Save** on the settings screen: then the licence comes up before anything
is written, and `Settings.NeedsLicence` names what it is for. That is the same in both window apps. Which
colours are free is said in one place, `Look.IsFree`. All the drawings come with the licence.

The words on the licence screens are `LicenceText`, for both window apps too. When an extra is built,
change `Adds` there, and the same list in LICENCE.md, the manual and the website.

---

## What lives where

```
README.md         what Threeward is, on one page
MANUAL.md         the user manual
HELP.md           the known problems, short answers when something goes wrong, and where to ask
DESIGN.md         how the crypto, the file format and the Linux side work - the format is FROZEN
UI.md             the design system and the rules behind it
LICENCE.md        the GPL in plain words, and what buying a licence gets you
LICENSE           the GPL-3.0 itself
NOTICES.txt       whose work is inside the programs, and its licences - goes into every download
SECURITY.md       how to report a security hole privately
PRIVACY.md        what Threeward collects: nothing
LAUNCH.md         getting into the Microsoft Store, and getting people to use it
DEVELOPING.md     this file

src/Directory.Build.props   the version of every program
src/PassVault.Core/       all the logic, no screens - shared by Windows and Linux
  Crypto/                 AES-256-GCM, Argon2id, BIP-39, key wrapping, the password generator
  Vault/                  reading and writing vault.pv, the open vault
  Usb/                    finding sticks, the keyfile, safe writes
  Machine/                this PC's secret (the TPM on Windows, LinuxChip on Linux), machine.pvm,
                          enrolment, recovery, Unlocker, LinuxProtection, the Linux clipboard
  Config/                 the settings (config.toml and --set), the default look and the colour
                          schemes (Look.cs), and the unlock drawings (UnlockDrawing.cs)
  Resources/              the 2,048 words of the recovery phrase, and the unlock drawings as Lottie files
  Import/                 importing the CSV a browser or another password manager exports
  Licensing/              the offline licence check
  Sync/                   the computer's half of a sync with a phone. The radio is BluetoothLink.cs in each window app
src/PassVault.App/        the Windows window app (WPF) - Threeward.exe
src/PassVault.Cli/        the terminal app, Windows and Linux - threeward (full screen: Tui.cs)
src/PassVault.Linux/      the Linux window app (Avalonia, Wayland first) - threeward-gui
src/PassVault.Tests/      more than 400 tests
src/PassVault.Sync/       an old test for a sync over the home network. Not used: it goes over Bluetooth

ios/                      the iPhone app - built on GitHub's Macs
android/                  the Android app, and the vault format in Kotlin (format/) - reads only
tests/                    vectors.json and two fixture vaults, shared with the Swift and Kotlin tests
brand/                    the logo, the .ico, the installer artwork
installer/                the Inno Setup script (Windows)
packaging/linux/          the Linux tarball: make-tarball.sh, install.sh, uninstall.sh,
                          the menu entry, README.txt
tools/IconMaker/          draws the logo (Windows only)
tools/drawings/           the unlock drawings, and what makes Lottie files of them (Windows only)
tools/LicenceMaker/       issues licences - never ship this
shop/                     the licence page: a buyer's key from Polar in, a licence out
dist/                     what the builds write - not in git
```

---

## Things that will trip you up

**The Windows app's exe is `Threeward.exe`, not `PassVault.App.exe`.** `AssemblyName` is set in
the csproj so the installed file has the right name. Up to 1.0.2 it was `PassVault.exe`. The
Linux projects do the same for `threeward` and `threeward-gui`.

**Icon glyphs must go in a `TextBlock` with the `Glyph` style, never as a Button's `Content`.**
`TextFormattingMode="Display"` — which is what makes small text sharp — breaks symbol fonts,
and MDL2 glyphs come out as empty boxes. The `Glyph` style opts back into `Ideal`.

**Colours are declared as `<Color>` first, brushes derived from them.** A brush handed out by
`StaticResource` is shared and frozen, and animating it throws.

**`App.xaml` is empty on purpose; styles go in `Styles.xaml`.** `App.Paint` puts the colours of the
look in place first and loads the styles after them — as the app starts, and again when the settings
screen has saved a new look. A style anywhere else keeps the colours it was made with. The default
colours are `Look.Standard` in `src/PassVault.Core/Config/Look.cs`. [UI.md](UI.md#colour-schemes) says
how a scheme is made and how to add one.

**SkiaSharp brings an 84 MB file that nobody needs**, `libSkiaSharp.pdb`. It is for finding faults inside
Skia, and .NET puts it beside the Windows app and into the installer. The target `WithoutSkiasSymbols` in
`PassVault.App.csproj` leaves it out. Look at the size of `dist/app` after every new version of SkiaSharp.

**The two SkiaSharp packages go together.** `SkiaSharp.Skottie` in the Linux app has to be the version of
the SkiaSharp that Avalonia brings, because both use the one library inside it. A new Avalonia can mean a
new number there. Keep the Windows app at the same one, so that a drawing looks the same in both.

**A new package brings somebody's work with it, and most licences ask that the name and the terms go with
every copy.** `NOTICES.txt` is for that. It names everything that is in a download, and not what is only
used to build or to test. After a new package, or a new version that brings others with it, compare it
with `dotnet list <project> package --include-transitive`. Its last two parts are files out of the packages
themselves, copied whole: `THIRD-PARTY-NOTICES` of `skiasharp.nativeassets.win32` and of
`microsoft.netcore.app.runtime.win-x64`. Copy them again when those two move on.

**A new look makes everything in the vault window again, from its XAML** (`MainWindow.Redraw`). So what
has to last belongs in a field of `MainWindow` and not only in a control. And what a control gets from
code belongs in `Build` or `Fill`: the constructor and `OnLoaded` run once, and after the first **Save**
in the settings it would be missing.

**Every window of ours starts with three lines**: `InitializeComponent()`, `TextSize.Apply(this)` for
`look.font_size`, and `ScreenGuard.Protect(this)` to keep it out of screenshots. (In the vault window the
first two are in `Build`, because they are needed again for a new look.) One that opens over the vault
window goes through `MainWindow.ShowOver`: then the countdown goes on, and what is done in it counts as
use. The vault can lock while it is open, and closes it then. So look whether the vault is still open
before you do anything with its answer.

**`tests/vectors.json` and the fixture vaults are read by the C#, the Swift and the Kotlin
tests, by path.** Do not copy them anywhere. That would let the two platforms drift apart
while both test suites stayed green, which is exactly what they exist to prevent.

**Never change `DESIGN.md`'s file format.** Every app implements it — Windows, Linux and the
iPhone — and the moment it breaks is somebody's real recovery.

**.NET 9 cannot make an unnamed key on the TPM provider** — `CngKey.Create` fails with "Invalid
flags specified". `DeviceSecret` makes each key under a throwaway name and deletes it once the
chip-wrapped copy is taken. When that broke, the chip looked absent and every set-up quietly
used the weaker fallback, so check a TPM with Windows' own `Tbsi_GetDeviceInfo`, not by making
a key.

**This PC's folder is `%USERPROFILE%\PassVault`, not AppData.** A Microsoft Store (MSIX) build
redirects new AppData folders into a private copy and deletes it on uninstall. That includes
running Threeward from inside another packaged app, such as a terminal in the Claude desktop app.

**Shell scripts and the `.desktop` file must keep Linux line endings.** `.gitattributes` makes
git check them out that way on Windows too. An editor that saves them with Windows line endings
breaks them on Linux.

**A .NET debugger cannot follow the Linux programs.** The first thing both do is start
themselves again with `DOTNET_EnableDiagnostics=0`, which shuts .NET's debugging socket — the
debugger's way in as well as an attacker's — and then mark themselves undumpable. Switching
`linux.hide_memory` off does not change the first part. Debug the shared logic through the
tests, or on Windows, where none of this happens.

**Joining the `tss` group needs a new login.** Until you log out and back in, Linux still
refuses to open the chip, and Threeward still tells you to join the group you just joined.

**Under WSL the Linux window app runs on X11.** With systemd, WSL sets `WAYLAND_DISPLAY` but
hides its socket, and Threeward checks the socket is really there. So WSL does not test the
Wayland clipboard rule or Wayland's protection of the window — test those on a real desktop.

---

## Still to do

- **Check TPM and USB detection work inside an MSIX package.** This decides whether the free
  Microsoft Store route is possible, and nobody has documented it. Do this before any Store work.
  A Store package is planned — see [LAUNCH.md](https://github.com/AsserAl1012/Threeward/blob/main/LAUNCH.md).
- **The Windows window app uses only the `look` settings from `config.toml` so far**, the ones on its
  settings screen, and still has its own copy of the unlock rules instead of `Unlocker`.
- **An independent security audit.** None has been done yet. See [SECURITY.md](SECURITY.md).
- **Run the iPhone app on a real iPhone.** GitHub's Macs play-test it in the Simulator only.
  [ios/INSTALL.md](ios/INSTALL.md) says how to put it on a phone without paying, and what to try there.
- **Try the sync with real phones and real Bluetooth.** So far only pretend ones have had the vault
  from it. What is not built: a Mac that sends, and changes made on the phone that come back. See
  "Sync" in [DESIGN.md](DESIGN.md).
- A few small UI items listed at the end of [UI.md](UI.md).
