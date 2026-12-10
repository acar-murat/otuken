# iPhone build

Xcode only runs on macOS, so the iPhone version is built on a GitHub macOS runner by
`.github/workflows/ios.yml`. The repository is public, so those minutes are free.

## Build it

GitHub → **Actions** → **iOS build** → **Run workflow**. The build takes about 15–25 minutes.
The result is an artifact called `Otuken-<version>-ios`, which holds
`Otuken-<version>-ios-unsigned.ipa`. Every `v*` tag also builds it and attaches the file to that
release.

Locally, the iOS preset only exports an Xcode project (`application/export_project_only`). The
workflow does the same, then runs `xcodebuild` with code signing turned off.

## Put it on your own iPhone (no paid account)

An unsigned `.ipa` can be signed with a free Apple ID and installed from Windows:

1. Install iTunes from apple.com (not the Microsoft Store version) and **Sideloadly**
   (sideloadly.io), or AltStore.
2. Connect the iPhone by cable and trust the computer.
3. Drag the `.ipa` into Sideloadly, sign in with your Apple ID, then press Start.
4. On the iPhone, turn on **Settings → Privacy & Security → Developer Mode** (iOS 16+) and restart.
   Then go to **Settings → General → VPN & Device Management** and trust your Apple ID.

A free Apple ID's signature lasts **7 days**, and it allows at most 3 apps. After that, install it
again.

## Things that need the paid Apple Developer Program

- TestFlight, the App Store, and installs that last a year.
- **Finding LAN rooms automatically.** Since iOS 14, sending and receiving UDP broadcasts (how
  rooms announce themselves, see `scripts/net.gd`) needs Apple's multicast entitlement
  `com.apple.developer.networking.multicast`. Apple grants it on request, and only to paid
  accounts. Until then, iPhones join a room by typing the host's IP address. The game asks for
  the Local Network permission the first time.

### Buying the membership from Türkiye

- Price: **$99/year** on the website. Forum reports from Turkish developers show **1,029 TL**,
  charged in lira, which is far cheaper than $99 at current exchange rates. Check the price
  shown before paying.
- **Enrol in the Apple Developer app on the iPhone** (App Store → "Apple Developer" → Account →
  Enroll). It bills in lira through your Apple ID's payment method, so there is no foreign-currency
  card fee, and identity is checked with your ID card in the app. Apple support has also pointed
  Turkish developers whose web checkout failed to this route.
- Enrol as an **Individual** with the same name as on your ID (Türkiye Cumhuriyeti kimlik kartı).
  An Organisation needs a D-U-N-S number and a registered company. The fee waiver is only for
  non-profits, schools and government bodies.
- If payment keeps failing (a known problem with some Turkish cards): try a card with 3-D Secure
  and online/international payments turned on in your bank app. Since the app bills through the
  App Store, Apple ID balance from a lira Apple Gift Card may also work, but this is not confirmed. If it is charged but not activated
  within 48 hours, contact Apple Developer Support with the order number; don't pay again.

### Once you have it: signed builds

1. In App Store Connect, create the app with the bundle ID `com.otuken.arena`.
2. Make an Apple Distribution certificate (.p12) and an App Store provisioning profile. Apple's
   tools for this need a Mac. Without one, use App Store Connect API keys with fastlane `match`
   in CI.
3. Add them as repository secrets, and the workflow can be extended to sign and upload to
   TestFlight.
