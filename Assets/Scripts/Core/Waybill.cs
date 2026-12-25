using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    [Serializable] public sealed class Rung { public string id; public int level; }
    [Serializable] public sealed class Coat { public string car, paint; }

    /// <summary>A car of the train on a run. Index 0 is the engine.</summary>
    [Serializable]
    public sealed class CarState
    {
        public string type;
        public double plating, platingMax;  // the engine has none: blows on it go to the hull
        public int field;                   // levels bought with scrip on this run
        public int slot = -1;               // a practice: its place in the rematch's train when the practice began
        public double cooldown;
        public double downFor;              // seconds it has been out (Spare Plating brings it back)
        public bool down;                   // plating gone: it stops firing and raiders pass it by until a quarter is back
        public bool Out { get { return down; } }
        public double dealt;                // damage this car has done on the run (the end-of-run breakdown)
        public int outs;                    // times it has been knocked out on the run
    }

    [Serializable]
    public sealed class EnemyState
    {
        public int id;
        public string kind;
        public double x, z, hp, hpMax, damage, cooldown, stun;
        public double facing;               // radians, for the picture
        public bool striking;               // close enough to hit the train: the guns deal with these first
        public bool escort;                 // rides with the Baron's convoy
        public int elite;                   // Elite (0: an ordinary raider)
        public double windup;               // the Long Gun is aiming (seconds left)
        public int aimCar;                  // at this car
        public double burn;                 // the Furnace Car set it alight (seconds left)
        public int lane;                    // a boss working its way along the train: the car it is at, plus one (0: not there yet)
        public int sweep;                   // which way it moves next: -1 up to the engine, +1 back down the train
        public double dwell;                // seconds it has struck at that car
    }

    [Serializable]
    public sealed class Shell { public int car; public double x, z, t, damage, splash; public bool crit; }

    [Serializable]
    public sealed class Pick { public string card; public int rarity; }

    /// <summary>A count kept by name (damage by raider kind, kills by wagon).</summary>
    [Serializable]
    public sealed class Tally { public string id; public double v; }

    /// <summary>A train order the player saved, to couple up again in one tap.</summary>
    [Serializable]
    public sealed class Formation { public List<string> cars = new List<string>(); }

    public enum Stage { Rolling, Station, Over }

    /// <summary>How a run went, in the numbers two tries are compared by.</summary>
    [Serializable]
    public sealed class RunMarks
    {
        public int mile;                    // the mile it ended on
        public double hullAtBoss = -1;      // hull share when the first boss rode in (-1: never met one)
        public double hullLeft;             // hull share at the end
        public double bossLeft = -1;        // the boss's share of health left at the end (-1: no boss on the field; 0: beaten)
        public int standing, wagons;        // wagons still in the fight at the end, of how many
    }

    /// <summary>The train the moment it rolled into a boss's mile: what a rematch of that mile starts from.</summary>
    [Serializable]
    public sealed class BossEntry
    {
        public bool kept;                                   // false: from before 1.0.3, the practice starts fresh as it used to
        public double hull = 1, pressure, steamLeft, surge;
        public List<double> plating = new List<double>();   // each car's plating share, the engine's first (0)
        public List<double> cooldown = new List<double>();
        public List<bool> down = new List<bool>();
        public List<double> downFor = new List<double>();
        public long seed = -1;                              // the run's luck at that moment
        public long homeSeed = -1;                          // the campaign's luck, given back when the practice is over
        public void Tidy()
        {
            if (plating == null) plating = new List<double>(); if (cooldown == null) cooldown = new List<double>();
            if (down == null) down = new List<bool>(); if (downFor == null) downFor = new List<double>();
        }
    }

    /// <summary>
    /// A boss mile that was lost, to fight again for practice: the train as it rolled into that mile (its wagons in
    /// order, their field levels, the cards and the scrip), its hull, plating, reloads, boiler and luck, and the ground
    /// the boss was met on. Empty (mile 0) when there is none. Pays nothing.
    /// </summary>
    [Serializable]
    public sealed class Rematch
    {
        public int mile, route;
        public string contract = "";                        // the contract the lost run was under
        public string ground = ""; public int groundMiles;
        public List<string> train = new List<string>();
        public List<int> field = new List<int>();          // the engine's first, then each wagon's
        public List<Pick> cards = new List<Pick>();
        public double scrip, hull = 1;
        public RunMarks lost = new RunMarks();              // how the real run went
        public RunMarks last = new RunMarks();              // the last practice (mile 0: none yet)
        public int tries;
        public int swapA = -1, swapB = -1; public string swapWhy = "";      // the change the debrief suggested
        public BossEntry entry = new BossEntry();           // the train as it rolled into the lost boss mile (from 1.0.3)
        public List<string> home = new List<string>();      // the campaign train, given back when the practice is over
                                                            // (practice changes stay in the practice unless the player keeps them)
    }

    /// <summary>This December's presents: the year they are for, how many delivered and opened, the day of the last
    /// delivery, and the year a Christmas Stocking was bought.</summary>
    [Serializable] public sealed class Yule { public int year; public int delivered, opened; public long day = -1; public int stocking; }

    /// <summary>A change to the train tried on the next run, and how the run before it went (on = false: none).</summary>
    [Serializable]
    public sealed class Experiment
    {
        public bool on;
        public string what = "";
        public RunMarks before = new RunMarks();
        public int from = 1;                                // the mile the run before set off from: the retry does too
    }

    /// <summary>A run in progress. It is part of the save, so closing the game mid-run loses nothing.</summary>
    [Serializable]
    public sealed class RunState
    {
        public int route;
        public int mile = 1;                // the mile being rolled
        public int startMile = 1;           // the mile it set off from (above 1: an express start)
        public double mileTime;             // seconds into it
        public int phase;                   // Phase
        public double hull, hullMax;
        public double scrip, steel;         // steel earned so far (paid out when the run ends)
        public long kills;
        public List<CarState> cars = new List<CarState>();
        public List<EnemyState> enemies = new List<EnemyState>();
        public List<Shell> shells = new List<Shell>();
        public List<string> queue = new List<string>();     // this mile's raiders still to arrive
        public double spawnIn, spawnGap;
        public bool bossOut;                // this mile's boss has ridden in
        public int nextId = 1;
        public int mark;                    // the raider the player pointed out (0: none)
        public int spotted;                 // the raider the Sharpshooter hit last (the Spotter card)
        public double whistleIn;
        public List<Pick> cards = new List<Pick>();         // taken
        public List<Pick> offer = new List<Pick>();         // on the table at a station
        public bool revived;
        public bool doubled;                // the run's steel was doubled after it ended
        public int seals;                   // seals won on this run (already in the save's count)
        public double time;                 // seconds rolled
        public int startBest;               // the best mile on this line when the run set off (the BEST post stands there)
        public bool rerolled;               // this station's free deal of other cards has been used
        public long trialWeek = -1;         // a weekly trial: the week it set off in (its rules hold to the end, even past Monday)
        public long homeSeed = -1;          // a weekly trial: the campaign's luck, put back when the trial is over (-1: none kept)
        public int cleared;                 // the last mile finished (a station's mile counts once it is reached)
        public bool bossDown;               // this mile's boss has been beaten (a revive doesn't bring it back)
        public long presentDay = -1;        // Christmas: the day whose present this run set off with (-1: none aboard)
        public uint startSeed;              // the luck its first mile was dealt with (0: an old save): a retry meets the same raiders
        public List<Pick> startCards = new List<Pick>();    // the cards it set off holding (an express start's)
        public double startScrip = -1;      // the scrip it set off with (-1: an old save)
        public bool retired;                // the player ended it (no "so close" on the last card)
        public int left;                    // raiders still riding or still to come when the hull went
        public double bossLeft = -1;        // the Baron's carriage's share of health left then (-1: not on the field)
        // For the breakdown at the end: who hurt the train, and the first wagon knocked out.
        public List<Tally> hurtBy = new List<Tally>();
        public double hurtClose;            // of the damage taken, what came from raiders striking from close in
        public int firstOut = -1; public string firstOutType = ""; public int firstOutMile;
        public bool legOut;                 // a wagon was knocked out since the last station
        public string bossKind = "";        // the boss of the station leg being rolled
        public string choice = ""; public double choiceIn;      // old saves only: the line's offers became junctions
        // The branch of the line being rolled (Content.Branches) and the miles of it left.
        public string boostKind = ""; public int boostMiles;
        // A junction ahead: the branches it offers (the main line first) and where the switch is thrown.
        public List<string> junction = new List<string>(); public int switchTo;
        public bool wired;                  // the telegraph: the next junction offers one branch more
        public List<string> leg = new List<string>();       // the branches taken since the last station
        // What the line paid over the main line, by branch (for the end of the run), and the branches ridden, in order.
        public List<Tally> branchSteel = new List<Tally>(), branchScrip = new List<Tally>(), rode = new List<Tally>();
        public int junctionsPassed;         // junctions reached this run, the main line included
        // The firebox (Sim.Boiler).
        public double pressure = Roster.BoilerStart;
        public double sweet = 0.62;         // where the needle should be when the coal goes in
        public double needleAt;             // the needle's clock, real seconds
        public double shovelIn;             // until the fireman can swing again
        public int streak;                  // perfect shovels in a row
        public double steamLeft;            // seconds of a full head of steam
        public int shovels, perfects;
        public int chain;                   // perfect shovels in a row, full heads of steam and all (the fireman's board)
        public bool trial;                  // the week's trial: its own train, no steel, no workshop      // what a choice taken does to the next miles
        public double surge;                // seconds of Steam Recharge's faster fire left
        public bool practice;               // a rematch of a lost boss mile: nothing paid, nothing counted
        public double departHull = -1;      // hull share as the train left the last station (-1: it set off from the depot)
        public double hullAtBoss = -1;      // hull share when the run's first boss rode in
        public List<int> bossField = new List<int>(); public double bossScrip = -1;     // field levels and scrip on rolling into this boss's mile
        public BossEntry bossEntry = new BossEntry();                                    // and hull, plating, steam, reloads and luck
        public string bossGround = ""; public int bossGroundMiles;                        // and the ground it is fought on
        public int hot;                     // raiders turned back since the train last took a real blow (the hot run)
        public double hotHull = 1;          // hull share when that count began
        public int hotBest;                 // the longest of them this run
        public double draftLeft;            // real seconds of forced draught left
        public double choked;               // real seconds the firebox stays choked (a saboteur got to it)
        public string contract = "";        // the contract the run set off under ("": none)
        public long dispatchDay = -1;       // Today's Dispatch: the day it set off on (-1: not one)
        public double freightLeft;          // the freight siding: real seconds left to raise full steam and haul the freight out
    }

    /// <summary>The save: plain fields and lists so JsonUtility can write it. Every class it holds is [Serializable].</summary>
    [Serializable]
    public sealed class Waybill
    {
        public int version = 1;
        public uint seed = 0x1C0AD7E5;
        public double writtenAt;              // real time of the last save, seconds
        public double played;               // seconds in the game
        public string driverName = "";
        public int gems;
        public double steel, lifetime;      // in hand, and ever earned
        public int route;                   // the line chosen for the next run
        public int speed;                   // index into Content.Speeds
        public bool auto;                   // set off again by itself when a run ends
        public bool express;                // set off from part-way down the line (Sim.ExpressMile)
        public List<string> train = new List<string>();      // the wagons coupled on, front to back (the engine isn't listed)
        public List<Rung> cars = new List<Rung>();         // wagons built, and their workshop levels
        public List<Rung> upgrades = new List<Rung>();
        public int seals;                    // from the Baron's carriages
        public List<Rung> perks = new List<Rung>();        // what seals have bought
        public List<int> best = new List<int>();             // best mile on each line
        public RunState run;                // null between runs
        public long runs, kills, miles, whistles, cardsTaken, bosses;
        public double depotAt;              // real time the depot was last emptied
        public long doubledOn = -1;
        public long prizeDay = -1; public int prizesToday;
        public int lessonStep;
        public int aimIndex;
        public List<string> honours = new List<string>();
        public List<string> noticed = new List<string>();
        public long startDay = -1;
        public long parcelDay = -1; public int parcelRun;
        public bool starterShown;         // the Fireman's Pack has been shown once
        // A new engine: the workshop starts again and every charter earned makes steel and damage stronger for good.
        public int charters, engines;
        public double lifetimeAtRenew;      // lifetime steel when this engine was built
        // Liveries for the engine (paint and model only).
        public string skin = "";
        public List<string> skins = new List<string>();
        public long orderDay = -1; public int ordersPaid; public List<double> orderBase = new List<double>();
        public List<string> orderIds = new List<string>();     // the day's three tasks
        // Counts some of the day's tasks are made of.
        public long crits, fieldBuys, stationsClean, stationsLight, choicesTaken;
        public long perfects, steams, junctions;         // perfect shovels, full heads of steam, switches thrown off the main line
        public long bestChain, gulchMiles, arenas;      // most perfect shovels in a row, miles rolled through the gulch, bosses beaten on their own ground
        public List<Tally> carKills = new List<Tally>();       // raiders turned back by each kind of wagon
        public List<Tally> hauls = new List<Tally>();          // miles cleared with each kind of wagon still rolling
        public List<Tally> falls = new List<Tally>();          // times each boss was brought down
        public List<Tally> marks = new List<Tally>();          // mastery marks collected, by "car:id" / "foe:id"
        public List<Tally> wanted = new List<Tally>();         // the Wanted board: raiders turned back by poster
        public List<Tally> posters = new List<Tally>();        // tiers claimed on each poster
        public int testGroup = -1;             // 0..99, fixed per save: which way a test of the shop's timing goes
        public double lastRunSteel;         // what the last run paid (for the Rolling Mill's preview)
        public long advertsSeen;
        public List<Formation> formations = new List<Formation>();
        public List<string> celebrated = new List<string>();   // unlocks already shown on the UNLOCKED card
        public bool celebrateInit;
        // Titles and long goals, the weekly trial, the expedition track.
        public List<string> titles = new List<string>(); public string title = "";
        public List<string> mastered = new List<string>();
        public long trialWeek = -1; public int trialBest, trialBestEver, trialRuns;
        public long expSeason = -1; public double expPoints; public List<int> expClaimed = new List<int>();

        // The shop.
        public List<string> holdings = new List<string>();
        public List<string> serialsSeen = new List<string>();
        public List<OpenTicket> openTickets = new List<OpenTicket>();
        public List<string> heldUnpaid = new List<string>();  // one-time packs owned through a restore, their contents never delivered here
        public int ticketSeq;                               // the last purchase attempt's number

        // Trying again: a lost boss mile to practise, and a change being tried on the next run.
        public Rematch rematch = new Rematch();
        public Experiment experiment = new Experiment();
        public Yule yule = new Yule();

        // Contracts, Today's Dispatch, the Conductor's Path, the album and the wagons' own paint.
        public string contract = "";                          // taken for the next run ("": none)
        public long dispatchDay = -1; public int dispatchBest, dispatchBestEver; public long dispatchPaid = -1;
        public List<string> path = new List<string>();        // steps of the Conductor's Path already paid
        public List<string> seen = new List<string>();        // the album: "card:id", "foe:id", "branch:id"
        public bool albumSeeded;
        public List<string> paints = new List<string>();      // wagon paints owned
        public List<Coat> coats = new List<Coat>();           // which kind of wagon wears which

        public static Waybill New()
        {
            var s = new Waybill();
            s.Tidy();
            return s;
        }

        /// <summary>Makes a new, an older or a damaged save playable.</summary>
        public void Tidy()
        {
            if (yule == null) yule = new Yule();
            if (contract == null) contract = "";
            if (path == null) path = new List<string>();
            if (seen == null) seen = new List<string>();
            if (paints == null) paints = new List<string>();
            if (coats == null) coats = new List<Coat>();
            coats.RemoveAll(c => c == null || c.car == null || Roster.Paint(c.paint) == null);
            if (Roster.Contract(contract) == null) contract = "";
            if (run != null && Roster.Contract(run.contract) == null) run.contract = "";
            if (rematch != null && Roster.Contract(rematch.contract) == null) rematch.contract = "";
            if (holdings != null && skins != null && holdings.Contains("ironclad.yule.livery") && !skins.Contains("candle")) skins.Add("candle");
            if (train == null) train = new List<string>();
            if (cars == null) cars = new List<Rung>();
            if (upgrades == null) upgrades = new List<Rung>();
            if (perks == null) perks = new List<Rung>();
            perks.RemoveAll(u => u == null || Roster.Perk(u.id) == null);
            if (best == null) best = new List<int>();
            if (holdings == null) holdings = new List<string>();
            if (serialsSeen == null) serialsSeen = new List<string>();
            if (openTickets == null) openTickets = new List<OpenTicket>();
            openTickets.RemoveAll(t => t == null);
            if (heldUnpaid == null) heldUnpaid = new List<string>();
            foreach (var t in openTickets) if (t.id <= 0) t.id = ++ticketSeq;      // pending before attempts were numbered
            if (rematch == null || rematch.train == null || rematch.field == null || rematch.cards == null) rematch = new Rematch();
            if (rematch.lost == null) rematch.lost = new RunMarks();
            if (rematch.home == null) rematch.home = new List<string>();
            if (rematch.last == null) rematch.last = new RunMarks();
            if (rematch.entry == null) rematch.entry = new BossEntry(); rematch.entry.Tidy();
            if (experiment == null || experiment.before == null) experiment = new Experiment();
            if (honours == null) honours = new List<string>();
            if (noticed == null) noticed = new List<string>();
            if (orderBase == null) orderBase = new List<double>();
            if (skins == null) skins = new List<string>();
            if (orderIds == null) orderIds = new List<string>();
            if (carKills == null) carKills = new List<Tally>();
            if (hauls == null) hauls = new List<Tally>();
            if (falls == null) falls = new List<Tally>();
            if (marks == null) marks = new List<Tally>();
            if (wanted == null) wanted = new List<Tally>();
            if (posters == null) posters = new List<Tally>();
            if (formations == null) formations = new List<Formation>();
            while (formations.Count < 3) formations.Add(new Formation());
            foreach (var f in formations) if (f.cars == null) f.cars = new List<string>();
            if (celebrated == null) celebrated = new List<string>();
            if (titles == null) titles = new List<string>();
            if (title == null || (title.Length > 0 && !titles.Contains(title))) title = "";
            if (mastered == null) mastered = new List<string>();
            if (expClaimed == null) expClaimed = new List<int>();
            if (testGroup < 0 || testGroup > 99) testGroup = (int)((uint)Guid.NewGuid().GetHashCode() % 100);
            if (skin == null || (skin.Length > 0 && Roster.Skin(skin) == null)) skin = "";
            if (lifetimeAtRenew > lifetime) lifetimeAtRenew = lifetime;
            if (driverName == null) driverName = "";
            if (seed == 0) seed = 0x1C0AD7E5;
            cars.RemoveAll(c => c == null || Roster.Car(c.id) == null);
            upgrades.RemoveAll(u => u == null || Roster.Upgrade(u.id) == null);
            if (!cars.Exists(c => c.id == "engine")) cars.Add(new Rung { id = "engine", level = 1 });
            if (!cars.Exists(c => c.id == "gatling")) cars.Add(new Rung { id = "gatling", level = 1 });
            foreach (var c in cars) c.level = Math.Max(1, c.level);
            train.RemoveAll(id => id == "engine" || !cars.Exists(c => c.id == id));
            if (train.Count == 0) train.Add("gatling");
            while (best.Count < Roster.Routes.Count) best.Add(0);
            route = Math.Max(0, Math.Min(route, Roster.Routes.Count - 1));
            speed = Math.Max(0, Math.Min(speed, Roster.Speeds.Length - 1));
            // JsonUtility writes a null run as an empty one: a run with no engine was never started.
            if (run != null && (run.cars == null || run.cars.Count == 0)) run = null;
            if (run != null)
            {
                // A run route can outlive the current campaign selection, but it must still be a valid content index.
                run.route = Math.Max(0, Math.Min(run.route, Roster.Routes.Count - 1));
                if (run.enemies == null) run.enemies = new List<EnemyState>();
                if (run.shells == null) run.shells = new List<Shell>();
                if (run.queue == null) run.queue = new List<string>();
                if (run.cards == null) run.cards = new List<Pick>();
                if (run.offer == null) run.offer = new List<Pick>();
                if (run.hurtBy == null) run.hurtBy = new List<Tally>();
                if (run.firstOutType == null) run.firstOutType = "";
                if (run.bossKind == null) run.bossKind = "";
                if (run.choice == null) run.choice = "";
                if (run.boostKind == null) run.boostKind = "";
                run.choice = "";        // an offer from before the junctions: let it go by
                if (run.junction == null) run.junction = new List<string>();
                if (run.leg == null) run.leg = new List<string>();
                if (run.branchSteel == null) run.branchSteel = new List<Tally>();
                if (run.bossField == null) run.bossField = new List<int>();
                if (run.bossEntry == null) run.bossEntry = new BossEntry(); run.bossEntry.Tidy();
                if (run.bossGround == null) run.bossGround = "";
                if (run.branchScrip == null) run.branchScrip = new List<Tally>();
                if (run.rode == null) run.rode = new List<Tally>();
                if (Roster.Branch(run.boostKind) == null) { run.boostKind = ""; run.boostMiles = 0; }
                run.junction.RemoveAll(b => Roster.Branch(b) == null);
                run.switchTo = Math.Max(0, Math.Min(run.switchTo, Math.Max(0, run.junction.Count - 1)));
                if (run.pressure <= 0) run.pressure = Roster.BoilerStart;
                if (run.sweet <= 0) run.sweet = 0.62;
                run.cars.RemoveAll(c => c == null || Roster.Car(c.type) == null);
                if (run.cars.Count == 0 || run.cars[0].type != "engine") run = null;
            }
        }
    }
}
