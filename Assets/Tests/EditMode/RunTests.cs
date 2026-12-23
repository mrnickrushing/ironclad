using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    public class RunTests
    {
        static void Roll(Railroad s, double seconds) { for (double t = 0; t < seconds && s.Running; t += 0.5) s.Tick(0.5); }

        [Test]
        public void ANewGameSetsOffWithTheEngineAndAGatlingCar()
        {
            var s = Bench.New();
            Assert.IsTrue(s.StartRun());
            Assert.AreEqual(new[] { "engine", "gatling" }, s.Run.cars.Select(c => c.type).ToArray());
            Assert.AreEqual(s.HullMax, s.Run.hull);
            Assert.IsFalse(s.StartRun(), "one run at a time");
        }

        [Test]
        public void TheFirstMilesAreWonAndPaySteelWhenTheRunIsClosed()
        {
            var s = Bench.New();
            s.StartRun();
            Roll(s, Roster.MileSeconds * 3 + 2);
            Assert.GreaterOrEqual(s.Run.mile, 3);
            Assert.Greater(s.Run.kills, 5);
            Assert.Greater(s.Run.scrip, s.StartScrip);
            Assert.AreEqual(0, s.State.steel, "steel is banked when the run ends");
            s.Retire();
            double due = s.RunSteel;
            Assert.Greater(due, 0);
            Assert.IsFalse(s.CanRevive, "a run given up can't be revived");
            s.CloseRun();
            Assert.AreEqual(due, s.State.steel);
            Assert.IsNull(s.Run);
            Assert.AreEqual(1, s.State.runs);
        }

        [Test]
        public void AnUnimprovedTrainIsOverrunInTheEnd()
        {
            var s = Bench.New();
            s.StartRun();
            for (int i = 0; i < 4000 && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); }
            Assert.IsTrue(s.RunEnded);
            Assert.AreEqual(0, s.Run.hull);
            Assert.Greater(s.State.best[0], 3);
        }

        [Test]
        public void ARunPlaysTheSameAtAnyFrameRate()
        {
            var a = Bench.New(); var b = Bench.New();
            a.StartRun(); b.StartRun();
            for (int i = 0; i < 100; i++) a.Tick(0.5);
            for (int i = 0; i < 5000; i++) b.Tick(0.01);
            Assert.AreEqual(a.Run.kills, b.Run.kills);
            Assert.AreEqual(a.Run.scrip, b.Run.scrip, 1e-6);
        }

        [Test]
        public void ScripBuysFieldLevelsThatLastTheRun()
        {
            var s = Bench.New();
            s.StartRun();
            double before = s.ShotDamage(s.Run.cars[1]);
            Assert.IsTrue(s.FieldUpgrade(1));
            Assert.AreEqual(before * Roster.FieldPower, s.ShotDamage(s.Run.cars[1]), 1e-9);
            Assert.AreEqual(s.StartScrip - Roster.FieldCost, s.Run.scrip);
            s.Run.scrip = 0;
            Assert.IsFalse(s.FieldUpgrade(1));
        }

        static Railroad AtFirstStation()
        {
            var s = Bench.New();
            s.State.upgrades.Add(new Rung { id = "power", level = 60 });
            s.State.upgrades.Add(new Rung { id = "hull", level = 60 });
            s.StartRun();
            for (int i = 0; i < 2000 && !s.AtStation && !s.RunEnded; i++) s.Tick(0.5);
            Assert.IsTrue(s.AtStation, "a strong train reaches the first station: mile " + s.Run.mile + " t " + s.Run.mileTime + " ended " + s.RunEnded + " foes " + s.Run.enemies.Count + " queue " + s.Run.queue.Count + " boss " + s.Run.bossOut);
            return s;
        }

        [Test]
        public void TheTenthMileHasABossAndThenAStation()
        {
            var s = AtFirstStation();
            Assert.AreEqual(10, s.Run.mile);
            Assert.AreEqual(1, s.State.bosses);
            Assert.AreEqual(3, s.Run.offer.Count);
            Assert.AreEqual(3, s.Run.offer.Select(o => o.card).Distinct().Count());
            Assert.AreEqual(0, s.Run.enemies.Count);
            Assert.IsFalse(s.Depart(), "a card first");
            Assert.IsTrue(s.TakeCard(0));
            Assert.IsTrue(s.Depart());
            Assert.AreEqual(11, s.Run.mile);
            Assert.IsTrue(s.Running);
        }

        [Test]
        public void WagonsAreRecoupledAtAStationButNotOnTheMove()
        {
            var s = Bench.New();
            s.State.cars.Add(new Rung { id = "cannon", level = 1 });
            s.State.train.Add("cannon");
            s.State.upgrades.Add(new Rung { id = "power", level = 60 });
            s.StartRun();
            Assert.IsFalse(s.Shunt(0, 1), "not while rolling");
            for (int i = 0; i < 2000 && !s.AtStation; i++) s.Tick(0.5);
            s.Run.cars[1].field = 3;
            Assert.IsTrue(s.Shunt(0, 1));
            Assert.AreEqual(new[] { "cannon", "gatling" }, s.State.train.ToArray());
            Assert.AreEqual(new[] { "engine", "cannon", "gatling" }, s.Run.cars.Select(c => c.type).ToArray());
            Assert.AreEqual(3, s.Run.cars[2].field, "a wagon keeps its field levels when it is moved");
        }

        [Test]
        public void AWagonWithNoPlatingStopsFiringAndTheFittersBringItBack()
        {
            var s = Bench.New();
            s.State.cars.Add(new Rung { id = "repair", level = 1 });
            s.State.train.Add("repair");
            s.StartRun();
            var g = s.Run.cars[1];
            g.plating = 0; g.down = true;
            s.Tick(1);
            Assert.IsTrue(g.Out);
            for (int i = 0; i < 40 && g.Out; i++) s.Tick(0.5);
            Assert.IsFalse(g.Out, "back in the fight at a quarter plating");
        }

        [Test]
        public void TheWhistleThrowsRaidersBackAndThenNeedsToBuildSteam()
        {
            var s = Bench.New();
            s.StartRun();
            for (int i = 0; i < 400 && !s.Run.enemies.Any(e => System.Math.Abs(e.z) < 10); i++) s.Tick(0.1);
            var e0 = s.Run.enemies.First(e => System.Math.Abs(e.z) < 10);
            double z = System.Math.Abs(e0.z);
            Assert.IsTrue(s.Whistle());
            Assert.Greater(System.Math.Abs(e0.z), z);
            Assert.Greater(e0.stun, 0);
            Assert.IsFalse(s.Whistle());
            Assert.AreEqual(1, s.State.whistles);
        }

        [Test]
        public void ARunCanBeRevivedOnce()
        {
            var s = Bench.New();
            s.StartRun();
            for (int i = 0; i < 4000 && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); }
            Assert.IsTrue(s.CanRevive);
            Assert.IsFalse(s.Revive(true), "no gems");
            s.State.gems = 30;
            Assert.IsTrue(s.Revive(true));
            Assert.AreEqual(0, s.State.gems);
            Assert.IsTrue(s.Running);
            Assert.AreEqual(s.Run.hullMax * Roster.ReviveHull, s.Run.hull);
            for (int i = 0; i < 4000 && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); }
            Assert.IsFalse(s.CanRevive);
        }

        [Test]
        public void SteelBuysUpgradesAndWagonsOnceTheirPlansAreFound()
        {
            var s = Bench.New();
            s.State.steel = 1000;
            Assert.IsTrue(s.BuyUpgrade("power"));
            Assert.AreEqual(1000 - 15, s.State.steel);
            Assert.AreEqual(1.06, s.DamageMult, 1e-9);
            Assert.IsFalse(s.BuyCar("cannon"), "no plans yet");
            s.State.best[0] = 6;
            Assert.IsTrue(s.BuyCar("cannon"));
            Assert.AreEqual(new[] { "gatling", "cannon" }, s.State.train.ToArray(), "a new wagon is coupled on if there is room");
            Assert.IsTrue(s.BuyCar("cannon"));
            Assert.AreEqual(2, s.CarLevel("cannon"));
        }

        [Test]
        public void TheNextLineOpensAtItsMile()
        {
            var s = Bench.New();
            Assert.IsFalse(s.ChooseRoute(1));
            s.State.best[0] = Roster.Routes[1].Opens;
            Assert.IsTrue(s.ChooseRoute(1));
            s.StartRun();
            Assert.AreEqual("badlands", s.Route.Id);
        }

        [Test]
        public void TheDepotRateFollowsANewBestMile()
        {
            var s = new Railroad(Waybill.New());
            s.State.best[0] = 20;
            double at20 = s.DepotRate;
            Assert.AreEqual(at20, s.DepotRate, "asked again, the same answer");
            s.State.best[0] = 40;
            double at40 = s.DepotRate;
            Assert.Greater(at40, at20, "a longer best line pays the patrols more");
            double sum = 0;
            for (int m = 1; m <= 40; m++) sum += Railroad.MileSteel(Roster.Routes[0], m);
            Assert.AreEqual(at40 / at20, (sum / 40) / (SumTo(20) / 20), 1e-9, "the remembered rate is the sum it stands for");
        }

        static double SumTo(int miles) { double t = 0; for (int m = 1; m <= miles; m++) t += Railroad.MileSteel(Roster.Routes[0], m); return t; }

        [Test]
        public void TheDepotPaysForTimeAwayUpToItsCap()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New());
            s.WallClock = () => now;
            Assert.AreEqual(0, s.DepotSteel);
            s.State.best[0] = 20; s.State.depotAt = now;
            now += 3600;
            double hour = s.DepotSteel;
            Assert.Greater(hour, 0);
            now += 100 * 3600;
            Assert.AreEqual(System.Math.Floor(s.DepotRate * 8), s.DepotSteel);
            double got = s.CollectDepot();
            Assert.AreEqual(System.Math.Floor(s.DepotRate * 8), got, "no free double: collecting pays it once");
            Assert.AreEqual(0, s.DepotSteel);
            now += 3600;
            double before = s.State.steel, owed = s.DepotSteel;
            Assert.IsTrue(s.PrizeOffered(PrizeKind.DoubleDepot), "doubling is for an ad, on the first collect of the day too");
            Assert.IsTrue(s.PayPrize(PrizeKind.DoubleDepot));
            Assert.AreEqual(owed * 2, s.State.steel - before);
        }

        [Test]
        public void AdsPayTheirRewardOnceAndAreCountedByTheDay()
        {
            var s = Bench.New();
            Assert.IsFalse(s.PayPrize(PrizeKind.Revive));
            s.StartRun();
            for (int i = 0; i < 4000 && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); }
            double steel = s.RunSteel;
            Assert.IsTrue(s.PayPrize(PrizeKind.DoubleRun));
            Assert.AreEqual(steel * 2, s.RunSteel, 1);
            Assert.IsFalse(s.PayPrize(PrizeKind.DoubleRun));
            Assert.IsTrue(s.PayPrize(PrizeKind.Revive));
            Assert.AreEqual(Railroad.PrizesPerDay - 2, s.PrizesLeft);
        }

        [Test]
        public void ThePurchasesGrantOncePerTransaction()
        {
            var s = Bench.New();
            Assert.IsTrue(s.Fulfil("ironclad.starter", "t1"));
            Assert.AreEqual(250, s.State.gems);
            Assert.AreEqual(1500, s.State.steel);
            Assert.IsFalse(s.Fulfil("ironclad.starter", "t1"));
            Assert.IsTrue(s.Fulfil("ironclad.doubler", "t2"));
            Assert.AreEqual(2, s.SteelMult, 1e-9);
        }

        [Test]
        public void TurningTheClockBackOpensNoGiftAndKeepsTheExpedition()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New());
            s.WallClock = () => now;
            Assert.IsTrue(s.OpenParcel());
            s.State.expSeason = s.Season; s.State.expPoints = 42;
            now -= 40 * 86400;      // the date set back, past a season boundary
            Assert.IsFalse(s.ParcelWaiting);
            Assert.IsFalse(s.OpenParcel());
            Assert.AreEqual(0, s.StepsReady);
            now += 40 * 86400;      // and corrected
            Assert.AreEqual(42, s.ExpPoints, 1e-9);
            Assert.IsFalse(s.OpenParcel());
        }

        [Test]
        public void TheDailyGiftAndTasksPayOnceADay()
        {
            double now = 1_700_000_000;
            var s = new Railroad(Waybill.New());
            s.WallClock = () => now;
            Assert.IsTrue(s.OpenParcel());
            Assert.AreEqual(5, s.State.gems);
            Assert.IsFalse(s.OpenParcel());
            now += 3 * 86400;       // days missed lose nothing: the week just waits
            Assert.AreEqual(1, s.ParcelIndex);
            Assert.IsTrue(s.OpenParcel());
            Assert.Greater(s.State.steel, 0);

            Assert.IsFalse(s.CashOrder(0));
            s.Tick(0.1);
            Assert.AreEqual(3, Enumerable.Range(0, Railroad.TasksADay).Select(i => s.TaskAt(i).Id).Distinct().Count(), "three different tasks a day");
            s.State.kills += 250; s.State.miles += 30; s.State.cardsTaken += 2; s.State.whistles += 5; s.State.bosses += 2; s.State.runs += 3;
            s.State.crits += 200; s.State.fieldBuys += 30; s.State.carKills.Add(new Tally { id = "gatling", v = 500 });
            int gems = s.State.gems + s.TaskAt(0).Gems;
            Assert.IsTrue(s.CashOrder(0));
            Assert.IsFalse(s.CashOrder(0));
            Assert.AreEqual(gems, s.State.gems);
            string day1 = string.Join(",", Enumerable.Range(0, Railroad.TasksADay).Select(i => s.TaskAt(i).Id));
            now += 86400;
            Assert.AreEqual(0, s.OrderProgress(0), "a new day starts the count again");
            Assert.AreNotEqual(day1, string.Join(",", Enumerable.Range(0, Railroad.TasksADay).Select(i => s.TaskAt(i).Id)), "and sets other tasks");
        }

        [Test]
        public void TheDaysTasksDontRepeatInAPattern()
        {
            var s = Bench.New();
            s.State.best[0] = 60;
            foreach (var id in new[] { "cannon", "rifle", "flame", "mortar" }) s.State.cars.Add(new Rung { id = id, level = 1 });
            var sets = new System.Collections.Generic.HashSet<string>(); var seen = new System.Collections.Generic.HashSet<string>();
            for (long day = 20000; day < 20028; day++)
            {
                var t = s.OrdersFor(day);
                Assert.AreEqual(Railroad.TasksADay, t.Distinct().Count(), "three different tasks every day");
                Assert.LessOrEqual(t.Count(id => Railroad.Task(id).Car != null), 1, "at most one wagon's own task");
                sets.Add(string.Join(",", t.OrderBy(x => x))); foreach (var id in t) seen.Add(id);
                Assert.AreNotEqual(string.Join(",", t), string.Join(",", s.OrdersFor(day + 2)), "not the same as two days later");
            }
            Assert.GreaterOrEqual(sets.Count, 20, "four weeks bring at least twenty different sets");
            Assert.GreaterOrEqual(seen.Count, 12, "and most of the tasks there are");
            var fresh = Bench.New();
            Assert.IsFalse(fresh.OrdersFor(20000).Any(id => Railroad.Task(id).Strategy || Railroad.Task(id).Car == "cannon"), "nothing a new train can't do");
        }

        [Test]
        public void TheSaveSurvivesBeingWrittenWithAnEmptyRun()
        {
            var st = Waybill.New();
            st.run = new RunState();      // what JsonUtility makes of "no run"
            st.Tidy();
            Assert.IsNull(st.run);
        }
    }
}
