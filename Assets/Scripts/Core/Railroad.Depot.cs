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
                    best = Math.Max(best, LineRate(i, miles));
                }
                double mult = (1 + Roster.Upgrade("steel").Step * UpgradeLevel("steel")) * (Holds("ironclad.doubler") ? 2 : 1);
                return best * Roster.DepotShare * mult * (1 + 0.1 * PerkLevel("patrol")) * CharterMult;
            }
        }

        // The depot screen asks for the rate every frame, and a line's share is a sum over every mile ever reached.
        // It depends only on the line and its best mile (MileSteel is fixed data), so each line keeps its last answer.
        int[] _lineMiles;
        double[] _lineRate;

        double LineRate(int line, int miles)
        {
            if (_lineMiles == null || _lineMiles.Length != Roster.Routes.Count)
            {
                _lineMiles = new int[Roster.Routes.Count];
                _lineRate = new double[Roster.Routes.Count];
            }
            if (_lineMiles[line] != miles)
            {
                double total = 0;
                for (int m = 1; m <= miles; m++) total += MileSteel(Roster.Routes[line], m);
                _lineRate[line] = total / (miles * Roster.MileSeconds) * 3600;
                _lineMiles[line] = miles;
            }
            return _lineRate[line];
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
