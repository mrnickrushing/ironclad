using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ironclad.Game
{
    /// <summary>
    /// Like the governor on an engine, it holds the pace steady. On a device the 3D view is drawn at most about 2000
    /// pixels across (the HUD stays at full sharpness); if frames keep missing the target it eases the 3D resolution
    /// down in small notches, and lets it back up after a long stretch of easy frames. Battery saver caps it at 30 fps.
    /// The Editor is left alone.
    /// Detail: the full picture (4096 shadows to the horizon, soft edges, ambient occlusion, 4x MSAA) is for phones
    /// that hold 60 with it. Light detail draws the shadows only as far as the camera sees, at 2048 with hard edges,
    /// without ambient occlusion and at 2x MSAA. Android starts on light (mid-range phones ran at 15 to 23 fps on full);
    /// Settings changes it either way.
    /// </summary>
    public sealed class SteamGovernor : MonoBehaviour
    {
        const string SaverPref = "ironclad.battery_saver", DetailPref = "ironclad.detail";
        const int LightShadowMap = 2048, LightMsaa = 2;
        const float LightShadowDistance = 240f;     // the camera's farthest view (190 m back, 47 degrees down) and a margin

        /// <summary>Light detail: on by default on Android, until the player chooses.</summary>
        public static bool LightDetail
        {
            get { int v = PlayerPrefs.GetInt(DetailPref, 0); return v == 0 ? Application.platform == RuntimePlatform.Android : v == 2; }
            set { PlayerPrefs.SetInt(DetailPref, value ? 2 : 1); PlayerPrefs.Save(); ApplyDetail(); }
        }

        // The full picture as the project ships it, read once, so light detail can be turned off again.
        static bool _readFull;
        static int _fullMsaa, _fullShadowMap, _fullCascades;
        static float _fullShadowDistance;

        /// <summary>Sets the pipeline to full or light detail. Never in the Editor, where it would rewrite the asset.</summary>
        public static void ApplyDetail()
        {
            if (Application.isEditor) return;
            ApplyDetailTo(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset, LightDetail);
        }

        /// <summary>The settings themselves (the Editor can try them on a copy).</summary>
        public static void ApplyDetailTo(UniversalRenderPipelineAsset urp, bool light)
        {
            if (urp == null) return;
            if (!_readFull)
            {
                _readFull = true;
                _fullMsaa = urp.msaaSampleCount; _fullShadowMap = urp.mainLightShadowmapResolution;
                _fullCascades = urp.shadowCascadeCount; _fullShadowDistance = urp.shadowDistance;
            }
            urp.msaaSampleCount = light ? Mathf.Min(LightMsaa, _fullMsaa) : _fullMsaa;
            urp.mainLightShadowmapResolution = light ? Mathf.Min(LightShadowMap, _fullShadowMap) : _fullShadowMap;
            urp.shadowCascadeCount = light ? 1 : _fullCascades;
            urp.shadowDistance = light ? Mathf.Min(LightShadowDistance, _fullShadowDistance) : _fullShadowDistance;
            foreach (var data in urp.rendererDataList)
            {
                if (data == null) continue;
                foreach (var feature in data.rendererFeatures)
                    if (feature != null && feature.GetType().Name == "ScreenSpaceAmbientOcclusion") feature.SetActive(!light);
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = light ? LightShadows.Hard : LightShadows.Soft;
        }

        const float LowestScale = 0.6f, Notch = 0.05f, Window = 0.5f;
        const float TargetWidth = 2000f, LateBy = 1.12f, EasyWithin = 1.03f, LateSeconds = 2f, EasySeconds = 20f;

        public static bool LowPower
        {
            get { return PlayerPrefs.GetInt(SaverPref, 0) != 0; }
            set { PlayerPrefs.SetInt(SaverPref, value ? 1 : 0); PlayerPrefs.Save(); SetPace(); }
        }

        /// <summary>The 3D view's share of the screen's resolution (always 1 in the Editor).</summary>
        public static float Scale { get; private set; } = 1f;

        float _best = 1f, _elapsed, _late, _easy;
        int _counted;

        static void SetPace() { Application.targetFrameRate = LowPower ? 30 : 60; }

        void Awake()
        {
            SetPace();
            if (Application.isEditor) { enabled = false; return; }
            ApplyDetail();
            float longest = Mathf.Max(1, Mathf.Max(Screen.width, Screen.height));
            _best = Mathf.Clamp(TargetWidth / longest, LowestScale, 1f);
            Apply(_best);
        }

        void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            _counted++;
            if (_elapsed < Window) return;
            float mean = _elapsed / _counted;
            float allowed = 1f / Mathf.Max(1, Application.targetFrameRate);
            _elapsed = 0;
            _counted = 0;

            if (mean > allowed * LateBy) { _late += Window; _easy = 0; }
            else if (mean < allowed * EasyWithin) { _easy += Window; _late = 0; }
            else { _late = _easy = 0; }

            if (_late >= LateSeconds && Scale - Notch >= LowestScale - 0.001f) { Apply(Scale - Notch); _late = 0; }
            else if (_easy >= EasySeconds && Scale + Notch <= _best + 0.001f) { Apply(Scale + Notch); _easy = 0; }
        }

        static void Apply(float scale)
        {
            Scale = Mathf.Clamp(scale, LowestScale, 1f);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = Scale;
        }

        // Coming back from the background must not count the pause as one enormous frame.
        void OnApplicationPause(bool paused) { _elapsed = 0; _counted = 0; _late = 0; }
    }
}
