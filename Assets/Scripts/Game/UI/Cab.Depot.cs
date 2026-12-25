using System;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>Between runs: the line to cross, DEPART, what the depot's patrols brought, and the way into every screen.</summary>
    public sealed partial class Cab
    {
        Text _homeSteel, _homeGems, _depotText; RectTransform _depotChip; RectTransform _awardDot, _todayDot, _trainDot;

        void BuildDepot()
        {
            var s = S;
            _homeSteel = Pill(_face, new Vector2(0, 1), new Vector2(24, -20), 320, Plates.Art("steel"), Color.white, () => Open(Page.Workshop));
            _homeGems = Pill(_face, new Vector2(1, 1), new Vector2(-24, -20), 240, Plates.Art("gem"), Color.white, () => Open(Page.Shop));
            if (Consist.PreviewSkin != null) { BuildPreviewBar(); UpdateDepot(); return; }

            // The line: its name on a ribbon, arrows to the others that are open, how far it has been crossed.
            var ribbon = Plates.Nameboard("Line", _face, Plates.Coral); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(720, 110));
            var def = Roster.Routes[s.State.route];
            var t = Plates.Lettering("T", ribbon.transform, def.Name.ToUpperInvariant(), 44, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(60, 24); t.rectTransform.offsetMax = new Vector2(-60, 0); t.Inked(2.5f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 26; t.resizeTextMaxSize = 44;
            int best = s.State.best[s.State.route];
            string next = s.State.route + 1 < Roster.Routes.Count && !s.RouteOpen(s.State.route + 1) ? "  ·  " + Roster.Routes[s.State.route + 1].Name + " opens at mile " + Roster.Routes[s.State.route + 1].Opens : "";
            // What to aim for: a wagon to build, else the next plans, else the next line.
            string worn = s.State.title.Length > 0 ? "  ·  <color=#FFD27A>" + s.State.title + "</color>" : "";
            if (def.Rule != null) worn += "  ·  <color=#FFB38A>" + def.RuleName + "</color>";      // the line's own rule
            var sub = Plates.Lettering("S", _face, (best > 0 ? "Furthest: mile " + best + (s.State.runs > 0 ? "" : next) : def.Blurb) + worn, 28, Color.white, TextAnchor.MiddleCenter, false); sub.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(1200, 40)); sub.Inked(2f);
            // The next goal, and how far there is to go.
            var g = s.NextGoal;
            if (g != null && s.State.runs > 0)
            {
                var gl = Plates.Lettering("G", _face, "NEXT GOAL: " + g.Name + (g.Unit == "mile" ? " at mile " + g.Need + " " + g.Where : "  (" + g.Where + ")"), 26, new Color(1f, 0.9f, 0.6f), TextAnchor.MiddleCenter, false);
                gl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(900, 36)); gl.resizeTextForBestFit = true; gl.resizeTextMinSize = 18; gl.resizeTextMaxSize = 26; gl.Inked(2f);
                Image fill; var bar = Bar(_face, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -198), new Vector2(560, 36), Plates.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)(g.Have / Math.Max(1, g.Need)), 0.03f, 1), 1);
                var bt = Plates.Lettering("T", bar.parent, g.Unit == "mile" ? "mile " + g.Have + " of " + g.Need : Readout.Count(g.Have) + " of " + Readout.Count(g.Need) + " steel", 24, Color.white); bt.rectTransform.Spread(); bt.Inked(2f);
            }
            if (s.State.route > 0)
            {
                var l = Plates.Button("Prev", _face, "◀", Plates.Blue, () => { S.ChooseRoute(S.State.route - 1); }, 36); ((RectTransform)l.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-420, -18), new Vector2(86, 86));
            }
            if (s.RouteOpen(s.State.route + 1))
            {
                var rr = Plates.Button("Next", _face, "▶", Plates.Blue, () => { S.ChooseRoute(S.State.route + 1); }, 36); ((RectTransform)rr.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(420, -18), new Vector2(86, 86));
            }

            // Today's gift and tasks.
            var today = Plates.Button("Today", _face, null, Plates.Gold, () => Open(Page.Today), 30); var td = (RectTransform)today.transform;
            td.Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -110), new Vector2(240, 84));
            var tic = Plates.Swatch("I", td, Color.white); tic.sprite = Plates.Ic("gift"); tic.preserveAspect = true; tic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 6), new Vector2(48, 48));
            var tl = Plates.Lettering("L", td, "TODAY", 30, Color.white); tl.rectTransform.Spread(); tl.rectTransform.offsetMin = new Vector2(66, 14); tl.rectTransform.offsetMax = new Vector2(-10, 0); tl.Inked(2f);
            var tdot = Plates.Swatch("Dot", td, Plates.Coral); tdot.sprite = Plates.Dot; _todayDot = tdot.rectTransform; _todayDot.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8, -6), new Vector2(34, 34));

            // What the patrols brought.
            var chip = Plates.Button("Depot", _face, "", Plates.Gold, ShowDepotCard, 28); _depotChip = (RectTransform)chip.transform;
            _depotChip.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -110), new Vector2(420, 84));
            _depotText = chip.GetComponentInChildren<Text>();

            // This week's trial, once there is something to measure it against.
            if (s.TrialOpen)
            {
                var tb = Plates.Button("Trial", _face, null, Plates.Grape, ShowTrialCard, 26); var trt = (RectTransform)tb.transform;
                trt.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 40), new Vector2(330, 96));
                var ti = Plates.Swatch("I", trt, Color.white); ti.sprite = Plates.Ic("calendar"); ti.preserveAspect = true; ti.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 4), new Vector2(50, 50));
                var tlab = Plates.Lettering("L", trt, "WEEKLY TRIAL\n<size=20>" + (s.TrialBest > 0 ? "best: mile " + s.TrialBest : s.TrialNow.Name) + "</size>", 26, Color.white); tlab.rectTransform.Spread(); tlab.rectTransform.offsetMin = new Vector2(74, 10); tlab.rectTransform.offsetMax = new Vector2(-10, -4); tlab.Inked(2f); tlab.lineSpacing = 0.85f;
            }

            StakesTiles();

            // Christmas: the board (presents, the pass, what is for sale).
            if (s.YuleOpen) YuleTile();

            // DEPART, and whether to set off again by itself.
            var go = Plates.Button("Depart", _face, "DEPART", Plates.Green, () => { if (S.StartRun()) { Calliope.Play("dispatch", 0.9f); Footplate.Thud(); IroncladGame.Instance.Save(); } }, 64);
            ((RectTransform)go.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(520, 150));
            _departButton = (RectTransform)go.transform;
            var auto = Plates.Button("Auto", _face, s.State.auto ? "AUTO: ON" : "AUTO: OFF", s.State.auto ? Plates.Blue : Plates.Off, () => { S.State.auto = !S.State.auto; _dirty = true; Wire(S.State.auto ? "The train sets off again by itself after each run" : "The train waits for you after each run"); }, 26);
            ((RectTransform)auto.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(390, 164), new Vector2(210, 76));

            // Far enough down this line, a run can set off from part-way along it.
            if (s.ExpressMile > 1)
            {
                var ex = Plates.Button("Express", _face, s.State.express ? "FROM MILE " + s.ExpressMile : "FROM MILE 1", s.State.express ? Plates.Blue : Plates.Off, () =>
                {
                    S.State.express = !S.State.express; _dirty = true;
                    Wire(S.State.express ? "Express: set off at mile " + S.ExpressMile + " with scrip and a card from each station passed" : "Set off from the first mile");
                }, 26);
                ((RectTransform)ex.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-400, 164), new Vector2(230, 76));
            }

            // The screens.
            string[] names = { "WORKSHOP", "TRAIN", "AWARDS", "SHOP", "MORE" };
            Page[] pages = { Page.Workshop, Page.Train, Page.Awards, Page.Shop, Page.Settings };
            string[] icons = { "hammer", "box", "trophy", "shop", "gear" };
            Color[] tints = { Plates.Coral, Plates.Blue, Plates.Gold, Plates.Green, Plates.Grape };
            for (int i = 0; i < names.Length; i++)
            {
                var pg = pages[i];
                var b = Plates.Button(names[i], _face, null, tints[i], () => Open(pg), 30);
                var rt = (RectTransform)b.transform; rt.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2((i - 2) * 300, 16), new Vector2(284, 112));
                if (pg == Page.Workshop) _workshopButton = rt;
                if (pg == Page.Train) _trainButton = rt;
                var ic = Plates.Swatch("I", rt, Color.white); ic.sprite = Plates.Ic(icons[i]); ic.preserveAspect = true; ic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 6), new Vector2(56, 56));
                var l = Plates.Lettering("L", rt, names[i], 30, Color.white); l.rectTransform.Spread(); l.rectTransform.offsetMin = new Vector2(80, 14); l.rectTransform.offsetMax = new Vector2(-12, 0); l.Inked(2f);
                if (pg == Page.Train)
                {
                    var tdt = Plates.Swatch("Dot", rt, Plates.Coral); tdt.sprite = Plates.Dot; _trainDot = tdt.rectTransform; _trainDot.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-10, -8), new Vector2(34, 34));
                }
                if (pg == Page.Awards)
                {
                    var dot = Plates.Swatch("Dot", rt, Plates.Coral); dot.sprite = Plates.Dot; _awardDot = dot.rectTransform; _awardDot.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-10, -8), new Vector2(34, 34));
                }
            }
            if (s.State.runs == 0)
            {
                var hint = Plates.Painted("Hint", _face, "plate", Plates.Ink, 36); hint.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 320), new Vector2(1000, 70));
                var ht = Plates.Lettering("T", hint.transform, "Hold the line: get the train as far down the track as you can", 30, Color.white, TextAnchor.MiddleCenter, false); ht.rectTransform.Spread(8); ht.rectTransform.offsetMin = new Vector2(8, 12);
            }
            else if (s.State.runs <= 3 && s.State.upgrades.Count == 0)
            {
                var hint = Plates.Painted("Hint", _face, "plate", Plates.Ink, 36); hint.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 320), new Vector2(1000, 70));
                var ht = Plates.Lettering("T", hint.transform, "Spend your steel in the WORKSHOP: what it buys is kept for good", 30, Color.white, TextAnchor.MiddleCenter, false); ht.rectTransform.Spread(8); ht.rectTransform.offsetMin = new Vector2(8, 12);
            }
            UpdateDepot();
        }

        void UpdateDepot()
        {
            var s = S;
            if (_homeSteel == null) return;
            _homeSteel.text = Readout.Count(s.State.steel);
            _homeGems.text = s.State.gems.ToString();
            double waiting = s.DepotSteel;
            bool show = waiting >= 1 && s.DepotSeconds >= 300;      // not worth a button until the patrols have been out a while
            if (_depotChip.gameObject.activeSelf != show) _depotChip.gameObject.SetActive(show);
            if (show) _depotText.text = "DEPOT  +" + Readout.Count(waiting) + (s.DepotSeconds >= s.DepotCap ? "  (full)" : "");
            if (_awardDot != null) _awardDot.gameObject.SetActive(s.AchievementsReady > 0 || s.MasteriesReady > 0 || s.PostersReady > 0 || s.PathReady > 0 || s.MarksReady > 0);
            if (_todayDot != null) _todayDot.gameObject.SetActive(s.TodayReady > 0 || s.StepsReady > 0);
            if (!_yuleSeen && s.YuleCardDue && !CardUp && !ScreenOpen && Consist.PreviewSkin == null) { _yuleSeen = true; ShowYule("launch"); }
            if (_yuleDot != null) _yuleDot.gameObject.SetActive(s.PresentsWaiting > 0);
            if (!CardUp && !ScreenOpen && s.Run == null && s.State.lessonStep >= 1 && s.NewlyUnlocked.Count > 0) ShowUnlocked();
            if (s.StarterDue && !CardUp && !ScreenOpen && TicketOffice.Staffed) OfferStarter();
            if (_trainDot != null) _trainDot.gameObject.SetActive(s.Unbuilt.Count > 0);
        }

        /// <summary>The Fireman's Pack, offered once (see <see cref="Railroad.StarterOfferDue"/>): what it gives, its price, and
        /// a plain way to say no.</summary>
        void OfferStarter()
        {
            S.StarterOffered(); IroncladGame.Instance.Save();
            PlayStats.Jot("Offer.viewed", ("Offer.product", "ironclad.starter"), ("Offer.from", S.StarterVariant));
            var prod = Railroad.WareOf("ironclad.starter");
            var card = Placard(900, 560, "FIREMAN'S PACK");
            var gem = Plates.Painted("Gem", card, "gem", Color.white, 0); gem.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-150, -100), new Vector2(120, 120));
            var steel = Plates.Painted("Steel", card, "steel", Color.white, 0); steel.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(150, -100), new Vector2(120, 120));
            Plates.Lettering("B", card, "<b>250 gems</b> and <b>" + Readout.Count(Math.Max(prod.Steel, Math.Floor(S.DepotRate * 4))) + " steel</b> to get the workshop going.\nOne time only. Everything in the game can still be earned by playing.", 30, Plates.Ink, TextAnchor.UpperCenter, false)
                .rectTransform.Strip(true, -240, 150, 60);
            var buy = Plates.Button("Buy", card, TicketOffice.Fare(prod), Plates.Green, () => TicketOffice.Book(prod, (ok, msg) => { Wire(msg); if (ok) { Calliope.Play("confirm"); CloseCard(); _dirty = true; } }), 42);
            ((RectTransform)buy.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 44), new Vector2(380, 116));
            var no = Plates.Button("No", card, "NOT NOW", Plates.Off, CloseCard, 38);
            ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-205, 44), new Vector2(380, 116));
        }

        /// <summary>Trying a theme on: its name, take it (or use it, if owned) or go back.</summary>
        void BuildPreviewBar()
        {
            var s = S; var k = Roster.Skin(Consist.PreviewSkin);
            if (k == null) { Consist.PreviewSkin = null; _dirty = true; return; }
            var bar = Plates.Painted("Preview", _face, "panel", Color.white, 40); bar.raycastTarget = true;
            bar.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1180, 230));
            var b = bar.rectTransform;
            Plates.Lettering("T", b, "TRYING ON: " + k.Name.ToUpperInvariant(), 40, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(1100, 54));
            var bl = Plates.Lettering("B", b, k.Blurb, 26, Plates.Dim, TextAnchor.MiddleCenter, false); bl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1100, 40)); bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 18; bl.resizeTextMaxSize = 26;
            bool own = s.SkinOwned(k.Id);
            Action back = () => { Consist.PreviewSkin = null; Calliope.Play("close", 0.5f); _dirty = true; };
            var ware = k.Ware != null ? Railroad.WareOf(k.Ware) : null;
            bool sold = !own && ware != null && s.OnSale(ware);
            string label = own ? "USE IT" : k.Gems > 0 ? k.Gems + " GEMS" : sold ? TicketOffice.Fare(ware) : k.Engines > 0 ? "ENGINE NO. " + (k.Engines + 1) : (k.From ?? "NOT FOR SALE");
            Action take = own ? (Action)(() => { S.UseSkin(k.Id); Consist.PreviewSkin = null; Calliope.Play("build", 0.6f); IroncladGame.Instance.Save(); _dirty = true; })
                : k.Gems > 0 && s.State.gems >= k.Gems ? (Action)(() => BuyTheme(k))
                : sold ? (Action)(() => TicketOffice.Book(ware, (ok, msg) => { Wire(msg); if (ok) { Consist.PreviewSkin = null; Calliope.Play("star", 0.8f); Footplate.Cheer(); } _dirty = true; })) : null;
            var tk = Plates.Button("Take", b, label, own ? Plates.Blue : Plates.Grape, take, 34); ((RectTransform)tk.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(210, 22), new Vector2(380, 100));
            var bk = Plates.Button("Back", b, "BACK", Plates.Off, back, 34); ((RectTransform)bk.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-210, 22), new Vector2(380, 100));
        }

        /// <summary>This week's trial: the train, the rules, the best so far and what the marks give.</summary>
        void ShowTrialCard()
        {
            var s = S; var t = s.TrialNow;
            var card = Placard(1160, 780, "WEEKLY TRIAL");
            Plates.Lettering("N", card, t.Name, 46, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(1000, 60));
            Plates.Lettering("B", card, t.Blurb, 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(1000, 40));
            // The train, engine on the right, every wagon at level t.Level, and the opening card.
            int n = t.Cars.Length + 1; float w = 150;
            for (int i = 0; i < n; i++)
            {
                string type = i == n - 1 ? "engine" : t.Cars[n - 2 - i];
                var pic = CarPicture(card, type); pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - (n - 1) * 0.5f) * w, -206), new Vector2(130, 130));
            }
            var c = Roster.Card(t.Cards[0]);
            string rules = "Every wagon at level " + t.Rung + ", starting with " + c.Name + ". The same train and luck for everyone this week: nothing from your workshop, one free new deal a station, no AUTO fireman and no steel.";
            var rl = Plates.Lettering("R", card, rules, 26, Plates.Ink, TextAnchor.MiddleCenter, false); rl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -350), new Vector2(1040, 80)); rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 18; rl.resizeTextMaxSize = 26;
            string marks = "Mile 10: the title Trial Runner  ·  Mile 25: Proving Ground Regular  ·  Mile 40: the Proving Ground theme";
            var ml = Plates.Lettering("M", card, marks, 24, new Color(0.45f, 0.3f, 0.65f), TextAnchor.MiddleCenter, false); ml.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -462), new Vector2(1040, 60)); ml.resizeTextForBestFit = true; ml.resizeTextMinSize = 16; ml.resizeTextMaxSize = 24;
            int days = (int)(7 - (s.Today + 3) % 7);
            Plates.Lettering("W", card, (s.TrialBest > 0 ? "Your best this week: mile " + s.TrialBest : "No run yet this week") + "  ·  a new trial in " + days + (days == 1 ? " day" : " days"), 28, Plates.Dim, TextAnchor.MiddleCenter, false)
                .rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -532), new Vector2(1040, 44));
            var go = Plates.Button("Go", card, "START TRIAL", Plates.Grape, () =>
            {
                if (!S.StartTrial()) return;
                CloseCard(); Calliope.Play("dispatch", 0.9f); Footplate.Thud();
                PlayStats.Jot("Trial.started", ("Trial.name", S.TrialNow.Name), ("Trial.week", S.Week.ToString()));
                IroncladGame.Instance.Save();
            }, 40);
            ((RectTransform)go.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(210, 40), new Vector2(380, 110));
            var no = Plates.Button("No", card, "NOT NOW", Plates.Off, CloseCard, 38); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-210, 40), new Vector2(380, 110));
            if (!OnAndroid)
            {
                // Everyone rides the same train with the same luck: the week's board is the race.
                var board = Plates.Button("Board", card, "BOARD", Plates.Blue, () => { if (FrontierBoards.Barred != null) Wire(FrontierBoards.Barred); else FrontierBoards.ShowTrial(); }, 30);
                ((RectTransform)board.transform).Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -84), new Vector2(190, 80));
            }
        }

        /// <summary>A celebration of what has just opened up, and the next thing to aim for.</summary>
        void ShowUnlocked()
        {
            var got = S.NewlyUnlocked;
            S.Celebrated(); IroncladGame.Instance.Save();
            var card = Placard(980, 640, "UNLOCKED!");
            var rays = Plates.Painted("Rays", card, "star", new Color(1f, 0.85f, 0.4f, 0.5f), 0); rays.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(200, 200)); rays.gameObject.AddComponent<Spinner>();
            Plates.Lettering("B", card, string.Join("\n", got), 40, Plates.Ink, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(880, 120));
            var g = S.NextGoal;
            if (g != null) Plates.Lettering("N", card, "Next: " + g.Name + (g.Unit == "mile" ? " at mile " + g.Need : ""), 30, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(880, 44));
            Calliope.Play("star", 0.9f); Footplate.Cheer();
            var ok = Plates.Button("Ok", card, "ON WE GO", Plates.Green, CloseCard, 42); ((RectTransform)ok.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(420, 116));
        }

        RectTransform _depotCard;      // the depot's card while it is open (gone with it)

        /// <summary>The patrols' steel: collect it, or twice over for an ad.</summary>
        void ShowDepotCard()
        {
            var s = S;
            double steel = s.DepotSteel;
            if (steel < 1) return;
            var card = Placard(900, 560, "THE DEPOT"); _depotCard = card;
            Plates.Lettering("B", card, "While you were away your patrols worked the line for " + Readout.Clock(s.DepotSeconds) + " and brought home", 32, Plates.Dim, TextAnchor.UpperCenter, false).rectTransform.Strip(true, -96, 90, 60);
            Plates.Lettering("S", card, "+" + Readout.Count(steel) + " steel", 76, Plates.Ink).rectTransform.Strip(true, -190, 100, 40);
            Plates.Lettering("R", card, Readout.Count(s.DepotRate) + " an hour, for up to " + Math.Round(s.DepotCap / 3600) + " hours", 26, Plates.Dim, TextAnchor.UpperCenter, false).rectTransform.Strip(true, -296, 40, 40);
            Action done = () => { CloseCard(); Calliope.Play("coin", 0.9f); Footplate.Cheer(); IroncladGame.Instance.Save(); _dirty = true; };
            bool ad = AdReady(PrizeKind.DoubleDepot);
            var c = Plates.Button("Collect", card, "COLLECT", ad ? Plates.Off : Plates.Green, () => { S.CollectDepot(); done(); }, 40);
            ((RectTransform)c.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(ad ? -210 : 0, 44), new Vector2(390, 124));
            if (ad)
            {
                var d = Plates.Button("Double", card, AdLabel("DOUBLE IT"), Plates.Gold, () => WatchAd(PrizeKind.DoubleDepot, done), 38);
                ((RectTransform)d.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(210, 44), new Vector2(390, 124));
            }
        }
    }
}
