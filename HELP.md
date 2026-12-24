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

- **Linux: a stick pulled out right after you save may not have that save yet.** Linux writes to a stick
  a little later, up to half a minute. So before you pull it out, eject it in your file manager, and wait
  until that is done. On Windows this can only happen with a drive that is set to **Better
  performance**, and Windows sets sticks to **Quick removal**.
  [What to do if it has happened](#my-last-change-is-not-on-the-stick). *Fixed in 1.3.0*: Threeward waits
  until a save is on the stick.
- **With two PCs, replacing a lost stick can cost you your newest passwords.** Do it on the PC you used
  last. On another PC, the new stick is made from an older copy. And when you then set up the PC you
  used last with the new stick, Threeward writes over the newer copy there.
  [What to do if that has happened](#passwords-are-missing-after-i-replaced-my-stick).
  *Fixed in 1.3.0*: the newer copy is put aside first.
- **"Stick lost, stolen or broken?" can offer the wrong vault**, if the stick that is plugged in holds
  another vault than the copy on this PC. To get the one on the stick, press **Use a backup file
  instead** and pick `vault.pv` in the folder `PassVault` on the stick. *Fixed in 1.3.0.*
- **"Careful: this backup is older" can be a false alarm.** Threeward says it even when the file and the
  copy on this PC are two different vaults. If you know it is the right file, go on. *Fixed in 1.3.0.*
- **Wrong 12 words are noticed too late** when you replace a stick: only at the end, after you chose the
  stick and the PIN. Nothing has changed then. On Windows there is no way back to the words, so close
  the window and start again. *Fixed in 1.3.0.*
- **"The old stick is a dead key" promises too much.** It still holds an old copy of your vault.
  [I lost my stick](#i-lost-my-stick-or-it-broke) says what to do if it was stolen. *Fixed in 1.3.0.*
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

**Was it stolen?** The old stick still holds an old copy of your vault, even after you have made the new
one. To be safe, change your passwords: you get a list of them at the end. And set your other PCs up
again with the new stick. Until you do, the old stick and your PIN still open that old copy there.

If no PC you set up is left, you need [a backup file](MANUAL.md#backing-up) and the 12 words you had
when you made it.

### Passwords are missing after I replaced my stick

The new stick was made from a copy that was not your newest one: on a PC you had not used for a while,
or from an old backup file. What is missing is in the newer copy, on the PC you used **last** before
that.

(You made no new stick? Then an older copy of your vault got onto your stick, and you saved in it. The way
back is the same. Your 12 words have not changed: type the ones you have now.)

Look on that PC first:

- **You have never opened the new stick on that PC?** Good. Do not do it now. Its spare copy has
  everything.
- **You have, with a PIN or just with the 12 words?** From version 1.3.0 on, the newer copy is still
  there. It is a file whose name starts with `vault-`, in the folder `%USERPROFILE%\PassVault` (on Linux
  `/home/YOU/.local/share/threeward`, with your own user name for YOU). Version 1.2.2 writes over it.
  You then find it as `vault.pv.bak` in the same folder, but only until you save something or open your
  vault again. So copy that file to your desktop now, and use the copy.
- **It is not there any more?** Then you need a backup file, or the old stick if you still have it. The
  file to pick on the stick is `vault.pv` in the folder `PassVault`.

Now put the newer copy on the new stick. It takes the place of the vault that is on it now:

1. Write down what you added or changed since you have the new stick.
2. Unplug all sticks. On the PC with the newer copy, open Threeward and press **Stick lost, stolen or
   broken?**. If you have never opened the new stick on that PC, go on with the spare copy it shows.
   Otherwise press **Use a backup file instead** and pick the file. (To get to this PC's folder, paste
   its address into the bar at the top of that window and press Enter. To see `vault.pv.bak`, choose
   **All files** there, on Linux **All**. Is the file on your old stick? Then leave that one plugged in.)
   If there is more than one whose name starts with `vault-`, take the newest first.
3. Type your **old** 12 words, the ones from before the new stick. If your words do not open it, close
   the window and start again with the next one.
4. Plug the new stick in when it asks for a stick, and choose it. Does Threeward warn that you are using
   an older copy? Go on. It only compares the numbers of the saves, and this copy is the one you want.
5. You get **new** 12 words once more. Write them down. Then put back in what you wrote down in step 1,
   and set your other PCs up again with these words.

Do you have everything back, and Threeward still says that this PC kept another copy? Move the files
whose name starts with `vault-` to another folder, and it stops. Keep that folder for a while: a file in
it can be the last copy of another vault.

[More about the copies Threeward puts aside, in the manual](MANUAL.md#the-copies-threeward-puts-aside)

### My last change is not on the stick

Up to version 1.2.2 on Linux, this happens when the stick is pulled out too soon after a save. Threeward
then says "The vault on this stick is older than the one this machine last saw", or "That is not a
Threeward file", or nothing at all. The PC you made the change on still has it. Put it back on the stick,
on that same PC. Your PIN and your 12 words stay as they are.

(Did you change something on another PC after that? Write it down first, and type it in again at the end.)

1. Open this PC's folder: `/home/YOU/.local/share/threeward`, with your own user name for YOU. In most
   file managers you can press Ctrl+L and type that. (On Windows it is `%USERPROFILE%\PassVault`.)
2. **First copy every file whose name starts with `vault` from there to your desktop.** Then nothing you
   do next can cost you your change.
3. Plug the stick in, and open the folder `PassVault` on it in a second window. Copy the file `vault.pv`
   from this PC's folder there. Yes, replace the one that is there.
4. Eject the stick, wait until that is done, and plug it in again. Your PIN opens it, with your change.

**Is your change still not there?** That happens if you changed something on another PC after it, or if
you opened the stick with your 12 words and then saved. Your change is then in one of the other copies on
your desktop: `vault.pv.bak`, or one whose name starts with `vault-`. Put that one on the stick with the
steps under [Passwords are missing](#passwords-are-missing-after-i-replaced-my-stick), from "Write down"
on, and type the 12 words you have now.

Do you have everything back? Then delete the copies on your desktop.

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
4. Type your **old** 12 words, the ones from before, and follow the steps. If Threeward 1.2.2 warns that
   the file is older, go on: it compares the file with your new vault, which stays as it is.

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
it. A backup file, or a copy Threeward put aside, needs the words you had when it was made. Try every
set you have written down. Nothing is deleted, and you can try as often as you like.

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
- the files `vault.pv`, `keyfile.pvk` and `machine.pvm`, a copy whose name starts with `vault-`, or a
  backup of your vault
- your licence, the block of text you paste in
- a screenshot with a password in it
