# To do, after 1.3.0

Small things that did not have to hold up a release. None of them can lose a password or open a vault to somebody else: whatever could
was put right before the release. This list lives on the branch `later`. Cross a line out when it is done.

## The Shuffle button

A button that makes a look nobody chose, with a short code to keep and to share. It is built and tested, on the branch `shuffle`. These come
first, because a code may never change its colours once a version with it is out:

- [ ] Keep the main colour away from red, or **Save** can look like **Delete**: in `Look.FromCode`, `Pick(1, 35, 335)` and not `Pick(1, 0, 360)`.
      Then give the pinned colours in LookTests their new values.
- [ ] The coloured band hardly changes in some dark looks: in `Look.Wash`, 0.22 and not 0.14. Look at every dark scheme afterwards.
- [ ] The letters in front of the entries can be too weak in a light grey window: `Ink(Rgb.FromHsl(...).ReadableOn(4, look.Raised))` in SiteMark.
- [ ] A code in small letters works in the box and not in the settings file: `.ToUpperInvariant()` in `Look.For`.
- [ ] "The code is all there is to such a look" is not true: dark or light belongs to it. In the manual, and in two comments.
- [ ] Smaller: Shuffle on a light look should stay light the first time; the message about a wrong code should show what a code looks like;
      a screen reader should say the new code; a test that a code needs a licence; a way back to the look before the last press.
- [ ] Join it with main, where the unlock drawings are now: both change the settings screens, LICENCE.md, MANUAL.md, index.md and `LicenceText.Adds`.

## Around the lost stick

- [ ] Let the 12 words that somebody types pick the newest copy that they open, and not the other way round.
- [ ] A button that puts this PC's newer copy back on the stick. Today the help page has steps for it.
- [ ] A warning on **Set up this stick** when this PC already has a vault.
- [ ] Two new sticks made from two copies of one vault: on the PC with the first one, **Stick lost, stolen or broken?** offers this PC's own copy as
      the newer one. `Recovery.FindVault` should take the stick's vault when the epoch is the same and the 12 words are not.
- [ ] A full stick says "the stick stopped responding". It should say that it is full.
- [ ] A drive that cannot be waited for (WebDAV, some virtual drives) was never tried. A save there may be called failed although it worked.
- [ ] Tests that are missing: those two sticks (copies are told apart by their words, not by their epoch); an older copy never takes the place of a
      newer one that was put aside; a file is read while a save has it open. And say in DEVELOPING.md that no test sees whether a save waits for
      the drive: only pictures of a whole drive do.

## The apps

- [ ] A button to change the PIN.
- [ ] Windows: a very large text size on a screen 1024 wide, maximised and then made smaller again: the window stands 4 px over the right edge.
- [ ] Windows: the PIN window closed in the last moment before the vault opens, about a twentieth of a second: the vault opens all the same.
- [ ] Windows: animations switched off in Windows while the PIN screen is up count from the next start.
- [ ] Windows: 115 MB of memory after the first unlock, about 325 MB after 50 of them, with and without a drawing. Find out what holds on to
      it. A vault window that is closed should be let go, so that nothing of the vault stays in memory longer than it has to.
- [ ] Windows: "Dll was not found" is said when the file for the drawings is missing, and also when something blocks it. Tell the two apart.
- [ ] Settings screen: a click on the drawing that is already picked should play it once more.
- [ ] Never tried with the unlock drawings: Windows 10, a second screen, 200 % on Windows, Wayland on GNOME and on KDE.
- [ ] Seasonal looks and sounds, more unlock drawings: a few with each version.
- [ ] A private way to ask about your data, in PRIVACY.md.

## For whoever builds it

- [ ] Run the play-tests of the real Windows and Linux app on GitHub for every pull request, not only by hand.
- [ ] NOTICES.txt, part 7, comes from .NET 10.0.16. Copy it again when GitHub builds with a newer .NET 10.
- [ ] Skip the Mac jobs when nothing they use has changed. They are slow and scarce.
