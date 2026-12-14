# Ironclad: Rail Defence

A tower defence game for iPhone and iPad, played in landscape. The tower is an armoured train crossing the
frontier. Each wagon is a weapon, raiders ride in waves, and a run ends when the engine's hull is gone. Twice a leg the
player throws the switch at a junction and the branch changes the fight; the firebox is a timing mini-game that makes
every gun fire faster. Steel earned on a run buys workshop upgrades that are kept, so each run gets further.

- **Made by:** Rushing Technologies.
- **Built with:** Unity 6000.0.85f1 and the Universal Render Pipeline (URP 17).
- **App Store:** "Ironclad: Rail Defence", bundle `com.rushingtech.ironclad`.
- **Google Play:** package `com.rushingtech.ironclad` (the same id), signed App Bundle from `Tools/android-build.sh`.
- **Who plays it:** mobile players who like tower defence and roguelike runs in short sessions. The depot also earns
  while the game is closed, and the player comes back to collect.

This is not a web app: there are no routes, no web server and no SQL database behind the game. The sections below
describe the game's equivalents (screens, the save file, the statistics worker). Full design: `docs/DESIGN.md`.
Notes for coding agents: `CLAUDE.md`.

## Roles

| Role | What it can do |
|---|---|
| **Player (guest)** | Plays without an account: runs, the workshop, the train, daily gift and tasks, awards, the shop, opt-in rewarded ads and Game Center. Restores one-time purchases through their Apple account. Can delete their progress (Settings, Delete account). The save is kept on the device and in the player's own iCloud. |
| **Player signed in with Apple** | All of the above. Purchases are also tied to the Apple ID in RevenueCat, so they follow the player to a new phone. Delete account also signs them out. |
| **Operator (the studio)** | No in-game admin. Works through `Tools/`: App Store listing, purchases and Game Center (`Tools/appstore/*.py`, using an App Store Connect API key), the iOS export (`Tools/yard.py ship`), and reading play statistics from the Cloudflare D1 database (`Tools/stats-worker`). |

## Screens

The interface is built from code at runtime (`Assets/Scripts/Game/UI`). There are no URLs. The run's phase picks one
of four **faces** (`Cab.cs`, `enum Face`); **screens** open over the depot (`Cab.Screens.cs`, `enum Page`).

| Screen | Where | Purpose |
|---|---|---|
| Loading | `UI/SteamUpScreen.cs` | Key art and the Rushing Technologies logo while the world is built. |
| Depot (home) | `Face.Depot`, `Cab.Depot.cs` | Between runs. Pick the line, the speed, AUTO and Express (start part-way down the line), then set off. Shows the depot's steel earned while away (one free double a day, then an ad), the TODAY badge and the bottom bar: WORKSHOP, TRAIN, AWARDS, SHOP, MORE. |
| Run | `Face.Run`, `Cab.Run.cs` | The fight. Mile and hull bars; buy field levels with scrip under each car; the whistle; tap a raider to mark it; speed control. |
| Station | `Face.Station` | Every tenth mile after the boss: choose one of three cards (Common/Rare/Epic; one free new deal, then gems) and recouple the wagons. |
| Run over | `Face.Over` | Results: miles, raiders, steel, how close the run came and the next unlock. Revive once (an ad or gems) and double the steel (an ad). With AUTO on it collects after a countdown. |
| Workshop | `Page.Workshop` | Steel upgrades kept for good. Below them, the seven perks bought with the Baron's seals, then A NEW ENGINE (start again for charters). |
| Train | `Page.Train` | Build wagons from plans, level them, and choose their order (up to eight behind the engine). Liveries for the engine (gems). |
| Today | `Page.Today` | Seven-day gift (a missed day loses nothing) and three daily tasks. |
| Awards | `Page.Awards` | Achievements that pay gems, and Game Center. |
| Shop | `Page.Shop` | Gem packs and one-time purchases, steel bought with gems, restore purchases. |
| Settings ("MORE") | `Page.Settings` | Sound, music, battery saver, vibration, reminders, anonymous statistics, Sign in with Apple and Sign in with Google (both on both platforms), the conductor's name, Rate, privacy policy, help and support, Credits, Delete account. |
| Cards | `Cab.Placard(...)` | Welcome ("ALL ABOARD"), The Depot, Fireman's Pack offer, Conductor (the name), rate prompt (`Cab.Review.cs`), Credits, delete confirmation. |
| Signs | `Cab.Signs.cs` | Words that rise from the fight, and wires (short messages). |

