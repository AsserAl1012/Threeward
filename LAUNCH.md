# Launching Threeward

How to get Threeward into the Microsoft Store, and how to get people to use it and pay for
it — with no money to spend. Threeward was called PassVault up to version 1.0.2; 1.1.0 is the
first version with the new name.

Researched September 2026, then fact-checked: 86 claims confirmed, none disproved, 5 left
uncertain. Prices, fees and rules change, so check the linked source before acting on any
number. Anything marked *(unconfirmed)* is a best reading of thin evidence.

Updated 4 December 2026 with the decisions made since, 13 December 2026 with the website, the
automatic builds and one launch checklist - [The launch checklist](#the-launch-checklist), at the end
- and 17 December 2026 with the Store account, the £5 price and the tip jar.

---

## The short version

- **Go through the Microsoft Store.** It is the only free way to get rid of the "Windows
  protected your PC" warning. The Store signs the app for you, the developer account is free,
  and Microsoft takes nothing when you sell the licence yourself.
- **The two app changes the Store needed are done** (1.0.2): this PC's files moved out of
  AppData, and the TPM key now lives inside `machine.pvm`, so a Store uninstall loses nothing.
- **The PIN is fixed** (1.0.2): the PC's chip now checks it and counts wrong guesses, so
  someone with the PC and stick together can no longer try every PIN in a few hours.
- **Four of the five decisions are made**: open source under GPL-3.0 and the new name Threeward
  (1.1.0), an Individual Store account, and a £5 licence (17 December 2026; it was £25). **One is
  still yours**: your address on the website. It is listed at the end.
- **Linux is new in 1.1.0**: a terminal app and a window app, in one download that needs
  nothing else installed. It widens who can use Threeward.

---

## Part 1 — The Microsoft Store

### Why the Store and not a signed installer

| | Store (MSIX package) | Our Inno installer |
|---|---|---|
| Who signs it | Microsoft, free | Us — a certificate costs about £120–240 a year |
| "Windows protected your PC" | Never shown | Shown on every new version |
| Smart App Control (Windows 11) | Should pass *(unconfirmed — test it)* | Blocks it, and there is no per-app exception |
| Cost | Free | Certificate every year |

- The cheaper signing service (Azure Artifact Signing, about $10 a month) takes companies in the
  UK, but *individual* developers only in the USA and Canada. SignPath Foundation signs free for
  open source projects, and Threeward is one (GPL-3.0). The automatic build is ready for it; the
  conditions, and two doubts, are in [the checklist](#the-launch-checklist), step 13.
- Once listed, the website's download button can be the Store badge. Visitors get a trusted
  install with no warning. This only works while the Store app is **free** — so sell the
  licence ourselves.
- **Selling the licence outside the Store is allowed.** Microsoft takes nothing. We tick the
  "third-party purchase" box in Partner Center and put the price range in the Store description.
- winget users get the Store build too, through winget's built-in Store source.

Sources: [signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options),
[Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies),
[Store web installer](https://learn.microsoft.com/en-us/windows/apps/distribute-through-store/how-to-use-store-web-installer-for-distribution).

### Two changes to the app first — done in 1.0.2

A Store app is "packaged". Windows quietly redirects anything a packaged app creates in
AppData into a private folder, and **deletes that folder when the app is uninstalled**. That is
exactly when the spare copy is needed. We already saw this redirection for real, on this PC.

1. **Move this PC's files out of AppData.** `machine.pvm`, `device.bin` and the spare
   vault move from `%LOCALAPPDATA%\PassVault` to `%USERPROFILE%\PassVault`. Nothing outside
   AppData is redirected. Not Documents: Windows 11 backs that up to OneDrive by default. The
   app moves the old folder across once, for anyone who already has it. The folder keeps the
   name PassVault — Threeward's first name — on purpose, so set-ups made before the rename
   keep working. The folder on every stick is called PassVault for the same reason.
2. **Keep the TPM key with our own files.** Windows stores our TPM key as a file in
   `AppData\Local\Microsoft\Crypto`, so it can be redirected and deleted too. It was on this
   PC; on a PC where that folder already existed it might not be, so it would vary from PC to
   PC. Where it happens, `device.bin` could never be opened again after a reinstall. The
   fix — tested on this PC's TPM by the research —
   is to keep the chip-wrapped key in our own file. It is about 20 lines, needs no special
   permission, and still only works on this PC. Done: it lives in `machine.pvm`, next to the
   PIN slot, so the two can never be written out of step.

Microsoft does have a switch to turn the redirection off, but it is meant for games and the
Store refuses it for other apps. Do not plan around it.

Sources: [how packaged apps see AppData](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes),
[flexible virtualization](https://learn.microsoft.com/en-us/windows/msix/desktop/flexible-virtualization).

### The account: Individual or Company — still your decision

**This cannot be changed after creating it**, so decide first.

- Microsoft says Individual accounts are for things *not* done "in relation to their trade or
  profession". Selling a licence is trade, so a **Company account is probably required**. The
  App Developer Agreement (section 2) makes the choice a formal statement: "By choosing an
  Individual or Company account type during the Store Account sign-up process, you thereby
  declare such status." Store policy 10.14 says the same, and adds that a Company account is needed if a
  reasonable consumer would take the app's name or the publisher name for a business - so an
  Individual account publishes under your own name, and even the app name "Threeward" could be
  questioned *(unconfirmed)*.
- A second reason: policy 10.8.3 says Individual accounts cannot require "financial
  information", and lists "passwords" and "recovery phrases". It is aimed at banking and crypto
  apps, but a reviewer could apply it to a password manager *(unconfirmed)*.
- **No domain means no Company account.** Its email must be on your own domain: the sign-up
  refuses Gmail, Outlook, iCloud, Proton and the like. So with no domain (decided 13 December
  2026), only an Individual account is possible today.
- **Individual**, as of December 2026: free; sign in with your personal Microsoft account (a
  Gmail address can be its login); an ID check with a government photo ID and a selfie, taken on
  your phone (run by AU10TIX); then name, email, phone, address and the publisher display name.
  The account type, the country and probably the display name cannot be changed later, and an
  email that has an Individual account cannot open a Company account afterwards.
- **To ask Microsoft first:** a support ticket at https://aka.ms/windowsdevelopersupport.
  `storesupport@service.microsoft.com` is only for problems with the free Individual sign-up,
  and `reportapp@microsoft.com` for the review of an app already submitted.

What a Company account needs, as a UK sole trader:

| Need | Cost |
|---|---|
| Registration | Free (since May 2026) |
| A D-U-N-S number | Free option exists |
| An email on your own domain — Gmail is not accepted | A domain, about £10 a year. **Only needed for a Company account.** One of the Threeward domains (see [The name](#the-name--decided-threeward)) covers it. |
| Phone, address and email shown publicly (EU rules) | A P.O. box or voicemail number is accepted |

Always start at **storedeveloper.microsoft.com**. Other routes still show the old paid sign-up.

### What could get the Store submission refused

- **Testers without a USB stick or TPM.** The rules say the app must be testable. The first
  screen already says clearly when no stick is plugged in, and without a TPM we fall back to
  Windows' own protection. The certification notes must walk testers through it step by step.
- **Black screenshots.** Our screen protection blacks out testers' screenshots. Say so in the
  certification notes, and take the Store listing screenshots with
  `--allow-screen-capture`.
- **The second Start-menu tile**, "Threeward (screen sharing allowed)", which starts the app
  with `--allow-screen-capture`. Microsoft's docs say packages with more than one app fail
  certification; Python's Store package has several anyway. Have a fallback ready — a
  right-click Jump List entry, or a switch on the unlock screen. The fallback costs less than
  it sounds: only screen magnifiers, remote help (TeamViewer, AnyDesk) and NVIDIA Instant
  Replay need the tile. Windows Remote Desktop is let through on its own, and screen readers
  read Threeward through Windows' accessibility interface, not by capturing the screen, so
  they work without it (the 12-word lists read out as "Word 1 of 12: half").
- **"Uses all system resources".** The Store shows this for every full desktop app. One line
  in the description should explain it, so it does not put off security-minded buyers.
- A **privacy policy page** is required, even though Threeward collects nothing. **Written:**
  [PRIVACY.md](PRIVACY.md), short and plain enough to link from the listing. Its web address is
  the website's privacy page: https://asseral1012.github.io/Threeward/PRIVACY.html, and
  https://threeward.com/PRIVACY.html once the site has its domain.
- An **age rating** questionnaire, about 10 minutes, free.

Certification takes up to three working days. Expect about a week the first time.

### The steps, in order

They are in [The launch checklist](#the-launch-checklist), at the end, with everything else, in one
order: steps 6 to 9 are the Store.

---

## Part 2 — Getting it noticed with no money

### The PIN — fixed in 1.0.2

It was: the chip unlocked this PC's secret without asking for the PIN, and the "10 wrong
tries" limit lived in the app. Someone with **both** the PC and the stick could skip the app and
try all 10,000 four-digit PINs in a few hours.

Now **the chip itself checks the PIN.** It counts wrong ones on its own — on this PC (and
Windows' usual settings), 32, then one more every two hours. So trying every 4-digit PIN takes
**over two years**, and 6 digits effectively forever. Checked on this PC's real chip: a wrong
PIN is refused by the chip and its counter goes up. PINs can now be 4 to 12 digits.

What is left, and must be said plainly in the threat model: someone with **admin rights** on
that PC can reset the chip's count, and then only the PIN's length protects you. That is the
reason for longer PINs.

### Who it is for

**People who do not want their passwords in anyone's cloud — Google's, Apple's, Microsoft's or
a password company's — and would never set up KeePass.**

Not for, yet: people who need their phone and browser autofill today. Say that plainly rather
than let them find out.

The pitch, in one line:

> Your passwords open only with three things together: your USB stick, your PC's security
> chip, and your PIN. No cloud, no account, no subscription — and you own it.

The name says the same thing: Threeward, three guards.

Two things to lead with:

- **LastPass**, fined £1.2 million by the ICO in December 2025. Its stolen vault backups were
  cracked offline. A copied Threeward vault file cannot be cracked that way: the file on the
  stick only holds the 12-word way in, which is far beyond guessing. The PIN's way in lives on
  the PC. (True today. Check it again when the iPhone app adds its own way in.)
  ([ICO](https://ico.org.uk/about-the-ico/media-centre/news-and-blogs/2025/12/password-manager-provider-fined/))
- **Subscriptions keep going up.** In 2026 Bitwarden Premium doubled, 1Password rose a third,
  and Dashlane ended its free plan. Threeward has no servers to pay for, so it never needs a
  subscription.

Security people will ask "why not KeePassXC with a key file?". The honest answer: KeePass can
do similar things, but you have to know how to set them up. Threeward does it with no setup,
keeps a spare copy automatically, and has a 12-word way back in. Do not claim it is the only
tool that can do this.

### Price — decided: £5, the price of a coffee

| Product | Price |
|---|---|
| Bitwarden Premium | about $20 a year (free plan too) |
| Proton Pass Plus | about $24 a year; lifetime $199 |
| RoboForm | about $30 a year |
| Keeper | $43 a year |
| 1Password | $48 a year, no free plan |
| Dashlane | $60 a year, free plan ended |
| KeePassXC | free |
| Lifetime licences elsewhere | $80–125 (Strongbox, KeePassium, Sticky Password) |

**Decided on 17 December 2026: £5, once — "about the price of a coffee" — and buyers may pay
more if they like.** It replaces the £25 decided on 4 December: you wanted it cheaper and closer
to a donation, and a coin toss picked £5 over £10. The September advice was "not below £10: that
reads as low value"; a coffee-priced licence trades that for more people paying something. What
£5 leaves you is under [Taking payment](#taking-payment-from-the-uk). Stay away from "lifetime
deal" resale sites all the same.

Only about 1 in 5 password-manager users pays for one, and the free version is complete, so
do not plan on large numbers. The price is a judgement: nobody publishes how many people
buy a one-time licence for a new, unaudited app.

**It is still a sale, not a donation.** The buyer gets something back - the licence - so in law,
for VAT and under the shops' rules, it is a purchase. So:

- On the checkout and the website, call it a licence, and say the price includes VAT. "Pay more if
  you like" is Polar's own "pay what you want"; "about the price of a coffee" should be fine, but
  show Polar the exact wording before you sell. "Donation", "tip" and "supporting
  the developer" are not fine. Paddle and
  Polar both ban selling donations (Paddle's acceptable use policy, 13 April 2026; Polar's, in
  force from 1 October 2026), and the Store's purchase rules point the same way.
- **Real donations** — money with nothing given back — go in a separate tip jar: GitHub Sponsors
  (no fee from personal accounts; it needs a W-8BEN tax form, two-step login and Stripe) or Ko-fi
  (no Ko-fi fee on one-off tips in its "Free" mode, but PayPal or Stripe still take about 3% + 30
  cents; new creators start in "Standard", which takes 5%, so switch it off under Settings >
  Payment). Give nothing back for them but thanks: a reward turns a donation into a sale, and then
  you are the seller, with EU VAT due from the first EU sale. Tips are still taxable income: count
  them with licence sales.

### Trust is the real barrier

People who avoid password managers mostly do not trust them (23%). Price comes much lower (9%).
([Security.org](https://www.security.org/digital-safety/password-manager-annual-report/))
Free things that build trust:

- **Publish a plain threat model** (the PIN is fixed) — what it protects against and what it
  does not, including malware on an unlocked PC. DESIGN.md is most of it already, and
  [SECURITY.md](SECURITY.md) now lists what is in and out of scope.
- **Say "not audited yet"** plainly, as LICENCE.md already does.
- **Open source** — the biggest single lever. **Done:** GPL-3.0 from 1.1.0. The full licence
  text is in `LICENSE`; [LICENCE.md](LICENCE.md) explains it in plain words.
- **A free bug bounty:** GitHub's private "Report a vulnerability" button, a `security.txt`
  file, and a thank-you "hall of fame" page instead of money. **Written:**
  [SECURITY.md](SECURITY.md) — private reports, the hall of fame, and no legal threats for
  good-faith research. Private vulnerability reporting is switched on (2026-12-04), so the
  button shows. `security.txt` is written (`.well-known/security.txt`); it counts once the website
  has its own domain (checklist, step 2).
- **Reproducible builds**, so anyone can check the download matches the source. .NET supports
  this.
- **A free security review:** NLnet's Restack fund gives grants that include audits, and
  results must be open source — which Threeward now is. The deadline was **3 November 2026**
  and has passed, so watch for their next call. Ask NLnet first whether a desktop app fits.
  ([NLnet Restack](https://nlnet.nl/restack/))
- **Write the website and launch posts in your own words.** On Hacker News, AI-written copy
  gets mocked, and it was held against another password manager in 2026.

### Where to launch, and each place's rules

| Where | Allowed? | How |
|---|---|---|
| Hacker News — Show HN | Yes | Post it yourself, stay and answer for hours, never ask for upvotes. It is a lottery: most password-manager posts get 2 points. The two that did well in 2026 were open source — as Threeward now is. |
| r/software | Yes — open source is exempt from the Wednesdays-only rule | Use flair. Post something useful, like how the USB + chip design works. The free version meets their "fully usable without paying" rule. |
| r/Windows, r/Windows11 | Ask the mods first | By modmail. Link the free download; no selling. |
| r/PasswordManagers | Unknown | Read the rules by hand and message the mods first. Probably the best-targeted. |
| **r/privacy** | **No** | Bans self-promotion and has paused app posts. Being open source now does not change that. Posting risks a ban. |
| r/selfhosted, r/opensource, r/cybersecurity | No | Wrong fit. |
| Privacy Guides forum | Feedback only | Project Showcase, after verifying. They only list cross-platform managers. Windows and Linux is a start, but probably not enough without a phone app *(unconfirmed — check their criteria)*. |
| AlternativeTo | Yes | **Submit now:** the free queue takes months. There is an optional $5 to skip it. List it as an alternative to KeePass, KeePassXC, Bitwarden and 1Password, on Windows and Linux. |
| Softpedia, MajorGeeks, Neowin | Yes | Launch week. A Softpedia "100% clean" badge helps with suspicion of an unsigned installer. |
| winget | Yes | Free, and works with the unsigned installer — but Smart App Control still blocks it. |
| Product Hunt | Yes | Secondary. Without followers it will probably not be featured. |
| Small YouTube channels | Yes | The ones already comparing offline managers. The spare copy answers their "what if the file corrupts" worry. |
| Mastodon, Lemmy | Carefully | A personal account posting honestly about building it. Not an advert account. |

Also: about a fifth of KeePass downloads come from Germany. **A German translation is worth
doing early.**

### Taking payment, from the UK

- **Always sell through a "merchant of record".** They are legally the seller, and handle UK
  and EU VAT. Selling direct — your own Stripe, or a Ko-fi shop — makes you responsible for
  EU VAT from the very first sale.
- **Polar** (polar.sh) fits the £5 licence best (checked 17 December 2026): it is the seller of
  record, shows the price with VAT inside for UK and EU buyers, has "pay what you want" with a
  minimum built in (set it to £5), makes licence keys, and pays out to UK individuals. Fee: 5% + 50
  cents, plus 1.5% for cards issued outside the US. Each payout also costs 0.25% + 25 cents, plus
  0.25% for a UK bank, plus $2 if nothing was paid out in the 30 days before; you can withdraw from
  $15, so take the money out rarely. Before launch, ask Polar whether it is registered for
  UK VAT (it says it handles tax "worldwide" and shows an EU VAT number, but no UK one). Its rules ban
  selling support services, so help is no longer part of the licence (23 December 2026): it is
  [HELP.md](HELP.md) and the public forum, the same for everybody.
- **Paddle** is a close second. At its standard fee it leaves you about 8p more per sale than
  Polar, but for prices under $10 it asks you to contact it for special pricing, so its fee on £5
  is not known until you ask. It takes sole traders and handles all the tax, but has no "pay what
  you want": offer fixed £5 and £10 prices instead. Gumroad allows the word "donation" but keeps
  about a quarter of £5 and adds VAT on top. Lemon Squeezy is closing: no new sellers since 16
  November 2026.
- On the £5 licence you keep about **£3.45** on Polar from a UK buyer, once VAT (83p) and the sale
  fee are taken off (before its payout fees), and about £3.53 on Paddle at its standard fee; about
  £7.30–7.45 on £10. (50 cents taken as about 39p, at $1 = 78.3p on 17 December 2026.)
- **Buyers get their licence by themselves.** Polar gives them a key, and a small page of yours turns
  it into their licence, day and night. The page is written and tested. It needs an account at
  Cloudflare and one at Polar: [DEVELOPING.md](DEVELOPING.md#the-shop) has every step. The app must know the shop's public key
  before the first sale, so do step 5 of it before the release you want to sell.
- **Donations:** a separate tip jar, with nothing given back - see
  [the price](#price--decided-5-the-price-of-a-coffee).

UK basics ([GOV.UK](https://www.gov.uk/guidance/tax-free-allowances-on-property-and-trading-income)):

- Nothing to register until licence sales and tips **together** pass **£1,000 in a tax year**
  (before costs; 6 April to 5 April) - HMRC treats money given to support a business as trading
  income. Then register for Self Assessment by 5 October after that tax year. Keep a simple log of
  sales and tips from the first one anyway.
- VAT registration only above **£90,000** a year.
- The ICO data protection fee: probably exempt if buyer details are only used for the sale.
  Run the ICO's online checker.
- **The website must show your name, a geographic address and an email.** For a sole trader,
  that probably means your home address. Decide how you feel about that before launch.

### The name — decided: Threeward

"PassVault" is already used by other password managers: an offline Android app on F-Droid
that also blocks screenshots, a paid cloud service at passvault.me, and an iPhone app. With no
advertising, you rely on people finding you by name, and a shared name weakens that. A bad
review of another "PassVault" could land on you.

**Decided: Threeward** — "three guards": your USB stick, your PC's security chip (TPM) and your
PIN. The domains were free when checked; whether the name is clear as a trade mark is not
known until the attorney's search below.

- **Done in 1.1.0:** the app is renamed. On Windows it is `Threeward.exe`, installed by
  `Threeward-1.1.0-setup.exe`, which installs over 1.0.2 and removes the old `PassVault.exe`
  and its shortcuts. On Linux the programs are `threeward` and `threeward-gui`.
- **Kept from the old name on purpose, so nothing breaks:** the PassVault folder on every
  stick, `%USERPROFILE%\PassVault` on Windows, and the markers in the licence text.
- **Domains: not for now** (13 December 2026) - the GitHub Pages site is the website.
  threeward.com, threeward.app and threeward.co.uk were all free on 4 December 2026; one would also
  give the email a Company account needs (checklist, step 1).
- **Before filing a UK trade mark**, have a trade mark attorney search classes 9 (software)
  and 42 (software services). Then file with the UKIPO.
- **The GitHub repository** is renamed: `github.com/AsserAl1012/Threeward` (2026-12-04). GitHub
  sends the old PassVault address on to it.

---

## Decisions

| | Decision | Where it stands |
|---|---|---|
| 1 | **Open source?** | **Decided: yes, GPL-3.0, from 1.1.0.** Like KeePassium: the licence sells the paid features. It opens the NLnet audit grant, GitHub Sponsors, maybe free signing (SignPath), and most of the channels above. |
| 2 | **Rename?** | **Decided: Threeward.** No domain for now (13 December 2026): the GitHub Pages site is the website. Have a trade mark attorney search classes 9 and 42 before filing. |
| 3 | **Company Store account?** | **Decided: Individual, under your own name** (17 December 2026) - without a domain a Company account is not possible, and choosing Individual declares that the Store distribution is not part of a trade. See [The account](#the-account-individual-or-company--still-your-decision). **The Store is on hold** for now: the sign-up needs the ID and selfie check. |
| 4 | **Price** | **Decided: £5, once — about the price of a coffee, pay more if you like** (17 December 2026; was £25). A sale, not a donation; real donations go in a separate tip jar. |
| 5 | **Your address on the website** | **Still yours.** It is the law's requirement, not Microsoft's. |

## The launch checklist

Everything left, in order. **Run** is a command; **You** is something only you can do, because it
costs money, needs your identity or needs your own words. To see what is done so far:

```powershell
powershell -File packaging\launch.ps1
```

**Already done:** the PIN fix and the Store changes (1.0.2); open source and the name (1.1.0); the
£5 price (17 December 2026); the privacy page and the security policy; version 1.2.0, released on GitHub on 12
December 2026. **The website** is at https://asseral1012.github.io/Threeward/. GitHub Pages builds
it from this repository: the home page is `index.md`, and every other page is one of the
repository's own documents, so the site never says something the repository does not.
**Automatic builds:** every change is built and tested on Windows and Linux, and a version tag
drafts the release (DEVELOPING.md, "Building on GitHub"). **The home page** is written and
designed (13 December 2026), in the app's own graphite and brass; its download buttons find the
newest release by themselves.

1. **Skipped for now - no domain** (decided 13 December 2026); https://asseral1012.github.io/Threeward/
   is the website. If you buy one later: threeward.com and threeward.co.uk were still free on 12 December
   2026: about $10.50 and $5-6 a year at cost price. Cloudflare Registrar sells at cost, and its
   free Email Routing sends mail for an address like you@threeward.com on to your Gmail. That
   gives the Store's Company account the email on your own domain it needs. threeward.app (about
   $14 a year) is optional.
2. **Only with a domain - Run: put the website on the domain.** First verify the domain at
   https://github.com/settings/pages ("Add a domain"), so nobody else can point GitHub Pages at
   it. Then `launch.ps1 domain threeward.com`: the first time it lists the DNS records to add at
   your registrar - at Cloudflare, set each to "DNS only" (the grey cloud), or the domain points at
   Cloudflare instead of GitHub and GitHub cannot make its HTTPS certificate. Once they are in, run
   it again and it moves the site to https://threeward.com and turns on HTTPS. From then `security.txt` counts too. Its `Expires` line (1 December 2027)
   must be moved on once a year.
3. **Done: the home page** (13 December 2026). Change `index.md` whenever you like; the other
   pages are the documents themselves.
4. **You: submit to AlternativeTo now**, because its free queue takes months: an alternative to
   KeePass, KeePassXC, Bitwarden and 1Password, on Windows and Linux. Every field to paste, the
   icon and what the paid "Priority review" is: `packaging/listings/alternativeto.md`.
5. **You: the trade mark.** Search the registers yourself first - the UK register
   (https://trademarks.ipo.gov.uk/ipo-tmtext), TMview (https://www.tmdn.org/tmview/) and WIPO
   (https://branddb.wipo.int/) - then have a trade mark attorney search classes 9 and 42. Filing
   online with the UK IPO costs £205 for one class and £60 for each more: £265 for both.
6. **On hold (17 December 2026) - You: the Store account**, when you are ready for the ID and selfie
   check. Individual, under your own name (decision 3). Individual or Company is decided once and for good (see
   [The account](#the-account-individual-or-company--still-your-decision) in Part 1). A Company
   account needs a domain's email (step 1), and a D-U-N-S number or business documents. Start at
   https://storedeveloper.microsoft.com, then reserve the name **Threeward**.
7. **You: test the Store package** on a spare Windows account, never against your real vault.
   Switch Developer Mode on once (Settings → System → For developers), build it with
   `powershell -File packaging\windows\make-msix.ps1`, install the unpacked copy with
   `Add-AppxPackage -Register dist\msix\AppxManifest.xml`, check the TPM and the USB stick work
   inside the package - nobody has documented that - then uninstall and reinstall.
8. **Run: the Store package with your Store identity.**
   `launch.ps1 store "<Name>" "<Publisher>" "<PublisherDisplayName>"`, with the three values
   Partner Center shows under Product identity. They must match exactly, or the upload is
   refused.
9. **You: the first Store submission**, by hand - the Store's tools can only update an app once it
   is live. Upload the package, then: pricing and availability (free; tick "third-party purchase"
   for the licence, and put the price range in the description as plain text with no web address,
   e.g. "Free. Optional one-time licence, £5 or more, bought on our website through Polar."), the age-rating questionnaire, the
   listing text, screenshots taken with `--allow-screen-capture`, the privacy page
   (https://asseral1012.github.io/Threeward/PRIVACY.html), why it needs the `runFullTrust` capability, and
   certification notes that walk testers through having no stick and no TPM. Submit; expect
   about a week the first time. Later updates can be automated with Microsoft's `msstore` tool,
   but only with an Entra app, which needs the Company account.
10. **You: before selling** - ask Polar whether it is registered for UK VAT, and whether the
    "price of a coffee" wording is fine. Then a Polar account with the licence at
    "pay what you want, at least £5". Or Paddle, with fixed £5 and £10 prices, after contacting it
    (£5 is under $10) - then change "or more if you like" on the website, LICENCE.md, MANUAL.md and
    the app's licence window to "or £10 if you like". Either shop is the seller and handles the VAT.
    LICENCE.md promises a full refund within 30 days. On Polar you press it yourself (Sales, Orders,
    the order, "Refund order"), and its pages name no last day for it. Polar keeps its fee, so each
    refund costs you about 72p. When Polar writes to you about a buyer, answer within 48 hours. If you
    do not, it may refund by itself and warn you, and if that keeps happening it closes your account.
    Polar also shows buyers an email address where they can reach you, and checks it with a code (a
    Gmail address works, but shows a warning). PRIVACY.md promises to say, before the sale starts, how
    somebody can ask you in private what you hold about them: write that in first. Then a GitHub
    Sponsors or Ko-fi tip jar if you want one (add it to PRIVACY.md's "Outside Threeward" list when it
    goes on the website); and your name, a geographic address and an email on the website (decision 5).
11. **Run: `launch.ps1 winget`**, once a release is published. Komac (`winget install
    RussellBanks.Komac`) writes the winget manifest from the installer, shows it, then asks Submit,
    Edit or Exit: only Submit opens the pull request on microsoft/winget-pkgs, from your GitHub
    account. The first
    time, comment `@microsoft-github-policy-service agree` on that pull request to sign Microsoft's
    licence agreement. For later versions the same command sends an update.
12. **You: the launch posts**, in your own words, in the places in
    [Where to launch](#where-to-launch-and-each-places-rules): Show HN, r/software, Softpedia,
    MajorGeeks and Neowin in launch week.
13. **You: apply for free code signing** at https://signpath.org/apply, once the launch has
    brought some users. The conditions: an open source licence and public code (done), already
    released (done), two-factor sign-in on GitHub and on SignPath, every release approved by you,
    and a "Code signing policy" on the home page and the download page. Two doubts, so say them
    plainly in the application: they ask for **an established user base**, and Threeward is new;
    and their terms rule out commercial dual-licensing, while Threeward sells a licence that
    unlocks features in the same GPL code - ask whether that is all right. Once accepted: in
    SignPath, add the two artifact configurations in `packaging/signpath/` (slugs `app` and
    `installer`) and a signing policy called `release-signing`, link the "GitHub.com" trusted
    build system and install the SignPath GitHub app. Then, in this repository:

    ```powershell
    gh variable set SIGNPATH_ORGANIZATION_ID --body "<organization id>"
    gh variable set SIGNPATH_PROJECT_SLUG --body "<project slug>"
    gh secret set SIGNPATH_API_TOKEN
    ```

    and add this to `index.md`:

    ```markdown
    ## Code signing policy

    Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

    - Committers, reviewers and approvers: [AsserAl1012](https://github.com/AsserAl1012)
    - Privacy policy: [PRIVACY.md](PRIVACY.md). This program will not transfer any information to
      other networked systems unless specifically requested by the user or the person installing
      or operating it.
    ```

    From the next release on, the build asks SignPath to sign the app and the installer, and
    waits for you to approve each. Its draft release notes start with a link to that "Code
    signing policy", which SignPath wants on every download page too.

**Every release:** `launch.ps1 release <version>` when the next version is ready. GitHub builds
the downloads from the tag and drafts the release; write the notes, check the files, publish,
then `launch.ps1 winget`.

GitHub Pages is not meant for running a shop, so the website links to the shop's checkout (Polar or Paddle) rather
than taking payments itself - the usual way for an open source project.
