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
    public sealed partial class Cab
    {
        static readonly Color Coal = new Color(0.12f, 0.08f, 0.06f, 0.88f), Ember = new Color(1f, 0.45f, 0.12f), Steam = new Color(0.86f, 0.93f, 1f);

        // ---- the junction ----

        Text _junctionTime; Image _junctionFill; string _junctionShown; RectTransform _firstLever;

        void BuildJunction()
        {
            var s = S; var j = s.Junction;
            if (j == null) return;
            const float W = 460, RowH = 64;
            // What the thrown branch puts at stake, under the rows: the wagons at risk there (their chips glow too) or what it can win.
            var look = s.OutlookOf(s.SwitchedTo);
            string note = look == null ? null : look.Note ?? (look.AtRisk.Count > 0 ? "At risk: " + string.Join(", ", look.AtRisk.ConvertAll(k => "the " + Roster.Car(s.Run.cars[k].type).Name).ToArray()) : null);
            float h = 50 + j.Count * (RowH + 5) + 12 + (note != null ? 36 : 0);
            var box = Plates.Painted("Junction", _face, "panel", Color.white, 32); box.raycastTarget = true;
            box.rectTransform.Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 156), new Vector2(W, h));      // lower right, over the whistle, clear of the train
            string key = s.Run.mile + "|" + string.Join(",", j);
            if (_junctionShown != key) { _junctionShown = key; box.gameObject.AddComponent<SpringIn>(); Calliope.Play("open", 0.6f); Footplate.Tap(); }
            var b = box.rectTransform;
            bool arena = j.Count > 1 && Roster.Branch(j[1]) != null && Roster.Branch(j[1]).Arena;      // where the boss is fought
            var rib = Plates.Nameboard("R", b, arena ? Plates.Coral : Plates.Blue); rib.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-26, -2), new Vector2(330, 62));
            var t = Plates.Lettering("T", rib.transform, arena ? "CHOOSE THE GROUND" : "JUNCTION AHEAD", 26, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(26, 13); t.rectTransform.offsetMax = new Vector2(-26, 0); t.Inked(2f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;
            var timer = Plates.Swatch("Timer", b, new Color(0, 0, 0, 0.12f), true); timer.sprite = Plates.Rounded; timer.rectTransform.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-34, -22), new Vector2(52, 52));
            _junctionFill = Plates.Swatch("Fill", timer.transform, Plates.Gold); _junctionFill.sprite = Plates.Rounded; _junctionFill.rectTransform.Spread(4);
            _junctionFill.type = Image.Type.Filled; _junctionFill.fillMethod = Image.FillMethod.Radial360;
            _junctionTime = Plates.Lettering("N", timer.transform, "", 24, Color.white); _junctionTime.rectTransform.Spread(); _junctionTime.Inked(2f);

            int thrown = s.Run.switchTo;
            for (int i = 0; i < j.Count; i++)
            {
                var d = Roster.Branch(j[i]); int at = i; bool on = i == thrown;
                var row = Plates.Painted("Branch", b, "card", on ? new Color(1f, 0.86f, 0.5f) : Color.white, 24); row.raycastTarget = true;
                row.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -46 - i * (RowH + 5)), new Vector2(W - 24, RowH));
                var btn = row.gameObject.AddComponent<Button>(); btn.targetGraphic = row;
                btn.onClick.AddListener(() =>
                {
                    if (S.Run == null || S.Run.switchTo == at) return;
                    if (S.Throw(at)) { Calliope.Play("clang", 0.5f, 1.2f); Calliope.Play("click", 0.6f, 0.8f); Footplate.Thud(); PlayStats.Jot("Junction.thrown", ("Branch.id", d.Id)); }
                });
                var disc = Plates.Swatch("Disc", row.transform, on ? Plates.Coral : Color.Lerp(Plates.Blue, Plates.Ink, 0.2f), true); disc.sprite = Plates.Rounded;
                disc.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(40, 40));
                var g = Plates.Swatch("Glyph", disc.transform, Color.white); g.sprite = Plates.Ic(d.Icon ?? "compass"); g.preserveAspect = true; g.rectTransform.Spread(9);
                // Name and tag kept inside the card's border: two lines centred on the row, clear of the lever.
                var nm = Plates.Lettering("N", row.transform, d.Name, 22, Plates.Ink, TextAnchor.LowerLeft); nm.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(56, -1), new Vector2(W - 172, 25));
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 14; nm.resizeTextMaxSize = 22;
                var tg = Plates.Lettering("G", row.transform, d.Tag, 16, on ? Plates.Ink : Plates.Dim, TextAnchor.UpperLeft, false); tg.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(56, -3), new Vector2(W - 172, 20));
                tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 11; tg.resizeTextMaxSize = 16;
                // The lever: thrown to this branch, or not.
                var lever = Plates.Painted("Lever", row.transform, "tag", on ? Plates.Coral : new Color(0, 0, 0, 0.12f), 16);
                lever.rectTransform.Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(92, 38));
                var ll = Plates.Lettering("L", lever.transform, on ? "THROWN" : "THROW", 18, on ? Color.white : Plates.Dim); ll.rectTransform.Spread(4); if (on) ll.Inked(1.5f);
                if (i == 1) _firstLever = lever.rectTransform;      // where the first-run hand points
            }
            if (note != null)
            {
                var nl = Plates.Lettering("Note", b, note, 18, new Color(0.62f, 0.16f, 0.1f), TextAnchor.MiddleCenter, false);
                nl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44 - j.Count * (RowH + 5)), new Vector2(W - 40, 32));
                nl.resizeTextForBestFit = true; nl.resizeTextMinSize = 12; nl.resizeTextMaxSize = 18;
            }
        }

        void UpdateJunction()
        {
            var s = S;
            if (_junctionTime == null || s.Junction == null) return;
            _junctionTime.text = Mathf.CeilToInt((float)s.JunctionIn) + "";
            _junctionFill.fillAmount = Mathf.Clamp01((float)(s.JunctionIn / Math.Max(1, s.MileLength)));
        }

        void OnFreight(bool hauled)
        {
            if (hauled) { Wire("Freight hauled aboard: +1 level for every gun"); Calliope.Play("claim", 0.8f); Footplate.Cheer(); }
            else { Wire("Too slow: the raiders cut the freight off"); Calliope.Play("error", 0.5f); }
            PlayStats.Jot("Freight.finished", ("Freight.hauled", hauled ? "1" : "0"));
        }

        void OnBranchTaken(BranchDef b)
        {
            Wire(b.Name + ": " + b.Tag.ToLowerInvariant());
            Calliope.Play("chime", 0.6f);
            PlayStats.Jot("Branch.taken", ("Branch.id", b.Id), ("Run.mile", S.Run != null ? S.Run.mile.ToString() : "0"));
        }

        // ---- the leg's route strip ----

        RectTransform _strip; int _stripMile = -1; string _stripLeg;
        RectTransform _stripFill; float _stripAt, _stripEnd;      // the gold run along the rail, from mile 1 to where the train is

        const float StripStep = 66;      // between two miles on the strip

        void BuildStrip()
        {
            _strip = Plates.Rect("Route", _face);
            _strip.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(StripStep * (Roster.StationEvery - 1) + 80, 54));
            _stripMile = -1; _stripLeg = null;
            UpdateStrip();
        }

        static float StripX(int m) { return (m - 1 - (Roster.StationEvery - 1) / 2f) * StripStep; }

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
            int first = (r.mile - 1) / Roster.StationEvery * Roster.StationEvery + 1;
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
            Plates.Clear(_strip);
            var cream = new Color(1f, 0.95f, 0.84f); var dark = new Color(0.12f, 0.07f, 0.05f);

            // Which branch each mile of the leg is on: the forks' choices fill the miles after them.
            var on = new string[Roster.StationEvery + 1];
            int taken = 0;
            foreach (int jm in Roster.LegForks)
            {
                string id = taken < r.leg.Count ? r.leg[taken] : null;
                if (id == null && first + jm - 1 == r.mile) id = "?" + s.SwitchedTo;      // still to be decided: where the switch is thrown
                taken++;
                if (id == null) continue;
                var d = Roster.Branch(id.TrimStart('?'));
                for (int k = 1; d != null && k <= d.Miles && jm + k <= Roster.StationEvery; k++) on[jm + k] = id;
            }

            // The plate under it all, and the rail.
            var plate = Plates.Swatch("Plate", _strip, new Color(0.08f, 0.05f, 0.03f, 0.42f), true); plate.rectTransform.Spread();
            plate.raycastTarget = true; plate.gameObject.AddComponent<Button>().onClick.AddListener(ToggleLegend);      // tap: the key to the signs
            float railW = StripX(Roster.StationEvery) - StripX(1);
            var rail = Plates.Swatch("Rail", _strip, new Color(cream.r, cream.g, cream.b, 0.35f), true);
            rail.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(StripX(1), 0), new Vector2(railW, 6));
            for (int m = 1; m < Roster.StationEvery; m++)
                for (int t = 1; t <= 2; t++)
                {
                    var tie = Plates.Swatch("Tie", _strip, new Color(cream.r, cream.g, cream.b, 0.3f));      // sleepers between the miles
                    tie.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(StripX(m) + StripStep * t / 3f, 0), new Vector2(3, 14));
                }
            var fill = Plates.Swatch("Run", _strip, Plates.Gold, true);
            _stripFill = fill.rectTransform;
            _stripFill.Pin(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(StripX(1), 0), new Vector2(StripX(here) - StripX(1), 6));
            _stripAt = StripX(here); _stripEnd = StripX(Roster.StationEvery);

            for (int m = 1; m <= Roster.StationEvery; m++)
            {
                int mile = first + m - 1;
                bool past = mile < r.mile, now = mile == r.mile, station = m == Roster.StationEvery;
                bool fork = Array.IndexOf(Roster.LegForks, m) >= 0;
                string id = on[m];
                bool branch = id != null && id.TrimStart('?') != Roster.MainLine;
                float x = StripX(m);
                if (station)
                {
                    // The station: the boss's crown on red, the ground in a badge.
                    if (now) Ring(x, 60, Plates.Gold);
                    Disc(x, 50, cream);
                    Disc(x, 44, now || past ? Plates.Coral : new Color(0.55f, 0.16f, 0.1f));
                    Glyph(x, 0, 28, "crown", now ? Color.white : new Color(1f, 0.8f, 0.35f));
                    if (branch)
                    {
                        var g = Roster.Branch(id.TrimStart('?'));
                        Disc(x + 19, 30, dark, 15); Disc(x + 19, 26, id[0] == '?' ? new Color(1, 1, 1, 0.6f) : cream, 15);
                        Glyph(x + 19, 15, 16, g.Icon, Plates.Ink);
                    }
                    continue;
                }
                if (branch)
                {
                    // A mile on a branch: its sign in a disc.
                    var d = Roster.Branch(id.TrimStart('?'));
                    bool plan = id[0] == '?';
                    if (now) Ring(x, 46, Plates.Gold);
                    Disc(x, 38, cream);
                    Disc(x, 33, now ? Plates.Coral : past ? Plates.Gold : plan ? new Color(Plates.Blue.r, Plates.Blue.g, Plates.Blue.b, 0.6f) : Plates.Blue);
                    Glyph(x, 0, 20, d.Icon, plan ? new Color(1, 1, 1, 0.75f) : Color.white);
                    continue;
                }
                if (fork)
                {
                    // A junction: the track drawn forking.
                    if (now) Ring(x, 42, Plates.Gold);
                    Fork(x, 0, 34, now ? Plates.Coral : past ? new Color(0.62f, 0.44f, 0.12f) : dark, now || past ? Color.white : cream);
                    continue;
                }
                // An ordinary mile: a dot.
                if (now) { Ring(x, 30, Plates.Gold); Disc(x, 22, cream); Disc(x, 16, Plates.Coral); }
                else { Disc(x, 16, past ? cream : dark); Disc(x, 11, past ? Plates.Gold : new Color(cream.r, cream.g, cream.b, 0.55f)); }
            }
        }

        Image Disc(float x, float size, Color c, float y = 0, Transform parent = null)
        {
            var d = Plates.Swatch("Dot", parent ?? _strip, c, true);
            d.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
            return d;
        }

        /// <summary>A soft gold ring that pulses round where the train is.</summary>
        void Ring(float x, float size, Color c) { Disc(x, size, new Color(c.r, c.g, c.b, 0.7f)).gameObject.AddComponent<Throb>(); }

        void Glyph(float x, float y, float size, string icon, Color c, Transform parent = null)
        {
            var g = Plates.Swatch("Ic", parent ?? _strip, c); g.sprite = Plates.Ic(icon); g.preserveAspect = true;
            g.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
        }

        void Bar(float x, float y, float w, float h, float angle, Color c, Transform parent = null)
        {
            var b = Plates.Swatch("Bar", parent ?? _strip, c, true);
            b.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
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
        const string LegendSeen = "ironclad.route_key_seen";

        /// <summary>Tapping the route opens a key to the signs on this leg: the junction, each branch taken or thrown
        /// to (its name and what it does), the boss's ground, the station. It closes by itself after a few seconds.</summary>
        void ToggleLegend()
        {
            if (_legend != null) { Destroy(_legend.gameObject); _legend = null; return; }
            var s = S; var r = s.Run;
            if (r == null) return;
            if (PlayerPrefs.GetInt(LegendSeen, 0) == 0) { PlayerPrefs.SetInt(LegendSeen, 1); PlayerPrefs.Save(); }
            Calliope.Play("open", 0.5f); Footplate.Tap();
            var ids = new List<string>();
            foreach (var id in r.leg) if (id != Roster.MainLine && !ids.Contains(id)) ids.Add(id);
            if (s.Junction != null && s.SwitchedTo != Roster.MainLine && !ids.Contains(s.SwitchedTo)) ids.Add(s.SwitchedTo);
            int rows = ids.Count + 3;
            const float W = 620, RowH = 66;
            var box = Plates.Painted("RouteKey", _face, "panel", Color.white, 40); box.raycastTarget = true;
            _legend = box.rectTransform;
            _legend.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(W, 54 + rows * RowH));
            box.gameObject.AddComponent<Button>().onClick.AddListener(ToggleLegend);
            box.gameObject.AddComponent<SpringIn>();
            _legendLife = 7;
            var dark = new Color(0.12f, 0.07f, 0.05f); var cream = new Color(1f, 0.95f, 0.84f);
            int row = 0;
            Transform Row(string name, string tag)
            {
                var rt = Plates.Rect("Row", _legend);
                rt.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22 - row * RowH), new Vector2(W - 48, RowH));
                var nm = Plates.Lettering("N", rt, name, 24, Plates.Ink, TextAnchor.LowerLeft); nm.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(62, 0), new Vector2(W - 120, 32));
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 14; nm.resizeTextMaxSize = 24;
                var tg = Plates.Lettering("G", rt, tag, 18, Plates.Dim, TextAnchor.UpperLeft, false); tg.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(62, -1), new Vector2(W - 120, 28));      // a line of 20 stands 26 tall: in a shorter box it was shrunk to 12
                tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 14; tg.resizeTextMaxSize = 20;
                row++;
                return rt;
            }
            float cx = -(W - 40) / 2 + 26;
            var t = Row("YOUR TRAIN", "The pulsing ring is the mile being rolled");
            Disc(cx, 30, new Color(Plates.Gold.r, Plates.Gold.g, Plates.Gold.b, 0.7f), 0, t); Disc(cx, 22, cream, 0, t); Disc(cx, 16, Plates.Coral, 0, t);
            t = Row("JUNCTION", "Tap THROW on a branch before the train gets there");
            Fork(cx, 0, 36, dark, cream, t);
            foreach (var id in ids)
            {
                var d = Roster.Branch(id);
                if (d == null) continue;
                t = Row(d.Name, d.Tag);
                Disc(cx, 40, cream, 0, t); Disc(cx, 35, d.Arena ? new Color(0.55f, 0.16f, 0.1f) : Plates.Blue, 0, t); Glyph(cx, 0, 21, d.Icon, Color.white, t);
            }
            t = Row("STATION", "The boss rides here; the badge is its ground");
            Disc(cx, 44, cream, 0, t); Disc(cx, 38, new Color(0.55f, 0.16f, 0.1f), 0, t); Glyph(cx, 0, 24, "crown", new Color(1f, 0.8f, 0.35f), t);
        }

        // ---- the firebox mini-game ----

        Image _tubeFill, _needle, _good, _perfect, _fireGlow, _steamRim; Image[] _pips; Text _fireLabel, _fireCall, _psi; RectTransform _needleTrack, _stokeBtn;
        float _callLife, _shake, _valveTick; Text _stokeText;
        const float FireW = 262;
        static readonly Vector2 StokeAt = new Vector2(48, 16), CallAt = new Vector2(FireW / 2, 262);

        void BuildFirebox()
        {
            var s = S;
            if (s.Run == null) return;
            // Bottom left, small: what the fire does for the guns, the needle and its gold mark, the streak, the door.
            var box = Plates.Painted("Firebox", _face, "panel", Color.white, 30); box.raycastTarget = true;
            box.rectTransform.Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 14), new Vector2(FireW, 236));
            var b = box.rectTransform;
            _steamRim = Plates.Painted("Rim", b, "panel", new Color(1f, 0.8f, 0.3f, 0.9f), 30); _steamRim.rectTransform.Spread(-8); _steamRim.transform.SetAsFirstSibling();
            _steamRim.gameObject.AddComponent<Throb>(); _steamRim.gameObject.SetActive(false);

            // The pressure gauge: a slim glass tube down the left, blue when banked, gold when hot, red at the valve.
            var tube = Plates.Swatch("Tube", b, Coal, true); tube.rectTransform.Pin(Vector2.zero, Vector2.zero, new Vector2(14, 16), new Vector2(24, 204));
            _tubeFill = Plates.Swatch("Fill", tube.transform, Plates.Blue, true); _tubeFill.rectTransform.Spread(4);
            _tubeFill.type = Image.Type.Filled; _tubeFill.fillMethod = Image.FillMethod.Vertical; _tubeFill.sprite = Plates.Rounded;
            foreach (var at in new[] { Roster.BoilerHot, 0.9 })
            {
                var mark = Plates.Swatch("Mark", tube.transform, at > 0.8 ? Plates.Red : new Color(1f, 0.85f, 0.4f), false);
                mark.rectTransform.Pin(new Vector2(0.5f, (float)at), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 3));
            }
            _psi = Plates.Lettering("P", b, "", 14, Plates.Ink); _psi.gameObject.SetActive(false);      // the gauge says it; the number was noise

            // What the fire is doing, in words: the reason to stoke at all.
            _fireLabel = Plates.Lettering("Eff", b, "", 22, Plates.Ink); _fireLabel.rectTransform.Pin(Vector2.zero, Vector2.zero, new Vector2(46, 194), new Vector2(FireW - 84, 30));      // clear of the plate's corner rivet
            _fireLabel.resizeTextForBestFit = true; _fireLabel.resizeTextMinSize = 12; _fireLabel.resizeTextMaxSize = 22;
            _fireLabel.verticalOverflow = VerticalWrapMode.Truncate;      // one line, shrunk to fit inside the box

            // The needle sweeping its track, with the mark to hit.
            var track = Plates.Swatch("Track", b, Coal, true); _needleTrack = track.rectTransform;
            _needleTrack.Pin(Vector2.zero, Vector2.zero, new Vector2(48, 146), new Vector2(FireW - 62, 40));
            _good = Plates.Swatch("Good", track.transform, new Color(0.36f, 0.68f, 0.28f, 0.75f), true);
            _perfect = Plates.Swatch("Perfect", track.transform, new Color(1f, 0.78f, 0.2f), true);
            _perfect.gameObject.AddComponent<Throb>();
            _needle = Plates.Swatch("Needle", track.transform, Color.white);
            _needle.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 48));
            var nOutline = _needle.gameObject.AddComponent<Outline>(); nOutline.effectColor = Plates.Ink; nOutline.effectDistance = new Vector2(1.5f, 1.5f);

            // Five pips for the perfect streak: all lit, a full head of steam.
            _pips = new Image[Roster.SteamStreak];
            float pipGap = (FireW - 62) / _pips.Length;
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i] = Plates.Swatch("Pip" + i, b, Coal, true); _pips[i].sprite = Plates.Rounded;
                _pips[i].rectTransform.Pin(Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(48 + pipGap * (i + 0.5f), 126), new Vector2(18, 18));
            }

            // STOKE: the fire door. It takes the press the moment the finger lands (timing matters here).
            var door = Plates.Painted("Stoke", b, "card", Color.white, 22); door.raycastTarget = true; _stokeBtn = door.rectTransform;
            _stokeBtn.Pin(Vector2.zero, Vector2.zero, StokeAt, new Vector2(FireW - 62, 96));
            _fireGlow = Plates.Swatch("Glow", door.transform, Ember, true); _fireGlow.rectTransform.Spread(6);
            var sl = Plates.Lettering("L", door.transform, "STOKE", 38, Color.white); sl.rectTransform.Spread(); sl.Inked(3f); _stokeText = sl;
            door.gameObject.AddComponent<PressDown>().Down = StokeFire;

            // How the last shovel went, over the box.
            _fireCall = Plates.Lettering("Call", b, "", 30, Color.white); _fireCall.rectTransform.Pin(Vector2.zero, new Vector2(0.5f, 0.5f), CallAt, new Vector2(260, 42)); _fireCall.Inked(2.5f);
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
                    Calliope.Play("scrape", 0.45f, 1.05f); Calliope.Play("shovel", 0.8f, 1.1f); Calliope.Play("clink", 0.35f, 1f + 0.09f * S.Run.streak); Calliope.Play("roar", 0.5f, 1.1f + 0.08f * S.Run.streak);
                    Footplate.Rigid(0.55f + 0.09f * S.Run.streak); break;
                case Shovel.Good: call = "GOOD"; col = new Color(0.6f, 0.95f, 0.5f); Calliope.Play("scrape", 0.4f); Calliope.Play("shovel", 0.7f); Calliope.Play("roar", 0.3f); Footplate.Soft(0.7f); break;
                default: call = "CLINKER"; col = new Color(0.75f, 0.7f, 0.66f); Calliope.Play("scrape", 0.35f, 0.8f); Calliope.Play("shovel", 0.6f, 0.75f); Calliope.Play("error", 0.25f); Footplate.Alarm(); break;
            }
            if (valve) { call = "VALVE LIFTED!"; col = Steam; Calliope.Play("hiss", 0.8f); Calliope.Play("clang", 0.3f, 0.7f); Footplate.Slam(); if (Consist.Instance != null) Consist.Instance.VentFx(); }
            if (steam)
            {
                call = "FULL STEAM!"; col = new Color(1f, 0.6f, 0.25f);
                Calliope.Play("whistle", 0.5f, 1.25f); Footplate.Cheer();
                if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.25f);
                PlayStats.Jot("Boiler.steam", ("Run.mile", S.Run.mile.ToString()));
            }
            if (Consist.Instance != null) Consist.Instance.StokeFx(q);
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
            _tubeFill.color = p >= 0.9f ? Color.Lerp(Plates.Gold, Plates.Red, Mathf.PingPong(Time.unscaledTime * 4, 1)) : p >= Roster.BoilerHot ? Plates.Gold : Plates.Blue;
            _psi.text = Mathf.RoundToInt(p * 200) + " psi";
            int gain = Mathf.RoundToInt((float)((s.BoilerRate - 1) * 100));
            _fireLabel.text = r.freightLeft > 0 && !s.FullSteam ? "<color=#C8321E>FREIGHT: FULL STEAM IN " + Mathf.CeilToInt((float)r.freightLeft) + "s</color>" : s.FullSteam ? "<color=#C8321E>FULL STEAM  " + Mathf.CeilToInt((float)r.steamLeft) + "s</color>" : gain > 0 ? "<color=#2E7D32>GUNS +" + gain + "% FASTER</color>" : "STOKE = FASTER GUNS";
            // The mark and the needle.
            float w = _needleTrack.rect.width;
            float sw = (float)r.sweet;
            _good.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4 + sw * (w - 8), 0), new Vector2((float)Roster.GoodHalf * 2 * w, 30));
            _perfect.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4 + sw * (w - 8), 0), new Vector2((float)Roster.PerfectHalf * 2 * w, 34));
            float needle = (float)s.Needle;
            _needle.rectTransform.anchoredPosition = new Vector2(4 + needle * (w - 8), 0);
            bool onMark = Math.Abs(needle - sw) <= Roster.PerfectHalf;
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
                if (_valveTick <= 0) { Footplate.Click(); _valveTick = Mathf.Lerp(0.7f, 0.3f, (p - 0.88f) / 0.12f); }
            }
            else _valveTick = 0;
            bool ready = r.shovelIn <= 0 && s.Running;
            // Learning the firebox: until a few perfect shovels are in, the door calls NOW! while the needle is close and
            // the gold mark pulses.
            bool learning = s.State.perfects < 3 && s.State.runs < 8;
            bool close = learning && ready && Math.Abs(needle - sw) <= Roster.GoodHalf * 0.8f;
            if (_stokeText != null) { _stokeText.text = close ? "NOW!" : "STOKE"; _stokeText.color = close ? new Color(1f, 0.92f, 0.5f) : Color.white; }
            _perfect.rectTransform.localScale = learning ? Vector3.one * (1 + 0.25f * Mathf.PingPong(Time.unscaledTime * 3, 1)) : Vector3.one;
            _stokeBtn.localScale = Vector3.one * (ready ? (close ? 1.06f : 1) : 0.95f);
            _shake = Mathf.MoveTowards(_shake, 0, Time.unscaledDeltaTime * 3);
            _stokeBtn.anchoredPosition = StokeAt + new Vector2(Mathf.Sin(Time.unscaledTime * 70) * 5 * _shake, 0);
            if (_steamRim.gameObject.activeSelf != s.FullSteam) _steamRim.gameObject.SetActive(s.FullSteam);
            if (_callLife > 0)
            {
                _callLife -= Time.unscaledDeltaTime;
                var rt = _fireCall.rectTransform; rt.anchoredPosition = CallAt + new Vector2(0, (0.9f - _callLife) * 40);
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
