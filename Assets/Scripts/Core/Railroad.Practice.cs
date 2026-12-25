using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironclad.Core
{
    /// <summary>A change to the formation: two places in the train swapped, and why.</summary>
    public sealed class Swap
    {
        public int A, B;            // places in the train (0: the wagon behind the engine)
        public string Why;          // the sentence the debrief says it in
        public string Short;        // "Swap the Gatling Car and the Armoured Car"
    }

    /// <summary>One line of a comparison between two tries.</summary>
    public sealed class Compare
    {
        public string Label, Before, Now;
        public int Better;          // 1: the new try did better, -1: worse, 0: the same
    }

    /// <summary>
    /// Trying again with a plan. A boss mile that was lost can be fought again at once as practice (the rematch): the
    /// same train as it rolled in, the hull it left the station with, two suggestions (a swap in the formation and how to
    /// take that boss), and the ground can be changed. Nothing is paid or counted. And the end of any run can turn its tip
    /// into an experiment: the suggested swap is made, a new run sets off, and its end is compared with the run before.
    /// </summary>
    public sealed partial class Railroad
    {
        public bool Practice { get { return State.run != null && State.run.practice; } }

        /// <summary>How a run went, for comparing it with another try.</summary>
        public static RunMarks MarksOf(RunState r)
        {
            var m = new RunMarks { mile = r.mile, hullAtBoss = r.hullAtBoss, hullLeft = r.hullMax > 0 ? Math.Max(0, r.hull) / r.hullMax : 0 };
            m.bossLeft = r.bossDown ? 0 : r.bossLeft;
            if (r.phase != (int)Stage.Over && r.bossOut && !r.bossDown)
                foreach (var e in r.enemies) if (e.hp > 0 && Roster.Enemy(e.kind).Boss) m.bossLeft = e.hpMax > 0 ? e.hp / e.hpMax : 0;
            for (int i = 1; i < r.cars.Count; i++) { m.wagons++; if (!r.cars[i].Out) m.standing++; }
            return m;
        }

        // ---- the rematch ----

        /// <summary>The run just ended on a boss mile with the boss still riding: it can be fought again as practice.</summary>
        public bool CanRematch
        {
            get
            {
                var r = State.run;
                return RunEnded && !r.trial && !r.practice && !r.retired && BossMile && r.bossLeft > 0 && r.bossScrip >= 0 && r.bossField.Count == r.cars.Count;
            }
        }

        /// <summary>Collects the lost run (its steel is banked as always) and stands the same train at the station before
        /// the boss's mile, for practice.</summary>
        public bool StartRematch()
        {
            if (!CanRematch) return false;
            var r = State.run;
            var m = new Rematch { mile = r.mile, route = r.route, contract = r.contract ?? "", ground = r.bossGround, groundMiles = r.bossGroundMiles, scrip = r.bossScrip,
                hull = r.departHull < 0 ? 1 : r.departHull, lost = MarksOf(r), entry = r.bossEntry ?? new BossEntry() };
            if (m.entry.kept) m.hull = m.entry.hull;
            for (int i = 1; i < r.cars.Count; i++) m.train.Add(r.cars[i].type);
            m.field.AddRange(r.bossField);
            foreach (var p in r.cards) m.cards.Add(new Pick { card = p.card, rarity = p.rarity });
            var sw = SuggestSwap(true);
            if (sw != null) { m.swapA = sw.A; m.swapB = sw.B; m.swapWhy = sw.Why; }
            m.home = new List<string>(State.train);
            bool auto = State.auto; State.auto = false;
            CloseRun();
            State.auto = auto;
            State.rematch = m;
            return BeginRematch();
        }

        /// <summary>Fights the practice again from the station (after a practice has ended).</summary>
        public bool RematchAgain()
        {
            var r = State.run;
            if (!RunEnded || !r.practice || State.rematch.mile <= 0) return false;
            var m = State.rematch;
            m.last = MarksOf(r);
            // The practice train goes again in the order the player left it, each wagon with the field levels it began
            // the practice with (what was bought during the try is not carried over: every try starts the same).
            if (r.cars.Count == m.train.Count + 1 && r.cars.TrueForAll(c => c.type == "engine" || (c.slot >= 0 && c.slot < m.train.Count)))
            {
                var train = new List<string>(); var field = new List<int> { m.field[0] };
                int a = -1, b = -1;
                for (int i = 1; i < r.cars.Count; i++)
                {
                    int was = r.cars[i].slot;
                    train.Add(m.train[was]); field.Add(m.field[was + 1]);
                    if (was == m.swapA) a = i - 1;
                    if (was == m.swapB) b = i - 1;
                }
                m.train = train; m.field = field;
                if (m.swapA >= 0) { m.swapA = a; m.swapB = b; }       // a suggestion not yet taken follows its wagons
            }
            State.run = null;
            return BeginRematch();
        }

        /// <summary>The practice train is in a different order from the campaign train.</summary>
        public bool RematchReordered
        {
            get
            {
                var m = State.rematch;
                return Practice && m.home.Count >= State.train.Count && !State.train.SequenceEqual(m.home.Take(State.train.Count));
            }
        }

        /// <summary>Makes the practice train's order the campaign train's (the player's explicit choice).</summary>
        public bool KeepRematchFormation()
        {
            if (!RematchReordered) return false;
            var m = State.rematch;
            // The practice train is the campaign train cut to the slots it ran with: keep any wagons beyond it at the back.
            var kept = new List<string>(State.train);
            var rest = new List<string>(m.home);
            foreach (var id in kept) rest.Remove(id);
            kept.AddRange(rest);
            m.home = kept;
            Stir();
            return true;
        }

        bool BeginRematch()
        {
            var m = State.rematch;
            if (m.mile <= 0 || State.run != null || m.field.Count != m.train.Count + 1) return false;
            var r = new RunState { route = m.route, practice = true, mile = m.mile - 1, phase = (int)Stage.Station, startBest = State.best[m.route], rerolled = true, contract = m.contract ?? "" };
            State.run = r;
            State.train = new List<string>(m.train);
            r.cars.Add(NewCar("engine"));
            foreach (var id in m.train) r.cars.Add(NewCar(id));
            for (int i = 0; i < r.cars.Count; i++) { r.cars[i].field = m.field[i]; r.cars[i].slot = i - 1; }
            foreach (var p in m.cards) r.cards.Add(new Pick { card = p.card, rarity = p.rarity });
            RefreshPlating();
            r.hullMax = HullMax; r.hull = r.hullMax * Math.Max(0.05, Math.Min(1, m.hull));
            r.scrip = m.scrip;
            r.bossKind = BossKind(m.mile, r.route);
            r.boostKind = m.ground ?? ""; r.boostMiles = m.groundMiles;
            // The train as it rolled into the boss's mile: plating, reloads, the boiler and the luck, not a fresh one.
            var e = m.entry;
            if (e != null && e.kept && e.plating.Count == r.cars.Count)
            {
                for (int i = 0; i < r.cars.Count; i++)
                {
                    var c = r.cars[i];
                    if (c.platingMax > 0) c.plating = c.platingMax * Math.Max(0, Math.Min(1, e.plating[i]));
                    if (i < e.cooldown.Count) c.cooldown = e.cooldown[i];
                    if (i < e.down.Count) c.down = e.down[i];
                    if (i < e.downFor.Count) c.downFor = e.downFor[i];
                }
                if (e.pressure > 0) r.pressure = e.pressure;
                r.steamLeft = e.steamLeft; r.surge = e.surge;
                if (e.seed >= 0) { if (e.homeSeed < 0) e.homeSeed = State.seed; State.seed = (uint)e.seed; }
            }
            m.tries++;
            Stir();
            return true;
        }

        /// <summary>The practice is over: back to the depot.</summary>
        void CloseRematch()
        {
            if (State.rematch.home.Count > 0) State.train = new List<string>(State.rematch.home);      // the campaign train as it was (or as kept)
            var e = State.rematch.entry;
            if (e != null && e.homeSeed >= 0) State.seed = (uint)e.homeSeed;      // the campaign's luck, untouched by the practice
            State.rematch = new Rematch();
            State.run = null;
            Stir();
        }

        /// <summary>The grounds a rematch can be fought on: the main line and the boss's grounds.</summary>
        public List<string> RematchGrounds
        {
            get
            {
                var list = new List<string> { Roster.MainLine };
                foreach (var b in Roster.Branches) if (b.Arena) list.Add(b.Id);
                return list;
            }
        }

        /// <summary>The ground the practice will meet the boss on.</summary>
        public string RematchGround { get { var r = State.run; return r != null && r.practice && r.boostMiles > 0 && Roster.Branch(r.boostKind) != null ? r.boostKind : Roster.MainLine; } }

        /// <summary>Changes the ground for the practice (at its station, before it rolls).</summary>
        public bool ChooseRematchGround(string id)
        {
            var r = State.run;
            var b = Roster.Branch(id);
            if (r == null || !r.practice || !AtStation || b == null || (!b.Arena && id != Roster.MainLine)) return false;
            r.boostKind = id; r.boostMiles = b.Miles;
            State.rematch.ground = id; State.rematch.groundMiles = b.Miles;
            Stir();
            return true;
        }

        /// <summary>The swap suggested for the practice, while it still applies to the train standing there.</summary>
        public Swap RematchSwap
        {
            get
            {
                var m = State.rematch; var r = State.run;
                if (r == null || !r.practice || m.swapA < 0 || m.swapB < 0 || m.swapA >= State.train.Count || m.swapB >= State.train.Count) return null;
                return new Swap { A = m.swapA, B = m.swapB, Why = m.swapWhy, Short = SwapWords(m.swapA, m.swapB) };
            }
        }

        /// <summary>Makes the suggested swap at the practice's station.</summary>
        public bool TakeRematchSwap()
        {
            var sw = RematchSwap;
            if (sw == null || !AtStation || !SwapPlaces(sw.A, sw.B)) return false;
            State.rematch.swapA = State.rematch.swapB = -1;      // done: the train is in the new order
            return true;
        }

        /// <summary>How to take on this boss: the second suggestion for a rematch.</summary>
        public static string BossPlan(string kind)
        {
            switch (kind)
            {
                case "baron": return "Clear the two war wagons first: the Ironclad takes half while they ride. Keep the whistle for its broadside, and tap it to point every gun at it.";
                case "convoy": return "Shoot the war wagons first: the Convoy takes 75% less while its escort rides. Tap one to point every gun at it.";
                case "longgun": return "Watch for the red ring: the Long Gun hits that wagon and both its neighbours. Blow the whistle while it aims and the shot is spoiled.";
                case "mender": return "Tap the Mending Wagon the moment it rides in: it heals every raider near it, so the fight drags on while it lives.";
                default: return "Tap the Baron's Carriage to point every gun at it, and keep the whistle for when its riders crowd a wagon.";
            }
        }

        // ---- the suggested swap ----

        string CarName(int place) { return Roster.Car(State.train[place]).Name; }
        string SwapWords(int a, int b) { return "Swap the " + CarName(a) + " and the " + CarName(b); }

        /// <summary>Swaps two places in the train (between runs or at a station).</summary>
        bool SwapPlaces(int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= State.train.Count || b >= State.train.Count || !CanCouple || Trial) return false;
            int lo = Math.Min(a, b), hi = Math.Max(a, b);
            if (!Shunt(hi, lo)) return false;       // the far one comes up to the near place...
            if (hi - lo > 1) Shunt(lo + 1, hi);     // ...and the near one, now one further back, goes to the far place
            return true;
        }

        /// <summary>
        /// One change to the formation that the ended run argues for, or null. For a boss that held the train up: the
        /// hardest-hitting gun up behind the engine. Otherwise: a support wagon wasted beside another moved between guns; the
        /// last wagon going first answered with the toughest wagon at the back; the first wagon knocked out swapped with
        /// the toughest.
        /// </summary>
        public Swap SuggestSwap(bool forBoss = false)
        {
            var r = State.run;
            int n = State.train.Count;
            if (r == null || n < 2 || r.cars.Count != n + 1 || Trial) return null;
            bool Support(int place) { return Roster.Car(State.train[place]).Support; }
            int toughest = -1;
            for (int i = 0; i < n; i++) if (toughest < 0 || r.cars[i + 1].platingMax > r.cars[toughest + 1].platingMax) toughest = i;

            if (forBoss || r.bossLeft > 0)
            {
                int top = -1;
                for (int i = 0; i < n; i++) if (!Support(i) && (top < 0 || r.cars[i + 1].dealt > r.cars[top + 1].dealt)) top = i;
                if (top > 0 && r.cars[top + 1].dealt > 0)
                    return Make(top, 0, "Your " + CarName(top) + " did the most damage. Put it up behind the engine: bosses work their way up the train to the engine, and every one of them passes it.");
            }
            for (int i = 0; i < n; i++)
            {
                if (!Support(i)) continue;
                int j = i + 1 < n && Support(i + 1) ? i + 1 : -1;
                if (j < 0) continue;
                for (int k = 0; k < n; k++)
                {
                    if (Support(k) || Math.Abs(k - i) <= 1) continue;
                    if ((k > 0 && Support(k - 1) && k - 1 != j) || (k + 1 < n && Support(k + 1) && k + 1 != j)) continue;
                    return Make(j, k, "The " + CarName(i) + " and the " + CarName(j) + " sit side by side, and support wagons do nothing for each other. Put a gun between them.");
                }
            }
            int last = n - 1, outAt = r.firstOut - 1;
            if (outAt == last && toughest != last)
                return Make(toughest, last, "The last wagon went first: raiders from behind reach it before anything else. Put your toughest wagon, the " + CarName(toughest) + ", at the back.");
            if (outAt == last && n >= 2)
                return Make(last - 1, last, "The " + CarName(last) + " at the back went first. Try it the other way round with the " + CarName(last - 1) + ".");
            if (outAt >= 0 && outAt < n && toughest != outAt && r.cars[toughest + 1].platingMax > r.cars[outAt + 1].platingMax * 1.2)
                return Make(outAt, toughest, "The " + CarName(outAt) + " was knocked out first. Swap it with the " + CarName(toughest) + ", your toughest wagon.");
            return null;
        }

        Swap Make(int a, int b, string why) { return new Swap { A = a, B = b, Why = why, Short = SwapWords(a, b) }; }

        // ---- the experiment ----

        /// <summary>The ended run's suggested change, if it can be tried on the next run.</summary>
        public Swap ExperimentSwap
        {
            get
            {
                var r = State.run;
                if (!RunEnded || r.trial || r.practice) return null;
                return SuggestSwap();
            }
        }

        /// <summary>Collects the run, makes the suggested swap and sets off again; the new run's end is compared with this one's.</summary>
        public bool TryExperiment()
        {
            var sw = ExperimentSwap;
            if (sw == null) return false;
            var before = MarksOf(State.run);
            var was = State.run;
            int from = Math.Max(1, State.run.startMile);
            bool auto = State.auto; State.auto = false;
            CloseRun();
            State.auto = auto;
            if (!SwapPlaces(sw.A, sw.B)) return false;
            State.experiment = new Experiment { on = true, what = sw.Short, before = before, from = from };
            return StartRun(from, was);     // from where the run before set off, with its cards and its first raiders: only the formation differs
        }

        /// <summary>The experiment's run has ended: how it went against the run before. Null when there is none.</summary>
        public List<Compare> ExperimentResult
        {
            get
            {
                var r = State.run;
                if (!RunEnded || r.trial || r.practice || !State.experiment.on) return null;
                var a = State.experiment.before; var b = MarksOf(r);
                var rows = new List<Compare> { Row("Miles reached", a.mile.ToString(), b.mile.ToString(), b.mile.CompareTo(a.mile)) };
                if (a.hullAtBoss >= 0 || b.hullAtBoss >= 0)       // neither met a boss: nothing to say
                    rows.Add(Row("Hull when the first boss rode in", Share(a.hullAtBoss), Share(b.hullAtBoss), a.hullAtBoss < 0 || b.hullAtBoss < 0 ? 0 : Sign(b.hullAtBoss - a.hullAtBoss)));
                rows.Add(Row("Wagons still fighting at the end", a.standing + " of " + a.wagons, b.standing + " of " + b.wagons, b.standing.CompareTo(a.standing)));
                return rows;
            }
        }

        /// <summary>The practice has ended: how it went against the run that lost there (and the practice before it).</summary>
        public List<Compare> RematchResult
        {
            get
            {
                var r = State.run;
                if (!RunEnded || !r.practice) return null;
                var a = State.rematch.last.mile > 0 ? State.rematch.last : State.rematch.lost; var b = MarksOf(r);
                return new List<Compare>
                {
                    Row("The boss", BossWords(a.bossLeft), BossWords(b.bossLeft), Sign(Left(a.bossLeft) - Left(b.bossLeft))),
                    Row("Hull left", Share(a.hullLeft), Share(b.hullLeft), Sign(b.hullLeft - a.hullLeft)),
                    Row("Wagons still fighting", a.standing + " of " + a.wagons, b.standing + " of " + b.wagons, b.standing.CompareTo(a.standing)),
                };
            }
        }

        /// <summary>The practice brought the boss down.</summary>
        public bool RematchWon { get { var r = State.run; return r != null && r.practice && r.bossDown; } }

        static double Left(double bossLeft) { return bossLeft < 0 ? 1 : bossLeft; }
        static string BossWords(double left) { return left == 0 ? "beaten" : Share(Left(left)) + " health left"; }
        static string Share(double share) { return share < 0 ? "not met" : Math.Round(share * 100) + "%"; }
        static int Sign(double v) { return Math.Abs(v) < 0.005 ? 0 : v > 0 ? 1 : -1; }
        static Compare Row(string label, string before, string now, int better) { return new Compare { Label = label, Before = before, Now = now, Better = Math.Sign(better) }; }
    }
}
