using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>A step on the Conductor's Path: a named milestone, paid once ("steel": hours of the depot's patrols; "gems").</summary>
    public sealed class PathDef
    {
        public string Id, Name, Blurb, Gift;
        public int Amount;
        public Func<Railroad, bool> Done;
        public PathDef(string id, string name, string blurb, string gift, int amount, Func<Railroad, bool> done)
        {
            Id = id; Name = name; Blurb = blurb; Gift = gift; Amount = amount; Done = done;
        }
    }

    /// <summary>A wagon's or a boss's service marks: three along one count (beside the older masteries in Railroad.Meta).</summary>
    public sealed class MarkDef
    {
        public string Id, Subject, Name, Unit, Short;
        public int[] At;
        public bool Haul, Foe;
    }

    /// <summary>
    /// What a run is played for beyond the mile: the hot run (raiders turned back without the train taking a real
    /// blow), forced draught, contracts signed at the depot, Today's Dispatch, the Conductor's Path, the album and
    /// the wagons' own paint.
    /// </summary>
    public sealed partial class Railroad
    {
        // ---- the hot run ----

        /// <summary>Steps of the hot run reached (0..HotMost): every HotEvery raiders turned back is one.</summary>
        public int HotTier { get { var r = State.run; return r == null ? 0 : Math.Min(Roster.HotMost, r.hot / Roster.HotEvery); } }
        /// <summary>What the hot run pays on top: scrip from every raider and steel from every mile.</summary>
        public double HotMult { get { return 1 + Roster.HotStep * HotTier; } }
        /// <summary>The hot run ended at this step (a wagon went out, or the hull lost a tenth).</summary>
        public event Action<int> Cooled;

        void CoolOff()
        {
            var r = State.run;
            int was = HotTier;
            r.hot = 0;
            r.hotHull = r.hullMax > 0 ? Math.Max(0, r.hull) / r.hullMax : 1;
            if (was > 0) Cooled?.Invoke(was);
        }

        // ---- forced draught ----

        /// <summary>A saboteur reached the firebox.</summary>
        public event Action Choked;
        public bool BoilerChoked { get { var r = State.run; return r != null && r.choked > 0; } }
        public bool Drafting { get { var r = State.run; return r != null && r.draftLeft > 0; } }
        public bool DraftReady { get { var r = State.run; return Running && r.pressure >= Roster.DraftAt && r.draftLeft <= 0 && r.choked <= 0; } }

        /// <summary>Pulls the safety valve early: every gun fires much faster for a few seconds, and the fire is
        /// back to banked when it is over.</summary>
        public bool ForcedDraft()
        {
            if (!DraftReady) return false;
            var r = State.run;
            r.draftLeft = Roster.DraftSeconds;
            r.pressure = Roster.BoilerFloor; r.streak = 0;
            Stir();
            return true;
        }

        // ---- contracts ----

        public const int ContractsOpenAt = 20;
        public bool ContractsOpen { get { return BestMile >= ContractsOpenAt; } }
        /// <summary>The contract the run under way set off under (null: none, or no run).</summary>
        public ContractDef Signed { get { var r = State.run; return r == null ? null : Roster.Contract(r.contract); } }
        /// <summary>The contract taken for the next run (null: none).</summary>
        public ContractDef NextContract { get { return ContractsOpen ? Roster.Contract(State.contract) : null; } }
        bool WhistleTied { get { var c = Signed; return c != null && c.NoWhistle; } }
        public bool WhistleOff { get { return WhistleTied; } }

        /// <summary>Signs a contract for the next run ("" tears it up).</summary>
        public bool SignContract(string id)
        {
            id = id ?? "";
            if (!ContractsOpen || id.Length > 0 && Roster.Contract(id) == null) return false;
            State.contract = id;
            Stir();
            return true;
        }

        // ---- Today's Dispatch ----

        public const int DispatchMark = 10, DispatchGems = 5;
        /// <summary>The dispatch's day: the same for every player wherever they are, turning over at 07:00 UTC (when
        /// Google Play Games starts its daily boards; Game Center's daily board is set to the same hour).</summary>
        public long DispatchDay { get { return (long)Math.Floor((WallClock() - 7 * 3600) / 86400); } }
        public bool Dispatch { get { var r = State.run; return r != null && r.trial && r.dispatchDay >= 0; } }
        public int DispatchBest { get { return State.dispatchDay == DispatchDay ? State.dispatchBest : 0; } }
        public bool DispatchPaid { get { return State.dispatchPaid == DispatchDay; } }
        /// <summary>The day's train: one of the trial trains, never the one the week's trial is on.</summary>
        static TrialDef DispatchOf(long day) { return Trials[(int)(((day * 5 + 2) % Trials.Count + Trials.Count) % Trials.Count)]; }
        public TrialDef DispatchNow { get { return DispatchOf(DispatchDay); } }
        public static ContractDef DispatchTerms(long day) { return Roster.Contracts[(int)((day % Roster.Contracts.Count + Roster.Contracts.Count) % Roster.Contracts.Count)]; }
        public ContractDef DispatchTermsNow { get { return DispatchTerms(DispatchDay); } }

        /// <summary>Sets off on the day's dispatch: the day's train, luck and contract, the same for everyone. Pays no
        /// steel; the first one each day to reach its mark pays a few gems.</summary>
        public bool StartDispatch()
        {
            if (State.run != null || !TrialOpen) return false;
            long day = DispatchDay;
            if (State.dispatchDay != day) { State.dispatchDay = day; State.dispatchBest = 0; }
            var t = DispatchOf(day);
            var r = new RunState { route = 0, trial = true, dispatchDay = day, startBest = State.dispatchBest, homeSeed = State.seed, contract = DispatchTerms(day).Id };
            State.run = r;
            State.seed = (uint)((day * 40503L + 977) * 2654435761L % 4294967291L) | 1u;     // the same luck for everyone today
            r.cars.Add(NewCar("engine"));
            foreach (var id in t.Cars) r.cars.Add(NewCar(id));
            foreach (var c in t.Cards) r.cards.Add(new Pick { card = c, rarity = 0 });
            RefreshPlating();
            r.hullMax = HullMax; r.hull = r.hullMax;
            r.scrip = StartScrip;
            FillQueue();
            Stir();
            return true;
        }

        void CloseDispatch(RunState r)
        {
            int reached = Cleared(r);
            if (r.homeSeed >= 0) State.seed = (uint)r.homeSeed;
            if (r.dispatchDay > State.dispatchDay) { State.dispatchDay = r.dispatchDay; State.dispatchBest = 0; }
            if (r.dispatchDay == State.dispatchDay) State.dispatchBest = Math.Max(State.dispatchBest, reached);
            State.dispatchBestEver = Math.Max(State.dispatchBestEver, reached);
            // Paid for the day it was run on, once, and only forward: a clock set back earns nothing twice.
            if (reached >= DispatchMark && r.dispatchDay > State.dispatchPaid) { State.dispatchPaid = r.dispatchDay; State.gems += DispatchGems; }
        }

        // ---- the Conductor's Path ----

        public static readonly List<PathDef> Path = new List<PathDef>
        {
            new PathDef("depart", "First Departure", "Set off on a run", "steel", 1, s => s.State.runs >= 1 || s.State.run != null),
            new PathDef("cannon", "A Second Gun", "Build the Cannon Car", "steel", 1, s => s.Built("cannon")),
            new PathDef("station", "First Station", "Reach mile 10 on any line", "steel", 2, s => s.BestMile >= 10),
            new PathDef("carriage", "The Carriage Falls", "Bring down the Baron's Carriage", "steel", 2, s => s.Saw("foe:boss")),
            new PathDef("ground", "On Their Own Ground", "Beat a boss on its own ground", "gems", 5, s => s.State.arenas >= 1),
            new PathDef("four", "A Proper Train", "Couple on four wagons", "steel", 3, s => s.State.train.Count >= 4),
            new PathDef("steam", "Full Head of Steam", "Five perfect shovels in a row", "steel", 3, s => s.State.steams >= 1),
            new PathDef("proving", "Proving Ground", "Reach mile 10 in a weekly trial", "gems", 5, s => s.State.trialBestEver >= 10),
            new PathDef("signed", "Signed and Sealed", "Reach a station under a contract", "steel", 4, s => s.Saw("contract")),
            new PathDef("badlands", "Into the Badlands", "Open Badlands Cut", "steel", 4, s => s.RouteOpen(1)),
            new PathDef("bosses", "All Four", "Bring down the Carriage, the Convoy, the Long Gun and the Mending Wagon", "gems", 10, s => s.Saw("foe:boss") && s.Saw("foe:convoy") && s.Saw("foe:longgun") && s.Saw("foe:mender")),
            new PathDef("pass", "Over the Top", "Open the High Pass", "steel", 6, s => s.RouteOpen(2)),
            new PathDef("century", "A Hundred on the Pass", "Reach mile 100 on the High Pass", "gems", 15, s => s.State.best.Count > 2 && s.State.best[2] >= 100),
            new PathDef("engine", "A New Engine", "Build a new engine", "steel", 8, s => s.State.engines >= 1),
            new PathDef("baron", "The Baron Himself", "Bring down the Baron's Ironclad", "gems", 20, s => s.Saw("foe:baron")),
        };

        public bool PathTaken(PathDef p) { return State.path.Contains(p.Id); }
        public int PathReady { get { int n = 0; foreach (var p in Path) if (!PathTaken(p) && p.Done(this)) n++; return n; } }
        /// <summary>The step the player is on: the first one not yet reached (null: the path is walked).</summary>
        public PathDef PathNext { get { return Path.Find(p => !p.Done(this)); } }
        public double PathSteel(PathDef p) { return Math.Floor(Math.Max(200, DepotRate * p.Amount)); }

        public bool TakePath(string id)
        {
            var p = Path.Find(x => x.Id == id);
            if (p == null || PathTaken(p) || !p.Done(this)) return false;
            State.path.Add(id);
            if (p.Gift == "gems") State.gems += p.Amount;
            else { double v = PathSteel(p); State.steel += v; State.lifetime += v; }
            if (State.path.Count == Path.Count) GiveTitle("Conductor");
            Stir();
            return true;
        }

        // ---- the album ----

        public bool Saw(string key) { return State.seen.Contains(key); }

        void Note(string key)
        {
            if (State.seen.Contains(key)) return;
            State.seen.Add(key);
            if (AlbumHave >= AlbumTotal) GiveTitle("Line Historian");
        }

        /// <summary>Everything the album has a place for: every card, raider and boss, and every branch off the main line.</summary>
        public static List<string> AlbumKeys
        {
            get
            {
                var keys = new List<string>();
                foreach (var c in Roster.Cards) keys.Add("card:" + c.Id);
                foreach (var e in Roster.Enemies) keys.Add("foe:" + e.Id);
                foreach (var b in Roster.Branches) if (b.Id != Roster.MainLine) keys.Add("branch:" + b.Id);
                return keys;
            }
        }
        public static int AlbumTotal { get { return AlbumKeys.Count; } }
        public int AlbumHave { get { int n = 0; foreach (var k in AlbumKeys) if (Saw(k)) n++; return n; } }

        /// <summary>A save from before the album: what its best miles prove it has already met.</summary>
        void SeedAlbum()
        {
            if (State.albumSeeded) return;
            State.albumSeeded = true;
            if (State.kills <= 0) return;
            foreach (var e in Roster.Enemies)
            {
                if (e.Id == "saboteur") continue;       // newer than any save without an album
                bool met = e.Id == "baron" ? State.best.Count > 4 && State.best[4] >= Roster.BaronEvery : BestMile >= e.Mile;
                if (met && !State.seen.Contains("foe:" + e.Id)) State.seen.Add("foe:" + e.Id);
            }
        }

        // ---- service marks ----

        static List<MarkDef> _marks;
        /// <summary>One for every gun (raiders it turned back), every other wagon (miles it was hauled) and every boss
        /// (times it fell): three marks each, paid in gems when collected.</summary>
        public static List<MarkDef> Marks
        {
            get
            {
                if (_marks != null) return _marks;
                var list = new List<MarkDef>();
                foreach (var c in Roster.Cars)
                    list.Add(c.Damage > 0 ? new MarkDef { Id = "car:" + c.Id, Subject = c.Id, Name = c.Name, Unit = "raiders turned back", Short = "turned back", At = Roster.GunMarks }
                                          : new MarkDef { Id = "car:" + c.Id, Subject = c.Id, Name = c.Name, Unit = "miles hauled", Short = "miles hauled", At = Roster.HaulMarks, Haul = true });
                foreach (var e in Roster.Enemies)
                    if (e.Boss) list.Add(new MarkDef { Id = "foe:" + e.Id, Subject = e.Id, Name = e.Name, Unit = "times brought down", Short = "brought down", At = Roster.BossMarks, Foe = true });
                return _marks = list;
            }
        }

        static double Told(List<Tally> list, string id) { var t = list.Find(x => x.id == id); return t == null ? 0 : t.v; }
        public double MarkCount(MarkDef m)
        {
            // A boss met before its falls were counted has fallen at least once.
            if (m.Foe) return Math.Max(Told(State.falls, m.Subject), Saw(m.Id) ? 1 : 0);
            return Told(m.Haul ? State.hauls : State.carKills, m.Subject);
        }
        /// <summary>Marks reached (0..3).</summary>
        public int MarkTier(MarkDef m) { double n = MarkCount(m); int t = 0; while (t < m.At.Length && n >= m.At[t]) t++; return t; }
        /// <summary>Marks collected (0..3).</summary>
        public int MarkTaken(MarkDef m) { return (int)Told(State.marks, m.Id); }
        public int MarksReady { get { int n = 0; foreach (var m in Marks) n += Math.Max(0, MarkTier(m) - MarkTaken(m)); return n; } }
        public int MarksHave { get { int n = 0; foreach (var m in Marks) n += MarkTaken(m); return n; } }
        public static int MarksTotal { get { int n = 0; foreach (var m in Marks) n += m.At.Length; return n; } }

        /// <summary>Collects the next mark reached: its gems, once. Every mark of every one gives the title.</summary>
        public bool TakeMark(string id)
        {
            var m = Marks.Find(x => x.Id == id);
            if (m == null) return false;
            int taken = MarkTaken(m);
            if (taken >= MarkTier(m)) return false;
            Add(State.marks, id, 1);
            State.gems += Roster.MarkGems[taken];
            if (MarksHave >= MarksTotal) GiveTitle("Master of the Line");
            Stir();
            return true;
        }

        // ---- the wagons' own paint ----

        public bool OwnsPaint(string id) { return State.paints.Contains(id); }
        /// <summary>The paint this kind of wagon wears (null: the engine's livery, as before).</summary>
        public PaintDef CoatOf(string car) { var c = State.coats.Find(x => x.car == car); return c == null ? null : Roster.Paint(c.paint); }

        public bool BuyPaint(string id)
        {
            var p = Roster.Paint(id);
            if (p == null || OwnsPaint(id) || State.gems < p.Gems) return false;
            State.gems -= p.Gems;
            State.paints.Add(id);
            Stir();
            return true;
        }

        /// <summary>Paints every wagon of this kind ("" for the engine's livery again).</summary>
        public bool Repaint(string car, string paint)
        {
            paint = paint ?? "";
            var d = Roster.Car(car);
            if (d == null || car == "engine" || paint.Length > 0 && !OwnsPaint(paint)) return false;
            State.coats.RemoveAll(c => c.car == car);
            if (paint.Length > 0) State.coats.Add(new Coat { car = car, paint = paint });
            Stir();
            return true;
        }
    }
}
