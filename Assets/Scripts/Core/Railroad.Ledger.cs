using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>A purchase this device has started and not yet paid out.</summary>
    [Serializable]
    public sealed class OpenTicket
    {
        public string item;
        /// <summary>Real time when it was started.</summary>
        public double opened;
    }

    /// <summary>One App Store transaction, as the store plugin reports it.</summary>
    public readonly struct PaidSlip
    {
        public readonly string Ware, Serial;
        /// <summary>Real time of the purchase, in seconds.</summary>
        public readonly double At;

        public PaidSlip(string product, string transaction, double at)
        {
            Ware = product;
            Serial = transaction;
            At = at;
        }
    }

    /// <summary>
    /// The purchase ledger. The store plugin takes the money; this pays out what each product gives, exactly once per
    /// App Store transaction, so a retry, a crash or a restore never pays twice. A purchase is entered as pending
    /// before it starts, so one the App Store charged but never reported back is paid at the next look.
    /// </summary>
    public sealed partial class Railroad
    {
        /// <summary>How long a started purchase stays pending (Ask to Buy can take days).</summary>
        public const double TicketLife = 7 * 86400;
        /// <summary>How far a receipt's time may run ahead of ours and still match a pending purchase.</summary>
        public const double ClockGrace = 120;

        public bool SalesOpen { get { return State.openTickets.Count > 0; } }

        /// <summary>
        /// Pays out a purchase. False when nothing was given: an unknown product, a transaction already paid, or a
        /// one-time product already owned. A <paramref name="restored"/> purchase brings back what is kept for good
        /// but not a pack's gems or steel, which came with the original purchase (so erase-and-restore mints nothing).
        /// <paramref name="at"/>: the real time the order was placed, when known (a receipt found later); otherwise the
        /// pending entry's time. The Stocking counts for the Christmas the order was placed in, not the day it lands.
        /// </summary>
        public bool Fulfil(string product, string transaction, bool restored = false, double at = -1)
        {
            var def = WareOf(product);
            if (def == null) return false;
            bool hasTransaction = !string.IsNullOrEmpty(transaction);
            if (hasTransaction && State.serialsSeen.Contains(transaction)) return false;
            if (def.OneOff && State.holdings.Contains(product)) return false;

            if (hasTransaction) State.serialsSeen.Add(transaction);
            if (def.OneOff) State.holdings.Add(product);
            if (product == LiveryWare && !State.skins.Contains("candle")) { State.skins.Add("candle"); if (!restored) State.skin = "candle"; }
            if (product == StockingWare) State.yule.stocking = Math.Max(State.yule.stocking, SeasonOf(at >= 0 ? at : Opened(product)));
            if (!restored) PayOut(def);
            CloseSale(product);
            Stir();
            return true;
        }

        /// <summary>The gems, and the steel (never less than four hours of the depot, so a pack still matters late on).</summary>
        void PayOut(WareDef def)
        {
            State.gems += def.Gems;
            if (def.Steel > 0) AddSteel(Math.Max(def.Steel, Math.Floor(DepotRate * (def.Id == StockingWare ? 6 : 4))));
        }

        /// <summary>Enters a purchase as pending just before the App Store sheet opens.</summary>
        public void OpenSale(string product)
        {
            if (WareOf(product) != null) State.openTickets.Add(new OpenTicket { item = product, opened = WallClock() });
        }

        /// <summary>When the oldest pending entry for this product was started (now, if none is pending).</summary>
        double Opened(string product)
        {
            foreach (var t in State.openTickets) if (t.item == product) return t.opened;
            return WallClock();
        }

        /// <summary>Cancelled or paid: the oldest pending entry for this product is closed.</summary>
        public void CloseSale(string product)
        {
            for (int i = 0; i < State.openTickets.Count; i++)
                if (State.openTickets[i].item == product) { State.openTickets.RemoveAt(i); return; }
        }

        /// <summary>
        /// Settles pending purchases against the account's transactions: each takes the earliest unpaid transaction
        /// for its product made after it began (a gem purchase on another device long ago never counts). Entries older
        /// than <see cref="PendingFor"/> are dropped. Returns the names of what was paid out.
        /// </summary>
        public List<string> SquareBooks(IEnumerable<PaidSlip> receipts)
        {
            var paid = new List<string>();
            if (receipts == null) return paid;
            var byTime = new List<PaidSlip>(receipts);
            byTime.Sort((x, y) => x.At.CompareTo(y.At));

            var open = new List<OpenTicket>(State.openTickets);
            foreach (var p in open)
            {
                int match = byTime.FindIndex(r => r.Ware == p.item && !string.IsNullOrEmpty(r.Serial)
                                                  && !State.serialsSeen.Contains(r.Serial) && r.At >= p.opened - ClockGrace);
                if (match < 0) continue;
                var receipt = byTime[match];
                if (Fulfil(receipt.Ware, receipt.Serial, at: receipt.At)) paid.Add(WareOf(receipt.Ware).Name);
                else CloseSale(receipt.Ware);   // already owned: nothing more to give
            }

            double now = WallClock();
            State.openTickets.RemoveAll(p => now - p.opened > TicketLife);
            return paid;
        }

        /// <summary>Brings back the one-time purchases an App Store account owns (a new device). Returns how many.</summary>
        public int ReissueHeld(IEnumerable<string> productIds)
        {
            if (productIds == null) return 0;
            int back = 0;
            foreach (var id in productIds)
            {
                var def = WareOf(id);
                if (def != null && def.OneOff && !Holds(id) && Fulfil(id, null, restored: true)) back++;
            }
            return back;
        }
    }
}
