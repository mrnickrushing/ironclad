# Ironclad: working notes for coding agents

A tower defence for iPhone and iPad (landscape), Unity **6000.0.85f1**, URP. Rushing Technologies. The tower is
an armoured train: it rolls across the frontier, each wagon is a weapon, raiders come in waves, and a run ends when the
engine's hull is gone. The player picks the route at junctions and can work the firebox (a timing mini-game). Steel
earned on runs buys upgrades that are kept. Design: `docs/DESIGN.md`. Don't describe it as an idle game anywhere (store
listing included): the junctions and the firebox are what set it apart.
Original names and places only, nothing recreated from an existing game. Free models only (CC0 first; CC BY credited
in `CREDITS.md` and in the game). Ads are rewarded only, never shown unasked.

**Nothing is shared with the studio's other games**, and nothing may be: no code, class or method names, shaders, tools,
UI art, icons, fonts, sounds, music, models, store text or web pages (Apple rejected five of the studio's apps at once
under 4.3/4.2.6). Write new things for Ironclad; never copy from a sibling repo, even "just the plumbing". IL2CPP puts
class and method names in the binary, so pick names of this game's own (railroad words: `Railroad`, `Cab`, `Consist`,
`Waybill`, `Roster`, `TicketOffice`, `Logbook`). The services are this game's own: App Store Connect app
"Ironclad: Rail Defence" (Apple ID 6834888824, bundle `com.rushingtech.ironclad`, team PH4AKDQ4Q7), RevenueCat project
`c5d6cc32`, AdMob app `~7307958921` with rewarded unit `/2358884575`, statistics worker `ironclad-stats`.

- `Assets/Scripts/Core` (no Unity dependency): `Roster` (wagons, raiders, lines, workshop upgrades, cards, tuning),
  `Waybill` (the save, including the run in progress), `Railroad` (tick in fixed 0.05 s steps at the running speed),
  `Railroad.Run` (miles, spawning, raiders striking, cars firing, shells, mending, stations and cards, whistle, mark,
  revive (a boss already beaten on the mile stays beaten, `RunState.bossDown`), closing a run), `Railroad.Workshop` (steel, upgrades, building and coupling wagons, the multipliers a run is
  fought with, field levels), `Railroad.Depot` (steel while away), `Railroad.Daily` (gift, tasks), `Railroad.Awards`,
  `Railroad.Rewards` (rewarded only: revive, double the run, double the depot), `Railroad.Shop`, `Railroad.Reminders`.
  Car 0 is the engine at x = 0; wagons trail at `Railroad.CarX(i)`; z is across the track. Raiders strike the nearest car
  that isn't `Out`; a wagon is out from plating 0 until a quarter is mended.
- Tests (`Assets/Tests/EditMode`): `RunTests`, `FrontierBoardsTests`, `PacingTests` (a greedy player's first hours: run
  `Tools/yard.py core --logger "console;verbosity=detailed" --filter "Name~FirstHours"` after any tuning change).
  Build sessions with `Bench.New()` (fixed clock).
