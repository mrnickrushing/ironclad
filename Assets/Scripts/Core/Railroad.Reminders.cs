using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>A notification to leave with the phone when the game is put away: due in so many seconds, and its words.</summary>
    public sealed class Nudge { public double In; public string Title, Body; }

    public sealed partial class Railroad
    {
        const double QuietFrom = 22 * 3600, QuietUntil = 8 * 3600, MinGap = 600;

        /// <summary>
        /// The notifications to leave behind: only news from the line (a full depot, a train standing mid-run, the day's
        /// gift), never an offer. Two at most, ten minutes apart, and anything due in the night moves to 08:00.
        /// </summary>
        public List<Nudge> NudgePlan()
        {
            var news = new List<Nudge>(3);
            if (DepotRate > 0 && State.depotAt > 0)
                news.Add(new Nudge { In = Math.Max(MinGap, DepotCap - DepotSeconds), Title = "The depot is full", Body = "Your patrols have brought home all the steel the yard can hold. Come and collect." });
            if (State.run != null && !RunEnded)
                news.Add(new Nudge { In = 4 * 3600, Title = "The train is waiting", Body = "Mile " + State.run.mile + " on " + Route.Name + ": steam is up and the crews are at their guns." });
            news.Add(new Nudge { In = 24 * 3600, Title = "The line needs holding", Body = "Today's gift is waiting, and the patrols' steel at the depot." });

            foreach (var r in news) r.In += NightDelay(r.In);
            news.Sort((a, b) => a.In.CompareTo(b.In));

            var keep = new List<Nudge>(2);
            double last = double.NegativeInfinity;
            foreach (var r in news)
            {
                if (keep.Count == 2) break;
                if (r.In - last < MinGap) continue;
                keep.Add(r);
                last = r.In;
            }
            return keep;
        }

        /// <summary>How much later a notification due in this many seconds must go so it lands in the morning, or 0.</summary>
        double NightDelay(double due)
        {
            double clock = (WallClock() + UtcOffset + due) % 86400;
            if (clock < 0) clock += 86400;
            if (clock >= QuietFrom) return 86400 - clock + QuietUntil;
            if (clock < QuietUntil) return QuietUntil - clock;
            return 0;
        }
    }
}
