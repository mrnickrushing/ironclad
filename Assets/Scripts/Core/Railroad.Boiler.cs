using System;

namespace Ironclad.Core
{
    /// <summary>How a shovel of coal went in.</summary>
    public enum Shovel { None, Perfect, Good, Clinker }

    /// <summary>
    /// The firebox: a mini-game in the run. A needle sweeps the firebox gauge; a shovel of coal thrown in while it is on
    /// the mark is a perfect one. The boiler's pressure makes every gun fire faster (up to +22% at full) and the whistle
    /// build steam sooner; five perfect shovels in a row give a full head of steam (every gun 30% faster for 8 s). Past
    /// full the safety valve lifts and dumps the steam, so the fire is kept high, not crammed. Left alone the fire is
    /// banked and nothing is lost: the guns fire as they always did. With AUTO on the fireman keeps a working fire (not in a weekly trial, which is the same for everyone).
    /// The gauge runs on real time, so it plays the same at any running speed.
    /// </summary>
    public sealed partial class Railroad
    {
        /// <summary>Where the needle is on the gauge, 0 .. 1.</summary>
        public double Needle { get { var r = State.run; return r == null ? 0 : NeedleAt(r.needleAt); } }
        static double NeedleAt(double t) { double p = t / Roster.NeedlePeriod % 1; return p < 0.5 ? p * 2 : 2 - p * 2; }

        /// <summary>How much of the boiler's gift the steam gives now: 0 banked, 1 at full.</summary>
        public double SteamUp { get { var r = State.run; return r == null || r.choked > 0 ? 0 : Math.Max(0, Math.Min(1, (r.pressure - Roster.BoilerHot) / (Roster.ValveAt - Roster.BoilerHot))); } }

        /// <summary>What the boiler does for the guns' rate of fire.</summary>
        public double BoilerRate { get { var r = State.run; return r == null ? 1 : (1 + Roster.BoilerRate * SteamUp) * (r.steamLeft > 0 ? Roster.SteamRate : 1) * (r.draftLeft > 0 ? Roster.DraftRate : 1); } }

        public bool FullSteam { get { var r = State.run; return r != null && r.steamLeft > 0; } }

        /// <summary>Fired for every shovel: how it went, whether it lifted the valve, whether it brought a full head of steam.</summary>
        public event Action<Shovel, bool, bool> Stoked;

        /// <summary>The boiler's real-time clock: the needle sweeps, the pressure falls back to a banked fire.</summary>
        void TickBoiler(double dt)
        {
            var r = State.run;
            r.needleAt += dt;
            if (r.shovelIn > 0) r.shovelIn -= dt;
            if (r.steamLeft > 0) r.steamLeft = Math.Max(0, r.steamLeft - dt);
            if (r.freightLeft > 0 && (r.freightLeft -= dt) <= 0) { r.freightLeft = 0; Freight?.Invoke(false); }     // the raiders cut it off
            if (r.draftLeft > 0) r.draftLeft = Math.Max(0, r.draftLeft - dt);
            if (r.choked > 0) r.choked = Math.Max(0, r.choked - dt);
            double drain = Roster.BoilerDrain * (On("grade") ? 2 : 1) * (r.choked > 0 ? Roster.ChokeDrain : 1);
            if (r.pressure > Roster.BoilerFloor) r.pressure = Math.Max(Roster.BoilerFloor, r.pressure - drain * dt);
            // AUTO: the fireman keeps a working fire, never a hot one.
            if (State.auto && !r.trial && r.pressure < Roster.BoilerHot && r.shovelIn <= 0)       // a trial: no fireman, the same for everyone
            {
                r.pressure += Roster.ShovelGood * 0.6;
                r.shovelIn = 1.2;
            }
        }

        /// <summary>The freight siding: full steam came in time. Every gun gets a field level.</summary>
        void HaulFreight()
        {
            var r = State.run;
            if (r.freightLeft <= 0) return;
            r.freightLeft = 0;
            foreach (var c in r.cars) if (!Roster.Car(c.type).Support) c.field++;
            RefreshPlating();
            Freight?.Invoke(true);
        }

        /// <summary>The freight siding's goal ended: true when the freight was hauled out, false when the raiders cut it off.</summary>
        public event Action<bool> Freight;

        /// <summary>The train left the freight siding with the freight still waiting: the raiders have it.</summary>
        void LoseFreight()
        {
            var r = State.run;
            if (r.freightLeft <= 0) return;
            r.freightLeft = 0;
            Freight?.Invoke(false);
        }

        /// <summary>Real seconds left to haul the freight out (0: no freight waiting).</summary>
        public double FreightLeft { get { var r = State.run; return r == null ? 0 : r.freightLeft; } }

        /// <summary>A shovel of coal into the firebox, judged by where the needle is.</summary>
        public Shovel Stoke()
        {
            var r = State.run;
            if (!Running || r.shovelIn > 0) return Shovel.None;
            r.shovelIn = Roster.ShovelGap;
            double off = Math.Abs(Needle - r.sweet);
            var q = off <= Roster.PerfectHalf ? Shovel.Perfect : off <= Roster.GoodHalf ? Shovel.Good : Shovel.Clinker;
            r.shovels++;
            bool steam = false, valve = false;
            switch (q)
            {
                case Shovel.Perfect:
                    r.pressure += Roster.ShovelPerfect;
                    r.perfects++; if (Counted) State.perfects++;
                    r.streak++; r.chain++;
                    if (r.chain > State.bestChain && Counted) State.bestChain = r.chain;
                    r.sweet = 0.2 + Roll() * 0.65;      // the mark moves after every perfect shovel
                    if (r.streak >= Roster.SteamStreak)
                    {
                        r.streak = 0; steam = true;
                        r.steamLeft = Roster.SteamSeconds; if (Counted) State.steams++;
                        if (r.freightLeft > 0) HaulFreight();
                    }
                    break;
                case Shovel.Good:
                    r.pressure += Roster.ShovelGood;
                    r.streak = 0; r.chain = 0;
                    break;
                default:
                    r.pressure = Math.Max(Roster.BoilerFloor, r.pressure - Roster.ShovelClinker);
                    r.streak = 0; r.chain = 0;
                    break;
            }
            if (r.pressure > Roster.ValveAt)
            {
                r.pressure = Roster.ValveTo; r.streak = 0; r.chain = 0; valve = true;
            }
            Stoked?.Invoke(q, valve, steam);
            return q;
        }
    }
}
