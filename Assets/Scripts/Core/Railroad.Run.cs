using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>
    /// A run: the train rolls a mile at a time while raiders ride in from both sides and along the track. Wagons fire by
    /// themselves; raiders strike the nearest car that still has plating, and the engine's hull when they reach it. Every
    /// tenth mile a boss rides, and when it is down the train stands at a station: a card for the rest of the run, the
    /// plating made good, and the wagons can be recoupled. The run ends when the hull is gone.
    /// </summary>
    public sealed partial class Railroad
    {
        public const int StationGems = 5;

        public RouteDef Route { get { return Roster.Routes[State.run != null ? State.run.route : State.route]; } }

        /// <summary>Where a car's middle is along the track. The engine is at 0, wagons trail behind it.</summary>
        public static double CarX(int index) { return -index * Roster.CarLength; }

        CarState NewCar(string type)
        {
            var c = new CarState { type = type };
            c.field = PerkLevel("quarter");      // the Quartermaster's head start, for wagons coupled on at a station too
            if (type != "engine") { c.platingMax = PlateOf(c); c.plating = c.platingMax; }
            return c;
        }

        /// <summary>Sets off on the chosen line. False if a run is already under way.</summary>
        public bool StartRun() { return StartRun(0); }

        /// <summary>Sets off from a given mile: 0 the usual (an express start when it is on), 1 the first mile, above 1
        /// an express start from there (a retry sets off where the run it is compared with did).</summary>
        /// <paramref name="like"/>: a run to set off just as (Swap &amp; Retry): the same cards in hand and the same raiders
        /// on the first mile, so only the formation differs.
        bool StartRun(int from, RunState like = null)
        {
            if (State.run != null) return false;
            if (!RouteOpen(State.route)) State.route = 0;
            var r = new RunState { route = State.route, startBest = State.best[State.route], contract = ContractsOpen ? State.contract : "" };
            State.run = r;
            r.cars.Add(NewCar("engine"));
            foreach (var id in State.train) if (r.cars.Count - 1 < Slots) r.cars.Add(NewCar(id));
            r.hullMax = HullMax; r.hull = r.hullMax;
            r.scrip = StartScrip;
            r.whistleIn = 0;
            bool same = like != null && like.startSeed != 0;
            if (from == 0) from = State.express ? ExpressMile : 1;
            if (from > 1) Express(from, same ? like.startCards : null);
            r.startMile = r.mile;
            r.cleared = r.mile - 1;      // an express start counts the miles it skipped
            foreach (var c in r.cards) r.startCards.Add(new Pick { card = c.card, rarity = c.rarity });
            if (same && like.startScrip >= 0) r.scrip = like.startScrip;     // the skipped miles' pay as the run before got it
            r.startScrip = r.scrip;
            if (same) State.seed = like.startSeed;
            r.startSeed = State.seed;
            if (PresentDue) r.presentDay = Today;      // Christmas: the first departure of the day carries the present
            FillQueue();
            Stir();
            return true;
        }

        /// <summary>
        /// Where an express run sets off on the chosen line: the mile after the last station in the first two fifths of
        /// the best run there (1: not far enough yet). The miles before it pay no steel; the train arrives with about
        /// the scrip they would have paid and the rarest card from each station passed.
        /// </summary>
        public int ExpressMile
        {
            get
            {
                int best = State.best[State.run != null ? State.run.route : State.route];
                int stations = (int)(best * 0.4) / Roster.StationEvery;
                return stations <= 0 ? 1 : stations * Roster.StationEvery + 1;
            }
        }

        /// <summary><paramref name="hand"/>: the cards to arrive holding instead of drawing them (a retry's).</summary>
        void Express(int from, List<Pick> hand = null)
        {
            var r = State.run;
            if (hand != null) foreach (var c in hand) r.cards.Add(new Pick { card = c.card, rarity = c.rarity });
            for (int m = 1; m < from; m++)
            {
                r.scrip += (5 + 1.5 * m) * Math.Pow(Roster.BountyPerMile, m - 1) * ScripMult * 0.6;
                if (hand != null || m % Roster.StationEvery != 0) continue;
                DealCards();
                int best = 0;
                for (int i = 1; i < r.offer.Count; i++) if (r.offer[i].rarity > r.offer[best].rarity) best = i;
                r.cards.Add(r.offer[best]);
                r.offer.Clear();
            }
            r.mile = from;
            r.hullMax = HullMax; r.hull = r.hullMax;
            foreach (var c in r.cars) if (c.platingMax > 0) { c.platingMax = PlateOf(c); c.plating = c.platingMax; }
        }

        /// <summary>The run counts toward the lifetime totals (a practice doesn't: its whistles, shovels and crits are the
        /// lesson's, not the campaign's).</summary>
        bool Counted { get { return State.run != null && !State.run.practice; } }

        double MileHp(int mile) { return Math.Pow(Roster.HpPerMile, mile - 1) * Route.Hp; }
        double MileDamage(int mile) { return Math.Pow(Roster.DamagePerMile, mile - 1) * Route.Damage; }
        /// <summary>Steel for finishing this mile on this line, before the player's own multipliers.</summary>
        public static double MileSteel(RouteDef route, int mile) { return Roster.SteelPerMileBase * Math.Pow(Roster.SteelPerMile, mile - 1) * route.Steel; }
        public bool BossMile { get { return State.run != null && State.run.mile % Roster.StationEvery == 0; } }

        void FillQueue()
        {
            var r = State.run;
            r.queue.Clear();
            double budget = (5 + 1.5 * r.mile + Math.Max(0, Roster.EarlyRiders - r.mile)) * BranchThreat;      // the first miles are busy, not empty
            if (r.mile % Roster.StationEvery == 0) budget *= 0.5;      // the Baron's carriage rides with a smaller escort
            if (r.mile % Roster.StationEvery == 0 && Arena != null && Arena.Duel) budget = 0;      // the dry lake: a duel
            var pool = Roster.Enemies.FindAll(e => !e.Boss && e.Mile <= r.mile);
            while (budget >= 1 && r.queue.Count < 60)
            {
                double total = 0;
                foreach (var e in pool) if (e.Threat <= budget) total += Weight(e);
                if (total <= 0) break;
                double pick = Roll() * total;
                foreach (var e in pool)
                {
                    if (e.Threat > budget) continue;
                    pick -= Weight(e);
                    if (pick > 0) continue;
                    r.queue.Add(e.Id); budget -= e.Threat;
                    break;
                }
            }
            r.spawnGap = Roster.SpawnSeconds / Math.Max(1, r.queue.Count);
            r.spawnIn = 1.5;
            r.bossOut = false; r.bossDown = false;
        }

        static double Weight(EnemyDef e) { return e.Threat == 1 ? 3 : e.Threat >= 10 ? 0.5 : 1; }

        EnemyState Spawn(string kind, EnemyState beside = null)
        {
            var r = State.run;
            var d = Roster.Enemy(kind);
            double back = CarX(r.cars.Count - 1);
            var e = new EnemyState { id = r.nextId++, kind = kind };
            e.hpMax = e.hp = d.Hp * MileHp(r.mile) * (Signed != null ? Signed.Tough : 1);
            e.damage = d.Damage * MileDamage(r.mile) * BranchHit;
            // Some of the riders further down the line are elites. Picked from the raider's own number, not the dice,
            // so it changes nothing else about the run.
            if (!d.Boss && !r.practice && (beside == null || !Roster.Enemy(beside.kind).Boss))
            {
                double share = EliteChance(r.mile, Roster.Routes[r.route].Rule == "baron" || Signed != null && Signed.Rush);
                if (share > 0 && Hash01(e.id, r.mile) < share)
                {
                    e.elite = 1 + Math.Min(2, (int)(Hash01(e.id * 7 + 3, r.mile) * 3));
                    e.hpMax = e.hp = e.hp * Roster.EliteHp * (e.elite == (int)Elite.Wanted ? Roster.WantedHp : 1);
                }
            }
            bool cutting = Walled;       // rock walls: everybody comes along the track
            e.cooldown = d.Interval * 0.5;
            if (beside != null && !d.Rail && !cutting)
            {
                e.x = beside.x + (Roll() - 0.5) * 5;
                e.z = beside.z + (Roll() + 0.6) * Math.Sign(beside.z) * 1.6;
            }
            else if (d.Rail || cutting)
            {
                bool ahead = d.Boss || Roll() < 0.5;      // a boss from ahead: the engine's own gun always reaches it there
                e.x = ahead ? Roster.SpawnRing : back - Roster.SpawnRing;
                e.z = (Roll() - 0.5) * 1.2;
            }
            else
            {
                double side = Roll() < 0.5 ? -1 : 1;
                bool ford = On("ford");
                if (On("trestle") || ford && d.Boss) side = 1;     // the near side is a long drop; at the ford the boss holds the far bank
                e.x = back / 2 + (Roll() - 0.5) * (-back + 34);
                if (On("freight")) e.x = back + (Roll() - 0.35) * 14;     // closing in on the freight at the back
                e.z = side * Roster.SpawnRing * (LineRule("pines") && !d.Boss ? Roster.PinesRing : 1) * (0.75 + 0.25 * Roll());
                if (ford && side < 0) e.z = -Roster.SpawnRing * (0.28 + 0.08 * Roll());      // wading up out of the river, right beside the train
            }
            r.enemies.Add(e);
            Arrived?.Invoke(e);
            return e;
        }

        /// <summary>How far a point is from a car's body (a 5 m stretch of the track).</summary>
        static double Reach(double x, double z, int car)
        {
            double cx = CarX(car);
            double dx = Math.Max(0, Math.Abs(x - cx) - 2.5);
            return Math.Sqrt(dx * dx + z * z);
        }

        const double Body = 1.2;        // a car's half width: melee reach is measured from its side

        // A boss doesn't park beside one car. Once it has struck the car it came to for a while it moves up the train to
        // the engine, then back down, so every gun gets its turn at it. Before, it stopped by the car nearest where it rode
        // in, usually the last, where only the last gun or two could reach it: a train with its guns at the front could
        // never bring it down, and the mile waits for the boss. Its escort rides with it. Between rock walls everybody
        // keeps to the track, so there it comes from ahead, where the engine's own gun always is, and stays put.

        /// <summary>The share of riders that are elites at this mile (on the Baron's own line, from the first mile and twice as many).</summary>
        public static double EliteChance(int mile, bool baronsLine)
        {
            int from = baronsLine ? 1 : Roster.EliteFrom;
            if (mile < from) return 0;
            double share = Math.Min(Roster.EliteMost, Roster.EliteShare + Roster.EliteGrowth * (mile - from));
            return baronsLine ? share * 2 : share;
        }

        static double Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u ^ (uint)b * 40503u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        /// <summary>Whether the run is on a line with this rule.</summary>
        bool LineRule(string id) { var r = State.run; return r != null && Roster.Routes[r.route].Rule == id; }

        /// <summary>A dust storm is blowing on the Badlands: every gun reaches less.</summary>
        public bool DustUp { get { var r = State.run; return r != null && LineRule("dust") && r.time % Roster.DustEvery >= Roster.DustEvery - Roster.DustLasts; } }

        /// <summary>A charge from every side on the Salt Flats.</summary>
        public bool SurgeOn { get { var r = State.run; return r != null && LineRule("surge") && r.time % Roster.SurgeEvery < Roster.SurgeLasts; } }

        double SurgePace { get { return !LineRule("surge") ? 1 : SurgeOn ? Roster.SurgeFast : Roster.SurgeQuiet; } }

        /// <summary>Up to this mile on the first line, a boss not yet got past rides with a lighter escort.</summary>
        public const int GreenBossMiles = 40;

        /// <summary>The car a boss (or its escort) is working on, or -1 to go for the nearest like any raider.</summary>
        int Lane(EnemyState e, EnemyDef d)
        {
            var r = State.run;
            if (Walled) return -1;
            var boss = d.Boss ? e : e.escort ? r.enemies.Find(o => o.hp > 0 && Roster.Enemy(o.kind).Boss) : null;
            if (boss == null || boss.lane <= 0) return -1;
            int at = Math.Min(boss.lane - 1, r.cars.Count - 1);
            return r.cars[at].Out ? -1 : at;
        }

        /// <summary>A boss striking at <paramref name="car"/>: after a while it moves on to the next car along.</summary>
        void Dwell(EnemyState e, int car, double dt)
        {
            var r = State.run;
            if (Walled || r.cars.Count < 2) return;
            if (e.lane <= 0) { e.lane = car + 1; e.sweep = -1; e.dwell = 0; }
            e.dwell += dt;
            if (e.dwell < Roster.BossDwell) return;
            e.dwell = 0;
            int at = e.lane - 1;
            for (int tries = 0; tries < 2 * r.cars.Count; tries++)
            {
                int next = at + e.sweep;
                if (next < 0 || next >= r.cars.Count) { e.sweep = -e.sweep; continue; }
                at = next;
                if (!r.cars[at].Out) break;
            }
            e.lane = at + 1;
        }

        void StepRun(double dt)
        {
            var r = State.run;
            r.time += dt; r.mileTime += dt;
            if (r.whistleIn > 0 && r.choked <= 0) r.whistleIn -= dt * (1 + 0.5 * SteamUp);      // a choked firebox builds no steam for it      // a hot boiler builds the whistle's steam sooner

            // Raiders ride in.
            if (r.queue.Count > 0 && r.enemies.Count < Roster.MaxRaiders)
            {
                r.spawnIn -= dt * SurgePace;
                if (r.spawnIn <= 0)
                {
                    // Outriders come in small packs, side by side: one alone never gets near the train.
                    EnemyState lead = null; int pack = 0;
                    do
                    {
                        lead = Spawn(r.queue[0], lead); r.queue.RemoveAt(0); pack++;
                    }
                    while (lead.kind == "outrider" && pack < Roster.Pack && r.queue.Count > 0 && r.queue[0] == "outrider" && r.enemies.Count < Roster.MaxRaiders);
                    r.spawnIn += r.spawnGap * pack;
                }
            }
            if (BossMile && !r.bossOut && r.mileTime >= 2)
            {
                r.bossOut = true;
                r.bossKind = BossKind(r.mile, r.route);
                if (r.hullAtBoss < 0) r.hullAtBoss = r.hullMax > 0 ? r.hull / r.hullMax : 0;
                var b = Spawn(r.bossKind);
                double grow = 1 + 0.6 * (r.mile / Roster.StationEvery - 1);
                var ground = Arena;
                b.hpMax = b.hp = b.hp * grow * (ground != null ? ground.BossHp : 1);
                // The first line's early bosses, until the player gets past them, ride with one escort fewer and a
                // lighter one: the Convoy at mile 20 held a new train up for half an hour of the same run.
                bool green = !r.trial && r.route == 0 && r.mile <= GreenBossMiles && r.mile >= r.startBest;
                int escorts = ground != null && ground.Duel ? 0 : Roster.Enemy(r.bossKind).Escorts;
                if (green && escorts > 1) escorts--;
                if (green) { b.hpMax = b.hp = b.hp * 0.75; b.damage *= 0.6; }
                for (int k = 0; k < escorts; k++)
                {
                    var g = Spawn("warwagon", b);
                    g.escort = true; g.hpMax = g.hp = g.hp * (green ? 0.5 : 0.7);
                    if (green) g.damage *= 0.6;
                }
            }
            if (r.surge > 0) r.surge -= dt;

            // Raiders close in and strike.
            double slow = (1 - Math.Min(0.6, CardSum("slow"))) * (On("snowbound") ? 0.75 : 1) * (DustUp ? Roster.DustSlow : 1);      // the drifts slow them, and so does the dust
            for (int i = 0; i < r.enemies.Count; i++)
            {
                var e = r.enemies[i];
                if (e.hp <= 0) continue;
                if (e.burn > 0) e.burn -= dt;
                if (e.stun > 0) { e.stun -= dt; continue; }
                var d = Roster.Enemy(e.kind);
                if (d.Heal > 0)
                    foreach (var o in r.enemies)
                        if (o.hp > 0 && o.hp < o.hpMax && Sq(o.x - e.x, o.z - e.z) <= 12 * 12)
                            o.hp = Math.Min(o.hpMax, o.hp + o.hpMax * d.Heal * (o == e ? (On("drylake") ? 1.5 : 0.5) : 1) * dt);      // alone on the dry lake it has only itself to mend
                if (e.windup > 0)
                {
                    e.windup -= dt;
                    if (e.windup <= 0) { LongShot(e); if (r.phase != (int)Stage.Rolling) return; }
                    continue;
                }
                int target = 0; double best = double.MaxValue;
                int last = r.cars.Count - 1; bool decoy = last > 0 && CardSum("decoy") > 0;
                for (int c = 0; c < r.cars.Count; c++)
                {
                    if (r.cars[c].Out) continue;
                    double dist = Reach(e.x, e.z, c) - (decoy && c == last ? 6 : 0);
                    if (dist < best) { best = dist; target = c; }
                }
                if (decoy && target == last) best += 6;
                if (d.Choke > 0) { target = 0; best = Reach(e.x, e.z, 0); }      // a saboteur passes the wagons by: it wants the firebox
                // A boss on the move (and its escort) rides alongside the car it is working on, on its own side of
                // the track, just inside its reach; the escort a little to either side of it, not on top of it.
                int lane = Lane(e, d); double hx = 0, hz = 0;
                if (lane >= 0)
                {
                    target = lane;
                    hx = CarX(lane) + (e.escort ? (e.id % 3 - 1) * 3.5 : 0);
                    hz = (e.z < 0 ? -1 : 1) * Math.Max(Body + 1, d.Range + Body - 1.5);
                    e.striking = Math.Sqrt(Sq(hx - e.x, hz - e.z)) <= 1.2;
                }
                else e.striking = best <= d.Range + Body;
                if (e.striking && d.Boss) Dwell(e, target, dt);
                if (!e.striking)
                {
                    double tx = lane >= 0 ? hx : Math.Max(CarX(target) - 2.5, Math.Min(CarX(target) + 2.5, e.x));
                    double dx = tx - e.x, dz = (lane >= 0 ? hz : 0) - e.z, len = Math.Sqrt(dx * dx + dz * dz);
                    if (len > 1e-6)
                    {
                        double move = Math.Min(d.Speed * (Signed != null ? Signed.Pace : 1) * (e.elite == (int)Elite.Swift ? Roster.SwiftPace : 1) * slow * dt, len);
                        e.x += dx / len * move; e.z += dz / len * move;
                        e.facing = Math.Atan2(dx, dz);
                    }
                    continue;
                }
                e.cooldown -= dt;
                if (e.cooldown > 0) continue;
                e.cooldown = d.Interval;
                if (d.Windup > 0)
                {
                    // The Long Gun marks a car and fires when its aim is done (the whistle spoils it).
                    e.windup = d.Windup; e.aimCar = target;
                    Warning?.Invoke(CarX(target), 0, Roster.CarLength * (On("boxcanyon") ? 2.5 : 1.5), d.Windup);
                    continue;
                }
                Strike(target, e.damage, e);
                if (d.Choke > 0 && r.phase == (int)Stage.Rolling) { r.choked = d.Choke; Choked?.Invoke(); }
                if (d.Blast) { Burst?.Invoke(e.x, e.z, 4); e.hp = 0; }
                if (r.phase != (int)Stage.Rolling) return;
            }

            // The train fires.
            bool walls = Walled;
            double boiler = BoilerRate;
            for (int c = 0; c < r.cars.Count; c++)
            {
                var car = r.cars[c];
                var def = Roster.Car(car.type);
                if (car.Out || def.Support) continue;
                if (walls && def.MinRange > 0) { car.cooldown = Math.Max(car.cooldown, 0.5); continue; }      // a mortar can't lob out of a cutting
                if (car.cooldown > 0) { car.cooldown -= dt; if (car.cooldown > 0) continue; }
                if (Fire(c, car, def)) car.cooldown += def.Interval / (RateMult * boiler * Haste(c)) * (c == r.cars.Count - 1 && c > 0 && CardSum("decoy") > 0 ? 1.4 : 1);
                else car.cooldown = 0;
            }

            // Shells land.
            for (int i = r.shells.Count - 1; i >= 0; i--)
            {
                var s = r.shells[i];
                s.t -= dt;
                if (s.t > 0) continue;
                r.shells.RemoveAt(i);
                double wide = s.splash * (1 + CardSum("splash"));
                double split = CardSum("cluster");
                Burst?.Invoke(s.x, s.z, wide);
                _from = s.car;
                foreach (var e in r.enemies)
                    if (e.hp > 0 && Sq(e.x - s.x, e.z - s.z) <= wide * wide) Hurt(e, s.damage * (split > 0 ? 0.6 : 1), s.crit);
                if (split > 0)
                    for (int k = 0; k < 3; k++)
                    {
                        double a = k * Math.PI * 2 / 3 + Roll(), bx = s.x + Math.Cos(a) * wide * 0.9, bz = s.z + Math.Sin(a) * wide * 0.9, bw = wide * 0.5;
                        Burst?.Invoke(bx, bz, bw);
                        foreach (var e in r.enemies)
                            if (e.hp > 0 && Sq(e.x - bx, e.z - bz) <= bw * bw) Hurt(e, s.damage * split, s.crit);
                    }
                _from = -1;
            }

            // Mending.
            double fitters = CardSum("mend");
            for (int c = 1; c < r.cars.Count; c++)
            {
                var car = r.cars[c];
                if (fitters > 0) Mend(car, car.platingMax * fitters * dt);
                var def = Roster.Car(car.type);
                if (def.Mend <= 0 || car.Out) continue;
                CarState worst = null;
                for (int k = 1; k < r.cars.Count; k++)
                {
                    var o = r.cars[k];
                    if (o.plating < o.platingMax && (worst == null || o.plating / o.platingMax < worst.plating / worst.platingMax)) worst = o;
                }
                if (worst != null) Mend(worst, worst.platingMax * def.Mend * SupportMult(car) * dt);
                else r.hull = Math.Min(r.hullMax, r.hull + r.hullMax * def.Mend * 0.2 * SupportMult(car) * dt);
            }
            if (HullMend > 0) r.hull = Math.Min(r.hullMax, r.hull + r.hullMax * HullMend * dt);
            int spare = PerkLevel("spare");
            for (int c = 1; c < r.cars.Count; c++)
            {
                var car = r.cars[c];
                if (!car.down) { car.downFor = 0; continue; }
                car.downFor += dt;
                if (spare > 0 && car.downFor >= Roster.SpareSeconds - Roster.SpareLess * spare && !On("trestle")) { car.plating = Math.Max(car.plating, car.platingMax * 0.25); car.down = false; car.downFor = 0; Stir(); }
            }

            // The fallen are cleared away.
            r.enemies.RemoveAll(e => e.hp <= 0);

            // The mile is done once its time is up, its raiders have all ridden in and, on a boss's mile, the boss is down.
            if (r.mileTime >= MileLength && r.queue.Count == 0 && (!BossMile || r.bossOut && !r.enemies.Exists(e => Roster.Enemy(e.kind).Boss)))
                FinishMile();
        }

        static double Sq(double x, double z) { return x * x + z * z; }

        void Mend(CarState car, double amount)
        {
            car.plating = Math.Min(car.platingMax, car.plating + amount);
            if (car.down && car.plating >= car.platingMax * 0.25 && !On("trestle")) { car.down = false; Stir(); }      // a wagon out on the trestle stays out until it is crossed
        }

        /// <summary>How much faster this car fires for the supply wagons coupled next to it.</summary>
        double Haste(int car)
        {
            double h = 1;
            var r = State.run;
            for (int k = car - 1; k <= car + 1; k += 2)
            {
                if (k < 1 || k >= r.cars.Count || r.cars[k].Out) continue;
                h += Roster.Car(r.cars[k].type).Haste * SupportMult(r.cars[k]);
            }
            double relay = CardSum("relay");
            if (relay > 0)
                for (int k = car - 2; k <= car + 2; k += 4)
                {
                    if (k < 1 || k >= r.cars.Count || r.cars[k].Out) continue;
                    h += Roster.Car(r.cars[k].type).Haste * SupportMult(r.cars[k]) * relay;
                }
            return h;
        }

        /// <summary>The share of a blow this car takes, for the armoured wagons coupled next to it.</summary>
        double Shielded(int car)
        {
            double s = 1;
            var r = State.run;
            for (int k = car - 1; k <= car + 1; k += 2)
            {
                if (k < 1 || k >= r.cars.Count || r.cars[k].Out) continue;
                s *= 1 - Math.Min(0.6, Roster.Car(r.cars[k].type).Shield * SupportMult(r.cars[k]));
            }
            return s;
        }

        void Strike(int index, double damage, EnemyState by)
        {
            var r = State.run;
            var car = r.cars[index];
            damage *= Shielded(index);
            if (index == 0) r.hull -= damage;
            else
            {
                car.plating -= damage;
                if (car.plating <= 0 && !car.down)
                {
                    car.plating = 0; car.down = true; car.outs++; r.legOut = true; CoolOff();
                    if (r.firstOut < 0) { r.firstOut = index; r.firstOutType = car.type; r.firstOutMile = r.mile; }
                    Stir();
                }
                else if (car.plating <= 0) car.plating = 0;
            }
            if (by != null)
            {
                Add(r.hurtBy, by.kind, damage);
                if (Roster.Enemy(by.kind).Range < 3) r.hurtClose += damage;
            }
            if (index == 0 && r.hullMax > 0)
            {
                r.hotHull = Math.Max(r.hotHull, Math.Min(1, (r.hull + damage) / r.hullMax));      // mended since: measured from there
                if (r.hull / r.hullMax < r.hotHull - Roster.HotBlow) CoolOff();
            }
            Struck?.Invoke(index, damage);
            double vents = CardSum("vents");
            if (vents > 0 && by != null && Roster.Enemy(by.kind).Range < 3) { int was = _from; _from = -1; Hurt(by, damage * vents * MileHp(r.mile) / Math.Max(1e-9, MileDamage(r.mile)), false); _from = was; }
            if (r.hull <= 0) { r.hull = 0; EndRun(); }
        }

        bool Fire(int index, CarState car, CarDef def)
        {
            var r = State.run;
            double cx = CarX(index), range = def.Range * RangeMult * (DustUp ? Roster.DustReach : 1);
            bool crit = Roll() < CritChance + def.Crit;
            double damage = ShotDamage(car) * (crit ? CritDamage : 1);
            _from = index;

            if (def.Aim == Aim.Around)
            {
                bool any = false;
                foreach (var e in r.enemies)
                    if (e.hp > 0 && Reach(e.x, e.z, index) <= range) { e.burn = 2; Hurt(e, damage, crit); any = true; }
                if (any) { Fired?.Invoke(index, cx, 0, crit); if (crit && Counted) State.crits++; }
                return any;
            }

            EnemyState target = null; double score = 0;
            // A boss that its escort shields (the Convoy): the gunners know to clear the escort first, weakest first.
            // Before, only a player who had learned to tap the war wagons ever got the Convoy below full health.
            bool shielded = r.bossOut && r.enemies.Exists(o => o.hp > 0 && !o.escort && Roster.Enemy(o.kind).Shield > 0);
            foreach (var e in r.enemies)
            {
                if (e.hp <= 0) continue;
                double dist = Math.Sqrt(Sq(e.x - cx, e.z));
                if (dist > range || dist < def.MinRange) continue;
                if (e.id == r.mark) { target = e; break; }
                // Guns that fire at the nearest deal first with whoever is already hitting the train, weakest first (one
                // fewer striking soonest): a gun wagon standing off and shooting is not left alone for a closer rider.
                double s = def.Aim == Aim.Strongest ? e.hp : def.Aim == Aim.Farthest ? dist : e.striking ? 1e6 - e.hp : -dist;
                if (shielded && e.escort) s = 2e6 - e.hp;
                if (target == null || s > score) { target = e; score = s; }
            }
            if (target == null) return false;
            Fired?.Invoke(index, target.x, target.z, crit);
            if (crit && Counted) State.crits++;

            if (def.Flight > 0)
            {
                r.shells.Add(new Shell { car = index, x = target.x, z = target.z, t = def.Flight, damage = damage, splash = def.Splash, crit = crit });
                return true;
            }
            double arc = def.Chain > 0 ? CardSum("arc") : 0;
            if (arc > 0) damage *= 0.8;
            Hurt(target, damage, crit);
            if (def.Id == "rifle") r.spotted = target.id;
            double rico = def.Id == "gatling" ? CardSum("ricochet") : 0;
            if (rico > 0 && target.hp <= 0)
            {
                EnemyState next = null; double near = 36;
                foreach (var e in r.enemies) { if (e.hp <= 0) continue; double dd = Sq(e.x - target.x, e.z - target.z); if (dd < near) { near = dd; next = e; } }
                if (next != null) { Hurt(next, damage * rico, crit); Fired?.Invoke(index, next.x, next.z, crit); }
            }
            var from = target;
            _chained.Clear(); _chained.Add(target.id);
            double jump = 7 * (1 + arc);
            for (int j = 0; j < def.Chain; j++)
            {
                EnemyState next = null; double near = jump * jump;
                foreach (var e in r.enemies)
                {
                    if (e.hp <= 0 || _chained.Contains(e.id)) continue;
                    double dd = Sq(e.x - from.x, e.z - from.z);
                    if (dd < near) { near = dd; next = e; }
                }
                if (next == null) break;
                if (!(arc > 0 && next.burn > 0)) damage *= 0.7;
                Hurt(next, damage, crit);
                Fired?.Invoke(index, next.x, next.z, crit);
                _chained.Add(next.id); from = next;
            }
            return true;
        }
        readonly List<int> _chained = new List<int>();
        int _from = -1;     // the car whose shot is landing (-1: steam vents, or nobody)

        static void Add(List<Tally> list, string id, double v)
        {
            var t = list.Find(x => x.id == id);
            if (t == null) list.Add(t = new Tally { id = id });
            t.v += v;
        }

        void Hurt(EnemyState e, double damage, bool crit)
        {
            if (e.hp <= 0) return;
            var r = State.run;
            var def = Roster.Enemy(e.kind);
            if (def.Shield > 0 && r.enemies.Exists(o => o.escort && o.hp > 0)) damage *= 1 - def.Shield;
            if (def.Boss && Arena != null) damage *= Arena.BossHurt;      // pinned in the box canyon
            if (e.elite == (int)Elite.Armoured && !crit) damage *= Roster.ArmouredTakes;     // only a crit finds the gaps
            if (e.id == r.spotted && _from >= 0) { double spot = CardSum("spotter"); if (spot > 0) damage *= 1 + spot; }
            if (_from >= 0 && _from < r.cars.Count) r.cars[_from].dealt += Math.Min(damage, e.hp);
            e.hp -= damage;
            Hit?.Invoke(e, damage, crit);
            if (e.hp > 0) return;
            e.hp = 0;
            var d = Roster.Enemy(e.kind);
            double scrip = d.Bounty * Math.Pow(Roster.BountyPerMile, r.mile - 1) * ScripMult * BranchScrip * (e.elite > 0 ? Roster.EliteBounty : 1) * PosterScrip(e);
            r.scrip += scrip; r.kills++; if (!r.practice) State.kills++;
            r.hot++; if (r.hot > r.hotBest) r.hotBest = r.hot;
            if (!r.practice) Note("foe:" + e.kind);      // a rematch proves nothing for the album or the path
            PostKill(e);
            BranchPaid(r.branchScrip, scrip, BranchScrip);
            if (_from >= 0 && _from < r.cars.Count && !r.practice) Add(State.carKills, r.cars[_from].type, 1);
            if (d.Boss)
            {
                if (r.bossDown) { if (r.mark == e.id) r.mark = 0; Fell?.Invoke(e, scrip); return; }      // never paid twice on one mile
                r.bossDown = true;
                if (r.practice) { if (r.mark == e.id) r.mark = 0; Fell?.Invoke(e, scrip); return; }      // practice: the lesson only
                State.bosses++; AddExp(5); if (!r.trial) Add(State.falls, e.kind, 1);      // a loaned train earns no service marks
                int more = (Arena != null ? Arena.Seals : 0) + (e.kind == "baron" ? Roster.BaronSeals : 0);
                if (!r.trial) { State.seals += 1 + more; r.seals += 1 + more; double boss = Roster.BossSteel * MileSteel(Route, r.mile) / Roster.SteelPerMileBase * SteelMult * BranchSteel; r.steel += boss; BranchPaid(r.branchSteel, boss, BranchSteel); }
                if (Arena != null) State.arenas++;
            }
            if (r.mark == e.id) r.mark = 0;
            Fell?.Invoke(e, scrip);
        }

        void FinishMile()
        {
            var r = State.run;
            if (r.practice) { EndRun(); return; }      // a rematch is the one boss mile: through it, it is won
            r.cleared = Math.Max(r.cleared, r.mile);
            double steel = MileSteel(Route, r.mile) * SteelMult * BranchSteel;
            if (!r.trial) BranchPaid(r.branchSteel, steel, BranchSteel);      // before the branch's miles count down
            if (On("gulch") && !r.trial) State.gulchMiles++;
            if (r.boostMiles > 0 && --r.boostMiles == 0) { string left = r.boostKind; r.boostKind = ""; LeaveBranch(left); }
            if (r.trial) steel = 0;      // a trial pays nothing but its place on the week's list
            r.steel += steel;
            State.miles++; AddExp(1);
            if (!r.practice && !r.trial) { var hauled = new HashSet<string>(); foreach (var c in r.cars) if (!c.down && hauled.Add(c.type)) Add(State.hauls, c.type, 1); }
            int before = BestMile;
            if (!r.trial && r.mile > State.best[r.route])
            {
                State.best[r.route] = r.mile;
                // The first time a station on a line is reached, the town pays a few gems.
                if (r.mile % Roster.StationEvery == 0) { State.gems += StationGems; FirstStation?.Invoke(r.mile, StationGems); }
            }
            if (!r.trial && BestMile > before) foreach (var d in Roster.Cars) if (d.Mile > before && d.Mile <= BestMile && d.Id != "engine" && !Built(d.Id)) Plans?.Invoke(d);
            MileDone?.Invoke(r.mile, steel);
            CarryPresent(r.mile);
            if (BossMile) { EnterStation(); return; }
            r.mile++; r.mileTime = 0;
            if (r.junction.Count > 0) TakeBranch();
            if (BossMile) NoteBossMile();
            FillQueue();
            if (On("water")) { r.spawnGap *= 0.35; r.spawnIn = 0.4; }      // the ambush at the tank: they come all at once
            if (On("camp") && r.boostMiles == Roster.Branch("camp").Miles) r.mileTime = -6;      // the stop at the camp
            OfferJunction();
        }

        /// <summary>The train as it rolls into a boss's mile, for a rematch if that mile is lost.</summary>
        void NoteBossMile()
        {
            var r = State.run;
            r.bossField.Clear();
            foreach (var c in r.cars) r.bossField.Add(c.field);
            r.bossScrip = r.scrip;
            r.bossGround = r.boostMiles > 0 ? r.boostKind : ""; r.bossGroundMiles = r.boostMiles;
            var e = new BossEntry { kept = true, hull = r.hullMax > 0 ? r.hull / r.hullMax : 1, pressure = r.pressure, steamLeft = r.steamLeft, surge = r.surge, seed = State.seed };
            foreach (var c in r.cars)
            {
                e.plating.Add(c.platingMax > 0 ? c.plating / c.platingMax : 0);
                e.cooldown.Add(c.cooldown); e.down.Add(c.down); e.downFor.Add(c.downFor);
            }
            r.bossEntry = e;
        }

        /// <summary>The boss that rides at this station's mile.</summary>
        public static string BossKind(int mile, int route = 0)
        {
            if (route >= 0 && route < Roster.Routes.Count && Roster.Routes[route].Rule == "baron" && mile % Roster.BaronEvery == 0) return "baron";
            int k = Math.Max(0, mile / Roster.StationEvery - 1); return Roster.Bosses[k % Roster.Bosses.Length];
        }

        /// <summary>The Long Gun's shot lands on the car it marked and the cars either side.</summary>
        void LongShot(EnemyState e)
        {
            var r = State.run;
            int at = Math.Max(0, Math.Min(r.cars.Count - 1, e.aimCar));
            int wide = On("boxcanyon") ? 2 : 1;      // between the canyon's walls the blast carries a car further each way
            Burst?.Invoke(CarX(at), 0, Roster.CarLength * (wide + 0.2));
            for (int c = Math.Max(0, at - wide); c <= Math.Min(r.cars.Count - 1, at + wide) && r.phase == (int)Stage.Rolling; c++)
                if (!r.cars[c].Out || c == 0) Strike(c, e.damage, e);
        }

        // ---- stations ----

        void EnterStation()
        {
            var r = State.run;
            r.phase = (int)Stage.Station;
            r.enemies.Clear(); r.shells.Clear(); r.queue.Clear(); r.mark = 0;
            r.hull = Math.Min(r.hullMax, r.hull + r.hullMax * Roster.StationHull);
            foreach (var c in r.cars) { c.plating = c.platingMax; c.down = false; c.cooldown = 0; }
            r.rerolled = false;
            if (Signed != null && !r.trial && !r.practice) Note("contract");
            if (!r.legOut) State.stationsClean++;
            if (r.cars.Count - 1 <= 2) State.stationsLight++;
            r.legOut = false;
            r.leg.Clear(); r.junction.Clear();
            DealCards();
            Stir();
        }

        void DealCards()
        {
            var r = State.run;
            r.offer.Clear();
            var left = new List<CardDef>(Roster.Cards);
            // Grapeshot and Split Shells do nothing for a train with no shells to burst; a wagon's own card needs the wagon.
            bool shells = r.cars.Exists(c => Roster.Car(c.type).Splash > 0);
            if (!shells) left.RemoveAll(c => c.Id == "splash");
            left.RemoveAll(c => c.Needs != null && (c.Needs == "splash" ? !shells : !r.cars.Exists(k => k.type == c.Needs)));
            left.RemoveAll(c => c.Behaviour && r.cards.Exists(p => p.card == c.Id));
            var odds = CardOdds; double epic = odds[2], rare = odds[1];
            for (int i = 0; i < 3 + PerkLevel("hand") + (Signed != null ? Signed.Hand : 0) && left.Count > 0; i++)
            {
                int k = (int)(Roll() * left.Count);
                double roll = Roll();
                int rarity = roll < epic ? 2 : roll < epic + rare ? 1 : 0;
                r.offer.Add(new Pick { card = left[k].Id, rarity = rarity });
                left.RemoveAt(k);
            }
        }

        public bool AtStation { get { return State.run != null && State.run.phase == (int)Stage.Station; } }

        /// <summary>Takes one of the cards on the table. The others go back in the box.</summary>
        public bool TakeCard(int index)
        {
            var r = State.run;
            if (!AtStation || index < 0 || index >= r.offer.Count) return false;
            var p = r.offer[index];
            r.offer.Clear();
            r.cards.Add(p);
            if (!r.practice) Note("card:" + p.card);
            if (Counted) State.cardsTaken++;
            if (p.card == "hull") { r.hullMax = HullMax; r.hull = r.hullMax; }
            if (p.card == "glass") { r.hullMax = HullMax; r.hull = Math.Min(r.hull, r.hullMax); }
            if (p.card == "plate") foreach (var c in r.cars) if (c.platingMax > 0) { c.platingMax = PlateOf(c); c.plating = c.platingMax; }
            RefreshPlating();
            Stir();
            return true;
        }

        public const int RerollGems = 5;

        /// <summary>The chance of a Common, Rare and Epic card in a deal (the Lucky Table perk tilts it): printed at the
        /// station, since a deal can be bought with gems.</summary>
        public double[] CardOdds
        {
            get
            {
                int lucky = PerkLevel("lucky");
                double epic = Roster.RarityOdds[2] + 0.01 * lucky, rare = Roster.RarityOdds[1] + 0.03 * lucky;
                return new[] { 1 - rare - epic, rare, epic };
            }
        }

        /// <summary>Other cards: the first deal at each station is free, then each costs gems.</summary>
        public bool RerollCards()
        {
            var r = State.run;
            if (!AtStation || r.offer.Count == 0) return false;
            if (r.rerolled && r.trial) return false;       // a trial: one free deal a station for everyone, none for gems
            if (r.rerolled)
            {
                if (State.gems < RerollGems) return false;
                State.gems -= RerollGems;
            }
            r.rerolled = true;
            DealCards();
            Stir();
            return true;
        }

        /// <summary>Leaves the station for the next mile. A card must have been taken.</summary>
        public bool Depart()
        {
            var r = State.run;
            if (!AtStation || r.offer.Count > 0) return false;
            RefreshPlating();
            if (!r.practice) r.departHull = r.hullMax > 0 ? r.hull / r.hullMax : 1;
            r.phase = (int)Stage.Rolling;
            r.mile++; r.mileTime = 0;
            FillQueue();
            Stir();
            return true;
        }

        /// <summary>For a player who isn't looking: takes the rarest card on the table and rolls on.</summary>
        public void PassStation()
        {
            var r = State.run;
            if (!AtStation) return;
            if (r.offer.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < r.offer.Count; i++) if (r.offer[i].rarity > r.offer[best].rarity) best = i;
                TakeCard(best);
            }
            Depart();
        }

        // ---- what the player does in the fight ----

        /// <summary>Points a raider out: every gun that can reach it fires at it first.</summary>
        public bool Mark(int enemy)
        {
            var r = State.run;
            if (r == null || !r.enemies.Exists(e => e.id == enemy && e.hp > 0)) return false;
            r.mark = r.mark == enemy ? 0 : enemy;
            return true;
        }

        public bool WhistleReady { get { return Running && State.run.whistleIn <= 0 && !WhistleTied; } }

        /// <summary>The whistle: a blast of steam that throws back and stuns every raider near the train.</summary>
        public bool Whistle()
        {
            if (!WhistleReady) return false;
            var r = State.run;
            foreach (var e in r.enemies)
            {
                if (e.hp <= 0) continue;
                int near = 0; double best = double.MaxValue;
                for (int c = 0; c < r.cars.Count; c++) { double d = Reach(e.x, e.z, c); if (d < best) { best = d; near = c; } }
                if (best > Roster.WhistleRange) continue;
                bool boss = Roster.Enemy(e.kind).Boss;
                e.stun = (Roster.WhistleStun + PerkLevel("flags")) * (boss ? 0.5 : 1);
                if (e.windup > 0) { e.windup = 0; Spoiled?.Invoke(e); }
                if (boss) continue;
                double dx = e.x - CarX(near), dz = e.z, len = Math.Sqrt(dx * dx + dz * dz);
                if (len < 1e-6) { dx = 0; dz = 1; len = 1; }
                e.x += dx / len * Roster.WhistlePush; e.z += dz / len * Roster.WhistlePush;
            }
            r.whistleIn = WhistleEvery;
            if (Counted) State.whistles++;
            if (CardSum("recharge") > 0) { foreach (var c in r.cars) c.cooldown = 0; r.surge = 5; }
            Stir();
            return true;
        }

        // ---- the end of a run ----

        void EndRun()
        {
            var r = State.run;
            if (!r.retired) NoteNearMiss();
            r.phase = (int)Stage.Over;
            r.shells.Clear();
            RunOver?.Invoke();
            Stir();
        }

        public bool RunEnded { get { return State.run != null && State.run.phase == (int)Stage.Over; } }

        /// <summary>The last mile a run finished: what its rewards, its results card, the leaderboards and the
        /// statistics all count. A station's mile counts once the train is in, so giving up at the station keeps it.
        /// (A run saved before this was kept: the mile before the one it was on, or the station's.)</summary>
        public static int Cleared(RunState r)
        {
            if (r == null) return 0;
            if (r.cleared > 0) return r.cleared;
            return Math.Max(0, r.phase == (int)Stage.Station ? r.mile : r.mile - 1);
        }
        public int ClearedMile { get { return Cleared(State.run); } }
        public const int ReviveGems = 30;
        public bool CanRevive { get { return RunEnded && !State.run.revived && !State.run.trial && !State.run.practice; } }

        /// <summary>Once a run: back on the rails with half the hull, the plating made good and the raiders driven off.</summary>
        public bool Revive(bool forGems)
        {
            if (!CanRevive) return false;
            if (forGems) { if (State.gems < ReviveGems) return false; State.gems -= ReviveGems; }
            var r = State.run;
            r.revived = true;
            r.phase = (int)Stage.Rolling;
            r.hot = 0; r.hotHull = Math.Min(1, Roster.ReviveHull + 0.1 * PerkLevel("wind")); r.choked = 0; r.draftLeft = 0;
            r.hull = r.hullMax * Math.Min(1, Roster.ReviveHull + 0.1 * PerkLevel("wind"));
            foreach (var c in r.cars) { c.plating = c.platingMax; c.down = false; }
            // A boss already beaten on this mile stays beaten; one still riding when the engine went rides in again.
            bool bossBeaten = r.bossDown || r.bossOut && !r.enemies.Exists(e => e.hp > 0 && Roster.Enemy(e.kind).Boss);
            r.enemies.Clear(); r.mark = 0;
            r.mileTime = 0;
            FillQueue();
            r.bossOut = bossBeaten; r.bossDown = bossBeaten;
            Stir();
            return true;
        }

        /// <summary>The steel the ended run pays when it is closed.</summary>
        public double RunSteel { get { var r = State.run; return r == null ? 0 : Math.Floor(r.steel * (r.doubled ? 2 : 1)); } }

        /// <summary>Gives up a run that is still rolling: it ends where it stands.</summary>
        public bool Retire()
        {
            if (State.run == null || RunEnded) return false;
            State.run.revived = true;       // a run given up can't be revived
            State.run.retired = true;
            EndRun();
            return true;
        }

        /// <summary>Banks the run's steel and clears it away. Sets off again at once if the player asked for that.</summary>
        public bool CloseRun()
        {
            if (!RunEnded) return false;
            if (State.run.practice) { CloseRematch(); return true; }
            if (State.experiment.on) State.experiment = new Experiment();      // the run that tried it is over
            if (State.run.trial)
            {
                CloseTrial(State.run);
                State.run = null;
                Stir();
                return true;
            }
            double steel = RunSteel;
            State.steel += steel; State.lifetime += steel; State.lastRunSteel = steel;
            State.runs++;
            State.run = null;
            if (State.depotAt <= 0) State.depotAt = WallClock();
            if (State.auto) StartRun();
            Stir();
            return true;
        }
    }
}
