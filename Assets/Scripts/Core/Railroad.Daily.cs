using System;
using System.Collections.Generic;

namespace Ironclad.Core
{
    public sealed class OrderDef
    {
        public string Id, Text;         // {0} in the text is the goal
        public double Goal; public int Gems;
        public Func<Railroad, double> Stat;
        public string Car;              // only once this wagon is built
        public bool Strategy;           // asks for a way of playing, not just more of it
    }

    /// <summary>
    /// Something for every day: a gift (a week of them, the seventh the best; a missed day loses nothing, the week
    /// just waits) and three tasks counted from the day's start.
    /// </summary>
    public sealed partial class Railroad
    {
        public sealed class ParcelDef { public int Gems; public double Hours; }
        /// <summary>The week of gifts: gems, or hours of the depot's steel.</summary>
        public static readonly ParcelDef[] Parcels =
        {
            new ParcelDef { Gems = 5 }, new ParcelDef { Hours = 1 }, new ParcelDef { Gems = 10 }, new ParcelDef { Hours = 2 },
            new ParcelDef { Gems = 15 }, new ParcelDef { Hours = 4 }, new ParcelDef { Gems = 30 },
        };

        public bool ParcelWaiting { get { return Today > State.parcelDay; } }      // only a later day: turning the clock back opens nothing
        /// <summary>Which of the week's gifts is next (0..6).</summary>
        public int ParcelIndex { get { return State.parcelRun % Parcels.Length; } }
        public double GiftSteel(ParcelDef g) { return g.Hours <= 0 ? 0 : Math.Max(60 * g.Hours, Math.Floor(DepotRate * g.Hours)); }

        public bool OpenParcel()
        {
            if (!ParcelWaiting) return false;
            var g = Parcels[ParcelIndex];
            double steel = GiftSteel(g);
            State.gems += g.Gems; State.steel += steel; State.lifetime += steel;
            State.parcelDay = Today; State.parcelRun++;
            Stir();
            return true;
        }

        /// <summary>Every task there is. Three are drawn each day from those the train can do (a wagon's own task once it
        /// is built), shuffled by the day, so the days don't repeat in a pattern.</summary>
        public static readonly List<OrderDef> Orders = new List<OrderDef>
        {
            new OrderDef { Id = "kills", Text = "Turn back {0} raiders", Goal = 250, Gems = 5, Stat = s => s.State.kills },
            new OrderDef { Id = "miles", Text = "Roll {0} miles", Goal = 30, Gems = 5, Stat = s => s.State.miles },
            new OrderDef { Id = "cards", Text = "Take {0} station cards", Goal = 2, Gems = 5, Stat = s => s.State.cardsTaken },
            new OrderDef { Id = "whistle", Text = "Sound the whistle {0} times", Goal = 5, Gems = 5, Stat = s => s.State.whistles },
            new OrderDef { Id = "boss", Text = "Bring down {0} of the Baron's bosses", Goal = 2, Gems = 5, Stat = s => s.State.bosses },
            new OrderDef { Id = "runs", Text = "Finish {0} runs", Goal = 3, Gems = 5, Stat = s => s.State.runs },
            new OrderDef { Id = "crits", Text = "Land {0} crits", Goal = 120, Gems = 5, Stat = s => s.State.crits },
            new OrderDef { Id = "perfect", Text = "Throw {0} perfect shovels of coal", Goal = 30, Gems = 5, Stat = s => s.State.perfects },
            new OrderDef { Id = "branch", Text = "Take {0} branches off the main line", Goal = 3, Gems = 5, Stat = s => s.State.junctions, Strategy = true },
            new OrderDef { Id = "field", Text = "Buy {0} field levels with scrip", Goal = 25, Gems = 5, Stat = s => s.State.fieldBuys },
            new OrderDef { Id = "clean", Text = "Reach {0} stations without a wagon knocked out on the way", Goal = 2, Gems = 8, Stat = s => s.State.stationsClean, Strategy = true },
            new OrderDef { Id = "light", Text = "Reach a station pulling two wagons or fewer", Goal = 1, Gems = 8, Stat = s => s.State.stationsLight, Strategy = true },
            new OrderDef { Id = "k_gatling", Text = "Turn back {0} raiders with the Gatling Car", Goal = 150, Gems = 5, Car = "gatling", Stat = s => s.CarKills("gatling") },
            new OrderDef { Id = "k_cannon", Text = "Turn back {0} raiders with the Cannon Car", Goal = 80, Gems = 5, Car = "cannon", Stat = s => s.CarKills("cannon") },
            new OrderDef { Id = "k_rifle", Text = "Turn back {0} raiders with the Sharpshooter Car", Goal = 40, Gems = 5, Car = "rifle", Stat = s => s.CarKills("rifle") },
            new OrderDef { Id = "k_flame", Text = "Turn back {0} raiders with the Furnace Car", Goal = 100, Gems = 6, Car = "flame", Stat = s => s.CarKills("flame") },
            new OrderDef { Id = "k_mortar", Text = "Turn back {0} raiders with the Mortar Car", Goal = 60, Gems = 6, Car = "mortar", Stat = s => s.CarKills("mortar") },
            new OrderDef { Id = "k_dynamo", Text = "Turn back {0} raiders with the Dynamo Car", Goal = 120, Gems = 6, Car = "dynamo", Stat = s => s.CarKills("dynamo") },
        };
        public const int TasksADay = 3;

