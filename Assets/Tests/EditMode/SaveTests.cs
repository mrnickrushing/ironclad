#if UNITY_5_3_OR_NEWER
using System.Linq;
using Ironclad.Core;
using NUnit.Framework;
using UnityEngine;

namespace Ironclad.Tests
{
    /// <summary>The save as the game writes it (JsonUtility): a run in progress comes back and plays on the same.</summary>
    public class SaveTests
    {
        [Test]
        public void ARunInProgressSurvivesTheSaveAndPlaysOnTheSame()
        {
            var a = Bench.New();
            a.State.cars.Add(new Rung { id = "cannon", level = 2 }); a.State.train.Add("cannon");
            a.StartRun();
            for (int i = 0; i < 300; i++) a.Tick(0.2);
            a.FieldUpgrade(1);
            var copy = JsonUtility.FromJson<Waybill>(JsonUtility.ToJson(a.State));
            var b = new Railroad(copy); b.WallClock = a.WallClock;
            Assert.IsNotNull(b.Run);
            Assert.AreEqual(a.Run.mile, b.Run.mile);
            Assert.AreEqual(a.Run.enemies.Count, b.Run.enemies.Count);
            Assert.AreEqual(a.Run.cars.Select(c => c.type).ToArray(), b.Run.cars.Select(c => c.type).ToArray());
            for (int i = 0; i < 200; i++) { a.Tick(0.2); b.Tick(0.2); }
            Assert.AreEqual(a.Run.kills, b.Run.kills);
            Assert.AreEqual(a.Run.scrip, b.Run.scrip, 1e-6);
        }

        [Test]
        public void NoRunComesBackAsNoRun()
        {
            var a = Bench.New();
            var copy = JsonUtility.FromJson<Waybill>(JsonUtility.ToJson(a.State));
            var b = new Railroad(copy);
            Assert.IsNull(b.Run);
            Assert.IsTrue(b.StartRun());
        }

        [TestCase(-5)]
        [TestCase(999)]
        public void DamagedRunRouteIsRepairedBeforeSimulationUsesIt(int route)
        {
            var state = Waybill.New();
            state.run = new RunState { route = route };
            state.run.cars.Add(new CarState { type = "engine" });

            state.Tidy();
            var sim = new Railroad(state);
            Assert.That(state.run.route, Is.InRange(0, Roster.Routes.Count - 1));
            Assert.DoesNotThrow(() => { var ignored = sim.Route; var ignoredMile = sim.ExpressMile; });
        }
    }
}
#endif
