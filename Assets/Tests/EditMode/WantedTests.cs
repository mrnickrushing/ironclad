using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The Wanted board: kills by poster, tiers claimed for gems, and the bounty they leave on a raider.</summary>
    public class WantedTests
    {
        static Railroad Ready()
        {
            var s = Bench.New();
            s.State.upgrades.Add(new Rung { id = "slots", level = 6 });
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        static EnemyState Put(Railroad s, string kind, double hp, int elite = 0)
        {
            var e = new EnemyState { id = 950 + s.Run.enemies.Count, kind = kind, x = Railroad.CarX(1), z = 4, hp = hp, hpMax = hp, damage = 1, cooldown = 99, elite = elite };
            s.Run.enemies.Add(e);
            return e;
        }

        static void Fight(Railroad s) { for (int i = 0; i < 12; i++) s.Tick(0.25); }

        [Test]
        public void EveryPosterIsARealRaiderOrEliteWithThreeRisingTiers()
        {
            foreach (var p in Railroad.Posters)
            {
                Assert.AreEqual(3, p.Goals.Length, p.Id);
                Assert.AreEqual(p.Goals.Length, p.Gems.Length, p.Id);
                for (int i = 1; i < p.Goals.Length; i++) Assert.Greater(p.Goals[i], p.Goals[i - 1], p.Id);
                if (!p.Elite) Assert.IsNotNull(Roster.Enemy(p.Id), p.Id);
            }
            foreach (var b in Roster.Bosses) Assert.IsNotNull(Railroad.Poster(b), "a poster for " + b);
            Assert.AreEqual(Railroad.Posters.Count, Railroad.Posters.Select(p => p.Id).Distinct().Count());
        }

        [Test]
        public void KillsGoOnTheBoardAndAnEliteCountsTwice()
        {
            var s = Ready();
            Put(s, "sledge", 0.5);
            Put(s, "sledge", 0.5, (int)Elite.Swift);
            Fight(s);
            Assert.AreEqual(2, s.WantedKills("sledge"));
            Assert.AreEqual(1, s.WantedKills("swift"));
            Assert.AreEqual(0, s.WantedKills("armoured"));
        }

        [Test]
        public void ATierIsClaimedOnceForItsGemsAndLeavesABountyForGood()
        {
            var s = Ready();
            var p = Railroad.Poster("sledge");
            Assert.IsFalse(s.PosterReady(p));
            Assert.IsFalse(s.ClaimPoster("sledge"), "nothing to claim yet");
            s.State.wanted.Add(new Tally { id = "sledge", v = p.Goals[0] });
            Assert.IsTrue(s.PosterReady(p));
            Assert.AreEqual(1, s.PostersReady);
            long gems = s.State.gems;
            Assert.IsTrue(s.ClaimPoster("sledge"));
            Assert.AreEqual(gems + p.Gems[0], s.State.gems);
            Assert.AreEqual(1, s.PosterTier("sledge"));
            Assert.IsFalse(s.ClaimPoster("sledge"), "the next tier wants more kills");

            double Bounty(Railroad t)
            {
                double before = t.Run.scrip;
                Put(t, "sledge", 0.5);
                Fight(t);
                return t.Run.scrip - before;
            }
            double plain = Bounty(Ready()), wanted = Bounty(s);
            Assert.AreEqual(plain * (1 + Railroad.PosterBounty), wanted, plain * 0.01);
        }

        [Test]
        public void TheBaronRidesOnHisOwnLineEveryFiftiethMileAndPaysMoreSeals()
        {
            int canyon = Roster.Routes.FindIndex(r => r.Rule == "baron");
            Assert.AreEqual("baron", Railroad.BossKind(50, canyon));
            Assert.AreEqual("baron", Railroad.BossKind(100, canyon));
            Assert.AreNotEqual("baron", Railroad.BossKind(40, canyon));
            Assert.AreNotEqual("baron", Railroad.BossKind(50, 0), "only on Black Canyon");
            Assert.AreEqual("boss", Railroad.BossKind(50), "the first line keeps its turns");

            var s = Bench.New();
            for (int i = 0; i < canyon; i++) s.State.best[i] = 999;
            Assert.IsTrue(s.ChooseRoute(canyon));
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            s.Run.mile = 50; s.Run.mileTime = 2.5; s.Run.startBest = 60;
            s.Tick(0.1);
            Assert.AreEqual("baron", s.Run.bossKind);
            var baron = s.Run.enemies.First(e => e.kind == "baron");
            Assert.AreEqual(Roster.Enemy("baron").Escorts, s.Run.enemies.Count(e => e.escort));
            foreach (var e in s.Run.enemies) e.hp = e.escort ? 0 : e.hp;
            baron.hp = 0.001; baron.x = Railroad.CarX(1); baron.z = 4;
            int seals = s.State.seals;
            for (int i = 0; i < 8 && baron.hp > 0; i++) s.Tick(0.25);
            Assert.AreEqual(0, baron.hp);
            Assert.AreEqual(seals + 1 + Roster.BaronSeals, s.State.seals);
            Assert.IsNotNull(Railroad.Poster("baron"), "and a poster for him");
        }

        [Test]
        public void APracticeCountsNothing()
        {
            var s = Ready();
            s.Run.practice = true;
            Put(s, "sledge", 0.5);
            Fight(s);
            Assert.AreEqual(0, s.WantedKills("sledge"));
        }

        [Test]
        public void AnOldSaveWithoutTheBoardLoads()
        {
            var w = Waybill.New();
            w.wanted = null; w.posters = null;
            var s = new Railroad(w);
            Assert.AreEqual(0, s.WantedKills("sledge"));
            Assert.AreEqual(0, s.PostersReady);
        }
    }
}
