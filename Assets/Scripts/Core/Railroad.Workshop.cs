using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>What is kept between runs: steel, the workshop's upgrades, the wagons built and the order they are coupled in.</summary>
    public sealed partial class Railroad
    {
        public int UpgradeLevel(string id) { if (Trial) return 0; var u = State.upgrades.Find(x => x.id == id); return u == null ? 0 : u.level; }
        public int CarLevel(string id) { if (Trial) return id == "engine" ? 1 : TrialRunning.Rung; var c = State.cars.Find(x => x.id == id); return c == null ? 0 : c.level; }
        public bool Built(string id) { return CarLevel(id) > 0; }

        public double UpgradeCost(string id)
        {
            var d = Roster.Upgrade(id);
            return Math.Floor(d.Cost * Math.Pow(d.Growth, UpgradeLevel(id)));
        }
        public bool UpgradeMaxed(string id) { var d = Roster.Upgrade(id); return d.Max > 0 && UpgradeLevel(id) >= d.Max; }

        public bool BuyUpgrade(string id)
        {
            var d = Roster.Upgrade(id);
            if (d == null || UpgradeMaxed(id)) return false;
            double cost = UpgradeCost(id);
            if (State.steel < cost) return false;
            State.steel -= cost;
            var u = State.upgrades.Find(x => x.id == id);
            if (u == null) State.upgrades.Add(u = new Rung { id = id });
            u.level++;
            Stir();
            return true;
        }

        // ---- what the Baron's seals buy ----

        public int PerkLevel(string id) { if (Trial) return 0; var u = State.perks.Find(x => x.id == id); return u == null ? 0 : u.level; }
        public bool PerkMaxed(string id) { return PerkLevel(id) >= Roster.Perk(id).Max; }
        public int PerkCost(string id) { return Roster.Perk(id).Cost * (PerkLevel(id) + 1); }

        public bool BuyPerk(string id)
        {
            var d = Roster.Perk(id);
            if (d == null || PerkMaxed(id)) return false;
            int cost = PerkCost(id);
            if (State.seals < cost) return false;
            State.seals -= cost;
            var u = State.perks.Find(x => x.id == id);
            if (u == null) State.perks.Add(u = new Rung { id = id });
            u.level++;
            Stir();
            return true;
        }

        /// <summary>The best mile reached on any line.</summary>
        public int BestMile { get { int b = 0; foreach (int m in State.best) b = Math.Max(b, m); return b; } }

        /// <summary>Whether the plans for this wagon have turned up yet.</summary>
        public bool PlansFound(string id) { var d = Roster.Car(id); return d != null && BestMile >= d.Mile; }

        /// <summary>The wagon whose plans turn up next (null: every plan is found).</summary>
        public CarDef NextPlans
        {
            get
            {
                CarDef next = null;
                foreach (var d in Roster.Cars) if (d.Id != "engine" && !PlansFound(d.Id) && (next == null || d.Mile < next.Mile)) next = d;
                return next;
            }
        }

        /// <summary>Wagons whose plans are found but which haven't been built yet.</summary>
        public List<CarDef> Unbuilt { get { return Roster.Cars.FindAll(d => d.Id != "engine" && PlansFound(d.Id) && !Built(d.Id)); } }

        /// <summary>Steel for the next workshop level of a wagon (or to build the first one).</summary>
        public double CarCost(string id)
        {
            var d = Roster.Car(id);
            int lv = CarLevel(id);
            if (lv == 0) return d.Steel;
            return Math.Floor((Roster.CarCost + d.Steel * 0.25) * Math.Pow(Roster.CarGrowth, lv - 1));
        }

        /// <summary>Builds a wagon the first time, or raises its workshop level.</summary>
        public bool BuyCar(string id)
        {
            var d = Roster.Car(id);
            if (d == null) return false;
            if (!Built(id) && !PlansFound(id)) return false;
            double cost = CarCost(id);
            if (State.steel < cost) return false;
            State.steel -= cost;
            var c = State.cars.Find(x => x.id == id);
            if (c == null) { State.cars.Add(new Rung { id = id, level = 1 }); if (State.train.Count < Slots) State.train.Add(id); }
            else c.level++;
            Stir();
            return true;
        }

        /// <summary>How many wagons the engine can pull.</summary>
        public int Slots { get { return Math.Min(Roster.MaxSlots, Roster.StartSlots + UpgradeLevel("slots")); } }
        public int SpeedsOpen { get { return Math.Min(Roster.Speeds.Length, 1 + UpgradeLevel("speed")); } }

        public bool SetSpeed(int index)
        {
            if (index < 0 || index >= SpeedsOpen) return false;
            State.speed = index; Stir();
            return true;
        }

        /// <summary>Whether the train can be recoupled now: between runs, or standing at a station.</summary>
        public bool CanCouple { get { return State.run == null || State.run.phase != (int)Stage.Rolling; } }
        /// <summary>Whether the wagons may be moved, added or taken off now: not while rolling, and never in a trial.</summary>
        public bool CanRecouple { get { return CanCouple && !Trial; } }

        /// <summary>The wagons as they ride now (0 behind the engine): the run's own when one is under way (a trial's is
        /// its own fixed train, not the campaign's), otherwise the campaign train.</summary>
        public List<string> RideOrder
        {
            get
            {
                var r = State.run;
                if (r == null) return new List<string>(State.train);
                var list = new List<string>();
                for (int i = 1; i < r.cars.Count; i++) list.Add(r.cars[i].type);
                return list;
            }
        }

        /// <summary>Couples a built wagon on at the back. The same kind can ride more than once.</summary>
        public bool Couple(string id)
        {
            if (Trial) return false;
            if (!CanCouple || id == "engine" || !Built(id) || State.train.Count >= Slots) return false;
            State.train.Add(id);
            SyncRunTrain();
            Stir();
            return true;
        }

        /// <summary>Takes the wagon in this place off (0 is the one behind the engine). One always stays.</summary>
        public bool Uncouple(int place)
        {
            if (Trial) return false;
            if (!CanCouple || place < 0 || place >= State.train.Count || State.train.Count <= 1) return false;
            State.train.RemoveAt(place);
            if (State.run != null) State.run.cars.RemoveAt(place + 1);
            Stir();
            return true;
        }

        /// <summary>Moves a wagon to another place in the train.</summary>
        public bool Shunt(int from, int to)
        {
            if (Trial) return false;      // a trial's train is everyone's, in its own order
            if (!CanCouple || from < 0 || to < 0 || from >= State.train.Count || to >= State.train.Count || from == to) return false;
            string id = State.train[from];
            State.train.RemoveAt(from); State.train.Insert(to, id);
            if (State.run != null)
            {
                var c = State.run.cars[from + 1];
                State.run.cars.RemoveAt(from + 1); State.run.cars.Insert(to + 1, c);
            }
            Stir();
            return true;
        }

        /// <summary>At a station a newly coupled wagon joins the run with full plating.</summary>
        void SyncRunTrain()
        {
            var r = State.run;
            if (r == null) return;
            while (r.cars.Count - 1 < State.train.Count) r.cars.Add(NewCar(State.train[r.cars.Count - 1]));
        }

        // ---- the lines ----

        public bool RouteOpen(int index)
        {
            if (index <= 0) return index == 0;
            return index < Roster.Routes.Count && State.best[index - 1] >= Roster.Routes[index].Opens;
        }

        public bool ChooseRoute(int index)
        {
            if (State.run != null || !RouteOpen(index)) return false;
            State.route = index; Stir();
            return true;
        }

        // ---- the numbers a run is fought with ----

        int CardCount(string id) { int n = 0; if (State.run != null) foreach (var p in State.run.cards) if (p.card == id) n++; return n; }

        /// <summary>Puts every wagon's plating maximum right for the run's cards and its place (Iron Decoy thickens the
        /// last wagon), keeping how much of it is left.</summary>
        void RefreshPlating()
        {
            var r = State.run; if (r == null) return;
            double decoy = CardSum("decoy");
            for (int i = 1; i < r.cars.Count; i++)
            {
                var c = r.cars[i];
                double want = PlateOf(c) * (decoy > 0 && i == r.cars.Count - 1 ? 1 + decoy : 1);
                if (c.platingMax > 0 && Math.Abs(want - c.platingMax) > 1e-9) { c.plating = c.plating / c.platingMax * want; c.platingMax = want; }
            }
        }

        /// <summary>How many levels make a wagon look heavier (0..3: plating, brass, the works).</summary>
        public int CarTier(string id) { int lv = CarLevel(id), t = 0; foreach (int l in Roster.TierLevels) if (lv >= l) t++; return t; }

        double CardSum(string id)
        {
            double v = 0;
            if (State.run == null) return 0;
            var d = Roster.Card(id);
            foreach (var p in State.run.cards) if (p.card == id) v += d.Amount * Roster.Mult(d, p.rarity);
            return v;
        }

        public double DamageMult { get { return (1 + Roster.Upgrade("power").Step * UpgradeLevel("power")) * (1 + CardSum("damage")) * (1 + CardSum("glass")) * CharterMult; } }
        public double RateMult { get { return (1 + Roster.Upgrade("rate").Step * UpgradeLevel("rate")) * (1 + CardSum("rate")) * (State.run != null && State.run.surge > 0 ? 1 + CardSum("recharge") : 1); } }
        public double RangeMult { get { return 1 + CardSum("range"); } }
        public double CritChance { get { return Roster.CritBase + Roster.Upgrade("crit").Step * UpgradeLevel("crit") + CardSum("crit"); } }
        public double CritDamage { get { return Roster.CritDamageBase + Roster.Upgrade("critdmg").Step * UpgradeLevel("critdmg"); } }
        public double ScripMult { get { return (1 + Roster.Upgrade("scrip").Step * UpgradeLevel("scrip")) * (1 + CardSum("scrip")) * HotMult * (Signed != null ? Signed.Scrip : 1); } }
        public double SteelMult { get { return (1 + Roster.Upgrade("steel").Step * UpgradeLevel("steel")) * (1 + CardSum("steel")) * (Holds("ironclad.doubler") ? 2 : 1) * CharterMult * HotMult * (Signed != null ? Signed.Steel : 1); } }
        public double HullMax { get { return Roster.HullBase * (1 + Roster.Upgrade("hull").Step * UpgradeLevel("hull")) * (1 + CardSum("hull")) * Math.Pow(0.75, CardCount("glass")) * (Signed != null ? Signed.Hull : 1); } }
        public double PlateMax(string type) { return Roster.PlateBase * Roster.Car(type).Plating * (1 + Roster.Upgrade("plate").Step * UpgradeLevel("plate")) * (1 + CardSum("plate")); }
        public double HullMend { get { return Roster.Upgrade("mend").Step * UpgradeLevel("mend"); } }
        public double WhistleEvery { get { return Roster.WhistleCooldown - Roster.Upgrade("whistle").Step * UpgradeLevel("whistle") + (CardSum("recharge") > 0 ? 15 : 0); } }
        public double StartScrip { get { return Roster.StartScrip + Roster.Upgrade("start").Step * UpgradeLevel("start"); } }

        /// <summary>What one shot from this car does before crits, with its workshop and field levels.</summary>
        public double ShotDamage(CarState c)
        {
            return Roster.Car(c.type).Damage * Math.Pow(Roster.CarPower, CarLevel(c.type) - 1) * Math.Pow(Roster.FieldPower, c.field) * DamageMult * (c.type == "gatling" && CardSum("ricochet") > 0 ? 0.85 : 1) * Crossfire(c);
        }

        /// <summary>The Crossfire card: a Gatling and a Cannon coupled side by side each hit harder.</summary>
        double Crossfire(CarState c)
        {
            if (c.type != "gatling" && c.type != "cannon") return 1;
            double cross = CardSum("crossfire");
            if (cross <= 0) return 1;
            var cars = State.run.cars; int i = cars.IndexOf(c);
            string other = c.type == "gatling" ? "cannon" : "gatling";
            for (int k = i - 1; k <= i + 1; k += 2) if (i >= 0 && k >= 1 && k < cars.Count && cars[k].type == other && !cars[k].Out) return 1 + cross;
            return 1;
        }

        /// <summary>Scrip for the next field level of the car in this place of the run's train (0 is the engine).</summary>
        public double FieldCost(int car)
        {
            var r = State.run;
            if (r == null || car < 0 || car >= r.cars.Count) return 0;
            return Math.Floor(Roster.FieldCost * Math.Pow(Roster.FieldGrowth, r.cars[car].field));
        }

        /// <summary>Spends scrip on a car for the rest of this run: more damage from a gun, more of what a support wagon gives, and its plating made good.</summary>
        public bool FieldUpgrade(int car)
        {
            var r = State.run;
            if (r == null || r.phase == (int)Stage.Over || car < 0 || car >= r.cars.Count) return false;
            double cost = FieldCost(car);
            if (r.scrip < cost) return false;
            r.scrip -= cost;
            var c = r.cars[car];
            c.field++; if (Counted) State.fieldBuys++;
            if (c.platingMax > 0) { c.platingMax = PlateOf(c); c.plating = c.platingMax; c.down = false; RefreshPlating(); }      // and it is back in the fight
            Stir();
            return true;
        }

        /// <summary>A wagon's plating grows a little with each field level too.</summary>
        double PlateOf(CarState c) { return PlateMax(c.type) * (1 + 0.10 * c.field); }

        /// <summary>How much stronger a support wagon's gift is for its levels.</summary>
        double SupportMult(CarState c) { return 1 + 0.04 * (CarLevel(c.type) - 1) + 0.10 * c.field; }
    }
}
