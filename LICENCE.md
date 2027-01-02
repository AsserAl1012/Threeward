# The Threeward Licence

Plain English on purpose. If a term here is ever unclear, the reading that favours you is
the correct one.

This page covers two things: the licence the code is under (open source, GPL-3.0), and what
the paid licence buys. Threeward was called PassVault up to version 1.0.2.

> **Not legal advice.** This was written to be honest and readable, not to be bulletproof in
> court.

---

## The code is open source

**From version 1.1.0, Threeward is open source, under the GNU General Public License,
version 3 (GPL-3.0).** The full licence text is in the [LICENSE](https://github.com/AsserAl1012/Threeward/blob/main/LICENSE) file. That file is
the legal one; this page only puts it in plain words.

In short, the GPL lets anyone:

- use Threeward, for anything, for free
- read every line of it, and build it themselves
- change it
- share it, changed or not — even for money

As long as, when they share it, they share the source code too, under the same GPL, so the next
person gets the same freedoms. Versions up to 1.0.2 were not open source.

**The GPL covers the code, not the name.** If you share a changed version, give it a name and
a logo of your own, so nobody mistakes your version for mine — or blames either of us for the
other's bugs.

**Threeward is built with other people's work**, such as .NET, Avalonia and Skia. That work stays
theirs: [NOTICES.txt](NOTICES.txt) says whose it is and which licence it is under. The file is in every
download too, beside the GPL: on Windows in the folder Threeward is installed in, on Linux in the
folder you unpacked.

---

## What you get

When you buy Threeward, you buy it. Not a subscription, not a seat, not permission that
someone can take back.

**It never expires.** There is no renewal date. There is nothing to re-buy.

**One thing could make you swap it, and that is free.** The shop signs its licences with a key of its
own. If that key is ever stolen, the next version of Threeward stops taking licences signed with it.
Otherwise the thief could make them too. You then get a fresh one from the licence page, with the key
you got when you paid. The version you have goes on taking the licence you have, and opening your vault
never depends on a licence.

**There is no account.** Threeward has no sign-up, no login and no profile. Nothing to lose
access to.

**It never phones home.** Threeward does not contact any server — not to check your licence,
not to count you, not for anything. It works with the network cable pulled out, forever. See
[PRIVACY.md](PRIVACY.md).

**Nobody can switch it off.** Your licence is checked on your own machine against a key built
into the app. There is no server that could go down, no list you could be removed from, and no
switch anybody can flip — including me.

**Your data is yours, unconditionally.** Your vault is a file on your stick and on your PC. It
is encrypted with keys only you hold. Even with physical access to it, I could not open it.
Nothing in this licence gives me any claim over it.

**You can use it on every machine you personally use.** Your desktop, your laptop, the PC at
your parents' house. One person, as many machines as that person uses.

---

## If this project is abandoned

This used to be a promise: **if there was no new release for 24 months, the full source code
would be published under an open licence.**

From 1.1.0 there is nothing left to wait for. The source code is already published, under the
GPL, today.

Software you depend on can die when its author loses interest, changes job, or stops caring.
For a password manager that is not an inconvenience — it is your entire digital life sitting
in a format nobody can maintain. Open source means that cannot happen to you. If Threeward
stops being looked after, anybody can pick it up and carry on.

The file format is also written down in full, in `DESIGN.md`, with test vectors. Somebody could
write their own reader for your vault without reading a line of Threeward's code.

---

## The free version

**The free version of Threeward is complete and safe. It always will be.**

Specifically, these are never behind a payment, in any version, ever:

- Storing as many credentials as you like
- The full strength of the encryption — the same AES-256-GCM and the same Argon2id settings
- Your 12-word recovery phrase
- Backing up your vault
- Re-keying after a stick is lost or stolen
- Importing from other password managers and browsers
- Getting your data back out

Paying is for things that save you **time** or make the app **yours**. It is never for things that
keep you **safe**. Charging someone for their own security is not a business model I want.

The free version will remind you, politely, that it exists. It will never block you, never
count down at you, and never make itself worse to push you into paying.

---

## What buying gets you

**It is one payment of £5, including VAT** - about the price of a coffee - or more if you like. Not a
subscription. You buy it [on the website](https://asseral1012.github.io/Threeward/#licence). It buys the
paid features:

- Your name in the app, because you own it
- Eight more colour schemes, and one made from any colour you like
- Eight unlock drawings that move while your vault opens: a bunny, a cat, a dog, an owl, a safe
  dial, clockwork, a lantern and a red envelope
- Sync: one press, and your vault goes from the computer to your phone over Bluetooth (new after
  version 1.3.0). Without a licence you can still carry the file over yourself
- More ways to make the app yours, when they exist
- Auto-type, when it exists - one key types your login into any window
- More than one vault, so work and personal stay apart, when it exists
- The browser extension, when it exists

You paste the licence into the window app, on Windows or on Linux, or add it with
`threeward licence add` in the terminal. [The manual](MANUAL.md#the-licence) shows how. The colour
schemes, the unlock drawings, and a licence on Linux, are there from version 1.3.0 on.

Importing used to be on this list. It moved to the free list before anyone paid for it:
getting your passwords *in* is how you switch to Threeward, and charging for the way in is
the wrong way round.

**To be straight with you:** the code is open, so anyone can read the licence check, take it
out, and build the paid features without paying. The GPL allows that, and I will not pretend
otherwise. What you buy is the paid features, ready to use in the copy I publish.

**Help is not something you buy.** It is the same for everybody, with a licence or without:
[a help page](HELP.md) and [a public forum](https://github.com/AsserAl1012/Threeward/discussions),
where I and other users answer. Bugs are fixed in public, for everyone. I read everything, but I
cannot promise a personal reply.

---

## What you cannot do

Short list, and none of it will surprise you:

- Do not share Threeward, or a changed version of it, without its source code, or under terms
  that take away the freedoms the GPL gives. The [LICENSE](https://github.com/AsserAl1012/Threeward/blob/main/LICENSE) file has the exact rules.
- Do not share your own version under the name Threeward, or pass it off as mine
- Do not share your licence key publicly. It has your name in it, and it is for you.

Your key is not copy-protected in any serious way, and that is deliberate. It is checked
offline, on your own machine, and anybody can read exactly how. The lock on your front door
works the same way. It is there to be clear about what is yours, not to fight you.

Your licence block starts with `BEGIN PASSVAULT LICENCE`. That is Threeward's first name, kept
on purpose: changing it would have stopped every licence working.

---

## What I do not promise

Honesty matters more here than in most software, so:

**No warranty.** Threeward is provided as is — the GPL says the same in its own words
(sections 15 and 16 of [LICENSE](https://github.com/AsserAl1012/Threeward/blob/main/LICENSE)). I have built it carefully, tested it, and had the
design attacked from several angles — but it has **not had an independent security audit
yet**, and I am one person.

**I am not liable** if you lose data or if something goes wrong. Read `DESIGN.md`, which sets
out plainly what Threeward protects you from and what it does not. Found a security problem?
[SECURITY.md](SECURITY.md) says how to tell me privately.

**Neither of these takes away your legal rights as a consumer.** Where the law gives you more than
this page does, the law counts.

**Back up your vault, and write your 12 words on paper.** The app makes both easy. No licence
term can substitute for either.

---

## Refunds

**You can have a full refund within 30 days of buying, and you need no reason.** Write to me from the
email address you paid with: [my address is on the privacy page](PRIVACY.md#if-you-buy-a-licence). The
money comes back through Polar, the shop you paid.

A licence you already have keeps working offline either way. Nobody can switch it off, and I will not
pretend that I can.