        public double CarKills(string type) { var t = State.carKills.Find(x => x.id == type); return t == null ? 0 : t.v; }

        public static OrderDef Task(string id) { return Orders.Find(t => t.Id == id); }

        /// <summary>The task in this place today (0..2).</summary>
        public OrderDef TaskAt(int place) { RollTasks(); return Task(State.orderIds[place]); }

        /// <summary>The day's three: a shuffle of the tasks this train can do, seeded by the day (never two the same,
        /// at most one of a wagon's own tasks, and a strategy task most days once the first station has been reached).</summary>
        public List<string> OrdersFor(long day)
        {
            var can = Orders.FindAll(t => t.Car == null || Built(t.Car));
            if (BestMile < Roster.StationEvery) can.RemoveAll(t => t.Strategy || t.Id == "boss" || t.Id == "cards");
            uint h = (uint)(day * 2654435761L) ^ 0x9E3779B9u;
            Func<int, int> next = n => { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (int)(h % (uint)n); };
            for (int i = can.Count - 1; i > 0; i--) { int j = next(i + 1); var t = can[i]; can[i] = can[j]; can[j] = t; }
            var pick = new List<string>(); bool car = false;
            foreach (var t in can)
            {
                if (pick.Count == TasksADay) break;
                if (t.Car != null) { if (car) continue; car = true; }
                pick.Add(t.Id);
            }
            return pick;
        }

        /// <summary>The day's counts start when the day does.</summary>
        void RollTasks()
        {
            if (State.orderDay == Today && State.orderBase.Count == TasksADay && State.orderIds.Count == TasksADay && State.orderIds.TrueForAll(id => Task(id) != null)) return;
            State.orderDay = Today; State.ordersPaid = 0;
            State.orderIds = OrdersFor(Today);
            State.orderBase.Clear();
            for (int i = 0; i < TasksADay; i++) State.orderBase.Add(Task(State.orderIds[i]).Stat(this));
        }

        public double OrderProgress(int place) { RollTasks(); return Math.Max(0, Math.Min(TaskAt(place).Goal, TaskAt(place).Stat(this) - State.orderBase[place])); }
        public bool OrderFilled(int place) { return OrderProgress(place) >= TaskAt(place).Goal; }
        public bool OrderPaid(int place) { RollTasks(); return (State.ordersPaid & (1 << place)) != 0; }

        public bool CashOrder(int place)
        {
            if (place < 0 || place >= TasksADay || !OrderFilled(place) || OrderPaid(place)) return false;
            State.ordersPaid |= 1 << place;
            State.gems += TaskAt(place).Gems;
            Stir();
            return true;
        }

        /// <summary>How many things are waiting on the TODAY page.</summary>
        public int TodayReady
        {
            get
            {
                int n = ParcelWaiting ? 1 : 0;
                for (int i = 0; i < TasksADay; i++) if (OrderFilled(i) && !OrderPaid(i)) n++;
                return n;
            }
        }
    }
}
