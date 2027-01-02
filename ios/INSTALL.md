# Putting the iPhone app on your own iPhone

Without the App Store and without paying. An iPhone only runs apps signed through Apple, but a
**free** Apple account can sign apps for your own phone, and a Windows program does the signing and
installing for you over USB. The app itself is built on GitHub's Macs.

This is for testing. The paid way (the Apple Developer Program and TestFlight) has none of the
limits below.

## Get Threeward.ipa

1. Open the latest **Build** run on `main`:
   https://github.com/AsserAl1012/Threeward/actions/workflows/build.yml?query=branch%3Amain
2. At the bottom, under **Artifacts**, download **threeward-iphone-ipa**. It comes as a zip: unzip it to
   get `Threeward.ipa`. (You need to be signed in to GitHub.) Each download is kept for 30 days.

## Install it

1. **Make a second, free Apple account** just for this. Never type your main Apple ID into these tools.
2. **On the PC**, install iTunes and iCloud from Apple's website (if you have the Microsoft Store
   versions, remove them first), then install **Sideloadly** (https://sideloadly.io).
3. **Plug in the iPhone**, unlock it and tap **Trust**.
4. **Drag `Threeward.ipa` into Sideloadly**, sign in with the spare account, press **Start**.
5. **On the iPhone:**
   - Settings > General > VPN & Device Management > trust that account.
   - Settings > Privacy & Security > **Developer Mode** > on > restart > tap **Enable**.
6. **Leave Sideloadly's auto-refresh on.** It signs the app again every few days while the PC is on.

AltStore (https://altstore.io) does the same job and is open source. It needs iOS 17.4 or later.
Use one of the two, not both.

## The first run: what to try

GitHub's Macs press every button of this app after every change, but in a Simulator. These things
only a real iPhone can show. Start with the made-up test vault, not your own: copy
`tests/fixture-vault.pv` from this repository onto a USB stick. Its 12 words are public:
`robot update wood buffalo behind later dismiss loyal brass trust eye shadow`

1. **The file from the stick.** Plug the stick into the iPhone (an older one needs Apple's Lightning to
   USB adapter). Press **Choose your vault file**, then **Browse**, and pick the file on the stick. The
   app then asks for the 12 words. If the stick does not show up, look at its format: an iPhone reads
   exFAT and FAT32, but NTFS is not on
   [Apple's list](https://support.apple.com/guide/iphone/external-storage-devices-iph95baac91f/ios).
2. **The PIN.** It needs the phone's security chip, which has never answered this app before. Type the
   12 words, choose a PIN and press **Use this PIN**: "A PIN is on".
3. **Face ID.** Press **Use Face ID** on the same screen. If iOS asks whether Threeward may use it,
   press **Allow** (iOS 27 may not ask). Then it looks at you: "Face ID is on". Press **Done**.
4. **Both of them.** Press **Lock** and open the vault with the PIN, then again with Face ID. Face ID
   should look at you once, not twice.
5. **Leaving.** With the vault open, look at the app switcher: the app's card must be empty. Go to the
   home screen and back: the vault is locked.
6. **Five minutes.** Set Settings > Display & Brightness > Auto-Lock to Never, open the vault and leave
   the phone alone. After five minutes the vault is locked and the app says why. Set Auto-Lock back.
7. **The clipboard.** Copy the password and paste it in Notes. Wait 20 seconds and paste again: nothing
   is left to paste.
8. **Ten wrong PINs.** After the tenth, the app says the PIN is deleted. Face ID and the 12 words still
   open the vault.
9. **A new face**, only if you do not mind setting up Face ID again afterwards: Settings > Face ID &
   Passcode > Set Up an Alternate Appearance. From then on Face ID must not open the vault any more: the
   app says the faces have changed, or does not offer Face ID at all.

All good? Then press **Forget this phone** and bring your own vault over the same way: press **Back up**
in Threeward on the computer and save the file on the stick.

Then **the sync**, which no Simulator can try (it needs a Threeward newer than 1.3.0 on the computer):

1. Change something on the computer. Press **Sync** on the phone and **Sync phone** on the computer. iOS
   asks the first time whether Threeward may use Bluetooth: press **Allow**.
2. The computer asks whether your phone may sync. It can only call it "iPhone", because iOS tells apps no
   more. Press **Allow** there, and both say that the phone has the newest vault. Is the change there?
3. Once more, and go to the home screen in the middle: the computer says that the connection was lost, and
   the phone still has the vault from before.
4. On Linux, the iPhone may ask once whether it should pair with the computer. Press **Pair**.

## The limits

- **The signature lasts 7 days.** After that the app will not open until it is signed again. Your
  vault stays as long as you install over the top - **never delete the app** to reinstall it.
- **At most 3** apps installed this way at once.
- **Developer Mode lowers your iPhone's security** - Apple says so. Turn it off when you are not
  testing (the test app then will not open until you turn it back on).
- **Always sign with the same spare account.** A different account resets Face ID and the PIN in
  the app. Your 12 words still open the vault.
- Sideloadly is closed source and re-signs the app, so it is trusted with it. AltStore is the
  open-source choice.
