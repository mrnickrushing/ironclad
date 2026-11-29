using System;

namespace Ironclad.Core
{
    /// <summary>The three things a watched ad can pay for. Only ever on the player's tap.</summary>
    public enum PrizeKind { Revive, DoubleRun, DoubleDepot }

    /// <summary>
    /// The rules for rewarded ads: back on the rails once a run, an ended run's steel doubled, or the depot's doubled,
    /// up to eight times a day. (Playing the ad is <c>RewardedAds</c>.) The Conductor's Pass pays them without the ad.
    /// </summary>
    public sealed partial class Railroad
    {
        public const int PrizesPerDay = 8;

        public bool SkipsAds { get { return Holds("ironclad.pass"); } }

        /// <summary>Ads still to be watched today.</summary>
        public int PrizesLeft
        {
            get
            {
                int watched = State.prizeDay == Today ? State.prizesToday : 0;
                return Math.Max(0, PrizesPerDay - watched);
            }
        }

        /// <summary>True when the reward would give something now and today's ads aren't used up.</summary>
        public bool PrizeOffered(PrizeKind reward)
        {
            if (PrizesLeft == 0) return false;
            if (reward == PrizeKind.Revive) return CanRevive;
            if (reward == PrizeKind.DoubleDepot) return DepotSteel >= 1;
            return RunEnded && !State.run.doubled && State.run.steel >= 1;
        }

        /// <summary>Pays the reward for an ad that was watched; false when it wasn't on offer.</summary>
        public bool PayPrize(PrizeKind reward)
        {
            if (!PrizeOffered(reward)) return false;
            if (reward == PrizeKind.Revive) Revive(false);
            else if (reward == PrizeKind.DoubleDepot) PayDepot(2);
            else State.run.doubled = true;

            if (State.prizeDay != Today)
            {
                State.prizeDay = Today;
                State.prizesToday = 0;
            }
            State.prizesToday += 1;
            State.advertsSeen += 1;
            Stir();
            return true;
        }
    }
}