- `Assets/Scripts/Game` (everything built from code at runtime; `IroncladGame` boots in any scene): `World/Consist`
  (the train stands at the origin and the country scrolls past: ground sheet, props and rails wrap every
  `Span * 2`; a station slides in when the run stops; `BuildCar` puts a weapon on each wagon, `BuildFoe` makes each
  raider; the simulation's events drive tracers, shells, bursts), `World/Cinders` (two particle systems, pooled lines,
  shells, rings), `World/Lineside` (`Along`: a kit model laid along the track; `Tall`: stood at a height),
  `App/TrackCamera` (`Punch`), `App/Steamworks` (`Calliope`: interface sounds are files; the fight's sounds are made as
  it plays; the heartbeat under the music at low hull), `App/SlowMo` (the whistle, the Baron's fall; IroncladGame ticks
  it, unscaled), `App/Daylight` (the light through the day, lightning, `Danger`: the red edges; `Prime` sets the first
  frame's ambient), `App/Logbook` (the save file; `Read` also takes saves written before the fields were renamed).
- Platform (`Game/Platform`): `AppleKey` (Sign in with Apple), `CloudLocker` (iCloud key-value save), `FrontierBoards`
  (Game Center), `LineNotices` (local notifications), `RewardedAds` (AdMob, rewarded only), `Footplate` (haptics);
  `App/TicketOffice` (RevenueCat), `App/PlayStats` (statistics to the `ironclad-stats` worker's `/ingest`).
- Interface (`UI/Cab*.cs`): four faces picked by the run's phase (`Cab.Depot`, `Cab.Run` for the run, the station
  and the end), screens over the depot (`Cab.Screens`: workshop, train, today, awards, shop, settings), `Cab.Signs`
  (words rising from the fight, the toast). Riveted boiler plate: clipped-corner plates with an iron edge, a brass rim
  and rivets, nameboards for titles, an emerald-cut gem, painted by `Tools/art/plates_art.py`; type is Patua One and Bree Serif.
  Interface sounds are this game's own (`Tools/art/ui_sounds.py`, Seed Audio). Keep the look and sounds its own, not shared
  with the studio's other games.
  Check new screens at 1800x830 (`Tools/yard.py look`).
- Art (each script's docstring says how to run it): `Tools/art/fetch_art.py` fetches the two Kenney kits and the
  poly.pizza models into `art-src/free` (ignored by git), `Tools/blender/lineside_shapes.py` builds grass, pole and
  hammer, `Tools/art/models.py [id...]` converts to `Assets/Resources/Models/<id>.fbx`. Menu glyphs `Tools/art/icons.py`
  (Phosphor), plates and gems `Tools/art/plates_art.py`, sky `Tools/art/sky.py`, music `Tools/art/score.py`, interface
  sounds `Tools/art/ui_sounds.py`, app icon and loading picture `Tools/art/key_art.py` (painted with Higgsfield from the game's own train, prompts in
  the script, originals in `art-src/key/`; then `Tools/art/adaptive_icon.py`). The older Blender renders
  (`Tools/art/app_icon.py`, `Tools/art/loading_art.py`, from `Tools/art/night.py`) would overwrite them.
  Keep `CREDITS.md` and `Cab.Screens.CreditsText` in step with what ships.
- App Store: `docs/appstore/listing.json`, `gamecenter.json` (+ pictures from `Tools/art/gc_plates.py`),
  `Tools/appstore/iap.py` (the same products as `Railroad.Wares`); all the store scripts share `Tools/appstore/connect.py`
  and run in Codemagic (app "train", branch `codemagic/ironclad`, which downloads each script by name). Web pages are the `gh-pages` branch
  (https://mrnickrushing.github.io/ironclad/).

- Long-term layers: daily gift and three daily tasks from six (`Railroad.Daily`), awards, gems for each station first
  reached on a line, and the Baron's seals (`Roster.Perks`, `Railroad.BuyPerk`: one seal a boss, seven lasting perks, the
  workshop's second section). A new engine (`Railroad.Engine`: `Renew`, charters by `ChartersOnRenew`, `CharterMult`
  on damage, steel and the depot) and gem liveries (`Roster.Skins`, `BuySkin`/`UseSkin`; paint only, never stats).
  The last card's `NearMiss` and `NextUnlock`; one free deal of cards per station (`FreeReroll`, then `RerollGems`); since a deal can be bought, the station prints the card odds (`CardOdds`, tilted by the Lucky Table).
- Clarity (`Core/Railroad.Clarity.cs`): `NeighbourGifts`/`TrainGifts` (what supply and armoured wagons give each place; the
  tags under the wagons) and `ShuntPreview` (what a move would change, shown under every place while a wagon is picked);
  ×1/×10/MAX (`UpgradeCostN`, `BuyUpgrades`, `CarCostN`, `BuyCars`); three saved formations (`SaveFormation`,
  `UseFormation`, also at a station); `Debrief` (each gun's share, first wagon out, the worst raiders, one tip; the run
  tracks `dealt`, `hurtBy`, `firstOut`); `PurchasePreview` (the shop's before/after card); `NextGoal` on the depot and
  the UNLOCKED card (`NewlyUnlocked`, `Celebrated`); the Fireman's Pack timing test (`StarterVariant` by `cohort`).
  Daily tasks are drawn from a bigger pool by a per-day shuffle (`TasksFor`, kept in `taskIds`). With AUTO on, `Cab.UpdateOver` collects a finished run after a countdown.
- Trying again (`Core/Railroad.Practice.cs`, tests `TryAgainTests`, design in `docs/DESIGN.md` "Learning from a lost run"):
  the boss rematch (`CanRematch`, `StartRematch`, `RematchAgain`, `State.rematch`, `run.practice`: pays and counts nothing,
  `FinishMile` ends it, no revive or AUTO collect; `NoteBossMile` snapshots fields/scrip/ground on entering a boss mile)
  and the debrief experiment (`ExperimentSwap`, `TryExperiment`, `State.experiment`, `ExperimentResult`). UI:
  `Cab.Run.cs` (`RematchPlan`, `BuildRematchOver`, the tip's button). Junction outlooks `Railroad.OutlookOf` (note in the
  junction box, chips glow); freight countdown `run.freightLeft`/`Freight` event; boss tells `Consist.TellBosses`, whistle
  call sound `Steamworks` "cue".
- Depth: four bosses take turns by station (`Railroad.BossKind`, `Roster.Bosses`): the Baron's Carriage; the Convoy (three
  `escort` war wagons, takes 75% less while they live); the Long Gun (marks a wagon, `Warning` event and a red filling
  ring, fires on it and its neighbours after `Windup`; the whistle spoils it, `Spoiled`); the Mending Wagon (heals
  raiders within 12 m). Each has a `Hint` shown while it rides. Junctions on miles 2 and 6 of each leg (`Core/Railroad.Line.cs`,
  `Roster.Branches`, `RouteDef.Branches`, `Railroad.Throw`, `TakeBranch`; `run.junction`/`switchTo`/`leg`, the branch
  ridden is `boostKind`/`boostMiles`, `Railroad.OnBranch`, `MileLength`; what each branch paid over the main line is booked in
  `run.branchSteel`/`branchScrip`/`rode` and shown at the end as `RoutePaid` (under the steel) and `RouteStory` (WHY?)): main line, cutting, trestle, grade, water stop,
  telegraph, freight (full steam in `FreightSeconds` hauls it: +1 field level), repair spur, gulch, fitters' camp; on mile 9 of each leg the boss's ground (`Roster.ArenaMile`, `BranchDef.Arena`,
  `Railroad.Arena`: box canyon, river ford, dry lake duel). First runs: `SlowMo.Hold` at the first junction, `Cab.HandTarget`
  points at the lever and then the fire door. Boards `ironclad.board.fireman` (`State.bestChain`) and
  `ironclad.board.gulch` (`State.gulchMiles`); firebox sound `Calliope.TickBoiler` and haptics `Haptics.Rigid/Soft/Heavy/Warning/Tick`. The firebox (`Core/Railroad.Boiler.cs`: `Stoke`, `Needle`, `BoilerRate` on every
  gun's cooldown, `Stoked` event; `run.pressure`/`sweet`/`streak`/`steamLeft`). HUD in `UI/Cab.Line.cs` (junction
  panel, route strip, firebox), scenery in `World/Consist.Line.cs` (built ahead from the junction; `Cleared` keeps
  grass and props out of the gorge and the rock). Tests: `LineTests`, `BoilerTests`. Tactic cards (`CardDef.Behaviour`, once a run, `Needs` a wagon,
  gentler rarity scale `TacticMult`): Split Shells, Arc Through Smoke, Steam Recharge, Iron Decoy (`RefreshPlating`),
  Ricochet, Glass Cannon, and the order cards Crossfire (Gatling beside Cannon), Spotter (`run.spotted`), Relay Lines
  (Supply reaches two out). Elite raiders (`EnemyState.elite`, `Roster.Elite`: Armoured takes `ArmouredTakes` but crits,
  Swift, Wanted; `EliteChance` from `EliteFrom`, picked by `Hash01` of the raider's id so the dice are untouched; ×3
  scrip; drawn taller and ringed in `Consist.EliteColour`). Each line's rule (`RouteDef.Rule`, `LineRule`): Badlands
  dust (`DustUp`: less reach, slower raiders), High Pass ambush (`PinesRing`), Salt Flats surges (`SurgeOn`), Black
  Canyon elites from mile 1 ×2; named on the depot and in the run hint. First-line bosses not yet passed ride lighter
  (`GreenBossMiles`), and guns clear a shielding escort first. Tests: `LineRuleTests`. The Wanted board (`Core/Railroad.Wanted.cs`,
  on AWARDS: `Posters` for each raider, elite and boss, three tiers, `ClaimPoster` pays gems and `PosterScrip` +2% a
  tier for good; `State.wanted`/`posters`; portraits `Consist.FoeIcon`; tests `WantedTests`). The Baron's Ironclad
  (`baron`): on Black Canyon every `BaronEvery` miles (`BossKind(mile, route)`), escort-shielded with a broadside
  windup, `BaronSeals` more seals. A boss rides in with a nameboard (`Cab.UpdateBossIntro`). Cards show a glyph (`CardDef.Icon`, or painted art at `Resources/UI/Cards/<id>.png` if added),
  a rarity glow and the wagons they help (`Cab.CardFace`). Each wagon kind wears its colour on a band along the sill under any theme (`Consist.RoleColour`,
  `RoleBand`). Wagons look heavier at levels 10/25/50 (`CarTier`,
  `Consist.Heavier`); guns kick, mortars dip, supply cars pulse, fitters spark; wagons scorch as plating runs down and
  say FIXED when patched; raiders stand on soft shadows with rings when striking; landmarks pass at miles 3 and 7 of
  each leg (`Consist.BuildLandmark`, kept within 15 m of the line or the camera can't see them).
- Meta (`Core/Railroad.Meta.cs`): themes paint the whole train (`SkinDef` engine tint, wagon tint `WR/WG/WB`, smoke
  `SR/SG/SB`, pennant and depot bunting `FR/FG/FB`; `From` names where an unsold one is earned); SEE IT tries one on at
  the depot (`Consist.PreviewSkin`, `Cab.BuildPreviewBar`). Mastery (`Railroad.Masteries`, `ClaimMastery`) gives titles
  (`State.titles`, worn one under the depot's sub line, `UseTitle`) and three themes. Builds that work (`Railroad.Builds`,
  `UseBuild`, couple a tested order in one tap). The weekly trial (`Railroad.Trials`, `Week`, opens at mile 20,
  `StartTrial`): a fixed train at `TrialDef.Level`, the same seed for everyone that week, no workshop, steel, revive,
  bests or plans, one free redeal a station and none for gems, no AUTO fireman; a run keeps the week it set off in
  (`RunState.trialWeek`, `TrialRunning`) even past Monday, and its best counts for that week; marks at miles 10/25/40 give two
  titles and the Proving Ground theme. The depot grows (`Railroad.Depot`: sidings, parked old engines, trophy flags, workers). The expedition (`Railroad.Steps`, 30 free steps a 28-day season,
  `AddExp` one a mile and five a boss; steel, gems, seals, a title and the Pathfinder theme) is on TODAY. Telemetry:
  Theme.previewed/bought, Mastery.claimed, Title.worn, Build.used, Trial.started/finished, Expedition.claimed.
- `Game/Debug/Hostler.cs` (editor only) plays through the real HUD methods: `Hostler.Begin(10)`, `Hostler.Report()`.
- `Tools/yard.py` is the workbench: `core`, `compile`, `tests`, `look <out.png> [warm] [C#]`, `storeshot`, `ship`.
  `ship` switches the Editor to iOS, recompiles, builds, refuses an export without the AdMob id or the entitlements,
  and uploads the Xcode project to the GitHub release `ios-latest` with `ios-export.json` (commit, run id, version,
  sha256). It refuses uncommitted changes in Assets/ProjectSettings/Packages, empties `ios/` first and gives the export
  a run id: only Unity's report carrying that id counts, and `Shipyard.ExportXcode(run)` writes it to `ios/BUILD_RUN` on
  success only, so a stale export or an old report can't be stamped as this commit. The EAS build (`.eas/build/ios-unity.yml`, `eas build -p
  ios --profile production`, from the same commit) refuses an export whose sha256 or commit doesn't match
  (`EAS_BUILD_GIT_COMMIT_HASH`): `ios-latest` is overwritten by every export. Codemagic's `ironclad-testflight` is the
  costly fallback and doesn't check.
  Music: "day" while rolling, "night" at rest.
- Google Play: `Tools/android-build.sh` runs Unity in **batch mode** from a second worktree
  (`git worktree add ../ironclad-android feat/android`; no Editor may have it open) and calls `Shipyard.BuildPlayBundle()`
  (signed `android/ironclad.aab`, ignored by git, with `ironclad.aab.json`: commit, versionCode, sha256; it refuses
  uncommitted changes, so a bundle is always a known commit; check out the release commit in the worktree first). Batch mode matters: the AdMob plugin resolves Android dependencies
  before every build and asks with a dialog (EDM auto-resolution and its prompts are off in
  `ExternalDependencyManagerResolverSettings.asset`). `Shipyard.ReadyForPlay` holds the Android settings (package
  `com.rushingtech.ironclad`, the iOS bundle id; IL2CPP ARM64; API 24 to 36; Activity entry; the custom manifest in
  `Plugins/Android`, which also removes AdMob's AD_ID permission: no advertising id, as promised; the notification glyph
  `Assets/Icon/notice_small.png` from `Tools/art/notice_icon.py` as "icon_0"; the adaptive icon layers
  `Assets/Icon/adaptive_back|front.png` from `Tools/art/adaptive_icon.py`). The upload key stays in
  `~/.android-keys/ironclad-upload.{properties,jks}`: never print, copy or commit it, and never leave passwords in
  ProjectSettings. Android-only code sits under `#if UNITY_ANDROID && !UNITY_EDITOR` (or `Cab.OnAndroid` for words and
  rows) so the iOS build is unchanged: AdMob's Android units, RevenueCat's `goog_` key, the `LineNotices` channel and
  permission, `Footplate.Rumble`, Play's in-app review (`Plugins/Android/CommentBook.java`; the review is only ever the store's own prompt, `Cab.Review.cs`), and the back button (`Cab.StepBack`, also Escape in the
  Editor; with nothing left to close it asks LEAVE IRONCLAD? and `Handbill.StepOff` sends the task to the back). Keep
  `androidPredictiveBackSupport` at 0: with it on, Android 13+ closes the app at the root and the game never sees back.
  Settings > MORE > Tell a friend opens the phone's share sheet (`Platform/Handbill.cs`, iOS `Plugins/iOS/IroncladShare.mm`). On Android, Settings has no Sign in with Apple, iCloud or Game Center rows.
  The cloud save on Android is a Google Play Games saved game (`Platform/PlayCloud.cs` + `Plugins/Android/PlayCloud.java`
  behind `CloudLocker.Native`; README "Google Play Games"). It arrives after launch, so a game begun before it was seen
  is `CloudLocker.Fresh` and never replaces it: the player is asked. `LastSynced` moves only when Play Games confirms the
  write (`PlayCloud.Written`, bookkeeping in `Core/SaveSync.cs` `WriteAck`); a write turned away as a conflict confirms
  nothing, so the other device's save is still offered. Every write has its own id, echoed by the Java side as
  `id\npayload`; an answer for a write already superseded (given up on after `GiveUp`) is ignored.
- **Christmas** (1 to 26 December by the phone's date; `docs/DESIGN.md`): rules in `Core/Railroad.Yule.cs`
  (`YuleSeason` the look, `YuleActive` the presents, `YuleOpen` keeps the card until the 31st while presents wait;
  `State.yule`, reset by `RollYule` each year), the Snowbound Pass branch, `YuleTrialOf` for December trials, seasonal
  wares (`WareDef.Seasonal`: `ironclad.yule.livery` non-consumable $2.99, `ironclad.yule.stocking` consumable $0.99,
  sold only in season, the stocking once a year). World: `Consist.Look` (snowy themes), `Snowfall`, `Garland`,
  `Present`; `Cinders.Flake`. UI: `UI/Cab.Yule.cs` (launch card, depot tile, present card), the shop's Christmas block,
  `SteamUpScreen` (Christmas art, days left, tips). Art and music: `Tools/art/christmas_art.py` installs from
  `art-src/xmas/` (Higgsfield; App Store event images in `docs/appstore/christmas/`). Telemetry: Yule.viewed,
  Yule.delivered, Yule.opened.

## Verify every change

```bash
Tools/yard.py core                           # rules tests without Unity (.NET 8)
unity pipeline install --project-path .     # once per clone (local dev tool, never commit it)
unity open . --until-ready
Tools/yard.py compile
Tools/yard.py tests                          # Unity edit-mode tests
Tools/yard.py look out.png 8
```

Keep `com.unity.pipeline` out of the committed `Packages/manifest.json`; don't commit `Packages/packages-lock.json`.
Only one Unity Editor open at a time on this machine.

- **Both sign-ins on both platforms** (one at a time; the ticket office files purchases under whichever is linked):
  Apple on Android opens Apple's page for the Services ID `com.rushingtech.ironclad.signin` (state/nonce are hashes of a
  secret kept in PlayerPrefs `ironclad.apple.ticket`); the stats worker's `/apple/arrive` verifies the token and parks it
  in D1 `apple_parcels` (migration `Tools/stats-worker/migrations/0001_apple_parcels.sql`), sends the browser back to
  `ironclad://pass?state=` (manifest intent filter), and `PlayStats.CollectApple` fetches it from `/apple/collect` with
  the secret. At arrive the worker also trades Apple's one-time code (client = the Services ID, client secret `sub` =
  Services ID) for a refresh token, kept only if Apple's reply names the same user (column `keep`, migration 0002); the
  phone stores it in PlayerPrefs `ironclad.apple.keep` and Delete account sends it to `/unlink {"keep"}`, which revokes it. Google on iPhone: `GoogleKey.PhoneClient` (OAuth iOS client), `Plugins/iOS/IroncladGoogleWindow.mm`
  (ASWebAuthenticationSession), PKCE code traded on the phone, only `sub` kept. Worker tests: `node --test` in
  `Tools/stats-worker`.
