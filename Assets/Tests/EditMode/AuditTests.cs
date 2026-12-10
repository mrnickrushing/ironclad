using System;
using System.Linq;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The fixes from the 1.0.2 audit: the trial's own train at its stations, a pack paid in full when a
    /// restore and its receipt arrive together, and the rest that follow.</summary>
    public class AuditTests
    {
        static Railroad Campaign(params string[] train)
        {
            var s = Bench.New();
            s.State.best[0] = 25;
            s.State.upgrades.Add(new Rung { id = "slots", level = 8 });
            foreach (var id in train.Distinct()) if (!s.Built(id)) s.State.cars.Add(new Rung { id = id, level = 1 });
            s.State.train = train.ToList();
            return s;
        }

        /// <summary>Brings the run into its first station, as the end of mile 10 does, with the card already taken.</summary>
        static void ToStation(Railroad s)
        {
            var r = s.Run;
            r.mile = Roster.StationEvery; r.phase = (int)Stage.Station;
            r.enemies.Clear(); r.queue.Clear(); r.offer.Clear();
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(8)]
        public void ATrialStationShowsTheTrialsTrainAndMovesNothing(int wagons)
        {
            var pool = new[] { "gatling", "cannon", "rifle", "supply", "gatling", "cannon", "rifle", "supply" };
            var s = Campaign(pool.Take(wagons).ToArray());
            var home = s.State.train.ToList();
            Assert.IsTrue(s.StartTrial());
            ToStation(s);
            Assert.IsTrue(s.AtStation);
            var trial = s.TrialRunning.Cars;
            CollectionAssert.AreEqual(trial, s.RideOrder, "the station shows the trial's own wagons");
            Assert.AreEqual(s.RideOrder.Count, s.TrainGifts().Length, "one gift for each wagon shown");
            Assert.IsFalse(s.CanRecouple);
            for (int a = 0; a < 8; a++) for (int b = 0; b < 8; b++) Assert.IsFalse(s.Shunt(a, b), "nothing shunts in a trial");
            Assert.IsEmpty(s.ShuntPreview(0, 1));
            CollectionAssert.AreEqual(home, s.State.train, "the campaign train is untouched");
            CollectionAssert.AreEqual(new[] { "engine" }.Concat(trial).ToArray(), s.Run.cars.Select(c => c.type).ToArray(), "and so is the trial's");
        }

        [Test]
        public void TheCampaignStillShuntsAtAStation()
        {
            var s = Campaign("gatling", "cannon", "supply");
            Assert.IsTrue(s.CanRecouple);
            Assert.IsTrue(s.Shunt(0, 2));
            CollectionAssert.AreEqual(new[] { "cannon", "supply", "gatling" }, s.State.train);
            CollectionAssert.AreEqual(s.State.train, s.RideOrder);
        }

        const string Pack = "ironclad.starter";

        [Test]
        public void ARestoreThatArrivesBeforeThePacksReceiptStillPaysItsContents()
        {
            var s = Bench.New();
            double gems = s.State.gems, steel = s.State.steel;
            int ticket = s.OpenSale(Pack);
            // Sign-in hands over ownership first (an older build's order, or any path that restores early)...
            s.State.openTickets.Clear(); s.ReissueHeld(new[] { Pack }); s.State.openTickets.Add(new OpenTicket { item = Pack, opened = Bench.FixedNow, id = ticket });
            Assert.IsTrue(s.Holds(Pack));
            // ...then the receipt for the purchase this save was waiting on.
            var paid = s.SquareBooks(new[] { new PaidSlip(Pack, "t-1", Bench.FixedNow + 5) });
            Assert.AreEqual(1, paid.Count, "the pack's contents arrive");
            Assert.AreEqual(gems + 250, s.State.gems);
            Assert.Greater(s.State.steel, steel);
            Assert.IsFalse(s.SalesOpen);
            Assert.AreEqual(0, s.SquareBooks(new[] { new PaidSlip(Pack, "t-1", Bench.FixedNow + 5) }).Count, "once");
            double after = s.State.gems;
            s.OpenSale(Pack);
            Assert.AreEqual(0, s.SquareBooks(new[] { new PaidSlip(Pack, "t-2", Bench.FixedNow + 9) }).Count, "a one-time pack pays once");
            Assert.AreEqual(after, s.State.gems);
        }

        [Test]
        public void ARestoreLeavesAPendingPackToItsReceipt()
        {
            var s = Bench.New();
            double gems = s.State.gems;
            s.OpenSale(Pack);
            Assert.AreEqual(0, s.ReissueHeld(new[] { Pack }), "pending here: left for its receipt");
            Assert.IsTrue(s.SalesOpen);
            Assert.AreEqual(1, s.SquareBooks(new[] { new PaidSlip(Pack, "t-9", Bench.FixedNow + 3) }).Count);
            Assert.AreEqual(gems + 250, s.State.gems);
            Assert.IsTrue(s.Holds(Pack));
            Assert.AreEqual(0, s.ReissueHeld(new[] { Pack }), "owned already");
        }

        [Test]
        public void EraseAndRestoreStillMintsNothing()
        {
            var s = Bench.New();
            double gems = s.State.gems;
            Assert.AreEqual(1, s.ReissueHeld(new[] { Pack }));
            Assert.AreEqual(gems, s.State.gems, "ownership only");
            Assert.AreEqual(0, s.SquareBooks(new[] { new PaidSlip(Pack, "old", Bench.FixedNow - 86400) }).Count, "no purchase pending here");
            Assert.AreEqual(gems, s.State.gems);
        }

        /// <summary>Plays a trial the same way every time: ticks, the first card at each station, on until it ends.</summary>
        static void PlayOut(Railroad s, int ticks)
        {
            for (int i = 0; i < ticks && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) { s.TakeCard(0); s.Depart(); } }
        }

        [Test]
        public void ATrialIsPlayedOnEqualTermsAndLeavesTheCampaignsLuckAlone()
        {
            var fresh = Campaign("gatling");
            var mature = Campaign("gatling");
            foreach (var p in Railroad.Posters) mature.State.posters.Add(new Tally { id = p.Id, v = 3 });
            mature.State.charters = 12;
            uint home = mature.State.seed = 424242;
            Assert.IsTrue(fresh.StartTrial()); Assert.IsTrue(mature.StartTrial());
            PlayOut(fresh, 600); PlayOut(mature, 600);
            Assert.AreEqual(fresh.Run.scrip, mature.Run.scrip, 1e-9, "the same scrip for the same play");
            Assert.AreEqual(fresh.Run.kills, mature.Run.kills);
            Assert.AreEqual(fresh.Run.hull, mature.Run.hull, 1e-9);
            mature.Retire(); mature.CloseRun();
            Assert.AreEqual(home, mature.State.seed, "the campaign's luck is back as it was");
        }

        [Test]
        public void GivingUpAtTheMileTenStationCountsMileTen()
        {
            var s = Campaign("gatling");
            Assert.IsTrue(s.StartTrial());
            var r = s.Run;
            r.cleared = Roster.StationEvery; r.mile = Roster.StationEvery; r.phase = (int)Stage.Station;
            Assert.IsTrue(s.Retire());
            Assert.AreEqual(Roster.StationEvery, s.ClearedMile);
            Assert.IsTrue(s.CloseRun());
            Assert.AreEqual(Roster.StationEvery, s.TrialBest, "mile 10 banked");
            Assert.Contains(Railroad.TrialTitles[0], s.State.titles, "and the first title with it");
        }

        [Test]
        public void TheClearedMileFollowsTheRun()
        {
            var s = Campaign("gatling");
            s.StartRun();
            Assert.AreEqual(0, s.ClearedMile, "nothing finished yet");
            for (int i = 0; i < 40000 && s.Run.mile < 3 && !s.RunEnded; i++) s.Tick(0.5);
            Assume.That(s.Run.mile >= 3);
            Assert.AreEqual(s.Run.mile - 1, s.ClearedMile);
            // A run saved before the field existed: the mile before, or the station's own.
            var old = new RunState { mile = 7 }; Assert.AreEqual(6, Railroad.Cleared(old));
            old.phase = (int)Stage.Station; old.mile = 10; Assert.AreEqual(10, Railroad.Cleared(old));
        }

        [Test]
        public void TheTrialWeekTurnsAtMondayMidnightUtcWhateverTheTimeZone()
        {
            // Monday 6 November 2023, 00:00 UTC.
            const double monday = 1_699_228_800;
            var a = Bench.New(monday - 1); var b = Bench.New(monday + 1);
            Assert.AreEqual(a.Week + 1, b.Week);
            var west = Bench.New(monday + 1); west.UtcOffset = -8 * 3600;      // still Sunday afternoon on the Pacific coast
            Assert.AreEqual(b.Week, west.Week, "the same week everywhere at the same moment");
        }

        [Test]
        public void ARematchStartsFromTheTrainAsItRolledIntoTheBossMile()
        {
            var s = Campaign("gatling");
            s.StartRun();
            var r = s.Run;
            // Roll to the mile before the first boss, then into the boss's mile.
            for (int i = 0; i < 200000 && r.mile < Roster.StationEvery && !s.RunEnded; i++) { s.Tick(0.5); if (s.AtStation) s.PassStation(); r.hull = r.hullMax; }
            Assume.That(r.mile == Roster.StationEvery && !s.RunEnded);
            var e = r.bossEntry;
            Assert.IsTrue(e.kept, "the boss mile's entry is noted");
            Assert.AreEqual(r.cars.Count, e.plating.Count);
            // Lose the boss mile.
            for (int i = 0; i < 200000 && !s.RunEnded; i++) { r.hull = Math.Min(r.hull, r.hullMax * 0.02); s.Tick(0.5); if (s.AtStation) break; }
            Assume.That(s.RunEnded && s.CanRematch);
            Assert.IsTrue(s.StartRematch());
            long campaign = s.State.rematch.entry.homeSeed;
            Assert.GreaterOrEqual(campaign, 0);
            var p = s.Run;
            Assert.AreEqual(e.hull, p.hull / p.hullMax, 1e-6, "the hull it rolled in with");
            for (int i = 1; i < p.cars.Count; i++)
                Assert.AreEqual(e.plating[i], p.cars[i].plating / p.cars[i].platingMax, 1e-6, "car " + i + "'s plating");
            Assert.AreEqual(e.pressure, p.pressure, 1e-9);
            Assert.AreEqual((uint)e.seed, s.State.seed, "the same luck as the real mile");
            s.Retire(); s.CloseRun();
            Assert.AreEqual((uint)campaign, s.State.seed, "the campaign's luck is untouched by the practice");
        }

        [Test]
        public void TheFormationPreviewCountsWhatTheFightCounts()
        {
            var s = Campaign("supply", "rifle", "gatling", "cannon");
            s.StartRun();
            var r = s.Run;
            double plain = s.TrainGifts()[2].Haste;
            Assert.AreEqual(0, plain, 1e-9, "two places from the supply car: nothing without Relay Lines");
            r.cards.Add(new Pick { card = "relay", rarity = 0 });
            r.cards.Add(new Pick { card = "crossfire", rarity = 0 });
            var g = s.TrainGifts();
            double relay = Roster.Card("relay").Amount * Roster.Mult(Roster.Card("relay"), 0);
            Assert.AreEqual(g[1].Haste * relay, g[2].Haste, 1e-9, "Relay Lines reaches the Gatling two places out");
            Assert.Greater(g[2].Damage, 0, "Crossfire: the Gatling beside the Cannon");
            Assert.Greater(g[3].Damage, 0, "and the Cannon beside the Gatling");
            // The damage the preview promises is the damage the fight deals.
            var gat = r.cars[3];
            double with = s.ShotDamage(gat);
            r.cars[4].down = true;
            Assert.AreEqual(with / (1 + g[2].Damage), s.ShotDamage(gat), 1e-9);
            var knocked = s.TrainGifts();
            Assert.AreEqual(0, knocked[2].Damage, 1e-9, "a knocked-out Cannon gives no Crossfire");
            r.cars[1].down = true;
            Assert.AreEqual(0, s.TrainGifts()[0].Haste + s.TrainGifts()[2].Haste, 1e-9, "a knocked-out supply car gives nothing");
            Assert.AreEqual(0, s.TrainGifts()[0].Shield, 1e-9);
        }
    }
}