Web pages (gh-pages branch, https://mrnickrushing.github.io/ironclad/): home, support and privacy policy.

## Data model

### The save (`Assets/Scripts/Core/Waybill.cs`)

The save is written as JSON by `JsonUtility` to `ironclad_save.json` in `Application.persistentDataPath`. It is copied
to the player's iCloud key-value store (`Platform/CloudLocker.cs`; the rules for conflicts are in `Core/SaveSync.cs`).
`Logbook.Read` renames the fields of saves written before build 9 as it loads them.

| Record | Main fields |
|---|---|
| `Waybill` | `version`, `seed`, `writtenAt`, `played`, `driverName`, `gems`, `steel`, `lifetime`, `route`, `speed`, `auto`, `express`, `train` (wagon ids, front to back), `cars` (built wagons and their levels), `upgrades`, `seals`, `perks`, `best` (best mile per line), `charters`/`engines`/`lifetimeAtRenew` (new engines), `skin`/`skins` (liveries), `run`, the totals (`runs`, `kills`, `miles`, `whistles`, `cardsTaken`, `bosses`), `depotAt`, `doubledOn`, `prizeDay`/`prizesToday`, `lessonStep`, `aimIndex`, `honours`, `noticed`, `startDay`, `parcelDay`/`parcelRun`, `starterShown`, `orderDay`/`ordersPaid`/`orderBase`, `holdings`, `serialsSeen`, `openTickets` |
| `RunState` (the run in progress, saved too) | `route`, `mile`, `mileTime`, `phase` (Rolling/Station/Over), `hull`/`hullMax`, `scrip`, `steel`, `kills`, `cars`, `enemies`, `shells`, `queue`, `spawnIn`/`spawnGap`, `bossOut`, `mark`, `whistleIn`, `cards`, `offer`, `revived`, `doubled`, `seals`, `time`, `startBest`, `rerolled`, `retired`, `left`/`bossLeft` (the near miss), `junction`/`switchTo`/`leg`/`wired`/`boostKind`/`boostMiles` (the line), `pressure`/`sweet`/`needleAt`/`shovelIn`/`streak`/`steamLeft`/`shovels`/`perfects` (the firebox) |
| `CarState` | `type`, `plating`/`platingMax`, `field`, `cooldown`, `down`, `downFor` |
| `EnemyState` | `id`, `kind`, `x`, `z`, `hp`/`hpMax`, `damage`, `cooldown`, `stun`, `facing`, `striking` |
| `Shell`, `Pick`, `Rung` | a shell in flight; a card and its rarity; an id with a level |
| `OpenTicket` (`Railroad.Ledger.cs`) | a purchase started on this device and not yet paid out (`item`, `opened`) |

Fixed content (`Core/Roster.cs`) has no table either: 10 cars (engine, Gatling, Cannon, Supply, Sharpshooter, Armoured,
Furnace, Mortar, Fitters', Dynamo), 7 raiders including the Baron's Carriage boss, 5 lines (Prairie, Badlands, High
Pass, Salt Flats, Black Canyon), 13 workshop upgrades, 7 perks, and the cards.

The device also keeps small preferences in `PlayerPrefs`: sound, music, battery saver, the rate prompt, the telemetry
id and opt-out, the Apple user id, and the cloud sync markers.

### Play statistics (`Tools/stats-worker`, Cloudflare D1 database `ironclad-stats`)

The game posts batches of up to 50 signals to `POST /ingest` as `{"events":[{name, device, sitting, at, test, n, data}]}`.
They land in one table, `signals` (`schema.sql`): `id`, `arrived`, `made`, `device` (SHA-256 of a random id made on the
device), `sitting`, `name`, `test`, `n`, `line`, `mile`, `best_mile`, `lines_open`, `minutes`, `version`, `platform`,
`model`, `data` (every field sent, as JSON). It has no IP addresses and no
names, and a nightly job deletes anything older than a year. (The older `events` table is kept for earlier builds.)

Event types sent: `Session.started`, `Session.paused`, `Run.ended`, `Progress.station`, `Line.opened`, `Wagon.built`,
`Performance.sample`. Telemetry is off in the Editor and when the player turns it off in Settings.

## Third-party services

| Purpose | Service | Where |
|---|---|---|
| Sign-in | Sign in with Apple (`com.lupidan.apple-signin-unity` on iPhone; Apple's page for the Services ID `com.rushingtech.ironclad.signin` on Android, answer parked at the stats worker's `/apple/arrive`, back through `ironclad://pass`, collected at `/apple/collect`) and Sign in with Google (Credential Manager on Android; on iPhone `Plugins/iOS/IroncladGoogleWindow.mm` with the iOS OAuth client and PKCE) | `Game/Platform/AppleKey.cs`, `Game/Platform/GoogleKey.cs` |
| Save sync | iCloud key-value store on iPhone, a Google Play Games saved game on Android (no server) | `Game/Platform/CloudLocker.cs`, `Plugins/iOS/IroncladCloud.mm`, `Game/Platform/PlayCloud.cs`, `Plugins/Android/PlayCloud.java` |
| Payments | App Store and Google Play in-app purchases through RevenueCat (`com.revenuecat.purchases-unity`) | `Game/App/TicketOffice.cs`, products in `Core/Railroad.Shop.cs`, `Tools/appstore/iap.py` |
| Ads | Google AdMob, rewarded only and non-personalised (`com.google.ads.mobile`) | `Game/Platform/RewardedAds.cs`, `Assets/GoogleMobileAds/Resources` |
| Leaderboards and achievements | Apple Game Center (4 leaderboards, one weekly; 17 achievements) | `Game/Platform/FrontierBoards.cs`, `docs/appstore/gamecenter.json` |
| Reminders | Local notifications (`com.unity.mobile.notifications`) | `Game/Platform/LineNotices.cs` |
| Statistics | Cloudflare Worker + D1 | `Game/App/PlayStats.cs`, `Tools/stats-worker` |
| Builds | iOS: Codemagic (signing and TestFlight upload), GitHub release `ios-latest`. Android: a signed App Bundle built locally, uploaded in Play Console | `Tools/yard.py ship`, `Tools/android-build.sh` |
| Email | none | |
| AI | none in the game. Art and music are made offline by the scripts in `Tools/art` from free CC0/CC BY models (see `CREDITS.md`). | |

Purchases: `ironclad.gems.small|medium|large|huge`, `ironclad.starter` (Fireman's Pack), `ironclad.doubler` (Rolling
Mill), `ironclad.pass` (Conductor's Pass), `ironclad.depot` (Night Shift).

## Design system

The look is parchment, oxblood and brass: painted panels and ribbons from `Tools/art/plates_art.py`
(`Assets/Resources/UI`), and the widgets in `Game/UI/Plates.cs`.

- **Fonts:** Patua One (`Plates.Bold`: titles, buttons, numbers) and Bree Serif (`Plates.Body`: body text), slab serifs in the spirit of railway signs and timetables, in
  `Assets/Resources/Fonts`. Both use the SIL Open Font License.
- **Palette (`Plates.cs`):**

  | Name | Colour | Used for |
  |---|---|---|
  | Ink | `#2E1B12` | text |
  | Paper / Panel | `#F6E7C6` | panels |
  | Card | `#F0D9AD` | cards |
  | Gold | `#F2AD29` | rewards, Awards |
  | Green | `#5CAD47` | go and buy, Shop |
  | Blue | `#3385A8` | Train, toggles |
  | Coral / Red | `#CC4233` | ribbons, close, Workshop, danger |
  | Grape | `#8C5CB8` | More / Settings |
  | Off | `#B2A899` | disabled |
  | Dim | Ink at 78% | secondary text |

  Scrims are `#240A0A` at 62%.
- **Canvas:** reference size 1920 x 940 with `Expand` matching (`Plates.Canvas`).
  - Screens wider than 16:9 (notched iPhones) draw everything about 15% larger, so the smallest labels clear 11 points.
  - 16:9 screens and iPads are limited by width.
  - `SafeArea` keeps the interface out of the notch.
- **Widths:**
  - There is no sidebar.
  - Over-depot screens are a centred panel 1520 units wide, running from 24 units above the bottom to 70 units below
    the top.
  - Cards are 880-980 wide (Credits is 1500 x 880).
  - The depot's bottom bar has five 284 x 112 buttons, 300 apart.
- **Breakpoints:** aspect ratio rather than width.
  - Wider than 16:9 (phones).
  - 16:9.
  - 4:3 (iPad).
  - Check new screens at 1800x830 and 1440x1080 (`Tools/yard.py look`).
- **3D view:**
  - Renders at most about 2000 px across and drops to 0.6 render scale while frames run long (`App/SteamGovernor.cs`).
  - Battery saver runs at 30 fps.

## Layout

```
Assets/Scripts/Core       rules without Unity: Roster, Waybill, Railroad.* (run, workshop, depot, daily, rewards, shop, ledger)
Assets/Scripts/Game       App/ (IroncladGame, TrackCamera, Daylight, Logbook, Steamworks, TicketOffice, PlayStats),
                          Platform/, UI/ (Cab, Plates), World/ (Consist, Cinders, Lineside, Lathe, Paints), Debug/Hostler
Assets/Tests/EditMode     Unity tests (RunTests, LineTests, BoilerTests, FrontierBoardsTests, PacingTests, EngineTests, ...)
Assets/Resources          models, UI art, fonts, audio, shaders, materials
Assets/Plugins/iOS        native iCloud, environment and haptics plugins
Assets/Plugins/Android    the custom main manifest (POST_NOTIFICATIONS; the AdMob SDK's AD_ID permission removed)
Assets/Editor             import rules, iOS capabilities, build steps
Packages, ProjectSettings Unity project
Tools/                    yard.py (the workbench), RulesCheck, appstore/, art/, blender/, stats-worker/
docs/                     DESIGN.md, appstore/ (listing, Game Center, screenshots)
```

## Running it

```bash
Tools/yard.py core            # rules tests without Unity (.NET 8 SDK)
unity open . --until-ready    # or open the folder in Unity Hub with 6000.0.85f1
Tools/yard.py compile
Tools/yard.py tests
```

Environment variable names used by the tools are listed in `.env.example`; the game itself reads none.

### Google Play

```bash
git worktree add ../ironclad-android feat/android    # once: Android builds stay out of the iOS checkout
../ironclad-android/Tools/android-build.sh          # Unity in batch mode (no Editor on that folder): android/ironclad.aab
```

The upload key lives outside the repo: `~/.android-keys/ironclad-upload.properties` (`keystore=`, `alias=`,
`password=`) and the `.jks` it names. The script passes it to Unity in environment variables; the build signs, then wipes the passwords and keystore path from the
player settings, so they never reach `ProjectSettings.asset`. The version code is the commit count
(`ANDROID_VERSION_CODE` overrides it). On Android the game hides Sign in with Apple, iCloud and Game Center, names
Google Play in the shop, sends reminders on its own channel (asking for POST_NOTIFICATIONS on Android 13+), buzzes
through the system haptics, and the back button closes the top card or screen.

### Google Play Games: sign-in and cloud save

iCloud's job on iPhone is done by a **Play Games Services saved game** on Android: one snapshot named `save` in the
player's own Google account (Google Drive's hidden app folder; no server of ours).

- SDK: `com.google.android.gms:play-services-games-v2:22.1.0`, added by `Assets/Editor/PlayGamesDependencies.xml` (the
  resolver writes it into `mainTemplate.gradle`). No Unity plugin: `Assets/Plugins/Android/PlayCloud.java`
  (`com.rushingtech.playcloud.PlayCloud`) is a small bridge that answers through `UnitySendMessage`, driven by
  `Game/Platform/PlayCloud.cs`. The project id is the string `game_services_project_id` in
  `Assets/Plugins/Android/PlayGames.androidlib` (read by the SDK's `com.google.android.gms.games.APP_ID` meta-data).
- Play Games signs the player in by itself at launch (v2, no button needed); Settings shows the save's state, or a
  SIGN IN row when the player is signed out. `PlayCloud` keeps a small name/value box (`Core/CloudBox.cs`) in the
  snapshot, so `CloudLocker` uses it exactly as it uses iCloud's key-value store.
- The snapshot is read over the network a moment **after** launch, so a reinstalled or new phone has already begun a
  new game when it arrives. That game is marked ``CloudLocker.Fresh``: it never overwrites the cloud copy, the player is asked
  ("Continue from your saved game?"). Writes go out at most once a minute and when the game goes to the background;
  a write is refused if the snapshot changed since this device last read it (another device), and the player is asked.
- Delete account empties the snapshot.
- Console: Play Games Services project **442756572527** (Cloud project `rushingtech-ironclad-games`, the id is its project
  number), Saved Games on, one Android credential for `com.rushingtech.ironclad` with the **Play app-signing** SHA-1
  `6D:B1:1D:F3:74:C5:03:4D:36:14:06:7D:4B:D3:DE:E2:96:37:B4:15` (so only builds installed from Google Play can sign in: a sideloaded bundle signed with the
  upload key would need a second credential). OAuth consent screen: External, in production since
  2026-12-05 (Branding: home page and privacy policy on `mrnickrushing.github.io`; no logo, so no verification).
- Still a draft: until the Play Games project is **published** (Play Games Services > Publishing) only testers of the
  internal and closed tracks can sign in; everyone else plays on with a device-only save. Its Properties page
  (description, category, icon, feature graphic) is filled in and it shows "Ready to publish": only the Publish click
  is left. Not yet tested on a device (2026-12-05).
