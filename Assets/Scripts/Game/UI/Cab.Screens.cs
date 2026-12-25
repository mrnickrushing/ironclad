using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>The screens that open over the depot: workshop, train, awards, shop, settings.</summary>
    public sealed partial class Cab
    {
        enum Page { None, Workshop, Train, Awards, Shop, Settings, Today }
        Page _screen = Page.None;
        RectTransform _list; float _listY;

        int _bulk;      // 0: one level at a time, 1: ten, 2: as many as the steel buys
        int BulkN { get { return _bulk == 0 ? 1 : _bulk == 1 ? 10 : Railroad.BuyMax; } }

        /// <summary>The ×1 / ×10 / MAX switch at the top of the workshop and the train.</summary>
        void BulkSwitch(RectTransform p)
        {
            string[] names = { "BUY ×1", "BUY ×10", "BUY MAX" };
            var b = Plates.Button("Bulk", p, names[_bulk], _bulk == 0 ? Plates.Off : Plates.Grape, () => { _bulk = (_bulk + 1) % 3; Calliope.Play("click", 0.5f); RefreshScreen(); }, 28);
            ((RectTransform)b.transform).Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-96, -16), new Vector2(210, 76));
            // The line under the title makes room for it.
            var about = p.Find("About") as RectTransform;
            if (about != null) { about.anchoredPosition = new Vector2(-20, about.anchoredPosition.y); about.sizeDelta = new Vector2(800, 40); var at = about.GetComponent<Text>(); at.resizeTextForBestFit = true; at.resizeTextMinSize = 18; at.resizeTextMaxSize = 28; }
        }

        /// <summary>A price with how many levels it buys.</summary>
        static string Price(double cost, int levels) { return Readout.Count(cost) + " steel" + (levels > 1 ? "\n<size=22>" + levels + " levels</size>" : ""); }

        void Open(Page s)
        {
            if (s == Page.Shop && _screen != Page.Shop) PlayStats.Jot("Shop.opened");
            _screen = s; _listY = 0; _list = null; _shuntFrom = -1;
            Calliope.Play("open", 0.5f);
            RefreshScreen();
            if (_screenRoot.childCount > 1) _screenRoot.GetChild(_screenRoot.childCount - 1).gameObject.AddComponent<SpringIn>();
        }

        void CloseScreen() { _screen = Page.None; _list = null; Plates.Clear(_screenRoot); Calliope.Play("close", 0.4f); }

        void RefreshScreen()
        {
            switch (_screen)
            {
                case Page.Workshop: ShowWorkshop(); break;
                case Page.Train: ShowTrain(); break;
                case Page.Awards: ShowAwards(); break;
                case Page.Shop: ShowShop(); break;
                case Page.Settings: ShowSettings(); break;
                case Page.Today: ShowToday(); break;
            }
        }

        static readonly Dictionary<string, string> About = new Dictionary<string, string>
        {
            { "WORKSHOP", "Steel buys these for good. Seals, further down, buy rarer things." },
            { "THE TRAIN", "Build wagons, raise their levels and choose their order." },
            { "TODAY", "A gift every day, three tasks and the expedition. A missed day loses nothing." },
            { "AWARDS", "Gems for what you've done on the line. Tap a green one to take it." },
            { "SHOP", "Gems speed things up. Everything here is optional: the whole game can be played free." },
            { "SETTINGS", "Sound, reminders, your account and help." },
        };

        /// <summary>The frame every screen shares: a dimmed game, a paper panel, the title on a ribbon, a close button and a
        /// scrolling list. Returns the panel; <see cref="_list"/> is where rows go.</summary>
        RectTransform Frame(string title, float listTop = 70)
        {
            if (_list != null) _listY = _list.anchoredPosition.y;
            Plates.Clear(_screenRoot);
            var dim = Plates.Swatch("Dim", _screenRoot, new Color(0.14f, 0.07f, 0.04f, 0.62f)); dim.raycastTarget = true; dim.rectTransform.Flood();
            dim.gameObject.AddComponent<Button>().onClick.AddListener(CloseScreen);
            var panel = Plates.Painted("Panel", _screenRoot, "panel", Color.white, 60); panel.raycastTarget = true;
            var p = panel.rectTransform; p.anchorMin = new Vector2(0.5f, 0); p.anchorMax = new Vector2(0.5f, 1); p.pivot = new Vector2(0.5f, 0.5f); p.offsetMin = new Vector2(-760, 24); p.offsetMax = new Vector2(760, -70);
            var ribbon = Plates.Nameboard("Ribbon", p, Plates.Coral); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(620, 116));
            var t = Plates.Lettering("Title", ribbon.transform, title, 52, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Inked(2.5f);
            var x = Plates.Button("X", p, "✕", Plates.Coral, CloseScreen, 34); ((RectTransform)x.transform).Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-26, -30), new Vector2(84, 84));
            var steel = Pill(p, new Vector2(0, 1), new Vector2(26, -14), 280, Plates.Art("steel"), Color.white); steel.text = Readout.Count(S.State.steel);

            string about; string key = title.StartsWith("SHOP") ? "SHOP" : title;
            if (About.TryGetValue(key, out about))
            {
                var ab = Plates.Lettering("About", p, about, 28, Plates.Dim, TextAnchor.MiddleCenter, false);
                ab.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(120, -listTop + 8), new Vector2(1100, 40));
                ab.resizeTextForBestFit = true; ab.resizeTextMinSize = 18; ab.resizeTextMaxSize = 28; ab.verticalOverflow = VerticalWrapMode.Truncate;      // one line: a second would run into the list
                listTop += 44;
            }
            var view = Plates.Rect("View", p); view.Spread(); view.offsetMin = new Vector2(34, 44); view.offsetMax = new Vector2(-34, -listTop);
            view.gameObject.AddComponent<RectMask2D>();
            var catcher = view.gameObject.AddComponent<Image>(); catcher.color = new Color(0, 0, 0, 0); catcher.raycastTarget = true;
            _list = Plates.Rect("List", view); _list.anchorMin = new Vector2(0, 1); _list.anchorMax = new Vector2(1, 1); _list.pivot = new Vector2(0.5f, 1); _list.offsetMin = _list.offsetMax = Vector2.zero;
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = _list; sr.horizontal = false; sr.viewport = view; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
            return p;
        }

        void EndList(float height) { _list.sizeDelta = new Vector2(0, height); _list.anchoredPosition = new Vector2(0, Mathf.Max(0, _listY)); }

        /// <summary>A row: a picture, a name and what it is, and a button (or a word where the button would be).</summary>
        RectTransform _lastEntryButton;   // the button of the row Entry made last

        float Entry(float y, Sprite icon, Color iconTint, string name, string blurb, string button, Color colour, Action tap, string status = null, bool lit = false)
        {
            float H = 122;
            var row = Plates.Painted("Row", _list, "card", lit ? new Color(0.76f, 0.93f, 0.72f) : Plates.Card, 26); row.rectTransform.Strip(true, y, H - 10);
            if (icon != null) { var ic = Plates.Swatch("I", row.transform, iconTint); ic.sprite = icon; ic.preserveAspect = true; ic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(84, 84)); }
            var n = Plates.Lettering("N", row.transform, name, 34, Plates.Ink, TextAnchor.UpperLeft); n.rectTransform.Spread(); n.rectTransform.offsetMin = new Vector2(124, 0); float right = button != null ? -330 : status != null ? -200 : -24; n.rectTransform.offsetMax = new Vector2(right, -12);
            var b = Plates.Lettering("B", row.transform, blurb, 25, Plates.Dim, TextAnchor.LowerLeft, false); b.rectTransform.Spread(); b.rectTransform.offsetMin = new Vector2(124, 12); b.rectTransform.offsetMax = new Vector2(right, -50);
            // A description that needs a second line gets a taller row; in one line's room it was shrunk to very small print.
            if (b.rectTransform.rect.width > 100 && b.preferredHeight > 42) { H = 152; row.rectTransform.Strip(true, y, H - 10); }
            b.resizeTextForBestFit = true; b.resizeTextMinSize = 17; b.resizeTextMaxSize = 25; b.verticalOverflow = VerticalWrapMode.Truncate;
            if (button != null)
            {
                var btn = Plates.Button("B", row.transform, button, tap == null ? Plates.Off : colour, tap, 32);
                ((RectTransform)btn.transform).Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 2), new Vector2(300, 88));
                _lastEntryButton = (RectTransform)btn.transform;
                if (tap != null) btn.gameObject.AddComponent<HoldRepeat>().Tap = tap;
            }
            else if (status != null) { var st = Plates.Lettering("S", row.transform, status, 30, new Color(0.12f, 0.5f, 0.2f), TextAnchor.MiddleRight); st.rectTransform.Spread(); st.rectTransform.offsetMax = new Vector2(-30, 0); }
            return y - H;
        }

        float Heading(float y, string text)
        {
            var l = Plates.Lettering("H", _list, text, 30, Plates.Dim, TextAnchor.LowerLeft); l.rectTransform.Strip(true, y, 50, 8);
            return y - 58;
        }

        // ---- the workshop ----

        static string UpgradeNow(Railroad s, UpgradeDef u)
        {
            int lv = s.UpgradeLevel(u.Id);
            switch (u.Id)
            {
                case "slots": return "Now " + s.Slots + " wagons";
                case "speed": return "Now up to x" + Roster.Speeds[s.SpeedsOpen - 1].ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                case "start": return "Now " + Readout.Count(s.StartScrip) + " scrip";
                case "whistle": return "Now every " + Math.Round(s.WhistleEvery) + " s";
                case "mend": return lv == 0 ? "" : "Now " + (u.Step * lv * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "% a second";
                default: return lv == 0 ? "" : "Now +" + Math.Round(u.Step * lv * 100) + "%";
            }
        }

        void ShowWorkshop()
        {
            var s = S;
            var frame = Frame("WORKSHOP"); BulkSwitch(frame);
            float y = 0;
            // One buy marked as the best: the cheapest of the upgrades every train fights with (damage, rate, hull).
            string bestBuy = null; double bestCost = double.MaxValue;
            foreach (var core in new[] { "power", "rate", "hull" })
                if (Roster.Upgrades.Exists(u => u.Id == core) && !s.UpgradeMaxed(core) && s.UpgradeCost(core) < bestCost) { bestCost = s.UpgradeCost(core); bestBuy = core; }
            foreach (var u in Roster.Upgrades)
            {
                var id = u.Id; bool max = s.UpgradeMaxed(id); int levels; double cost = s.UpgradeCostN(id, BulkN, out levels); bool can = s.State.steel >= cost;
                bool best = id == bestBuy;
                y = Entry(y, Plates.Ic(id == "slots" ? "box" : id == "speed" ? "bolt" : id == "whistle" ? "bell" : id == "scrip" || id == "start" ? "coins" : id == "steel" ? "sack" : id == "hull" || id == "plate" || id == "mend" ? "wrench" : "target"), Plates.Ink,
                    u.Name + "  <size=24><color=#7A5A40>level " + s.UpgradeLevel(id) + "</color>" + (best ? "  <color=#2E7D32>BEST BUY</color>" : "") + "</size>", (u.Blurb + ".  " + UpgradeNow(s, u)).TrimEnd(),
                    max ? null : Price(cost, levels), Plates.Green, max || !can ? null : (Action)(() => { if (S.BuyUpgrades(id, BulkN) > 0) { Calliope.Play("build", 0.6f); Footplate.Tap(); } }), max ? "MAX" : null, best && can);
            }
            y = Heading(y, "THE BARON'S SEALS: you have " + s.State.seals + ". One from every carriage you bring down.");
            foreach (var d in Roster.Perks)
            {
                var id = d.Id; bool max = s.PerkMaxed(id); int cost = s.PerkCost(id); bool can = s.State.seals >= cost;
                y = Entry(y, Plates.Ic("medal"), Plates.Ink, d.Name + "  <size=24><color=#7A5A40>level " + s.PerkLevel(id) + " of " + d.Max + "</color></size>", d.Blurb + ".",
                    max ? null : cost + (cost == 1 ? " seal" : " seals"), Plates.Grape, max || !can ? null : (Action)(() => { if (S.BuyPerk(id)) { Calliope.Play("star", 0.7f); Footplate.Cheer(); IroncladGame.Instance.Save(); } }), max ? "MAX" : null);
            }
            if (s.RenewShown) y = NewEngineRows(y);
            EndList(-y + 30);
        }

        // ---- a new engine ----

        float NewEngineRows(float y)
        {
            var s = S;
            int n = s.ChartersOnRenew, have = s.State.charters;
            y = Heading(y, "A NEW ENGINE: charters held " + have + (have > 0 ? " (+" + Mathf.RoundToInt(have * (float)Roster.CharterBonus * 100) + "% steel and damage)" : ""));
            string body = n > 0
                ? "Start the workshop and the wagons again for " + n + (n == 1 ? " charter" : " charters") + ": +" + Mathf.RoundToInt(n * (float)Roster.CharterBonus * 100) + "% more steel and damage, for good. " + Readout.Count(s.SteelToNextCharter) + " more steel on this engine for " + (n + 1) + "."
                : "Every charter makes steel and damage " + Mathf.RoundToInt((float)Roster.CharterBonus * 100) + "% stronger, for good. This engine has earned " + Readout.Count(s.EngineSteel) + " steel: " + Readout.Count(s.SteelToNextCharter) + " more for the first charter.";
            string why = s.State.run != null ? "FINISH THE RUN" : null;
            y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon("engine@charter") : Plates.Art("star"), Color.white, "Build a new engine" + (s.State.engines > 0 ? "  <size=24><color=#7A5A40>engine no. " + (s.State.engines + 1) + "</color></size>" : ""), body,
                n > 0 && why == null ? "NEW ENGINE" : null, Plates.Gold, n > 0 && s.CanRenew ? (Action)AskRenew : null, n > 0 ? why : "NOT YET", n > 0 && s.CanRenew);
            return y;
        }

        void AskRenew()
        {
            var s = S; int n = s.ChartersOnRenew;
            Confirm("A NEW ENGINE?", "You get " + n + (n == 1 ? " charter" : " charters") + ": +" + Mathf.RoundToInt(n * (float)Roster.CharterBonus * 100) + "% steel and damage for good.\n\nYour steel, workshop and wagons start again from a Gatling Car. You keep gems, seals and perks, the lines and plans you have found, awards, liveries and purchases.",
                "BUILD IT", Plates.Gold, () =>
                {
                    int got = S.Renew();
                    if (got <= 0) return;
                    Calliope.Play("star", 0.9f); Footplate.Cheer(); IroncladGame.Instance.Save(true);
                    Wire("Engine no. " + (S.State.engines + 1) + " is on the rails: +" + got + (got == 1 ? " charter" : " charters"));
                    if (_screen == Page.Workshop) ShowWorkshop();
                }, "NOT YET");
        }

        // ---- liveries ----

        float LiveryRows(float y)
        {
            var s = S;
            y = Heading(y, "THEMES: paint for the whole train, its smoke and its flags. Looks only. SEE IT to try one on.");
            foreach (var k in Roster.Skins)
            {
                var id = k.Id; bool own = s.SkinOwned(id), on = s.State.skin == id;
                var ware = k.Ware != null ? Railroad.WareOf(k.Ware) : null;
                bool sold = !own && ware != null && s.OnSale(ware);      // the Christmas livery, for real money in December
                string button = on ? null : own ? "USE" : k.Gems > 0 ? k.Gems + " GEMS" : sold ? TicketOffice.Fare(ware) : null;
                Action tap = null;
                if (!on && own) tap = () => { if (S.UseSkin(id)) { Calliope.Play("build", 0.6f); IroncladGame.Instance.Save(); } };
                else if (!own && k.Gems > 0 && s.State.gems >= k.Gems) tap = () => BuyTheme(k);
                else if (sold) tap = () => TicketOffice.Book(ware, (ok, msg) => { Wire(msg); if (ok) { Calliope.Play("confirm"); Footplate.Cheer(); _dirty = true; } if (_screen == Page.Train) Open(Page.Train); });
                string status = on ? "IN USE" : !own && k.Gems <= 0 ? (k.Engines > 0 ? "ENGINE NO. " + (k.Engines + 1) : k.From) : null;
                y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon("engine@" + id) : null, Color.white, k.Name, k.Blurb, button, own ? Plates.Blue : Plates.Grape, tap, status, on);
                // SEE IT: try it on at the depot.
                if (!on && s.Run == null)
                {
                    var row = _list.GetChild(_list.childCount - 1);
                    foreach (var t in row.GetComponentsInChildren<Text>()) if (t.transform.parent == row) t.rectTransform.offsetMax = new Vector2(Mathf.Min(t.rectTransform.offsetMax.x, t.name == "S" ? -190 : -500), t.rectTransform.offsetMax.y);
                    var see = Plates.Button("See", row, "SEE IT", Plates.Blue, () => PreviewTheme(id), 28);
                    ((RectTransform)see.transform).Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(button != null ? -324 : -14, 2), new Vector2(160, 88));
                }
            }
            return y;
        }

        void BuyTheme(SkinDef k)
        {
            if (!S.BuySkin(k.Id)) return;
            Consist.PreviewSkin = null;
            Calliope.Play("star", 0.8f); Footplate.Cheer(); IroncladGame.Instance.Save(true); Wire(k.Name + " is on the train");
            PlayStats.Jot("Theme.bought", ("Theme.id", k.Id));
            _dirty = true;
        }

        /// <summary>Closes the screens and shows the train at the depot in another theme, with a way to take it or go back.</summary>
        void PreviewTheme(string id)
        {
            Consist.PreviewSkin = id;
            PlayStats.Jot("Theme.previewed", ("Theme.id", id));
            _screen = Page.None; _list = null; Plates.Clear(_screenRoot);
            Calliope.Play("open", 0.5f); _dirty = true;
        }

        // ---- the train ----

        void ShowTrain()
        {
            var s = S;
            var p = Frame("THE TRAIN"); BulkSwitch(p);
            float y = 0;
            var head = Plates.Rect("Order", _list); head.Strip(true, y, 320);
            var help = Plates.Lettering("H", head, _shuntFrom >= 0 ? "Now tap where it should go: under each wagon is what the move would change." : "The engine leads, on the right. Tap a wagon, then where it should go (✕ takes it off). Under each: what its neighbours give it.", 26, Plates.Dim, TextAnchor.MiddleCenter, false);
            help.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(1400, 40)); help.resizeTextForBestFit = true; help.resizeTextMinSize = 18; help.resizeTextMaxSize = 26;
            TrainRow(head, new Vector2(0, -46), false);
            SpareRow(head, new Vector2(0, -266));
            y -= 340;
            _firstBuild = null;
            var first = FirstBuild;
            if (first != null)
            {
                // A new train's second wagon is the step that matters most: it goes first, not under the formations.
                var fid = first.Id;
                y = Heading(y, "READY TO BUILD: a second wagon fights beside the first");
                y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon(fid) : null, Color.white, first.Name, first.Blurb, "BUILD  " + Readout.Count(first.Steel) + " steel", Plates.Gold,
                    () => { if (S.BuyCars(fid, 1) > 0) { Calliope.Play("build", 0.7f); Footplate.Cheer(); IroncladGame.Instance.Save(true); Wire("The " + first.Name + " is coupled on"); Open(Page.Train); } }, null, true);
                _firstBuild = _lastEntryButton;
            }
            y = FormationRows(y);
            y = BuildRows(y);
            y = Heading(y, "WAGONS");
            foreach (var d in Roster.Cars)
            {
                var id = d.Id; int lv = s.CarLevel(id); bool built = lv > 0; bool plans = built || s.PlansFound(id);
                int levels; double cost = s.CarCostN(id, built ? BulkN : 1, out levels); bool can = s.State.steel >= cost;
                string stats = d.Support ? d.Blurb : d.Blurb + "  " + Readout.Count(d.Damage * Math.Pow(Roster.CarPower, Math.Max(0, lv - 1)) * s.DamageMult) + " damage every " + d.Interval.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " s";
                if (!plans) y = Entry(y, Plates.Ic("lock"), Plates.Dim, d.Name, "The plans turn up at mile " + d.Mile + " on any line.", null, Plates.Off, null, "MILE " + d.Mile);
                else y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon(id) : null, Color.white, d.Name + (built ? "  <size=24><color=#7A5A40>level " + lv + "</color>" + TierTag(id, lv) + "</size>" : ""), stats,
                    built ? Price(cost, levels) : "BUILD  " + Readout.Count(cost) + " steel", built ? Plates.Green : Plates.Gold, can ? (Action)(() => { if (S.BuyCars(id, S.Built(id) ? BulkN : 1) > 0) { Calliope.Play("build", 0.7f); Footplate.Tap(); } }) : null, null, !built);
            }
            y = LiveryRows(y);
            y = PaintRows(y);
            EndList(-y + 30);
        }

        static readonly string[] TierNames = { "", "PLATED", "BRASS-BOUND", "WAR-FITTED" };

        /// <summary>The look a wagon has earned, and the level that brings the next one.</summary>
        string TierTag(string id, int lv)
        {
            if (id == "engine") return "";
            int t = S.CarTier(id);
            string now = t > 0 ? "  <color=#B8860B>" + TierNames[t] + "</color>" : "";
            return t < Roster.TierLevels.Length ? now + "  <color=#9A8A78>new look at " + Roster.TierLevels[t] + "</color>" : now;
        }

        // ---- builds that work ----

        float BuildRows(float y)
        {
            var s = S;
            y = Heading(y, "BUILDS THAT WORK: tried and tested orders, coupled up in one tap");
            for (int i = 0; i < Railroad.Builds.Count; i++)
            {
                var b = Railroad.Builds[i]; int k = i;
                var miss = s.BuildMissing(b);
                string order = string.Join(" · ", Array.ConvertAll(b.Cars, c => Short(c)));
                string blurb = b.Why + "\n<color=#7A5A40>" + order + "</color>";
                if (miss.Count > 0) blurb = b.Why + "\n<color=#C8321E>Needs: " + string.Join(", ", miss.ConvertAll(c => Roster.Car(c).Name)) + "</color>";
                bool can = miss.Count == 0 && s.CanCouple;
                y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon(b.Cars[0]) : null, Color.white, b.Name, blurb,
                    miss.Count == 0 ? "COUPLE UP" : null, Plates.Blue, can ? (Action)(() => { if (S.UseBuild(k)) { Calliope.Play("build", 0.7f); Footplate.Tap(); PlayStats.Jot("Build.used", ("Build.name", b.Name)); IroncladGame.Instance.Save(); } }) : null,
                    miss.Count > 0 ? "NOT YET" : null);
            }
            return y;
        }

        // ---- formations ----

        float FormationRows(float y)
        {
            var s = S;
            y = Heading(y, "FORMATIONS: save this order, couple it up again in one tap (here or at a station)");
            for (int i = 0; i < Railroad.Formations; i++)
            {
                int slot = i; var f = s.State.formations[i];
                string what = f.cars.Count == 0 ? "Empty: SAVE keeps the order coupled now" : string.Join(" · ", f.cars.ConvertAll(c => Short(c)));
                const float H = 112;
                var row = Plates.Painted("Row", _list, "card", Plates.Card, 26); row.rectTransform.Strip(true, y, H - 10);
                var n = Plates.Lettering("N", row.transform, "Formation " + (char)('A' + i), 32, Plates.Ink, TextAnchor.UpperLeft); n.rectTransform.Spread(); n.rectTransform.offsetMin = new Vector2(30, 0); n.rectTransform.offsetMax = new Vector2(-560, -10);
                var b = Plates.Lettering("B", row.transform, what, 24, Plates.Dim, TextAnchor.LowerLeft, false); b.rectTransform.Spread(); b.rectTransform.offsetMin = new Vector2(30, 10); b.rectTransform.offsetMax = new Vector2(-560, -50);
                b.resizeTextForBestFit = true; b.resizeTextMinSize = 16; b.resizeTextMaxSize = 24;
                var save = Plates.Button("Save", row.transform, "SAVE", Plates.Grape, () => { if (S.SaveFormation(slot)) { Calliope.Play("claim", 0.6f); Wire("Formation " + (char)('A' + slot) + " saved"); IroncladGame.Instance.Save(); } }, 30);
                ((RectTransform)save.transform).Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-290, 0), new Vector2(240, 80));
                bool can = f.cars.Count > 0 && s.CanCouple;
                var use = Plates.Button("Use", row.transform, "USE", can ? Plates.Blue : Plates.Off, can ? (Action)(() => { if (S.UseFormation(slot)) { Calliope.Play("build", 0.6f); _shuntFrom = -1; PlayStats.Jot("Formation.used", ("Formation.slot", slot.ToString())); IroncladGame.Instance.Save(); } }) : null, 30);
                ((RectTransform)use.transform).Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(240, 80));
                y -= H;
            }
            return y;
        }

        // ---- today ----

        void ShowToday()
        {
            var s = S;
            Frame("TODAY");
            float y = 0;
            y = Heading(y, "THE WEEK'S GIFTS");
            var row = Plates.Rect("Gifts", _list); row.Strip(true, y, 170);
            for (int i = 0; i < Railroad.Parcels.Length; i++)
            {
                var g = Railroad.Parcels[i]; bool taken = i < s.ParcelIndex, next = i == s.ParcelIndex;
                var tile = Plates.Painted("G", row, "card", next && s.ParcelWaiting ? new Color(0.76f, 0.93f, 0.72f) : taken ? new Color(0.84f, 0.8f, 0.72f) : Plates.Card, 26);
                tile.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - 3) * 196, 0), new Vector2(186, 160));
                Plates.Lettering("D", tile.transform, "DAY " + (i + 1), 24, Plates.Dim).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(170, 30));
                var ic = Plates.Swatch("I", tile.transform, taken ? new Color(1, 1, 1, 0.4f) : Color.white); ic.sprite = Plates.Art(g.Gems > 0 ? "gem" : "steel"); ic.preserveAspect = true;
                ic.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(64, 64));
                Plates.Lettering("V", tile.transform, taken ? "TAKEN" : g.Gems > 0 ? g.Gems + " gems" : Readout.Count(s.GiftSteel(g)) + " steel", 24, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(176, 30));
            }
            y -= 180;
            var take = Plates.Button("Take", _list, s.ParcelWaiting ? "TAKE TODAY'S GIFT" : "COME BACK TOMORROW", s.ParcelWaiting ? Plates.Green : Plates.Off, s.ParcelWaiting ? (Action)(() => { if (S.OpenParcel()) { Calliope.Play("claim", 0.9f); Footplate.Cheer(); IroncladGame.Instance.Save(); } }) : null, 36);
            var tr = (RectTransform)take.transform; tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1); tr.pivot = new Vector2(0.5f, 1); tr.anchoredPosition = new Vector2(0, y); tr.sizeDelta = new Vector2(560, 96);
            y -= 116;
            y = Heading(y, "TODAY'S TASKS");
            for (int i = 0; i < Railroad.TasksADay; i++)
            {
                var t = s.TaskAt(i); int k = i; bool done = s.OrderFilled(i), claimed = s.OrderPaid(i);
                y = Entry(y, Plates.Ic("tasks"), Plates.Ink, string.Format(t.Text, Readout.Count(t.Goal)), Readout.Count(s.OrderProgress(i)) + " of " + Readout.Count(t.Goal) + " today",
                    claimed ? null : "+" + t.Gems + " gems", Plates.Green, done && !claimed ? (Action)(() => { if (S.CashOrder(k)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); IroncladGame.Instance.Save(); } }) : null, claimed ? "DONE" : null, done && !claimed);
            }
            y = ExpeditionRows(y);
            EndList(-y + 30);
        }

        /// <summary>The expedition track: miles rolled move it along; every step gives something, free.</summary>
        float ExpeditionRows(float y)
        {
            var s = S;
            int tier = s.ExpTier; double pts = s.ExpPoints;
            y = Heading(y, "THE EXPEDITION: " + s.SeasonDaysLeft + (s.SeasonDaysLeft == 1 ? " day" : " days") + " left. Every mile rolled moves you on; a boss counts five.");
            {
                Image fill; var bar = Bar(_list, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y - 6), new Vector2(1100, 46), Plates.Gold, out fill);
                double into = tier >= Railroad.Tiers ? 1 : (pts - tier * Railroad.PerTier) / Railroad.PerTier;
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)into, 0.03f, 1), 1);
                var bt = Plates.Lettering("T", bar.parent, tier >= Railroad.Tiers ? "The whole track is done" : "Step " + tier + " of " + Railroad.Tiers + "  ·  " + Mathf.CeilToInt((float)((tier + 1) * Railroad.PerTier - pts)) + " miles to the next", 26, Color.white); bt.rectTransform.Spread(); bt.Inked(2f);
                y -= 70;
            }
            int shown = 0;
            foreach (var st in Railroad.Steps)
            {
                bool reached = st.Tier <= tier, claimed = s.StepClaimed(st.Tier);
                if (claimed) continue;
                if (!reached && shown >= 5) break;
                int k = st.Tier;
                string what = st.Gift == "steel" ? Readout.Count(s.StepSteel(st)) + " steel" : Railroad.StepName(st);
                Sprite icon = st.Gift == "steel" ? Plates.Art("steel") : st.Gift == "gems" ? Plates.Art("gem") : st.Gift == "seal" ? Plates.Ic("medal") : Plates.Art("star");
                y = Entry(y, icon, st.Gift == "seal" ? Plates.Ink : Color.white, "Step " + st.Tier + ":  " + what, reached ? "Ready" : Readout.Count(st.Need - pts) + " more miles",
                    reached ? "CLAIM" : null, Plates.Green, reached ? (Action)(() => { if (S.ClaimStep(k)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); PlayStats.Jot("Expedition.claimed", ("Expedition.tier", k.ToString())); IroncladGame.Instance.Save(); } }) : null,
                    null, reached);
                if (!reached) shown++;
            }
            return y;
        }

        // ---- awards ----

        static int Rank(Railroad s, HonourDef a) { return s.HonourTaken(a) ? 2 : s.HonourEarned(a) ? 0 : 1; }

        /// <summary>The Wanted board: a poster for each raider, elite and boss, ready ones first.</summary>
        float WantedRows(float y)
        {
            var s = S;
            y = Heading(y, "WANTED: every tier pays gems and a bounty for good, +2% scrip from that raider");
            var order = new List<PosterDef>(Railroad.Posters);
            order.Sort((a, b) => (s.PosterReady(b) ? 1 : 0).CompareTo(s.PosterReady(a) ? 1 : 0));
            foreach (var p in order)
            {
                var id = p.Id; int tier = s.PosterTier(id); bool done = tier >= p.Goals.Length, ready = s.PosterReady(p);
                double have = s.WantedKills(id);
                string stars = new string('★', tier) + new string('☆', p.Goals.Length - tier);
                string next = done ? "Every tier claimed" : "Next: " + Readout.Count(p.Goals[tier]) + " for " + p.Gems[tier] + " gems";
                Sprite icon = Consist.Instance != null && !p.Elite ? Consist.Instance.FoeIcon(id) : null;
                y = Entry(y, icon != null ? icon : Plates.Ic(p.Elite ? "crown" : "target"), icon != null ? Color.white : p.Elite ? Consist.EliteColour(id == "armoured" ? 1 : id == "swift" ? 2 : 3) : Plates.Ink,
                    p.Name + "  <size=26><color=#B8862B>" + stars + "</color></size>", p.Blurb + ".  " + next + (tier > 0 ? "  ·  <color=#2E7D32>+" + tier * 2 + "% scrip</color>" : ""),
                    ready ? "CLAIM" : null, Plates.Gold,
                    ready ? (Action)(() => { if (S.ClaimPoster(id)) { Calliope.Play("star", 0.9f); Footplate.Cheer(); PlayStats.Jot("Wanted.claimed", ("Poster.id", id), ("Poster.tier", S.PosterTier(id).ToString())); IroncladGame.Instance.Save(true); Open(Page.Awards); } }) : null,
                    done ? "DONE" : ready ? null : Readout.Count(have) + " / " + Readout.Count(p.Goals[tier]), ready);
            }
            return y;
        }

        void ShowAwards()
        {
            var s = S;
            Frame("AWARDS");
            float y = 0;
            if (!OnAndroid)
                y = Entry(y, Plates.Ic("trophy"), Plates.Ink, "This week's furthest run", "Every run counts toward this week's board on Game Center. It starts again every Monday.", "SEE", Plates.Blue,
                    FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowWeekly : () => Wire(FrontierBoards.Barred));
            y = PathRows(y);
            y = WantedRows(y);
            y = Heading(y, "MASTERY: long goals. Each gives a title, some a theme for the whole train.");
            foreach (var m in Railroad.Masteries)
            {
                var id = m.Id; bool done = s.MasteryDone(m), claimed = s.MasteryClaimed(m);
                double have = Math.Min(m.Goal, m.Have(s));
                var skin = m.Skin != null ? Roster.Skin(m.Skin) : null;
                string gives = "Title: " + m.Title + (skin != null ? "  ·  Theme: " + skin.Name : "");
                y = Entry(y, Plates.Ic("medal"), claimed ? new Color(0.3f, 0.25f, 0.2f, 0.45f) : Plates.Ink, m.Name, m.Blurb + "\n<color=#7A5A40>" + gives + "</color>",
                    done && !claimed ? "CLAIM" : null, Plates.Gold, done && !claimed ? (Action)(() => { if (S.ClaimMastery(id)) { Calliope.Play("star", 0.9f); Footplate.Cheer(); PlayStats.Jot("Mastery.claimed", ("Mastery.id", id)); IroncladGame.Instance.Save(); Wire("Title: " + m.Title); } }) : null,
                    claimed ? "DONE" : done ? null : Readout.Count(have) + " / " + Readout.Count(m.Goal), done && !claimed);
            }
            if (s.State.titles.Count > 0)
            {
                y = Heading(y, "TITLES: worn on the depot under your conductor's name");
                foreach (var t in s.State.titles)
                {
                    var title = t; bool worn = s.State.title == t;
                    y = Entry(y, Plates.Ic("crown"), Plates.Ink, title, worn ? "Worn now" : "Earned", worn ? "TAKE OFF" : "WEAR", worn ? Plates.Off : Plates.Blue,
                        () => { if (S.UseTitle(worn ? "" : title)) { Calliope.Play("build", 0.6f); PlayStats.Jot("Title.worn", ("Title.name", worn ? "" : title)); IroncladGame.Instance.Save(); } });
                }
            }
            y = Heading(y, "AWARDS");
            var list = new List<HonourDef>(Railroad.Honours);
            list.Sort((a, b) => Rank(s, a).CompareTo(Rank(s, b)));
            foreach (var a in list)
            {
                var id = a.Id; bool done = s.HonourEarned(a), claimed = s.HonourTaken(a);
                double have = Math.Min(a.Goal, a.Have(s));
                y = Entry(y, Plates.Art("star"), claimed ? new Color(1, 1, 1, 0.45f) : Color.white, a.Name, a.Blurb + (done || a.Goal <= 1 ? "" : "  (" + Readout.Count(have) + " of " + Readout.Count(a.Goal) + ")"),
                    claimed ? null : "+" + a.Gems + " gems", Plates.Green, done && !claimed ? (Action)(() => { if (S.TakeHonour(id)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); IroncladGame.Instance.Save(); } }) : null, claimed ? "TAKEN" : null, done && !claimed);
            }
            EndList(-y + 30);
        }

        // ---- the shop ----

        void ShowShop()
        {
            var s = S;
            Frame("SHOP" + (TicketOffice.Testing ? " (TEST)" : ""));
            float y = 0;
            // Christmas first: it is only on sale for the season.
            if (s.YuleSeason)
            {
                y = Heading(y, "CHRISTMAS: " + s.YuleDaysLeft + (s.YuleDaysLeft == 1 ? " day left" : " days left"));
                foreach (var prod in Railroad.Wares)
                {
                    if (!prod.Seasonal) continue;
                    var pr = prod; bool had = prod.OneOff ? s.Holds(prod.Id) : s.StockingBought;
                    y = Entry(y, prod.Id == Railroad.LiveryWare ? (Consist.Instance != null ? Consist.Instance.Icon("engine@candle") : Plates.Ic("tree")) : Plates.Art("gem"), Color.white, prod.Name, prod.Blurb, had ? null : TicketOffice.Fare(prod), Plates.Green,
                        had ? null : (Action)(() => TicketOffice.Book(pr, (ok, msg) => { Wire(msg); if (ok) { Calliope.Play("confirm"); _dirty = true; } if (_screen == Page.Shop) ShowShop(); })), had ? (prod.OneOff ? "OWNED" : "BOUGHT THIS CHRISTMAS") : null, had);
                }
            }
            y = Heading(y, "TIME WARPS: the depot's steel, right now");
            for (int i = 0; i < Railroad.Leaps.Length; i++)
            {
                var w = Railroad.Leaps[i]; int k = i; double steel = s.WarpSteel(w);
                y = Entry(y, Plates.Ic("clock"), Plates.Ink, w.Name, steel > 0 ? "+" + Readout.Count(steel) + " steel: " + w.Hours + " hours of patrols at once" : "Finish a run first: the patrols work the lines you have crossed",
                    w.Gems + " GEMS", Plates.Grape, steel > 0 && s.State.gems >= w.Gems ? (Action)(() => { if (S.BuyLeap(k)) { Calliope.Play("coin", 0.9f); Wire("+" + Readout.Count(steel) + " steel"); IroncladGame.Instance.Save(); } }) : null);
            }
            y = Heading(y, "BOUGHT ONCE");
            foreach (var prod in Railroad.Wares)
            {
                if (!prod.OneOff || prod.Seasonal) continue;
                var pr = prod; bool owned = s.Holds(prod.Id);
                y = Entry(y, Plates.Art("star"), Color.white, prod.Name, prod.Blurb, owned ? null : TicketOffice.Fare(prod), Plates.Green,
                    owned ? null : (Action)(() => ShowPurchase(pr, "shop")), owned ? "OWNED" : null, owned);
            }
            y = Heading(y, "GEMS");
            foreach (var prod in Railroad.Wares)
            {
                if (prod.OneOff || prod.Seasonal) continue;
                var pr = prod;
                y = Entry(y, Plates.Art("gem"), Color.white, prod.Name, prod.Blurb, TicketOffice.Fare(prod), Plates.Green,
                    () => TicketOffice.Book(pr, (ok, msg) => { Wire(msg); if (ok) Calliope.Play("confirm"); if (_screen == Page.Shop) ShowShop(); }));
            }
            y = Entry(y, Plates.Ic("cart"), Plates.Ink, "Restore purchases", OnAndroid ? "Bring back what this Google account has bought once." : "Bring back what this Apple Account has bought once.", "RESTORE", Plates.Blue, () => TicketOffice.Reissue(msg => { Wire(msg); if (_screen == Page.Shop) ShowShop(); }));
            var note = Plates.Lettering("Note", _list, "Ads are only ever shown when you ask for one. Everything in the game can be earned by playing.", 26, Plates.Dim, TextAnchor.MiddleCenter, false); note.rectTransform.Strip(true, y, 60);
            EndList(-y + 70);
        }

        /// <summary>What a thing sold once would give this player, before and after, with the price and a plain way out.</summary>
        void ShowPurchase(WareDef prod, string from)
        {
            var lines = S.PurchasePreview(prod.Id);
            if (lines == null) { TicketOffice.Book(prod, (ok, msg) => { Wire(msg); if (ok) Calliope.Play("confirm"); if (_screen == Page.Shop) ShowShop(); }); return; }
            PlayStats.Jot("Offer.viewed", ("Offer.product", prod.Id), ("Offer.from", from));
            var card = Placard(1000, 640, prod.Name.ToUpperInvariant());
            Plates.Lettering("B", card, prod.Blurb, 28, Plates.Dim, TextAnchor.UpperCenter, false).rectTransform.Strip(true, -100, 80, 60);
            float y = -190;
            foreach (var l in lines)
            {
                var row = Plates.Painted("L", card, "well", Color.white, 24); row.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(860, 78));
                var t = Plates.Lettering("T", row.transform, l, 28, Plates.Ink, TextAnchor.MiddleCenter, false); t.rectTransform.Spread(10); t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 28;
                y -= 88;
            }
            var buy = Plates.Button("Buy", card, TicketOffice.Fare(prod), Plates.Green, () => TicketOffice.Book(prod, (ok, msg) => { Wire(msg); if (ok) { Calliope.Play("confirm"); CloseCard(); } if (_screen == Page.Shop) ShowShop(); }), 42);
            ((RectTransform)buy.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 40), new Vector2(380, 110));
            var no = Plates.Button("No", card, "NOT NOW", Plates.Off, CloseCard, 38); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-205, 40), new Vector2(380, 110));
        }

        // ---- settings ----

        /// <summary>Android (Google Play): no Sign in with Apple, iCloud or Game Center rows, Google's word for the account,
        /// and the save backed up to Google Play Games instead.</summary>
        static bool OnAndroid { get { return Application.platform == RuntimePlatform.Android; } }

        /// <summary>Send feedback: an email to the studio with the train's particulars (version, phone, system) stamped
        /// under the player's message.</summary>
        const string DispatchDesk = "nickrushing@rushingtechnologies.com";

        void WireTheDispatcher()
        {
            PlayStats.Jot("Feedback.opened");
            string particulars = "\r\n\r\n\r\n---\r\nIronclad " + Application.version + "\r\nPhone: " + SystemInfo.deviceModel + "\r\nSystem: " + SystemInfo.operatingSystem;
            Application.OpenURL($"mailto:{DispatchDesk}?subject={Uri.EscapeDataString("Ironclad feedback")}&body={Uri.EscapeDataString(particulars)}");
        }

        const string PrivacyUrl = "https://mrnickrushing.github.io/ironclad/privacy.html", SupportUrl = "https://mrnickrushing.github.io/ironclad/support.html";

        void ShowSettings()
        {
            var s = S;
            Frame("SETTINGS");
            Action again = () => { if (_screen == Page.Settings) ShowSettings(); };
            float y = 0;
            y = Heading(y, "THE GAME");
            y = Entry(y, Plates.Ic("sound"), Plates.Ink, "Sound", Calliope.Muted ? "Off" : "On", Calliope.Muted ? "TURN ON" : "TURN OFF", Plates.Blue, () => { Calliope.Muted = !Calliope.Muted; PlayStats.Flipped("sound", !Calliope.Muted); again(); });
            y = Entry(y, Plates.Ic("sound"), Plates.Ink, "Music", Calliope.Music ? "On" : "Off", Calliope.Music ? "TURN OFF" : "TURN ON", Plates.Blue, () => { Calliope.Music = !Calliope.Music; PlayStats.Flipped("music", Calliope.Music); again(); });
            y = Entry(y, Plates.Ic("sparkle"), Plates.Ink, "Detail", SteamGovernor.LightDetail ? "Light: smoother on most phones" : "Full: every shadow and soft edge", SteamGovernor.LightDetail ? "FULL" : "LIGHT", Plates.Blue, () => { SteamGovernor.LightDetail = !SteamGovernor.LightDetail; PlayStats.Flipped("lightDetail", SteamGovernor.LightDetail); again(); });
            y = Entry(y, Plates.Ic("bolt"), Plates.Ink, "Battery saver", SteamGovernor.LowPower ? "On: 30 frames a second, a cooler phone" : "Off: 60 frames a second", SteamGovernor.LowPower ? "TURN OFF" : "TURN ON", Plates.Blue, () => { SteamGovernor.LowPower = !SteamGovernor.LowPower; PlayStats.Flipped("batterySaver", SteamGovernor.LowPower); again(); });
            y = Entry(y, Plates.Ic("vibrate"), Plates.Ink, "Vibration", Footplate.On ? "On: a tap you can feel" : "Off", Footplate.On ? "TURN OFF" : "TURN ON", Plates.Blue, () => { Footplate.On = !Footplate.On; PlayStats.Flipped("vibration", Footplate.On); again(); });
            y = Entry(y, Plates.Ic("bell"), Plates.Ink, "Reminders", LineNotices.On ? "On: when the depot is full, the train is waiting, or today's gift is ready" : "Off", LineNotices.On ? "TURN OFF" : "TURN ON", Plates.Blue, () => { LineNotices.On = !LineNotices.On; PlayStats.Flipped("reminders", LineNotices.On); again(); });
            y = Entry(y, Plates.Ic("chart"), Plates.Ink, "Anonymous play statistics", (PlayStats.Consent ? "On" : "Off") + ": your progress, device, system and language, under a random id. Never your name or account.", PlayStats.Consent ? "TURN OFF" : "TURN ON", Plates.Blue, () => { PlayStats.Consent = !PlayStats.Consent; PlayStats.Flipped("statistics", PlayStats.Consent); again(); });

            y = Heading(y, "YOUR ACCOUNT");
            // Both sign-ins on every phone, the phone's own first; one at a time. Each only ties purchases to the account.
            if (AppleKey.Linked)
                y = Entry(y, Plates.Ic("user"), Plates.Ink, "Signed in with Apple", "Your purchases are tied to your Apple account.", "SIGN OUT", Plates.Off, () => { AppleKey.Unlink(); PlayStats.Jot("Account.signedOut", ("Account.key", "apple")); Wire("Signed out"); again(); });
            else if (GoogleKey.Linked)
                y = Entry(y, Plates.Ic("user"), Plates.Ink, "Signed in with Google", "Your purchases are tied to your Google Account.", "SIGN OUT", Plates.Off, () => { GoogleKey.Unlink(); PlayStats.Jot("Account.signedOut", ("Account.key", "google")); Wire("Signed out"); again(); });
            else
            {
                Func<string, Action<bool, string>> after = key => (ok, msg) =>
                {
                    if (ok) PlayStats.Jot("Account.signedIn", ("Account.key", key));
                    if (ok || msg != null) Wire(ok ? "Signed in" : msg);
                    if (ok) IroncladGame.Instance.Save();
                    again();
                };
                for (int turn = 0; turn < 2; turn++)
                {
                    bool google = (turn == 0) == OnAndroid;
                    if (google && GoogleKey.Offered)
                        y = Entry(y, Plates.Ic("user"), Plates.Ink, "Sign in with Google", "Optional. Ties your purchases to your Google Account so they follow you to a new phone, iPhone or Android.", "SIGN IN", Plates.Ink, () => GoogleKey.Link(after("google")));
                    else if (!google && AppleKey.Offered)
                        y = Entry(y, Plates.Ic("user"), Plates.Ink, "Sign in with Apple", "Optional. Ties your purchases to your Apple account so they follow you to a new phone, iPhone or Android.", "SIGN IN", Plates.Ink, () => AppleKey.Link(after("apple")));
                }
            }
            y = Entry(y, Plates.Ic("user"), Plates.Ink, "Conductor: " + (string.IsNullOrEmpty(s.State.driverName) ? "(no name yet)" : s.State.driverName), "The name on your train.", "RENAME", Plates.Blue, AskName);
            if (OnAndroid)
            {
                if (PlayCloud.SignedIn)
                    y = Entry(y, Plates.Ic("globe"), Plates.Ink, "Google Play Games save", CloudLocker.Reachable ? "On: your progress is kept in your Google Play Games account" + (PlayCloud.PlayerName.Length > 0 ? " (" + PlayCloud.PlayerName + ")" : "") + " and follows you to a new phone." : "Reading your saved game...", null, Plates.Off, null, CloudLocker.Reachable ? "ON" : "...");
                else
                    y = Entry(y, Plates.Ic("globe"), Plates.Ink, "Google Play Games save", "Off: sign in to keep your progress safe and take it to a new phone.", "SIGN IN", Plates.Blue,
                        () => PlayCloud.SignIn(ok => { if (ok) PlayStats.Jot("Account.signedIn", ("Account.key", "playGames")); Wire(ok ? "Signed in" : "Couldn't sign in to Google Play Games"); again(); }));
                if (PlayCloud.SignedIn)
                {
                    y = Entry(y, Plates.Ic("trophy"), Plates.Ink, "Leaderboards", "Furthest mile, raiders turned back, best fireman, gulch miles and more, under your Google Play Games name.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowLadders : () => Wire(FrontierBoards.Barred));
                    y = Entry(y, Plates.Ic("clock"), Plates.Ink, "This week's furthest run", "The best single run anyone has made this week, on Google Play Games.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowWeekly : () => Wire(FrontierBoards.Barred));
                    y = Entry(y, Plates.Ic("medal"), Plates.Ink, "Google Play Games achievements", "Every award you earn here is kept on your Play Games profile.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowHonours : () => Wire(FrontierBoards.Barred));
                }
            }
            else   // iCloud and Game Center are Apple's
            {
                y = Entry(y, Plates.Ic("globe"), Plates.Ink, "iCloud save", CloudLocker.Reachable ? "On: your progress is kept in your own iCloud and follows you to a new phone." : "Off: sign in to iCloud in the Settings app to keep your progress safe.", null, Plates.Off, null, CloudLocker.Reachable ? "ON" : "OFF");
                y = Entry(y, Plates.Ic("trophy"), Plates.Ink, "Leaderboards", "Furthest mile, raiders turned back, best fireman, gulch miles and more, under your Game Center name.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowLadders : () => Wire(FrontierBoards.Barred));
                y = Entry(y, Plates.Ic("clock"), Plates.Ink, "This week's furthest run", "The best single run anyone has made since Monday. The board starts again every week.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowWeekly : () => Wire(FrontierBoards.Barred));
                y = Entry(y, Plates.Ic("medal"), Plates.Ink, "Game Center achievements", "Every award you earn here is kept on your Game Center profile.", "OPEN", Plates.Blue, FrontierBoards.Barred == null ? (Action)FrontierBoards.ShowHonours : () => Wire(FrontierBoards.Barred));
            }

            y = Heading(y, "MORE");
            y = Entry(y, Plates.Art("star"), Color.white, "Enjoying Ironclad?", "Rate it on " + TicketOffice.StoreName + ".", "RATE", Plates.Gold, () => { PlayStats.Jot("Rate.settingsTapped"); AskForStars(); });
            y = Entry(y, Plates.Ic("user"), Plates.Ink, "Tell a friend", "Send Ironclad to someone who'd like it. You can change the message first.", "SHARE", Plates.Blue,
                () => { if (!Handbill.Pass()) Wire("Sharing works on a phone"); else PlayStats.Jot("Share.opened"); });
            y = Entry(y, Plates.Ic("lock"), Plates.Ink, "Privacy policy", "What the game keeps and what it never does.", "READ", Plates.Blue, () => Application.OpenURL(PrivacyUrl));
            if (RewardedAds.ChoicesRowDue) y = Entry(y, Plates.Ic("lock"), Plates.Ink, "Ad privacy choices", "Review what you agreed to for ads.", "REVIEW", Plates.Blue, () => RewardedAds.RevisitChoices(ok => { if (!ok && Cab.Instance != null) Cab.Instance.Wire("Couldn't open that just now. Try again shortly."); }));
            y = Entry(y, Plates.Ic("bell"), Plates.Ink, "Help and support", "Questions, problems, a purchase that went wrong.", "OPEN", Plates.Blue, () => Application.OpenURL(SupportUrl));
            y = Entry(y, Plates.Ic("wrench"), Plates.Ink, "Send feedback", "A fault on the line or an idea for the train. Writes to " + DispatchDesk + ".", "WRITE", Plates.Blue, WireTheDispatcher);
            Destroy(_lastEntryButton.GetComponent<HoldRepeat>());   // one press, one email: holding must not open the mail app again and again
            y = Entry(y, Plates.Ic("medal"), Plates.Ink, "Credits", "The free models, fonts, icons and sounds this game is built with.", "SHOW", Plates.Blue, ShowCredits);
            if (CloudLocker.ErasePending)
                y = Entry(y, Plates.Ic("globe"), Plates.Ink, "Cloud copy still to erase", OnAndroid ? "Your old progress leaves your Google Play Games save as soon as Play Games is signed in. It won't be offered back." : "Your old progress leaves iCloud as soon as iCloud is reachable. It won't be offered back.", null, Plates.Off, null, "WAITING");
            y = Entry(y, Plates.Ic("trash"), Plates.Ink, "Delete account and start over", OnAndroid ? "Erases your progress on this device and in your Google Play Games save, and starts the line again." : "Erases your progress here and in your iCloud, and signs you out. Game Center scores stay on Game Center.", "DELETE", Plates.Coral, AskDelete);
            var v = Plates.Lettering("V", _list, "Ironclad  " + Application.version + "  ·  Rushing Technologies", 24, Plates.Dim, TextAnchor.MiddleCenter, false); v.rectTransform.Strip(true, y, 50);
            EndList(-y + 60);
        }

        void AskDelete()
        {
            Confirm("DELETE EVERYTHING?", OnAndroid
                ? "Your steel, wagons, workshop, seals and gems are erased from this device and from your Google Play Games save" + (GoogleKey.Linked ? ", and you are signed out of Sign in with Google" : AppleKey.Linked ? ", and you are signed out of Sign in with Apple" : "") + ". This can't be undone.\n\nThings bought once (not gems) can be restored with the same account."
                : "Your steel, wagons, workshop, seals and gems are erased here and from your iCloud, and you are signed out. This can't be undone.\n\nThings bought once (not gems) can be restored. Game Center keeps your scores.",
                "DELETE", Plates.Coral, () =>
                {
                    // Signed in with Apple: the server ends that with Apple too. If it couldn't (offline, or the
                    // server has no key), the player is told where to remove the game themselves.
                    bool hadApple = AppleKey.Linked && !Application.isEditor, byBrowser = AppleKey.ByBrowser;
                    AppleKey.Release(gone =>
                    {
                        if (hadApple && !gone && Cab.Instance != null)
                            Cab.Instance.Wire(byBrowser
                                ? "To also remove Ironclad from Sign in with Apple: account.apple.com > Sign-In and Security > Sign in with Apple."
                                : "To also remove Ironclad from Sign in with Apple: iPhone Settings > your name > Sign-In & Security.");
                    });
                    GoogleKey.Unlink();
                    PlayStats.Forget(); FrontierBoards.Forget();
                    _screen = Page.None;
                    IroncladGame.Instance.StartOver();
                    PlayStats.Jot("Account.deleted");     // under the new id, with the fresh game's state: nothing ties it back
                    if (CloudLocker.ErasePending && Cab.Instance != null)
                        Cab.Instance.Wire(OnAndroid ? "Erased on this device. Your Google Play Games save goes as soon as Play Games is signed in." : "Erased on this device. Your iCloud copy goes as soon as iCloud is back.");
                });
        }

        void AskName()
        {
            var card = Placard(880, 440, "CONDUCTOR");
            var back = Plates.Painted("Field", card, "card", Color.white, 26); back.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(700, 100));
            var text = Plates.Lettering("T", back.transform, "", 44, Plates.Ink); text.rectTransform.Spread(12); text.supportRichText = false;
            var input = back.gameObject.AddComponent<InputField>(); back.raycastTarget = true;
            input.textComponent = text; input.characterLimit = 16; input.text = S.State.driverName ?? "";
            var ok = Plates.Button("Ok", card, "SAVE", Plates.Green, () => { S.Rename(input.text); IroncladGame.Instance.Save(); CloseCard(); if (_screen == Page.Settings) ShowSettings(); }, 40);
            ((RectTransform)ok.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 44), new Vector2(380, 110));
            var no = Plates.Button("No", card, "CANCEL", Plates.Off, CloseCard, 40); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-205, 44), new Vector2(380, 110));
            input.Select(); input.ActivateInputField();
        }

        const string CreditsText =
            "Ironclad is made by Rushing Technologies.\n\n" +
            "<b>Models</b>\nLocomotives, wagons, rails and the big guns: Kenney (kenney.nl), CC0. The country, the lineside, a cannon, a cart and a horse: Quaternius, CC0.\n" +
            "The raiders and riflemen: Cowboy by mastjie, CC0. Water tower: Kay Lousberg, CC0.\n" +
            "Galloping horse: jeremy, CC BY 3.0. Gatling gun: Zsky, CC BY 3.0. Carriage: Jie gu, CC BY 3.0. Dynamite: Neko, CC BY 3.0.\n" +
            "Minecart: Hunter Paramore, CC BY 3.0. Wild West Cart: Anonymous, CC BY 3.0. Saloon, wagon and windmill: Poly by Google, CC BY 3.0. (poly.pizza)\n\n" +
            "<b>Fonts</b>\nPatua One and Bree Serif by TypeTogether, SIL Open Font License.\n\n" +
            "<b>Sound</b>\nThe interface sounds, the sounds of the fight and the music are all made for this game.\n\n" +
            "<b>Icons</b>\nPhosphor Icons by Helena Zhang and Tobias Fried (phosphoricons.com), MIT licence.\n\n" +
            "<b>Sky</b>\nMpumalanga Veld Puresky, Poly Haven, CC0.\n\nThank you for playing.";

        void ShowCredits()
        {
            var card = Placard(1500, 880, "CREDITS");
            var b = Plates.Lettering("B", card, CreditsText, 26, Plates.Ink, TextAnchor.UpperLeft, false); b.rectTransform.Spread(); b.rectTransform.offsetMin = new Vector2(56, 150); b.rectTransform.offsetMax = new Vector2(-56, -90);
            // It all stays above CLOSE on any screen: the type shrinks to fit (best fit needs a label that may not overflow).
            b.verticalOverflow = VerticalWrapMode.Truncate;
            b.resizeTextForBestFit = true; b.resizeTextMinSize = 16; b.resizeTextMaxSize = 26;
            var ok = Plates.Button("Ok", card, "CLOSE", Plates.Blue, CloseCard, 40); ((RectTransform)ok.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(360, 104));
        }
    }

    /// <summary>Turns slowly (the rays behind a prize).</summary>
    public sealed class Spinner : MonoBehaviour
    {
        void Update() { transform.Rotate(0, 0, 22 * Time.unscaledDeltaTime); }
    }
}
