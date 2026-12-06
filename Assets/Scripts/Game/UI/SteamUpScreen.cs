using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// The screen while the engine raises steam at launch: the key art, IRONCLAD on a bolted nameboard, a pressure
    /// gauge whose needle climbs with the real progress, a footplate tip, and the studio's mark. It lifts away once
    /// the yard is built and it has been up long enough to read the tip.
    /// </summary>
    public sealed class SteamUpScreen : MonoBehaviour
    {
        /// <summary>0..1, set by <see cref="IroncladGame"/> as each part of the yard is built.</summary>
        public float Progress;
        /// <summary>Set when everything is built: the needle runs to the top and the screen lifts.</summary>
        public bool Done;

        static readonly string[] FootplateTips =
        {
            "Raiders from behind reach the last wagon first. Couple something tough there.",
            "A Supply Car makes the wagons either side of it fire faster.",
            "Scrip is only good for this run. Spend it before the next station.",
            "The whistle throws back every raider near the train.",
            "Tap a raider and every gun swings onto it.",
            "Every tenth mile there's a station, and a card that lasts the run.",
            "Patrols bring steel back to the depot while you're away.",
            "Throw the switch before the junction: each branch fights differently.",
            "Shovel when the needle is on the gold mark. Five in a row is full steam.",
        };

        static readonly string[] ChristmasTips =
        {
            "The first run each day carries a present on the engine. Get it to mile 5.",
            "Twelve presents this Christmas. The twelfth is the Holly & Ivy livery.",
            "The Snowbound Pass pays double steel, and the drifts slow the raiders down.",
            "December's weekly trials run on Christmas rules.",
        };

        const float MinSeconds = 2.2f, NeedleFrom = 120f, NeedleTo = -120f;

        CanvasGroup _veil;
        RectTransform _needle;
        Text _reading;
        float _gauge, _age, _lift;

        public static SteamUpScreen Show()
        {
            var screen = new GameObject("Steam up").AddComponent<SteamUpScreen>();
            screen.Build();
            return screen;
        }

        void Build()
        {
            var root = Plates.Canvas("Steam up canvas", transform);
            root.GetComponent<Canvas>().sortingOrder = 100;
            _veil = root.gameObject.AddComponent<CanvasGroup>();

            var ground = Plates.Swatch("Ground", root, new Color(0.24f, 0.17f, 0.12f));
            ground.rectTransform.Spread();
            ground.raycastTarget = true;
            var today = System.DateTime.Now;
            bool yule = Ironclad.Core.Railroad.InSeason(today);
            var key = (yule ? Resources.Load<Sprite>("UI/Loading/hero_christmas") : null) ?? Resources.Load<Sprite>("UI/Loading/hero");
            if (key != null)
            {
                var art = Plates.Swatch("Key art", root, Color.white);
                art.sprite = key;
                art.rectTransform.Spread();
                var fit = art.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = key.rect.width / key.rect.height;
            }
            var dusk = Plates.Swatch("Dusk", root, new Color(0.1f, 0.07f, 0.05f, 0.35f)).rectTransform;
            dusk.Strip(false, 0, 520);

            var board = Plates.Nameboard("Nameboard", root, Plates.Ink).rectTransform;
            board.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1180, 230));
            var name = Plates.Lettering("Name", board, "IRONCLAD", 160, new Color(0.96f, 0.84f, 0.55f));
            name.rectTransform.Spread(12);
            name.Inked(5f);
            var line = Plates.Painted("Line", root, "tag", yule ? new Color(0.16f, 0.5f, 0.27f) : Plates.Red, 30).rectTransform;
            int left = 27 - today.Day;
            line.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -350), new Vector2(yule ? 700 : 480, 84));
            Plates.Lettering("Line text", line, yule ? "CHRISTMAS  ·  " + left + (left == 1 ? " DAY LEFT" : " DAYS LEFT") : "RAIL DEFENCE", 46, Color.white).rectTransform.Spread(6);

            BuildGauge(root);

            var tipBoard = Plates.Painted("Tip", root, "plate", new Color(0.16f, 0.12f, 0.1f, 0.92f), 36).rectTransform;
            tipBoard.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(1240, 84));      // at the bottom, just above an iPhone's home bar (about 50 units)
            var tip = Plates.Lettering("Tip text", tipBoard, (yule && Random.value < 0.6f ? ChristmasTips[Random.Range(0, ChristmasTips.Length)] : FootplateTips[Random.Range(0, FootplateTips.Length)]), 32, new Color(0.95f, 0.9f, 0.8f), TextAnchor.MiddleCenter, false);
            tip.rectTransform.Spread(10);

            var studio = Plates.Swatch("Studio", root, new Color(0.05f, 0.09f, 0.17f, 1f), true).rectTransform;
            studio.Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-36, 30), new Vector2(260, 152));
            var mark = Resources.Load<Sprite>("UI/Brand/rushingtech");
            if (mark != null)
            {
                var logo = Plates.Swatch("Mark", studio, Color.white);
                logo.sprite = mark;
                logo.preserveAspect = true;
                logo.rectTransform.Spread(8);
            }
            else Plates.Lettering("Studio name", studio, "RUSHING\nTECHNOLOGIES", 30, Color.white).rectTransform.Spread();
        }

        const float GaugeY = 404;

        /// <summary>A round brass pressure gauge with a red needle, and the reading under it.</summary>
        void BuildGauge(RectTransform root)
        {
            var face = Plates.Swatch("Gauge", root, new Color(0.78f, 0.6f, 0.28f), true).rectTransform;
            // Under the RAIL DEFENCE plate (its bottom 940 - 434 = 506 up on a wide phone, where the canvas is 940 tall): 316 to 492.
            face.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(-150, GaugeY), new Vector2(176, 176));      // the reading beside it
            var dial = Plates.Swatch("Dial", face, new Color(0.97f, 0.93f, 0.84f), true).rectTransform;
            dial.Spread(14);
            for (int i = 0; i <= 8; i++)
            {
                float angle = Mathf.Lerp(NeedleFrom, NeedleTo, i / 8f);
                var mark = Plates.Swatch("Mark", dial, i >= 6 ? new Color(0.75f, 0.2f, 0.15f) : new Color(0.2f, 0.16f, 0.13f)).rectTransform;
                mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 0.5f);
                mark.pivot = new Vector2(0.5f, -3.0f);
                mark.sizeDelta = new Vector2(5, 18);
                mark.anchoredPosition = Vector2.zero;
                mark.localRotation = Quaternion.Euler(0, 0, angle);
            }
            _needle = Plates.Swatch("Needle", dial, new Color(0.8f, 0.16f, 0.12f)).rectTransform;
            _needle.anchorMin = _needle.anchorMax = new Vector2(0.5f, 0.5f);
            _needle.pivot = new Vector2(0.5f, 0.1f);
            _needle.sizeDelta = new Vector2(8, 70);
            _needle.anchoredPosition = Vector2.zero;
            var hub = Plates.Swatch("Hub", dial, new Color(0.3f, 0.24f, 0.18f), true).rectTransform;
            hub.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));

            _reading = Plates.Lettering("Reading", root, "", 40, Color.white, TextAnchor.MiddleLeft);
            _reading.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-40, GaugeY), new Vector2(520, 52));
            _reading.Inked(2.5f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _age += dt;
            // The needle eases after the real progress and keeps creeping, so it never looks stuck; it reaches the top
            // only when the yard is ready.
            float target = Done ? 1f : Mathf.Min(0.92f, Mathf.Max(Progress, _gauge + dt * 0.025f));
            _gauge = Mathf.MoveTowards(_gauge, target, dt * (Done ? 1.5f : 0.65f));
            float shiver = _gauge < 1f ? Mathf.Sin(_age * 23f) * 1.2f : 0f;
            _needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(NeedleFrom, NeedleTo, _gauge) + shiver);
            _reading.text = _gauge >= 0.999f ? "FULL PRESSURE. ALL ABOARD!" : "Raising steam  " + Mathf.RoundToInt(_gauge * 100) + "%";

            if (!Done || _gauge < 0.999f || _age < MinSeconds) return;
            _lift += dt * 2.4f;
            _veil.alpha = 1f - Mathf.Clamp01(_lift);
            if (_lift >= 1f) Destroy(gameObject);
        }
    }
}
