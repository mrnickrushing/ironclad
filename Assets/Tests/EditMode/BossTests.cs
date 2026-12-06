using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The Baron's bosses: wherever the guns stand on the train, they get their turn at the boss.</summary>
    public class BossTests
    {
        /// <summary>A run on the boss's mile with this train, the boss out and nobody else on the field.</summary>
        static Railroad BossOut(params string[] wagons)
        {
            var s = Bench.New();
            s.State.upgrades.Add(new Rung { id = "slots", level = 6 });
            s.State.upgrades.Add(new Rung { id = "hull", level = 200 });
            foreach (var id in wagons.Distinct()) if (!s.Built(id)) s.State.cars.Add(new Rung { id = id, level = 1 });
            s.State.train.Clear(); s.State.train.AddRange(wagons);
            s.StartRun();
            s.Run.mile = Roster.StationEvery; s.Run.mileTime = 0;
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9; s.Run.enemies.Clear();
            for (int i = 0; i < 20 && !s.Run.bossOut; i++) s.Tick(0.25);
            Assert.IsTrue(s.Run.bossOut);
            s.Run.enemies.RemoveAll(e => !Roster.Enemy(e.kind).Boss);
            return s;
        }

        static EnemyState Boss(Railroad s) { return s.Run.enemies.FirstOrDefault(e => Roster.Enemy(e.kind).Boss); }

        [Test]
        public void ABossWorksItsWayAlongTheTrainToTheEngine()
        {
            var s = BossOut("supply", "armour", "supply", "armour", "supply");
            var b = Boss(s);
            b.hp = b.hpMax = 1e12;      // it outlives the test: we only watch where it goes
            b.x = Railroad.CarX(s.Run.cars.Count - 1) - 10; b.z = 12;      // behind the last car, out of the engine's reach
            double nearest = double.MaxValue, offTrack = double.MaxValue;
            for (int i = 0; i < 1200 && s.Running; i++)
            {
                s.Tick(0.1);
                nearest = System.Math.Min(nearest, System.Math.Sqrt(b.x * b.x + b.z * b.z));
                if (b.lane > 0) offTrack = System.Math.Min(offTrack, System.Math.Abs(b.z));
            }
            Assert.Less(nearest, Roster.Car("engine").Range, "the boss comes within reach of the engine's gun, the only gun on this train");
            Assert.Greater(offTrack, 4, "it rides alongside the train, never on the track among the wagons");
        }

        [Test]
        public void ATrainWithItsGunsAtTheFrontBringsDownABossThatCameFromBehind()
        {
            var s = BossOut("gatling", "supply", "armour", "supply", "armour");
            var b = Boss(s);
            b.x = Railroad.CarX(s.Run.cars.Count - 1) - 10; b.z = 12;
            for (int i = 0; i < 6000 && s.Running && Boss(s) != null; i++) s.Tick(0.1);
            Assert.IsNull(Boss(s), "the boss is brought down");
            Assert.IsTrue(s.Running || s.AtStation, "and the train is still rolling");
        }

        [Test]
        public void BetweenRockWallsTheBossComesFromAheadAndStaysThere()
        {
            var s = Bench.New();
            s.StartRun();
            s.Run.boostKind = "boxcanyon"; s.Run.boostMiles = 1;      // on the box canyon's ground
            s.Run.mile = Roster.StationEvery; s.Run.mileTime = 0;
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9; s.Run.enemies.Clear();
            for (int i = 0; i < 20 && !s.Run.bossOut; i++) s.Tick(0.25);
            var b = Boss(s);
            Assert.IsNotNull(b);
            Assert.Greater(b.x, 0, "ahead of the engine");
            b.hp = b.hpMax = 1e12;
            for (int i = 0; i < 600 && s.Running; i++) s.Tick(0.1);
            Assert.AreEqual(0, b.lane, "pinned between the walls, it doesn't work along the train");
        }
    }
}
