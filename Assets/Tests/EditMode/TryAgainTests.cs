using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>Trying again with a plan: the boss-mile rematch, the debrief's experiment, junctions that change the next
    /// mile (the freight siding's full steam, the repair spur) and what each branch puts at risk.</summary>
    public class TryAgainTests
    {
        static Railroad Quiet(params string[] wagons)
        {
            var s = Bench.New();
            foreach (var id in wagons.Distinct()) if (!s.Built(id)) s.State.cars.Add(new Rung { id = id, level = 1 });
            s.State.upgrades.Add(new Rung { id = "slots", level = 6 });      // room for the whole train
            s.State.train.Clear(); s.State.train.AddRange(wagons);
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        static void NextMile(Railroad s)
        {
            s.Run.queue.Clear(); s.Run.enemies.Clear();
            s.Run.mileTime = 1e6;
            s.Tick(0.1);
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
        }

        static void Call(Railroad s, string method) { typeof(Railroad).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(s, null); }

        static EnemyState RideOutBoss(Railroad s)
        {
            for (int i = 0; i < 60 && !s.Run.enemies.Exists(e => e.hp > 0 && Roster.Enemy(e.kind).Boss); i++) s.Tick(0.1);
            return s.Run.enemies.Find(e => e.hp > 0 && Roster.Enemy(e.kind).Boss);
        }

        /// <summary>A run that reaches the first boss's mile with some field levels and scrip, and is lost to the boss.</summary>
        static Railroad LostToTheBoss()
        {
            var s = Quiet("gatling", "supply", "cannon");
            while (s.Run.mile < Roster.StationEvery) NextMile(s);
            Assert.IsTrue(s.BossMile);
            Assert.AreEqual(s.Run.cars.Count, s.Run.bossField.Count, "the train is noted as it rolls into the boss's mile");
            Assert.GreaterOrEqual(s.Run.bossScrip, 0);
            var boss = RideOutBoss(s);
            Assert.IsNotNull(boss);
            Assert.GreaterOrEqual(s.Run.hullAtBoss, 0, "the hull is noted when the boss rides in");
            s.Run.cars[3].dealt = 500; s.Run.cars[1].dealt = 100;      // the cannon did the most
            s.Run.hull = 0;
            Call(s, "EndRun");
            Assert.IsTrue(s.RunEnded);
            return s;
        }

        [Test]
        public void ABossMileLostCanBeFoughtAgainForNothingButTheLesson()
        {
            var s = LostToTheBoss();
            Assert.IsTrue(s.CanRematch);
            double steel = s.State.steel + s.RunSteel; int seals = s.State.seals; long bosses = s.State.bosses, kills = s.State.kills, runs = s.State.runs;
            int best = s.State.best[0]; double exp = s.State.expPoints;
            var train = new List<string>(s.State.train);
            double scrip = s.Run.bossScrip;
            Assert.IsTrue(s.StartRematch());
            Assert.AreEqual(steel, s.State.steel, "the lost run's steel is banked as always");
            Assert.AreEqual(runs + 1, s.State.runs);
            Assert.IsTrue(s.Practice);
            Assert.IsTrue(s.AtStation, "it stands at the station before the boss's mile");
            Assert.AreEqual(Roster.StationEvery - 1, s.Run.mile);
            Assert.AreEqual(scrip, s.Run.scrip);
            CollectionAssert.AreEqual(train, s.State.train);
            Assert.AreEqual(s.Run.hullMax, s.Run.hull, 1e-9, "the hull it set off from the depot with");

            // Two suggestions: the hardest hitter up front, and how to take this boss.
            var sw = s.RematchSwap;
            Assert.IsNotNull(sw);
            Assert.AreEqual(2, sw.A + sw.B, "the cannon (third place) and the first place");
            Assert.IsNotEmpty(Railroad.BossPlan(s.Run.bossKind));
            Assert.IsTrue(s.TakeRematchSwap());
            Assert.AreEqual("cannon", s.State.train[0]);
            Assert.AreEqual("cannon", s.Run.cars[1].type);
            Assert.IsNull(s.RematchSwap, "done");

            // The ground can be changed.
            Assert.IsTrue(s.ChooseRematchGround("drylake"));
            Assert.AreEqual("drylake", s.RematchGround);
            Assert.IsFalse(s.ChooseRematchGround("gulch"), "only the boss's grounds");

            // Off it goes, into the boss's mile, and brings the boss down.
            Assert.IsTrue(s.Depart());
            Assert.IsTrue(s.BossMile);
            Assert.AreEqual("drylake", s.Arena.Id);
            var boss = RideOutBoss(s);
            Assert.IsNotNull(boss);
            boss.hp = 0.001;
            for (int i = 0; i < 3000 && !s.RunEnded; i++) { s.Tick(0.1); s.Run.queue.Clear(); }
            Assert.IsTrue(s.RunEnded, "through the boss's mile, the practice is over");
            Assert.IsTrue(s.RematchWon);
            Assert.IsFalse(s.CanRevive);
            Assert.IsFalse(s.CanRematch, "a practice isn't rematched from its end screen: AGAIN does that");
            var rows = s.RematchResult;
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("beaten", rows[0].Now);
            Assert.AreEqual(1, rows[0].Better);

            Assert.AreEqual(seals, s.State.seals, "no seal");
            Assert.AreEqual(bosses, s.State.bosses);
            Assert.AreEqual(kills, s.State.kills);
            Assert.AreEqual(best, s.State.best[0]);
            Assert.AreEqual(exp, s.State.expPoints, 1e-9);

            // Again, then done.
            Assert.IsTrue(s.RematchAgain());
            Assert.IsTrue(s.AtStation);
            Assert.AreEqual(2, s.State.rematch.tries);
            Assert.AreEqual(0, s.State.rematch.last.bossLeft, "the last practice is what the next is compared with");
            Assert.AreEqual("drylake", s.RematchGround, "the ground chosen stays");
            Assert.IsTrue(s.Depart());
            s.Run.hull = 0; Call(s, "EndRun");
            Assert.IsTrue(s.CloseRun());
            Assert.IsNull(s.Run);
            Assert.AreEqual(0, s.State.rematch.mile);
            Assert.AreEqual(steel, s.State.steel, "a practice pays nothing");
            Assert.AreEqual(runs + 1, s.State.runs);
        }

        [Test]
        public void OnlyALostBossMileIsOfferedAgain()
        {
            var s = Quiet("gatling");
            NextMile(s); NextMile(s);
            s.Run.hull = 0; Call(s, "EndRun");
            Assert.IsFalse(s.CanRematch, "not a boss mile");
            Assert.IsFalse(s.StartRematch());

            var t = LostToTheBoss();
            t.Retire();
            Assert.IsTrue(t.CanRematch, "lost, not given up");
            var u = Quiet("gatling");
            while (u.Run.mile < Roster.StationEvery) NextMile(u);
            RideOutBoss(u);
            Assert.IsTrue(u.Retire());
            Assert.IsFalse(u.CanRematch, "a run given up isn't offered a rematch");
        }

        [Test]
        public void TheDebriefsSwapCanBeTriedOnTheNextRunAndTheTwoCompared()
        {
            var s = Quiet("gatling", "supply", "cannon", "armour");
            s.State.cars.Find(c => c.id == "armour").level = 5;
            for (int i = 0; i < 4; i++) NextMile(s);
            s.Run.firstOut = 4; s.Run.firstOutType = "armour";     // pretend the back went first...
            s.Run.cars[3].platingMax = 9999;                        // ...while the cannon is the toughest
            s.Run.hull = 0; Call(s, "EndRun");
            var sw = s.ExperimentSwap;
            Assert.IsNotNull(sw);
            Assert.AreEqual(new[] { 2, 3 }, new[] { System.Math.Min(sw.A, sw.B), System.Math.Max(sw.A, sw.B) });
            StringAssert.Contains("Cannon", sw.Why);
            Assert.IsTrue(s.TryExperiment());
            CollectionAssert.AreEqual(new[] { "gatling", "supply", "armour", "cannon" }, s.State.train);
            Assert.IsTrue(s.Running, "and off again");
            Assert.IsTrue(s.State.experiment.on);
            Assert.AreEqual(5, s.State.experiment.before.mile);
            Assert.IsNull(s.ExperimentResult, "not until it ends");

            for (int i = 0; i < 6; i++) NextMile(s);
            s.Run.hull = 0; Call(s, "EndRun");
            var rows = s.ExperimentResult;
            Assert.AreEqual(2, rows.Count, "neither run met a boss: no hull row");
            Assert.AreEqual("Wagons still fighting at the end", rows[1].Label);
            Assert.AreEqual("5", rows[0].Before); Assert.AreEqual("7", rows[0].Now); Assert.AreEqual(1, rows[0].Better);
            s.State.experiment.before.hullAtBoss = 0.6; s.Run.hullAtBoss = 0.8;
            rows = s.ExperimentResult;
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(1, rows[1].Better, "more hull when the boss rode in");
            s.CloseRun();
            Assert.IsFalse(s.State.experiment.on, "the run that tried it is over");
        }

        [Test]
        public void ASupportWagonWastedBesideAnotherIsMovedBetweenGuns()
        {
            var s = Quiet("gatling", "supply", "supply", "cannon", "rifle");
            s.Run.hull = 0; Call(s, "EndRun");
            var sw = s.SuggestSwap();
            Assert.IsNotNull(sw);
            var order = new List<string>(s.State.train);
            string t = order[sw.A]; order[sw.A] = order[sw.B]; order[sw.B] = t;
            for (int i = 0; i + 1 < order.Count; i++)
                Assert.IsFalse(order[i] == "supply" && order[i + 1] == "supply", "no two support wagons side by side: " + string.Join(",", order));
        }

        [Test]
        public void FullSteamOnTheFreightSidingHaulsTheFreightAway()
        {
            var s = Quiet("gatling", "supply", "cannon");
            NextMile(s);
            s.Run.junction = new List<string> { Roster.MainLine, "freight" };
            var o = s.OutlookOf("freight");
            CollectionAssert.AreEqual(new[] { 2, 3 }, o.AtRisk, "raiders close in on the back two wagons");
            StringAssert.Contains("Full steam", o.Note);
            s.Throw(1); NextMile(s);
            Assert.AreEqual(Roster.FreightSeconds, s.FreightLeft);
            bool? hauled = null; s.Freight += ok => hauled = ok;
            var before = s.Run.cars.Select(c => c.field).ToArray();
            for (int i = 0; i < Roster.SteamStreak; i++)
            {
                s.Run.pressure = 0.5;       // a fireman spacing the shovels keeps the valve shut
                s.Run.needleAt = s.Run.sweet / 2 * Roster.NeedlePeriod; s.Run.shovelIn = 0;
                Assert.AreEqual(Shovel.Perfect, s.Stoke());
            }
            Assert.AreEqual(true, hauled);
            Assert.AreEqual(0, s.FreightLeft);
            for (int i = 0; i < s.Run.cars.Count; i++)
                Assert.AreEqual(before[i] + (Roster.Car(s.Run.cars[i].type).Support ? 0 : 1), s.Run.cars[i].field, s.Run.cars[i].type);

            // Too slow, and the raiders cut it off.
            var t = Quiet("gatling");
            NextMile(t);
            t.Run.junction = new List<string> { Roster.MainLine, "freight" }; t.Throw(1); NextMile(t);
            bool? lost = null; t.Freight += ok => lost = ok;
            for (int i = 0; i < 10 * (int)Roster.FreightSeconds + 20; i++) t.Tick(0.1);
            Assert.AreEqual(false, lost);
            Assert.AreEqual(0, t.Run.cars[1].field);
        }

        [Test]
        public void RaidersOnTheFreightSidingCloseInFromBehind()
        {
            var s = Quiet("gatling", "supply", "cannon", "gatling");
            NextMile(s);
            s.Run.junction = new List<string> { Roster.MainLine, "freight" }; s.Throw(1); NextMile(s);
            for (int i = 0; i < 30; i++) s.Run.queue.Add("outrider");
            s.Run.spawnIn = 0; s.Run.spawnGap = 0.05;
            for (int i = 0; i < 10; i++) s.Tick(0.1);
            double back = Railroad.CarX(s.Run.cars.Count - 1);
            var near = s.Run.enemies.Where(e => !Roster.Enemy(e.kind).Rail).ToList();
            Assert.Greater(near.Count, 5);
            Assert.Less(near.Average(e => e.x), back / 2, "behind the middle of the train");
        }

        [Test]
        public void TheRepairSpurMendsTheMostBatteredWagonAndSaysWhichBeforehand()
        {
            var s = Quiet("gatling", "cannon", "gatling");
            NextMile(s);
            s.Run.cars[2].plating = s.Run.cars[2].platingMax * 0.1;
            s.Run.cars[1].plating = s.Run.cars[1].platingMax * 0.5;
            s.Run.junction = new List<string> { Roster.MainLine, "spur" };
            StringAssert.Contains("Cannon", s.OutlookOf("spur").Note);
            CollectionAssert.IsEmpty(s.OutlookOf("spur").AtRisk);
            CollectionAssert.AreEqual(new[] { 2 }, s.OutlookOf("gulch").AtRisk, "where raiders hit harder, the battered wagon is at risk");
            s.Throw(1); NextMile(s);
            Assert.AreEqual("spur", s.OnBranch.Id);
            Assert.AreEqual(s.Run.cars[2].platingMax, s.Run.cars[2].plating, 1e-9);
            Assert.Less(s.Run.cars[1].plating, s.Run.cars[1].platingMax, "one wagon, not all");
            foreach (var r in Roster.Routes) CollectionAssert.Contains(r.Branches, "spur");
        }

        [Test]
        public void AnOldSaveGetsEmptyRematchAndExperiment()
        {
            var w = Waybill.New(); w.rematch = null; w.experiment = null;
            w.Tidy();
            Assert.IsNotNull(w.rematch); Assert.AreEqual(0, w.rematch.mile);
            Assert.IsNotNull(w.experiment); Assert.IsFalse(w.experiment.on);
        }
            static void PerfectStreak(Railroad s, int n)
        {
            for (int i = 0; i < n; i++)
            {
                s.Run.pressure = 0.5;
                s.Run.needleAt = s.Run.sweet / 2 * Roster.NeedlePeriod; s.Run.shovelIn = 0;
                Assert.AreEqual(Shovel.Perfect, s.Stoke());
            }
        }

        [Test]
        public void PracticeChangesToTheTrainStayInThePracticeUnlessKept()
        {
            var s = LostToTheBoss();
            var home = new List<string>(s.State.train);
            Assert.IsTrue(s.StartRematch());
            Assert.IsTrue(s.TakeRematchSwap());
            Assert.AreEqual("cannon", s.State.train[0]);
            Assert.IsTrue(s.RematchReordered);
            int cannonField = s.Run.cars[1].field;
            Assert.IsTrue(s.Depart());
            s.Run.hull = 0; Call(s, "EndRun");

            // AGAIN keeps the practice order (the swap stays made), each wagon with its own field levels.
            Assert.IsTrue(s.RematchAgain());
            Assert.AreEqual("cannon", s.State.train[0], "the practice order, not the original");
            Assert.AreEqual("cannon", s.Run.cars[1].type);
            Assert.AreEqual(cannonField, s.Run.cars[1].field);
            Assert.IsNull(s.RematchSwap, "the swap is made, so it isn't offered again");
            Assert.IsTrue(s.Depart());
            s.Run.hull = 0; Call(s, "EndRun");

            // DONE: the campaign train is as it was.
            Assert.IsTrue(s.CloseRun());
            CollectionAssert.AreEqual(home, s.State.train, "a practice doesn't change the campaign formation by itself");

            // Unless the player keeps it.
            var k = LostToTheBoss();
            Assert.IsTrue(k.StartRematch());
            Assert.IsFalse(k.KeepRematchFormation(), "nothing changed yet");
            Assert.IsTrue(k.TakeRematchSwap());
            var practice = new List<string>(k.State.train);
            Assert.IsTrue(k.Depart());
            k.Run.hull = 0; Call(k, "EndRun");
            Assert.IsTrue(k.KeepRematchFormation());
            Assert.IsFalse(k.RematchReordered);
            Assert.IsTrue(k.CloseRun());
            CollectionAssert.AreEqual(practice, k.State.train, "USE THIS ORDER makes it the campaign formation");
        }

        [Test]
        public void TheSwapIsRetriedFromTheMileTheRunBeforeSetOffFrom()
        {
            // Express on, but the run set off from mile 1: the retry does too.
            var s = Quiet("gatling", "supply", "cannon", "armour");
            s.State.best[0] = 60; s.State.express = true;
            Assert.Greater(s.ExpressMile, 1);
            Assert.AreEqual(1, s.Run.startMile, "this run was started before express was on");
            for (int i = 0; i < 3; i++) NextMile(s);
            s.Run.firstOut = 4; s.Run.firstOutType = "armour"; s.Run.cars[3].platingMax = 9999;
            s.Run.hull = 0; Call(s, "EndRun");
            Assert.IsTrue(s.TryExperiment());
            Assert.AreEqual(1, s.Run.mile, "not an express start ten miles on");
            Assert.AreEqual(1, s.Run.startMile);

            // An express run's retry sets off from the same express mile, even if the best has moved since.
            var e = Quiet("gatling", "supply", "cannon", "armour");
            e.State.best[0] = 60; e.State.express = true;
            e.Run.hull = 0; Call(e, "EndRun"); e.CloseRun();
            Assert.IsTrue(e.StartRun());
            int from = e.Run.startMile;
            Assert.AreEqual(e.ExpressMile, from);
            Assert.Greater(from, 1);
            // Say a station on the way dealt Wanted Posters: the skipped miles before it paid without them.
            e.Run.cards.Add(new Pick { card = "scrip", rarity = 2 }); e.Run.startCards.Add(new Pick { card = "scrip", rarity = 2 });
            var hand = e.Run.cards.Select(c => c.card + c.rarity).ToList(); var wave = new List<string>(e.Run.queue); double scrip = e.Run.scrip;
            Assert.IsNotEmpty(hand); Assert.IsNotEmpty(wave);
            e.Run.queue.Clear(); e.Run.spawnGap = 1e9;
            e.Run.firstOut = 4; e.Run.firstOutType = "armour"; e.Run.cars[3].platingMax = 9999;
            e.State.best[0] = 200;          // the express mile is further on now
            e.Run.hull = 0; Call(e, "EndRun");
            Assert.IsTrue(e.TryExperiment());
            Assert.AreEqual(from, e.Run.mile);
            CollectionAssert.AreEqual(hand, e.Run.cards.Select(c => c.card + c.rarity).ToList(), "the same cards in hand");
            CollectionAssert.AreEqual(wave, e.Run.queue, "and the same raiders on the first mile");
            Assert.AreEqual(scrip, e.Run.scrip, 1e-9, "and the same scrip in hand");
        }

        [Test]
        public void FullSteamAlreadyUpHaulsTheFreightAtOnceAndLeavingTheSidingEndsIt()
        {
            var s = Quiet("gatling", "supply", "cannon");
            NextMile(s);
            s.Run.junction = new List<string> { Roster.MainLine, "freight" }; s.Throw(1);
            s.Run.steamLeft = Roster.SteamSeconds;          // full steam up as the train runs onto the siding
            bool? hauled = null; s.Freight += ok => hauled = ok;
            int gun = s.Run.cars[1].field;
            NextMile(s);
            Assert.AreEqual(true, hauled, "hauled on arrival");
            Assert.AreEqual(0, s.FreightLeft);
            Assert.AreEqual(gun + 1, s.Run.cars[1].field);

            // Off the siding with the freight still waiting: the goal ends there, and full steam later pays nothing.
            var t = Quiet("gatling", "supply");
            NextMile(t);
            t.Run.junction = new List<string> { Roster.MainLine, "freight" }; t.Throw(1); NextMile(t);
            Assert.Greater(t.FreightLeft, 0);
            bool? result = null; t.Freight += ok => result = ok;
            for (int i = 0; i < 6 && t.Run.boostMiles > 0; i++) NextMile(t);
            Assert.AreEqual(0, t.Run.boostMiles, "back on the main line");
            Assert.AreEqual(false, result, "the freight is lost with the siding");
            Assert.AreEqual(0, t.FreightLeft);
            int field = t.Run.cars[1].field;
            PerfectStreak(t, Roster.SteamStreak);
            Assert.IsTrue(t.FullSteam);
            Assert.AreEqual(field, t.Run.cars[1].field, "no field level on the main line");
        }

        [Test]
        public void APracticeLeavesTheLifetimeCountersAlone()
        {
            var s = LostToTheBoss();
            Assert.IsTrue(s.StartRematch());
            Assert.IsTrue(s.Depart());
            var whistles = s.State.whistles; var perfects = s.State.perfects; var steams = s.State.steams;
            s.Run.whistleIn = 0;
            Assert.IsTrue(s.Whistle());
            s.State.bestChain = 0;
            PerfectStreak(s, Roster.SteamStreak);
            Assert.AreEqual(whistles, s.State.whistles);
            Assert.AreEqual(perfects, s.State.perfects);
            Assert.AreEqual(steams, s.State.steams);
            Assert.AreEqual(0, s.State.bestChain);
            Assert.AreEqual(Roster.SteamStreak, s.Run.perfects, "the practice keeps its own count");

            var o = Quiet("gatling");
            var w = o.State.whistles; o.Run.whistleIn = 0;
            Assert.IsTrue(o.Whistle());
            Assert.AreEqual(w + 1, o.State.whistles, "a real run still counts");
        }
    }
}
