using System;
using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The corners: long trains, late lines, big numbers, limits by the day, and saves that come back odd.</summary>
    public class EdgeTests
    {
        static Railroad Strong(int power = 80)
        {
            var s = Bench.New();
            foreach (var id in new[] { "power", "hull", "plate" }) s.State.upgrades.Add(new Rung { id = id, level = power });
            return s;
        }

        static void Play(Railroad s, double seconds)
        {
            for (double t = 0; t < seconds && !s.RunEnded; t += 0.5) { s.Tick(0.5); if (s.AtStation) s.PassStation(); }
        }

        [Test]
        public void AFullTrainOfEveryWagonFightsWithoutTrouble()
        {
            // Six different lucks: a strong full train gets past mile 25 on nearly all of them, and nothing goes NaN.
            int far = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var s = Strong(120);
                s.State.seed = seed * 2654435761u;
                s.State.upgrades.Add(new Rung { id = "slots", level = 6 });
                s.State.train.Clear();
                foreach (var d in Roster.Cars.Where(c => c.Id != "engine").Take(8)) { s.State.cars.RemoveAll(c => c.id == d.Id); s.State.cars.Add(new Rung { id = d.Id, level = 3 }); s.State.train.Add(d.Id); }
                Assert.AreEqual(8, s.Slots);
                s.StartRun();
                Assert.AreEqual(9, s.Run.cars.Count);
                Play(s, 900);
                if (s.Run.mile >= 25) far++;
                Assert.IsFalse(double.IsNaN(s.Run.hull) || double.IsNaN(s.Run.scrip) || double.IsNaN(s.Run.steel));
                foreach (var c in s.Run.cars) Assert.IsFalse(double.IsNaN(c.plating));
                foreach (var e in s.Run.enemies) Assert.IsFalse(double.IsNaN(e.x) || double.IsNaN(e.z) || double.IsNaN(e.hp));
            }
            Assert.GreaterOrEqual(far, 5, "a full train of every wagon should reach mile 25 on nearly every seed");
        }

        [Test]
        public void EveryLineCanBeRun()
        {
            for (int route = 0; route < Roster.Routes.Count; route++)
            {
                var s = Strong(60 + (int)(Roster.Routes[route].Hp * 3));      // about as strong as a train that has earned the line
                for (int i = 0; i < route; i++) s.State.best[i] = 200;
                Assert.IsTrue(s.ChooseRoute(route), Roster.Routes[route].Id);
                s.StartRun();
                Play(s, 120);
                Assert.Greater(s.State.kills, 0, Roster.Routes[route].Id);
                if (!s.RunEnded) s.Retire();
                Assert.IsTrue(s.CloseRun());
                Assert.IsFalse(double.IsNaN(s.State.steel) || double.IsInfinity(s.State.steel));
            }
        }

        [Test]
        public void AVeryLongRunKeepsItsNumbersSane()
        {
            var s = Strong(400);
            s.StartRun();
            for (int i = 0; i < 30000 && !s.RunEnded && s.Run.mile < 150; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); for (int c = 0; c < s.Run.cars.Count; c++) s.FieldUpgrade(c); }
            Assert.GreaterOrEqual(s.Run.mile, 50, "phase " + s.Run.phase + " hull " + s.Run.hull + "/" + s.Run.hullMax + " mt " + s.Run.mileTime + " boss " + s.Run.bossKind + " left " + s.Run.bossLeft + " en " + string.Join(";", s.Run.enemies.Select(e => e.kind + ":" + (int)e.hp + "/" + (int)e.hpMax + "@" + (int)e.x + "," + (int)e.z + " w" + e.windup.ToString("0.0") + " s" + e.stun.ToString("0.0"))));
            Assert.IsFalse(double.IsInfinity(s.Run.scrip) || double.IsNaN(s.Run.scrip));
            Assert.IsFalse(double.IsInfinity(s.RunSteel) || double.IsNaN(s.RunSteel));
            Assert.LessOrEqual(s.Run.enemies.Count, Roster.MaxRaiders + 1, "raiders don't pile up without end");
            StringAssert.DoesNotContain("NaN", Readout.Count(s.RunSteel));
        }

        [Test]
        public void UncouplingAndCouplingAtAStationKeepsTheRunInStep()
        {
            var s = Strong(100);
            s.State.cars.Add(new Rung { id = "cannon", level = 1 });
            s.State.train.Add("cannon");
            s.StartRun();
            for (int i = 0; i < 2000 && !s.AtStation; i++) s.Tick(0.5);
            Assert.IsTrue(s.AtStation);
            s.TakeCard(0);
            Assert.IsTrue(s.Uncouple(0));
            Assert.AreEqual(new[] { "engine", "cannon" }, s.Run.cars.Select(c => c.type).ToArray());
            Assert.IsFalse(s.Uncouple(0), "one wagon always stays");
            Assert.IsTrue(s.Couple("gatling"));
            Assert.AreEqual(new[] { "engine", "cannon", "gatling" }, s.Run.cars.Select(c => c.type).ToArray());
            Assert.AreEqual(s.Run.cars[2].platingMax, s.Run.cars[2].plating);
            Assert.IsFalse(s.Couple("gatling"), "no room: two places");
            Assert.IsTrue(s.Depart());
            Play(s, 60);
            Assert.AreEqual(s.State.train.Count + 1, s.Run.cars.Count);
        }

        [Test]
        public void AGunWagonStandingOffIsShotBeforeARiderStillComing()
        {
            var s = Bench.New();
            s.StartRun();
            s.Run.queue.Clear();
            var far = new EnemyState { id = 900, kind = "gunwagon", x = -6, z = 8.5, hp = 400, hpMax = 400, damage = 1, cooldown = 9 };
            var near = new EnemyState { id = 901, kind = "sledge", x = -6, z = 6, hp = 400, hpMax = 400, damage = 1 };
            s.Run.enemies.Add(far); s.Run.enemies.Add(near);
            s.Tick(1);
            Assert.IsTrue(far.striking);
            Assert.Less(far.hp, 400, "the one already shooting at the train is fired on");
            Assert.AreEqual(400, near.hp, "before the one still walking in");
        }

        [Test]
        public void AFieldLevelPutsAKnockedOutWagonBackInTheFight()
        {
            var s = Bench.New();
            s.StartRun();
            var g = s.Run.cars[1];
            g.plating = 0; g.down = true;
            Assert.IsTrue(s.FieldUpgrade(1));
            Assert.IsFalse(g.Out);
            Assert.AreEqual(g.platingMax, g.plating);
        }

        [Test]
        public void PlansAreAnnouncedWhenTheirMileIsFirstReached()
        {
            var s = Strong(60);
            var found = new System.Collections.Generic.List<string>();
            s.Plans += d => found.Add(d.Id);
            Assert.AreEqual("cannon", s.NextPlans.Id);
            s.StartRun();
            Play(s, 22 * 13);
            CollectionAssert.Contains(found, "cannon");
            Assert.AreEqual(1, found.Count(f => f == "cannon"));
            CollectionAssert.Contains(s.Unbuilt.Select(d => d.Id).ToList(), "cannon");
        }

        [Test]
        public void TheFirstTimeAtAStationPaysGemsOnce()
        {
            var s = Strong(120);
            s.StartRun();
            Play(s, 22 * 11);
            Assert.AreEqual(Railroad.StationGems, s.State.gems);
            s.Retire(); s.CloseRun();
            s.StartRun();
            Play(s, 22 * 11);
            Assert.AreEqual(Railroad.StationGems, s.State.gems, "not again for the same station");
        }

        [Test]
        public void SealsComeFromTheBaronsCarriagesAndBuyPerks()
        {
            var s = Strong(120);
            s.StartRun();
            Play(s, 22 * 11);
            Assert.AreEqual(1, s.State.seals);
            Assert.AreEqual(1, s.Run.seals);
            Assert.IsFalse(s.BuyPerk("quarter"), "three seals");
            s.State.seals = 100;
            Assert.IsTrue(s.BuyPerk("quarter")); Assert.IsTrue(s.BuyPerk("quarter"));
            Assert.AreEqual(100 - 3 - 6, s.State.seals);
            Assert.IsTrue(s.BuyPerk("hand")); Assert.IsTrue(s.BuyPerk("flags")); Assert.IsTrue(s.BuyPerk("spare")); Assert.IsTrue(s.BuyPerk("patrol")); Assert.IsTrue(s.BuyPerk("wind"));
            s.Retire(); s.CloseRun();

            s.StartRun();
            Assert.IsTrue(s.Run.cars.All(c => c.field == 2), "the quartermaster's two levels");
            var g = s.Run.cars[1];
            g.plating = 0; g.down = true;
            for (int i = 0; i < 50; i++) { s.Tick(0.5); g.plating = System.Math.Min(g.plating, g.platingMax); }
            Assert.IsFalse(g.down, "spare plating brings it back");
            for (int i = 0; i < 2000 && !s.AtStation && !s.RunEnded; i++) s.Tick(0.5);
            Assert.AreEqual(4, s.Run.offer.Count, "an extra hand");
            Assert.IsTrue(s.AtStation);
            Assert.IsFalse(s.Run.cars.Exists(c => Roster.Car(c.type).Splash > 0), "no shell wagon on this train");
            for (int i = 0; i < 40; i++) { s.State.gems = 100; Assert.IsTrue(s.RerollCards()); Assert.IsFalse(s.Run.offer.Exists(p => p.card == "splash"), "no Grapeshot without shells"); }
            if (s.State.train.Count >= s.Slots) Assert.IsTrue(s.Uncouple(s.State.train.Count - 1));
            Assert.IsTrue(s.Couple(s.State.train[0]));
            Assert.AreEqual(2, s.Run.cars[s.Run.cars.Count - 1].field, "a wagon coupled on at a station gets the quartermaster's levels too");
            s.State.seals = 500;
            for (int i = 0; i < 40; i++) Assert.IsTrue(s.BuyPerk("patrol") || s.PerkMaxed("patrol"));
            Assert.AreEqual(10, s.PerkLevel("patrol"));
        }

        [Test]
        public void AnExpressRunSetsOffPartWayWithScripAndCards()
        {
            var s = Strong(200);
            s.State.express = true;
            Assert.AreEqual(1, s.ExpressMile, "not far enough yet");
            s.State.best[0] = 62;
            Assert.AreEqual(21, s.ExpressMile);
            s.StartRun();
            Assert.AreEqual(21, s.Run.mile);
            Assert.AreEqual(2, s.Run.cards.Count, "a card from each station passed");
            Assert.Greater(s.Run.scrip, 300);
            Assert.AreEqual(0, s.Run.steel, "the miles skipped pay nothing");
            Play(s, 30);
            Assert.GreaterOrEqual(s.Run.mile, 21);
            s.Retire(); s.CloseRun();
            s.State.express = false;
            s.StartRun();
            Assert.AreEqual(1, s.Run.mile);
        }

        [Test]
        public void TheStarterPackIsOfferedOnceAndNeverOnTheFirstDay()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New()); s.WallClock = () => now;
            s.State.testGroup = 10;    // the "later_day" way of the timing test (the other waits for the first boss)
            s.Tick(0.1); s.State.runs = 20;
            Assert.IsFalse(s.StarterDue, "not on the first day");
            now += 86400;
            Assert.IsTrue(s.StarterDue);
            s.StarterOffered();
            Assert.IsFalse(s.StarterDue, "once");
            var t = new Railroad(Waybill.New()); t.WallClock = () => now; t.State.testGroup = 10; t.Tick(0.1); t.State.runs = 20; now += 86400;
            t.Fulfil("ironclad.starter", "x");
            Assert.IsFalse(t.StarterDue, "not to someone who has it");
        }

        [Test]
        public void AdsStopAtTheDaysLimitAndComeBackTheNextDay()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New()); s.WallClock = () => now;
            s.State.best[0] = 30; s.State.depotAt = now - 3600;
            int given = 0;
            for (int i = 0; i < 20; i++) { s.State.depotAt = now - 3600; if (s.PayPrize(PrizeKind.DoubleDepot)) given++; }
            Assert.AreEqual(Railroad.PrizesPerDay, given);
            Assert.AreEqual(0, s.PrizesLeft);
            now += 86400; s.State.depotAt = now - 3600;
            Assert.AreEqual(Railroad.PrizesPerDay, s.PrizesLeft);
            Assert.IsTrue(s.PayPrize(PrizeKind.DoubleDepot));
        }

        [Test]
        public void TheConductorsPassIsKnownToTheRules()
        {
            var s = Bench.New();
            Assert.IsFalse(s.SkipsAds);
            s.Fulfil("ironclad.pass", "t");
            Assert.IsTrue(s.SkipsAds);
            s.Fulfil("ironclad.depot", "t2");
            Assert.AreEqual((Roster.DepotHours + 4) * 3600, s.DepotCap);
        }

        [Test]
        public void ADamagedSaveIsMadePlayable()
        {
            var st = new Waybill { train = null, cars = null, upgrades = null, best = null, holdings = null, route = 99, speed = 99, seed = 0 };
            st.Tidy();
            var s = new Railroad(st);
            Assert.AreEqual(new[] { "gatling" }, st.train.ToArray());
            Assert.AreEqual(0, st.route, "a line that isn't open is never left chosen");
            Assert.IsTrue(s.StartRun());

            // A run whose train no longer matches what is built (a wagon kind taken out of the game).
            var st2 = Waybill.New();
            st2.run = new RunState(); st2.run.cars.Add(new CarState { type = "engine" }); st2.run.cars.Add(new CarState { type = "nosuchwagon" });
            st2.train.Add("nosuchwagon");
            st2.Tidy();
            Assert.IsFalse(st2.train.Contains("nosuchwagon"));
            Assert.IsTrue(st2.run == null || st2.run.cars.All(c => Roster.Car(c.type) != null));
        }

        [Test]
        public void SpeedOnlyChangesHowFastTheSameRunPlays()
        {
            var a = Bench.New(); var b = Bench.New();
            b.State.upgrades.Add(new Rung { id = "speed", level = 3 });
            Assert.IsTrue(b.SetSpeed(3));
            Assert.IsFalse(a.SetSpeed(1), "not built yet");
            a.StartRun(); b.StartRun();
            for (int i = 0; i < 300; i++) a.Tick(0.2);
            for (int i = 0; i < 100; i++) b.Tick(0.2);
            Assert.AreEqual(a.Run.kills, b.Run.kills);
            Assert.AreEqual(a.Run.mile, b.Run.mile);
        }

        [Test]
        public void RemindersAreFewAndNeverAtNight()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New()); s.WallClock = () => now;
            s.State.best[0] = 20; s.State.depotAt = now;
            var plan = s.NudgePlan();
            Assert.LessOrEqual(plan.Count, 2);
            foreach (var r in plan)
            {
                double local = ((now + s.UtcOffset + r.In) % 86400 + 86400) % 86400;
                Assert.IsTrue(local >= 8 * 3600 - 1 && local < 22 * 3600, r.Title + " at " + local / 3600);
            }
        }

        [Test]
        public void MoneyReadsWellAtEverySize()
        {
            Assert.AreEqual("999", Readout.Count(999.9));
            Assert.AreEqual("1K", Readout.Count(1000));
            Assert.AreEqual("15.6M", Readout.Count(15_600_000));
            Assert.AreEqual("0", Readout.Count(double.NaN));
            StringAssert.IsMatch("^[0-9.]+[a-z]{2}$", Readout.Count(1e30));
        }
    }
}
