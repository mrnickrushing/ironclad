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
    /// banked and nothing is lost: the guns fire as they always did. With AUTO on the fireman keeps a working fire.
    /// The gauge runs on real time, so it plays the same at any running speed.
    /// </summary>
    public sealed partial class Sim
    {
        /// <summary>Where the needle is on the gauge, 0 .. 1.</summary>
        public double Needle { get { var r = State.run; return r == null ? 0 : NeedleAt(r.needleAt); } }
        static double NeedleAt(double t) { double p = t / Content.NeedlePeriod % 1; return p < 0.5 ? p * 2 : 2 - p * 2; }

        /// <summary>How much of the boiler's gift the steam gives now: 0 banked, 1 at full.</summary>
        public double SteamUp { get { var r = State.run; return r == null ? 0 : Math.Max(0, Math.Min(1, (r.pressure - Content.BoilerHot) / (Content.ValveAt - Content.BoilerHot))); } }

        /// <summary>What the boiler does for the guns' rate of fire.</summary>
        public double BoilerRate { get { var r = State.run; return r == null ? 1 : (1 + Content.BoilerRate * SteamUp) * (r.steamLeft > 0 ? Content.SteamRate : 1); } }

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
            double drain = Content.BoilerDrain * (On("grade") ? 2 : 1);
            if (r.pressure > Content.BoilerFloor) r.pressure = Math.Max(Content.BoilerFloor, r.pressure - drain * dt);
            // AUTO: the fireman keeps a working fire, never a hot one.
            if (State.auto && r.pressure < Content.BoilerHot && r.shovelIn <= 0)
            {
                r.pressure += Content.ShovelGood * 0.6;
                r.shovelIn = 1.2;
            }
        }

        /// <summary>A shovel of coal into the firebox, judged by where the needle is.</summary>
        public Shovel Stoke()
        {
            var r = State.run;
            if (!Running || r.shovelIn > 0) return Shovel.None;
            r.shovelIn = Content.ShovelGap;
            double off = Math.Abs(Needle - r.sweet);
            var q = off <= Content.PerfectHalf ? Shovel.Perfect : off <= Content.GoodHalf ? Shovel.Good : Shovel.Clinker;
            r.shovels++;
            bool steam = false, valve = false;
            switch (q)
            {
                case Shovel.Perfect:
                    r.pressure += Content.ShovelPerfect;
                    r.perfects++; State.perfects++;
                    r.streak++; r.chain++;
                    if (r.chain > State.bestChain) State.bestChain = r.chain;
                    r.sweet = 0.2 + Roll() * 0.65;      // the mark moves after every perfect shovel
                    if (r.streak >= Content.SteamStreak)
                    {
                        r.streak = 0; steam = true;
                        r.steamLeft = Content.SteamSeconds; State.steams++;
                    }
                    break;
                case Shovel.Good:
                    r.pressure += Content.ShovelGood;
                    r.streak = 0; r.chain = 0;
                    break;
                default:
                    r.pressure = Math.Max(Content.BoilerFloor, r.pressure - Content.ShovelClinker);
                    r.streak = 0; r.chain = 0;
                    break;
            }
            if (r.pressure > Content.ValveAt)
            {
                r.pressure = Content.ValveTo; r.streak = 0; r.chain = 0; valve = true;
            }
            Stoked?.Invoke(q, valve, steam);
            return q;
        }
    }
}
