# Privacy

**Threeward collects nothing.** No account, no telemetry, no network. Your passwords stay on
your USB stick, on the PCs you set up, and on your phone if you bring them there. Nowhere else.

Last changed 2 January 2027. This covers Threeward 1.1.0 and later, on Windows and Linux, and its apps
for Android and iPhone.
Threeward was called PassVault up to version 1.0.2.

---

## What Threeward collects

Nothing at all.

- **No account.** There is no sign-up, no login and no profile.
- **No telemetry.** No usage counts, no crash reports of its own, no adverts, no tracking.
- **No network.** Threeward never connects to the internet or to any server — not to check your
  licence, not to look for updates, not for anything. It works with the network cable pulled
  out.
- **Bluetooth only when you press Sync phone** (new after version 1.3.0). Then your vault goes straight
  from this PC to your own phone, encrypted, and only after you press **Allow**. Threeward uses Bluetooth
  for nothing else. Somebody nearby can see that a sync is going on, but not what is in it.
- **No icons fetched.** The little logos next to sites like GitHub are built into the app.
  Fetching them would tell someone which sites you have passwords for.
- **On Linux it blocks itself from the network.** The setting `linux.block_network` is on unless
  you switch it off: Threeward then cannot open a network connection even by mistake.
  `threeward status` shows whether the block is working.

There is no server, so nobody — including me, the developer — can see your passwords, your
vault, or even whether you use Threeward.

---

## What stays on your stick and your PC

Everything Threeward keeps is on your own things. Threeward keeps its files in a folder called
**PassVault** — its first name — so set-ups made before the new name keep working.

| Where | What |
|---|---|
| Your USB stick, in the `PassVault` folder | Your vault (`vault.pv`), encrypted. The stick's part of the key (`keyfile.pvk`). The previous save of the vault, kept in case a save is cut short, encrypted too. |
| Each PC you set up: `%USERPROFILE%\PassVault` on Windows, `~/.local/share/threeward` on Linux | This PC's set-up (`machine.pvm`: the PIN's lock, the count of wrong PINs, and a secret sealed by the PC's chip). A spare copy of your vault, encrypted, in case the stick dies. Older spare copies that Threeward put aside (`vault-….pv`), encrypted too. |
| Your phone, if you bring your vault there (new after version 1.3.0) | A copy of your vault, encrypted. What lets your fingerprint, your face or a PIN open it on that phone, locked by the phone's own chip. The number of the newest copy it has seen. **Forget this phone** in the app deletes all of it. |
| Your PC's security chip (TPM) | A key that never leaves the chip. Without a TPM, this PC's secret is kept by Windows' own protection instead, or on Linux in a file only you can read. |
| Your settings, once you have saved any | `~/.config/threeward/config.toml` on Linux, `%USERPROFILE%\PassVault\config.toml` on Windows. |
| Your licence, only if you buy one | `licence.txt` in `%USERPROFILE%\PassVault` on Windows, in `~/.local/share/threeward` on Linux. It holds the name you gave when you bought it. |
| Backups you make | Wherever you choose to save them. They are encrypted. |

Your vault is encrypted with keys only you hold: your stick, your PC's chip and your PIN, or your
12 words. Nobody else can open it.

**Uninstalling leaves these files alone, on purpose.** The spare copy may be the thing that
saves you one day. If you want them gone, delete the folders yourself.

**Copied passwords.** When you copy a password, Threeward marks it as secret, so clipboard
history tools do not keep it (on Windows, that includes Win+V history and the cloud clipboard).
It is wiped after 20 seconds, if it is still what Threeward copied — on Linux you can change the
time with `clipboard.clear_after_seconds`. The Linux terminal app cannot mark copies as secret,
so a clipboard history tool may keep them.

**Screenshots.** On Windows, Threeward's windows show as black boxes in screenshots, screen
recordings and screen sharing, so a password on screen does not end up in a recording or a call.

---

## If you buy a licence

You never have to. The free version is complete.

On Windows, the button **Buy a licence in your browser** opens my website there, and only when you press
it. Threeward itself still connects to nothing. On Linux it shows you the address instead.

If you do buy one (£5 or more, once), two companies have a part in it:

- **[Polar](https://polar.sh) is the shop**, and legally the seller. It takes the card payment and the
  tax, and gives you a key. It has [its own privacy policy](https://polar.sh/legal/privacy-policy). I
  never see your card details.
- **[Cloudflare](https://www.cloudflare.com) runs my licence page.** There you paste the key and type the
  name the app should show. Any name you like will do. The page asks Polar if the key is real, makes your
  licence, and keeps neither the key nor the name. Like every company that runs websites, Cloudflare sees
  the internet address (IP address) of whoever opens a page.

Of each sale, Polar shows me your email address, what you typed for the bill, and what you paid. I use
that to answer you, and for nothing else. It is not sold, not shared, and not put on a mailing list. I
keep a record of each sale because UK tax rules ask for one.

Your licence is checked on your own PC, offline. Threeward never tells anyone it is installed,
or whether it is licensed.

Under UK data protection law you can ask me what I hold about you, and ask me to delete it
(except the sale record tax rules make me keep). To ask in private, or to get your money back, write to
<asseraldardiri657@gmail.com>.

---

## Outside Threeward

A few things around Threeward are not Threeward, and have their own rules:

- **The Microsoft Store.** If you get Threeward from the Store, Microsoft handles the download
  and updates under its own privacy statement.
- **Windows itself**, depending on your Windows settings, may send Microsoft a report when any
  program crashes — Threeward included.
- **GitHub.** If you write to me there, GitHub's privacy statement covers it. Ordinary issues and the
  forum are public; security reports sent privately are not (see [SECURITY.md](SECURITY.md)).

---

## If this ever changes

It changes here first, where anyone can see the history. Threeward will never start collecting
anything quietly. The code is open source (GPL-3.0), so anyone can check that what this page says
is what the app does.

## Questions

Ask in [the forum](https://github.com/AsserAl1012/Threeward/discussions/categories/q-a), where I and
other users answer. Everyone can read it, so write nothing private there. For a security problem,
please use the private route in [SECURITY.md](SECURITY.md) instead.
