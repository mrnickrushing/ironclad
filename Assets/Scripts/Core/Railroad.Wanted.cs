using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    /// <summary>A poster on the Wanted board: raiders of one kind (or one kind of elite) turned back, in three tiers.</summary>
    public sealed class PosterDef
    {
        public string Id, Name, Blurb;
        public int[] Goals;         // kills for each tier
        public int[] Gems;          // paid as each tier is claimed
        public bool Elite;          // counts an elite's kind, not the raider's
    }

    /// <summary>
    /// The Wanted board (on AWARDS): a poster for every raider, every kind of elite and every boss. Each tier claimed
    /// pays gems and puts a lasting bounty on that raider: +2% scrip from it, for good.
    /// </summary>
    public sealed partial class Railroad
    {
        public const double PosterBounty = 0.02;

        public static readonly List<PosterDef> Posters = new List<PosterDef>
        {
            new PosterDef { Id = "outrider", Name = "Outriders", Blurb = "Fast riders in packs", Goals = new[] { 100, 1000, 10000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "sledge", Name = "Sledgemen", Blurb = "Big men with big hammers", Goals = new[] { 50, 500, 5000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "powder", Name = "Powder Monkeys", Blurb = "They spend themselves on the first blow", Goals = new[] { 50, 500, 5000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "gunwagon", Name = "Gun Wagons", Blurb = "Stand off and shoot", Goals = new[] { 30, 300, 3000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "handcar", Name = "Handcars", Blurb = "Along the rails, from ahead or behind", Goals = new[] { 30, 300, 3000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "warwagon", Name = "War Wagons", Blurb = "Heavy, slow, and the Convoy's escort", Goals = new[] { 20, 200, 2000 }, Gems = new[] { 5, 15, 40 } },
            new PosterDef { Id = "armoured", Name = "Armoured Elites", Blurb = "Only a crit hits them in full", Goals = new[] { 10, 100, 1000 }, Gems = new[] { 8, 20, 50 }, Elite = true },
            new PosterDef { Id = "swift", Name = "Swift Elites", Blurb = "Meet them early", Goals = new[] { 10, 100, 1000 }, Gems = new[] { 8, 20, 50 }, Elite = true },
            new PosterDef { Id = "wanted", Name = "Wanted Men", Blurb = "The toughest riders, with a price on them", Goals = new[] { 10, 100, 1000 }, Gems = new[] { 8, 20, 50 }, Elite = true },
            new PosterDef { Id = "boss", Name = "The Baron's Carriage", Blurb = "Every tenth mile", Goals = new[] { 3, 25, 150 }, Gems = new[] { 10, 25, 60 } },
            new PosterDef { Id = "convoy", Name = "The Convoy", Blurb = "Shielded while its escort rides", Goals = new[] { 3, 25, 150 }, Gems = new[] { 10, 25, 60 } },
            new PosterDef { Id = "longgun", Name = "The Long Gun", Blurb = "The whistle spoils its aim", Goals = new[] { 3, 25, 150 }, Gems = new[] { 10, 25, 60 } },
            new PosterDef { Id = "mender", Name = "The Mending Wagon", Blurb = "Heals the raiders round it", Goals = new[] { 3, 25, 150 }, Gems = new[] { 10, 25, 60 } },
            new PosterDef { Id = "baron", Name = "The Baron Himself", Blurb = "His Ironclad, every fiftieth mile of Black Canyon", Goals = new[] { 1, 10, 50 }, Gems = new[] { 50, 100, 250 } },
        };

        public static PosterDef Poster(string id) { return Posters.Find(p => p.Id == id); }

        static string EliteId(int elite) { return elite == (int)Elite.Armoured ? "armoured" : elite == (int)Elite.Swift ? "swift" : elite == (int)Elite.Wanted ? "wanted" : null; }

        static double TallyOf(List<Tally> list, string id) { var t = list.Find(x => x.id == id); return t == null ? 0 : t.v; }

        /// <summary>Raiders of this poster turned back, for good.</summary>
        public double WantedKills(string id) { return TallyOf(State.wanted, id); }

        /// <summary>Tiers of this poster already claimed (0 to 3).</summary>
        public int PosterTier(string id) { return (int)TallyOf(State.posters, id); }

        /// <summary>Whether the next tier of this poster is reached and waiting to be claimed.</summary>
        public bool PosterReady(PosterDef p)
        {
            int tier = PosterTier(p.Id);
            return tier < p.Goals.Length && WantedKills(p.Id) >= p.Goals[tier];
        }

        /// <summary>Posters with a tier waiting (the badge on AWARDS).</summary>
        public int PostersReady { get { return Posters.FindAll(PosterReady).Count; } }

        /// <summary>Claims the next tier of a poster: its gems now, and the bounty for good. False when not ready.</summary>
        public bool ClaimPoster(string id)
        {
            var p = Poster(id);
            if (p == null || !PosterReady(p)) return false;
            int tier = PosterTier(id);
            State.gems += p.Gems[tier];
            var t = State.posters.Find(x => x.id == id);
            if (t == null) State.posters.Add(t = new Tally { id = id });
            t.v = tier + 1;
            Stir();
            return true;
        }

        /// <summary>The lasting bounty on a raider: +2% scrip for each tier claimed on its poster and its elite's.</summary>
        public double PosterScrip(EnemyState e)
        {
            if (Trial) return 1;      // a trial is run on equal terms: no bounty from the campaign's posters
            int tiers = PosterTier(e.kind);
            string elite = EliteId(e.elite);
            if (elite != null) tiers += PosterTier(elite);
            return 1 + PosterBounty * tiers;
        }

        /// <summary>Puts a raider turned back on the board (never on a practice).</summary>
        void PostKill(EnemyState e)
        {
            if (State.run == null || State.run.practice) return;
            if (Poster(e.kind) != null) Add(State.wanted, e.kind, 1);
            string elite = EliteId(e.elite);
            if (elite != null) Add(State.wanted, elite, 1);
        }
    }
}
