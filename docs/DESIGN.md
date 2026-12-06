# Ironclad: design

A tower defence where the tower moves and the player chooses the route. An armoured train crosses the frontier a mile
at a time; raiders ride in from both sides and along the track; every wagon is a weapon and the order they are coupled
in matters. Twice a leg the line splits and the player throws the switch: each branch changes the fight (where raiders
can come from, which guns can fire, how long the mile is, what it pays). In the cab the player can work the firebox, a
timing mini-game that makes every gun fire faster. A run ends when the engine's hull is gone. Steel earned on the way
buys workshop upgrades that are kept, so each run gets further.

What sets it apart: the defence isn't set up on a fixed map and left to run. The map is chosen as the train goes
(junctions), and a hot boiler rewards the player who is paying attention, while a banked fire costs nothing.

## A run
- **Miles.** A mile takes 22 seconds. Its raiders arrive over the first 15; the ones still alive carry over.
- **Raiders** strike the nearest car that still has plating. A wagon with no plating stops firing and is passed by until
  a quarter of it is mended. Blows on the engine come off the hull.
- **Scrip** from every raider buys field levels for a car, for this run only: more damage (or more of what a support
  wagon gives) and its plating made good.
- **Every tenth mile** a boss rides. When it is down the train stands at a **station**: one of three cards for the rest
  of the run (Common, Rare, Epic), the plating made good, part of the hull back, and the wagons can be recoupled.
- **The whistle** throws back and stuns every raider near the train (60 s to build steam). Tapping a raider marks it:
  every gun that can reach it fires at it first.
