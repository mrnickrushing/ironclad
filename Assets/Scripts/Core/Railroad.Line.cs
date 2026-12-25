using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>What a branch puts at stake: the wagons most at risk there (car indices) and a line about it.</summary>
    public sealed class Outlook
    {
        public List<int> AtRisk = new List<int>();
        public string Note;
    }

    /// <summary>
    /// Laying the line. Twice on every leg the track splits at a junction (Content.JunctionMiles), and once more on the mile before the station for the boss's ground (Content.ArenaMile): while the train rolls
    /// up to it the player throws the switch, and the branch taken changes how the next miles are fought: rock walls
    /// that keep raiders to the track, a trestle with one bank, a climb that pays double, a water stop with an ambush.
    /// Left alone the switch stays on the main line. Which branches turn up depends on the line (RouteDef.Branches).
    /// </summary>
    public sealed partial class Railroad
    {
        /// <summary>The branch being rolled (null: the main line or none).</summary>
        public BranchDef OnBranch { get { var r = State.run; return r == null || r.boostMiles <= 0 ? null : Roster.Branch(r.boostKind); } }
        bool On(string id) { var r = State.run; return r != null && r.boostMiles > 0 && r.boostKind == id; }

        /// <summary>The junction the train is rolling up to: the branches on offer, the main line first (null: none).</summary>
        public List<string> Junction { get { var r = State.run; return r == null || r.junction.Count == 0 || !Running ? null : r.junction; } }

        /// <summary>The branch the switch is thrown to.</summary>
        public string SwitchedTo { get { var r = State.run; return r == null || r.junction.Count == 0 ? null : r.junction[Math.Min(r.switchTo, r.junction.Count - 1)]; } }

        /// <summary>Seconds until the train reaches the junction and takes whichever branch the switch is thrown to.</summary>
        public double JunctionIn { get { var r = State.run; return r == null ? 0 : Math.Max(0, MileLength - r.mileTime); } }

        /// <summary>Throws the switch to one of the junction's branches. It can be thrown again until the train is there.</summary>
        public bool Throw(int branch)
        {
            var r = State.run;
            if (Junction == null || branch < 0 || branch >= r.junction.Count) return false;
            if (r.switchTo == branch) return true;
            r.switchTo = branch;
            Stir();
            return true;
        }

        /// <summary>How long the mile being rolled takes: a climb takes longer, less so with the steam up.</summary>
        public double MileLength
        {
            get
            {
                var b = OnBranch;
                if (b == null || b.Length == 1) return Roster.MileSeconds;
                return Roster.MileSeconds * (1 + (b.Length - 1) * (1 - 0.7 * SteamUp));
            }
        }

        /// <summary>The junction for the mile now starting, if it is one of the leg's junction miles.</summary>
        void OfferJunction()
        {
            var r = State.run;
            r.junction.Clear(); r.switchTo = 0;
            int m = r.mile % Roster.StationEvery;
            bool arena = m == Roster.ArenaMile;      // the line splits for the boss's ground
            if ((!arena && Array.IndexOf(Roster.JunctionMiles, m) < 0) || r.trial) return;
            var pool = new List<string>();
            if (arena) { foreach (var b in Roster.Branches) if (b.Arena) pool.Add(b.Id); }
            else pool.AddRange(Route.Branches ?? new string[0]);
            pool.RemoveAll(id => Roster.Branch(id) == null || r.leg.Contains(id));      // a leg doesn't offer the same branch twice
            r.junction.Add(Roster.MainLine);
            int want = r.wired ? 3 : 2;
            r.wired = false;
            // At Christmas the Snowbound Pass is on offer at every junction until it is taken on the leg.
            bool snow = !arena && YuleSeason && !r.leg.Contains("snowbound");
            if (snow) want--;
            while (r.junction.Count <= want && pool.Count > 0)
            {
                int k = (int)(Roll() * pool.Count);
                r.junction.Add(pool[k]); pool.RemoveAt(k);
            }
            if (snow) r.junction.Add("snowbound");
            Stir();
        }

        /// <summary>The train reaches the junction: it takes the branch the switch is thrown to.</summary>
        void TakeBranch()
        {
            var r = State.run;
            string id = SwitchedTo;
            r.junction.Clear(); r.switchTo = 0;
            Stir();        // the switch is passed: the interface lets go of the junction, even left on the main line
            var b = Roster.Branch(id);
            if (b == null) return;
            r.junctionsPassed++;
            if (id != Roster.MainLine) Add(r.rode, id, 1);
            r.leg.Add(id);
            r.boostKind = id; r.boostMiles = b.Miles;
            Note("branch:" + id);
            if (id == Roster.MainLine) return;
            State.choicesTaken++; State.junctions++;
            switch (id)
            {
                case "water":
                    r.hull = Math.Min(r.hullMax, r.hull + r.hullMax * 0.25);
                    foreach (var c in r.cars) if (c.platingMax > 0) { c.plating = c.platingMax; c.down = false; }
                    r.pressure = Math.Max(r.pressure, 0.85);
                    break;
                case "camp":
                    {
                        var guns = new List<CarState>();
                        foreach (var c in r.cars) if (!Roster.Car(c.type).Support) guns.Add(c);
                        for (int k = 0; k < 2 && guns.Count > 0; k++) { int g = (int)(Roll() * guns.Count); guns[g].field++; guns.RemoveAt(g); }
                    }
                    break;
                case "telegraph":
                    r.wired = true;
                    break;
                case "freight":
                    r.freightLeft = Roster.FreightSeconds;
                    if (r.steamLeft > 0) HaulFreight();      // full steam already up: the freight is hauled out at once
                    break;
                case "spur":
                    {
                        int k = Battered();
                        if (k > 0) { var c = r.cars[k]; c.plating = c.platingMax; c.down = false; }
                    }
                    break;
            }
            BranchTaken?.Invoke(b);
        }

        /// <summary>Books what a branch paid over the main line (amount is the pay with the branch's multiplier in it).</summary>
        void BranchPaid(List<Tally> list, double amount, double mult)
        {
            var r = State.run;
            if (mult > 1 && r.boostMiles > 0 && amount > 0) Add(list, r.boostKind, amount * (1 - 1 / mult));
        }

        /// <summary>A branch's name for a sentence: "Gulch", "Water Stop", "Fitters' Camp".</summary>
        public static string BranchName(BranchDef b)
        {
            string n = b.Name.StartsWith("THE ") ? b.Name.Substring(4) : b.Name;
            var words = n.ToLowerInvariant().Split(' ');
            for (int i = 0; i < words.Length; i++) if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        static double Booked(List<Tally> list, string id) { var t = list.Find(x => x.id == id); return t == null ? 0 : t.v; }

        /// <summary>One line for the end of the run under the steel: what the branches paid over the main line, or, if the
        /// run stayed on the main line through its junctions, the best-paying branch it passed up. Null: nothing to say.</summary>
        public string RoutePaid
        {
            get
            {
                var r = State.run;
                if (r == null || r.trial) return null;
                double k = r.doubled ? 2 : 1;
                var paid = new List<Tally>(r.branchSteel.FindAll(t => Math.Floor(t.v * k) >= 1 && Roster.Branch(t.id) != null));
                if (paid.Count > 0)
                {
                    paid.Sort((a, b) => b.v.CompareTo(a.v));
                    var parts = new List<string>();
                    for (int i = 0; i < paid.Count && i < 3; i++) parts.Add(BranchName(Roster.Branch(paid[i].id)) + " +" + Readout.Count(Math.Floor(paid[i].v * k)));
                    return "from the branches: " + string.Join("  ·  ", parts);
                }
                if (r.rode.Count > 0 || r.junctionsPassed == 0) return null;
                BranchDef best = null;
                foreach (var id in Route.Branches ?? new string[0]) { var b = Roster.Branch(id); if (b != null && b.Steel > 1 && (best == null || b.Steel > best.Steel)) best = b; }
                if (best == null) return null;
                return "Main line all the way. The " + BranchName(best) + " pays " + (best.Steel >= 2 ? "double" : "+" + Math.Round((best.Steel - 1) * 100) + "%") + " steel";
            }
        }

        /// <summary>The route the run took, branch by branch, for the WHY? card: "Gulch: +210 steel, +90 scrip  ·  Water Stop:
        /// mended the train". Null if no branch was ridden.</summary>
        public string RouteStory
        {
            get
            {
                var r = State.run;
                if (r == null || r.rode.Count == 0) return null;
                double k = r.doubled ? 2 : 1;
                var parts = new List<string>();
                foreach (var t in r.rode)
                {
                    var b = Roster.Branch(t.id); if (b == null) continue;
                    int times = (int)t.v;
                    double steel = Math.Floor(Booked(r.branchSteel, t.id) * k), scrip = Math.Floor(Booked(r.branchScrip, t.id));
                    var what = new List<string>();
                    if (steel >= 1) what.Add("+" + Readout.Count(steel) + " steel");
                    if (scrip >= 1) what.Add("+" + Readout.Count(scrip) + " scrip");
                    if (what.Count == 0)
                    {
                        if (t.id == "water") what.Add("mended the train");
                        else if (t.id == "camp") what.Add("+" + 2 * times + " field levels");
                        else if (t.id == "spur") what.Add("mended a wagon");
                        else if (b.Arena) what.Add("fought the boss there");
                        else what.Add("rode it");
                    }
                    parts.Add(BranchName(b) + (times > 1 ? " x" + times : "") + ": " + string.Join(", ", what));
                }
                return parts.Count == 0 ? null : string.Join("  ·  ", parts);
            }
        }

        // ---- what a branch puts at stake ----

        /// <summary>The wagon with the least of its plating left (car index; the rearmost of equals), or -1 with no wagons.</summary>
        int Battered()
        {
            var r = State.run; int at = -1; double worst = 2;
            for (int i = 1; i < r.cars.Count; i++)
            {
                var c = r.cars[i]; if (c.platingMax <= 0) continue;
                double share = c.Out ? -1 : c.plating / c.platingMax;
                if (share <= worst) { worst = share; at = i; }
            }
            return at;
        }

        /// <summary>
        /// What a branch on offer puts at stake, shown on its switch before it is thrown: the wagons most at risk there
        /// (car indices) and one line about them or about what can be won. Null outside a run.
        /// </summary>
        public Outlook OutlookOf(string id)
        {
            var r = State.run; var b = Roster.Branch(id);
            if (r == null || b == null) return null;
            var o = new Outlook();
            int last = r.cars.Count - 1, weak = Battered();
            string Name(int car) { return Roster.Car(r.cars[car].type).Name; }
            switch (id)
            {
                case "freight":
                    if (last >= 1) o.AtRisk.Add(last);
                    if (last >= 2) o.AtRisk.Insert(0, last - 1);
                    o.Note = "Full steam in " + Roster.FreightSeconds + " s hauls the freight: +1 level, every gun";
                    break;
                case "spur":
                    o.Note = weak > 0 && r.cars[weak].plating < r.cars[weak].platingMax ? "The crane mends the " + Name(weak) : "Every wagon is sound: nothing to mend";
                    break;
                case "cutting":
                    if (last >= 1) { o.AtRisk.Add(1); if (last > 1) o.AtRisk.Add(last); }
                    o.Note = "Raiders come along the track, at both ends";
                    break;
                case "boxcanyon":
                    if (last >= 1) o.AtRisk.Add(1);
                    o.Note = "The boss comes from ahead, at the front wagon";
                    break;
                case "trestle": case "grade": case "gulch": case "ford": case "snowbound":
                    if (weak > 0) o.AtRisk.Add(weak);
                    if (weak > 0) o.Note = "Most at risk: the " + Name(weak) + (id == "trestle" ? ", and knocked out up there it stays out" : "");
                    break;
            }
            return o;
        }

        /// <summary>A branch has been crossed: a wagon knocked out on the trestle can come back now.</summary>
        void LeaveBranch(string id)
        {
            if (id == "freight") LoseFreight();      // the siding is behind: the freight goal ends with it
            if (id != "trestle") return;
            foreach (var c in State.run.cars) if (c.down && c.platingMax > 0 && c.plating >= c.platingMax * 0.25) { c.down = false; Stir(); }
        }

        /// <summary>Raiders and their pay on the branch being rolled.</summary>
        double BranchThreat { get { var b = OnBranch; return b == null ? 1 : b.Threat; } }
        double BranchHit { get { var b = OnBranch; return b == null ? 1 : b.Hit; } }
        double BranchSteel { get { var b = OnBranch; return b == null ? 1 : b.Steel; } }
        double BranchScrip { get { var b = OnBranch; return b == null ? 1 : b.Scrip; } }

        /// <summary>True on ground where raiders can only come along the track and the mortar can't fire.</summary>
        bool Walled { get { return On("cutting") || On("boxcanyon"); } }
        /// <summary>The boss's ground being fought on (null: none).</summary>
        public BranchDef Arena { get { var b = OnBranch; return b != null && b.Arena ? b : null; } }
    }
}
