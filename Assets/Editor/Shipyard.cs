using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ironclad.EditorTools
{
    /// <summary>
    /// Builds the Xcode project into ./ios (<c>Ironclad.EditorTools.Shipyard.BuildIos()</c>, from Tools/yard.py ship).
    /// Ironclad makes its materials in code, so the shaders it asks for by name are put on the Always Included list
    /// first (a device build would draw them pink otherwise), and every renderer gets ambient occlusion.
    /// </summary>
    public static class Shipyard
    {
        /// <summary>Small shaders only: an always-included shader is compiled in all of its variants.</summary>
        static readonly string[] NamedShaders = { "Ironclad/Frontier", "Ironclad/FxAdd", "Ironclad/FxAlpha", "Skybox/Cubemap" };

        public static string ExportXcode()
        {
#if !UNITY_IOS
            const string wrongTarget = "[Ironclad] iOS build Failed: the Editor is not on the iOS platform (Tools/yard.py ship switches it), so the Xcode project would miss its entitlements and AdMob id";
            Debug.LogError(wrongTarget);
            return wrongTarget;
#else
            Time.timeScale = 1f;
            Debug.Log("[Ironclad] " + AddOcclusion());
            KeepShaders();
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes) if (scene.enabled) scenes.Add(scene.path);
            if (scenes.Count == 0) scenes.Add("Assets/Scenes/SampleScene.unity");
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = "ios",
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
            };
            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            string line = string.Format("[Ironclad] iOS build {0} in {1}, {2} errors, {3} MB",
                summary.result, summary.totalTime, summary.totalErrors, summary.totalSize / (1024 * 1024));
            Debug.Log(line);
            return line;
#endif
        }

        static void KeepShaders()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var kept = settings.FindProperty("m_AlwaysIncludedShaders");
            var present = new HashSet<Object>();
            for (int i = 0; i < kept.arraySize; i++) present.Add(kept.GetArrayElementAtIndex(i).objectReferenceValue);
            foreach (string name in NamedShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning("[Ironclad] no shader called " + name); continue; }
                if (!present.Add(shader)) continue;
                int at = kept.arraySize;
                kept.InsertArrayElementAtIndex(at);
                kept.GetArrayElementAtIndex(at).objectReferenceValue = shader;
            }
            settings.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Screen-space ambient occlusion on each URP renderer that hasn't got it: soft contact shadow under
        /// wagons, raiders and rocks. Safe to run again.</summary>
        [MenuItem("Ironclad/Add ambient occlusion")]
        public static string AddOcclusion()
        {
            var featureType = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (featureType == null) return "this URP has no ambient occlusion feature";
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || data.rendererFeatures.Exists(f => f != null && f.GetType() == featureType)) continue;
                var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(featureType);
                feature.name = "Contact shadow";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
                var tuning = new SerializedObject(feature);
                foreach (var (path, value) in new[] { ("m_Settings.Radius", 2.2f), ("m_Settings.Intensity", 1.6f), ("m_Settings.DirectLightingStrength", 0.35f), ("m_Settings.Falloff", 400f) })
                {
                    var field = tuning.FindProperty(path);
                    if (field != null) field.floatValue = value;
                }
                tuning.ApplyModifiedProperties();
                EditorUtility.SetDirty(data);
                count++;
            }
            AssetDatabase.SaveAssets();
            return "ambient occlusion on " + count + " new renderer(s)";
        }
    }
}
