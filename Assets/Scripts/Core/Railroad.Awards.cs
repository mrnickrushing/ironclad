using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>An award: a goal on one of the save's counters, paid in gems once and mirrored to Game Center.</summary>
    public sealed class HonourDef
    {
        public string Id, Name, Blurb;
        public int Gems;
        public double Goal;
        public Func<Railroad, double> Have;

        public HonourDef() { }

        public HonourDef(string id, string name, string blurb, int gems, double goal, Func<Railroad, double> have)
        {
            Id = id; Name = name; Blurb = blurb; Gems = gems; Goal = goal; Have = have;
        }
    }

    /// <summary>Awards (the AWARDS page), the engineer's name, and how far a save has got.</summary>
    public sealed partial class Railroad
    {
        public static readonly List<HonourDef> Honours = new List<HonourDef>
        {
            new HonourDef("mile10", "First Station", "Reach mile 10 on any line", 10, 10, s => s.BestMile),
            new HonourDef("mile25", "Out of Sight of Town", "Reach mile 25 on any line", 15, 25, s => s.BestMile),
            new HonourDef("mile50", "Half a Hundred", "Reach mile 50 on any line", 25, 50, s => s.BestMile),
            new HonourDef("mile100", "The Century", "Reach mile 100 on any line", 50, 100, s => s.BestMile),
            new HonourDef("badlands", "Into the Badlands", "Open Badlands Cut", 20, 1, s => s.RouteOpen(1) ? 1 : 0),
            new HonourDef("pass", "Over the Top", "Open the High Pass", 30, 1, s => s.RouteOpen(2) ? 1 : 0),
            new HonourDef("canyon", "The Baron's Country", "Open Black Canyon", 60, 1, s => s.RouteOpen(4) ? 1 : 0),
            new HonourDef("kills1k", "Line Holder", "Turn back 1,000 raiders", 10, 1000, s => s.State.kills),
            new HonourDef("kills25k", "Scourge of the Frontier", "Turn back 25,000 raiders", 30, 25000, s => s.State.kills),
            new HonourDef("boss5", "Carriage Breaker", "Bring down 5 of the Baron's carriages", 15, 5, s => s.State.bosses),
            new HonourDef("boss50", "The Baron's Bane", "Bring down 50 of the Baron's carriages", 40, 50, s => s.State.bosses),
            new HonourDef("wagons4", "Rolling Arsenal", "Build 4 kinds of wagon", 15, 4, s => s.State.cars.Count - 1),
            new HonourDef("wagons9", "Every Plan in the Drawer", "Build all 9 kinds of wagon", 50, 9, s => s.State.cars.Count - 1),
            new HonourDef("long", "The Long Train", "Couple on 8 wagons", 40, 8, s => s.State.train.Count),
            new HonourDef("cards30", "A Full Hand", "Take 30 station cards", 15, 30, s => s.State.cardsTaken),
            new HonourDef("whistle50", "Full Head of Steam", "Sound the whistle 50 times", 10, 50, s => s.State.whistles),
            new HonourDef("runs100", "Regular Service", "Set off on 100 runs", 20, 100, s => s.State.runs),
        };

        public bool HonourEarned(HonourDef award) { return award.Have(this) >= award.Goal; }
        public bool HonourTaken(HonourDef award) { return State.honours.Contains(award.Id); }

        /// <summary>Awards earned and waiting to be claimed (the badge on the AWARDS button).</summary>
        public int AchievementsReady
        {
            get { return Honours.FindAll(a => HonourEarned(a) && !HonourTaken(a)).Count; }
        }

        public bool TakeHonour(string id)
        {
            var award = Honours.Find(a => a.Id == id);
            if (award == null || HonourTaken(award) || !HonourEarned(award)) return false;
            State.honours.Add(id);
            State.gems += award.Gems;
            Stir();
            return true;
        }

        /// <summary>Best miles on every line added together: how far along a save is (shown when iCloud offers another device's).</summary>
        public int Stars
        {
            get
            {
                int total = 0;
                for (int i = 0; i < State.best.Count; i++) total += State.best[i];
                return total;
            }
        }

        /// <summary>The engineer's name: trimmed, at most 16 letters.</summary>
        public void Rename(string name)
        {
            string clean = (name ?? string.Empty).Trim();
            State.driverName = clean.Length > 16 ? clean.Substring(0, 16) : clean;
            Stir();
        }
    }
}
