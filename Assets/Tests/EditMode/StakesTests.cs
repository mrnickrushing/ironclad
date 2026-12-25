using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The hot run, forced draught, the saboteur, contracts, Today's Dispatch, the path, the album, paint.</summary>
    public class StakesTests
    {
        static Railroad Quiet(Railroad s = null)
        {
            s = s ?? Bench.New();
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        static Railroad Seasoned()
        {
            var s = Bench.New();
            s.Tick(0.1);
            s.State.best[0] = 20;
            return s;
        }

        static EnemyState Rider(Railroad s, string kind, double x, double z, double hp, double damage)
        {
            var e = new EnemyState { id = s.Run.nextId++, kind = kind, x = x, z = z, hp = hp, hpMax = hp, damage = damage };
            s.Run.enemies.Add(e);
            return e;
        }

        [Test]
        public void AHotRunPaysMoreUntilAWagonGoesOut()
        {
            var s = Quiet();
            double scrip = s.ScripMult, steel = s.SteelMult;
            s.Run.hot = Roster.HotEvery * 3;
            Assert.AreEqual(3, s.HotTier);
            Assert.AreEqual(scrip * (1 + 3 * Roster.HotStep), s.ScripMult, 1e-9);
            Assert.AreEqual(steel * (1 + 3 * Roster.HotStep), s.SteelMult, 1e-9);
            s.Run.hot = Roster.HotEvery * 99;
            Assert.AreEqual(Roster.HotMost, s.HotTier, "it tops out");
            int cooled = -1; s.Cooled += t => cooled = t;
            Rider(s, "sledge", Railroad.CarX(1), 1.5, 1e12, 1e9);
            for (int i = 0; i < 200 && !s.Run.cars[1].down; i++) s.Tick(0.05);
            Assert.IsTrue(s.Run.cars[1].down);
            Assert.AreEqual(0, s.HotTier, "a wagon knocked out ends it");
            Assert.AreEqual(Roster.HotMost, cooled);
        }

        [Test]
        public void ATenthOfTheHullEndsAHotRunAndKillsBuildIt()
        {
            var s = Quiet();
            Rider(s, "outrider", 6, 6, 0.001, 0);
            for (int i = 0; i < 100 && s.Run.kills == 0; i++) s.Tick(0.05);
            Assert.AreEqual(1, s.Run.hot, "every raider turned back counts");
            s.Run.hot = Roster.HotEvery;
            s.Run.enemies.Clear();
            Rider(s, "sledge", 0, 1.5, 1e12, s.Run.hullMax * 0.04);
            for (int i = 0; i < 400 && s.Run.hot > 0 && s.Running; i++) s.Tick(0.05);
            Assert.AreEqual(0, s.Run.hot);
            Assert.Less(s.Run.hull / s.Run.hullMax, 1 - Roster.HotBlow + 1e-9);
        }

        [Test]
        public void AMendedHullIsMeasuredFromWhereItWasMended()
        {
            var s = Quiet();
            s.Run.hull = s.Run.hullMax * 0.4; s.Run.hotHull = 0.4; s.Run.hot = Roster.HotEvery;
            s.Run.hull = s.Run.hullMax;      // mended at a station
            Rider(s, "sledge", 0, 1.5, 1e12, s.Run.hullMax * 0.15);
            for (int i = 0; i < 200 && s.Run.hot > 0 && s.Running; i++) s.Tick(0.05);
            Assert.AreEqual(0, s.Run.hot, "a big blow after the mend ends it");
        }

        [Test]
        public void ARematchProvesNothingForTheAlbum()
        {
            var s = Quiet();
            s.Run.practice = true;
            Rider(s, "outrider", 6, 6, 0.001, 0);
            for (int i = 0; i < 100 && s.Run.kills == 0; i++) s.Tick(0.05);
            Assert.AreEqual(1, s.Run.kills);
            Assert.IsFalse(s.Saw("foe:outrider"));
        }

        [Test]
        public void ForcedDraughtTradesTheFireForAFewFastSeconds()
        {
            var s = Quiet();
            Assert.IsFalse(s.ForcedDraft(), "not from a banked fire");
            s.Run.pressure = 0.9;
            Assert.IsTrue(s.DraftReady);
            Assert.IsTrue(s.ForcedDraft());
            Assert.AreEqual(Roster.BoilerFloor, s.Run.pressure, 1e-9);
            Assert.AreEqual(Roster.DraftRate, s.BoilerRate, 1e-9);
            s.Run.pressure = 0.9;
            Assert.IsFalse(s.ForcedDraft(), "not twice at once");
            s.Run.pressure = Roster.BoilerFloor;
            for (int i = 0; i < 10; i++) s.Tick(0.5);
            Assert.AreEqual(1, s.BoilerRate, 1e-9, "and it is over");
        }

        [Test]
        public void ASaboteurPassesTheWagonsAndChokesTheFirebox()
        {
            var s = Quiet();
            int choked = 0; s.Choked += () => choked++;
            s.Run.pressure = 0.95; s.Run.whistleIn = 30;
            var e = Rider(s, "saboteur", Railroad.CarX(1), 3, 1e12, 0.001);
            for (int i = 0; i < 400 && s.Run.choked <= 0; i++) { s.Run.pressure = 0.95; s.Tick(0.05); }
            Assert.Greater(s.Run.choked, 0, "it reached the engine");
            Assert.AreEqual(1, choked);
            Assert.AreEqual(s.Run.cars[1].platingMax, s.Run.cars[1].plating, 1e-9, "it left the wagon alone");
            Assert.AreEqual(0, s.SteamUp, 1e-9, "a hot fire gives nothing while it is choked");
            Assert.IsFalse(s.DraftReady);
            e.hp = 0; s.Run.enemies.Clear();
            double whistle = s.Run.whistleIn;
            s.Tick(0.5);
            Assert.AreEqual(whistle, s.Run.whistleIn, 1e-9, "and no steam builds for the whistle");
            for (int i = 0; i < 20; i++) s.Tick(0.5);
            Assert.AreEqual(0, s.Run.choked, 1e-9);
            Assert.Less(s.Run.whistleIn, whistle);
        }

        [Test]
        public void ContractsOpenAtMileTwentyAndChangeTheRun()
        {
            var s = Bench.New();
            s.Tick(0.1);
            Assert.IsFalse(s.SignContract("thin"), "not before mile 20");
            s = Seasoned();
            Assert.IsFalse(s.SignContract("nonsense"));
            double hull = s.HullMax;
            Assert.IsTrue(s.SignContract("thin"));
            double steel = s.SteelMult;
            s.StartRun();
            Assert.AreEqual("thin", s.Run.contract);
            Assert.AreEqual(hull * 0.5, s.Run.hullMax, 1e-9);
            Assert.AreEqual(steel * 1.6, s.SteelMult, 1e-9);
            Assert.IsTrue(s.WhistleReady);
            s.Retire(); s.CloseRun();
            Assert.IsTrue(s.SignContract("silent"));
            s.StartRun();
            Assert.IsFalse(s.WhistleReady);
            Assert.IsFalse(s.Whistle());
            s.Retire(); s.CloseRun();
            Assert.IsTrue(s.SignContract(""));
            s.StartRun();
            Assert.IsNull(s.Signed);
            Assert.IsTrue(s.WhistleReady);
        }

        [Test]
        public void TheBaronsBestLaysOneMoreCardAndSendsElitesAtOnce()
        {
            var s = Seasoned();
            s.SignContract("rush");
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            s.Run.mile = Roster.StationEvery; s.Run.bossOut = true; s.Run.mileTime = 1e6;
            for (int i = 0; i < 2000 && !s.AtStation; i++) s.Tick(0.05);
            Assert.IsTrue(s.AtStation);
            Assert.AreEqual(4, s.Run.offer.Count);
            Assert.IsTrue(s.Saw("contract"));
        }

        [Test]
        public void TodaysDispatchPaysItsGemsOnceADay()
        {
            var s = Seasoned();
            uint luck = s.State.seed; int gems = s.State.gems;
            Assert.IsTrue(s.StartDispatch());
            Assert.IsTrue(s.Dispatch);
            Assert.AreEqual(Railroad.DispatchTerms(s.DispatchDay).Id, s.Run.contract);
            Assert.AreEqual(s.DispatchNow.Cars.Length + 1, s.Run.cars.Count);
            Assert.AreSame(s.DispatchNow, s.TrialRunning);
            s.Run.cleared = Railroad.DispatchMark;
            s.Retire(); Assert.IsTrue(s.CloseRun());
            Assert.AreEqual(luck, s.State.seed, "the campaign's luck is back");
            Assert.AreEqual(gems + Railroad.DispatchGems, s.State.gems);
            Assert.AreEqual(Railroad.DispatchMark, s.DispatchBest);
            Assert.AreEqual(0, s.State.trialBest, "the week's trial is untouched");
            Assert.AreEqual(0, s.State.steel, 1e-9, "and it pays no steel");
            s.StartDispatch(); s.Run.cleared = 30; s.Retire(); s.CloseRun();
            Assert.AreEqual(gems + Railroad.DispatchGems, s.State.gems, "once a day");
            Assert.AreEqual(30, s.DispatchBest);
        }

        [Test]
        public void TheDispatchDayIsTheSameInEveryTimeZone()
        {
            var a = Seasoned(); var b = Seasoned();
            a.UtcOffset = -8 * 3600; b.UtcOffset = 10 * 3600;
            Assert.AreEqual(a.DispatchDay, b.DispatchDay);
            Assert.AreSame(a.DispatchNow, b.DispatchNow);
        }

        [Test]
        public void EveryContractIsAHardshipThatPays()
        {
            foreach (var c in Roster.Contracts)
            {
                var s = Seasoned();
                double steel = s.SteelMult;
                Assert.IsTrue(s.SignContract(c.Id), c.Id);
                s.StartRun();
                Assert.IsFalse(string.IsNullOrEmpty(c.Hard), c.Id);
                bool harder = c.Hull < 1 || c.NoWhistle || c.Rush || c.Scrip < 1 || c.Pace > 1 || c.Tough > 1;
                Assert.IsTrue(harder, c.Id + " asks something");
                Assert.IsTrue(s.SteelMult > steel || c.Hand > 0, c.Id + " pays for it");
            }
        }

        [Test]
        public void IronRidersAndCompanyScripDoWhatTheySay()
        {
            var s = Seasoned();
            double scrip = s.ScripMult;
            s.SignContract("iron"); s.StartRun();
            s.Run.queue.Clear(); s.Run.queue.Add("outrider"); s.Run.spawnGap = 0;
            for (int i = 0; i < 40 && s.Run.enemies.Count == 0; i++) s.Tick(0.05);
            Assert.AreEqual(1, s.Run.enemies.Count);
            var plain = Roster.Enemy("outrider");
            Assert.Greater(s.Run.enemies[0].hpMax, plain.Hp * 1.39);
            s.Retire(); s.CloseRun();
            s.SignContract("scrip"); s.StartRun();
            Assert.AreEqual(scrip * 0.5, s.ScripMult, 1e-9);
        }

        [Test]
        public void MarksPayOnce()
        {
            var s = Seasoned();
            var gun = Railroad.Marks.Find(m => m.Id == "car:gatling");
            var boss = Railroad.Marks.Find(m => m.Id == "foe:boss");
            Assert.AreEqual(0, s.MarkTier(gun));
            Assert.IsFalse(s.TakeMark(gun.Id));
            s.State.carKills.Add(new Tally { id = "gatling", v = Roster.GunMarks[1] });
            Assert.AreEqual(2, s.MarkTier(gun));
            int gems = s.State.gems;
            Assert.IsTrue(s.TakeMark(gun.Id)); Assert.IsTrue(s.TakeMark(gun.Id)); Assert.IsFalse(s.TakeMark(gun.Id));
            Assert.AreEqual(gems + Roster.MarkGems[0] + Roster.MarkGems[1], s.State.gems);
            Assert.AreEqual(0, s.MarksReady - (s.MarkTier(boss) - s.MarkTaken(boss)));
            Assert.AreEqual(Railroad.Marks.Count * 3, Railroad.MarksTotal);
            Assert.IsTrue(Railroad.Marks.Exists(m => m.Haul) && Railroad.Marks.Exists(m => m.Foe));
        }

        [Test]
        public void AMileHauledCountsForEveryWagonStillRolling()
        {
            var s = Quiet();
            s.Run.mileTime = 1e6;
            for (int i = 0; i < 400 && s.State.hauls.Count == 0; i++) s.Tick(0.05);
            Assert.IsTrue(s.State.hauls.Exists(t => t.id == "engine" && t.v == 1));
        }

        [Test]
        public void TwoPlayersMeetTheSameDispatch()
        {
            var a = Seasoned(); var b = Seasoned();
            b.State.seed = 12345;
            a.StartDispatch(); b.StartDispatch();
            CollectionAssert.AreEqual(a.Run.queue, b.Run.queue);
        }

        [Test]
        public void ThePathPaysEachStepOnce()
        {
            var s = Bench.New();
            s.Tick(0.1);
            Assert.AreEqual(0, s.PathReady);
            Assert.AreEqual("depart", s.PathNext.Id);
            Assert.IsFalse(s.TakePath("depart"));
            s.StartRun();
            Assert.AreEqual(1, s.PathReady);
            double steel = s.State.steel;
            Assert.IsTrue(s.TakePath("depart"));
            Assert.Greater(s.State.steel, steel);
            Assert.IsFalse(s.TakePath("depart"));
            Assert.AreEqual("cannon", s.PathNext.Id);
        }

        [Test]
        public void TheAlbumFillsAsThingsAreMet()
        {
            var s = Quiet();
            Assert.AreEqual(0, s.AlbumHave);
            Rider(s, "outrider", 6, 6, 0.001, 0);
            for (int i = 0; i < 100 && s.Run.kills == 0; i++) s.Tick(0.05);
            Assert.IsTrue(s.Saw("foe:outrider"));
            Assert.AreEqual(1, s.AlbumHave);
            Assert.AreEqual(Roster.Cards.Count + Roster.Enemies.Count + Roster.Branches.Count - 1, Railroad.AlbumTotal);
        }

        [Test]
        public void AnOlderSaveStartsWithWhatItsMilesProve()
        {
            var state = Waybill.New();
            var s = new Railroad(state) { WallClock = () => Bench.FixedNow };
            s.Tick(0.1);
            Assert.AreEqual(0, s.AlbumHave, "a new save has met nothing");
            state = Waybill.New();
            s = new Railroad(state) { WallClock = () => Bench.FixedNow };
            s.Tick(0.1); state.albumSeeded = false;
            state.kills = 500; state.best[0] = 30;
            s.Tick(0.1);
            Assert.IsTrue(s.Saw("foe:sledge")); Assert.IsTrue(s.Saw("foe:longgun"));
            Assert.IsFalse(s.Saw("foe:mender")); Assert.IsFalse(s.Saw("foe:saboteur")); Assert.IsFalse(s.Saw("foe:baron"));
        }

        [Test]
        public void PaintIsBoughtOnceAndWornByAKindOfWagon()
        {
            var s = Bench.New();
            s.Tick(0.1);
            Assert.IsFalse(s.BuyPaint("teal"), "no gems");
            s.State.gems = 100;
            Assert.IsFalse(s.Repaint("gatling", "teal"), "not owned yet");
            Assert.IsTrue(s.BuyPaint("teal"));
            Assert.AreEqual(60, s.State.gems);
            Assert.IsFalse(s.BuyPaint("teal"));
            Assert.IsFalse(s.Repaint("engine", "teal"), "the engine has its liveries");
            Assert.IsTrue(s.Repaint("gatling", "teal"));
            Assert.AreEqual("teal", s.CoatOf("gatling").Id);
            Assert.IsNull(s.CoatOf("cannon"));
            Assert.IsTrue(s.Repaint("gatling", ""));
            Assert.IsNull(s.CoatOf("gatling"));
        }

        [Test]
        public void TheLongGunsBlastCarriesFurtherInTheBoxCanyon()
        {
            var s = Quiet();
            s.State.gems = 0;
            while (s.Run.cars.Count < 6) s.Run.cars.Add(new CarState { type = "gatling", plating = 100, platingMax = 100 });
            s.Run.boostKind = "boxcanyon"; s.Run.boostMiles = 1;
            var e = Rider(s, "longgun", 30, 0, 1e12, 10);
            e.windup = 0.05; e.aimCar = 3;
            s.Tick(0.1);
            Assert.Less(s.Run.cars[1].plating, 100, "two cars either side");
            Assert.Less(s.Run.cars[5].plating, 100);
            s.Run.boostKind = ""; s.Run.boostMiles = 0;
            foreach (var c in s.Run.cars) c.plating = c.platingMax;
            e.windup = 0.05; e.aimCar = 3;
            s.Tick(0.1);
            Assert.AreEqual(s.Run.cars[1].platingMax, s.Run.cars[1].plating, 1e-9, "one on open ground");
            Assert.Less(s.Run.cars[2].plating, s.Run.cars[2].platingMax);
        }
    }
}
