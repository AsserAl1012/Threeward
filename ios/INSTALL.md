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
