# Help

What to do when something goes wrong with Threeward, and the problems I already know about.

**In a hurry?** Go straight to [I lost my stick](#i-lost-my-stick-or-it-broke),
[I forgot my PIN](#i-forgot-my-pin) or [I lost my 12 words](#i-lost-my-12-words).

**Your answer is not here?** There are two ways to ask:

- **You are stuck, or you have a question:** [ask in the forum](https://github.com/AsserAl1012/Threeward/discussions/categories/q-a).
- **Something in Threeward is broken:** [fill in the bug form](https://github.com/AsserAl1012/Threeward/issues/new?template=bug.yml).

Both are on GitHub. Anyone can read what you write there, and to write you need a free GitHub
account. Some things must [never be sent to anyone](#never-send-these-to-anyone-me-included). A
security problem has [its own private way](SECURITY.md#how-to-tell-me-privately).

Help is this page and a public forum, where I and other users answer. Bugs are fixed in public, for
everyone. I read everything, but I cannot promise a personal reply.

---

## Known problems

These are in version 1.2.2, the newest you can download. *Fixed in 1.3.0* means the next version puts
it right. That one is not out yet.

- **Windows: three small things can hardly be seen.** The label that appears when you point at an
  icon, the key names in the right-click menu (like Ctrl+C), and the dotted line that shows which
  button the keyboard is on. Everything still works. The icons are: two sheets of paper to copy, a
  round arrow to make a strong password, an eye to show or hide it. *Fixed in 1.3.0.*
- **There is no button to change your PIN.** You can still get a new one:
  [I forgot my PIN](#i-forgot-my-pin) says how.
- **Linux, on Wayland: a copied password stays on the clipboard** if wl-clipboard is not installed.
  It goes the next time you click or press a key in Threeward. Install wl-clipboard, and it goes by
  itself after 20 seconds. [In the manual](MANUAL.md#on-linux-a-copied-password-stays-on-the-clipboard)
- **Linux: the terminal app cannot mark a copied password as secret**, so a clipboard history tool
  may keep it. If you use one, copy from the window app instead.
  [In the manual](MANUAL.md#copying-a-password)
- **Linux, with a screen reader on: other programs can see Threeward's window and the keys you
  type.** The setting `look.backend = "wayland"` stops that, but then the screen reader cannot read
  Threeward. [In the manual](MANUAL.md#screen-readers)
- **Windows warns you about the setup file**, each time there is a new version.
  [Windows or my antivirus warns me](#windows-or-my-antivirus-warns-me) says what to do.

---

## Questions

Threeward shows a message that is not here? The manual explains
[more of them](MANUAL.md#when-something-goes-wrong).

### I lost my stick, or it broke

Your passwords are not gone: each PC you set up keeps a spare copy, and your **12 words** open it.
Take another USB stick and go to the PC you used **last**: its copy is the newest. Open Threeward
there (on Linux, the window app) and press **Stick lost, stolen or broken?** at the bottom. Do **not**
press **Set up this stick**: that starts a new, empty vault. Nobody can open the old stick without
your PC and your PIN, or your 12 words.

At the end you get **new** 12 words. Write them down: the old ones do not open the new stick.
[Step by step, in the manual](MANUAL.md#i-lost-my-stick--it-broke--it-was-stolen)

If no PC you set up is left, you need [a backup file](MANUAL.md#backing-up) and the 12 words you had
when you made it.

### I set up a new stick, and now my vault is empty

**Do you still have the old stick?** Your passwords are on it. Plug in only that one, press **Use my
12 words instead** and type your **old** 12 words, the ones from before. (Your PIN does not open it
any more: Threeward says "That is not your stick".)

**Is the old stick gone?** If this PC was set up for it, your old passwords are still here: Threeward
put them aside when it made the new vault. If not, go to a PC that was. (If the new stick was never
set up on that PC, do [I lost my stick](#i-lost-my-stick-or-it-broke) there instead.)

1. Take one more stick, not the new one. The files on it stay as they are. Unplug the others.
2. Open Threeward and press **Stick lost, stolen or broken?**, then **Use a backup file instead**.
3. A window opens to pick a file. Click the bar at its top, paste `%USERPROFILE%\PassVault` there and
   press Enter. (On Linux, type `/home/YOU/.local/share/threeward` there instead, with your own user
   name for YOU.) Pick the file whose name starts with `vault-`. If there is more than one, and your
   words do not open the first, close the window and start again with the next one.
4. Type your **old** 12 words, the ones from before, and follow the steps. If Threeward warns that the
   file is older, go on: it compares the file with your new vault, which stays as it is.

### I forgot my PIN

Press **Use my 12 words instead** and type them in. Your vault opens, and it will every time.

To get a **new** PIN, press **Lock**, then **Stick lost, stolen or broken?** at the bottom, and
choose the same stick again. You pick a new PIN, and you get **new** 12 words too. Write them down:
the old ones no longer open your stick. Then open your vault, press **Back up** and save a new
[backup](MANUAL.md#backing-up), because a backup file from before still needs the old words. Any other
PC you use asks for the new words once.

On Linux there is a shorter way, and it keeps your words. First check that your 12 words open your
vault. Then type `threeward forget` in a terminal, and set this PC up again with the same 12 words and
a new PIN.

[In the manual](MANUAL.md#i-forgot-my-pin)

### It says too many wrong PINs

Nothing is deleted, ever. After ten wrong tries the PIN is switched off on that PC, and your 12 words
switch it back on. They also work straight away if Threeward says that this PC's chip is resting. If
you do not remember the PIN, see [I forgot my PIN](#i-forgot-my-pin).

[In the manual](MANUAL.md#if-you-type-the-pin-wrong)

### It says my 12 words do not open this vault

They are real words, but not the ones for this vault. You get new words each time you set up a stick,
and each time you finish **Stick lost, stolen or broken?**. A stick needs the newest words you got for
it. A backup file needs the words you had when you made it. Try every set you have written down.
Nothing is deleted, and you can try as often as you like.

### I lost my 12 words

Nobody can show them to you again, not even me. With your stick, this PC and your PIN you can still
get in. But if you lose one of those three as well, your passwords are gone for good. So do this now:

1. Open your vault and write down **everything** in it: names, user names, emails, passwords and
   notes. (If you brought your passwords in from another program, its two-factor secrets are in the
   notes.) On Linux, `threeward find` shows where your stick is. Put that place between the quotes in
   `threeward list "/media/you/STICK"`, and it shows everything at once.
2. Unplug your stick, plug in another one and press **Set up this stick**. You get a new, empty vault
   and **new** 12 words. Write those on paper, and keep them.
3. Put everything into the new vault. Then destroy the paper with your passwords on it. If you used the
   terminal, close its window.

Keep to that order. Once this PC is set up for the new stick, only the lost words open the old one.

[Why nobody can bring them back, in the manual](MANUAL.md#step-3--write-the-12-words-down)

### I have a new PC, or Windows was installed again

Your vault is on your stick. Install Threeward, plug the stick in and type your **12 words** once.
Then choose a PIN for this PC. It can be a new one.

**On a new PC, or after Windows or Linux is installed again, only the 12 words open your vault.** So
before you give the old PC away or install Windows again, check on the old one that your words open
your vault (press **Use my 12 words instead**). If they do not, do
[I lost my 12 words](#i-lost-my-12-words) first.

In the manual: [a second PC](MANUAL.md#using-a-second-pc), and
[Windows or Linux installed again](MANUAL.md#i-reinstalled-windows-or-linux--replaced-the-motherboard--cleared-the-chip)

### How do I update?

Download the newest version from
[the releases page](https://github.com/AsserAl1012/Threeward/releases/latest) and install it over the
old one. Your vault, your PIN and your licence stay as they are. Threeward never looks for a new
version by itself, so look now and then. Once every few months is plenty.

[In the manual](MANUAL.md#updating-and-removing)

### Windows or my antivirus warns me

The setup file is not signed yet, so Windows does not know who made it, and says **Windows protected
your PC**. If you downloaded it from
[the releases page](https://github.com/AsserAl1012/Threeward/releases/latest), press **More info**,
then **Run anyway**. Smart App Control, which some Windows 11 PCs have on, blocks the file completely,
and it makes no exception for one program. On such a PC you cannot install Threeward yet. A Microsoft
Store version is planned.

If your antivirus complains, do not switch it off. Check that your file is the one I published. In
File Explorer, open the folder the file is in, type `powershell` into the bar at the top and press
Enter. Then type:

```
Get-FileHash Threeward-*-setup.exe
```

The long number under **Hash** must be the same as the one beside that file's name in
`SHA256SUMS.txt`, on the releases page. Capital or small letters make no difference. If it is not the
same, delete the file. If it is, tell me
[in the forum](https://github.com/AsserAl1012/Threeward/discussions/categories/q-a) which antivirus you
have and what it says.

### The window is black when I share my screen

On Windows, that is on purpose. It keeps your passwords out of calls, recordings and screenshots. To
let others see the window, close Threeward and open **Threeward (screen sharing allowed)** from the
Start menu. Some screen magnifiers, and someone who helps you from far away, need that one as well.
Whoever watches then sees every password you show, so do it only with somebody you trust.

On Linux nothing is hidden. If you have made a password visible, hide it before you share your screen.

[In the manual](MANUAL.md#screenshots-and-screen-sharing)

### I lost my licence

Every PC you added it on still has it. It is the file `licence.txt` in `%USERPROFILE%\PassVault` on
Windows, and in `~/.local/share/threeward` on Linux. Open it, copy all of it, and paste it into
Threeward on the other PC. When the licence goes on sale, you will also be able to get yours again by
yourself, at any time.

[In the manual](MANUAL.md#the-licence)

### My licence is not accepted

Paste all of it, from the BEGIN line to the END line. Nothing in it may be changed, not even the
name. On Linux, Threeward takes a licence from version 1.3.0 on.

Did it work until you updated Threeward? Then you may need a fresh one, which is free.
[Here is why](LICENCE.md#what-you-get).

[In the manual](MANUAL.md#the-licence)

### Can I get my money back?

Yes, all of it, within 30 days of buying, and you need no reason. Ask the shop that sold you the
licence. A licence you already have keeps working either way. (The licence is not on sale yet.)

[Refunds](LICENCE.md#refunds)

### Does Threeward send anything anywhere?

No. It never connects to the internet, not even to look for a new version or to check a licence. There
is no account, and nothing is counted.

[Privacy](PRIVACY.md#what-threeward-collects)

---

## Never send these to anyone, me included

I will never ask for them. Whoever does is after your passwords.

- your 12 words
- your PIN
- the files `vault.pv`, `keyfile.pvk` and `machine.pvm`, or a backup of your vault
- your licence, the block of text you paste in
- a screenshot with a password in it
