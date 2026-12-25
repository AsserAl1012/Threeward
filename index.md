---
layout: default
description: Threeward opens your passwords only when your USB stick, your PC's security chip and your PIN are all there. Free, open source, and nothing ever leaves your hands.
---
{%- assign release = site.github.latest_release -%}
{%- assign win = nil -%}
{%- assign linux = nil -%}
{%- assign sums = nil -%}
{%- for asset in release.assets -%}
  {%- if asset.name contains "-setup.exe" -%}{%- assign win = asset -%}{%- endif -%}
  {%- if asset.name contains "-linux-x64.tar.gz" -%}{%- assign linux = asset -%}{%- endif -%}
  {%- if asset.name == "SHA256SUMS.txt" -%}{%- assign sums = asset -%}{%- endif -%}
{%- endfor -%}
{%- assign releases = "https://github.com/AsserAl1012/Threeward/releases/latest" -%}

<section class="hero">
<div class="wrap hero-grid">
<div>
<p class="eyebrow">A password manager for Windows and Linux</p>
<h1><em>Three guards</em> for your passwords.</h1>
<p class="lead">Threeward unlocks only when three things are together: your USB stick, your PC's security chip and your PIN. Your passwords never go to a cloud, because there is no cloud. There isn't even an account.</p>
<div class="downloads">
<a class="btn btn-brass" href="{% if win %}{{ win.browser_download_url }}{% else %}{{ releases }}{% endif %}"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 4v11m0 0-4.5-4.5M12 15l4.5-4.5M5 20h14"/></svg>Download for Windows{% if win %} <small>{{ win.size | divided_by: 1048576 }} MB</small>{% endif %}</a>
<a class="btn" href="{% if linux %}{{ linux.browser_download_url }}{% else %}{{ releases }}{% endif %}"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 4v11m0 0-4.5-4.5M12 15l4.5-4.5M5 20h14"/></svg>Download for Linux{% if linux %} <small>{{ linux.size | divided_by: 1048576 }} MB</small>{% endif %}</a>
</div>
<p class="facts-line">{% if release.tag_name %}Version {{ release.tag_name | remove_first: "v" }} &middot; {% endif %}Windows 10 and 11, Linux on 64-bit Intel or AMD &middot; free and open source &middot; <a href="{% if sums %}{{ sums.browser_download_url }}{% else %}{{ releases }}{% endif %}">checksums</a></p>
</div>
<svg class="lock" viewBox="0 0 400 320" role="img" aria-labelledby="lock-title">
<title id="lock-title">A lock with three pins: your stick, this PC's chip and your PIN. When all three are right, it opens.</title>
<rect class="housing" x="30" y="30" width="340" height="170" rx="14"/>
<rect class="plug" x="42" y="118" width="316" height="72" rx="8"/>
<rect class="channel" x="93" y="42" width="34" height="146" rx="6"/>
<rect class="channel" x="183" y="42" width="34" height="146" rx="6"/>
<rect class="channel" x="273" y="42" width="34" height="146" rx="6"/>
<line class="shear" x1="42" y1="118" x2="358" y2="118"/>
<g class="pin pin-1"><rect class="driver" x="99" y="52" width="22" height="64" rx="4"/><rect class="keypin" x="99" y="120" width="22" height="56" rx="4"/></g>
<g class="pin pin-2"><rect class="driver" x="189" y="52" width="22" height="64" rx="4"/><rect class="keypin" x="189" y="120" width="22" height="56" rx="4"/></g>
<g class="pin pin-3"><rect class="driver" x="279" y="52" width="22" height="64" rx="4"/><rect class="keypin" x="279" y="120" width="22" height="56" rx="4"/></g>
<g class="icon" transform="translate(110 232)"><rect x="-6" y="-8" width="12" height="17" rx="2.5"/><rect x="-4" y="-13" width="8" height="5" rx="1"/></g>
<g class="icon" transform="translate(200 232)"><rect x="-7" y="-7" width="14" height="14" rx="2"/><path d="M-3-7v-4M3-7v-4M-3 7v4M3 7v4M-7-3h-4M-7 3h-4M7-3h4M7 3h4"/></g>
<g class="icon" transform="translate(290 232)"><rect x="-12" y="-7" width="24" height="14" rx="3"/><path d="M-6 0h.01M-2 0h.01M2 0h.01M6 0h.01" stroke-width="3"/></g>
<text class="label" x="110" y="270" text-anchor="middle">Stick</text>
<text class="label" x="200" y="270" text-anchor="middle">Chip</text>
<text class="label" x="290" y="270" text-anchor="middle">PIN</text>
<text class="state state-locked" x="200" y="306" text-anchor="middle">Locked</text>
<text class="state state-open" x="200" y="306" text-anchor="middle">Open</text>
</svg>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">The three guards</p>
<h2>All three, at the same time. Or nothing opens.</h2>
<p class="lead">The name says it: three wards, three guards. Each one on its own is useless to someone who has taken it.</p>
<div class="guards">
<div class="card guard">
<svg viewBox="0 0 40 40" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="12" y="13" width="16" height="22" rx="3"/><rect x="15" y="6" width="10" height="7" rx="1"/><path d="M18 9h.01M22 9h.01"/></svg>
<p class="num">01</p>
<h3>Your USB stick</h3>
<p class="kicker">Something you carry</p>
<p>The stick holds your encrypted vault and part of the key. Take it out and there is nothing to open. Any ordinary stick works: Threeward uses about 50 KB of it and leaves the rest alone.</p>
</div>
<div class="card guard">
<svg viewBox="0 0 40 40" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="11" y="11" width="18" height="18" rx="2.5"/><rect x="16" y="16" width="8" height="8" rx="1"/><path d="M16 11V6M24 11V6M16 34v-5M24 34v-5M11 16H6M11 24H6M34 16h-5M34 24h-5"/></svg>
<p class="num">02</p>
<h3>Your PC's chip</h3>
<p class="kicker">Something only this PC has</p>
<p>A secret sealed inside your PC's security chip, the TPM. A copy of your stick is no use on another computer: your PIN only works together with this PC's chip. The chip counts wrong PINs on its own: on a typical Windows PC, 32 tries, then one more every two hours.</p>
</div>
<div class="card guard">
<svg viewBox="0 0 40 40" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="5" y="12" width="30" height="16" rx="4"/><path d="M12 20h.01M17.3 20h.01M22.7 20h.01M28 20h.01" stroke-width="3.5"/></svg>
<p class="num">03</p>
<h3>Your PIN</h3>
<p class="kicker">Something you know</p>
<p>4 to 12 digits, and it can be different on each PC. The vault opens the moment you type the last one. After 10 wrong tries the PIN switches itself off until you use your 12 words.</p>
</div>
</div>
<div class="recovery">
<ol class="words" role="img" aria-label="Twelve words, shown once and never stored">
<li><span>01</span>&bull;&bull;&bull;&bull;&bull;</li><li><span>02</span>&bull;&bull;&bull;&bull;</li><li><span>03</span>&bull;&bull;&bull;&bull;&bull;&bull;</li>
<li><span>04</span>&bull;&bull;&bull;&bull;</li><li><span>05</span>&bull;&bull;&bull;&bull;&bull;</li><li><span>06</span>&bull;&bull;&bull;&bull;&bull;</li>
<li><span>07</span>&bull;&bull;&bull;&bull;</li><li><span>08</span>&bull;&bull;&bull;&bull;&bull;&bull;</li><li><span>09</span>&bull;&bull;&bull;&bull;</li>
<li><span>10</span>&bull;&bull;&bull;&bull;&bull;</li><li><span>11</span>&bull;&bull;&bull;&bull;&bull;&bull;</li><li><span>12</span>&bull;&bull;&bull;&bull;&bull;</li>
</ol>
<div>
<h3>Lost the stick? Twelve words bring everything back.</h3>
<p>When you set Threeward up, it shows you 12 words, once, and stores them nowhere. Write them on paper. With them you can open your vault on any PC, and make a new stick with new keys. Nothing you save from then on opens with the old one.</p>
</div>
</div>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">Quiet by design</p>
<h2>Stick in, PIN, done.</h2>
<p class="lead">Dark graphite, hairline edges, and one brass colour that only lights up where something happens. Search, copy, and the copy clears itself after 20 seconds.</p>
<figure class="shot">
<img src="{{ '/assets/img/threeward-windows.png' | relative_url }}" width="1226" height="830" alt="The Threeward window on Windows: a search box, a list of three made-up credentials, and a green band saying the vault is open and locks in 4 minutes 59.">
<figcaption>The Windows app, with made-up entries. The Linux window app does the same jobs in your desktop's own light or dark style.</figcaption>
</figure>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">What it does</p>
<h2>Everything stays with you.</h2>
<p class="lead">No servers, no subscription, nothing to sign up for. Threeward works with the network cable pulled out.</p>
<div class="features">
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M8 20h12a5 5 0 0 0 .6-9.96A7 7 0 0 0 7.2 11.5 4.5 4.5 0 0 0 8 20Z"/><path d="M4 4l20 20"/></svg>
<h3>Never online</h3>
<p>No account, no cloud, no telemetry, no update checks. It never opens a network connection at all.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="4" y="6" width="14" height="16" rx="2"/><path d="M10 6V4.5A1.5 1.5 0 0 1 11.5 3H22a2 2 0 0 1 2 2v13.5A1.5 1.5 0 0 1 22.5 20H18"/></svg>
<h3>A spare copy on each PC</h3>
<p>Every PC you set up keeps an encrypted copy of your vault, so a dead stick is not the end of your passwords.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9h20v13a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2Z"/><path d="M4 9l3-5h14l3 5M14 13v7m0 0-3-3m3 3 3-3"/></svg>
<h3>Backups you can keep anywhere</h3>
<p>A backup file plus your 12 words gets everything back, with no stick and no PC. It is encrypted, so a cloud folder is fine.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 3v13m0 0-4-4m4 4 4-4"/><path d="M4 16v5a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-5"/></svg>
<h3>Bring your passwords</h3>
<p>Import from 14 browsers and password managers, including Chrome, Firefox, Edge, Bitwarden, 1Password, KeePassXC and LastPass.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="7" y="5" width="14" height="19" rx="2"/><path d="M11 5V3.5h6V5"/><circle cx="14" cy="15" r="4"/><path d="M14 13v2l1.3 1"/></svg>
<h3>A careful clipboard</h3>
<p>A copied password is wiped after 20 seconds, and kept out of clipboard history (the Linux terminal app can't mark its copies).</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="6" y="12" width="16" height="12" rx="2"/><path d="M10 12V8.5a4 4 0 0 1 8 0V12M14 17v2"/></svg>
<h3>Locks itself</h3>
<p>After 5 minutes without use, with a countdown you can see - and the moment you pull out the stick or lock the screen.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 8h18M5 14h18M5 20h10"/><path d="M20 18l1.2 2.6L24 21.8l-2.8 1.2L20 25.6l-1.2-2.6-2.8-1.2 2.8-1.2Z"/></svg>
<h3>Strong passwords in one press</h3>
<p>20 characters of capitals, small letters, digits and symbols, leaving out look-alikes such as 0 and O.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 14a9 9 0 0 1 15.4-6.4L23 10M23 4v6h-6M23 14a9 9 0 0 1-15.4 6.4L5 18m0 6v-6h6"/></svg>
<h3>A lost or stolen stick</h3>
<p>Make a new stick with new keys and new words. Nothing you save from then on opens with the old one, and you get a list of the passwords worth changing.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 3l9 4v6c0 6-4 10.5-9 12-5-1.5-9-6-9-12V7Z"/><path d="M10 14l3 3 5-6"/></svg>
<h3>Serious encryption</h3>
<p>AES-256-GCM, with keys made by Argon2id. It also spots a damaged file, and refuses an old copy put back over a newer one.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="22" height="15" rx="2"/><path d="M10 24h8M14 20v4M3 5l22 15"/></svg>
<h3>Out of screenshots <span class="tag">Windows</span></h3>
<p>Its windows show as black boxes in screenshots, recordings and screen sharing, while you see them as normal.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="22" height="18" rx="2"/><path d="M8 11l3 3-3 3M14 17h6"/></svg>
<h3>Made for Linux too <span class="tag">Linux</span></h3>
<p>A window app and a terminal app. Wayland first, its memory hidden from other programs, and its own network access blocked.</p>
</div>
<div class="card feature">
<svg viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="14" cy="5.5" r="2"/><path d="M6 10l8 2 8-2M14 12v5l-4 7m4-7 4 7"/></svg>
<h3>Works with screen readers</h3>
<p>On Windows through UI Automation, with your 12 words read out as "Word 1 of 12". On Linux, under X11.</p>
</div>
</div>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">Honest about the limits</p>
<h2>What it can't do, said plainly.</h2>
<p class="lead">A password manager you can't check is one you have to take on faith. So here is the small print, up front.</p>
<ul class="limits">
<li><strong>No independent security audit yet.</strong> The code is open for anyone to read, but nobody outside has reviewed it.</li>
<li><strong>Malware on your PC can read an open vault.</strong> No password manager can stop a program already running as you while the vault is open.</li>
<li><strong>The chip's count of wrong PINs can be reset</strong> by admin rights on your PC - or, on Linux, by anyone who can boot another system on it, because Linux usually leaves the chip without a lockout password. Threeward tells you when that is so. Then only the PIN's length protects you, so 6 digits or more is far better.</li>
<li><strong>No chip, no chip guard.</strong> On a PC without a TPM 2.0, common on older Windows 10 PCs, Threeward still works, but only the app counts wrong PINs and this PC's secret is only as safe as your files. It tells you when this is so.</li>
<li><strong>No phone app, browser autofill or sync yet.</strong> Today it is Windows and Linux, and you copy and paste.</li>
<li><strong>The Windows installer is not code-signed yet.</strong> SmartScreen warns you for each new version: choose "More info", then "Run anyway". With Smart App Control on (Windows 11), it blocks the installer completely.</li>
<li><strong>It never checks for updates</strong>, because it never connects to anything. Watch the releases page on GitHub to hear about new versions.</li>
</ul>
<a class="btn" href="{{ '/DESIGN.html#honest-limits' | relative_url }}">Read every limit</a>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">Free and open source</p>
<h2>The free version is the whole thing.</h2>
<p class="lead">Threeward is open source under the GPL-3.0: read every line, and build it yourself if you like. Nothing that keeps you safe will ever sit behind a payment.</p>
<div class="split">
<div class="card">
<h3>Free, for good</h3>
<ul class="ticks">
<li>As many passwords as you like</li>
<li>The full encryption, and the 12-word way back in</li>
<li>Backups and a spare copy on every PC</li>
<li>Replacing a lost or stolen stick</li>
<li>Importing from other managers, and taking your data back out</li>
</ul>
</div>
<div class="card">
<h3 id="licence">A licence, once</h3>
<p class="price">&pound;5 <small>including VAT - about the price of a coffee. Once, or pay more if you like</small></p>
<p class="muted">It buys the paid features: your name in the app, eight more colour schemes and one made from any colour you like, eight unlock drawings that move while your vault opens (the colours and the drawings from version 1.3.0), and the ones still to come - more ways to make it yours, auto-type, more than one vault, a browser extension and sync - when they exist. It is checked on your own PC and never expires.</p>
<a class="btn btn-brass" href="https://buy.polar.sh/polar_cl_og7Fg3MgArCdjldS9LefRPTdS5ey6bi54N9NO0nFpJ4">Buy a licence</a>
<p class="muted">You need Threeward 1.3.0 or newer. The shop is Polar. Changed your mind? Ask within 30 days and you get all your money back, no reason needed.</p>
</div>
</div>
<p class="muted"><a href="{{ '/LICENCE.html' | relative_url }}">What the licence gets you, in full</a></p>
</div>
</section>

<section class="section">
<div class="wrap">
<p class="eyebrow">Getting started</p>
<h2>Five minutes, once.</h2>
<ol class="steps">
<li><h3>Install it</h3><p>On Windows, run the installer: no admin prompt. On Linux, unpack it and run <code>./install.sh</code>.</p></li>
<li><h3>Set up a stick</h3><p>Plug in any USB stick. Threeward shows you 12 words, once. Write them on paper and keep them safe.</p></li>
<li><h3>Choose a PIN</h3><p>4 to 12 digits for this PC. From then on it is the same every day: stick in, PIN, done.</p></li>
</ol>
<div class="cta-row">
<a class="btn btn-brass" href="{% if win %}{{ win.browser_download_url }}{% else %}{{ releases }}{% endif %}">Download for Windows</a>
<a class="btn" href="{% if linux %}{{ linux.browser_download_url }}{% else %}{{ releases }}{% endif %}">Download for Linux</a>
<a class="btn" href="{{ '/MANUAL.html' | relative_url }}">Read the manual</a>
</div>
<p class="muted">Lost your stick, or something else went wrong? <a href="{{ '/HELP.html' | relative_url }}">The help page</a> has short answers, and says where to ask.</p>
</div>
</section>
