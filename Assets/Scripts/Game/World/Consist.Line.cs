using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The country of the branches. Once the switch is thrown the branch is built ahead from the junction, and the
    /// train rolls into it: rock walls for the cutting (and the light goes down), a gorge under the trestle on the near
    /// side, the long climb's embankments, red walls in the gulch, freight on the siding, the water tower, the telegraph
    /// office and its wires, the fitters' camp. Throwing the switch again before the train is there rebuilds it.
    /// Also the boiler's show: the stack smokes harder with the steam up, flames on a perfect shovel, soot on a clinker,
    /// a white jet when the safety valve lifts.
    /// </summary>
    public sealed partial class Consist
    {
        const float PieceLen = 24;

        sealed class Piece { public Transform T; public float X; public string Kind; }
        readonly List<Piece> _pieces = new List<Piece>();
        string _plan;           // the branch being built ahead
        float _next;            // where the next piece of it starts (moves with the country)
        int _pieceNo;

        /// <summary>How fast the country rolls for the mile: slower on the climb, so a mile is always as long.</summary>
        float Grade { get { var s = S; return s == null || s.Run == null ? 1 : (float)(Roster.MileSeconds / s.MileLength); } }

        /// <summary>Called every frame: keeps the branch's country built from the junction (or here) to the far end.</summary>
        void UpdateBranch(bool rolling)
        {
            var s = S; var r = s.Run;
            if (r == null) { if (_pieces.Count > 0) ClearBranch(); return; }      // back at the depot: no branch there
            string kind = null; float from = -Span, to = -Span;
            float perSecond = Cruise * Grade;       // metres the country moves for a second of the fight
            if (r != null && rolling)
            {
                var on = s.OnBranch;
                if (on != null && on.Id != Roster.MainLine)
                {
                    kind = on.Id;
                    double left = (r.boostMiles - 1) * s.MileLength + System.Math.Max(4, s.MileLength - r.mileTime);
                    to = (float)left * perSecond;
                }
                else if (s.Junction != null && s.SwitchedTo != Roster.MainLine)
                {
                    kind = s.SwitchedTo;
                    from = (float)s.JunctionIn * perSecond;
                    var d = Roster.Branch(kind);
                    to = from + (float)(d.Miles * Roster.MileSeconds) * Cruise;
                }
            }
            Daylight.ShadeWant = r != null && rolling && s.OnBranch != null && (s.OnBranch.Id == "cutting" || s.OnBranch.Id == "boxcanyon") ? 1 : 0;

            // A different plan: what was built ahead of the train for the old one goes (behind it, it rolls away).
            if (kind != _plan)
            {
                for (int i = _pieces.Count - 1; i >= 0; i--)
                    if (_pieces[i].X > 30) { Destroy(_pieces[i].T.gameObject); _pieces.RemoveAt(i); }
                _plan = kind; _pieceNo = 0;
                _next = Mathf.Max(from, -Span);
            }
            if (kind == null) return;
            while (_next < Mathf.Min(to, Span + PieceLen) && _next < Span + PieceLen)
            {
                if (_next + PieceLen > -Span) BuildPiece(kind, _next, _pieceNo);
                _next += PieceLen; _pieceNo++;
            }
        }

        /// <summary>True where the country is taken away by a branch: the gorge under the trestle.</summary>
        bool Cleared(float x, float z)
        {
            if (z > -2.4f && z < 2.6f) return false;
            bool nearLine = z >= 2.6f && z < 6;      // the strip beside the far rail: only the salt takes it
            for (int i = 0; i < _pieces.Count; i++)
            {
                var p = _pieces[i];
                if (x <= p.X - 1 || x >= p.X + PieceLen + 1) continue;
                if (p.Kind == "drylake") return true;                 // salt, and nothing growing on it
                if (nearLine) continue;
                if (p.Kind == "trestle") return true;
                if (p.Kind == "cutting" && (z < -5.2f || z > 6.1f)) return true;      // inside the rock
                if (p.Kind == "gulch" && (z < -7.3f || z > 8.4f)) return true;
                if (p.Kind == "boxcanyon" && (z < -4.6f || z > 5.3f)) return true;
                if (p.Kind == "ford" && z < -2.4f) return true;       // the river
            }
            return false;
        }

        void ScrollBranch(float metres)
        {
            _next -= metres;
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i];
                p.X -= metres; p.T.localPosition = new Vector3(p.X, 0, 0);
                if (p.X < -Span - 40) { Destroy(p.T.gameObject); _pieces.RemoveAt(i); }
            }
        }

        void ClearBranch()
        {
            foreach (var p in _pieces) if (p.T != null) Destroy(p.T.gameObject);
            _pieces.Clear(); _plan = null;
        }

        /// <summary>One stretch of a branch's country, PieceLen long, starting at x. The first piece has the branch's
        /// buildings in it (the water tower, the office, the camp, the freight).</summary>
        void BuildPiece(string kind, float x, int n)
        {
            var t = Themes[Mathf.Max(0, _theme)];
            var root = new GameObject("Branch_" + kind + "_" + n).transform; root.SetParent(transform, false); root.localPosition = new Vector3(x, 0, 0);
            _pieces.Add(new Piece { T = root, X = x, Kind = kind });
            var rnd = new System.Random(n * 7919 + kind.GetHashCode());
            float R(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
            Transform put(string id, float h, float px, float pz, float yaw, Color? tint)
            {
                var m = id.StartsWith("rock") || id == "cliff" ? Lineside.Tall(id, root, h, tint ?? t.Rock) : Lineside.Tall(id, root, h, tint);
                m.localPosition = new Vector3(px, 0, pz); m.localRotation = Quaternion.Euler(0, yaw, 0);
                return m;
            }
            bool first = n == 0;
            switch (kind)
            {
                case "cutting":
                    {
                        // Rock walls, unbroken from one stretch to the next: a high jagged face on the far side, a low bank
                        // on the near side so the train stays in view.
                        var rock = t.Rock * 0.8f; rock.a = 1;
                        Walls(root, n, rock, rock, 6.2f, 6.5f, 2.5f, -5.4f, 1.1f);
                        put("rock_d", R(0.8f, 1.4f), R(2, 20), R(4.6f, 5.6f), R(0, 360), rock);      // fallen stone by the line
                        // Lanterns hung on the wall: they glow in the gloom.
                        if (n % 2 == 0)
                        {
                            var lamp = Lineside.Built("Lamp", root, mb => { mb.Box(new Vector3(0, 3.2f, 0), new Vector3(0.18f, 2.4f, 0.18f), new Color(0.35f, 0.26f, 0.18f)); mb.Box(new Vector3(0, 4.5f, 0), new Vector3(0.5f, 0.6f, 0.5f), new Color(2.4f, 1.6f, 0.6f)); });
                            lamp.transform.localPosition = new Vector3(R(4, 20), 0, 5.9f);
                            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(lamp.transform, false); l.transform.localPosition = new Vector3(0, 4.4f, -0.6f);
                            l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.35f); l.range = 12; l.intensity = 6; l.shadows = LightShadows.None;
                        }
                    }
                    break;
                case "trestle":
                    {
                        // The gorge falls away on the near side; the deck the train rolls on, and its railing.
                        var lip = Color.Lerp(t.Ground, t.Bed, 0.5f);
                        var deep = new Color(0.34f, 0.27f, 0.24f); var floor = new Color(0.52f, 0.6f, 0.68f);      // rock going down, then the misty valley floor
                        var wood = new Color(0.45f, 0.33f, 0.24f);
                        var gorge = Lineside.Built("Gorge", root, mb =>
                        {
                            mb.Flat();
                            var up = Vector3.up;
                            mb.FacetSoft(new Vector3(-0.5f, 0.03f, -5.5f), new Vector3(-0.5f, 0.03f, -2.6f), new Vector3(PieceLen + 0.5f, 0.03f, -2.6f), new Vector3(PieceLen + 0.5f, 0.03f, -5.5f), up, up, up, up, deep, lip, lip, deep);
                            mb.FacetSoft(new Vector3(-0.5f, 0.03f, -13), new Vector3(-0.5f, 0.03f, -5.5f), new Vector3(PieceLen + 0.5f, 0.03f, -5.5f), new Vector3(PieceLen + 0.5f, 0.03f, -13), up, up, up, up, floor, deep, deep, floor);
                            mb.Facet(new Vector3(-0.5f, 0.03f, -70), new Vector3(-0.5f, 0.03f, -13), new Vector3(PieceLen + 0.5f, 0.03f, -13), new Vector3(PieceLen + 0.5f, 0.03f, -70), floor);
                            var river = new Color(0.38f, 0.62f, 0.78f);
                            mb.Facet(new Vector3(-0.5f, 0.05f, -17), new Vector3(-0.5f, 0.05f, -14), new Vector3(PieceLen + 0.5f, 0.05f, -14), new Vector3(PieceLen + 0.5f, 0.05f, -17), river);      // the river far below
                            for (float px = 2; px < PieceLen; px += 7) mb.Box(new Vector3(px + (n % 3), 0.06f, -15.5f + (n % 2) * 0.8f), new Vector3(1.4f, 0.02f, 0.12f), new Color(0.85f, 0.93f, 1f));      // white water
                            mb.Box(new Vector3(PieceLen / 2, 0.12f, 0), new Vector3(PieceLen, 0.16f, 5.4f), wood);      // the deck
                            for (float px = 1; px < PieceLen; px += 3)
                            {
                                mb.Box(new Vector3(px, 0.75f, -2.6f), new Vector3(0.16f, 1.3f, 0.16f), wood);      // the railing's posts
                                mb.Box(new Vector3(px, 0.04f, -4.5f), new Vector3(0.35f, 0.05f, 3.8f), wood * 0.7f);      // the bents, seen going down into the dark
                            }
                            mb.Box(new Vector3(PieceLen / 2, 1.35f, -2.6f), new Vector3(PieceLen, 0.12f, 0.12f), wood);
                        });
                        gorge.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        put("rock_d", R(1.2f, 2.2f), R(2, 20), R(4.5f, 6.5f), R(0, 360), null);      // the far bank's edge
                    }
                    break;
                case "grade":
                    // The climb: banks of rock and pines either side, and a gradient post every so often.
                    put(R(0, 1) < 0.5f ? "rock_e" : "rock_c", R(3, 5), R(0, 22), R(9, 13), R(0, 360), null);
                    put("tree_pine", R(6, 9), R(0, 22), R(12, 18), R(0, 360), null);
                    put(R(0, 1) < 0.5f ? "rock_a" : "rock_c", R(2, 3.5f), R(0, 22), R(-14, -11), R(0, 360), null);
                    if (n % 3 == 0) put("signpost", 2.6f, 4, -3.6f, 0, null);
                    break;
                case "gulch":
                    {
                        // A wide red canyon: banded walls stepped back from the line, and the odd dead stump.
                        var red = new Color(0.82f, 0.44f, 0.32f); var band = new Color(0.95f, 0.66f, 0.46f);
                        Walls(root, n, red, band, 8.5f, 8f, 3f, -7.5f, 1.8f);
                        if (n % 2 == 0) put("stump", R(1, 1.6f), R(0, 22), R(5, 7), R(0, 360), null);
                        if (n % 3 == 1) put("cactus_b", R(1.4f, 2f), R(0, 22), R(-6.5f, -5.5f), R(0, 360), null);
                    }
                    break;
                case "freight":
                    {
                        // The siding: a second track, and the stranded cars on it for the first stretches.
                        var siding = Lineside.Built("Siding", root, mb =>
                        {
                            mb.Flat();
                            var iron = new Color(0.42f, 0.4f, 0.4f); var tie = new Color(0.36f, 0.28f, 0.22f);
                            mb.Box(new Vector3(PieceLen / 2, 0.12f, 6.1f), new Vector3(PieceLen, 0.1f, 0.12f), iron);
                            mb.Box(new Vector3(PieceLen / 2, 0.12f, 7.5f), new Vector3(PieceLen, 0.1f, 0.12f), iron);
                            for (float px = 0.6f; px < PieceLen; px += 1.2f) mb.Box(new Vector3(px, 0.05f, 6.8f), new Vector3(0.3f, 0.06f, 2.2f), tie);
                        });
                        siding.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (n < 4)
                        {
                            string[] cars = { "boxcar", "tankcar", "coalcar", "lumbercar" };
                            var c = Lineside.Along(cars[n % cars.Length], root, 5.4f);
                            c.localPosition = new Vector3(6, 0.3f, 6.8f);
                            var c2 = Lineside.Along(cars[(n + 2) % cars.Length], root, 5.4f);
                            c2.localPosition = new Vector3(18, 0.3f, 6.8f);
                            if (n == 0) { put("crate", 1.1f, 10, 9.4f, 20, null); put("barrel", 1.1f, 12, 9.2f, 0, null); }
                        }
                    }
                    break;
                case "water":
                    if (first)
                    {
                        put("water_tower_c", 13, 12, 6.8f, 0, null);
                        put("barrel", 1.1f, 6, 5.6f, 0, null); put("barrel", 1.1f, 7.2f, 5.9f, 40, null); put("crate", 1.1f, 17, 5.8f, 15, null);
                        var m = Figure("man_2_idle", root, 1.6f); m.localPosition = new Vector3(9, 0.05f, 5.2f); m.localRotation = Quaternion.Euler(0, 200, 0);
                    }
                    else if (n == 1) put("windmill", 12, 8, 14, 20, null);
                    break;
                case "telegraph":
                    if (first)
                    {
                        put("saloon", 7.5f, 10, 10.5f, 180, new Color(0.9f, 0.95f, 1.1f));
                        put("signpost", 2.8f, 2, 5.5f, 10, null); put("flag", 6, 17, 7.5f, 0, new Color(0.7f, 0.85f, 1.3f));
                        var m = Figure("man_4_idle", root, 1.6f); m.localPosition = new Vector3(5, 0.05f, 6); m.localRotation = Quaternion.Euler(0, 210, 0);
                    }
                    put("pole", 7, 12, 5.2f, 0, null);
                    break;
                // ---- the boss's ground ----
                case "boxcanyon":
                    {
                        // Sheer dark walls close in on both sides, torches on them, the Baron's red banners on top.
                        var rock = new Color(0.42f, 0.32f, 0.34f); var band = new Color(0.66f, 0.42f, 0.36f);
                        Walls(root, n, rock, band, 5.4f, 9.5f, 3.2f, -4.8f, 1.6f);
                        if (n % 2 == 1)
                        {
                            var torch = Lineside.Built("Torch", root, mb => { mb.Box(new Vector3(0, 2.6f, 0), new Vector3(0.16f, 1.8f, 0.16f), new Color(0.3f, 0.22f, 0.16f)); mb.Box(new Vector3(0, 3.6f, 0), new Vector3(0.36f, 0.4f, 0.36f), new Color(2.6f, 1.2f, 0.4f)); });
                            torch.transform.localPosition = new Vector3(R(4, 20), 0, 5.2f);
                            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(torch.transform, false); l.transform.localPosition = new Vector3(0, 3.6f, -0.6f);
                            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.25f); l.range = 11; l.intensity = 7; l.shadows = LightShadows.None;
                        }
                        if (n % 3 == 0) { var f = put("flag", 5, R(4, 20), R(9.5f, 11), 0, new Color(1.4f, 0.35f, 0.3f)); f.localPosition += new Vector3(0, 9.5f, 0); }
                        put("rock_d", R(0.8f, 1.4f), R(2, 20), R(4.2f, 4.8f), R(0, 360), rock);
                    }
                    break;
                case "ford":
                    {
                        // The line runs on a low stone causeway; the river spreads out on the near side, white water
                        // round the stones and the raiders' boats drawn up close; the far bank is shingle and dry ground.
                        var water = new Color(0.3f, 0.55f, 0.66f); var deep = new Color(0.2f, 0.4f, 0.52f); var stone = new Color(0.55f, 0.53f, 0.5f);
                        var shingle = new Color(0.72f, 0.66f, 0.55f); var foam = new Color(0.9f, 0.96f, 1f); var hull = new Color(0.42f, 0.3f, 0.2f);
                        var river = Lineside.Built("Ford", root, mb =>
                        {
                            mb.Flat();
                            var up = Vector3.up;
                            mb.FacetSoft(new Vector3(-0.5f, 0.05f, -14), new Vector3(-0.5f, 0.05f, -2.9f), new Vector3(PieceLen + 0.5f, 0.05f, -2.9f), new Vector3(PieceLen + 0.5f, 0.05f, -14), up, up, up, up, deep, water, water, deep);
                            mb.Facet(new Vector3(-0.5f, 0.05f, -70), new Vector3(-0.5f, 0.05f, -14), new Vector3(PieceLen + 0.5f, 0.05f, -14), new Vector3(PieceLen + 0.5f, 0.05f, -70), deep);
                            mb.Facet(new Vector3(-0.5f, 0.04f, 2.8f), new Vector3(-0.5f, 0.04f, 4.6f), new Vector3(PieceLen + 0.5f, 0.04f, 4.6f), new Vector3(PieceLen + 0.5f, 0.04f, 2.8f), shingle);
                            for (float px = 0.6f; px < PieceLen; px += 1.5f)
                            {
                                float j = Jag(n * 31 + (int)(px * 3));
                                mb.Box(new Vector3(px, 0.14f, -2.75f), new Vector3(1.3f, 0.32f + 0.12f * j, 0.5f), stone * (0.85f + 0.2f * j));      // the causeway's edge
                                mb.Box(new Vector3(px + 0.4f, 0.07f, -3.25f - 0.3f * j), new Vector3(0.9f, 0.02f, 0.14f), foam);      // white water on the stones
                            }
                            for (int k = 0; k < 6; k++) mb.Box(new Vector3(R(0, PieceLen), 0.07f, R(-30, -6)), new Vector3(R(1, 2.4f), 0.02f, 0.1f), foam * 0.95f);      // ripples
                            for (int k = 0; k < 5; k++) { float rx = R(0, PieceLen); mb.Box(new Vector3(rx, 0.5f, R(4.2f, 5)), new Vector3(0.08f, 1f, 0.08f), new Color(0.45f, 0.6f, 0.3f)); }      // reeds on the far bank
                            if (n % 2 == 0)
                            {
                                // A raiders' boat drawn up in the shallows.
                                float bx = R(3, 20), bz = R(-9, -6.5f);
                                mb.Box(new Vector3(bx, 0.22f, bz), new Vector3(3.2f, 0.36f, 1.1f), hull);
                                mb.Box(new Vector3(bx, 0.44f, bz), new Vector3(2.6f, 0.08f, 0.8f), hull * 0.7f);
                                mb.Box(new Vector3(bx + 1.9f, 0.3f, bz), new Vector3(0.7f, 0.28f, 0.6f), hull);
                                mb.Box(new Vector3(bx - 0.6f, 0.42f, bz + 0.9f), new Vector3(2.2f, 0.05f, 0.08f), new Color(0.6f, 0.5f, 0.36f));      // an oar
                            }
                        });
                        river.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (n % 2 == 1) put("rock_a", R(1, 1.8f), R(2, 20), R(-12, -5), R(0, 360), new Color(0.5f, 0.52f, 0.52f));      // boulders in the stream
                    }
                    break;
                case "drylake":
                    {
                        // White salt to the horizon, cracked into plates; mesas far off on the far side and the odd
                        // bleached bone.
                        var salt = new Color(0.93f, 0.91f, 0.86f); var crack = new Color(0.78f, 0.74f, 0.68f); var mesa = new Color(0.78f, 0.52f, 0.4f);
                        var flat = Lineside.Built("Salt", root, mb =>
                        {
                            mb.Flat();
                            mb.Facet(new Vector3(-0.5f, 0.03f, -70), new Vector3(-0.5f, 0.03f, -2.7f), new Vector3(PieceLen + 0.5f, 0.03f, -2.7f), new Vector3(PieceLen + 0.5f, 0.03f, -70), salt);
                            mb.Facet(new Vector3(-0.5f, 0.03f, 2.7f), new Vector3(-0.5f, 0.03f, 70), new Vector3(PieceLen + 0.5f, 0.03f, 70), new Vector3(PieceLen + 0.5f, 0.03f, 2.7f), salt);
                            for (int k = 0; k < 26; k++)
                            {
                                float cz = R(0, 1) < 0.5f ? R(-30, -3.2f) : R(3.2f, 34);
                                mb.Box(new Vector3(R(0, PieceLen), 0.04f, cz), new Vector3(R(1.2f, 3.2f), 0.01f, 0.07f), crack);
                                mb.Box(new Vector3(R(0, PieceLen), 0.04f, cz + R(-1, 1)), new Vector3(0.07f, 0.01f, R(1.2f, 3f)), crack);
                            }
                            if (n % 2 == 0)
                            {
                                // A mesa standing on the far horizon, banded and flat topped.
                                float mx = R(2, 20), w = R(8, 14), h = R(6, 10);
                                mb.Box(new Vector3(mx, h / 2, R(44, 52)), new Vector3(w, h, 6), mesa);
                                mb.Box(new Vector3(mx, h * 0.55f, R(43, 44)), new Vector3(w * 0.98f, h * 0.15f, 0.2f), mesa * 1.12f);
                            }
                        });
                        flat.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (n % 3 == 1) put("rock_c", R(0.5f, 0.9f), R(2, 20), R(-10, -5), R(0, 360), new Color(0.95f, 0.93f, 0.88f));
                    }
                    break;
                case "camp":
                    if (first)
                    {
                        put("tent", 3.4f, 8, 9, 200, null); put("tent", 3, 15, 11, 160, null);
                        put("campfire", 0.9f, 11, 7.2f, 0, null); put("log_stack", 1.4f, 3, 8.5f, 30, null);
                        var h = Lineside.Tall("handcar_base", root, 1.2f); h.localPosition = new Vector3(18, 0.25f, 5.8f);
                        for (int k = 0; k < 3; k++) { var m = Figure("man_" + (k + 1) + "_idle", root, 1.6f); m.localPosition = new Vector3(6 + k * 3.5f, 0.05f, 6.2f + (k % 2) * 1.2f); m.localRotation = Quaternion.Euler(0, 190 + k * 30, 0); }
                    }
                    break;
            }
        }

        /// <summary>Rock walls either side of the line, unbroken from one stretch to the next: a high jagged face on the
        /// far side (rising from z = farZ), a low bank on the near side (from z = nearZ) so the train stays in view.
        /// The top of the far face is painted in the band colour, for strata.</summary>
        static void Walls(Transform root, int n, Color rock, Color band, float farZ, float farH, float farJag, float nearZ, float nearH)
        {
            var lit = Color.Lerp(band, Color.white, 0.12f); var dark = rock * 0.62f; dark.a = 1;
            var walls = Lineside.Built("Walls", root, mb =>
            {
                mb.Flat();
                const int seg = 6; float step = PieceLen / seg;
                for (int k = 0; k < seg; k++)
                {
                    int g0 = n * seg + k, g1 = g0 + 1;      // the heights belong to the line, so the pieces meet
                    float x0 = k * step - 0.02f, x1 = (k + 1) * step + 0.02f;
                    float f0 = farH + farJag * Jag(g0), f1 = farH + farJag * Jag(g1);
                    float b0 = farZ + 2.6f + 1.2f * Jag(g0 + 77), b1 = farZ + 2.6f + 1.2f * Jag(g1 + 77);
                    float m0 = f0 * 0.55f, m1 = f1 * 0.55f;      // a ledge part way up: two bands of rock
                    mb.Facet(new Vector3(x0, 0, farZ), new Vector3(x0, m0, farZ + (b0 - farZ) * 0.5f), new Vector3(x1, m1, farZ + (b1 - farZ) * 0.5f), new Vector3(x1, 0, farZ), dark);
                    mb.Facet(new Vector3(x0, m0, farZ + (b0 - farZ) * 0.5f), new Vector3(x0, f0, b0), new Vector3(x1, f1, b1), new Vector3(x1, m1, farZ + (b1 - farZ) * 0.5f), Color.Lerp(dark, band, 0.35f));
                    mb.Facet(new Vector3(x0, f0, b0), new Vector3(x0, f0 + 0.6f, 40), new Vector3(x1, f1 + 0.6f, 40), new Vector3(x1, f1, b1), lit);
                    float n0 = nearH * (0.7f + 0.6f * Jag(g0 + 311)), n1 = nearH * (0.7f + 0.6f * Jag(g1 + 311));
                    mb.Facet(new Vector3(x0, 0, nearZ), new Vector3(x1, 0, nearZ), new Vector3(x1, n1, nearZ - 2), new Vector3(x0, n0, nearZ - 2), rock);
                    mb.Facet(new Vector3(x0, n0, nearZ - 2), new Vector3(x1, n1, nearZ - 2), new Vector3(x1, n1 + 0.3f, -40), new Vector3(x0, n0 + 0.3f, -40), Color.Lerp(rock, band, 0.5f));
                }
            });
            walls.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }

        /// <summary>A jagged height, 0 .. 1, for a point along the line.</summary>
        static float Jag(int i) { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFF) / 65535f; }

        // ---- the boiler's show ----

        /// <summary>The safety valve lifts: a white jet of steam straight up from the engine.</summary>
        public void VentFx()
        {
            if (_cars.Count == 0) return;
            var at = _cars[0].Root.position + new Vector3(-0.8f, 3.6f, 0);
            for (int i = 0; i < 14; i++) Cinders.Smoke(at + Random.insideUnitSphere * 0.3f, new Color(1f, 1f, 1f, 0.85f), Random.Range(0.8f, 1.6f), new Vector3(Random.Range(-1f, 1f), Random.Range(10f, 16f), Random.Range(-1f, 1f)));
        }

        /// <summary>A shovel of coal: the stack throws flames on a perfect one, a sooty puff on a clinker.</summary>
        public void StokeFx(Shovel q)
        {
            if (_cars.Count == 0) return;
            var stack = _cars[0].Root.position + new Vector3(1.9f, 3.9f, 0);
            if (q == Shovel.Perfect) for (int i = 0; i < 6; i++) Cinders.Flame(stack + Random.insideUnitSphere * 0.2f, new Vector3(-_speed * 0.3f, Random.Range(4f, 7f), 0));
            var c = q == Shovel.Clinker ? new Color(0.12f, 0.1f, 0.1f, 0.85f) : new Color(0.3f, 0.28f, 0.28f, 0.7f);
            for (int i = 0; i < (q == Shovel.Clinker ? 6 : 3); i++) Cinders.Smoke(stack, c, Random.Range(1.2f, 1.8f), new Vector3(-_speed * 0.6f, Random.Range(5f, 8f), Random.Range(-0.5f, 0.5f)));
        }

        /// <summary>The stack smokes harder with the steam up and harder still on the climb.</summary>
        float SmokeRate { get { var s = S; if (s == null || s.Run == null) return 1; return 1 + (float)s.SteamUp * 0.8f + (s.FullSteam ? 0.8f : 0) + (s.OnBranch != null && s.OnBranch.Id == "grade" ? 0.6f : 0); } }
    }
}
