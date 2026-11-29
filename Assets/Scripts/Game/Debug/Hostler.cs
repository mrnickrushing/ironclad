#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Editor only: plays the game through the real interface code, fast, and keeps a log. Start it with
    /// <c>Ironclad.Game.PlayBot.Begin(8)</c> in Play mode; read <c>PlayBot.Report()</c>. It spends like a sensible
    /// player, opens every screen, takes cards, recouples, revives, doubles, claims gifts and awards.
    /// </summary>
    public sealed class Hostler : MonoBehaviour
    {
        public static Hostler Instance;
        public static readonly List<string> Log = new List<string>();
        public static int Runs, Errors;
        float _next; int _tick; System.Random _rnd = new System.Random(11);

        public static void Begin(float speed)
        {
            if (Instance == null) Instance = new GameObject("Hostler").AddComponent<Hostler>();
            IroncladGame.Throttle = speed; Runs = 0; Errors = 0; Log.Clear();
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        }

        public static void End() { IroncladGame.Throttle = 1; if (Instance != null) Destroy(Instance.gameObject); Instance = null; Application.logMessageReceived -= OnLog; }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            Errors++;
            if (Log.Count < 400) Log.Add("ERROR " + msg + " | " + (stack ?? "").Split('\n')[0]);
        }

        public static string Report(int last = 30)
        {
            var s = IroncladGame.Rules;
            string head = "runs " + Runs + " errors " + Errors + " best " + string.Join("/", s.State.best) + " steel " + Readout.Count(s.State.steel) + " gems " + s.State.gems
                + " train " + string.Join(",", s.State.train) + " speed x" + s.Speed + " played " + Readout.Clock(s.State.played);
            int from = Math.Max(0, Log.Count - last);
            return head + "\n" + string.Join("\n", Log.GetRange(from, Log.Count - from));
        }

        void Update()
        {
            if (Cab.Instance == null || IroncladGame.Rules == null) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.12f; _tick++;
            try { Cab.Instance.BotTick(this, _tick, _rnd); }
            catch (Exception e) { Errors++; if (Log.Count < 400) Log.Add("BOT EXCEPTION " + e.Message + " | " + (e.StackTrace ?? "").Split('\n')[0]); }
        }
    }

    public sealed partial class Cab
    {
        static readonly Page[] BotPages = { Page.Workshop, Page.Train, Page.Today, Page.Awards, Page.Shop, Page.Settings };

        /// <summary>One step of the play-tester, using the same methods the buttons call.</summary>
        public void BotTick(Hostler bot, int tick, System.Random rnd)
        {
            var s = S; var r = s.Run;
            if (_shown == Face.Depot)
            {
                if (CardUp) { if (s.State.lessonStep == 0) s.State.lessonStep = 1; CloseCard(); return; }
                if (ScreenOpen)
                {
                    // Use the screen that is open, then close it.
                    if (_screen == Page.Today) { if (s.ParcelWaiting) s.OpenParcel(); for (int i = 0; i < Railroad.TasksADay; i++) s.CashOrder(i); }
                    if (_screen == Page.Awards) foreach (var a in Railroad.Honours) s.TakeHonour(a.Id);
                    if (_screen == Page.Workshop || _screen == Page.Train) BotSpend(s);
                    if (_screen == Page.Workshop) foreach (var d in Roster.Perks) s.BuyPerk(d.Id);
                    if (_screen == Page.Train && s.State.train.Count > 1 && rnd.Next(3) == 0) s.Shunt(rnd.Next(s.State.train.Count), rnd.Next(s.State.train.Count));
                    CloseScreen();
                    return;
                }
                if (s.DepotSteel >= 1 && s.DepotSeconds >= 300) { ShowDepotCard(); s.CollectDepot(); return; }
                if (tick % 2 == 0 && rnd.Next(2) == 0) { Open(BotPages[rnd.Next(BotPages.Length)]); return; }
                BotSpend(s);
                for (int i = Roster.Routes.Count - 1; i > 0; i--) if (s.RouteOpen(i) && s.State.best[i - 1] >= Roster.Routes[i].Opens + 10) { s.ChooseRoute(i); break; }
                s.SetSpeed(s.SpeedsOpen - 1);
                s.StartRun();
                return;
            }
            if (_shown == Face.Run && r != null)
            {
                for (int guard = 0; guard < 20; guard++)
                {
                    int pick = -1; double cost = double.MaxValue;
                    for (int i = 0; i < r.cars.Count; i++) if (s.FieldCost(i) < cost) { cost = s.FieldCost(i); pick = i; }
                    if (pick < 0 || !s.FieldUpgrade(pick)) break;
                }
                if (s.WhistleReady && r.enemies.Count >= 8) SoundWhistle();
                if (r.enemies.Count > 0 && rnd.Next(12) == 0) s.Mark(r.enemies[rnd.Next(r.enemies.Count)].id);
                if (rnd.Next(40) == 0) CycleSpeed();
                // The line and the firebox: throw a random branch at each junction, shovel when the needle is near.
                var j = s.Junction;
                if (j != null && rnd.Next(6) == 0) s.Throw(rnd.Next(j.Count));
                if (!s.State.auto && Math.Abs(s.Needle - r.sweet) < 0.12 + rnd.NextDouble() * 0.2) s.Stoke();
                return;
            }
            if (_shown == Face.Station && r != null)
            {
                if (r.offer.Count > 0) { if (s.State.gems >= 60 && rnd.Next(4) == 0) s.RerollCards(); int best = 0; for (int i = 1; i < r.offer.Count; i++) if (r.offer[i].rarity > r.offer[best].rarity) best = i; s.TakeCard(best); return; }
                if (s.State.train.Count > 1 && rnd.Next(2) == 0) s.Shunt(rnd.Next(s.State.train.Count), rnd.Next(s.State.train.Count));
                s.Depart();
                return;
            }
            if (_shown == Face.Over && r != null)
            {
                if (AdReady(PrizeKind.Revive) && rnd.Next(2) == 0) { WatchAd(PrizeKind.Revive, () => { }); return; }
                if (AdReady(PrizeKind.DoubleRun)) { WatchAd(PrizeKind.DoubleRun, () => { }); return; }
                Hostler.Runs++;
                if (Hostler.Log.Count < 400) Hostler.Log.Add("run " + Hostler.Runs + " " + s.Route.Id + " mile " + r.mile + " kills " + r.kills + " steel " + Readout.Count(s.RunSteel) + " cars " + r.cars.Count + " at " + Readout.Clock(s.State.played));
                s.CloseRun();
            }
        }

        static void BotSpend(Railroad s)
        {
            for (int guard = 0; guard < 400; guard++)
            {
                string best = null; double cost = double.MaxValue; bool car = false;
                foreach (var u in Roster.Upgrades) { if (s.UpgradeMaxed(u.Id)) continue; double c = s.UpgradeCost(u.Id); if (c < cost) { cost = c; best = u.Id; car = false; } }
                foreach (var d in Roster.Cars)
                {
                    if (!s.Built(d.Id) && !s.PlansFound(d.Id)) continue;
                    if (s.Built(d.Id) && d.Id != "engine" && !s.State.train.Contains(d.Id)) continue;
                    double c = s.CarCost(d.Id); if (c < cost) { cost = c; best = d.Id; car = true; }
                }
                if (best == null || cost > s.State.steel) break;
                if (car) s.BuyCar(best); else s.BuyUpgrade(best);
            }
            foreach (var d in Roster.Cars) if (d.Id != "engine" && s.Built(d.Id) && !s.State.train.Contains(d.Id)) s.Couple(d.Id);
        }
    }
}
#endif
