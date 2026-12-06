using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>A thing sold for real money; the id is its App Store product id.</summary>
    public sealed class WareDef
    {
        public string Id, Name, Blurb, ListPrice;
        public int Gems;
        /// <summary>Bought once and kept for good (restored on a new device).</summary>
        public bool OneOff;
        /// <summary>Steel in the crate, paid with the purchase (never again on a restore).</summary>
        public double Steel;
        /// <summary>Only on the shelf at Christmas (<see cref="Railroad.OnSale"/>).</summary>
        public bool Seasonal;
    }

    /// <summary>
    /// What the ticket office sells and what gems buy. Everything is a speed-up or a comfort: gems are earned on the
    /// line too, and no part of the game is locked behind a purchase.
    /// </summary>
    public sealed partial class Railroad
    {
        public static readonly List<WareDef> Wares = new List<WareDef>
        {
            new WareDef { Id = "ironclad.gems.small", Name = "Pouch of Gems", Blurb = "100 gems", Gems = 100, ListPrice = "$1.99" },
            new WareDef { Id = "ironclad.gems.medium", Name = "Strongbox of Gems", Blurb = "300 gems", Gems = 300, ListPrice = "$4.99" },
            new WareDef { Id = "ironclad.gems.large", Name = "Mail Sack of Gems", Blurb = "700 gems", Gems = 700, ListPrice = "$9.99" },
            new WareDef { Id = "ironclad.gems.huge", Name = "Boxcar of Gems", Blurb = "1,600 gems: the best value", Gems = 1600, ListPrice = "$19.99" },
            new WareDef { Id = "ironclad.starter", Name = "Fireman's Pack", Blurb = "250 gems and 1,500 steel (or four hours of the depot, if that is more).", Gems = 250, Steel = 1500, OneOff = true, ListPrice = "$2.99" },
            new WareDef { Id = "ironclad.doubler", Name = "Rolling Mill", Blurb = "All steel doubled, for good: every mile, every boss, the depot.", OneOff = true, ListPrice = "$7.99" },
            new WareDef { Id = "ironclad.pass", Name = "Conductor's Pass", Blurb = "Every ad reward without watching the ad, for good.", OneOff = true, ListPrice = "$4.99" },
            new WareDef { Id = "ironclad.depot", Name = "Night Shift", Blurb = "The depot's patrols work 4 more hours while you're away, for good.", OneOff = true, ListPrice = "$3.99" },
            new WareDef { Id = "ironclad.yule.livery", Name = "Candlelight Express", Blurb = "Christmas red and gold for the whole train, lanterns lit on every wagon, and 150 gems. Yours for good.", Gems = 150, OneOff = true, Seasonal = true, ListPrice = "$2.99" },
            new WareDef { Id = "ironclad.yule.stocking", Name = "Christmas Stocking", Blurb = "120 gems and 3,000 steel (or six hours of the depot, if that is more). Once each Christmas.", Gems = 120, Steel = 3000, Seasonal = true, ListPrice = "$0.99" },
        };

        public static WareDef WareOf(string id)
        {
            foreach (var p in Wares) if (p.Id == id) return p;
            return null;
        }

        public bool Holds(string product) { return State.holdings.Contains(product); }

        /// <summary>
        /// The Fireman's Pack is offered once, on its own card, and never again. Half the players see it after their
        /// first boss, the other half on a later day after eight runs (<see cref="StarterVariant"/>; statistics decide).
        /// </summary>
        public bool StarterDue
        {
            get
            {
                if (State.starterShown || State.run != null || State.startDay < 0 || Holds("ironclad.starter")) return false;
                if (StarterVariant == "first_boss") return State.bosses >= 1 && State.runs >= 2;
                return Today > State.startDay && State.runs >= 8;
            }
        }

        public void StarterOffered() { State.starterShown = true; }

        // ---- what gems buy at the depot ----

        public sealed class LeapDef { public string Name; public double Hours; public int Gems; }

        /// <summary>Time warps: that many hours of the depot's steel, at once.</summary>
        public static readonly LeapDef[] Leaps =
        {
            new LeapDef { Name = "Express Freight", Hours = 2, Gems = 20 },
            new LeapDef { Name = "Night Train", Hours = 8, Gems = 60 },
            new LeapDef { Name = "A Full Day's Haul", Hours = 24, Gems = 150 },
        };

        public double WarpSteel(LeapDef w) { return Math.Floor(DepotRate * w.Hours); }

        public bool BuyLeap(int index)
        {
            if (index < 0 || index >= Leaps.Length) return false;
            var warp = Leaps[index];
            double steel = WarpSteel(warp);
            if (steel <= 0 || State.gems < warp.Gems) return false;
            State.gems -= warp.Gems;
            AddSteel(steel);
            Stir();
            return true;
        }

        void AddSteel(double steel)
        {
            State.steel += steel;
            State.lifetime += steel;
        }
    }
}