- **The end.** Once a run it can be revived (an ad or gems). The run's steel is banked when it is closed, and can
  be doubled by an ad. The last card says how close the run came ("3 raiders short of mile 40", "the Baron's
  carriage was down to 12%") and how near the next unlock is (a wagon's plans or the next line).
- **Feel.** The whistle and the Baron's fall play a moment of slow motion with a camera punch; raiders tumble from the
  whistle. Low hull pulses a red vignette and brings in a tension loop under the music. Knocked-out wagons lean and
  their guns droop; the wheels kick up dust (snow on the High Pass). A gold flag stands at the mile of the best run so
  far ("PAST YOUR BEST").
- **Stations** deal the cards again once free, then for gems.

## Junctions (`Core/Railroad.Line.cs`, `Roster.Branches`)
On miles 2 and 6 of every leg (`Roster.JunctionMiles`) a junction is ahead: the switch starts on the main line and
the line offers two of its own branches (three after the telegraph office). The player throws the switch at any time
before the train gets there (`Railroad.Throw`); the train takes the branch when the mile ends (`TakeBranch`). A leg never
offers a branch already taken on it; trials have no junctions. Each line has its own pool (`RouteDef.Branches`: the salt
flats have no cutting).

| Branch | Miles | What it does |
|---|---|---|
| The main line | 2 | Nothing changes. |
| The deep cutting | 2 | Rock walls either side: raiders can only come along the track, and the mortar can't fire. |
| The high trestle | 2 | A gorge on the near side: raiders only from the far bank. A knocked-out wagon stays out until the trestle is crossed. +50% steel. |
| The grade | 2 | A long climb: miles are 35% longer (less with the steam up), 40% more raiders, the boiler drains twice as fast, double steel. |
| Water stop | 1 | Hull +25%, every wagon's plating made good, the boiler topped up; the raiders waiting there ride in at once. |
| Telegraph office | 2 | +60% scrip, and the next junction offers one branch more. |
| Freight siding | 2 | +50% raiders, +60% steel; they ride in behind the train. Raise a full head of steam within 25 s of the siding and the freight is hauled aboard: +1 field level for every gun. |
| The repair spur | 1 | Half the raiders, 75% of the steel and scrip; the crane mends the most battered wagon (a knocked-out one comes back). |
| The gulch | 2 | Double steel and scrip; raiders hit 30% harder. |
| Fitters' camp | 1 | Two guns get a free field level; the stop costs six seconds. |

While a junction shows, the panel says what the thrown branch puts at stake (`Railroad.OutlookOf`): which wagons are at
risk there (their chips glow coral; the freight siding's last two, the weakest wagon on the trestle, grade, gulch and
ford, the first and last in the cutting) or what it wins (the spur names the wagon it mends).

### The boss's ground
On the mile before every station (`Roster.ArenaMile`, mile 9 of the leg) the line splits once more, and the station's
mile, where the boss rides, is fought on the ground chosen (`BranchDef.Arena`, `Railroad.Arena`). Every line offers these;
the panel's ribbon says CHOOSE THE GROUND.

| Ground | What it does |
|---|---|
| The main line | The boss as it comes. |
| The box canyon | Sheer walls: the boss and its riders only along the track, the mortar can't fire, the boss takes +40% from every gun. |
| The river ford | Raiders wade up out of the river right beside the train on the near side, the boss holds the far bank. Double steel, the boss's purse included. |
| The dry lake | A duel: no riders and no escort (the Convoy's guard included), the boss 60% tougher, one extra seal. |

The station on the route strip carries the chosen ground's sign in a badge. `State.arenas` counts bosses beaten on their own
ground.

The route strip under the mile is a stretch of line: a rail with a gold run up to the train, a dot a mile, a drawn
fork at each junction, each branch's sign in a disc (blue ahead, gold behind, red where the train is), the station's
crown on red. Signs: cutting a mountain, trestle an arch, grade climbing arrows, water stop a drop, telegraph a radio
tower, freight crates, gulch coins, fitters' camp a tent; box canyon crosshairs, river ford waves, dry lake a sun
(`Tools/art/icons.py`). Tapping the strip opens a key to the signs on this leg (`Cab.ToggleLegend`); a hint asks once.

The run's screen keeps the middle to the fight: one slim row along the top (hull, pause and speed at the left; the
mile, the leg's route strip and a line of help under it in the centre; scrip and steel at the right; gems stay off it),
the firebox small in the bottom left (it says what it does: "STOKE = FASTER GUNS", then "GUNS +n% FASTER"), the wagons
in the lane between it and the whistle, and the junction as a short list over the whistle (name and tag a branch, no
paragraph). Checked at 2000x921 (iPhone) and 1600x1200 (iPad).

The HUD shows the junction (one row a branch, THROW / THROWN, a ring for the time left) over the whistle, and the leg's
route under the mile: a cell a mile, forks at the junctions, the branches taken. The country changes with the branch
(`Consist.Line.cs`): rock walls in the cutting (and the light goes down), the gorge and river under the trestle, red
canyon walls in the gulch, the siding and its stranded freight, the water tower, the telegraph office and its poles, the
fitters' tents; for the boss's ground: dark walls with torches and the Baron's banners, the river with the raiders'
boats drawn up by the causeway, white cracked salt with mesas on the horizon.

## The firebox (`Core/Railroad.Boiler.cs`)
A mini-game in the run, optional. A needle sweeps the gauge (1.4 s each way, real time, so the same at any running
speed); tapping STOKE while it is on the gold mark is a perfect shovel (+0.16 pressure), near it a good one (+0.09),
anywhere else a clinker (-0.06). The mark moves after every perfect shovel. Above 0.55 pressure every gun fires faster,
up to +22% at full, and the whistle builds steam up to 50% sooner. Five perfect shovels in a row give a full head of
steam: every gun 30% faster for 8 s. Past full the safety valve lifts, the pressure drops to 0.7 and the streak is lost,
so the fire is kept high, not crammed. The fire drains toward banked (0.4) and drains twice as fast on the grade.
Left alone nothing is lost: the guns fire exactly as they did before the firebox. With AUTO on the fireman keeps a
working fire but never a hot one, and perfect shovels are the player's. Awards: the Master Fireman mastery (500 perfect
shovels); daily tasks for perfect shovels and branches taken; the Best Fireman leaderboard (most perfect shovels in a
row, `State.bestChain`: a full head of steam doesn't end the run of them, a good shovel, a clinker or the valve does).

Feel: every shovel scrapes the coal and thumps in; a perfect one rings on the door a step higher with each in the streak
and knocks the phone harder (a rigid haptic), a good one is a soft knock, a clinker the warning pattern. The fire's roar
under the fight rises with the pressure; near the top the boiler starts to hiss and the phone ticks like a heartbeat,
quicker as the valve gets close; the valve lifting is a heavy thump.

### Learning it (first runs)
The welcome card names both. At a new player's first junction (`State.junctions` 0, in their first two runs) the fight
slows to 0.4x (`SlowMo.Hold`) and the hand points at a lever until the switch is thrown or the train is there. Then,
until three perfect shovels are in, the hand points at the fire door, the gold mark pulses and the door says NOW! while
the needle is close.

## Learning from a lost run (`Core/Railroad.Practice.cs`)
- **The tip comes with something to do.** At the end of a run the debrief's tip has a button beside it.
- **Rematch the boss.** A run lost on a boss mile with the boss still riding (not a trial, not retired) offers REMATCH THE
  BOSS: free practice of that mile with the train as it rolled in (field levels and scrip from entering the mile, the hull
  it left the last station with). The station shows one suggested swap (MAKE THE SWAP), how to take this boss
  (`BossPlan`) and the ground (main line or the boss's grounds, tap to change). It pays and counts nothing: no steel, XP,
  kills, seals or revive. The end compares the boss's health, the hull left and the wagons still fighting against the run
  lost (then against the last try); AGAIN goes once more in the order the practice was left in, DONE closes it. The
  campaign train is given back as it was (`Rematch.home`) unless the player taps USE THIS ORDER. A practice counts
  nothing toward the lifetime totals (whistles, shovels, crits).
- **Swap & retry.** Otherwise, if the run argues for a swap (`SuggestSwap`: the top gun up behind the engine for a boss,
  a support wagon wasted beside another moved between guns, the toughest wagon to the back when the last went first),
  the tip becomes that swap and SWAP & RETRY makes it and starts a new run at once. That run's end shows YOUR EXPERIMENT:
  miles reached, hull when the first boss rode in (when either met one) and wagons still fighting, before and now. The
  retry sets off from the mile the run before did (`RunState.startMile`), holding the same cards (`startCards`) and
  meeting the same raiders on its first mile (`startSeed`), so only the formation differs.

## Boss tells
While the Long Gun aims, a red line runs from it to the marked wagon, that wagon and its neighbours swell in time and
glow on their chips, and the whistle pulses and rings its own two-note call (`cue`) once when it is ready to spoil the
shot. The Convoy's escorts are tethered to the boss by gold lines while they shield it.

## The train
The engine has its own deck gun. Behind it ride up to eight wagons (two at first): Gatling, Cannon, Supply (neighbours
fire faster), Sharpshooter, Armoured (neighbours take less), Furnace, Mortar, Fitters' (mends plating), Dynamo. Plans
for each turn up at a best mile; steel builds it and raises its level. Support wagons work on the wagons either side of
them, and raiders from behind reach the last wagon first, so order is a real decision.

## Between runs
- **Workshop:** damage, hull, plating, rate of fire, crits, scrip, steel, starting scrip, running repairs, the whistle,
  a longer train, faster running speeds.
- **Seals:** one from every one of the Baron's carriages brought down. They buy seven lasting perks (a higher
  starting field level, knocked-out wagons that come back, an extra card at stations, better card odds, a longer
  whistle stun, more hull on a revive, more depot steel).
- **Lines:** five, each much harder and richer than the last; the next opens at a mile on the one before.
- **A new engine** (shown once Badlands Cut is open): the workshop and the wagons start again from a Gatling Car, for
  charters (the square root of this engine's steel over 100k). Each charter makes steel, damage and the depot 10%
  stronger for good. Gems, seals, perks, lines, plans, awards, purchases and liveries are kept. The first new engine
  comes with the Charter Green livery.
- **Liveries:** the engine's paint and model (Prairie Belle, Brass Baron, Black Diamond), bought with gems. Paint only:
  no stat changes.
- **Depot:** while the game is closed, patrols bring home a share of the steel the best line would pay, for eight hours.
  Doubling it is for a watched ad.

## Money
Free. Rewarded ads only, never shown unasked: revive, double the ended run's steel, double the depot (eight a day). Purchases: four gem packs, Fireman's Pack, Rolling Mill (steel doubled), Conductor's Pass (ad
rewards without the ad), Night Shift (depot +4 h). Nothing in the game needs a purchase.

Not done on purpose: forced ads, energy, pay-only walls, punishing streaks, fake players.

## Daily and long-term
A seven-day gift (a missed day loses nothing), three daily tasks from a list of six, awards, gems the first time each
station on a line is reached, and a weekly Game Center leaderboard of the furthest run (resets every Monday). Game
Center also keeps the furthest mile, miles rolled, raiders turned back, Best Fireman and Gulch Runner (every mile rolled
through the gulch, `State.gulchMiles`). With AUTO on a finished run collects itself and the train sets off again.

## Christmas (1 to 26 December, `Core/Railroad.Yule.cs`)
By the phone's own date. From the second run on (past the first lesson):
- **The Twelve Days of the Line.** The first run to set off each day carries a present on the engine; it is delivered at
  mile 5 (not in trials or practice). The present belongs to the departure (`RunState.presentDay`): a run that rolls past
  midnight delivers one, not two, and counts for the day it set off. Twelve over the season: steel, gems and seals, and
  the twelfth is the Holly & Ivy livery. Presents can be opened until the 31st, and not after.
- **Snowbound Pass:** a winter branch at junctions (double steel, more raiders, the drifts slow them), once a leg, never
  the boss's ground.
- **Christmas trials:** weeks whose Thursday falls in December up to the 28th run The Christmas Mail or Silent Night.
- **The look:** snow on every line (the High Pass already has it), snowfall, string lights on every wagon, Christmas
  music, the Christmas loading art with days left.
- **For sale, in season only:** the Candlelight Express livery ($2.99, kept for good, with 150 gems, lanterns on every
  wagon) and the Christmas Stocking ($0.99, once each Christmas: 120 gems and 3,000 steel or six depot hours). The Stocking
  counts for the Christmas it was ordered in (a receipt found in January is last season's), its record survives the
  season starting, and `Buyable` is checked again when a buy button is tapped.
- A card on every launch in the season (days left, the presents, what's on, the two things for sale), a Christmas tile
  at the depot, and Christmas first in the shop.

## Stands alone
Ironclad doesn't link to, advertise or share code, art or sound with any other game.