- **Sign in with Google (Android, optional)**: `Platform/GoogleKey.cs` + `Plugins/Android/GoogleSheet.java`
  (Credential Manager, answers by `UnitySendMessage` to `GoogleKeyListener`; libraries in
  `Editor/GoogleAccountDependencies.xml`). The ticket office files purchases under `GoogleKey.OfficeId` on Android.
  `WebClient` is the OAuth web client "Ironclad sign-in (web)" in Google Cloud project `rushingtech-ironclad-games`
  (the Play Games project). Delete everything unlinks it. The stats worker's `/unlink` revokes Sign in with Apple
  once the secrets `APPLE_TEAM`, `APPLE_KEY_ID`, `APPLE_KEY` are set; `/erase` deletes an install's statistics.

- **Stakes** (`Core/Railroad.Stakes.cs`, tests `StakesTests`, UI `UI/Cab.Stakes.cs`): the **hot run** (`run.hot` counts raiders
  turned back; every `HotEvery` is a step of `HotStep` more scrip and steel up to `HotMost`; a wagon knocked out or `HotBlow`
  of the hull lost ends it, `Cooled`; chip under the hull bar); **forced draught** (`ForcedDraft` from `DraftAt` pressure:
  `DraftRate` on every gun for `DraftSeconds`, the fire back to banked; the button over the firebox); the **Saboteur**
  (`EnemyDef.Choke`: passes the wagons for the engine, its blow chokes the firebox: no steam gift, no whistle steam,
  `Choked`); the slow beat under a tenth of the hull (`Cab.UpdateStakes`); **contracts** (`Roster.Contracts`,
  `SignContract`, `Signed`, open at mile 20: Thin Plate, Silent Running, The Baron's Best; `run.contract`);
  **Today's Dispatch** (`StartDispatch`: a trial run with `run.dispatchDay`, the day's train `DispatchOf`, luck and
  contract `DispatchTerms`; `DispatchGems` once a day at `DispatchMark`; never reported to the weekly trial board);
  the **Conductor's Path** (`Railroad.Path`, `TakePath`, at the top of AWARDS); the **album** (`State.seen`: `card:`,
  `foe:`, `branch:` keys, `Note`, `SeedAlbum` for older saves; title Line Historian); **wagon paint** (`Roster.Paints`,
  `BuyPaint`, `Repaint`, `CoatOf`: gems, paint only, under WAGONS on the TRAIN screen; `Consist` tints the body). Boss
  grounds: the Mending Wagon mends itself fast on the dry lake, the Long Gun's blast reaches two cars each way in the
  box canyon (`Cab.GroundHint`). Telemetry: Boiler.draught/choked, Contract.signed, Dispatch.started/finished,
  Path.taken, Paint.bought/worn.
  The dispatch has its own day, `DispatchDay` (turns at 07:00 UTC everywhere, as Play Games' daily boards do), and a daily
  board `ironclad.board.dispatch` (`FrontierBoards.ReportDispatch`/`ShowDispatch`; Game Center recurring PT24H from 07:00
  UTC, "recurrence": "daily" in gamecenter.json; Play id in docs/play/games.json, opened with `PlayCloud.ShowLadderToday`).
  Contracts are six (also Company Scrip `Scrip`, Express Timetable `Pace`, Iron Riders `Tough`), three to a page on the card.
  **Service marks** (`Railroad.Marks`, `MarkDef`, `TakeMark`; card `ShowMarksCard`, rows on AWARDS): three marks
  (`Roster.GunMarks`/`HaulMarks`/`BossMarks`, gems `MarkGems`) for every gun (`State.carKills`), every other wagon
  (`State.hauls`, miles cleared while it rolls) and every boss (`State.falls`); never on a trial or practice train. They sit
  beside the older nine masteries of `Railroad.Meta` (titles and skins), not in place of them.
