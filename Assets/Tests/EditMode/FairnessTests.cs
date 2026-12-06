using System.Linq;
using System.Reflection;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The weekly trial plays the same for everyone and keeps its rules to the end; a revive gives nothing twice;
    /// a cloud write only counts once it is confirmed.</summary>
    public class FairnessTests
    {
        const double NextMonday = 1_700_438_400;     // Monday 20 November 2023, 00:00 UTC (Bench's clock is the Tuesday before)

        static Railroad Movable(double[] clock)
        {
            var s = new Railroad(Waybill.New()) { WallClock = () => clock[0] };
            s.State.best[0] = 25;
            return s;
        }

        /// <summary>Pulls into a station (a trial train nobody plays doesn't get past the first boss).</summary>
        static void RollToStation(Railroad s)
        {
            typeof(Railroad).GetMethod("EnterStation", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(s, null);
        }

        [Test]
        public void ATrialThatCrossesMondayKeepsItsTrainAndCountsForItsOwnWeek()
        {
            var t = new[] { Bench.FixedNow }; var s = Movable(t);
            long week = s.Week; var trial = s.TrialNow;
            Assert.IsTrue(s.StartTrial());
            int rung = s.CarLevel(trial.Cars[0]);
            t[0] = NextMonday + 3600;
            Assert.AreEqual(week + 1, s.Week);
            Assert.AreNotEqual(trial.Name, s.TrialNow.Name, "a new week, a new trial on the board");
            Assert.AreEqual(trial.Name, s.TrialRunning.Name, "but the run keeps its own");
            Assert.AreEqual(rung, s.CarLevel(trial.Cars[0]), "and its wagons' level");
            for (int i = 0; i < 40000 && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) { s.TakeCard(0); s.Depart(); } }
            int reached = s.Run.mile - 1;
            Assert.IsTrue(s.CloseRun());
            Assert.AreEqual(0, s.TrialBest, "last week's run doesn't set this week's best");
            Assert.AreEqual(reached, s.State.trialBestEver);
            // This week's trial starts fresh, at its own level.
            Assert.IsTrue(s.StartTrial());
            Assert.AreEqual(s.TrialNow.Name, s.TrialRunning.Name);
            Assert.AreEqual(s.TrialNow.Rung, s.CarLevel(s.TrialNow.Cars[0]));
        }

        [Test]
        public void AnOldSaveMidTrialTakesTheWeekItIsLoadedIn()
        {
            var t = new[] { Bench.FixedNow }; var s = Movable(t);
            s.StartTrial();
            s.Run.trialWeek = -1;      // saved by a build before runs kept their week
            Assert.AreEqual(s.TrialNow.Name, s.TrialRunning.Name);
            Assert.AreEqual(s.Week, s.Run.trialWeek, "pinned from then on");
        }

        [Test]
        public void ATrialDealsOnceMoreFreeAndNeverForGems()
        {
            var t = new[] { Bench.FixedNow }; var s = Movable(t);
            s.State.gems = 100;
            s.StartTrial();
            RollToStation(s);
            Assert.IsTrue(s.AtStation);
            Assert.IsTrue(s.RerollCards(), "the free deal");
            Assert.IsFalse(s.RerollCards(), "no more in a trial");
            Assert.AreEqual(100, s.State.gems);

            var o = Movable(t); o.State.gems = 100;
            o.StartRun();
            RollToStation(o);
            Assert.IsTrue(o.RerollCards());
            Assert.IsTrue(o.RerollCards(), "an ordinary run can buy another");
            Assert.AreEqual(100 - Railroad.RerollGems, o.State.gems);
        }

        [Test]
        public void AutoDoesNotStokeTheFireInATrial()
        {
            var t = new[] { Bench.FixedNow };
            double Pressure(bool auto)
            {
                var s = Movable(t); s.State.auto = auto;
                s.StartTrial();
                for (int i = 0; i < 40; i++) s.Tick(0.1);
                return s.Run.pressure;
            }
            Assert.AreEqual(Pressure(false), Pressure(true), 1e-9);

            var o = Movable(t); o.State.auto = true; o.StartRun();
            var p = Movable(t); p.State.auto = false; p.StartRun();
            for (int i = 0; i < 40; i++) { o.Tick(0.1); p.Tick(0.1); }
            Assert.Greater(o.Run.pressure, p.Run.pressure, "out of a trial the fireman still helps");
        }

        [Test]
        public void ARevivedTrainDoesNotMeetTheBeatenBossAgain()
        {
            var s = Bench.New();
            s.StartRun();
            var r = s.Run;
            r.mile = Roster.StationEvery; r.mileTime = 0; r.bossOut = false;
            for (int i = 0; i < 200 && !r.bossOut; i++) s.Tick(0.1);
            Assert.IsTrue(r.bossOut);
            var boss = r.enemies.First(e => Roster.Enemy(e.kind).Boss);
            boss.hp = 0.001;
            for (int i = 0; i < 400 && boss.hp > 0; i++) s.Tick(0.1);
            Assert.AreEqual(0, boss.hp, "the guns finish it");
            int seals = s.State.seals; long bosses = s.State.bosses;
            Assert.AreEqual(1, r.seals);

            // The engine goes before the mile is out.
            typeof(Railroad).GetMethod("EndRun", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(s, null);
            Assert.IsTrue(s.CanRevive);
            Assert.IsTrue(s.Revive(false));
            Assert.AreEqual(Roster.StationEvery, r.mile);
            for (int i = 0; i < 4000 && !s.AtStation && !s.RunEnded; i++)
            {
                s.Tick(0.1);
                Assert.IsFalse(r.enemies.Exists(e => e.hp > 0 && Roster.Enemy(e.kind).Boss), "no second boss on this mile");
            }
            Assert.AreEqual(seals, s.State.seals, "one seal for one boss");
            Assert.AreEqual(bosses, s.State.bosses);
        }

        [Test]
        public void ABossStillRidingWhenTheEngineWentRidesInAgain()
        {
            var s = Bench.New();
            s.StartRun();
            var r = s.Run;
            r.mile = Roster.StationEvery; r.mileTime = 0; r.bossOut = false;
            for (int i = 0; i < 200 && !r.bossOut; i++) s.Tick(0.1);
            typeof(Railroad).GetMethod("EndRun", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(s, null);
            Assert.IsTrue(s.Revive(false));
            Assert.IsFalse(r.bossOut, "not beaten: it comes back");
            for (int i = 0; i < 200 && !r.bossOut; i++) s.Tick(0.1);
            Assert.IsTrue(r.enemies.Exists(e => e.hp > 0 && Roster.Enemy(e.kind).Boss));
        }

        [Test]
        public void ACloudWriteCountsOnlyOnceItIsConfirmed()
        {
            var a = new WriteAck();
            a.Committed(100); int w1 = a.Sent();
            Assert.AreEqual(100, a.Saved(w1), "the write confirms the save it carried");
            Assert.AreEqual(0, a.Saved(w1), "nothing more");
            a.Committed(160); int w2 = a.Sent();
            Assert.AreEqual(160, a.Saved(w2));

            // Another device saved first: ours is turned away and confirms nothing.
            a.Committed(300); int w3 = a.Sent(); a.Rejected(w3);
            Assert.AreEqual(0, a.Saved(w3));
            // So the other device's save (written at 250) is still newer than the last one this phone synced (160).
            var other = new SyncStamp { WrittenAt = 250, Progress = 40, Writer = "tablet" };
            Assert.AreEqual(SyncMove.AskFirst, SaveSync.Choose(true, other, "phone", 160));
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(true, other, "phone", 300), "what moving the mark at once used to do");

            // A write that failed goes again with the next one.
            a.Committed(400); int w4 = a.Sent(); a.Failed(w4);
            a.Committed(420); int w5 = a.Sent();
            Assert.AreEqual(420, a.Saved(w5));
        }

        [Test]
        public void ALateAnswerToAWriteGivenUpOnConfirmsNothing()
        {
            var a = new WriteAck();
            a.Committed(100); int old = a.Sent();          // write 100 goes out and is given up on (no answer in time)
            a.Committed(300); int now = a.Sent();          // the next write carries both
            Assert.AreNotEqual(old, now);
            Assert.IsFalse(a.Current(old));
            Assert.AreEqual(0, a.Saved(old), "the late answer for write 100 confirms nothing");
            a.Rejected(old); a.Failed(old);               // nor do late refusals or failures touch the write in flight
            Assert.IsTrue(a.Current(now));
            // Meanwhile another device saved at 200: with nothing confirmed the phone still asks before writing over it.
            var other = new SyncStamp { WrittenAt = 200, Progress = 40, Writer = "tablet" };
            Assert.AreEqual(SyncMove.AskFirst, SaveSync.Choose(true, other, "phone", 0));
            Assert.AreEqual(300, a.Saved(now), "the write in flight confirms what it carried");

            string rest;
            Assert.AreEqual(7, WriteAck.Split("7\nabc", out rest)); Assert.AreEqual("abc", rest);
            Assert.AreEqual(0, WriteAck.Split("no id", out rest)); Assert.AreEqual("no id", rest);
        }
    }
}
