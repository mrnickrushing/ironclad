using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>One of the twelve presents: what it holds.</summary>
    public sealed class PresentDef
    {
        public int Gems, Seals;
        public double Hours;                // the depot's steel for this many hours (never less than SteelFloor an hour)
        public string Skin;                 // a livery for the train
    }

    /// <summary>
    /// Christmas on the line, 1 to 26 December by the player's own date (the phone's clock and time zone):
    /// <list type="bullet">
    /// <item>the country lies under snow (the world reads <see cref="Railroad.YuleSeason"/>);</item>
    /// <item>the Twelve Days of the Line: the first run to set off each day carries a present on the engine, delivered
    /// at mile <see cref="Railroad.PresentMile"/>; twelve over the season, the last one the Holly &amp; Ivy livery. The present
    /// belongs to the departure, not the clock: a run that rolls past midnight carries one present, not two. Presents
    /// delivered can be opened until the 31st;</item>
    /// <item>the Snowbound Pass, a winter branch offered at junctions;</item>
    /// <item>the weekly trial wears Christmas rules in December;</item>
    /// <item>two things for sale: the Candlelight Express livery and a Christmas Stocking, once a season.</item>
    /// </list>
    /// </summary>
    public sealed partial class Railroad
    {
        public const int PresentMile = 5;
        public const double SteelFloor = 150;      // steel an hour of a present, at the least (a new line has no depot)
        public const string LiveryWare = "ironclad.yule.livery", StockingWare = "ironclad.yule.stocking";

        public static readonly PresentDef[] Presents =
        {
            new PresentDef { Hours = 2 },
            new PresentDef { Gems = 30 },
            new PresentDef { Seals = 1 },
            new PresentDef { Hours = 4 },
            new PresentDef { Gems = 50 },
            new PresentDef { Seals = 2 },
            new PresentDef { Hours = 6 },
            new PresentDef { Gems = 75 },
            new PresentDef { Seals = 2 },
            new PresentDef { Hours = 8 },
            new PresentDef { Gems = 100 },
            new PresentDef { Skin = "holly", Gems = 50 },
        };

        /// <summary>The Christmas trials, in turn by week through December.</summary>
        public static readonly TrialDef[] YuleTrials =
        {
            new TrialDef { Name = "The Christmas Mail", Blurb = "Two Sharpshooters guard the mail through the snow, a Furnace to keep them warm.", Cars = new[] { "rifle", "flame", "supply", "rifle" }, Rung = 12, Cards = new[] { "recharge" } },
            new TrialDef { Name = "Silent Night", Blurb = "A Dynamo, a Mortar and the Armoured Car: a long night with the whistle.", Cars = new[] { "gatling", "dynamo", "armour", "mortar" }, Rung = 12, Cards = new[] { "arc" } },
        };

        // ---- the date ----

        /// <summary>The player's own date (the phone's clock and its time zone).</summary>
        public DateTime LocalDate { get { return new DateTime(1970, 1, 1).AddDays(Today); } }

        public static bool InSeason(DateTime d) { return d.Month == 12 && d.Day <= 26; }

        /// <summary>1-26 December: the snow, the winter branch, the board.</summary>
        public bool YuleSeason { get { return InSeason(LocalDate); } }

        /// <summary>The season and past the first lesson: presents ride and the card is shown.</summary>
        public bool YuleActive { get { return YuleSeason && State.lessonStep >= 1 && State.runs >= 1; } }

        /// <summary>Until the 31st the board stays open for presents already delivered.</summary>
        public bool YuleOpen
        {
            get
            {
                if (YuleActive) return true;
                var d = LocalDate;
                return d.Month == 12 && State.yule.year == d.Year && PresentsWaiting > 0;
            }
        }

        public int YuleDaysLeft { get { var d = LocalDate; return InSeason(d) ? 27 - d.Day : 0; } }

        /// <summary>A new season (or the first): the presents start again; the liveries are kept, and so is the Stocking
        /// (it carries the season it was bought in, and may have been bought before the board was first opened).</summary>
        void RollYule()
        {
            var d = LocalDate;
            if (d.Month != 12 || State.yule.year == d.Year) return;
            State.yule = new Yule { year = d.Year, stocking = State.yule.stocking };
        }

        // ---- the Twelve Days of the Line ----

        public int PresentsDelivered { get { RollYule(); return State.yule.delivered; } }
        public int PresentsOpened { get { RollYule(); return State.yule.opened; } }
        /// <summary>Presents delivered and not yet opened. They can be opened until the 31st of their December, no later.</summary>
        public int PresentsWaiting
        {
            get
            {
                RollYule();
                var d = LocalDate;
                if (d.Month != 12 || d.Year != State.yule.year) return 0;
                return Math.Max(0, State.yule.delivered - State.yule.opened);
            }
        }

        /// <summary>A run setting off now would carry today's present: the season, a present still to come, none
        /// delivered for today and none riding.</summary>
        bool PresentDue
        {
            get
            {
                if (!YuleActive) return false;
                RollYule();
                return State.yule.delivered < Presents.Length && State.yule.day != Today;
            }
        }

        /// <summary>A present is on the engine: the run under way set off with one, or the next run would.</summary>
        public bool PresentAboard
        {
            get
            {
                var r = State.run;
                if (r == null) return PresentDue;
                return r.presentDay >= 0 && State.yule.delivered < Presents.Length;
            }
        }

        /// <summary>A present was carried to mile <see cref="PresentMile"/>: which one (1-12).</summary>
        public event Action<int> PresentDelivered;

        /// <summary>Called as a mile ends: a run that set off with a present delivers it at mile 5 (once, whatever the clock
        /// says by then; it counts for the day the run set off).</summary>
        void CarryPresent(int mileDone)
        {
            var r = State.run;
            if (mileDone < PresentMile || r == null || r.presentDay < 0) return;
            long day = r.presentDay; r.presentDay = -1;
            RollYule();
            if (State.yule.delivered >= Presents.Length || State.yule.day == day) return;
            State.yule.delivered++; State.yule.day = day;
            PresentDelivered?.Invoke(State.yule.delivered);
            Stir();
        }

        /// <summary>The steel in a present of so many hours.</summary>
        public double PresentSteel(PresentDef p) { return p.Hours <= 0 ? 0 : Math.Floor(Math.Max(DepotRate, SteelFloor) * p.Hours); }

        public string PresentWords(PresentDef p)
        {
            var parts = new List<string>();
            if (p.Skin != null) { var k = Roster.Skin(p.Skin); parts.Add("the " + (k != null ? k.Name : "Christmas") + " livery"); }
            if (p.Hours > 0) parts.Add(Readout.Count(PresentSteel(p)) + " steel");
            if (p.Gems > 0) parts.Add(p.Gems + " gems");
            if (p.Seals > 0) parts.Add(p.Seals + (p.Seals == 1 ? " seal" : " seals"));
            return string.Join(" and ", parts.ToArray());
        }

        /// <summary>Opens the next present delivered: pays it and returns what it held (null: none waiting).</summary>
        public PresentDef OpenPresent()
        {
            if (PresentsWaiting <= 0) return null;
            var p = Presents[State.yule.opened];
            State.yule.opened++;
            State.gems += p.Gems;
            State.seals += p.Seals;
            if (p.Hours > 0) AddSteel(PresentSteel(p));
            if (p.Skin != null && !State.skins.Contains(p.Skin)) State.skins.Add(p.Skin);
            Stir();
            return p;
        }

        // ---- the launch card ----

        /// <summary>The Christmas card is shown on every launch through the season (and while presents wait to be opened).</summary>
        public bool YuleCardDue { get { return YuleOpen && State.run == null; } }

        // ---- the shop ----

        /// <summary>Seasonal things for sale are only on the shelf in the season.</summary>
        public bool OnSale(WareDef w)
        {
            if (!w.Seasonal) return true;
            if (!YuleSeason) return false;
            if (w.Id == StockingWare) return !StockingBought;
            return true;
        }

        public bool StockingBought { get { return State.yule.stocking == LocalDate.Year; } }

        /// <summary>The Christmas season an order placed at this real time belongs to: its December's year (0: none).</summary>
        public int SeasonOf(double at)
        {
            var d = new DateTime(1970, 1, 1).AddDays(Math.Floor((at + UtcOffset) / 86400));
            return d.Month == 12 ? d.Year : d.Month == 1 ? d.Year - 1 : d.Year;
        }

        /// <summary>Whether a product can be bought now, checked again when its button is tapped (a card drawn before
        /// another purchase landed may still show it): a one-time product not owned, a seasonal one in its season, the
        /// Stocking once a season.</summary>
        public bool Buyable(WareDef w)
        {
            if (w == null) return false;
            if (w.OneOff && Holds(w.Id)) return false;
            return OnSale(w);
        }

        // ---- the Christmas trial ----

        /// <summary>A December week (one whose Thursday falls on the 1st-28th) runs a Christmas trial.</summary>
        static TrialDef YuleTrialOf(long week)
        {
            var thursday = new DateTime(1970, 1, 1).AddDays(week * 7);
            if (thursday.Month != 12 || thursday.Day > 28) return null;
            return YuleTrials[(int)(week % YuleTrials.Length)];
        }
    }
}
