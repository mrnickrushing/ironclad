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
        /// <summary>This attempt's number: its own answer from the store closes this entry and no other.</summary>
        public int id;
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
        /// <paramref name="ticket"/>: the purchase attempt this pays (0: unknown, the oldest pending one for the product).
        /// </summary>
        public bool Fulfil(string product, string transaction, bool restored = false, double at = -1, int ticket = 0)
        {
            var def = WareOf(product);
            if (def == null) return false;
            bool hasTransaction = !string.IsNullOrEmpty(transaction);
            if (hasTransaction && State.serialsSeen.Contains(transaction)) return false;
            if (def.OneOff && State.holdings.Contains(product))
            {
                // Owned already. Only one case still owes something: the pack came back through a restore (ownership,
                // nothing delivered) while this save's own purchase of it was pending. Its receipt now pays the
                // contents once. Without a pending purchase in this save (a new device, erase and restore) nothing is owed.
                bool pending = ticket > 0 ? State.openTickets.Exists(t => t.id == ticket) : State.openTickets.Exists(t => t.item == product);
                if (restored || !hasTransaction || !pending || !State.heldUnpaid.Contains(product)) return false;
                State.serialsSeen.Add(transaction);
                State.heldUnpaid.Remove(product);
                PayOut(def);
                if (ticket > 0) CloseSale(ticket); else CloseOldest(product);
                Stir();
                return true;
            }

            if (hasTransaction) State.serialsSeen.Add(transaction);
            if (def.OneOff) State.holdings.Add(product);
            if (def.OneOff && restored && (def.Gems > 0 || def.Steel > 0)) State.heldUnpaid.Add(product);
            if (product == LiveryWare && !State.skins.Contains("candle")) { State.skins.Add("candle"); if (!restored) State.skin = "candle"; }
            if (product == StockingWare) State.yule.stocking = Math.Max(State.yule.stocking, SeasonOf(at >= 0 ? at : Opened(product, ticket)));
            if (!restored) PayOut(def);
            if (ticket > 0) CloseSale(ticket); else CloseOldest(product);
            Stir();
            return true;
        }

        /// <summary>The gems, and the steel (never less than four hours of the depot, so a pack still matters late on).</summary>
        void PayOut(WareDef def)
        {
            State.gems += def.Gems;
            if (def.Steel > 0) AddSteel(Math.Max(def.Steel, Math.Floor(DepotRate * (def.Id == StockingWare ? 6 : 4))));
        }

        /// <summary>Enters a purchase attempt as pending just before the store's sheet opens. Returns its number, which
        /// the store's answer to this attempt must give back (0: an unknown product).</summary>
        public int OpenSale(string product)
        {
            if (WareOf(product) == null) return 0;
            var t = new OpenTicket { item = product, opened = WallClock(), id = ++State.ticketSeq };
            State.openTickets.Add(t);
            return t.id;
        }

        /// <summary>When this attempt (or, with none given, the oldest pending one for the product) was started; now if none.</summary>
        double Opened(string product, int ticket = 0)
        {
            foreach (var t in State.openTickets) if (ticket > 0 ? t.id == ticket : t.item == product) return t.opened;
            return WallClock();
        }

        /// <summary>This attempt was cancelled or paid: its entry, and only its entry, is closed. An earlier attempt for the
        /// same product still waiting (Ask to Buy, a dropped connection) stays pending for its own receipt.</summary>
        public void CloseSale(int ticket)
        {
            if (ticket > 0) State.openTickets.RemoveAll(t => t.id == ticket);
        }

        /// <summary>Paid with no attempt named (a restore): the oldest pending entry for the product is closed.</summary>
        void CloseOldest(string product)
        {
            int i = State.openTickets.FindIndex(t => t.item == product);
            if (i >= 0) State.openTickets.RemoveAt(i);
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
                if (Fulfil(receipt.Ware, receipt.Serial, at: receipt.At, ticket: p.id)) paid.Add(WareOf(receipt.Ware).Name);
                else CloseSale(p.id);   // already owned: nothing more to give
            }

            double now = WallClock();
            State.openTickets.RemoveAll(p => now - p.opened > TicketLife);
            return paid;
        }

        /// <summary>Brings back the one-time purchases an App Store account owns (a new device). Returns how many. Settle
        /// pending purchases (<see cref="SquareBooks"/>) first: one waiting for its receipt is not restored here.</summary>
        public int ReissueHeld(IEnumerable<string> productIds)
        {
            if (productIds == null) return 0;
            int back = 0;
            foreach (var id in productIds)
            {
                var def = WareOf(id);
                // A purchase of it still pending in this save is left to its own receipt (SquareBooks), which delivers
                // the contents as well as the ownership; restoring first would hand over the ownership alone.
                if (def == null || !def.OneOff || Holds(id) || State.openTickets.Exists(t => t.item == id)) continue;
                if (Fulfil(id, null, restored: true)) back++;
            }
            return back;
        }
    }
}
