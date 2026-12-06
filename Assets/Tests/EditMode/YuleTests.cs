using System;
using System.Linq;
using System.Reflection;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>Christmas on the line: the season by the player's own date, the twelve presents, the Snowbound Pass,
    /// December's trials and the two things for sale.</summary>
    public class YuleTests
    {
        static double At(int month, int day, int hour = 12, int year = 2026) { return new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(); }

        /// <summary>A player past the first lesson and the first run, the clock movable through <paramref name="clock"/>.</summary>
        static Railroad Player(double[] clock)
        {
            var s = new Railroad(Waybill.New()) { WallClock = () => clock[0] };
            s.State.lessonStep = 1; s.State.runs = 1;
            return s;
        }

        static void Call(Railroad s, string method) { typeof(Railroad).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(s, null); }

        /// <summary>Rolls the run on to the end of mile <paramref name="mile"/>, with no raiders.</summary>
        static void RollTo(Railroad s, int mile)
        {
            while (s.Run.mile <= mile && s.Running)
            {
                s.Run.queue.Clear(); s.Run.enemies.Clear(); s.Run.mileTime = 1e6;
                s.Tick(0.1);
                if (s.AtStation) { s.TakeCard(0); s.Depart(); }
            }
        }

        [Test]
        public void TheSeasonRunsFromTheFirstToTheTwentySixthByThePlayersOwnDate()
        {
            var t = new[] { At(11, 30, 23) }; var s = Player(t);
            Assert.IsFalse(s.YuleSeason);
            t[0] = At(12, 1, 0); Assert.IsTrue(s.YuleSeason); Assert.AreEqual(26, s.YuleDaysLeft);
            t[0] = At(12, 26, 23); Assert.IsTrue(s.YuleSeason); Assert.AreEqual(1, s.YuleDaysLeft);
            t[0] = At(12, 27, 0); Assert.IsFalse(s.YuleSeason); Assert.AreEqual(0, s.YuleDaysLeft);
            t[0] = At(11, 30, 23); s.UtcOffset = 9 * 3600; Assert.IsTrue(s.YuleSeason, "already the 1st in Tokyo");
            var fresh = new Railroad(Waybill.New()) { WallClock = () => At(12, 5) };
            Assert.IsTrue(fresh.YuleSeason); Assert.IsFalse(fresh.YuleActive, "not before the first lesson and run");
            Assert.IsFalse(fresh.YuleCardDue);
        }

        [Test]
        public void TheFirstRunOfTheDayDeliversItsPresentAtMileFive()
        {
            var t = new[] { At(12, 6) }; var s = Player(t);
            s.StartRun();
            Assert.IsTrue(s.PresentAboard);
            int got = 0; s.PresentDelivered += n => got = n;
            RollTo(s, Railroad.PresentMile - 1);
            Assert.AreEqual(0, s.PresentsDelivered, "not before mile 5");
            RollTo(s, Railroad.PresentMile);
            Assert.AreEqual(1, got); Assert.AreEqual(1, s.PresentsWaiting);
            Assert.IsFalse(s.PresentAboard, "one a day");
            s.Run.hull = 0; Call(s, "EndRun"); s.CloseRun();
            s.StartRun(); RollTo(s, 7);
            Assert.AreEqual(1, s.PresentsDelivered, "the second run of the day carries none");
            s.Run.hull = 0; Call(s, "EndRun"); s.CloseRun();

            int gems = s.State.gems; double steel = s.State.steel;
            var p = s.OpenPresent();
            Assert.AreSame(Railroad.Presents[0], p);
            Assert.Greater(s.State.steel, steel, "the first is steel, even on a line with no depot yet");
            Assert.AreEqual(gems, s.State.gems);
            Assert.IsNull(s.OpenPresent(), "nothing more waiting");

            // A trial carries no present.
            t[0] += 86400;
            s.State.best[0] = 30;
            Assert.IsTrue(s.StartTrial());
            Assert.IsFalse(s.PresentAboard);
        }

        [Test]
        public void TwelvePresentsAndTheLastIsTheHollyAndIvyLiveryWhichOutlastsTheSeason()
        {
            var t = new[] { At(12, 1) }; var s = Player(t);
            int gems = s.State.gems, seals = s.State.seals;
            for (int d = 0; d < 14; d++)
            {
                s.StartRun(); RollTo(s, Railroad.PresentMile);
                s.Run.hull = 0; Call(s, "EndRun"); s.CloseRun();
                t[0] += 86400;
            }
            Assert.AreEqual(12, s.PresentsDelivered, "twelve, however many days are played");
            for (int i = 0; i < 12; i++) Assert.IsNotNull(s.OpenPresent());
            Assert.AreEqual(gems + Railroad.Presents.Sum(p => p.Gems), s.State.gems);
            Assert.AreEqual(seals + Railroad.Presents.Sum(p => p.Seals), s.State.seals);
            Assert.IsTrue(s.SkinOwned("holly"));
            Assert.IsNotEmpty(s.PresentWords(Railroad.Presents[11]));

            // Presents delivered on the 26th can be opened until the 31st; next December starts again.
            var u = new[] { At(12, 26) }; var o = Player(u);
            o.StartRun(); RollTo(o, Railroad.PresentMile); o.Run.hull = 0; Call(o, "EndRun"); o.CloseRun();
            u[0] = At(12, 30); Assert.IsFalse(o.YuleActive); Assert.IsTrue(o.YuleOpen); Assert.IsTrue(o.YuleCardDue);
            Assert.IsNotNull(o.OpenPresent()); Assert.IsFalse(o.YuleOpen);
            t[0] = At(12, 2, 12, 2027);
            Assert.AreEqual(0, s.PresentsDelivered); Assert.IsTrue(s.SkinOwned("holly"), "the livery is kept");
        }

        [Test]
        public void TheSnowboundPassIsOfferedAtEveryJunctionUntilTakenAndOnlyAtChristmas()
        {
            var t = new[] { At(12, 10) }; var s = Player(t);
            s.StartRun();
            s.Run.mile = 2; Call(s, "OfferJunction");
            Assert.Contains("snowbound", s.Junction);
            Assert.AreEqual(3, s.Junction.Count, "the main line, one of the line's own and the pass");
            Assert.IsNotNull(s.OutlookOf("snowbound"));
            s.Run.leg.Add("snowbound");
            s.Run.mile = 6; Call(s, "OfferJunction");
            CollectionAssert.DoesNotContain(s.Junction, "snowbound", "once a leg");
            s.Run.mile = 9; s.Run.leg.Clear(); Call(s, "OfferJunction");
            CollectionAssert.DoesNotContain(s.Junction, "snowbound", "never as the boss's ground");

            var u = new[] { At(11, 20) }; var o = Player(u);
            o.StartRun(); o.Run.mile = 2; Call(o, "OfferJunction");
            CollectionAssert.DoesNotContain(o.Junction, "snowbound");
            var b = Roster.Branch("snowbound");
            Assert.AreEqual(2, b.Steel); Assert.Greater(b.Length, 1);
        }

        [Test]
        public void DecembersWeeksRunAChristmasTrial()
        {
            var t = new[] { At(12, 9) }; var s = Player(t);
            Assert.IsTrue(Railroad.YuleTrials.Contains(s.TrialNow));
            t[0] = At(12, 16); Assert.IsTrue(Railroad.YuleTrials.Contains(s.TrialNow));
            Assert.AreNotSame(Railroad.YuleTrials[0].Name, null);
            t[0] = At(11, 18); Assert.IsFalse(Railroad.YuleTrials.Contains(s.TrialNow));
            t[0] = At(1, 13, 12, 2027); Assert.IsFalse(Railroad.YuleTrials.Contains(s.TrialNow));
            foreach (var tr in Railroad.YuleTrials) { foreach (var c in tr.Cars) Assert.IsNotNull(Roster.Car(c), c); Assert.IsNotNull(Roster.Card(tr.Cards[0])); }
        }

        [Test]
        public void TheChristmasThingsAreOnSaleOnlyInTheSeasonAndTheStockingOnceAYear()
        {
            var t = new[] { At(12, 10) }; var s = Player(t);
            var livery = Railroad.WareOf(Railroad.LiveryWare); var stocking = Railroad.WareOf(Railroad.StockingWare);
            Assert.IsTrue(s.OnSale(livery)); Assert.IsTrue(s.OnSale(stocking));
            Assert.IsTrue(livery.OneOff); Assert.IsFalse(stocking.OneOff, "a stocking is bought again next year");

            int gems = s.State.gems;
            Assert.IsTrue(s.Fulfil(Railroad.LiveryWare, "t1"));
            Assert.IsTrue(s.SkinOwned("candle")); Assert.AreEqual("candle", s.State.skin, "put on at once");
            Assert.AreEqual(gems + livery.Gems, s.State.gems);
            Assert.IsTrue(Roster.Skin("candle").Lanterns);

            Assert.IsTrue(s.Fulfil(Railroad.StockingWare, "t2"));
            Assert.AreEqual(gems + livery.Gems + stocking.Gems, s.State.gems);
            Assert.GreaterOrEqual(s.State.steel, stocking.Steel);
            Assert.IsFalse(s.OnSale(stocking), "once this Christmas");
            Assert.IsTrue(s.OnSale(Railroad.WareOf("ironclad.gems.small")));

            t[0] = At(1, 10, 12, 2027);
            Assert.IsFalse(s.OnSale(livery)); Assert.IsFalse(s.OnSale(stocking));
            t[0] = At(12, 3, 12, 2027);
            Assert.IsTrue(s.OnSale(stocking), "next Christmas, another");

            // Restored on a new phone: the livery, without the gems again.
            var n = Player(t); int g = n.State.gems;
            Assert.IsTrue(n.Fulfil(Railroad.LiveryWare, null, restored: true));
            Assert.IsTrue(n.SkinOwned("candle")); Assert.AreEqual(g, n.State.gems);
        }

        [Test]
        public void AStockingBoughtBeforeTheBoardFirstOpensStaysBought()
        {
            // The shop sells it before the Christmas board has ever been read (a fresh save has no season yet).
            var t = new[] { At(12, 3) }; var s = Player(t);
            var stocking = Railroad.WareOf(Railroad.StockingWare);
            s.OpenSale(Railroad.StockingWare);
            Assert.IsTrue(s.Fulfil(Railroad.StockingWare, "s1"));
            Assert.IsTrue(s.StockingBought);
            Assert.AreEqual(0, s.PresentsDelivered);        // reading the board starts the season...
            Assert.IsTrue(s.StockingBought, "...and the purchase is still on the books");
            Assert.IsFalse(s.OnSale(stocking)); Assert.IsFalse(s.Buyable(stocking));
            Assert.IsTrue(s.Buyable(Railroad.WareOf(Railroad.LiveryWare)));
            Assert.IsTrue(s.Fulfil(Railroad.LiveryWare, "l1"));
            Assert.IsFalse(s.Buyable(Railroad.WareOf(Railroad.LiveryWare)), "owned");
            t[0] = At(12, 4, 12, 2027);
            Assert.IsTrue(s.Buyable(stocking), "next Christmas, another");
        }

        [Test]
        public void ALateStockingCountsForTheChristmasItWasOrderedIn()
        {
            // Ordered on the 20th, the receipt only found on New Year's Day.
            var t = new[] { At(12, 20) }; var s = Player(t);
            s.OpenSale(Railroad.StockingWare);
            t[0] = At(1, 1, 12, 2027);
            var paid = s.SquareBooks(new[] { new PaidSlip(Railroad.StockingWare, "late", At(12, 20, 12) + 30) });
            Assert.AreEqual(1, paid.Count);
            t[0] = At(12, 2, 12, 2027);
            Assert.IsFalse(s.StockingBought, "it was last Christmas's");
            Assert.IsTrue(s.OnSale(Railroad.WareOf(Railroad.StockingWare)));

            // Paid straight back with no receipt time: the pending order's time decides.
            var u = new[] { At(12, 26, 23) }; var o = Player(u);
            o.OpenSale(Railroad.StockingWare);
            u[0] = At(1, 2, 12, 2027);
            Assert.IsTrue(o.Fulfil(Railroad.StockingWare, "late2"));
            u[0] = At(12, 2, 12, 2027);
            Assert.IsFalse(o.StockingBought);
        }

        [Test]
        public void CancellingARetryLeavesTheEarlierAttemptWaitingForItsReceipt()
        {
            var t = new[] { At(12, 12) }; var s = Player(t);
            var stocking = Railroad.WareOf(Railroad.StockingWare);
            int gems = s.State.gems;
            int first = s.OpenSale(Railroad.StockingWare);             // the store took the order but never answered
            t[0] += 600;
            int retry = s.OpenSale(Railroad.StockingWare);             // ten minutes on, tried again and cancelled
            Assert.AreNotEqual(first, retry);
            s.CloseSale(retry);
            Assert.IsTrue(s.SalesOpen, "the first attempt is still pending");
            t[0] += 600;
            var paid = s.SquareBooks(new[] { new PaidSlip(Railroad.StockingWare, "first", At(12, 12) + 20) });
            Assert.AreEqual(1, paid.Count, "its receipt pays");
            Assert.AreEqual(gems + stocking.Gems, s.State.gems);
            Assert.IsFalse(s.SalesOpen);
            Assert.AreEqual(0, s.SquareBooks(new[] { new PaidSlip(Railroad.StockingWare, "first", At(12, 12) + 20) }).Count);
            Assert.IsFalse(s.Fulfil(Railroad.StockingWare, "first"), "once only");
            Assert.AreEqual(gems + stocking.Gems, s.State.gems);

            // Paid straight back: the answer closes its own attempt and leaves another pending.
            var o = Player(t);
            int a = o.OpenSale(Railroad.LiveryWare), b = o.OpenSale(Railroad.StockingWare), c = o.OpenSale(Railroad.StockingWare);
            Assert.IsTrue(o.Fulfil(Railroad.StockingWare, "c", ticket: c));
            Assert.AreEqual(2, o.State.openTickets.Count);
            Assert.IsTrue(o.State.openTickets.Exists(k => k.id == b)); Assert.IsTrue(o.State.openTickets.Exists(k => k.id == a));
            o.CloseSale(a); o.CloseSale(a);
            Assert.AreEqual(1, o.State.openTickets.Count);

            // Attempts saved before they were numbered get numbers on load.
            var w = Waybill.New();
            w.openTickets.Add(new OpenTicket { item = Railroad.StockingWare, opened = 1 });
            w.openTickets.Add(new OpenTicket { item = Railroad.StockingWare, opened = 2 });
            w.Tidy();
            Assert.Greater(w.openTickets[0].id, 0); Assert.AreNotEqual(w.openTickets[0].id, w.openTickets[1].id);
            var n = new Railroad(w) { WallClock = () => t[0] };
            Assert.Greater(n.OpenSale(Railroad.StockingWare), w.openTickets[1].id);
        }

        [Test]
        public void APresentBelongsToTheDepartureNotTheClock()
        {
            // Delivered at mile 5, then the run rolls on past midnight: no second present at mile 6.
            var t = new[] { At(12, 5, 23) }; var s = Player(t);
            s.StartRun(); RollTo(s, Railroad.PresentMile);
            Assert.AreEqual(1, s.PresentsDelivered);
            t[0] = At(12, 6, 0) + 600;
            Assert.IsFalse(s.PresentAboard);
            RollTo(s, Railroad.PresentMile + 2);
            Assert.AreEqual(1, s.PresentsDelivered, "one present a departure");
            s.Run.hull = 0; Call(s, "EndRun"); s.CloseRun();
            Assert.IsTrue(s.PresentAboard, "the 6th's first departure carries the 6th's");

            // Set off before midnight, mile 5 after it: that counts for the day it set off, so the new day still has one.
            var u = new[] { At(12, 8, 23) + 3000 }; var o = Player(u);
            o.StartRun(); Assert.IsTrue(o.PresentAboard);
            u[0] = At(12, 9, 0) + 600;
            RollTo(o, Railroad.PresentMile);
            Assert.AreEqual(1, o.PresentsDelivered);
            o.Run.hull = 0; Call(o, "EndRun"); o.CloseRun();
            o.StartRun(); RollTo(o, Railroad.PresentMile);
            Assert.AreEqual(2, o.PresentsDelivered, "the 9th's own present");

            // A run that sets off with no present never picks one up on the way.
            var v = new[] { At(12, 10, 23) }; var q = Player(v);
            q.StartRun(); RollTo(q, Railroad.PresentMile); q.Run.hull = 0; Call(q, "EndRun"); q.CloseRun();
            q.StartRun(); Assert.IsFalse(q.PresentAboard);
            v[0] = At(12, 11, 0) + 600;
            Assert.IsFalse(q.PresentAboard, "it left yesterday without one");
            RollTo(q, Railroad.PresentMile);
            Assert.AreEqual(1, q.PresentsDelivered);
        }

        [Test]
        public void PresentsCanNoLongerBeOpenedAfterTheThirtyFirst()
        {
            var t = new[] { At(12, 26) }; var s = Player(t);
            s.StartRun(); RollTo(s, Railroad.PresentMile); s.Run.hull = 0; Call(s, "EndRun"); s.CloseRun();
            t[0] = At(12, 31, 23); Assert.AreEqual(1, s.PresentsWaiting);
            t[0] = At(1, 1, 0, 2027) + 60;
            Assert.AreEqual(0, s.PresentsWaiting); Assert.IsFalse(s.YuleOpen);
            int gems = s.State.gems; double steel = s.State.steel;
            Assert.IsNull(s.OpenPresent(), "the board has closed");
            Assert.AreEqual(gems, s.State.gems); Assert.AreEqual(steel, s.State.steel);
        }

        [Test]
        public void AnOldSaveWithoutChristmasLoadsClean()
        {
            var w = Waybill.New(); w.yule = null; w.holdings.Add(Railroad.LiveryWare);
            w.Tidy();
            Assert.IsNotNull(w.yule);
            Assert.Contains("candle", w.skins);
        }
    }
}
