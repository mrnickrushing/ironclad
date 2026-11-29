using System;

namespace Ironclad.Core
{
    /// <summary>
    /// The depot: while the game is closed, patrol trains work the lines already crossed and bring steel home. It pays a
    /// share of what playing that line would, for a limited time, so coming back is worth it and staying away isn't punished.
    /// </summary>
    public sealed partial class Railroad
    {
        /// <summary>Steel an hour from the patrols: the best any open line gives.</summary>
        public double DepotRate
        {
            get
            {
                double best = 0;
                for (int i = 0; i < Roster.Routes.Count; i++)
                {
                    int miles = State.best[i];
                    if (miles <= 0) continue;
                    double total = 0;
                    for (int m = 1; m <= miles; m++) total += MileSteel(Roster.Routes[i], m);
                    best = Math.Max(best, total / (miles * Roster.MileSeconds) * 3600);
                }
                double mult = (1 + Roster.Upgrade("steel").Step * UpgradeLevel("steel")) * (Holds("ironclad.doubler") ? 2 : 1);
                return best * Roster.DepotShare * mult * (1 + 0.1 * PerkLevel("patrol")) * CharterMult;
            }
        }

        public double DepotCap { get { return (Roster.DepotHours + (Holds("ironclad.depot") ? 4 : 0)) * 3600; } }

        /// <summary>Seconds of patrols waiting to be collected.</summary>
        public double DepotSeconds { get { return State.depotAt <= 0 ? 0 : Math.Max(0, Math.Min(DepotCap, WallClock() - State.depotAt)); } }
        public double DepotSteel { get { return Math.Floor(DepotRate * DepotSeconds / 3600); } }
        /// <summary>Banks what the patrols brought. Twice over is only ever for a watched ad (AdReward.DoubleDepot).</summary>
        public double CollectDepot() { return PayDepot(1); }

        double PayDepot(double mult)
        {
            double steel = DepotSteel * mult;
            if (steel <= 0) return 0;
            State.steel += steel; State.lifetime += steel;
            State.depotAt = WallClock();
            Stir();
            return steel;
        }
    }
}
