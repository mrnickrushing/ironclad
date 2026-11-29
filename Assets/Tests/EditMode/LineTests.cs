using System.Collections.Generic;
using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The junctions: twice a leg the player throws the switch, and the branch taken changes the next miles.</summary>
    public class LineTests
    {
        static Railroad Quiet(params string[] wagons)
        {
            var s = Bench.New();
            s.State.upgrades.Add(new Rung { id = "slots", level = 6 });
            foreach (var id in wagons.Distinct()) if (!s.Built(id)) s.State.cars.Add(new Rung { id = id, level = 1 });
            s.State.train.Clear(); s.State.train.AddRange(wagons);
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        /// <summary>Ends the mile being rolled at once, with nobody left on the field.</summary>
        static void NextMile(Railroad s)
        {
            s.Run.queue.Clear(); s.Run.enemies.Clear();
            s.Run.mileTime = 1e6;
            s.Tick(0.1);
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
        }

        /// <summary>Rolls up to the first junction and takes this branch there.</summary>
        static Railroad Take(string branch, params string[] wagons)
        {
            var s = Quiet(wagons.Length == 0 ? new[] { "gatling" } : wagons);
            NextMile(s);
            Assert.AreEqual(2, s.Run.mile);
            s.Run.junction = new List<string> { Roster.MainLine, branch };
            Assert.IsTrue(s.Throw(1));
            NextMile(s);
            Assert.AreEqual(3, s.Run.mile);
            Assert.AreEqual(branch, s.OnBranch.Id);
            return s;
        }

        static void Arrive(Railroad s, string kind, int count)
        {
            for (int i = 0; i < count; i++) s.Run.queue.Add(kind);
            s.Run.spawnIn = 0; s.Run.spawnGap = 0.05;
            for (int i = 0; i < 20 && s.Run.queue.Count > 0; i++) s.Tick(0.1);
        }

        [Test]
        public void TheLineSplitsTwiceALegAndLeftAloneTheTrainStaysOnTheMainLine()
        {
            var s = Quiet("gatling");
            Assert.IsNull(s.Junction, "no junction on the first mile");
            NextMile(s);
            var j = s.Junction;
            Assert.IsNotNull(j, "a junction ahead on mile 2");
            Assert.AreEqual(Roster.MainLine, j[0], "the switch starts on the main line");
            Assert.AreEqual(3, j.Count);
            Assert.AreEqual(j.Count, j.Distinct().Count());
            foreach (var b in j.Skip(1)) CollectionAssert.Contains(s.Route.Branches, b, "the line's own branches");
            Assert.AreEqual(s.MileLength, s.JunctionIn, 0.2);
            bool changed = false; s.Stirred += () => changed = true;
            NextMile(s);
            Assert.IsNull(s.Junction);
            Assert.IsTrue(changed, "the interface hears that the junction is passed");
            Assert.AreEqual(Roster.MainLine, s.OnBranch.Id);
            Assert.AreEqual(0, s.State.junctions, "the main line is no branch taken");
            NextMile(s); NextMile(s); NextMile(s);
            Assert.AreEqual(6, s.Run.mile);
            Assert.IsNotNull(s.Junction, "and again at mile 6");
            Assert.IsFalse(s.Throw(9));
        }

        [Test]
        public void EachLineOffersItsOwnBranches()
        {
            for (int route = 0; route < Roster.Routes.Count; route++)
                for (int seed = 1; seed < 30; seed++)
                {
                    var s = Bench.New();
                    s.State.seed = (uint)(seed * 7919);
                    s.State.route = route; s.State.best[System.Math.Max(0, route - 1)] = 999;
                    for (int k = 1; k <= route; k++) s.State.best[k - 1] = 999;
                    s.StartRun();
                    Assert.AreEqual(route, s.Run.route);
                    NextMile(s);
                    foreach (var b in s.Junction.Skip(1)) CollectionAssert.Contains(Roster.Routes[route].Branches, b);
                }
            CollectionAssert.DoesNotContain(Roster.Routes.Find(r => r.Id == "salt").Branches, "cutting", "nowhere to hide on the salt flats");
            foreach (var r in Roster.Routes) foreach (var b in r.Branches) Assert.IsNotNull(Roster.Branch(b), b);
        }

        [Test]
        public void InTheCuttingRaidersComeOnlyAlongTheTrackAndTheMortarHoldsFire()
        {
            var s = Take("cutting", "gatling", "mortar");
            Arrive(s, "outrider", 6);
            Assert.Greater(s.Run.enemies.Count, 0);
            foreach (var e in s.Run.enemies) Assert.Less(System.Math.Abs(e.z), 1.5, "on the rails, not out to the side");
            int mortar = s.Run.cars.FindIndex(c => c.type == "mortar"), shots = 0;
            s.Fired += (car, x, z, crit) => { if (car == mortar) shots++; };
            s.Run.enemies.Clear();
            s.Run.enemies.Add(new EnemyState { id = 900, kind = "sledge", x = -40, z = 0.3, hp = 1e6, hpMax = 1e6, damage = 1, cooldown = 99, stun = 99 });
            for (int i = 0; i < 40; i++) s.Tick(0.25);
            Assert.AreEqual(0, shots);
        }

        [Test]
        public void OnTheTrestleRaidersHaveOneBankAndAWagonKnockedOutStaysOut()
        {
            var s = Take("trestle", "gatling", "cannon");
            Arrive(s, "outrider", 9);
            foreach (var e in s.Run.enemies) Assert.Greater(e.z, 0, "only from the far bank");
            var car = s.Run.cars[2];
            car.down = true; car.plating = car.platingMax * 0.6;
            s.Run.cards.Add(new Pick { card = "mend", rarity = 2 });
            s.Run.enemies.Clear();
            for (int i = 0; i < 10; i++) s.Tick(0.25);
            Assert.IsTrue(car.Out, "no coming back on the trestle");
            NextMile(s); NextMile(s);
            Assert.IsNull(s.OnBranch == null || s.OnBranch.Id != "trestle" ? null : s.OnBranch, "crossed");
            Assert.IsFalse(car.Out, "back in the fight once the trestle is crossed");
        }

        [Test]
        public void TheGradeIsLongerBusierAndPaysDouble()
        {
            var flat = Take(Roster.MainLine);
            var s = Take("grade");
            Assert.AreEqual(Roster.MileSeconds * 1.35, s.MileLength, 1e-9);
            s.Run.pressure = 1;
            Assert.Less(s.MileLength, Roster.MileSeconds * 1.35, "steam up, the climb is quicker");
            double steel = s.Run.steel;
            NextMile(s);
            Assert.AreEqual(Railroad.MileSteel(s.Route, 3) * s.SteelMult * 2, s.Run.steel - steel, 1e-6);
            // A mile of the climb brings more raiders than the same mile on the flat.
            var a = Quiet("gatling"); var b = Quiet("gatling");
            a.Run.mile = b.Run.mile = 9;
            b.Run.boostKind = "grade"; b.Run.boostMiles = 2;
            var fill = typeof(Railroad).GetMethod("FillQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            fill.Invoke(a, null); fill.Invoke(b, null);
            int threat(Railroad x) => x.Run.queue.Sum(k => Roster.Enemy(k).Threat);
            Assert.Greater(threat(b), threat(a) * 1.25);
            Assert.AreEqual(Roster.MileSeconds, flat.MileLength);
        }

        [Test]
        public void TheEndOfTheRunSaysWhatEachBranchPaid()
        {
            var s = Take("grade");
            NextMile(s); NextMile(s);
            Assert.IsNull(s.OnBranch, "the grade is two miles");
            double extra = (Railroad.MileSteel(s.Route, 3) + Railroad.MileSteel(s.Route, 4)) * s.SteelMult;
            Assert.AreEqual(extra, s.Run.branchSteel.Single(t => t.id == "grade").v, 1e-6, "the half of the grade's double pay the main line wouldn't have given");
            StringAssert.StartsWith("from the branches: Grade +", s.RoutePaid);
            StringAssert.StartsWith("Grade: +", s.RouteStory);

            var w = Take("water");
            StringAssert.Contains("Water Stop: mended the train", w.RouteStory);
            Assert.IsNull(w.RoutePaid, "a branch that pays nothing extra leaves the steel line alone");

            var main = Take(Roster.MainLine);
            Assert.IsNull(main.RouteStory);
            Assert.AreEqual("Main line all the way. The Grade pays double steel", main.RoutePaid);
            Assert.IsNull(Quiet("gatling").RoutePaid, "no junction passed yet: nothing to say");
        }

        [Test]
        public void TheWaterStopMendsEverythingAndRaidersWaitThere()
        {
            var s = Quiet("gatling");
            NextMile(s);
            s.Run.hull = s.Run.hullMax * 0.4; s.Run.cars[1].plating = 1; s.Run.cars[1].down = true; s.Run.pressure = 0.4;
            s.Run.junction = new List<string> { Roster.MainLine, "water" }; s.Throw(1);
            NextMile(s);
            Assert.AreEqual(s.Run.hullMax * 0.65, s.Run.hull, 1);
            Assert.IsFalse(s.Run.cars[1].Out);
            Assert.GreaterOrEqual(s.Run.pressure, 0.85);
            Assert.AreEqual(1, Roster.Branch("water").Miles);
        }

        [Test]
        public void TheGulchPaysDoubleAndHitsHarder()
        {
            var s = Take("gulch");
            Arrive(s, "outrider", 3);
            var e = s.Run.enemies[0];
            var plain = Take(Roster.MainLine);
            Arrive(plain, "outrider", 3);
            Assert.AreEqual(plain.Run.enemies[0].damage * 1.3, e.damage, 1e-9);
            double steel = s.Run.steel;
            NextMile(s);
            Assert.AreEqual(Railroad.MileSteel(s.Route, 3) * s.SteelMult * 2, s.Run.steel - steel, 1e-6);
            Assert.AreEqual(1, s.State.junctions);
        }

        [Test]
        public void TheFittersCampWorksOnTwoGunsAndTheTelegraphWidensTheNextJunction()
        {
            var s = Take("camp", "gatling", "cannon");
            Assert.AreEqual(2, s.Run.cars.Sum(c => c.field), "the fitters work on two guns");
            Assert.Less(s.Run.mileTime, 0, "the stop costs time");

            var t = Take("telegraph");
            Assert.IsTrue(t.Run.wired);
            NextMile(t); NextMile(t); NextMile(t);
            Assert.AreEqual(6, t.Run.mile);
            Assert.AreEqual(4, t.Junction.Count, "one branch more");
            CollectionAssert.DoesNotContain(t.Junction, "telegraph", "a leg doesn't offer a branch taken on it");
        }

        /// <summary>Rolls to the mile before the station and takes this ground for the boss there.</summary>
        static Railroad Ground(string arena, params string[] wagons)
        {
            var s = Quiet(wagons.Length == 0 ? new[] { "gatling" } : wagons);
            while (s.Run.mile < Roster.ArenaMile) NextMile(s);
            Assert.IsNotNull(s.Junction, "the line splits for the boss's ground");
            int at = s.Junction.IndexOf(arena);
            if (at < 0) { s.Run.junction = new List<string> { Roster.MainLine, arena }; at = 1; }
            Assert.IsTrue(s.Throw(at));
            NextMile(s);
            Assert.IsTrue(s.BossMile);
            Assert.AreEqual(arena, s.Arena.Id);
            return s;
        }

        static EnemyState RideOutBoss(Railroad s)
        {
            for (int i = 0; i < 30 && !s.Run.enemies.Exists(e => Roster.Enemy(e.kind).Boss); i++) s.Tick(0.1);
            return s.Run.enemies.Find(e => Roster.Enemy(e.kind).Boss);
        }

        [Test]
        public void TheMileBeforeEachStationOffersTheBosssGround()
        {
            var s = Quiet("gatling");
            while (s.Run.mile < Roster.ArenaMile) NextMile(s);
            var j = s.Junction;
            Assert.IsNotNull(j);
            Assert.AreEqual(Roster.MainLine, j[0]);
            Assert.AreEqual(3, j.Count);
            foreach (var b in j.Skip(1)) Assert.IsTrue(Roster.Branch(b).Arena, b + " is a boss's ground");
            foreach (var r in Roster.Routes) foreach (var b in r.Branches) Assert.IsFalse(Roster.Branch(b).Arena, "the line's own junctions never offer a boss's ground");
            NextMile(s);
            Assert.IsTrue(s.BossMile);
            Assert.IsNull(s.Arena, "left alone: the open main line");
        }

        [Test]
        public void InTheBoxCanyonTheBossComesAlongTheTrackAndTakesMore()
        {
            var s = Ground("boxcanyon", "gatling", "mortar");
            var b = RideOutBoss(s);
            Assert.IsNotNull(b);
            Assert.Less(System.Math.Abs(b.z), 1.5, "on the rails");
            double hp = b.hp;
            s.Run.enemies.ForEach(e => e.stun = 99);
            // The same blow on open ground and in the canyon.
            typeof(Railroad).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { b, 10.0, false });
            Assert.AreEqual(14, hp - b.hp, 1e-6, "+40% in the canyon");
        }

        [Test]
        public void AtTheFordRaidersWadeUpBesideTheTrainAndThePurseIsDoubled()
        {
            var s = Ground("ford", "gatling");
            var boss = RideOutBoss(s);
            Assert.Greater(boss.z, 0, "the boss holds the far bank");
            s.Run.enemies.Clear();
            Arrive(s, "outrider", 30);
            var near = s.Run.enemies.Where(e => e.z < 0).ToList();
            Assert.Greater(near.Count, 0);
            foreach (var e in near) Assert.Less(-e.z, Roster.SpawnRing * 0.5, "close in, out of the river");
            Assert.AreEqual(2, s.OnBranch.Steel);
        }

        [Test]
        public void TheDryLakeIsADuelForAnExtraSeal()
        {
            var plain = Quiet("gatling");
            while (plain.Run.mile < Roster.StationEvery) NextMile(plain);
            var b0 = RideOutBoss(plain);
            var s = Ground("drylake", "gatling");
            Assert.AreEqual(0, s.Run.queue.Count, "no riders");
            var b = RideOutBoss(s);
            Assert.AreEqual(1, s.Run.enemies.Count, "and no escort: it comes alone");
            Assert.AreEqual(b0.hpMax * 1.6, b.hpMax, b0.hpMax * 1e-6, "but 60% tougher");
            long seals = s.State.seals;
            typeof(Railroad).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { b, b.hp * 2, false });
            Assert.AreEqual(seals + 2, s.State.seals, "its own seal and one more");
            Assert.AreEqual(1, s.State.arenas);
        }

        [Test]
        public void MilesThroughTheGulchAreCounted()
        {
            var s = Take("gulch");
            NextMile(s); NextMile(s);
            Assert.AreEqual(2, s.State.gulchMiles);
            NextMile(s);
            Assert.AreEqual(2, s.State.gulchMiles, "not on the main line");
        }

        [Test]
        public void EveryBranchHasItsOwnSignDrawn()
        {
            string dir = null;
            foreach (var start in new[] { System.IO.Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
                for (var d = new System.IO.DirectoryInfo(start); d != null && dir == null; d = d.Parent)
                    if (System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "Assets", "Resources", "UI", "Ic"))) dir = System.IO.Path.Combine(d.FullName, "Assets", "Resources", "UI", "Ic");
            Assert.IsNotNull(dir, "Assets/Resources/UI/Ic not found");
            foreach (var b in Roster.Branches) Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(dir, b.Icon + ".png")), b.Id + ": " + b.Icon);
            Assert.AreEqual(Roster.Branches.Count, Roster.Branches.Select(b => b.Icon).Distinct().Count(), "no two branches share a sign");
        }

        [Test]
        public void AnOldSavesOfferOnTheLineIsLetGo()
        {
            var g = Waybill.New();
            var s = new Railroad(g); s.WallClock = () => 1_700_000_000;
            s.StartRun();
            g.run.choice = "fitter"; g.run.junction = null; g.run.leg = null; g.run.boostKind = "nonsense"; g.run.boostMiles = 2;
            g.Tidy();
            Assert.AreEqual("", g.run.choice);
            Assert.IsNotNull(g.run.junction);
            Assert.AreEqual("", g.run.boostKind);
        }
    }
}
