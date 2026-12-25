using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Draws the run: the train standing at the origin while the country scrolls past it, a weapon on every wagon that
    /// turns to its target, the raiders, and every shot, shell and burst the simulation reports.
    /// </summary>
    public sealed partial class Consist : MonoBehaviour
    {
        public static Consist Instance { get; private set; }
        /// <summary>The running speed, for things that animate with the fight.</summary>
        public static float Pace = 1;
        /// <summary>A theme being tried on at the depot (null: the one in use).</summary>
        public static string PreviewSkin;
        static string SkinNow { get { return PreviewSkin ?? (S != null ? S.State.skin : ""); } }
        static SkinDef ThemeNow { get { return Roster.Skin(SkinNow) ?? Roster.Skins[0]; } }

        static Railroad S { get { return IroncladGame.Rules; } }

        sealed class Theme
        {
            public Color Ground, Patch, Bed, Fog;
            public string[] Near, Far;      // small things in the fight, big things beyond it
            public float Hue;               // turns the plants' colours
            public Color Rock = new Color(0.62f, 0.62f, 0.62f);      // the stones are pale: each line paints them its own colour
            public Color Plant = Color.white;                         // grass and bushes, warmed to sit in the line's own ground
            public string Cover; public int CoverCount;               // ground cover drawn instanced: thick grass on the green lines
            public Color Kick = new Color(0.78f, 0.7f, 0.52f, 0.35f);  // what the wheels throw up: dust, red earth, snow, salt
            public float KickRate = 1;
        }

        static readonly Theme[] Themes =
        {
            new Theme { Ground = Paints.Hex(0x93A857), Patch = Paints.Hex(0xA7AE62), Bed = Paints.Hex(0x8C7B62), Fog = Paints.Hex(0xE3D6B4), Plant = new Color(1.35f, 1.0f, 0.5f), Cover = "grass", CoverCount = 1500, Kick = new Color(0.74f, 0.66f, 0.48f, 0.3f), KickRate = 0.7f, Near = new[] { "grass", "grass", "flowers", "rock_d", "bush" }, Far = new[] { "tree_oak", "tree_a", "rock_a", "bush", "windmill", "fence", "log_stack" } },
            new Theme { Ground = Paints.Hex(0xC9774A), Patch = Paints.Hex(0xB5633C), Bed = Paints.Hex(0x7E5A48), Fog = Paints.Hex(0xE8B98C), Rock = new Color(0.78f, 0.42f, 0.3f), Cover = "rock_b", CoverCount = 1100, Kick = new Color(0.82f, 0.48f, 0.32f, 0.42f), Near = new[] { "rock_d", "rock_b", "cactus_b", "stump" }, Far = new[] { "cactus_a", "cactus_a", "rock_c", "rock_e", "rock_c", "cactus_b", "cliff", "cliff" } },
            new Theme { Ground = Paints.Hex(0xE9EEF2), Patch = Paints.Hex(0xD3DEE6), Bed = Paints.Hex(0x7A7F88), Fog = Paints.Hex(0xDCE6EE), Rock = new Color(0.8f, 0.86f, 0.95f), Cover = "rock_b", CoverCount = 700, Kick = new Color(0.97f, 0.98f, 1f, 0.75f), KickRate = 1.8f, Near = new[] { "rock_d", "stump", "rock_b" }, Far = new[] { "tree_pine", "tree_pine_b", "tree_pine", "rock_c", "tree_pine_b", "log_stack" } },
            new Theme { Ground = Paints.Hex(0xE6DCC6), Patch = Paints.Hex(0xD6C8AC), Bed = Paints.Hex(0x9A8C78), Fog = Paints.Hex(0xF0E8D8), Rock = new Color(0.86f, 0.8f, 0.68f), Cover = "rock_b", CoverCount = 600, Kick = new Color(0.96f, 0.94f, 0.88f, 0.45f), KickRate = 1.2f, Near = new[] { "rock_d", "rock_b" }, Far = new[] { "rock_c", "rock_a", "cactus_a", "stump" } },
            new Theme { Ground = Paints.Hex(0x6E5A5A), Patch = Paints.Hex(0x5C4A4C), Bed = Paints.Hex(0x4A4044), Fog = Paints.Hex(0x8A7478), Rock = new Color(0.36f, 0.3f, 0.33f), Cover = "rock_b", CoverCount = 1100, Kick = new Color(0.42f, 0.37f, 0.37f, 0.45f), Near = new[] { "rock_d", "rock_b", "stump" }, Far = new[] { "rock_c", "rock_e", "rock_c", "rock_e", "rock_a", "cliff", "cliff" } },
        };

        /// <summary>Christmas: the country lies under snow (1-26 December by the phone's date).</summary>
        static bool Winter { get { return S != null && S.YuleSeason; } }

        /// <summary>A line's look, under snow at Christmas (the High Pass is snowy already).</summary>
        static Theme Look(int theme)
        {
            var t = Themes[theme];
            if (!Winter || t.Ground.b > 0.9f) return t;
            var snow = new Color(0.94f, 0.96f, 0.99f); var shade = new Color(0.8f, 0.86f, 0.94f);
            var near = new List<string>(t.Near); near.RemoveAll(n => n == "flowers" || n.StartsWith("cactus")); if (near.Count == 0) near.Add("rock_d");
            var far = new List<string>(t.Far); far.Add("tree_pine"); far.Add("tree_pine_b");
            return new Theme
            {
                Ground = Color.Lerp(t.Ground, snow, 0.9f), Patch = Color.Lerp(t.Patch, shade, 0.85f), Bed = Color.Lerp(t.Bed, new Color(0.62f, 0.64f, 0.7f), 0.4f),
                Fog = Color.Lerp(t.Fog, new Color(0.86f, 0.9f, 0.96f), 0.75f), Rock = Color.Lerp(t.Rock, snow, 0.4f), Hue = t.Hue,
                Plant = Color.Lerp(t.Plant, new Color(1.05f, 1.12f, 1.2f), 0.8f), Cover = t.Cover, CoverCount = t.CoverCount / 2,
                Kick = new Color(0.97f, 0.98f, 1f, 0.72f), KickRate = 1.7f, Near = near.ToArray(), Far = far.ToArray(),
            };
        }

        float _flakeDebt;

        /// <summary>Snow falling all round the view, drifting back past the train as it runs.</summary>
        void Snowfall(float dt)
        {
            if (!Winter) return;
            var cam = Camera.main; if (cam == null) return;
            var look = cam.transform.position + cam.transform.forward * 45f;
            _flakeDebt += dt * 150f;
            for (; _flakeDebt >= 1; _flakeDebt--)
            {
                var at = new Vector3(look.x + Random.Range(-70f, 70f), Random.Range(14f, 30f), look.z + Random.Range(-45f, 45f));
                var v = new Vector3(Random.Range(-0.8f, 0.8f) - _speed * 0.55f, Random.Range(-3.6f, -2.2f), Random.Range(-0.6f, 0.6f));
                Cinders.Flake(at, v, Random.Range(0.16f, 0.34f), 8f);
            }
        }

        static readonly Color[] Bulbs = { new Color(1f, 0.22f, 0.18f, 0), new Color(1f, 0.78f, 0.25f, 0), new Color(0.3f, 0.95f, 0.4f, 0), new Color(0.35f, 0.6f, 1f, 0), new Color(1f, 0.95f, 0.85f, 0) };

        /// <summary>Christmas lights along the top of a car (alpha 0: lamps that light after dusk), and with the
        /// Candlelight livery a lantern on a post at each corner.</summary>
        void Garland(CarView v, bool lanterns)
        {
            if (v.Body == null) return;
            var rends = v.Body.GetComponentsInChildren<Renderer>(); if (rends.Length == 0) return;
            var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
            Vector3 lo = v.Root.InverseTransformPoint(b.min), hi = v.Root.InverseTransformPoint(b.max);
            float x0 = Mathf.Min(lo.x, hi.x) + 0.35f, x1 = Mathf.Max(lo.x, hi.x) - 0.35f, top = Mathf.Max(lo.y, hi.y), half = Mathf.Max(Mathf.Abs(lo.z), Mathf.Abs(hi.z));
            top = Mathf.Min(top, 2.2f);      // over a gun the lights run along the deck's rail, not the barrel
            var wire = new Color(0.12f, 0.16f, 0.1f);
            Lineside.Built("Garland", v.Root, mb =>
            {
                mb.Flat();
                foreach (float side in new[] { -1f, 1f })
                {
                    const int n = 8;
                    float z = side * (half + 0.04f);
                    for (int i = 0; i < n; i++)
                    {
                        float a = (float)i / (n - 1), sag = 0.18f * Mathf.Sin(a * Mathf.PI * 3.5f) * Mathf.Sin(a * Mathf.PI * 3.5f);
                        var at = new Vector3(Mathf.Lerp(x0, x1, a), top - 0.08f - sag, z);
                        mb.Box(at + Vector3.up * 0.09f, new Vector3(0.1f, 0.05f, 0.1f), wire);
                        mb.Box(at, new Vector3(0.24f, 0.26f, 0.24f), Bulbs[(i + (side > 0 ? 2 : 0)) % Bulbs.Length]);
                    }
                    mb.Box(new Vector3((x0 + x1) * 0.5f, top - 0.02f, z), new Vector3(x1 - x0, 0.035f, 0.035f), wire);
                }
                if (!lanterns) return;
                var post = new Color(0.16f, 0.12f, 0.1f); var brass = new Color(0.85f, 0.66f, 0.3f); var flame = new Color(1f, 0.72f, 0.32f, 0);
                // Two lanterns a wagon, at opposite corners, each a brass-capped glass box on a short iron post.
                foreach (var (sx, side) in new[] { (x0 - 0.1f, 1f), (x1 + 0.1f, -1f) })
                {
                    float z = side * (half + 0.12f);
                    mb.Box(new Vector3(sx, top + 0.28f, z), new Vector3(0.1f, 0.7f, 0.1f), post);
                    mb.Box(new Vector3(sx, top + 0.84f, z), new Vector3(0.5f, 0.56f, 0.5f), flame);
                    mb.Box(new Vector3(sx, top + 1.16f, z), new Vector3(0.6f, 0.1f, 0.6f), brass);
                    mb.Box(new Vector3(sx, top + 0.53f, z), new Vector3(0.56f, 0.08f, 0.56f), brass);
                }
            });
        }

        /// <summary>Today's present on the engine, red with a gold ribbon, until it is delivered at mile 5.</summary>
        Transform _present;
        void Present(CarView engine)
        {
            var red = new Color(0.85f, 0.12f, 0.12f); var gold = new Color(1f, 0.8f, 0.25f);
            var rends = engine.Body != null ? engine.Body.GetComponentsInChildren<Renderer>() : new Renderer[0];
            float top = 2.4f;
            if (rends.Length > 0) { var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds); top = Mathf.Min(engine.Root.InverseTransformPoint(b.max).y, 3.2f); }
            _present = Lineside.Built("Present", engine.Root, mb =>
            {
                mb.Flat();
                mb.Box(new Vector3(0, 0.45f, 0), new Vector3(1.1f, 0.9f, 1.1f), red);
                mb.Box(new Vector3(0, 0.45f, 0), new Vector3(1.14f, 0.94f, 0.22f), gold);
                mb.Box(new Vector3(0, 0.45f, 0), new Vector3(0.22f, 0.94f, 1.14f), gold);
                mb.Box(new Vector3(-0.18f, 1.02f, 0), new Vector3(0.34f, 0.22f, 0.12f), gold);
                mb.Box(new Vector3(0.18f, 1.02f, 0), new Vector3(0.34f, 0.22f, 0.12f), gold);
            }).transform;
            _present.localPosition = new Vector3(-1.4f, top - 0.15f, 0);
        }

        const float Span = 170;         // the country is drawn this far either side of the engine
        const float Cruise = 13;        // metres a second at running speed 1

        Transform _country, _rails, _train, _foes, _fx, _station, _ground; float _groundAt, _cloudAt, _travel;
        readonly List<Transform> _props = new List<Transform>();
        readonly List<Transform> _railBits = new List<Transform>();
        float _railLen = 6, _railAt, _speed, _stationX = float.NaN;
        int _theme = -1;
        Color _kick; float _kickRate = 1;
        string _trainKey;
        Railroad _sim;

        sealed class CarView
        {
            public Transform Root, Gun, Body; public Vector3 Muzzle; public float Flash, Hurt, GunYaw; public bool Out; public Renderer[] Rends; public float AimOffset; public Light Lamp;
            public float Lean;          // a knocked-out wagon sags to one side
            public float Kick, Dip, Pulse, GunScale = 1;     // a cannon's recoil, a mortar's dip, the supply car's beat, a heavier gun
            public Vector3 GunBase; public string Type;
            public Transform Scorch1, Scorch2; public double LastPlate = -1;
        }
        readonly List<CarView> _cars = new List<CarView>();

        sealed class FoeView
        {
            public Transform Root, Bar, Spread, Body; public Vector3 At; public float Bob, Seen, Punch, Size = 1, Lunge; public double LastCooldown; public EnemyState E; public float Height; public Strider[] Striders;
            public Quaternion Turn = Quaternion.identity;      // where it faces; a tumble is drawn over it
            public float Tumble, TumbleSide = 1;                // the whistle bowls it over: 1 .. 0 through the roll
            public Transform Shadow, Threat, Shield, Elite; public float Foot = 3, HealAt;
        }

        sealed class Tele { public Transform Ring, Spread; public float Life, Max, Size; public int Car; }
        readonly List<Tele> _teles = new List<Tele>();

        sealed class Landmark { public Transform T; public float X, Half; public bool River; public List<Vector3> Fires = new List<Vector3>(); }
        readonly List<Landmark> _landmarks = new List<Landmark>();
        int _landMile = -1;
        readonly Dictionary<int, FoeView> _foeViews = new Dictionary<int, FoeView>();
        readonly List<int> _gone = new List<int>();

        public static Consist Create(Transform parent)
        {
            var go = new GameObject("Consist");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<Consist>();
            Instance.Build();
            return Instance;
        }

        void Build()
        {
            _country = new GameObject("Country").transform; _country.SetParent(transform, false);
            _rails = new GameObject("Rails").transform; _rails.SetParent(transform, false);
            _train = new GameObject("Train").transform; _train.SetParent(transform, false);
            _foes = new GameObject("Raiders").transform; _foes.SetParent(transform, false);
            _fx = new GameObject("Fx").transform; _fx.SetParent(transform, false);
            Cinders.Init(_fx);
            _sim = S;
            _sim.Fired += OnFired; _sim.Fell += OnFell; _sim.Burst += OnBurst; _sim.Struck += OnStruck; _sim.Hit += OnHit; _sim.RunOver += OnRunOver; _sim.MileDone += OnMile;
            _sim.Warning += OnWarning; _sim.Spoiled += OnSpoiled; _sim.PresentDelivered += OnPresent;
            BuildRails();
            PostAll(true);
        }

        void OnDestroy()
        {
            if (_sim != null) { _sim.Fired -= OnFired; _sim.Fell -= OnFell; _sim.Burst -= OnBurst; _sim.Struck -= OnStruck; _sim.Hit -= OnHit; _sim.RunOver -= OnRunOver; _sim.MileDone -= OnMile; _sim.Warning -= OnWarning; _sim.Spoiled -= OnSpoiled; _sim.PresentDelivered -= OnPresent; }
            if (Instance == this) Instance = null;
        }

        // ---- the country ----

        void BuildCountry(int theme)
        {
            _theme = theme;
            for (int i = _country.childCount - 1; i >= 0; i--) Destroy(_country.GetChild(i).gameObject);
            if (_ground != null) Destroy(_ground.gameObject);
            _props.Clear();
            ClearBranch();
            foreach (var l in _landmarks) if (l.T != null) Destroy(l.T.gameObject);
            _landmarks.Clear();
            var t = Look(theme);
            // The ground: a wide sheet whose colour wanders smoothly (a colour at every corner, no squares), the same
            // again every Span * 2 so it can roll past for ever. Along the line the grass gives way to a worn verge.
            float period = Span * 2;
            var verge = Color.Lerp(t.Bed, t.Ground, 0.5f);
            var deep = t.Ground * 0.84f; deep.a = 1;
            System.Func<float, float, Color> tint = (x, z) =>
            {
                float u = x / period * Mathf.PI * 2;
                float n = Mathf.Sin(u * 3 + z * 0.045f) * 0.5f + Mathf.Sin(u * 7 - z * 0.11f + 1.3f) * 0.3f + Mathf.Sin(u * 13 + z * 0.23f + 4f) * 0.2f;
                float big = Mathf.Sin(u * 2 - z * 0.021f + 2.1f) * 0.6f + Mathf.Sin(u * 5 + z * 0.037f + 0.4f) * 0.4f;
                var c = Color.Lerp(t.Ground, t.Patch, Mathf.Clamp01(0.5f + n * 0.75f));
                c = Color.Lerp(c, deep, Mathf.Clamp01(big * 0.9f) * 0.8f);
                float worn = Mathf.InverseLerp(6.5f, 3.4f, Mathf.Abs(z)) * (0.75f + 0.25f * Mathf.Sin(u * 23 + z * 0.9f));
                return Color.Lerp(c, verge, Mathf.Clamp01(worn));
            };
            _ground = Lineside.Built("Ground", transform, mb =>
            {
                mb.Flat();
                const float cell = 5f; int nx = Mathf.CeilToInt(period * 2 / cell), nz = 84;
                for (int ix = 0; ix < nx; ix++)
                    for (int iz = 0; iz < nz; iz++)
                    {
                        float x0 = -period + ix * cell, z0 = -160 + iz * cell, x1 = x0 + cell, z1 = z0 + cell;
                        mb.FacetSoft(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0),
                            Vector3.up, Vector3.up, Vector3.up, Vector3.up, tint(x0, z0), tint(x0, z1), tint(x1, z1), tint(x1, z0));
                    }
            }).transform;
            _ground.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _groundAt = 0;
            // The ballast: a low bank of stone the sleepers sit on, sloping down to the verge.
            var bed = Lineside.Built("Bed", _country, mb =>
            {
                mb.Flat();
                var top = t.Bed; var side = t.Bed * 0.82f; side.a = 1;
                const float L = 700, hw = 2.4f, bw = 3.6f, h = 0.2f;
                mb.Facet(new Vector3(-L, h, -hw), new Vector3(-L, h, hw), new Vector3(L, h, hw), new Vector3(L, h, -hw), top);
                mb.Facet(new Vector3(-L, 0.01f, bw), new Vector3(L, 0.01f, bw), new Vector3(L, h, hw), new Vector3(-L, h, hw), side);
                mb.Facet(new Vector3(-L, h, -hw), new Vector3(L, h, -hw), new Vector3(L, 0.01f, -bw), new Vector3(-L, 0.01f, -bw), side);
            });
            bed.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Daylight.FogBase = t.Fog;
            _kick = t.Kick; _kickRate = t.KickRate;

            var rnd = new System.Random(theme * 977 + 5);
            System.Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
            // Worn patches of ground, flat on the earth.
            for (int i = 0; i < 0; i++)
            {
                float w = R(8, 26), l = R(5, 16);
                var p = Lineside.Built("Patch", _country, mb => { mb.Flat(); mb.Drum(Vector3.zero, new Vector3(0, 0.03f, 0), 1, 1, 14, t.Patch); });
                p.transform.localScale = new Vector3(w, 1, l);
                p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Pin(p.transform, R(-Span, Span), R(6, 120) * (rnd.Next(2) == 0 ? -1 : 1), R(0, 360));
            }
            // Ground cover drawn instanced (one call per thousand), thickest near the line: grass tufts on the prairie, pebbles on the dry lines.
            _cover.Clear(); _coverMesh = null;
            if (!string.IsNullOrEmpty(t.Cover))
            {
                _coverMesh = Resources.Load<Mesh>("Models/" + t.Cover);
                if (_coverMesh != null)
                {
                    bool stones = t.Cover.StartsWith("rock");
                    _coverMat = Paints.Dye(stones ? t.Rock : t.Plant);
                    var b = _coverMesh.bounds;
                    _coverPivot = Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
                    float unit = 1f / Mathf.Max(0.0001f, b.size.y);
                    for (int i = 0; i < t.CoverCount; i++)
                    {
                        // Only where the camera looks (about 30 m either side of the line): past that it was never seen.
                        float z = (3.9f + 30f * Mathf.Pow(R(0, 1), 1.5f)) * (rnd.Next(2) == 0 ? -1 : 1);
                        _cover.Add(new Tuft { X = R(-Span, Span), Z = z, Turn = Quaternion.Euler(0, R(0, 360), 0), Size = (stones ? R(0.12f, 0.4f) : R(0.45f, 1.05f)) * unit });      // pebbles on the dry lines
                    }
                }
            }
            // The telegraph line beside the track: a pole every so often, two wires sagging between them.
            {
                const int poles = 14; float gap = Span * 2 / poles, h = 6.6f;
                var wire = new Color(0.16f, 0.14f, 0.13f);
                for (int i = 0; i < poles; i++)
                {
                    var p = Lineside.Tall("pole", _country, h, new Color(0.62f, 0.48f, 0.36f));
                    var w = Lineside.Built("Wires", p, mb =>
                    {
                        mb.Flat();
                        foreach (float side in new[] { -PoleArm, PoleArm })
                        {
                            const int seg = 8;
                            for (int k = 0; k < seg; k++)
                            {
                                float a = (float)k / seg, b = (float)(k + 1) / seg;
                                float ya = h * PoleTop - 0.55f * 4 * a * (1 - a), yb = h * PoleTop - 0.55f * 4 * b * (1 - b);
                                var pa = new Vector3(a * gap, ya, side); var pb = new Vector3(b * gap, yb, side);
                                mb.Facet(pa + Vector3.down * 0.03f, pa + Vector3.up * 0.03f, pb + Vector3.up * 0.03f, pb + Vector3.down * 0.03f, wire);
                                mb.Facet(pb + Vector3.down * 0.03f, pb + Vector3.up * 0.03f, pa + Vector3.up * 0.03f, pa + Vector3.down * 0.03f, wire);
                            }
                        }
                    });
                    w.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Pin(p, -Span + i * gap, 6.8f, 0);
                }
            }
            // Small things where the fight is, big things beyond it.
            for (int i = 0; i < 300; i++)
            {
                string id = t.Near[rnd.Next(t.Near.Length)];
                var p = id.StartsWith("rock") ? Lineside.Tall(id, _country, R(0.5f, 1.3f), t.Rock) : Plantish(id) ? Lineside.Tall(id, _country, R(0.5f, 1.3f), t.Plant) : Lineside.Tall(id, _country, R(0.5f, 1.3f));
                // Thicker by the line, thinning out into the open.
                float z = i % 3 == 0 ? R(4.2f, 12) : R(5, 32);
                Pin(p, R(-Span, Span), z * (rnd.Next(2) == 0 ? -1 : 1), R(0, 360));
            }
            for (int i = 0; i < 70; i++)
            {
                string id = t.Far[rnd.Next(t.Far.Length)];
                float h = id.StartsWith("tree") ? R(7, 12) : id == "windmill" ? 13 : id == "cliff" ? R(9, 17) : id == "rock_c" || id == "rock_e" ? R(5, 13) : id.StartsWith("cactus") ? R(4, 7) : R(2.5f, 6);
                var p = id.StartsWith("rock") ? Lineside.Tall(id, _country, h, t.Rock) : Plantish(id) ? Lineside.Tall(id, _country, h, t.Plant) : Lineside.Tall(id, _country, h);
                // A wall of tall things along the top of the view, just behind where the far bank's raiders ride in (the
                // camera sees about 33 m across the line); none on the camera's side, where they would hide the fight.
                float z = R(31, 46);
                Pin(p, R(-Span, Span), z, R(0, 360));
            }
        }

        struct Tuft { public float X, Z, Size; public Quaternion Turn; }
        readonly List<Tuft> _cover = new List<Tuft>();
        Mesh _coverMesh; Material _coverMat; Matrix4x4 _coverPivot;
        readonly Matrix4x4[] _coverBatch = new Matrix4x4[1023];

        /// <summary>Draws the ground cover where the country has rolled to.</summary>
        void DrawCover()
        {
            if (_coverMesh == null || _cover.Count == 0) return;
            var world = transform.localToWorldMatrix;
            bool station = _station != null && !float.IsNaN(_stationX);
            int n = 0;
            for (int i = 0; i < _cover.Count; i++)
            {
                var c = _cover[i];
                float x = Mathf.Repeat(c.X - _travel + Span, Span * 2) - Span;
                if (x < -80 || x > 70) continue;      // only what the camera can see (it looks a little behind the engine)
                if (station && c.Z > 3.5f && c.Z < 22 && Mathf.Abs(x - _stationX) < 26) continue;      // not through the platform or the saloon
                bool under = false;
                foreach (var l in _landmarks) if (Mathf.Abs(x - l.X) < l.Half && (l.River || c.Z > 6.5f)) { under = true; break; }
                if (under || Cleared(x, c.Z)) continue;      // nor through a landmark's buildings, or growing in its river or a gorge
                _coverBatch[n++] = world * Matrix4x4.TRS(new Vector3(x, 0, c.Z), c.Turn, Vector3.one * c.Size) * _coverPivot;
                if (n == _coverBatch.Length)
                {
                    Graphics.DrawMeshInstanced(_coverMesh, 0, _coverMat, _coverBatch, n, null, UnityEngine.Rendering.ShadowCastingMode.Off, true, gameObject.layer);
                    n = 0;
                }
            }
            if (n > 0) Graphics.DrawMeshInstanced(_coverMesh, 0, _coverMat, _coverBatch, n, null, UnityEngine.Rendering.ShadowCastingMode.Off, true, gameObject.layer);
        }

        static bool Plantish(string id) { return id == "grass" || id == "bush" || id.StartsWith("tree"); }

        public static float PoleTop = 0.93f, PoleArm = 0.7f;      // where the wires meet the pole (share of its height; metres either side)

        void Pin(Transform p, float x, float z, float yaw)
        {
            p.localPosition = new Vector3(x, p.localPosition.y, z);
            p.localRotation = Quaternion.Euler(0, yaw, 0);
            _props.Add(p);
        }

        void BuildRails()
        {
            for (float x = -Span; x <= Span + _railLen; x += _railLen)
            {
                var r = Lineside.Along("rail", _rails, _railLen);
                r.localPosition = new Vector3(x, 0.2f, 0);
                _railBits.Add(r);
            }
        }

        void Scroll(float metres)
        {
            if (metres == 0) return;
            foreach (var p in _props)
            {
                var v = p.localPosition; v.x -= metres;
                if (v.x < -Span) v.x += Span * 2; else if (v.x > Span) v.x -= Span * 2;
                p.localPosition = v;
                bool show = !Cleared(v.x, v.z);
                if (p.gameObject.activeSelf != show) p.gameObject.SetActive(show);
            }
            _groundAt = Mathf.Repeat(_groundAt + metres, Span * 2);
            _travel = Mathf.Repeat(_travel + metres, Span * 2);
            _cloudAt = Mathf.Repeat(_cloudAt + metres, 100000f); Shader.SetGlobalFloat("_CloudScroll", _cloudAt);
            if (_ground != null) _ground.localPosition = new Vector3(-_groundAt + Span, 0, 0);
            _railAt = Mathf.Repeat(_railAt + metres, _railLen);
            ScrollBranch(metres);
            for (int i = 0; i < _railBits.Count; i++) _railBits[i].localPosition = new Vector3(-Span + i * _railLen - _railAt, 0.2f, 0);
            if (_bestPost != null && !_bestPinned)
            {
                _bestX -= metres;
                _bestPost.localPosition = new Vector3(_bestX, 0, BestZ);
            }
            for (int i = _landmarks.Count - 1; i >= 0; i--)
            {
                var l = _landmarks[i];
                l.X -= metres; l.T.localPosition = new Vector3(l.X, 0, 0);
                if (l.X < -Span - 40) { Destroy(l.T.gameObject); _landmarks.RemoveAt(i); }
            }
            if (_station != null)
            {
                _stationX -= metres;
                _station.localPosition = new Vector3(_stationX, 0, 0);
                if (_stationX < -Span - 40) { Destroy(_station.gameObject); _station = null; _stationX = float.NaN; }
            }
        }

        // ---- the best so far ----

        const float BestZ = -3.8f;      // on the camera's side of the line, where it can be read
        Transform _bestPost; float _bestX; bool _bestPinned, _bestPassed;

        /// <summary>
        /// A post beside the line where the best run on this line got to (the end of its furthest mile). On that mile it
        /// comes toward the train as the mile runs out and waits at the engine's nose until the mile is won; then it
        /// rolls past and the train is further than ever.
        /// </summary>
        void BestPost(RunState r)
        {
            bool want = r != null && r.startBest > 0 && r.mile == r.startBest && r.phase == (int)Stage.Rolling;
            if (want)
            {
                float x = 3.2f + Mathf.Max(0, (float)(S.MileLength - r.mileTime)) * Cruise * Grade;
                if (_bestPost == null)
                {
                    if (x > Span - 10) { _bestPinned = false; return; }
                    _bestPost = new GameObject("BestPost").transform; _bestPost.SetParent(transform, false);
                    Lineside.Tall("flag", _bestPost, 6.5f, new Color(1.35f, 1.05f, 0.35f));
                    _bestPassed = false;
                }
                if (!_bestPinned) _bestPassed = false;      // set off again (a new run, or back on the rails)
                _bestPinned = true; _bestX = x;
                _bestPost.localPosition = new Vector3(_bestX, 0, BestZ);
            }
            else _bestPinned = false;
            if (_bestPost != null && r == null) { Destroy(_bestPost.gameObject); _bestPost = null; }
            if (_bestPost != null && !_bestPinned && _bestX < -Span) { Destroy(_bestPost.gameObject); _bestPost = null; }
            if (_bestPost != null && !_bestPassed && _bestX < 0 && Cab.Instance != null)
            {
                _bestPassed = true;
                Cab.Instance.Pop(_cars.Count > 0 ? _cars[_cars.Count / 2].Root.position + Vector3.up * 4 : Vector3.up * 4, "PAST YOUR BEST", new Color(1f, 0.82f, 0.3f), 48, 1.8f);
                Calliope.Play("star", 0.7f);
            }
            if (Cab.Instance != null) Cab.Instance.Marker(_bestPost != null && r != null ? (Vector3?)(_bestPost.position + Vector3.up * 7.2f) : null, r != null ? "YOUR BEST\n<size=26>MILE " + r.startBest + "</size>" : null);
        }

        // ---- the station ----

        void BuildStation(float x)
        {
            if (_station != null) Destroy(_station.gameObject);
            _station = new GameObject("Station").transform; _station.SetParent(transform, false);
            _stationX = x; _station.localPosition = new Vector3(x, 0, 0);
            var wood = Paints.Hex(0xA9825A);
            var plat = Lineside.Built("Platform", _station, mb => { mb.Flat(); mb.Box(new Vector3(0, 0.45f, 8.2f), new Vector3(46, 0.9f, 7), wood, Paints.Hex(0xC7A277)); });
            var saloon = Lineside.Tall("saloon", _station, 11); saloon.localPosition = new Vector3(4, 0.9f, 15.5f); saloon.localRotation = Quaternion.Euler(0, 180, 0);
            var tower = Lineside.Tall("water_tower_c", _station, 12); tower.localPosition = new Vector3(-17, 0, 14);
            var tent = Lineside.Tall("tent", _station, 3.2f); tent.localPosition = new Vector3(19, 0, 16); tent.localRotation = Quaternion.Euler(0, 200, 0);
            for (int i = 0; i < 5; i++) { var b = Lineside.Tall(i % 2 == 0 ? "barrel" : "crate", _station, 1.1f); b.localPosition = new Vector3(-9 + i * 1.5f, 0.9f, 6.2f + (i % 3) * 0.5f); }
            var flag = Lineside.Tall("flag", _station, 6); flag.localPosition = new Vector3(21, 0.9f, 6.5f);
            _stationSkin = SkinNow;
            if (S == null || S.Run != null) return;
            // At the depot: bunting in the train's colours, and the depot as it has grown.
            var th = ThemeNow; var banner = new Color((float)th.FR, (float)th.FG, (float)th.FB);
            for (int i = 0; i < 5; i++) { var b = Lineside.Tall("flag", _station, 2.6f, banner); b.localPosition = new Vector3(-20 + i * 9, 0.9f, 5.1f); }
            var look = S.Depot;
            string[] old = { "loco_b", "loco", "loco_c", "loco_b" };
            for (int k = 0; k < look.Sidings; k++)
            {
                float z = -8 - k * 4.2f;
                for (float rx = -34; rx <= 16; rx += _railLen) { var rl = Lineside.Along("rail", _station, _railLen); rl.localPosition = new Vector3(rx, 0.05f, z); }
                if (k < look.Parked)
                {
                    var eng = Lineside.Along(old[k % old.Length], _station, 5.8f, true, new Color(0.62f, 0.58f, 0.56f));
                    eng.localPosition = new Vector3(-14 + k * 7, 0.2f, z);
                }
            }
            for (int k = 0; k < look.Trophies; k++)
            {
                var t = Lineside.Tall("flag", _station, 4.2f, new Color(0.55f, 0.18f, 0.16f)); t.localPosition = new Vector3(9 + k * 2.4f, 0.9f, 11.2f);
            }
            for (int k = 0; k < look.Workers; k++)
            {
                var m = Figure("man_" + (k % 6) + "_idle", _station, 1.6f); m.localPosition = new Vector3(-7 + k * 3.4f, 0.9f, 7.4f + (k % 2) * 1.3f); m.localRotation = Quaternion.Euler(0, 160 + k * 37, 0);
            }
        }
        string _stationSkin;

        // ---- landmarks: something to pass on every leg ----

        static readonly string[][] LandmarkKinds =
        {
            new[] { "town", "homestead" }, new[] { "mine", "canyon" }, new[] { "river", "fort" }, new[] { "homestead", "town" }, new[] { "fort", "canyon" },
        };

        /// <summary>A town, a burning homestead, a river crossing, a mine, canyon walls or a fort, built ahead of the
        /// engine at miles 3 and 7 of every leg so each one is passed on the way to its station.</summary>
        void BuildLandmark(string kind, float x)
        {
            var t = Look(Mathf.Max(0, _theme));
            var root = new GameObject("Landmark_" + kind).transform; root.SetParent(transform, false); root.localPosition = new Vector3(x, 0, 0);
            var l = new Landmark { T = root, X = x, Half = 18 };
            System.Func<string, float, float, float, float, Color?, Transform> put = (id, h, px, pz, yaw, tint) =>
            {
                var m = id.StartsWith("rock") || id == "cliff" ? Lineside.Tall(id, root, h, tint ?? t.Rock) : Lineside.Tall(id, root, h, tint);
                m.localPosition = new Vector3(px, 0, pz); m.localRotation = Quaternion.Euler(0, yaw, 0);
                return m;
            };
            switch (kind)
            {
                case "town":
                    put("saloon", 11, 0, 14f, 180, null); put("water_tower_c", 12, -13, 17f, 0, null); put("tent", 3.2f, 11, 12f, 200, null);
                    put("windmill", 13, 22, 22f, 30, null); put("signpost", 3, -5, 7.5f, 15, null);
                    for (int i = 0; i < 4; i++) put(i % 2 == 0 ? "barrel" : "crate", 1.1f, 4 + i * 1.4f, 20.5f + (i % 2) * 0.6f - 12, i * 40, null);
                    for (int i = 0; i < 3; i++) put("fence", 1.4f, -11 + i * 2.6f, 7.5f, 0, null);
                    l.Half = 26;
                    break;
                case "homestead":
                    {
                        var charred = new Color(0.42f, 0.36f, 0.34f);
                        put("saloon", 8, 0, 12f, 170, charred); put("tent", 2.8f, -9, 10f, 120, charred);
                        for (int i = 0; i < 4; i++) put("fence", 1.3f, -12 + i * 2.5f, 7f, 0, charred);
                        put("log_stack", 1.6f, 8, 9f, 40, null); put("campfire", 0.8f, 6, 7.5f, 0, null);
                        l.Fires.Add(new Vector3(-1.5f, 6.5f, 12)); l.Fires.Add(new Vector3(2.5f, 5.5f, 13)); l.Fires.Add(new Vector3(-9, 2.5f, 10));
                        l.Half = 16;
                    }
                    break;
                case "mine":
                    put("tower", 10, 0, 15f, 0, new Color(0.75f, 0.62f, 0.5f)); put("cliff", 16, -4, 25f, 0, null); put("cliff", 12, 12, 23f, 70, null);
                    put("minecart", 1.6f, 5, 9f, 90, null); put("minecart", 1.6f, 8, 9f, 90, null); put("log_stack", 2, -7, 10f, 20, null); put("crate", 1.1f, -3, 8.5f, 10, null);
                    l.Half = 20;
                    break;
                case "canyon":
                    for (int i = 0; i < 4; i++) put("cliff", 16 + (i % 2) * 6, -21 + i * 14, 27 + (i % 2) * 6 - 12, i * 50, null);
                    l.Half = 30;
                    break;
                case "river":
                    {
                        var water = new Color(0.3f, 0.5f, 0.62f); var bank = Color.Lerp(t.Ground, t.Bed, 0.6f);
                        var w = Lineside.Built("River", root, mb =>
                        {
                            mb.Flat();
                            mb.Facet(new Vector3(-7.5f, 0.02f, -80), new Vector3(-7.5f, 0.02f, 80), new Vector3(7.5f, 0.02f, 80), new Vector3(7.5f, 0.02f, -80), bank);
                            mb.Facet(new Vector3(-5.5f, 0.04f, -80), new Vector3(-5.5f, 0.04f, 80), new Vector3(5.5f, 0.04f, 80), new Vector3(5.5f, 0.04f, -80), water);
                            // The trestle the line crosses on: posts and cross braces under the rails.
                            var wood = new Color(0.45f, 0.33f, 0.24f);
                            for (int i = -2; i <= 2; i++) foreach (float z in new[] { -2.1f, 2.1f }) mb.Box(new Vector3(i * 2.4f, 0.1f, z), new Vector3(0.3f, 0.6f, 0.3f), wood);
                            mb.Box(new Vector3(0, 0.26f, -2.2f), new Vector3(12, 0.16f, 0.22f), wood); mb.Box(new Vector3(0, 0.26f, 2.2f), new Vector3(12, 0.16f, 0.22f), wood);
                        });
                        w.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        for (int i = 0; i < 6; i++) put(i % 2 == 0 ? "grass" : "bush", 1.2f, (i % 2 == 0 ? -6.5f : 6.5f), 8 + i * 6 - 12, i * 60, t.Plant);
                        l.Half = 8; l.River = true;
                    }
                    break;
                default:    // a fort
                    for (int i = 0; i < 10; i++) put("fence", 2.2f, -12 + i * 2.6f, 8f, 0, new Color(0.8f, 0.68f, 0.55f));
                    put("tower", 9, -14, 10f, 0, null); put("tower", 9, 14, 10f, 0, null); put("flag", 7, 0, 14f, 0, null);
                    put("tent", 3, 5, 14f, 200, null); put("catapult", 3, -5, 13f, 160, null);
                    l.Half = 20;
                    break;
            }
            _landmarks.Add(l);
        }

        // ---- the train ----

        static readonly Color Iron = new Color(0.7f, 0.72f, 0.78f), Dark = new Color(0.5f, 0.5f, 0.56f);

        void BuildTrain(List<string> types)
        {
            for (int i = _train.childCount - 1; i >= 0; i--) Destroy(_train.GetChild(i).gameObject);
            _cars.Clear();
            for (int i = 0; i < types.Count; i++)
            {
                var v = new CarView();
                v.Root = new GameObject(types[i]).transform; v.Root.SetParent(_train, false);
                v.Root.localPosition = new Vector3((float)Railroad.CarX(i), 0.35f, 0);
                BuildCar(v, types[i]);
                v.Rends = v.Root.GetComponentsInChildren<Renderer>();
                if (i > 0) Scorches(v);
                _cars.Add(v);
            }
            if (TrackCamera.Instance != null) TrackCamera.Instance.Centre((float)Railroad.CarX(types.Count - 1) * 0.5f, -(float)Railroad.CarX(types.Count - 1) + 6);
        }

        Transform Gun(CarView v, string model, float length, float deck, float aimOffset, Color? tint = null, float hue = 0)
        {
            v.Gun = new GameObject("Gun").transform; v.Gun.SetParent(v.Root, false); v.Gun.localPosition = new Vector3(0, deck, 0);
            v.GunBase = v.Gun.localPosition;
            var g = Lineside.Along(model, v.Gun, length, false, tint, hue);
            v.AimOffset = aimOffset;
            v.Muzzle = new Vector3(0, deck + 0.9f, 0);
            return g;
        }

        /// <summary>Builds a car's model. The engine wears the chosen livery, or another one named "engine@id".</summary>
        void BuildCar(CarView v, string type)
        {
            const float L = 5.5f;
            string skin = SkinNow;
            int at = type.IndexOf('@');
            if (at >= 0) { skin = type.Substring(at + 1); type = type.Substring(0, at); }
            switch (type)
            {
                case "engine":
                    {
                        var k = Roster.Skin(skin) ?? Roster.Skins[0];
                        v.Body = Lineside.Along(k.Model, v.Root, L + 0.3f, true, new Color((float)k.R, (float)k.G, (float)k.B));
                        // The theme's pennant flies from the cab.
                        var pen = Lineside.Tall("flag", v.Root, 1.9f, new Color((float)k.FR, (float)k.FG, (float)k.FB)); pen.localPosition = new Vector3(-2.3f, 2.6f, 0.75f);
                    }
                    Gun(v, "ship_cannon", 1.9f, 2.15f, 0); v.Gun.localPosition = v.GunBase = new Vector3(1.4f, 2.15f, 0); v.Muzzle = new Vector3(1.4f, 2.7f, 0);
                    {
                        // The headlamp: lit at night, throwing a pool of warm light ahead and around the engine.
                        var lampGo = new GameObject("Headlamp"); lampGo.transform.SetParent(v.Root, false); lampGo.transform.localPosition = new Vector3(4.5f, 3.2f, 0);
                        var lamp = v.Lamp = lampGo.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(1f, 0.82f, 0.5f); lamp.range = 32; lamp.intensity = 0; lamp.shadows = LightShadows.None; lamp.enabled = false;      // its own: the icon renders build engines too
                    }
                    break;
                case "gatling": v.Body = Lineside.Along("flatbed_wood", v.Root, L); Gun(v, "gatling", 2.6f, 1.05f, 0); break;
                case "cannon": v.Body = Lineside.Along("flatbed_wood", v.Root, L); Gun(v, "big_cannon", 3.3f, 1.05f, 0); break;
                case "mortar": v.Body = Lineside.Along("flatbed", v.Root, L); Gun(v, "cannon", 2.6f, 1.05f, 0, Dark); v.Gun.localRotation = Quaternion.Euler(0, 0, 0); break;
                case "dynamo": v.Body = Lineside.Along("flatbed", v.Root, L); Gun(v, "turret", 2.4f, 1.05f, 0, new Color(0.75f, 0.9f, 1.15f), 0.55f); break;
                case "rifle":
                    v.Body = Lineside.Along("boxcar", v.Root, L, false, new Color(1.05f, 0.92f, 0.8f));
                    v.Gun = new GameObject("Gun").transform; v.Gun.SetParent(v.Root, false); v.Gun.localPosition = new Vector3(0, 2.3f, 0);
                    for (int k = -1; k <= 1; k += 2) { var m = Figure("guard_aim", v.Gun, 1.7f); m.localPosition = new Vector3(0, 0, k * 0.55f); m.localRotation = Quaternion.Euler(0, 90, 0); }
                    v.Muzzle = new Vector3(0, 3.6f, 0);
                    break;
                case "supply": v.Body = Lineside.Along("woodcar", v.Root, L); for (int k = -1; k <= 1; k++) { var c = Lineside.Tall(k == 0 ? "chest" : "crate", v.Root, 0.9f); c.localPosition = new Vector3(k * 1.3f, 2.0f, 0); } break;
                case "armour": v.Body = Lineside.Along("coalcar", v.Root, L, false, new Color(0.62f, 0.64f, 0.72f)); break;
                case "flame": v.Body = Lineside.Along("tankcar", v.Root, L, false, new Color(1.1f, 0.85f, 0.8f)); v.Muzzle = new Vector3(0, 1.6f, 0); break;
                case "repair": v.Body = Lineside.Along("lumbercar", v.Root, L); { var c = Lineside.Tall("box", v.Root, 0.9f); c.localPosition = new Vector3(1.2f, 2.0f, 0); } break;
                default: v.Body = Lineside.Along("boxcar", v.Root, L); break;
            }
            v.Type = type;
            if (type != "engine" && v.Body != null)
            {
                // The whole train wears the theme: every wagon's body takes its tint.
                var th = Roster.Skin(skin) ?? Roster.Skins[0];
                var wear = new Color((float)th.WR, (float)th.WG, (float)th.WB);
                var coat = S != null ? S.CoatOf(type) : null;      // a wagon's own paint goes over the livery's
                if (coat != null) wear = new Color((float)coat.R, (float)coat.G, (float)coat.B);
                if (wear != Color.white)
                    foreach (var mr in v.Body.GetComponentsInChildren<MeshRenderer>())
                    {
                        var m = mr.sharedMaterial; var baseTint = m.HasProperty("_Wash") ? m.GetColor("_Wash") : Color.white;
                        mr.sharedMaterial = Paints.Dye(baseTint * wear, m.HasProperty("_HueShift") ? m.GetFloat("_HueShift") : 0);
                    }
            }
            if (type != "engine" && v.Body != null) RoleBand(v, type);
            int tier = type != "engine" && S != null ? S.CarTier(type) : 0;
            if (tier > 0) Heavier(v, tier);
            var lit = Roster.Skin(skin) ?? Roster.Skins[0];
            if (Winter || lit.Lanterns) Garland(v, lit.Lanterns);
            if (type == "engine" && Winter && v.Root.parent == _train) Present(v);
        }

        /// <summary>Each kind of wagon's colour, painted along its sill under any theme, so a train of one livery still
        /// reads wagon by wagon from the camera: brass guns, red cannon, green sharpshooters, blue arcs and armour.</summary>
        public static Color RoleColour(string type)
        {
            switch (type)
            {
                case "gatling": return new Color(1f, 0.78f, 0.22f);
                case "cannon": return new Color(0.95f, 0.32f, 0.18f);
                case "mortar": return new Color(0.62f, 0.16f, 0.14f);
                case "rifle": return new Color(0.35f, 0.82f, 0.32f);
                case "supply": return new Color(1f, 0.58f, 0.12f);
                case "armour": return new Color(0.42f, 0.58f, 0.92f);
                case "flame": return new Color(1f, 0.42f, 0.05f);
                case "repair": return new Color(0.85f, 0.95f, 0.85f);
                case "dynamo": return new Color(0.3f, 0.9f, 1f);
                default: return new Color(0.8f, 0.8f, 0.8f);
            }
        }

        void RoleBand(CarView v, string type)
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in v.Body.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            var c = b.center - v.Root.position; var e = b.extents; var col = RoleColour(type);
            Lineside.Built("Band", v.Root, mb =>
            {
                mb.Flat();
                float y = Mathf.Max(0.75f, c.y - e.y * 0.15f);
                foreach (float side in new[] { -1f, 1f })
                {
                    mb.Box(new Vector3(c.x, y, c.z + side * (e.z + 0.07f)), new Vector3(e.x * 1.9f, 0.42f, 0.07f), col);
                    // a stencilled square at each end, like a railway's own marking
                    foreach (float end in new[] { -1f, 1f }) mb.Box(new Vector3(c.x + end * e.x * 0.8f, y + 0.5f, c.z + side * (e.z + 0.08f)), new Vector3(0.5f, 0.5f, 0.06f), col);
                }
                // and a cap on each end of the wagon, which the camera sees from above
                foreach (float end in new[] { -1f, 1f }) mb.Box(new Vector3(c.x + end * (e.x + 0.05f), y, c.z), new Vector3(0.08f, 0.42f, e.z * 2 + 0.14f), col);
            });
        }

        /// <summary>A wagon levelled up looks it: riveted side plates (level 10), brass bands and a bigger gun (25), a
        /// bigger gun again and a pennant (50).</summary>
        void Heavier(CarView v, int tier)
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in v.Body.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            var c = b.center - v.Root.position; var e = b.extents;
            var iron = new Color(0.33f, 0.34f, 0.38f); var rivet = new Color(0.62f, 0.62f, 0.66f); var brass = new Color(1f, 0.76f, 0.32f);
            var parts = Lineside.Built("Tier", v.Root, mb =>
            {
                mb.Flat();
                float y = Mathf.Max(0.45f, c.y - e.y * 0.25f), h = Mathf.Min(0.75f, e.y * 0.9f);
                foreach (float side in new[] { -1f, 1f })
                {
                    mb.Box(new Vector3(c.x, y, c.z + side * (e.z + 0.05f)), new Vector3(e.x * 1.7f, h, 0.08f), iron, rivet);
                    for (int k = 0; k < 6; k++) mb.Box(new Vector3(c.x - e.x * 0.8f + k * e.x * 0.32f, y + h * 0.36f, c.z + side * (e.z + 0.1f)), new Vector3(0.09f, 0.09f, 0.04f), rivet);
                }
                if (tier >= 2)
                    foreach (float bx in new[] { -0.62f, 0.62f })
                        mb.Box(new Vector3(c.x + e.x * bx, c.y, c.z), new Vector3(0.16f, e.y * 2 + 0.06f, e.z * 2 + 0.18f), brass);
            });
            parts.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.GunScale = tier >= 3 ? 1.3f : tier >= 2 ? 1.15f : 1;
            if (v.Gun != null) v.Gun.localScale = Vector3.one * v.GunScale;
            if (tier >= 3)
            {
                var flag = Lineside.Tall("flag", v.Root, 2.4f, new Color(1.3f, 0.45f, 0.35f));
                flag.localPosition = new Vector3(c.x - e.x * 0.85f, c.y + e.y, c.z);
            }
        }

        /// <summary>Soot on the camera's side of a wagon, shown as its plating runs down.</summary>
        void Scorches(CarView v)
        {
            if (v.Body == null) return;
            var b = new Bounds(); bool any = false;
            foreach (var r in v.Body.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            var c = b.center - v.Root.position; var e = b.extents;
            var soot = new Color(0.07f, 0.05f, 0.04f, 0.8f);
            v.Scorch1 = Cinders.Decal(v.Root, soot); v.Scorch1.localPosition = new Vector3(c.x - e.x * 0.4f, c.y + e.y * 0.1f, c.z - e.z - 0.12f); v.Scorch1.localScale = new Vector3(1.8f, 1.1f, 1);
            v.Scorch2 = Cinders.Decal(v.Root, soot); v.Scorch2.localPosition = new Vector3(c.x + e.x * 0.45f, c.y - e.y * 0.2f, c.z - e.z - 0.13f); v.Scorch2.localScale = new Vector3(2.2f, 1.3f, 1);
            v.Scorch1.gameObject.SetActive(false); v.Scorch2.gameObject.SetActive(false);
        }

        // ---- raiders ----

        // The raiders are one cowboy in six outfits (Tools/blender/autorig.py), each frozen in its poses: standing,
        // four strides, riding, on a wagon seat, at a handcar's bar; the sledge men (outfits 1 and 3) carry a hammer.
        // Every pose of a figure shares its standing feet as the origin and its standing height as one unit.
        const float Hip = 0.52f;
        static readonly Vector3 SledgeHand = new Vector3(-0.2f, 0.84f, 0.06f);     // the hand up at his shoulder in the carry pose       // where he sits, as a share of his standing height
        static Mesh _mesh(string id) { return Resources.Load<Mesh>("Models/" + id); }

        static Transform Figure(string id, Transform parent, float height)
        {
            var holder = new GameObject(id).transform; holder.SetParent(parent, false);
            var go = new GameObject("Mesh"); go.transform.SetParent(holder, false); go.transform.localScale = Vector3.one * height;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh(id);
            go.AddComponent<MeshRenderer>().sharedMaterial = Paints.Lacquer;
            return holder;
        }

        /// <summary>A raider in a pose ("ride", "drive", "pump"), or walking ("walk"; "carry" for the sledge men).</summary>
        Transform Man(Transform parent, int pick, float height, string pose, List<Strider> striders)
        {
            int k = Mathf.Abs(pick) % 6;
            if (pose == "carry") k = k % 2 == 0 ? 1 : 3;
            string man = "man_" + k + "_";
            bool walks = pose == "walk" || pose == "carry";
            var t = Figure(man + (pose == "walk" ? "idle" : pose == "carry" ? "c0" : pose), parent, height);
            if (walks)
            {
                var st = t.gameObject.AddComponent<Strider>();
                st.Strides = new Mesh[4];
                for (int i = 0; i < 4; i++) st.Strides[i] = _mesh(man + (pose == "carry" ? "c" : "w") + i);
                st.Still = _mesh(man + (pose == "carry" ? "c0" : "idle"));
                striders.Add(st);
            }
            return t;
        }

        FoeView BuildFoe(EnemyState e)
        {
            var v = new FoeView { E = e, At = new Vector3((float)e.x, 0, (float)e.z) };
            v.Root = new GameObject(e.kind).transform; v.Root.SetParent(_foes, false); v.Root.localPosition = v.At;
            var striders = new List<Strider>();
            var body = new GameObject("Body").transform; body.SetParent(v.Root, false);
            switch (e.kind)
            {
                case "outrider":
                    Lineside.Along("horse_f", body, 2.7f, false, HorseTint(e.id)).localRotation = Quaternion.Euler(0, -90, 0);
                    Man(body, e.id, 1.5f, "ride", striders).localPosition = new Vector3(0, 1.32f - Hip * 1.5f, -0.15f);
                    v.Height = 3.2f; v.Bob = 1;
                    break;
                case "sledge":
                    {
                        // A big man with a sledgehammer on his shoulder: slow, and he hits hard.
                        var m = Man(body, e.id, 2.0f, "carry", striders);
                        var hammer = Lineside.Tall("sledgehammer", m, 1.0f);
                        hammer.localPosition = SledgeHand * 2.0f + new Vector3(0, -0.3f, 0.15f); hammer.localRotation = Quaternion.Euler(-38, 0, 0);     // over the shoulder, the head behind
                        v.Height = 2.6f;
                    }
                    break;
                case "powder":
                    Man(body, e.id, 1.5f, "walk", striders);
                    Lineside.Tall("dynamite", body, 0.7f).localPosition = new Vector3(0, 0.85f, -0.25f);
                    v.Height = 2.2f;
                    break;
                case "saboteur":
                    // A runner in dark clothes with a sack of wet ash for the firebox.
                    Man(body, e.id, 1.45f, "walk", striders);
                    Lineside.Tall("box", body, 0.6f, new Color(0.35f, 0.4f, 0.6f)).localPosition = new Vector3(0, 0.95f, -0.3f);
                    v.Height = 2.2f;
                    break;
                case "gunwagon":
                    Lineside.Along("west_cart", body, 3.4f).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Along("horse_f", body, 2.6f, false, HorseTint(e.id)).localPosition = new Vector3(0, 0, 2.9f); body.GetChild(1).localRotation = Quaternion.Euler(0, -90, 0);
                    Man(body, e.id, 1.5f, "drive", striders).localPosition = new Vector3(0, 1.05f - Hip * 1.5f, 1.0f);
                    v.Height = 3.2f; v.Bob = 0.4f;
                    break;
                case "handcar":
                    {
                        // Two men at the bar of a flatbed handcar, facing each other across it.
                        Lineside.Along("handcar_base", body, 3.0f, false, new Color(0.9f, 0.8f, 0.7f)).localRotation = Quaternion.Euler(0, -90, 0);
                        float deck = 0.62f;
                        var front = Man(body, e.id, 1.5f, "pump", striders); front.localPosition = new Vector3(0, deck, 0.8f); front.localRotation = Quaternion.Euler(0, 180, 0);
                        Man(body, e.id + 1, 1.5f, "pump", striders).localPosition = new Vector3(0, deck, -0.8f);
                        var lever = Lineside.Built("lever", body, mb =>
                        {
                            var iron = new Color(0.2f, 0.19f, 0.2f);
                            mb.Drum(new Vector3(0, deck, 0), new Vector3(0, deck + 0.95f, 0), 0.07f, 8, new Color(0.3f, 0.22f, 0.15f));
                            mb.Drum(new Vector3(0, deck + 0.98f, -0.42f), new Vector3(0, deck + 0.98f, 0.42f), 0.045f, 6, iron);
                        });
                    }
                    v.Height = 3f;
                    break;
                case "warwagon":
                    Lineside.Along("wagon_c", body, 4.6f, false, new Color(0.62f, 0.55f, 0.55f)).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Along("horse_f", body, 3.3f, false, new Color(0.55f, 0.5f, 0.5f)).localPosition = new Vector3(0, 0, 4.1f); body.GetChild(1).localRotation = Quaternion.Euler(0, -90, 0);
                    Man(body, e.id, 1.5f, "drive", striders).localPosition = new Vector3(0, 2.45f - Hip * 1.5f, 2.0f);
                    v.Height = 4.2f; v.Bob = 0.3f;
                    break;
                case "convoy":      // the Baron's convoy: his carriage in black iron, riding inside its escort
                    Lineside.Along("carriage", body, 8f, false, new Color(0.62f, 0.64f, 0.8f)).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Tall("flag", body, 5f, new Color(0.5f, 0.6f, 1.3f)).localPosition = new Vector3(0, 3.6f, -1.5f);
                    Man(body, e.id, 1.6f, "drive", striders).localPosition = new Vector3(0, 2.0f - Hip * 1.6f, -0.6f);
                    v.Height = 7.5f; v.Bob = 0.2f;
                    break;
                case "longgun":     // a siege gun on a war wagon
                    Lineside.Along("wagon_c", body, 5f, false, new Color(0.5f, 0.44f, 0.42f)).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Along("horse_f", body, 3.3f, false, new Color(0.4f, 0.36f, 0.36f)).localPosition = new Vector3(0, 0, 4.4f); body.GetChild(1).localRotation = Quaternion.Euler(0, -90, 0);
                    { var gun = Lineside.Along("big_cannon", body, 4.4f, false, new Color(0.55f, 0.55f, 0.6f)); gun.localPosition = new Vector3(0, 2.1f, -0.6f); gun.localRotation = Quaternion.Euler(0, 90, 0); }
                    Man(body, e.id, 1.5f, "drive", striders).localPosition = new Vector3(0, 2.45f - Hip * 1.5f, 2.2f);
                    v.Height = 5.2f; v.Bob = 0.25f;
                    break;
                case "mender":      // the raiders' field wagon: crates of parts and a green flag
                    Lineside.Along("wagon_c", body, 4.8f, false, new Color(0.72f, 0.95f, 0.72f)).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Along("horse_f", body, 3.3f, false, HorseTint(e.id)).localPosition = new Vector3(0, 0, 4.2f); body.GetChild(1).localRotation = Quaternion.Euler(0, -90, 0);
                    for (int k = 0; k < 3; k++) Lineside.Tall(k == 1 ? "chest" : "crate", body, 0.9f).localPosition = new Vector3(0, 2.3f, -1.2f + k * 0.9f);
                    Lineside.Tall("flag", body, 4.5f, new Color(0.45f, 1.3f, 0.5f)).localPosition = new Vector3(0, 2.3f, -2f);
                    Man(body, e.id, 1.5f, "drive", striders).localPosition = new Vector3(0, 2.45f - Hip * 1.5f, 2.0f);
                    v.Height = 5f; v.Bob = 0.3f;
                    break;
                case "baron":       // the Baron himself: a black armoured engine with a siege gun on its back, his red flag over it
                    {
                        Lineside.Along("loco_c", body, 9f, false, new Color(0.32f, 0.3f, 0.34f)).localRotation = Quaternion.Euler(0, -90, 0);
                        var gun = Lineside.Along("ship_cannon", body, 4.2f, false, new Color(0.45f, 0.42f, 0.4f)); gun.localPosition = new Vector3(0, 3.1f, -1.2f); gun.localRotation = Quaternion.Euler(0, 180, 0);
                        Lineside.Tall("flag", body, 5.5f, new Color(1.4f, 0.25f, 0.2f)).localPosition = new Vector3(0, 4.2f, -3.2f);
                        Man(body, e.id, 1.7f, "drive", striders).localPosition = new Vector3(0, 2.6f - Hip * 1.7f, -2.4f);       // the Baron at the cab
                        v.Height = 8.5f; v.Bob = 0.15f;
                    }
                    break;
                default:    // the Baron's carriage
                    Lineside.Along("carriage", body, 8f, false, new Color(0.85f, 0.72f, 0.72f)).localRotation = Quaternion.Euler(0, -90, 0);
                    Lineside.Tall("flag", body, 5f, new Color(1.3f, 0.4f, 0.4f)).localPosition = new Vector3(0, 3.6f, -1.5f);
                    Man(body, e.id, 1.6f, "drive", striders).localPosition = new Vector3(0, 2.0f - Hip * 1.6f, -0.6f);     // the coachman
                    v.Height = 7.5f; v.Bob = 0.2f;
                    break;
            }
            // Each line's raiders wear its colours (the kit figures are tinted, darker and harder the further out).
            int line = S.Run != null ? S.Run.route : 0;
            if (line > 0)
            {
                var wear = LineWear[Mathf.Min(line, LineWear.Length - 1)];
                foreach (var mr in body.GetComponentsInChildren<MeshRenderer>()) { if (mr.transform.parent.name.StartsWith("man_")) continue; var m = mr.sharedMaterial; var baseTint = m.HasProperty("_Wash") ? m.GetColor("_Wash") : Color.white; mr.sharedMaterial = Paints.Dye(baseTint * wear, m.HasProperty("_HueShift") ? m.GetFloat("_HueShift") : 0); }
            }
            var kd = Roster.Enemy(e.kind);
            bool big = kd.Boss || e.kind == "warwagon";
            float size = (big ? 1.15f : 1.7f) * (e.elite > 0 ? 1.22f : 1f);     // riders a size up to read on a phone; an elite a head taller still
            body.localScale = Vector3.one * size; v.Height *= size; v.Body = body; v.Size = size;
            if (e.elite > 0)
            {
                // Armoured: grey iron; swift: a pale streak; wanted: the gold of the bounty on him.
                var glow = EliteColour(e.elite);
                foreach (var mr in body.GetComponentsInChildren<MeshRenderer>())
                {
                    // The kit's own lacquer, washed toward the elite's colour (Dye keeps one material per colour).
                    var m = mr.sharedMaterial;
                    if (m == null || !m.HasProperty("_Wash")) continue;
                    mr.sharedMaterial = Paints.Dye(Color.Lerp(m.GetColor("_Wash"), glow * 1.25f, 0.45f), m.HasProperty("_HueShift") ? m.GetFloat("_HueShift") : 0);
                }
            }
            v.Striders = striders.ToArray();
            // The health bar: only drawn once the raider has been hurt.
            v.Bar = Cinders.Facet(v.Root, new Color(0.12f, 0.07f, 0.05f, 0.85f), false); v.Bar.localScale = new Vector3(Roster.Enemy(e.kind).Boss ? 5f : 1.9f, 0.3f, 1);
            v.Spread = Cinders.Facet(v.Bar, new Color(0.95f, 0.25f, 0.2f, 1f), false); v.Spread.localPosition = new Vector3(0, 0, -0.01f);
            v.Bar.gameObject.SetActive(false);
            // A soft shadow under it, so it stands out from the ground; a ring when it is striking the train (blue on the
            // convoy's escort, which shields the boss); the convoy's shield while its escort lives.
            v.Foot = kd.Boss ? 10 : e.kind == "warwagon" ? 8.5f : e.kind == "gunwagon" ? 6.5f : e.kind == "handcar" ? 5 : e.kind == "outrider" ? 3.6f : 2.6f;
            v.Shadow = Cinders.Disc(v.Root, new Color(0.05f, 0.04f, 0.03f, 0.5f), false);
            v.Threat = Cinders.Disc(v.Root, e.escort ? new Color(0.35f, 0.6f, 1f, 1f) : new Color(1f, 0.25f, 0.2f, 1f), true);
            if (kd.Shield > 0) v.Shield = Cinders.Disc(v.Root, new Color(0.4f, 0.7f, 1f, 1f), true);
            if (e.elite > 0) v.Elite = Cinders.Disc(v.Root, EliteColour(e.elite), true);
            return v;
        }

        /// <summary>An elite's colour: its ring on the ground and the cast over it.</summary>
        public static Color EliteColour(int elite)
        {
            switch ((Elite)elite)
            {
                case Elite.Armoured: return new Color(0.72f, 0.78f, 0.86f, 1f);
                case Elite.Swift: return new Color(0.45f, 0.95f, 1f, 1f);
                default: return new Color(1f, 0.78f, 0.2f, 1f);
            }
        }

        static readonly Color[] LineWear = { Color.white, new Color(1.1f, 0.85f, 0.7f), new Color(0.8f, 0.9f, 1.15f), new Color(1.15f, 1.1f, 0.95f), new Color(0.7f, 0.6f, 0.7f) };

        static Color HorseTint(int id) { float k = 0.75f + (id * 37 % 50) / 100f; return new Color(k, k * 0.95f, k * 0.9f); }

        // ---- every frame ----

        void PostAll(bool first = false)
        {
            var s = S; var r = s.Run;
            int theme = Mathf.Clamp(r != null ? r.route : s.State.route, 0, Themes.Length - 1);
            if (theme != _theme) BuildCountry(theme);

            var types = new List<string> { "engine" };
            if (r != null) { types.Clear(); foreach (var c in r.cars) types.Add(c.type); }
            else types.AddRange(s.State.train.GetRange(0, Mathf.Min(s.State.train.Count, s.Slots)));
            string key = string.Join(",", types) + "|" + SkinNow + "|";
            foreach (var ty in types) key += s.CarTier(ty);
            foreach (var ct in s.State.coats) key += "|" + ct.car + ":" + ct.paint;
            if (key != _trainKey) { _trainKey = key; BuildTrain(types); }

            bool stopped = r == null || r.phase != (int)Stage.Rolling;
            float centre = (float)Railroad.CarX(types.Count - 1) * 0.5f;
            if (stopped && r != null && r.phase == (int)Stage.Over) { }      // a beaten train stands where it fell: no station
            else if (stopped && _station == null) BuildStation(first ? centre : centre + 95);
            else if (r == null && _station != null && _stationSkin != SkinNow) BuildStation(_stationX);
        }

        void LateUpdate() { DrawCover(); }
        static Color SmokeColour { get { var k = ThemeNow; return new Color((float)k.SR, (float)k.SG, (float)k.SB, 0.5f); } }

        void Update()
        {
            var s = S; if (s == null) return;
            if (s != _sim) return;
            PostAll();
            var r = s.Run;
            float dt = Time.deltaTime;
            Pace = s.Running ? (float)s.Speed * IroncladGame.Throttle : 1;
            bool rolling = s.Running;
            bool over = r != null && r.phase == (int)Stage.Over;

            // The country: at speed while rolling; into a station it runs the last metres and stops.
            float centre = _cars.Count > 0 ? (float)Railroad.CarX(_cars.Count - 1) * 0.5f : 0;
            float want = rolling ? Cruise * Pace * Grade : 0;      // slower on the climb
            if (!rolling && !over && _station != null && _stationX > centre + 0.05f) want = Mathf.Clamp((_stationX - centre) * 1.6f, 1.5f, Cruise * 1.5f);
            _speed = Mathf.MoveTowards(_speed, want, dt * (rolling ? 9 : 26));
            float move = _speed * dt;
            if (!rolling && !over && _station != null && _stationX - move < centre) { move = Mathf.Max(0, _stationX - centre); _speed = 0; }
            Scroll(move);
            UpdateBranch(rolling);
            Snowfall(dt);
            if (_present != null)
            {
                bool aboard = s.PresentAboard && (r == null || r.mile <= Railroad.PresentMile);
                if (_present.gameObject.activeSelf != aboard) _present.gameObject.SetActive(aboard);
                if (aboard) _present.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.3f) * 6f, 0);
            }

            // The day: forty miles from one morning to the next, so every fourth station is reached at night. Standing
            // at the depot it is always morning.
            Daylight.Day = r != null ? Mathf.Repeat(0.12f + (r.mile - 1 + Mathf.Clamp01((float)(r.mileTime / s.MileLength))) / 40f, 1f) : 0.12f;
            var headlamp = _cars.Count > 0 ? _cars[0].Lamp : null;
            if (headlamp != null) { headlamp.intensity = Daylight.Night * 18f; headlamp.enabled = Daylight.Night > 0.05f; }
            // Trouble: the hull under 30% (the picture's edges pulse red, the danger music comes in).
            Daylight.DangerWant = rolling && r != null && r.hullMax > 0 ? Mathf.Clamp01((0.3f - (float)(r.hull / r.hullMax)) / 0.22f) : 0;
            BestPost(r);
            if (r != null && rolling && r.mile != _landMile)
            {
                _landMile = r.mile;
                int m = r.mile % Roster.StationEvery;
                if (m == 3 || m == 7) BuildLandmark(LandmarkKinds[_theme % LandmarkKinds.Length][m == 3 ? 0 : 1], 150);
            }
            foreach (var l in _landmarks)
                foreach (var f in l.Fires)
                    if (Random.value < dt * 10)
                    {
                        var at = l.T.TransformPoint(f);
                        Cinders.Flame(at + Random.insideUnitSphere * 0.8f, Vector3.up * Random.Range(1.5f, 3f));
                        if (Random.value < 0.5f) Cinders.Smoke(at + Vector3.up * 1.5f, new Color(0.2f, 0.18f, 0.18f, 0.6f), 2.4f, new Vector3(-_speed * 0.4f, 4, 0));
                    }
            for (int i = _teles.Count - 1; i >= 0; i--)
            {
                var tl = _teles[i];
                tl.Life -= dt * Pace;
                if (tl.Life <= 0 || !rolling) { Destroy(tl.Ring.gameObject); Destroy(tl.Spread.gameObject); _teles.RemoveAt(i); continue; }
                float k = 1 - tl.Life / tl.Max;
                var c = tl.Car >= 0 && tl.Car < _cars.Count ? _cars[tl.Car].Root.position : tl.Ring.position;
                var g = new Vector3(c.x, 0.16f, c.z);
                tl.Ring.position = g; tl.Spread.position = g + Vector3.up * 0.01f;
                tl.Ring.localScale = Vector3.one * tl.Size * (1 + 0.04f * Mathf.Sin(Time.time * 18));
                tl.Spread.localScale = Vector3.one * tl.Size * 0.95f * k;
                Cinders.Tint(tl.Spread, new Color(1f, 0.15f, 0.1f, 0.35f + 0.4f * k));
            }

            TellBosses(r, rolling);

            // The train.
            float rock = Mathf.Clamp01(_speed / Cruise);
            for (int i = 0; i < _cars.Count; i++)
            {
                var v = _cars[i];
                var car = r != null && i < r.cars.Count ? r.cars[i] : null;
                bool isOut = car != null && car.Out;
                v.Lean = Mathf.MoveTowards(v.Lean, isOut ? 1 : 0, dt * 2.5f);
                v.Root.localPosition = new Vector3((float)Railroad.CarX(i), 0.35f + Mathf.Sin(Time.time * 9 + i * 1.7f) * 0.025f * rock - 0.12f * v.Lean, 0);
                v.Root.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 6 + i * 2.3f) * 0.6f * rock - 5f * v.Lean, 0, 0);
                // The wheels throw up the line's dust (snow on the High Pass) while the train rolls.
                if (rolling && rock > 0.25f && Random.value < dt * 12 * rock * _kickRate)
                {
                    float side = Random.value < 0.5f ? -1 : 1, end = Random.value < 0.5f ? -1.9f : 1.9f;
                    Cinders.Smoke(v.Root.position + new Vector3(end + Random.Range(-0.4f, 0.4f), 0.15f, side * 1.15f), _kick, Random.Range(0.35f, 0.6f) * (_kickRate > 1.5f ? 1.25f : 1f),
                        new Vector3(-_speed * Random.Range(0.45f, 0.7f), Random.Range(0.6f, 1.6f) * (_kickRate > 1.5f ? 1.6f : 1f), side * Random.Range(0.2f, 0.9f)));
                }
                if (isOut != v.Out) { v.Out = isOut; foreach (var rd in v.Rends) rd.enabled = true; if (isOut) Cinders.Burst(v.Root.position + Vector3.up * 1.5f, 3.5f, new Color(1f, 0.6f, 0.2f)); }
                if (v.Gun != null)
                {
                    // A knocked-out wagon's gun hangs its barrel and stops turning.
                    v.Gun.localRotation = Quaternion.Slerp(v.Gun.localRotation, Quaternion.Euler(0, v.GunYaw + v.AimOffset, -30f * v.Lean), 1 - Mathf.Exp(-(isOut ? 4 : 18) * dt));
                }
                if (!isOut && car != null && car.platingMax > 0 && car.plating < car.platingMax * 0.35 && Random.value < dt * 4) Cinders.Smoke(v.Root.position + new Vector3(Random.Range(-1f, 1f), 1.6f, 0), new Color(0.3f, 0.28f, 0.28f, 0.5f), 1f, new Vector3(-_speed * 0.5f, 3, 0));      // nearly gone: it smokes
                if (isOut && Random.value < dt * 9) Cinders.Smoke(v.Root.position + new Vector3(Random.Range(-1.5f, 1.5f), 1.8f, 0), new Color(0.12f, 0.1f, 0.1f, 0.75f), 1.6f, new Vector3(-_speed * 0.5f, 4, 0));
                v.Flash = Mathf.MoveTowards(v.Flash, 0, dt * 9);
                if (v.Gun != null) v.Gun.localScale = Vector3.one * v.GunScale * (1 + 0.14f * v.Flash);      // the gun jumps as it fires
                // Cannons kick back along the barrel; a mortar's whole wagon dips under the shot.
                v.Kick = Mathf.MoveTowards(v.Kick, 0, dt * 4); v.Dip = Mathf.MoveTowards(v.Dip, 0, dt * 3);
                if (v.Gun != null) v.Gun.localPosition = v.GunBase - (v.Gun.localRotation * Vector3.right) * 0.45f * v.Kick * v.Kick;
                if (v.Dip > 0) v.Root.localPosition += new Vector3(0, -0.22f * Mathf.Sin(v.Dip * Mathf.PI), 0);
                // Plating running down shows: soot, then more soot and sparks; patched up, it says so.
                if (car != null && car.platingMax > 0 && v.Scorch1 != null)
                {
                    double f = car.plating / car.platingMax;
                    if (v.Scorch1.gameObject.activeSelf != f < 0.7) v.Scorch1.gameObject.SetActive(f < 0.7);
                    if (v.Scorch2.gameObject.activeSelf != f < 0.45) v.Scorch2.gameObject.SetActive(f < 0.45);
                    if (f < 0.45 && !isOut && Random.value < dt * 2.5f) Cinders.Spark(v.Root.position + new Vector3(Random.Range(-2f, 2f), 1.3f, -1.1f));
                    if (v.LastPlate >= 0 && car.plating - v.LastPlate > car.platingMax * 0.25 && rolling)
                    {
                        Cinders.Mend(v.Root.position + Vector3.up * 1.6f);
                        if (Cab.Instance != null) Cab.Instance.Pop(v.Root.position + Vector3.up * 4, "FIXED", new Color(0.45f, 1f, 0.5f), 34);
                    }
                    v.LastPlate = car.plating;
                }
                // The supply car's beat reaches the wagons either side; the fitters' sparks go where plating is short.
                if (rolling && !isOut && (v.Type == "supply" || v.Type == "repair"))
                {
                    v.Pulse -= dt * Pace;
                    if (v.Pulse <= 0)
                    {
                        v.Pulse = v.Type == "supply" ? 2.4f : 0.8f;
                        if (v.Type == "supply") Cinders.Ring(v.Root.position, (float)Roster.CarLength * 2.4f, new Color(1f, 0.8f, 0.3f, 0.5f), 0.9f);
                        else if (r != null)
                            for (int k = 1; k < r.cars.Count && k < _cars.Count; k++)
                                if (r.cars[k].platingMax > 0 && r.cars[k].plating < r.cars[k].platingMax) { Cinders.Mend(_cars[k].Root.position + Vector3.up * 1.5f); break; }
                    }
                }
                v.Hurt = Mathf.MoveTowards(v.Hurt, 0, dt * 5);
                if (v.Hurt > 0) v.Root.localPosition += new Vector3(0, 0, Mathf.Sin(Time.time * 70) * 0.07f * v.Hurt);
            }
            // Smoke from the stack, streaming back with the speed.
            if (_cars.Count > 0 && Random.value < dt * (rolling ? 55 * SmokeRate : 6))
                Cinders.Smoke(_cars[0].Root.position + new Vector3(1.9f, 3.9f, 0), SmokeColour, Random.Range(0.9f, 1.5f) * (rolling ? Mathf.Sqrt(SmokeRate) : 1), new Vector3(-_speed * Random.Range(0.7f, 0.9f), Random.Range(3.5f, 6f), Random.Range(-0.6f, 0.6f)));

            // Raiders.
            _gone.Clear();
            foreach (var kv in _foeViews) kv.Value.Seen = 0;
            if (r != null)
                foreach (var e in r.enemies)
                {
                    if (e.hp <= 0) continue;
                    FoeView v;
                    if (!_foeViews.TryGetValue(e.id, out v)) _foeViews[e.id] = v = BuildFoe(e);
                    v.E = e; v.Seen = 1;
                    var to = new Vector3((float)e.x, 0, (float)e.z);
                    bool moving = (to - v.At).sqrMagnitude > 0.0004f;
                    v.At = Vector3.Lerp(v.At, to, 1 - Mathf.Exp(-14 * dt * Mathf.Max(1, Pace)));
                    float bob = moving ? Mathf.Abs(Mathf.Sin(Time.time * 11 * Mathf.Sqrt(Pace) + e.id)) * 0.32f * v.Bob : 0;
                    var toTrain = new Vector3(0, 0, -Mathf.Sign(v.At.z == 0 ? 1 : v.At.z));
                    v.Tumble = Mathf.MoveTowards(v.Tumble, 0, dt * 1.7f);
                    float hop = Mathf.Sin(v.Tumble * Mathf.PI) * 1.4f * Mathf.Min(1, v.Size);
                    v.Root.localPosition = v.At + new Vector3(0, bob + hop, 0) + toTrain * Mathf.Sin(v.Lunge * Mathf.PI) * 0.9f;
                    float yaw = (float)e.facing * Mathf.Rad2Deg + (e.stun > 0 ? Mathf.Sin(Time.time * 40) * 14 : 0);
                    v.Turn = Quaternion.Slerp(v.Turn, Quaternion.Euler(moving ? -bob * 14 : 0, yaw, 0), 1 - Mathf.Exp(-10 * dt));
                    // Bowled over by the whistle: a full roll away from the train, about the line of the track.
                    v.Root.localRotation = v.Tumble > 0 ? Quaternion.AngleAxis((1 - v.Tumble) * 360f * v.TumbleSide, Vector3.right) * v.Turn : v.Turn;
                    // A strike shows: its cooldown has just been wound back up. Shooters fire a red tracer at the car they
                    // are aiming for; the rest lunge at it.
                    if (e.striking && e.cooldown > v.LastCooldown + 0.05 && rolling)
                    {
                        var def = Roster.Enemy(e.kind);
                        float back = _cars.Count > 0 ? (float)Railroad.CarX(_cars.Count - 1) - 2.5f : 0;
                        var aim = new Vector3(Mathf.Clamp(v.At.x, back, 2.5f), 1.3f, 0);
                        if (def.Range > 3)
                        {
                            var muzzle = v.At + Vector3.up * (v.Height * 0.55f);
                            Cinders.Tracer(muzzle, aim, def.Boss ? 0.34f : 0.24f, new Color(1f, 0.3f, 0.2f), 0.22f);      // slower to fade than the train's own: it is the one to notice
                            Cinders.Spark(aim);
                            Cinders.Flash(muzzle, def.Boss ? 1.6f : 0.9f);
                            if (Random.value < 0.5f) Calliope.Play("rifle", 0.16f, Random.Range(0.7f, 0.85f));
                        }
                        else v.Lunge = 1;
                    }
                    v.LastCooldown = e.cooldown;
                    v.Lunge = Mathf.MoveTowards(v.Lunge, 0, dt * 6);
                    {
                        var ground = _foes.TransformPoint(new Vector3(v.At.x, 0.07f, v.At.z));
                        var flat = Quaternion.Euler(90, 0, 0);
                        v.Shadow.position = ground; v.Shadow.rotation = flat; v.Shadow.localScale = Vector3.one * v.Foot;
                        bool ring = e.escort || e.striking || e.windup > 0;
                        if (v.Threat.gameObject.activeSelf != ring) v.Threat.gameObject.SetActive(ring);
                        if (ring) { v.Threat.position = ground + Vector3.up * 0.02f; v.Threat.rotation = flat; v.Threat.localScale = Vector3.one * v.Foot * (1.05f + 0.06f * Mathf.Sin(Time.time * 8)); }
                        if (v.Elite != null)
                        {
                            v.Elite.position = ground + Vector3.up * 0.03f; v.Elite.rotation = Quaternion.Euler(90, Time.time * 40f, 0);
                            v.Elite.localScale = Vector3.one * v.Foot * (1.25f + 0.05f * Mathf.Sin(Time.time * 4));
                        }
                        if (v.Shield != null)
                        {
                            bool on = r.enemies.Exists(o => o.escort && o.hp > 0);
                            if (v.Shield.gameObject.activeSelf != on) v.Shield.gameObject.SetActive(on);
                            if (on) { v.Shield.position = ground + Vector3.up * 1.6f; v.Shield.rotation = flat; v.Shield.localScale = Vector3.one * (v.Foot * 1.3f + Mathf.Sin(Time.time * 3) * 0.4f); }
                        }
                    }
                    // The Long Gun's aim: a thin red line to the wagon it has marked.
                    if (e.windup > 0 && _cars.Count > 0)
                    {
                        int at = Mathf.Clamp(e.aimCar, 0, _cars.Count - 1);
                        if (Random.value < 0.5f) Cinders.Tracer(v.Root.position + Vector3.up * (v.Height * 0.55f), _cars[at].Root.position + Vector3.up * 1.4f, 0.04f, new Color(1f, 0.2f, 0.15f, 0.8f), 0.06f);
                    }
                    // The Mending Wagon patches up the raiders round it.
                    if (Roster.Enemy(e.kind).Heal > 0 && rolling)
                    {
                        v.HealAt -= dt * Pace;
                        if (v.HealAt <= 0)
                        {
                            v.HealAt = 0.7f;
                            foreach (var kv in _foeViews)
                            {
                                var o = kv.Value; if (o == v || o.E == null || o.E.hp <= 0 || o.E.hp >= o.E.hpMax) continue;
                                if ((o.At - v.At).sqrMagnitude > 144) continue;
                                Cinders.Arc(v.Root.position + Vector3.up * (v.Height * 0.7f), o.Root.position + Vector3.up * (o.Height * 0.5f), new Color(0.35f, 1f, 0.45f), 0.18f, 0.3f);
                                Cinders.Mend(o.Root.position + Vector3.up * (o.Height * 0.5f));
                            }
                        }
                    }
                    foreach (var st in v.Striders) st.Moving = moving && e.stun <= 0;
                    v.Punch = Mathf.MoveTowards(v.Punch, 0, dt * 8);
                    if (v.Body != null) v.Body.localScale = new Vector3(1 + 0.16f * v.Punch, 1 - 0.12f * v.Punch, 1 + 0.16f * v.Punch) * v.Size;      // a hit squashes it for a moment
                    bool hurt = e.hp < e.hpMax;
                    if (v.Bar.gameObject.activeSelf != hurt) v.Bar.gameObject.SetActive(hurt);
                    if (hurt)
                    {
                        v.Bar.position = v.Root.position + Vector3.up * (v.Height + 0.5f);
                        v.Bar.rotation = TrackCamera.Instance.transform.rotation;
                        float f = Mathf.Clamp01((float)(e.hp / e.hpMax));
                        v.Spread.localScale = new Vector3(f * 0.94f, 0.66f, 1); v.Spread.localPosition = new Vector3(-(1 - f) * 0.47f, 0, -0.01f);
                    }
                    if (rolling && moving && Random.value < dt * 5 * v.Bob) Cinders.Smoke(v.At + new Vector3(0, 0.2f, 0), new Color(_kick.r, _kick.g, _kick.b, Mathf.Max(0.45f, _kick.a)), 0.9f, new Vector3(-_speed * 0.3f, 1.2f, 0));      // the ground's own dust: red earth, salt, snow
                }
            foreach (var kv in _foeViews) if (kv.Value.Seen == 0) _gone.Add(kv.Key);
            foreach (int id in _gone) { Destroy(_foeViews[id].Root.gameObject); _foeViews.Remove(id); }
            // Raiders are carried back with the ground when the train rolls: what the simulation calls standing still
            // is keeping pace, so nothing more to do here.

            Cinders.Mark(r != null && r.mark != 0 && _foeViews.ContainsKey(r.mark) ? (Vector3?)_foeViews[r.mark].At : null);
            Cinders.Tick(dt);
        }

        // ---- what the simulation reports ----

        void OnFired(int car, double x, double z, bool crit)
        {
            if (car < 0 || car >= _cars.Count) return;
            var v = _cars[car]; var r = S.Run;
            var def = Roster.Car(r.cars[car].type);
            var from = v.Root.position + v.Muzzle;
            var to = new Vector3((float)x, 1.1f, (float)z);
            v.Flash = 1;
            v.GunYaw = Mathf.Atan2(to.x - v.Root.position.x, to.z) * Mathf.Rad2Deg - 90;
            if (def.Aim == Aim.Around)
            {
                for (int i = 0; i < 6; i++) { float a = Random.value * Mathf.PI * 2; Cinders.Flame(v.Root.position + new Vector3(Mathf.Cos(a) * 2, 1.2f, Mathf.Sin(a) * 1.4f), new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * (float)def.Range * 1.6f); }
                if (Random.value < 0.25f) Calliope.Play("flame", 0.18f, Random.Range(0.9f, 1.1f));
                return;
            }
            if (def.Id == "mortar") v.Dip = 1; else if (def.Flight > 0 || def.Id == "engine") v.Kick = 1;
            if (def.Flight > 0)
            {
                Cinders.Shell(from, to, (float)def.Flight / Mathf.Max(0.2f, Pace), def.Id == "mortar" ? 14 : 4);
                Cinders.Flash(from, 1.6f); Cinders.Smoke(from, new Color(0.9f, 0.9f, 0.9f, 0.6f), 1.4f, Vector3.up * 2);
                Calliope.Play("cannon", 0.5f, def.Id == "mortar" ? 0.7f : Random.Range(0.92f, 1.08f));
                if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.12f);
                return;
            }
            if (def.Chain > 0)
            {
                Cinders.Bolt(_lastBolt.HasValue && Time.time - _boltAt < 0.02f ? _lastBolt.Value : from, to); _lastBolt = to; _boltAt = Time.time;
                for (int k = 0; k < 2; k++) { var fork = to + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-0.6f, 0.9f), Random.Range(-1.6f, 1.6f)); Cinders.Arc(to, fork, new Color(0.6f, 0.9f, 1f), 0.16f, 0.1f); }
                Calliope.Play("zap", 0.25f, Random.Range(0.9f, 1.2f)); return;
            }
            if (def.Id == "gatling" && Random.value < 0.6f) Cinders.Brass(v.Root.position + v.GunBase + Vector3.up * 0.5f, new Vector3(Random.Range(-0.3f, 0.3f), 0, -1));
            bool heavy = def.Id == "rifle" || def.Id == "engine";
            Cinders.Tracer(from, to, heavy ? 0.16f : 0.09f, crit ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.92f, 0.55f));
            Cinders.Flash(from, heavy ? 1.1f : 0.7f);
            if (heavy || Random.value < 0.34f) Calliope.Play(heavy ? "rifle" : "shot", heavy ? 0.4f : 0.2f, Random.Range(0.9f, 1.12f));
        }
        Vector3? _lastBolt; float _boltAt;

        void OnHit(EnemyState e, double damage, bool crit)
        {
            FoeView v;
            if (!_foeViews.TryGetValue(e.id, out v)) return;
            Cinders.Spark(v.At + Vector3.up * (v.Height * 0.5f));
            v.Punch = 1;
            if (crit && Cab.Instance != null) Cab.Instance.Pop(v.At + Vector3.up * v.Height, Readout.Count(damage) + "!", new Color(1f, 0.78f, 0.25f), 34);
        }

        void OnFell(EnemyState e, double scrip)
        {
            FoeView v;
            var at = _foeViews.TryGetValue(e.id, out v) ? v.At : new Vector3((float)e.x, 0, (float)e.z);
            bool boss = Roster.Enemy(e.kind).Boss;
            Cinders.Burst(at + Vector3.up, boss ? 9 : 2.2f, boss ? new Color(1f, 0.6f, 0.2f) : new Color(0.9f, 0.8f, 0.6f));
            for (int i = 0; i < (boss ? 16 : 3); i++) Cinders.Smoke(at + Random.insideUnitSphere * (boss ? 3 : 0.8f) + Vector3.up, new Color(0.7f, 0.62f, 0.5f, 0.6f), boss ? 3 : 1.3f, new Vector3(Random.Range(-2f, 2f), 3, Random.Range(-2f, 2f)));
            if (Cab.Instance != null && (boss || e.id % 3 == 0)) Cab.Instance.Pop(at + Vector3.up * 2.5f, "+" + Readout.Count(System.Math.Max(1, scrip)), new Color(0.55f, 0.95f, 0.5f), boss ? 46 : 28);
            if (boss) { Calliope.Play("boom", 0.9f, 0.7f); Footplate.Cheer(); SlowMo.Hit(1.1f, 0.22f); if (TrackCamera.Instance != null) { TrackCamera.Instance.Shake(0.8f); TrackCamera.Instance.Punch(0.14f); } }
            else if (Random.value < 0.4f) Calliope.Play("fall", 0.22f, Random.Range(0.85f, 1.2f));
        }

        void OnBurst(double x, double z, double wide)
        {
            var at = new Vector3((float)x, 0.3f, (float)z);
            Cinders.Burst(at, (float)wide, new Color(1f, 0.62f, 0.22f));
            for (int i = 0; i < 5; i++) Cinders.Smoke(at + Random.insideUnitSphere * (float)wide * 0.4f + Vector3.up * 0.6f, new Color(0.55f, 0.48f, 0.4f, 0.65f), (float)wide * 0.55f, new Vector3(Random.Range(-2f, 2f), 4, Random.Range(-2f, 2f)));
            Calliope.Play("boom", 0.45f, Random.Range(0.9f, 1.15f));
            if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.25f);
        }

        void OnStruck(int car, double damage)
        {
            if (car < 0 || car >= _cars.Count) return;
            _cars[car].Hurt = 1;
            Cinders.Spark(_cars[car].Root.position + new Vector3(Random.Range(-2f, 2f), 1.4f, Random.Range(-1f, 1f)));
            if (Random.value < 0.3f) Calliope.Play("clang", 0.3f, Random.Range(0.85f, 1.15f));
            if (car == 0) { Daylight.Flash = Mathf.Max(Daylight.Flash, 0.15f); if (Cab.Instance != null) Cab.Instance.HullHit(); }
        }

        void OnRunOver()
        {
            if (_cars.Count == 0) return;
            var at = _cars[0].Root.position + Vector3.up * 2;
            Cinders.Burst(at, 10, new Color(1f, 0.55f, 0.2f));
            for (int i = 0; i < 20; i++) Cinders.Smoke(at + Random.insideUnitSphere * 3, new Color(0.15f, 0.13f, 0.13f, 0.8f), 3.5f, new Vector3(Random.Range(-3f, 3f), 5, Random.Range(-3f, 3f)));
            Calliope.Play("boom", 1f, 0.6f); Footplate.Thud();
            if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(1f);
        }

        void OnWarning(double x, double z, double radius, double seconds)
        {
            int car = 0; float near = float.MaxValue;
            for (int i = 0; i < _cars.Count; i++) { float d = Mathf.Abs(_cars[i].Root.localPosition.x - (float)x); if (d < near) { near = d; car = i; } }
            var tl = new Tele { Ring = Cinders.Disc(_fx, new Color(1f, 0.2f, 0.12f, 1f), true), Spread = Cinders.Disc(_fx, new Color(1f, 0.15f, 0.1f, 0.35f), false), Life = (float)seconds, Max = (float)seconds, Size = (float)radius * 2.2f, Car = car };
            _teles.Add(tl);
            Calliope.Play("clang", 0.5f, 0.55f);
            if (Cab.Instance != null && _cars.Count > car) Cab.Instance.Pop(_cars[car].Root.position + Vector3.up * 5, "INCOMING!", new Color(1f, 0.35f, 0.25f), 36);
        }

        /// <summary>
        /// What a boss is about to do, drawn plainly: while the Long Gun aims, a red line runs from it to the wagon it has
        /// marked and that wagon and the two beside it (the shot lands on all three) swell and shrink in time; while the
        /// Convoy's escort rides, a gold tether runs from each war wagon to the boss (that is what shields it).
        /// </summary>
        void TellBosses(RunState r, bool rolling)
        {
            int aimAt = -1; float pulse = 0;
            if (r != null && rolling)
                foreach (var e in r.enemies)
                {
                    if (e.hp <= 0) continue;
                    FoeView v;
                    if (e.windup > 0 && e.aimCar >= 0 && e.aimCar < _cars.Count && _foeViews.TryGetValue(e.id, out v))
                    {
                        aimAt = e.aimCar;
                        float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 14);
                        pulse = beat;
                        var from = v.At + Vector3.up * (v.Height * 0.7f + 0.8f);
                        var to = _cars[aimAt].Root.position + Vector3.up * 1.6f;
                        Cinders.Tracer(from, to, 0.18f + 0.12f * beat, new Color(1f, 0.2f, 0.1f, 0.7f + 0.3f * beat), Time.deltaTime * 1.6f);
                    }
                    else if (e.escort)
                    {
                        var boss = r.enemies.Find(o => o.hp > 0 && Roster.Enemy(o.kind).Boss);
                        FoeView bv;
                        if (boss != null && _foeViews.TryGetValue(e.id, out v) && _foeViews.TryGetValue(boss.id, out bv))
                            Cinders.Tracer(v.At + Vector3.up * 1.4f, bv.At + Vector3.up * 1.8f, 0.05f, new Color(1f, 0.8f, 0.3f, 0.55f), Time.deltaTime * 1.6f);
                    }
                }
            for (int i = 0; i < _cars.Count; i++)
            {
                float want = aimAt >= 0 && Mathf.Abs(i - aimAt) <= 1 ? 1 + 0.06f * pulse : 1;
                _cars[i].Root.localScale = Vector3.one * want;
            }
        }

        void OnPresent(int n)
        {
            if (_present == null) return;
            var at = _present.position;
            for (int i = 0; i < 14; i++) Cinders.Spark(at + Random.insideUnitSphere * 0.6f);
            if (Cab.Instance != null) Cab.Instance.Pop(at + Vector3.up * 2.5f, "PRESENT DELIVERED!", new Color(1f, 0.85f, 0.35f), 44, 1.8f);
        }

        void OnSpoiled(EnemyState e)
        {
            foreach (var tl in _teles) { Destroy(tl.Ring.gameObject); Destroy(tl.Spread.gameObject); }
            _teles.Clear();
            FoeView v;
            if (_foeViews.TryGetValue(e.id, out v) && Cab.Instance != null) Cab.Instance.Pop(v.At + Vector3.up * (v.Height + 1), "AIM SPOILED!", new Color(0.6f, 0.9f, 1f), 40);
        }

        void OnMile(int mile, double steel)
        {
            if (Cab.Instance != null && _cars.Count > 0) Cab.Instance.Pop(_cars[0].Root.position + Vector3.up * 6, "+" + Readout.Count(steel) + " steel", new Color(0.8f, 0.9f, 1f), 36);
        }

        /// <summary>The whistle: steam bursting from under every car and a ring rolling out over the ground.</summary>
        public void WhistleFx()
        {
            for (int i = 0; i < _cars.Count; i++)
            {
                var at = _cars[i].Root.position;
                Cinders.Burst(at + Vector3.up * 0.5f, (float)Roster.WhistleRange * 0.9f, new Color(0.95f, 0.97f, 1f));
                for (int k = 0; k < 10; k++)
                {
                    float a = Random.value * Mathf.PI * 2;
                    Cinders.Smoke(at + new Vector3(Mathf.Cos(a) * 2.5f, 0.8f, Mathf.Sin(a) * 1.5f), new Color(1f, 1f, 1f, 0.75f), 2.2f, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * 9f);
                }
            }
            if (_cars.Count > 0) Cinders.Smoke(_cars[0].Root.position + new Vector3(0.6f, 4.2f, 0), new Color(1f, 1f, 1f, 0.9f), 3f, Vector3.up * 9);
            // Everyone it threw back goes head over heels, in a beat of slow motion.
            foreach (var kv in _foeViews)
            {
                var f = kv.Value;
                if (f.E == null || f.E.stun <= 0 || Roster.Enemy(f.E.kind).Boss) continue;
                f.Tumble = 1; f.TumbleSide = f.At.z >= 0 ? 1 : -1;
            }
            SlowMo.Hit(0.6f, 0.35f);
            if (TrackCamera.Instance != null) TrackCamera.Instance.Punch(0.08f);
        }

        /// <summary>The raider nearest a point on the screen (within a thumb's width), or 0.</summary>
        public int Pick(Vector2 screen)
        {
            var cam = TrackCamera.Instance.Cam; int best = 0; float near = Screen.height * 0.09f;
            foreach (var kv in _foeViews)
            {
                var p = cam.WorldToScreenPoint(kv.Value.At + Vector3.up * kv.Value.Height * 0.5f);
                if (p.z <= 0) continue;
                float d = Vector2.Distance(screen, p);
                if (d < near) { near = d; best = kv.Key; }
            }
            return best;
        }

        // ---- pictures of the cars, for the interface ----

        readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        /// <summary>A picture of a car with its weapon, rendered once from the real model.</summary>
        public Sprite Icon(string type)
        {
            Sprite sp;
            if (type == "engine" && S != null) type = "engine@" + SkinNow;      // the engine's picture wears its livery
            string iconKey = type + "#" + (S != null && !type.StartsWith("engine") ? S.CarTier(type) + "@" + SkinNow : "0");      // a wagon its plates and paint
            if (_icons.TryGetValue(iconKey, out sp)) return sp;
            var stage = new GameObject("IconStage").transform;
            stage.position = new Vector3(0, -900, 0);
            var v = new CarView { Root = new GameObject(type).transform };
            v.Root.SetParent(stage, false);
            BuildCar(v, type);
            if (v.Gun != null) v.Gun.localRotation = Quaternion.Euler(0, v.AimOffset, 0);
            return _icons[iconKey] = Snap(stage);
        }

        /// <summary>A raider's picture, for the Wanted board.</summary>
        public Sprite FoeIcon(string kind)
        {
            Sprite sp;
            string iconKey = "foe:" + kind;
            if (_icons.TryGetValue(iconKey, out sp)) return sp;
            if (Roster.Enemy(kind) == null) return null;
            var stage = new GameObject("IconStage").transform;
            stage.position = new Vector3(0, -900, 0);
            var v = BuildFoe(new EnemyState { id = 7, kind = kind });
            v.Root.SetParent(stage, false); v.Root.localPosition = Vector3.zero; v.Root.localRotation = Quaternion.Euler(0, 90, 0);
            foreach (var t in new[] { v.Bar, v.Shadow, v.Threat, v.Shield, v.Elite }) if (t != null) t.gameObject.SetActive(false);
            return _icons[iconKey] = Snap(stage);
        }

        /// <summary>Renders what stands on the stage to a small picture, then clears the stage away.</summary>
        static Sprite Snap(Transform stage)
        {
            Sprite sp;
            var b = new Bounds(stage.position, Vector3.zero); bool any = false;
            foreach (var r in stage.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            var camGo = new GameObject("IconCam"); camGo.transform.SetParent(stage, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = Mathf.Max(b.size.x * 0.56f, b.size.y * 0.75f);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 80; cam.enabled = false;
            var rot = Quaternion.Euler(22, 28, 0);
            cam.transform.rotation = rot; cam.transform.position = b.center - rot * Vector3.forward * 30;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            data.renderPostProcessing = false; data.renderShadows = false;
            const int N = 256;
            var rt = RenderTexture.GetTemporary(N, N, 24, RenderTextureFormat.ARGB32);
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            cam.targetTexture = rt; cam.Render();
            RenderSettings.fog = fog;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, N, N), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            DestroyImmediate(stage.gameObject);
            sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
            return sp;
        }

        /// <summary>Where a car is, for the interface (signs over wagons).</summary>
        public Vector3 CarPosition(int index) { return index >= 0 && index < _cars.Count ? _cars[index].Root.position : Vector3.zero; }
    }
}
