using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ironclad.Game
{
    /// <summary>
    /// The light over the frontier and the finish on the picture. A run turns slowly through morning, a high noon, a
    /// golden dusk and a blue night that stays readable; the deep cutting keeps the sun off; lightning flashes; and when
    /// the hull runs low the edges of the picture beat red. ACES tone, a little bloom (more at night), a touch of extra
    /// contrast and colour, a faint vignette, and shadows long enough to cover the whole fight.
    /// </summary>
    public sealed class Daylight : MonoBehaviour
    {
        /// <summary>Lightning: set to 1 and it fades in a blink.</summary>
        public static float Flash;
        /// <summary>How bad things are (TrainView sets it from the hull); <see cref="Danger"/> follows it smoothly.</summary>
        public static float DangerWant;
        public static float Danger { get; private set; }
        /// <summary>The line's haze colour by day (TrainView sets it per line).</summary>
        public static Color FogBase = new Color(0.86f, 0.8f, 0.68f);
        /// <summary>Time of day, 0..1: morning, noon around 0.42, dusk about 0.56, night 0.68 to 0.9, then dawn.</summary>
        public static float Day = 0.12f;
        /// <summary>1 inside the deep cutting, where the rock walls shade the line.</summary>
        public static float ShadeWant;
        /// <summary>0 by day .. 1 at night (the headlamp, the lamps).</summary>
        public static float Night { get; private set; }

        struct Hour
        {
            public float At, Power, Height, Dark;
            public Color Sun, Sky, Haze;
            public Hour(float at, Color sun, float power, float height, float dark, Color sky, Color haze)
            { At = at; Sun = sun; Power = power; Height = height; Dark = dark; Sky = sky; Haze = haze; }
        }

        static readonly Color Morning = new Color(1f, 0.93f, 0.8f), MorningSky = new Color(0.67f, 0.71f, 0.81f);
        static readonly Color Moon = new Color(0.55f, 0.66f, 1f), NightSky = new Color(0.3f, 0.37f, 0.6f), NightHaze = new Color(0.2f, 0.25f, 0.42f);
        static readonly Hour[] Hours =
        {
            new Hour(0f, Morning, 1.4f, 38f, 0f, MorningSky, Color.white),
            new Hour(0.42f, new Color(1f, 0.95f, 0.86f), 1.45f, 58f, 0f, new Color(0.69f, 0.74f, 0.84f), Color.white),
            new Hour(0.56f, new Color(1f, 0.62f, 0.36f), 1.15f, 16f, 0.35f, new Color(0.66f, 0.52f, 0.56f), new Color(1.05f, 0.72f, 0.6f)),
            new Hour(0.68f, Moon, 0.8f, 50f, 1f, NightSky, NightHaze),
            new Hour(0.9f, Moon, 0.8f, 50f, 1f, NightSky, NightHaze),
            new Hour(1f, Morning, 1.4f, 38f, 0f, MorningSky, Color.white),
        };

        // The light thrown up off the ground: sagebrush at the horizon, red earth below; dusky blues at night.
        static readonly Color Sage = new Color(0.6f, 0.57f, 0.47f), RedEarth = new Color(0.35f, 0.27f, 0.2f);
        static readonly Color NightSage = new Color(0.3f, 0.33f, 0.48f), NightEarth = new Color(0.13f, 0.13f, 0.21f);

        /// <summary>The first frame's light: three-tone ambient from the morning and the line's dust haze.</summary>
        public static void Prime()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = MorningSky;
            RenderSettings.ambientEquatorColor = Sage;
            RenderSettings.ambientGroundColor = RedEarth;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogBase;
            RenderSettings.fogStartDistance = 170;
            RenderSettings.fogEndDistance = 520;
            Shader.SetGlobalFloat("_NightGlow", 0);
        }

        Light _sun;
        Bloom _bloom;
        ColorAdjustments _grade;
        Vignette _edges;
        float _clock = 0.12f, _shade;

        public static Daylight Create(Camera cam, Light sun)
        {
            var go = new GameObject("Daylight");
            var day = go.AddComponent<Daylight>();
            day._sun = sun;

            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 420;
                urp.shadowCascadeCount = 2;
            }

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            day._bloom = profile.Add<Bloom>();
            day._bloom.scatter.Override(0.6f);
            day._grade = profile.Add<ColorAdjustments>();
            day._grade.contrast.Override(12f);
            day._grade.saturation.Override(12f);
            day._edges = profile.Add<Vignette>();
            day._edges.smoothness.Override(0.5f);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.profile = profile;
            day.Apply(0, 0f);
            return day;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Flash = Mathf.MoveTowards(Flash, 0, 7f * dt);
            // The clock turns the short way round towards the wanted hour, never jumping.
            float behind = Mathf.Repeat(Mathf.Repeat(Day, 1f) - _clock + 0.5f, 1f) - 0.5f;
            _clock = Mathf.Repeat(_clock + Mathf.Clamp(behind, -0.25f, 0.25f) * Mathf.Min(1f, 1.5f * dt), 1f);
            _shade = Mathf.MoveTowards(_shade, ShadeWant, 0.8f * dt);
            float speed = DangerWant > Danger ? 1.5f : 0.6f;
            Danger = Mathf.MoveTowards(Danger, Mathf.Clamp01(DangerWant), speed * dt);

            int h = 0;
            while (h < Hours.Length - 2 && _clock > Hours[h + 1].At) h++;
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Hours[h].At, Hours[h + 1].At, _clock));
            Apply(h, k);
        }

        void Apply(int h, float k)
        {
            Hour a = Hours[h], b = Hours[h + 1];
            Night = Mathf.Lerp(a.Dark, b.Dark, k);
            if (_sun != null)
            {
                _sun.color = Color.Lerp(a.Sun, b.Sun, k);
                _sun.intensity = Mathf.Lerp(a.Power, b.Power, k) * (1f - 0.35f * _shade) + 2.5f * Flash;
                _sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(a.Height, b.Height, k), -128f + 70f * _clock, 0);
                _sun.shadowStrength = Mathf.Lerp(0.85f, 0.55f, Night);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(a.Sky, b.Sky, k) * (1f - 0.2f * _shade);
            RenderSettings.ambientEquatorColor = Color.Lerp(Sage, NightSage, Night);
            RenderSettings.ambientGroundColor = Color.Lerp(RedEarth, NightEarth, Night);
            Color haze = FogBase * Color.Lerp(a.Haze, b.Haze, k);
            haze.a = 1;
            RenderSettings.fogColor = haze;
            if (TrackCamera.Instance != null) TrackCamera.Instance.Cam.backgroundColor = haze;
            if (RenderSettings.skybox != null) RenderSettings.skybox.SetFloat("_Exposure", Mathf.Lerp(1.05f, 0.3f, Night));

            Shader.SetGlobalFloat("_CloudShade", 0.26f * (1f - Night));
            Shader.SetGlobalFloat("_NightGlow", Mathf.Clamp01(1.4f * Night - 0.2f));
            _bloom.intensity.Override(Mathf.Lerp(0.18f, 0.7f, Night));
            _bloom.threshold.Override(Mathf.Lerp(1.5f, 1.0f, Night));
            _grade.postExposure.Override(Mathf.Lerp(0.1f, 0.25f, Night));

            // Low hull: the edges flush red and pulse, quicker the worse it gets.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(5f, 9f, Danger));
            _edges.color.Override(Color.Lerp(Color.black, new Color(0.62f, 0.02f, 0.02f), Mathf.Clamp01(1.6f * Danger)));
            _edges.intensity.Override(0.2f + Danger * (0.18f + 0.12f * pulse));
        }
    }
}
