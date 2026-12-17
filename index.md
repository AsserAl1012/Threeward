---
title: Threeward
---

Threeward keeps your passwords, usernames and emails, on Windows and Linux.

To open them you need three things at once: **your USB stick**, **your PC's security chip** (the
TPM) and **your PIN**. If you lose the stick, a **12-word phrase** gets everything back.

Nothing is ever sent anywhere. No account, no cloud, no telemetry.

## Download

**[Get the latest version](https://github.com/AsserAl1012/Threeward/releases/latest)**, for
Windows 10 and 11 and for 64-bit Linux.

- **Windows:** `Threeward-<version>-setup.exe`. It installs for you alone, with no admin prompt.
- **Linux:** `threeward-<version>-linux-x64.tar.gz`. Unpack it and run `./install.sh`.

Both have .NET inside, so there is nothing else to install first. `SHA256SUMS.txt` beside them
lets you check a download is the one published here. The Windows installer is not code-signed
yet, so Windows may warn you before it runs. A Microsoft Store version is planned.

## Free and open source

Threeward is free and open source, under the
[GPL-3.0](https://github.com/AsserAl1012/Threeward/blob/main/LICENSE). The free version is
complete. A one-time licence (£25) buys the paid features and support:
[what it gets you](LICENCE.md).

Threeward has **not had an independent security audit yet**.

## Read more

- [The manual](MANUAL.md): how to set it up and use it, on Windows and Linux
- [How it works](DESIGN.md), and [what it cannot protect you from](DESIGN.md#honest-limits)
- [Privacy](PRIVACY.md): what it collects, which is nothing
- [Security](SECURITY.md): how to tell us about a problem, privately
- [The source code](https://github.com/AsserAl1012/Threeward)
