using System;
using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>Elite raiders, each line's own rule, and the cards that reward the order of the wagons.</summary>
    public class LineRuleTests
    {
        /// <summary>A run on this line with these wagons, no raiders coming unless a test lets them.</summary>
        static Railroad On(int route, params string[] wagons)
        {
            var s = Bench.New();
            for (int i = 0; i < route; i++) s.State.best[i] = 999;
            Assert.IsTrue(s.ChooseRoute(route));
            s.State.upgrades.Add(new Rung { id = "slots", level = 6 });
            foreach (var id in wagons.Distinct()) if (!s.Built(id)) s.State.cars.Add(new Rung { id = id, level = 1 });
            s.State.train.Clear(); s.State.train.AddRange(wagons);
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        static EnemyState Put(Railroad s, string kind, double x, double z, double hp = 1000, int elite = 0)
        {
            var e = new EnemyState { id = 900 + s.Run.enemies.Count, kind = kind, x = x, z = z, hp = hp, hpMax = hp, damage = 10, cooldown = 99, elite = elite };
            s.Run.enemies.Add(e);
            return e;
        }

        /// <summary>Lets raiders ride in at the run's mile for a while and returns every one that came.</summary>
        static EnemyState[] Riders(Railroad s, int mile, double seconds = 240)
        {
            s.Run.mile = mile; s.Run.hull = s.Run.hullMax = 1e12;
            foreach (var c in s.Run.cars) c.plating = c.platingMax = 1e12;
            var seen = new System.Collections.Generic.Dictionary<int, EnemyState>();
            for (double t = 0; t < seconds; t += 0.25)
            {
                if (s.Run.queue.Count < 4) for (int k = 0; k < 6; k++) s.Run.queue.Add("sledge");
                s.Run.spawnGap = 0.5;
                s.Tick(0.25);
                foreach (var e in s.Run.enemies) seen[e.id] = e;
                s.Run.mile = mile; s.Run.mileTime = 5;
            }
            return seen.Values.ToArray();
        }

        [Test]
        public void ElitesRideFromMileThirtyAndFromTheFirstMileOnTheBaronsLine()
        {
            Assert.AreEqual(0, Railroad.EliteChance(Roster.EliteFrom - 1, false));
            Assert.Greater(Railroad.EliteChance(Roster.EliteFrom, false), 0);
            Assert.Greater(Railroad.EliteChance(1, true), 0);
            Assert.AreEqual(Roster.EliteShare * 2, Railroad.EliteChance(1, true), 1e-9, "twice as many on the Baron's line");
            Assert.LessOrEqual(Railroad.EliteChance(10000, false), Roster.EliteMost + 1e-9);

            var early = Riders(On(0, "gatling"), 12);
            Assert.IsFalse(early.Any(e => e.elite > 0), "none before mile " + Roster.EliteFrom);

            var late = Riders(On(0, "gatling"), 90);
            int elites = late.Count(e => e.elite > 0);
            Assert.Greater(late.Length, 40);
            Assert.Greater(elites, 0, "some elites at mile 90");
            Assert.Less(elites, late.Length / 2, "but most riders are ordinary");
            Assert.IsTrue(late.Where(e => e.elite > 0).All(e => e.elite >= 1 && e.elite <= 3));
        }

        [Test]
        public void AnEliteIsTougherAndPaysThreeTimesTheScrip()
        {
            var late = Riders(On(0, "gatling"), 90);
            var plain = late.First(e => e.elite == 0 && e.kind == "sledge");
            var elite = late.First(e => e.elite == (int)Elite.Armoured || e.elite == (int)Elite.Swift);
            Assert.AreEqual(plain.hpMax * Roster.EliteHp, elite.hpMax, plain.hpMax * 0.01);

            double Bounty(int kind)
            {
                var s = On(0, "gatling");
                s.Run.mile = 40;
                double before = s.Run.scrip;
                Put(s, "sledge", Railroad.CarX(1), 4, 0.5, kind);
                for (int i = 0; i < 8; i++) s.Tick(0.25);
                return s.Run.scrip - before;
            }
            double ordinary = Bounty(0), wanted = Bounty((int)Elite.Wanted);
            Assert.Greater(ordinary, 0);
            Assert.AreEqual(ordinary * Roster.EliteBounty, wanted, ordinary * 0.05);
        }

        [Test]
        public void AnArmouredEliteShrugsOffPartOfEveryBlowAndASwiftOneOutrunsTheRest()
        {
            double Lost(int elite)
            {
                var s = On(0, "gatling");
                s.State.upgrades.RemoveAll(u => u.id == "crit");
                var e = Put(s, "sledge", Railroad.CarX(1), 6, 1e9, elite);
                for (int i = 0; i < 12; i++) s.Tick(0.25);
                return e.hpMax - e.hp;
            }
            double plain = Lost(0), armoured = Lost((int)Elite.Armoured);
            Assert.Greater(plain, 0);
            Assert.Less(armoured, plain * 0.8, "an armoured elite takes less");

            double Closed(int elite)
            {
                var s = On(0);
                var e = Put(s, "sledge", -6, 60, 1e9, elite);
                for (int i = 0; i < 8; i++) s.Tick(0.25);
                return 60 - Math.Abs(e.z);
            }
            Assert.AreEqual(Closed(0) * Roster.SwiftPace, Closed((int)Elite.Swift), Closed(0) * 0.1);
        }

        [Test]
        public void DustStormsOnTheBadlandsCutTheGunsReach()
        {
            var s = On(1, "gatling");
            Assert.AreEqual("dust", Roster.Routes[1].Rule);
            s.Run.time = 0;
            Assert.IsFalse(s.DustUp);
            s.Run.time = Roster.DustEvery - 1;
            Assert.IsTrue(s.DustUp);

            // A raider at 90% of the Gatling's reach: shot in clear air, out of reach in the dust.
            double reach = Roster.Car("gatling").Range * 0.9;
            double Lost(double time)
            {
                var t = On(1, "gatling");
                t.Run.time = time;
                var e = Put(t, "sledge", Railroad.CarX(1), reach, 1e9);
                t.Tick(0.25);
                return e.hpMax - e.hp;
            }
            Assert.Greater(Lost(1), 0);
            Assert.AreEqual(0, Lost(Roster.DustEvery - Roster.DustLasts + 1));

            Assert.IsFalse(On(0).DustUp, "only on the Badlands");
        }

        [Test]
        public void RaidersRideOutOfThePinesCloserOnTheHighPass()
        {
            double Ring(int route)
            {
                var riders = Riders(On(route, "gatling"), 12, 30);
                return riders.Where(e => !Roster.Enemy(e.kind).Rail).Select(e => Math.Abs(e.z)).Max();
            }
            Assert.AreEqual("pines", Roster.Routes[2].Rule);
            Assert.Less(Ring(2), Ring(0) * 0.8);
        }

        [Test]
        public void TheSaltFlatsComeInWavesWithQuietSpellsBetween()
        {
            var s = On(3);
            s.Run.time = 1; Assert.IsTrue(s.SurgeOn);
            s.Run.time = Roster.SurgeLasts + 1; Assert.IsFalse(s.SurgeOn);
            var p = On(0); p.Run.time = 1; Assert.IsFalse(p.SurgeOn, "only on the Salt Flats");
            Assert.AreEqual("baron", Roster.Routes[4].Rule);
        }

        [Test]
        public void CrossfireRewardsAGatlingAndACannonSideBySide()
        {
            var s = On(0, "gatling", "cannon", "supply");
            double before = s.ShotDamage(s.Run.cars[1]);
            s.Run.cards.Add(new Pick { card = "crossfire", rarity = 0 });
            Assert.AreEqual(before * (1 + Roster.Card("crossfire").Amount), s.ShotDamage(s.Run.cars[1]), before * 0.01);

            var apart = On(0, "gatling", "supply", "cannon");
            double plain = apart.ShotDamage(apart.Run.cars[1]);
            apart.Run.cards.Add(new Pick { card = "crossfire", rarity = 0 });
            Assert.AreEqual(plain, apart.ShotDamage(apart.Run.cars[1]), 1e-9, "not side by side: nothing");
        }

        [Test]
        public void RelayLinesCarryTheSupplyCarsBoostTwoWagonsOut()
        {
            double Rate(bool relay)
            {
                var s = On(0, "gatling", "cannon", "supply");
                if (relay) s.Run.cards.Add(new Pick { card = "relay", rarity = 0 });
                var e = Put(s, "sledge", Railroad.CarX(1), 6, 1e12);
                for (int i = 0; i < 40; i++) s.Tick(0.25);
                return e.hpMax - e.hp;
            }
            Assert.Greater(Rate(true), Rate(false) * 1.05, "the Gatling, two from the Supply Car, fires faster");
        }

        [Test]
        public void TheSpotterLetsEveryGunHitTheSharpshootersMarkHarder()
        {
            double Lost(bool spotter)
            {
                var s = On(0, "rifle", "gatling");
                if (spotter) s.Run.cards.Add(new Pick { card = "spotter", rarity = 0 });
                var e = Put(s, "sledge", Railroad.CarX(1), 8, 1e12);
                for (int i = 0; i < 40; i++) s.Tick(0.25);
                return e.hpMax - e.hp;
            }
            Assert.Greater(Lost(true), Lost(false) * 1.1);
        }
    }
}
