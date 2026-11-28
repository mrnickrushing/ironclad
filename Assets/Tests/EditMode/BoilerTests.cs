using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The firebox mini-game: shovel coal in while the needle is on the mark.</summary>
    public class BoilerTests
    {
        static Sim Run()
        {
            var s = TestGame.New();
            s.StartRun();
            s.Run.queue.Clear(); s.Run.spawnGap = 1e9;
            return s;
        }

        /// <summary>Moves the needle's clock so the needle stands this far from the mark.</summary>
        static void NeedleOff(Sim s, double off)
        {
            double want = s.Run.sweet + off;
            s.Run.needleAt = want / 2 * Content.NeedlePeriod;      // on the way up the needle is at 2t/period
            s.Run.shovelIn = 0;
            Assert.AreEqual(want, s.Needle, 1e-9);
        }

        [Test]
        public void ABankedFireChangesNothing()
        {
            var s = Run();
            for (int i = 0; i < 40; i++) s.Tick(0.5);
            Assert.AreEqual(Content.BoilerFloor, s.Run.pressure, 1e-9, "it settles to a banked fire");
            Assert.AreEqual(1, s.BoilerRate, 1e-9, "and the guns fire as they always did");
            Assert.IsFalse(s.FullSteam);
        }

        [Test]
        public void TheNeedleDecidesHowTheShovelGoesIn()
        {
            var s = Run();
            double p = s.Run.pressure;
            NeedleOff(s, 0.02);
            Assert.AreEqual(Shovel.Perfect, s.Stoke());
            Assert.AreEqual(p + Content.ShovelPerfect, s.Run.pressure, 1e-9);
            Assert.AreEqual(Shovel.None, s.Stoke(), "the fireman needs a moment between shovels");
            p = s.Run.pressure;
            NeedleOff(s, s.Run.sweet > 0.5 ? -0.12 : 0.12);
            Assert.AreEqual(Shovel.Good, s.Stoke());
            Assert.AreEqual(p + Content.ShovelGood, s.Run.pressure, 1e-9);
            Assert.AreEqual(0, s.Run.streak, "a good shovel ends a perfect run");
            p = s.Run.pressure;
            NeedleOff(s, s.Run.sweet > 0.5 ? -0.3 : 0.3);
            Assert.AreEqual(Shovel.Clinker, s.Stoke());
            Assert.AreEqual(p - Content.ShovelClinker, s.Run.pressure, 1e-9, "a clinker chokes the fire");
            Assert.AreEqual(3, s.Run.shovels);
            Assert.AreEqual(1, s.State.perfects);
        }

        [Test]
        public void FivePerfectShovelsInARowGiveAFullHeadOfSteam()
        {
            var s = Run();
            bool steam = false, valve = false;
            s.Stoked += (q, v, st) => { steam |= st; valve |= v; };
            for (int i = 0; i < Content.SteamStreak; i++)
            {
                s.Run.pressure = 0.5;       // keep the valve shut while counting
                NeedleOff(s, 0);
                Assert.AreEqual(Shovel.Perfect, s.Stoke());
            }
            Assert.IsTrue(steam);
            Assert.IsTrue(s.FullSteam);
            Assert.AreEqual(Content.SteamRate, s.BoilerRate / (1 + Content.BoilerRate * s.SteamUp), 1e-9);
            for (int i = 0; i < 20; i++) s.Tick(0.5);
            Assert.IsFalse(s.FullSteam, "it lasts eight seconds");
            Assert.AreEqual(1, s.State.steams);
            Assert.IsFalse(valve);
        }

        [Test]
        public void TheLongestRunOfPerfectShovelsIsKeptForTheFiremansBoard()
        {
            var s = Run();
            for (int i = 0; i < 7; i++) { s.Run.pressure = 0.4; NeedleOff(s, 0); Assert.AreEqual(Shovel.Perfect, s.Stoke()); }
            Assert.AreEqual(7, s.State.bestChain, "a full head of steam doesn't end it");
            NeedleOff(s, s.Run.sweet > 0.5 ? -0.12 : 0.12);
            Assert.AreEqual(Shovel.Good, s.Stoke());
            Assert.AreEqual(0, s.Run.chain);
            for (int i = 0; i < 3; i++) { s.Run.pressure = 0.4; NeedleOff(s, 0); s.Stoke(); }
            Assert.AreEqual(7, s.State.bestChain, "the best is kept");
        }

        [Test]
        public void CrammingTheFireLiftsTheSafetyValve()
        {
            var s = Run();
            bool valve = false;
            s.Stoked += (q, v, st) => valve |= v;
            s.Run.pressure = 0.95; s.Run.streak = 3;
            NeedleOff(s, 0);
            Assert.AreEqual(Shovel.Perfect, s.Stoke());
            Assert.IsTrue(valve);
            Assert.AreEqual(Content.ValveTo, s.Run.pressure, 1e-9);
            Assert.AreEqual(0, s.Run.streak, "and the streak is lost");
        }

        [Test]
        public void AHotBoilerMakesTheGunsFireFaster()
        {
            int Shots(double pressure)
            {
                var s = Run();
                s.Run.enemies.Add(new EnemyState { id = 900, kind = "sledge", x = -3, z = 6, hp = 1e9, hpMax = 1e9, damage = 0, cooldown = 99, stun = 999 });
                int n = 0; s.Fired += (car, x, z, crit) => n++;
                for (int i = 0; i < 200; i++) { s.Run.pressure = pressure; s.Tick(0.1); }
                return n;
            }
            double ratio = Shots(Content.ValveAt) / (double)Shots(Content.BoilerFloor);
            Assert.AreEqual(1 + Content.BoilerRate, ratio, 0.04);
        }

        [Test]
        public void TheGaugeRunsOnRealTimeAtAnyRunningSpeed()
        {
            var a = Run(); var b = Run();
            b.State.upgrades.Add(new Level { id = "speed", level = 3 }); b.State.speed = 3;
            Assert.Greater(b.Speed, a.Speed);
            for (int i = 0; i < 17; i++) { a.Tick(0.1); b.Tick(0.1); }
            Assert.AreEqual(a.Needle, b.Needle, 1e-9);
            Assert.AreEqual(a.Run.pressure, b.Run.pressure, 1e-9);
        }

        [Test]
        public void OnAutoTheFiremanKeepsAWorkingFire()
        {
            var s = Run();
            s.State.auto = true;
            for (int i = 0; i < 120; i++) s.Tick(0.5);
            Assert.GreaterOrEqual(s.Run.pressure, Content.BoilerHot - 0.05);
            Assert.Less(s.BoilerRate, 1.1, "a working fire, never a hot one");
            Assert.AreEqual(0, s.State.perfects, "perfect shovels are the player's");
        }

        [Test]
        public void ARunPlaysTheSameAtAnyFrameRateWithTheBoilerBanked()
        {
            var a = Run(); var b = Run();
            a.Run.spawnGap = b.Run.spawnGap = 1;
            for (int i = 0; i < 2; i++) { a.Run.queue.Add("outrider"); b.Run.queue.Add("outrider"); }
            for (int i = 0; i < 100; i++) a.Tick(0.5);
            for (int i = 0; i < 5000; i++) b.Tick(0.01);
            Assert.AreEqual(a.Run.kills, b.Run.kills);
            Assert.AreEqual(a.Run.pressure, b.Run.pressure, 1e-9);
        }
    }
}
