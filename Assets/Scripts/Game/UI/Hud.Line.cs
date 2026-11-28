using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// The line and the firebox in the run: the switch at a junction (one row per branch, the thrown one in gold), the
    /// leg's route strip under the mile (junctions, the branches taken, the station), and the firebox mini-game (the
    /// pressure gauge, the sweeping needle and its gold mark, the streak, the STOKE button).
    /// </summary>
    public sealed partial class Hud
    {
        static readonly Color Coal = new Color(0.12f, 0.08f, 0.06f, 0.88f), Ember = new Color(1f, 0.45f, 0.12f), Steam = new Color(0.86f, 0.93f, 1f);

        // ---- the junction ----

        Text _junctionTime; Image _junctionFill; string _junctionShown; RectTransform _firstLever;

        void BuildJunction()
        {
            var s = S; var j = s.Junction;
            if (j == null) return;
            const float W = 560, RowH = 74;
            float h = 84 + j.Count * (RowH + 6) + 74;
            var box = Ui.ArtImg("Junction", _face, "panel", Color.white, 40); box.raycastTarget = true;
            box.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 222), new Vector2(W, h));      // lower right, over the whistle, clear of the train
            string key = s.Run.mile + "|" + string.Join(",", j);
            if (_junctionShown != key) { _junctionShown = key; box.gameObject.AddComponent<PopIn>(); Sfx.Play("open", 0.6f); Haptics.Light(); }
            var b = box.rectTransform;
            bool arena = j.Count > 1 && Content.Branch(j[1]) != null && Content.Branch(j[1]).Arena;      // where the boss is fought
            var rib = Ui.Ribbon("R", b, arena ? Ui.Coral : Ui.Blue); rib.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-30, -4), new Vector2(420, 80));
            var t = Ui.Label("T", rib.transform, arena ? "CHOOSE THE GROUND" : "JUNCTION AHEAD", 32, Color.white); t.rectTransform.Fill(); t.rectTransform.offsetMin = new Vector2(30, 16); t.rectTransform.offsetMax = new Vector2(-30, 0); t.Stroke(2f);
            var timer = Ui.Img("Timer", b, new Color(0, 0, 0, 0.12f), true); timer.sprite = Ui.Round; timer.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-40, -26), new Vector2(64, 64));
            _junctionFill = Ui.Img("Fill", timer.transform, Ui.Gold); _junctionFill.sprite = Ui.Round; _junctionFill.rectTransform.Fill(4);
            _junctionFill.type = Image.Type.Filled; _junctionFill.fillMethod = Image.FillMethod.Radial360;
            _junctionTime = Ui.Label("N", timer.transform, "", 28, Color.white); _junctionTime.rectTransform.Fill(); _junctionTime.Stroke(2f);

            int thrown = s.Run.switchTo;
            for (int i = 0; i < j.Count; i++)
            {
                var d = Content.Branch(j[i]); int at = i; bool on = i == thrown;
                var row = Ui.ArtImg("Branch", b, "card", on ? new Color(1f, 0.86f, 0.5f) : Color.white, 24); row.raycastTarget = true;
                row.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -74 - i * (RowH + 6)), new Vector2(W - 40, RowH));
                var btn = row.gameObject.AddComponent<Button>(); btn.targetGraphic = row;
                btn.onClick.AddListener(() =>
                {
                    if (S.Run == null || S.Run.switchTo == at) return;
                    if (S.Throw(at)) { Sfx.Play("clang", 0.5f, 1.2f); Sfx.Play("click", 0.6f, 0.8f); Haptics.Medium(); Telemetry.Log("Junction.thrown", ("Branch.id", d.Id)); }
                });
                var disc = Ui.Img("Disc", row.transform, on ? Ui.Coral : Color.Lerp(Ui.Blue, Ui.Ink, 0.2f), true); disc.sprite = Ui.Round;
                disc.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(48, 48));
                var g = Ui.Img("Glyph", disc.transform, Color.white); g.sprite = Ui.Ic(d.Icon ?? "compass"); g.preserveAspect = true; g.rectTransform.Fill(11);
                // Name and tag kept inside the card's border: two lines centred on the row, clear of the lever.
                var nm = Ui.Label("N", row.transform, d.Name, 26, Ui.Ink, TextAnchor.LowerLeft); nm.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(70, 1), new Vector2(W - 250, 30));
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 26;
                var tg = Ui.Label("G", row.transform, d.Tag, 18, on ? Ui.Ink : Ui.Dim, TextAnchor.UpperLeft, false); tg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(70, -1), new Vector2(W - 250, 24));
                tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 12; tg.resizeTextMaxSize = 18;
                // The lever: thrown to this branch, or not.
                var lever = Ui.ArtImg("Lever", row.transform, "tag", on ? Ui.Coral : new Color(0, 0, 0, 0.12f), 16);
                lever.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(128, 46));
                var ll = Ui.Label("L", lever.transform, on ? "THROWN" : "THROW", 22, on ? Color.white : Ui.Dim); ll.rectTransform.Fill(4); if (on) ll.Stroke(1.5f);
                if (i == 1) _firstLever = lever.rectTransform;      // where the first-run hand points
            }
            var sel = Content.Branch(s.SwitchedTo);
            string text = arena && sel.Id == Content.MainLine ? "Open ground: the boss comes as it is, with its escort and riders." : sel.Body;
            var body = Ui.Label("B", b, text, 22, Ui.Ink, TextAnchor.MiddleCenter, false); body.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(W - 50, 62));
            body.resizeTextForBestFit = true; body.resizeTextMinSize = 13; body.resizeTextMaxSize = 22; body.lineSpacing = 0.9f;
        }

        void UpdateJunction()
        {
            var s = S;
            if (_junctionTime == null || s.Junction == null) return;
            _junctionTime.text = Mathf.CeilToInt((float)s.JunctionIn) + "";
            _junctionFill.fillAmount = Mathf.Clamp01((float)(s.JunctionIn / Math.Max(1, s.MileLength)));
        }

        void OnBranchTaken(BranchDef b)
        {
            Toast(b.Name + ": " + b.Tag.ToLowerInvariant());
            Sfx.Play("chime", 0.6f);
            Telemetry.Log("Branch.taken", ("Branch.id", b.Id), ("Run.mile", S.Run != null ? S.Run.mile.ToString() : "0"));
        }

        // ---- the leg's route strip ----

        RectTransform _strip; int _stripMile = -1; string _stripLeg;
        RectTransform _stripFill; float _stripAt, _stripEnd;      // the gold run along the rail, from mile 1 to where the train is

        const float StripStep = 66;      // between two miles on the strip

        void BuildStrip()
        {
            _strip = Ui.Rect("Route", _face);
            _strip.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -178), new Vector2(StripStep * (Content.StationEvery - 1) + 80, 58));
            _stripMile = -1; _stripLeg = null;
            UpdateStrip();
        }

        static float StripX(int m) { return (m - 1 - (Content.StationEvery - 1) / 2f) * StripStep; }

        /// <summary>
        /// The leg from the last station to the next, drawn as a stretch of line: a rail with a gold run along it up to
        /// the train, a dot a mile, a fork drawn at each junction, a disc with the branch's sign on the miles it covers
        /// (blue ahead, gold behind, red where the train is), and the station at the end: the boss's crown on red, with
        /// the ground it is fought on in a badge.
        /// </summary>
        void UpdateStrip()
        {
            var s = S; var r = s.Run;
            if (_strip == null || r == null) return;
            bool show = _shown == Face.Run && !r.trial;
            if (_strip.gameObject.activeSelf != show) _strip.gameObject.SetActive(show);
            if (_legend != null && ((_legendLife -= Time.unscaledDeltaTime) <= 0 || !show)) { Destroy(_legend.gameObject); _legend = null; }
            if (!show) return;
            int first = (r.mile - 1) / Content.StationEvery * Content.StationEvery + 1;
            int here = r.mile - first + 1;
            // The gold run creeps along the rail as the mile is rolled.
            if (_stripFill != null)
            {
                float k = Mathf.Clamp01((float)(r.mileTime / Math.Max(1, s.MileLength)));
                float x = Mathf.Min(_stripEnd, _stripAt + k * StripStep);
                _stripFill.sizeDelta = new Vector2(Mathf.Max(0, x - StripX(1)), 6);
            }
            string leg = string.Join(",", r.leg) + "|" + s.SwitchedTo;
            if (r.mile == _stripMile && leg == _stripLeg) return;
            _stripMile = r.mile; _stripLeg = leg;
            Ui.Clear(_strip);
            var cream = new Color(1f, 0.95f, 0.84f); var dark = new Color(0.12f, 0.07f, 0.05f);

            // Which branch each mile of the leg is on: the forks' choices fill the miles after them.
            var on = new string[Content.StationEvery + 1];
            int taken = 0;
            foreach (int jm in Content.LegForks)
            {
                string id = taken < r.leg.Count ? r.leg[taken] : null;
                if (id == null && first + jm - 1 == r.mile) id = "?" + s.SwitchedTo;      // still to be decided: where the switch is thrown
                taken++;
                if (id == null) continue;
                var d = Content.Branch(id.TrimStart('?'));
                for (int k = 1; d != null && k <= d.Miles && jm + k <= Content.StationEvery; k++) on[jm + k] = id;
            }

            // The plate under it all, and the rail.
            var plate = Ui.Img("Plate", _strip, new Color(0.08f, 0.05f, 0.03f, 0.42f), true); plate.rectTransform.Fill();
            plate.raycastTarget = true; plate.gameObject.AddComponent<Button>().onClick.AddListener(ToggleLegend);      // tap: the key to the signs
            float railW = StripX(Content.StationEvery) - StripX(1);
            var rail = Ui.Img("Rail", _strip, new Color(cream.r, cream.g, cream.b, 0.35f), true);
            rail.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(StripX(1), 0), new Vector2(railW, 6));
            for (int m = 1; m < Content.StationEvery; m++)
                for (int t = 1; t <= 2; t++)
                {
                    var tie = Ui.Img("Tie", _strip, new Color(cream.r, cream.g, cream.b, 0.3f));      // sleepers between the miles
                    tie.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(StripX(m) + StripStep * t / 3f, 0), new Vector2(3, 14));
                }
            var fill = Ui.Img("Run", _strip, Ui.Gold, true);
            _stripFill = fill.rectTransform;
            _stripFill.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(StripX(1), 0), new Vector2(StripX(here) - StripX(1), 6));
            _stripAt = StripX(here); _stripEnd = StripX(Content.StationEvery);

            for (int m = 1; m <= Content.StationEvery; m++)
            {
                int mile = first + m - 1;
                bool past = mile < r.mile, now = mile == r.mile, station = m == Content.StationEvery;
                bool fork = Array.IndexOf(Content.LegForks, m) >= 0;
                string id = on[m];
                bool branch = id != null && id.TrimStart('?') != Content.MainLine;
                float x = StripX(m);
                if (station)
                {
                    // The station: the boss's crown on red, the ground in a badge.
                    if (now) Ring(x, 60, Ui.Gold);
                    Disc(x, 50, cream);
                    Disc(x, 44, now || past ? Ui.Coral : new Color(0.55f, 0.16f, 0.1f));
                    Glyph(x, 0, 28, "crown", now ? Color.white : new Color(1f, 0.8f, 0.35f));
                    if (branch)
                    {
                        var g = Content.Branch(id.TrimStart('?'));
                        Disc(x + 19, 30, dark, 15); Disc(x + 19, 26, id[0] == '?' ? new Color(1, 1, 1, 0.6f) : cream, 15);
                        Glyph(x + 19, 15, 16, g.Icon, Ui.Ink);
                    }
                    continue;
                }
                if (branch)
                {
                    // A mile on a branch: its sign in a disc.
                    var d = Content.Branch(id.TrimStart('?'));
                    bool plan = id[0] == '?';
                    if (now) Ring(x, 46, Ui.Gold);
                    Disc(x, 38, cream);
                    Disc(x, 33, now ? Ui.Coral : past ? Ui.Gold : plan ? new Color(Ui.Blue.r, Ui.Blue.g, Ui.Blue.b, 0.6f) : Ui.Blue);
                    Glyph(x, 0, 20, d.Icon, plan ? new Color(1, 1, 1, 0.75f) : Color.white);
                    continue;
                }
                if (fork)
                {
                    // A junction: the track drawn forking.
                    if (now) Ring(x, 42, Ui.Gold);
                    Fork(x, 0, 34, now ? Ui.Coral : past ? new Color(0.62f, 0.44f, 0.12f) : dark, now || past ? Color.white : cream);
                    continue;
                }
                // An ordinary mile: a dot.
                if (now) { Ring(x, 30, Ui.Gold); Disc(x, 22, cream); Disc(x, 16, Ui.Coral); }
                else { Disc(x, 16, past ? cream : dark); Disc(x, 11, past ? Ui.Gold : new Color(cream.r, cream.g, cream.b, 0.55f)); }
            }
        }

        Image Disc(float x, float size, Color c, float y = 0, Transform parent = null)
        {
            var d = Ui.Img("Dot", parent ?? _strip, c, true);
            d.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
            return d;
        }

        /// <summary>A soft gold ring that pulses round where the train is.</summary>
        void Ring(float x, float size, Color c) { Disc(x, size, new Color(c.r, c.g, c.b, 0.7f)).gameObject.AddComponent<Throb>(); }

        void Glyph(float x, float y, float size, string icon, Color c, Transform parent = null)
        {
            var g = Ui.Img("Ic", parent ?? _strip, c); g.sprite = Ui.Ic(icon); g.preserveAspect = true;
            g.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
        }

        void Bar(float x, float y, float w, float h, float angle, Color c, Transform parent = null)
        {
            var b = Ui.Img("Bar", parent ?? _strip, c, true);
            b.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
            b.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }

        /// <summary>A junction's sign: the track drawn forking, at (x, y) in a disc of the given size.</summary>
        void Fork(float x, float y, float size, Color disc, Color line, Transform parent = null)
        {
            Disc(x, size, new Color(1f, 0.95f, 0.84f), y, parent);
            Disc(x, size * 0.85f, disc, y, parent);
            float k = size / 34f;
            Bar(x, y - 5 * k, 3.5f * k, 11 * k, 0, line, parent);
            Bar(x - 3.4f * k, y + 4 * k, 3.5f * k, 11 * k, 34, line, parent);
            Bar(x + 3.4f * k, y + 4 * k, 3.5f * k, 11 * k, -34, line, parent);
        }

        // ---- the key to the route: tap the strip ----

        RectTransform _legend; float _legendLife;
        const string LegendSeen = "re_route_key";

        /// <summary>Tapping the route opens a key to the signs on this leg: the junction, each branch taken or thrown
        /// to (its name and what it does), the boss's ground, the station. It closes by itself after a few seconds.</summary>
        void ToggleLegend()
        {
            if (_legend != null) { Destroy(_legend.gameObject); _legend = null; return; }
            var s = S; var r = s.Run;
            if (r == null) return;
            if (PlayerPrefs.GetInt(LegendSeen, 0) == 0) { PlayerPrefs.SetInt(LegendSeen, 1); PlayerPrefs.Save(); }
            Sfx.Play("open", 0.5f); Haptics.Light();
            var ids = new List<string>();
            foreach (var id in r.leg) if (id != Content.MainLine && !ids.Contains(id)) ids.Add(id);
            if (s.Junction != null && s.SwitchedTo != Content.MainLine && !ids.Contains(s.SwitchedTo)) ids.Add(s.SwitchedTo);
            int rows = ids.Count + 3;
            const float W = 620, RowH = 56;
            var box = Ui.ArtImg("RouteKey", _face, "panel", Color.white, 40); box.raycastTarget = true;
            _legend = box.rectTransform;
            _legend.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -244), new Vector2(W, 54 + rows * RowH));
            box.gameObject.AddComponent<Button>().onClick.AddListener(ToggleLegend);
            box.gameObject.AddComponent<PopIn>();
            _legendLife = 7;
            var dark = new Color(0.12f, 0.07f, 0.05f); var cream = new Color(1f, 0.95f, 0.84f);
            int row = 0;
            Transform Row(string name, string tag)
            {
                var rt = Ui.Rect("Row", _legend);
                rt.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22 - row * RowH), new Vector2(W - 48, RowH));
                var nm = Ui.Label("N", rt, name, 24, Ui.Ink, TextAnchor.LowerLeft); nm.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(62, 0), new Vector2(W - 120, 28));
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 14; nm.resizeTextMaxSize = 24;
                var tg = Ui.Label("G", rt, tag, 18, Ui.Dim, TextAnchor.UpperLeft, false); tg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(62, -1), new Vector2(W - 120, 22));
                tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 11; tg.resizeTextMaxSize = 18;
                row++;
                return rt;
            }
            float cx = -(W - 40) / 2 + 26;
            var t = Row("YOUR TRAIN", "The pulsing ring is the mile being rolled");
            Disc(cx, 30, new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.7f), 0, t); Disc(cx, 22, cream, 0, t); Disc(cx, 16, Ui.Coral, 0, t);
            t = Row("JUNCTION", "Tap THROW on a branch before the train gets there");
            Fork(cx, 0, 36, dark, cream, t);
            foreach (var id in ids)
            {
                var d = Content.Branch(id);
                if (d == null) continue;
                t = Row(d.Name, d.Tag);
                Disc(cx, 40, cream, 0, t); Disc(cx, 35, d.Arena ? new Color(0.55f, 0.16f, 0.1f) : Ui.Blue, 0, t); Glyph(cx, 0, 21, d.Icon, Color.white, t);
            }
            t = Row("STATION", "The boss rides here; the badge is its ground");
            Disc(cx, 44, cream, 0, t); Disc(cx, 38, new Color(0.55f, 0.16f, 0.1f), 0, t); Glyph(cx, 0, 24, "crown", new Color(1f, 0.8f, 0.35f), t);
        }

        // ---- the firebox mini-game ----

        Image _tubeFill, _needle, _good, _perfect, _fireGlow, _steamRim; Image[] _pips; Text _fireLabel, _fireCall, _psi; RectTransform _needleTrack, _stokeBtn;
        float _callLife, _shake, _valveTick; Text _stokeText;

        void BuildFirebox()
        {
            var s = S;
            if (s.Run == null) return;
            var box = Ui.ArtImg("Firebox", _face, "panel", Color.white, 40); box.raycastTarget = true;
            box.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 300), new Vector2(310, 340));
            var b = box.rectTransform;
            _steamRim = Ui.ArtImg("Rim", b, "panel", new Color(1f, 0.8f, 0.3f, 0.9f), 40); _steamRim.rectTransform.Fill(-10); _steamRim.transform.SetAsFirstSibling();
            _steamRim.gameObject.AddComponent<Throb>(); _steamRim.gameObject.SetActive(false);
            var rib = Ui.Ribbon("R", b, Ui.Coral); rib.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(250, 70));
            var t = Ui.Label("T", rib.transform, "FIREBOX", 30, Color.white); t.rectTransform.Fill(); t.rectTransform.offsetMin = new Vector2(24, 14); t.rectTransform.offsetMax = new Vector2(-24, 0); t.Stroke(2f);

            // The pressure gauge: a glass tube, blue when banked, gold when hot, red at the valve.
            var tube = Ui.Img("Tube", b, Coal, true); tube.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(22, 30), new Vector2(44, 236));
            _tubeFill = Ui.Img("Fill", tube.transform, Ui.Blue, true); _tubeFill.rectTransform.Fill(5);
            _tubeFill.type = Image.Type.Filled; _tubeFill.fillMethod = Image.FillMethod.Vertical; _tubeFill.sprite = Ui.Round;
            foreach (var at in new[] { Content.BoilerHot, 0.9 })
            {
                var mark = Ui.Img("Mark", tube.transform, at > 0.8 ? Ui.Red : new Color(1f, 0.85f, 0.4f), false);
                mark.rectTransform.Place(new Vector2(0.5f, (float)at), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52, 3));
            }
            _psi = Ui.Label("P", b, "", 20, Ui.Ink); _psi.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(8, 268), new Vector2(76, 26)); _psi.resizeTextForBestFit = true; _psi.resizeTextMinSize = 12; _psi.resizeTextMaxSize = 20;

            // What the fire is doing for the guns.
            _fireLabel = Ui.Label("Eff", b, "", 24, Ui.Ink); _fireLabel.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(82, 248), new Vector2(212, 30));
            _fireLabel.resizeTextForBestFit = true; _fireLabel.resizeTextMinSize = 14; _fireLabel.resizeTextMaxSize = 24;

            // The needle sweeping its track, with the mark to hit.
            var track = Ui.Img("Track", b, Coal, true); _needleTrack = track.rectTransform;
            _needleTrack.Place(Vector2.zero, Vector2.zero, new Vector2(84, 196), new Vector2(206, 44));
            _good = Ui.Img("Good", track.transform, new Color(0.36f, 0.68f, 0.28f, 0.75f), true);
            _perfect = Ui.Img("Perfect", track.transform, new Color(1f, 0.78f, 0.2f), true);
            _perfect.gameObject.AddComponent<Throb>();
            _needle = Ui.Img("Needle", track.transform, Color.white);
            _needle.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7, 52));
            var nOutline = _needle.gameObject.AddComponent<Outline>(); nOutline.effectColor = Ui.Ink; nOutline.effectDistance = new Vector2(1.5f, 1.5f);

            // Five pips for the perfect streak: all lit, a full head of steam.
            _pips = new Image[Content.SteamStreak];
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i] = Ui.Img("Pip" + i, b, Coal, true); _pips[i].sprite = Ui.Round;
                _pips[i].rectTransform.Place(Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(104 + i * 41, 170), new Vector2(28, 28));
            }

            // STOKE: the fire door. It takes the press the moment the finger lands (timing matters here).
            var door = Ui.ArtImg("Stoke", b, "card", Color.white, 26); door.raycastTarget = true; _stokeBtn = door.rectTransform;
            _stokeBtn.Place(Vector2.zero, Vector2.zero, new Vector2(84, 26), new Vector2(206, 122));
            _fireGlow = Ui.Img("Glow", door.transform, Ember, true); _fireGlow.rectTransform.Fill(7);
            var sl = Ui.Label("L", door.transform, "STOKE", 44, Color.white); sl.rectTransform.Fill(); sl.Stroke(3f); _stokeText = sl;
            door.gameObject.AddComponent<PressDown>().Down = StokeFire;

            // How the last shovel went, over the gauge.
            _fireCall = Ui.Label("Call", b, "", 34, Color.white); _fireCall.rectTransform.Place(Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(188, 300), new Vector2(260, 46)); _fireCall.Stroke(2.5f);
            _fireCall.gameObject.SetActive(false);
            UpdateFirebox();
        }

        void StokeFire()
        {
            var q = S.Stoke();
            if (q == Shovel.None) return;
            _shake = q == Shovel.Clinker ? 1 : 0.4f;
        }

        void OnStoked(Shovel q, bool valve, bool steam)
        {
            string call; Color col;
            switch (q)
            {
                // The blade through the coal, the coal on the door, the fire answering: each perfect shovel in a row
                // rings a step higher and knocks a little harder.
                case Shovel.Perfect:
                    call = S.Run.chain >= 3 ? "PERFECT x" + S.Run.chain + "!" : "PERFECT!"; col = new Color(1f, 0.85f, 0.3f);
                    Sfx.Play("scrape", 0.45f, 1.05f); Sfx.Play("shovel", 0.8f, 1.1f); Sfx.Play("clink", 0.35f, 1f + 0.09f * S.Run.streak); Sfx.Play("roar", 0.5f, 1.1f + 0.08f * S.Run.streak);
                    Haptics.Rigid(0.55f + 0.09f * S.Run.streak); break;
                case Shovel.Good: call = "GOOD"; col = new Color(0.6f, 0.95f, 0.5f); Sfx.Play("scrape", 0.4f); Sfx.Play("shovel", 0.7f); Sfx.Play("roar", 0.3f); Haptics.Soft(0.7f); break;
                default: call = "CLINKER"; col = new Color(0.75f, 0.7f, 0.66f); Sfx.Play("scrape", 0.35f, 0.8f); Sfx.Play("shovel", 0.6f, 0.75f); Sfx.Play("error", 0.25f); Haptics.Warning(); break;
            }
            if (valve) { call = "VALVE LIFTED!"; col = Steam; Sfx.Play("hiss", 0.8f); Sfx.Play("clang", 0.3f, 0.7f); Haptics.Heavy(); if (TrainView.Instance != null) TrainView.Instance.VentFx(); }
            if (steam)
            {
                call = "FULL STEAM!"; col = new Color(1f, 0.6f, 0.25f);
                Sfx.Play("whistle", 0.5f, 1.25f); Haptics.Success();
                if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.25f);
                Telemetry.Log("Boiler.steam", ("Run.mile", S.Run.mile.ToString()));
            }
            if (TrainView.Instance != null) TrainView.Instance.StokeFx(q);
            if (_fireCall == null) return;
            _fireCall.text = call; _fireCall.color = col; _callLife = 0.9f;
            _fireCall.gameObject.SetActive(true);
        }

        void UpdateFirebox()
        {
            var s = S; var r = s.Run;
            if (_tubeFill == null || r == null) return;
            float p = Mathf.Clamp01((float)r.pressure);
            _tubeFill.fillAmount = p;
            _tubeFill.color = p >= 0.9f ? Color.Lerp(Ui.Gold, Ui.Red, Mathf.PingPong(Time.unscaledTime * 4, 1)) : p >= Content.BoilerHot ? Ui.Gold : Ui.Blue;
            _psi.text = Mathf.RoundToInt(p * 200) + " psi";
            int gain = Mathf.RoundToInt((float)((s.BoilerRate - 1) * 100));
            _fireLabel.text = s.FullSteam ? "<color=#C8321E>FULL STEAM  " + Mathf.CeilToInt((float)r.steamLeft) + "s</color>" : gain > 0 ? "<color=#2E7D32>+" + gain + "% fire</color>" : "banked fire";
            // The mark and the needle.
            float w = _needleTrack.rect.width;
            float sw = (float)r.sweet;
            _good.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4 + sw * (w - 8), 0), new Vector2((float)Content.GoodHalf * 2 * w, 34));
            _perfect.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4 + sw * (w - 8), 0), new Vector2((float)Content.PerfectHalf * 2 * w, 38));
            float needle = (float)s.Needle;
            _needle.rectTransform.anchoredPosition = new Vector2(4 + needle * (w - 8), 0);
            bool onMark = Math.Abs(needle - sw) <= Content.PerfectHalf;
            _needle.color = onMark ? new Color(1f, 0.95f, 0.6f) : Color.white;
            for (int i = 0; i < _pips.Length; i++) _pips[i].color = s.FullSteam ? Ember : i < r.streak ? new Color(1f, 0.78f, 0.2f) : Coal;
            // The fire behind the door brightens with the pressure and flickers.
            float flick = 0.85f + 0.15f * Mathf.PerlinNoise(Time.unscaledTime * 6, 0.3f);
            var hot = s.FullSteam ? Color.Lerp(Ember, new Color(1f, 0.72f, 0.22f), Mathf.PingPong(Time.unscaledTime * 3, 1)) : Ember;      // a full head of steam: the fire roars
            _fireGlow.color = Color.Lerp(new Color(0.45f, 0.16f, 0.08f), hot, s.FullSteam ? 1 : 0.35f + 0.65f * p) * new Color(flick, flick, flick, 1);
            // Near the top of the gauge the phone ticks like a heartbeat, quicker as the valve gets closer.
            if (p >= 0.88f && s.Running)
            {
                _valveTick -= Time.unscaledDeltaTime;
                if (_valveTick <= 0) { Haptics.Tick(); _valveTick = Mathf.Lerp(0.7f, 0.3f, (p - 0.88f) / 0.12f); }
            }
            else _valveTick = 0;
            bool ready = r.shovelIn <= 0 && s.Running;
            // Learning the firebox: until a few perfect shovels are in, the door calls NOW! while the needle is close and
            // the gold mark pulses.
            bool learning = s.State.perfects < 3 && s.State.runs < 8;
            bool close = learning && ready && Math.Abs(needle - sw) <= Content.GoodHalf * 0.8f;
            if (_stokeText != null) { _stokeText.text = close ? "NOW!" : "STOKE"; _stokeText.color = close ? new Color(1f, 0.92f, 0.5f) : Color.white; }
            _perfect.rectTransform.localScale = learning ? Vector3.one * (1 + 0.25f * Mathf.PingPong(Time.unscaledTime * 3, 1)) : Vector3.one;
            _stokeBtn.localScale = Vector3.one * (ready ? (close ? 1.06f : 1) : 0.95f);
            _shake = Mathf.MoveTowards(_shake, 0, Time.unscaledDeltaTime * 3);
            _stokeBtn.anchoredPosition = new Vector2(84 + Mathf.Sin(Time.unscaledTime * 70) * 5 * _shake, 26);
            if (_steamRim.gameObject.activeSelf != s.FullSteam) _steamRim.gameObject.SetActive(s.FullSteam);
            if (_callLife > 0)
            {
                _callLife -= Time.unscaledDeltaTime;
                var rt = _fireCall.rectTransform; rt.anchoredPosition = new Vector2(188, 300 + (0.9f - _callLife) * 40);
                var c = _fireCall.color; c.a = Mathf.Clamp01(_callLife / 0.35f); _fireCall.color = c;
                if (_callLife <= 0) _fireCall.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Calls back the moment a finger lands, not when it lifts: for things where timing matters.</summary>
    public sealed class PressDown : MonoBehaviour, IPointerDownHandler
    {
        public Action Down;
        public void OnPointerDown(PointerEventData e) { Down?.Invoke(); }
    }
}
