using System;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// Christmas on the line (<see cref="Railroad.YuleSeason"/>): the card shown on every launch through the season (days
    /// left, the twelve presents, what else is on, the two things for sale), the depot's CHRISTMAS tile, the present card
    /// and the word when a present is delivered.
    /// </summary>
    public sealed partial class Cab
    {
        static bool _yuleSeen;            // the card has been shown this launch
        RectTransform _yuleDot;
        static readonly Color Holly = new Color(0.16f, 0.5f, 0.27f);

        void YuleTile()
        {
            var s = S;
            var b = Plates.Button("Yule", _face, null, Holly, () => ShowYule("tile"), 26); var rt = (RectTransform)b.transform;
            rt.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 150), new Vector2(330, 96));
            var ic = Plates.Swatch("I", rt, Color.white); ic.sprite = Plates.Ic("tree"); ic.preserveAspect = true; ic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 4), new Vector2(50, 50));
            int left = s.YuleDaysLeft, waiting = s.PresentsWaiting;
            string sub = waiting > 0 ? (waiting == 1 ? "a present to open!" : waiting + " presents to open!") : left > 0 ? left + (left == 1 ? " day left" : " days left") : "open your presents";
            var l = Plates.Lettering("L", rt, "CHRISTMAS\n<size=20>" + sub + "</size>", 26, Color.white); l.rectTransform.Spread(); l.rectTransform.offsetMin = new Vector2(74, 10); l.rectTransform.offsetMax = new Vector2(-10, -4); l.Inked(2f); l.lineSpacing = 0.85f;
            var dot = Plates.Swatch("Dot", rt, Plates.Coral); dot.sprite = Plates.Dot; _yuleDot = dot.rectTransform; _yuleDot.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8, -6), new Vector2(34, 34));
            _yuleDot.gameObject.SetActive(waiting > 0);
        }

        void OnPresentDelivered(int n)
        {
            Wire("Present " + n + " of " + Railroad.Presents.Length + " delivered! Open it at the depot");
            Calliope.Play("star", 0.8f); Footplate.Cheer();
            PlayStats.Jot("Yule.delivered", ("Yule.present", n.ToString()));
        }

        /// <summary>The Christmas card: days left, the twelve presents, the pass and the trial, and the two things for sale.</summary>
        void ShowYule(string from)
        {
            var s = S;
            PlayStats.Jot("Yule.viewed", ("Yule.from", from), ("Yule.delivered", s.PresentsDelivered.ToString()));
            var card = Placard(1500, 860, "CHRISTMAS ON THE LINE");
            int left = s.YuleDaysLeft;
            string when = left > 0 ? left + (left == 1 ? " day left" : " days left") + "  ·  1 to 26 December" : "Christmas is over on the line: open your presents by the 31st";
            Plates.Lettering("W", card, when, 30, Plates.Dim).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(1300, 40));

            // The twelve presents.
            Plates.Lettering("H", card, "THE TWELVE DAYS OF THE LINE", 30, Holly).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(1300, 40));
            int delivered = s.PresentsDelivered, opened = s.PresentsOpened, n = Railroad.Presents.Length;
            for (int i = 0; i < n; i++)
            {
                bool done = i < opened, waiting = i >= opened && i < delivered, last = i == n - 1;
                var slot = Plates.Painted("P" + i, card, waiting ? "card" : "well", waiting ? new Color(1f, 0.86f, 0.5f) : Color.white, 20);
                slot.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - (n - 1) * 0.5f) * 108, -186), new Vector2(98, 98));
                var g = Plates.Swatch("G", slot.transform, done ? new Color(0.35f, 0.6f, 0.38f, 0.55f) : waiting ? Plates.Red : new Color(0.18f, 0.105f, 0.07f, 0.4f));
                g.sprite = Plates.Ic(last ? "tree" : "gift"); g.preserveAspect = true; g.rectTransform.Spread(20); g.rectTransform.offsetMin = new Vector2(22, 30); g.rectTransform.offsetMax = new Vector2(-22, -12);
                var num = Plates.Lettering("N", slot.transform, (i + 1).ToString(), 20, done ? new Color(0.22f, 0.5f, 0.28f) : Plates.Dim);
                num.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(90, 22));
                if (waiting) slot.gameObject.AddComponent<Throb>();
            }
            string today = s.PresentAboard ? "Today's present is on the engine: get it to mile " + Railroad.PresentMile + "."
                : delivered >= n ? "All twelve presents delivered. Merry Christmas!"
                : s.YuleActive ? "Today's present is delivered. Another rides with tomorrow's first run." : "";
            var help = Plates.Lettering("Help", card, "The first run each day carries a present on the engine to mile " + Railroad.PresentMile + ". Twelve this Christmas; the twelfth is the Holly & Ivy livery.\n<b>" + today + "</b>", 24, Plates.Ink, TextAnchor.MiddleCenter, false);
            help.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -300), new Vector2(1340, 80)); help.resizeTextForBestFit = true; help.resizeTextMinSize = 16; help.resizeTextMaxSize = 24;
            int waitingNow = s.PresentsWaiting;
            if (waitingNow > 0)
            {
                var open = Plates.Button("Open", card, waitingNow == 1 ? "OPEN YOUR PRESENT" : "OPEN A PRESENT (" + waitingNow + ")", Plates.Red, () =>
                {
                    int k = S.PresentsOpened + 1; var p = S.OpenPresent();
                    if (p == null) return;
                    IroncladGame.Instance.Save(true);
                    PlayStats.Jot("Yule.opened", ("Yule.present", k.ToString()));
                    ShowPresent(p, k);
                }, 32);
                ((RectTransform)open.transform).Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -380), new Vector2(560, 86));
            }

            // What else is on this Christmas.
            var t = s.TrialNow; bool yuleTrial = Array.IndexOf(Railroad.YuleTrials, t) >= 0;
            string also = "<b>ALSO THIS CHRISTMAS</b>\n• Snow on every line, and the <b>Snowbound Pass</b> at junctions: double steel, and the drifts slow the raiders."
                + (yuleTrial ? "\n• This week's trial runs on Christmas rules: <b>" + t.Name + "</b>." : "")
                + "\n• Christmas music, and lights on every wagon after dark.";
            var al = Plates.Lettering("Also", card, also, 24, Plates.Ink, TextAnchor.UpperLeft, false);
            al.rectTransform.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, waitingNow > 0 ? -486 : -400), new Vector2(640, waitingNow > 0 ? 200 : 260)); al.resizeTextForBestFit = true; al.resizeTextMinSize = 16; al.resizeTextMaxSize = 24;
            var go = Plates.Button("Go", card, "TO THE LINE", Plates.Green, CloseCard, 34);
            ((RectTransform)go.transform).Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 40), new Vector2(420, 100));

            // The two things for sale, side by side.
            YuleOffer(card, new Vector2(-370, 36), Railroad.WareOf(Railroad.LiveryWare), Consist.Instance != null ? Consist.Instance.Icon("engine@candle") : null, "The whole train in red and gold, lanterns lit on every wagon. With 150 gems.");
            YuleOffer(card, new Vector2(-30, 36), Railroad.WareOf(Railroad.StockingWare), Plates.Art("gem"), "120 gems and " + Readout.Count(Math.Max(3000, Math.Floor(s.DepotRate * 6))) + " steel. Once each Christmas.");
        }

        /// <summary>One of the Christmas things for sale: its picture, name, what it gives and its price (or that it is had).</summary>
        void YuleOffer(RectTransform card, Vector2 at, WareDef w, Sprite pic, string blurb)
        {
            var s = S;
            var tile = Plates.Painted("Offer", card, "card", Color.white, 24); tile.raycastTarget = true;
            tile.rectTransform.Pin(new Vector2(1, 0), new Vector2(1, 0), at, new Vector2(320, 380));
            var t = tile.rectTransform;
            if (pic != null)
            {
                var img = Plates.Swatch("Pic", t, Color.white); img.sprite = pic; img.preserveAspect = true;
                img.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(170, 130));
            }
            var nm = Plates.Lettering("N", t, w.Name.ToUpperInvariant(), 26, Plates.Ink); nm.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -148), new Vector2(296, 36));
            nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 26;
            var bl = Plates.Lettering("B", t, blurb, 20, Plates.Dim, TextAnchor.UpperCenter, false); bl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -188), new Vector2(290, 80));
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 14; bl.resizeTextMaxSize = 20;
            bool had = w.OneOff ? s.Holds(w.Id) : s.StockingBought;
            bool selling = !had && s.OnSale(w);
            var buy = Plates.Button("Buy", t, had ? (w.OneOff ? "OWNED" : "BOUGHT") : selling ? TicketOffice.Fare(w) : "DECEMBER", had ? Plates.Off : Plates.Green, selling ? (Action)(() =>
            {
                PlayStats.Jot("Offer.viewed", ("Offer.product", w.Id), ("Offer.from", "christmas"));
                TicketOffice.Book(w, (ok, msg) => { Wire(msg); if (ok) { Calliope.Play("confirm"); Footplate.Cheer(); _dirty = true; ShowYule("bought"); } });
            }) : null, 32);
            ((RectTransform)buy.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(270, 84));
        }

        /// <summary>A present opened: what was inside. The twelfth is a livery, with a button to put it on.</summary>
        void ShowPresent(PresentDef p, int n)
        {
            var s = S;
            var card = Placard(900, 600, "PRESENT " + n + " OF " + Railroad.Presents.Length);
            Calliope.Play("star", 0.9f); Footplate.Cheer();
            var engine = p.Skin != null && Consist.Instance != null ? Consist.Instance.Icon("engine@" + p.Skin) : null;      // the livery: its engine
            var g = Plates.Swatch("Gift", card, engine != null ? Color.white : Plates.Red); g.sprite = engine ?? Plates.Ic("gift"); g.preserveAspect = true;
            g.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, engine != null ? -80 : -96), engine != null ? new Vector2(260, 190) : new Vector2(150, 150));
            g.gameObject.AddComponent<SpringIn>();
            var words = Plates.Lettering("W", card, "Inside: <b>" + s.PresentWords(p) + "</b>", 34, Plates.Ink, TextAnchor.MiddleCenter, false);
            words.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -280), new Vector2(800, 110)); words.resizeTextForBestFit = true; words.resizeTextMinSize = 20; words.resizeTextMaxSize = 34;
            string more = s.PresentsWaiting > 0 ? "Another present is waiting." : n < Railroad.Presents.Length ? "The next one rides with " + (s.PresentAboard ? "your next run" : "tomorrow's first run") + "." : "That's all twelve. Merry Christmas from the line!";
            Plates.Lettering("M", card, more, 26, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -364), new Vector2(800, 40));
            if (p.Skin != null && s.State.skin != p.Skin)
            {
                string id = p.Skin;
                var on = Plates.Button("On", card, "PUT IT ON", Plates.Blue, () => { if (S.UseSkin(id)) { Calliope.Play("build", 0.6f); IroncladGame.Instance.Save(); _dirty = true; } ShowYule("present"); }, 36);
                ((RectTransform)on.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 40), new Vector2(380, 110));
            }
            var ok = Plates.Button("Ok", card, "LOVELY", Plates.Green, () => ShowYule("present"), 38);
            ((RectTransform)ok.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(p.Skin != null && s.State.skin != p.Skin ? -205 : 0, 40), new Vector2(380, 110));
            _dirty = true;
        }
    }
}
