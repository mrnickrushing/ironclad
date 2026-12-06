using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ironclad.EditorTools
{
    /// <summary>
    /// Builds the Xcode project into ./ios (<c>Ironclad.EditorTools.Shipyard.ExportXcode()</c>, from Tools/yard.py ship)
    /// and the Google Play App Bundle into ./android/ironclad.aab (<c>Shipyard.BuildPlayBundle()</c>, run in batch mode by
    /// Tools/android-build.sh).
    /// Ironclad makes its materials in code, so the shaders it asks for by name are put on the Always Included list
    /// first (a device build would draw them pink otherwise), and every renderer gets ambient occlusion.
    /// </summary>
    public static class Shipyard
    {
        /// <summary>Small shaders only: an always-included shader is compiled in all of its variants.</summary>
        static readonly string[] NamedShaders = { "Ironclad/Frontier", "Ironclad/FxAdd", "Ironclad/FxAlpha", "Skybox/Cubemap" };

        /// <param name="run">The exporter's id for this export (Tools/yard.py ship): it is in the report line and, on success
        /// only, in ios/BUILD_RUN, so an older export or an older report can't pass for this one.</param>
        public static string ExportXcode(string run = "")
        {
            string tag = " (run " + run + ")";      // every report of this export carries its id, failures too: the wrapper stops waiting at once
#if !UNITY_IOS
            string wrongTarget = "[Ironclad] iOS build Failed: the Editor is not on the iOS platform (Tools/yard.py ship switches it), so the Xcode project would miss its entitlements and AdMob id" + tag;
            Debug.LogError(wrongTarget);
            return wrongTarget;
#else
            try
            {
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
                    summary.result, summary.totalTime, summary.totalErrors, summary.totalSize / (1024 * 1024)) + tag;
                if (summary.result == BuildResult.Succeeded && !string.IsNullOrEmpty(run)) File.WriteAllText("ios/BUILD_RUN", run);
                Debug.Log(line);
                return line;
            }
            catch (System.Exception e)
            {
                string failed = "[Ironclad] iOS build Failed: " + e.GetType().Name + ": " + e.Message.Replace("\n", " ") + tag;
                Debug.LogError(failed);
                return failed;
            }
#endif
        }

        // ---- Google Play ----

        /// <summary>The Play package name: the iOS bundle id, and it can never change once a build is uploaded.</summary>
        public const string PlayPackage = "com.rushingtech.ironclad";
        /// <summary>The API level Play asks of new apps and updates, and the oldest Android the game installs on.</summary>
        public const int PlayTargetApi = 36, PlayMinApi = 24;
        public const string PlayBundle = "android/ironclad.aab";
        /// <summary>The white engine Android shows in the status bar for reminders (Tools/art/notice_icon.py; LineNotices: "icon_0").</summary>
        public const string NoticeIcon = "Assets/Icon/notice_small.png";
        /// <summary>The app icon, and the two layers of Android's adaptive icon made from it (Tools/art/adaptive_icon.py).</summary>
        const string AppIcon = "Assets/Icon/icon.png", AdaptiveBack = "Assets/Icon/adaptive_back.png", AdaptiveFront = "Assets/Icon/adaptive_front.png";

        /// <summary>The Android player settings Play needs: package name, 64-bit IL2CPP only, the API levels, the classic
        /// activity (AdMob and RevenueCat expect it) and the custom main manifest (Assets/Plugins/Android: the notification
        /// permission). The committed ProjectSettings already hold these; this puts them back if something changed them.</summary>
        [MenuItem("Ironclad/Ready for Google Play")]
        public static string ReadyForPlay()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PlayPackage);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)PlayMinApi;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)PlayTargetApi;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var manifest = player.FindProperty("useCustomMainManifest");
            if (manifest != null && !manifest.boolValue) { manifest.boolValue = true; player.ApplyModifiedProperties(); }

            var glyph = AssetDatabase.LoadAssetAtPath<Texture2D>(NoticeIcon);
            if (glyph != null)
            {
                Unity.Notifications.NotificationSettings.AndroidSettings.RemoveDrawableResource("icon_0");
                Unity.Notifications.NotificationSettings.AndroidSettings.AddDrawableResource("icon_0", glyph, Unity.Notifications.NotificationIconType.Small);
            }
            else Debug.LogWarning("[Ironclad] no notification glyph at " + NoticeIcon + " (python3 -I Tools/art/notice_icon.py)");
            AndroidIcons();

            string ios = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            string line = ios == PlayPackage ? "Android settings ready for Google Play (" + PlayPackage + ")"
                : "Android settings ready, but the iOS bundle id " + ios + " differs from the Play package " + PlayPackage;
            Debug.Log("[Ironclad] " + line);
            return line;
        }

        /// <summary>
        /// Android 8+ launchers mask an adaptive icon into their own shape and show the centre two thirds of its background
        /// (a plain icon would be shrunk onto a white disc): the background is the icon art laid out for that, the
        /// foreground transparent. Round (7.1) and legacy icons are the art as it is. Kinds are matched by name, so this
        /// assembly needs nothing from the Android module.
        /// </summary>
        static void AndroidIcons()
        {
            var art = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIcon);
            var back = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveBack);
            var front = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveFront);
            if (art == null) return;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                string name = kind.ToString();   // "Adaptive (API 26)", "Round (API 25)", "Legacy"
                bool adaptive = name.Contains("Adaptive");
                if (!adaptive && !name.Contains("Round") && !name.Contains("Legacy")) continue;
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                {
                    if (!adaptive) { icon.SetTexture(art, 0); continue; }
                    icon.SetTexture(back != null ? back : art, 0);
                    if (front != null && icon.maxLayerCount > 1) icon.SetTexture(front, 1);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        /// <summary>
        /// The signed App Bundle for Google Play, run in batch mode by Tools/android-build.sh (batch mode, because the AdMob
        /// plugin resolves Android dependencies before every build and would otherwise ask with a dialog). The upload key
        /// stays outside the repo: the script reads ~/.android-keys/ironclad-upload.properties into ANDROID_KEYSTORE,
        /// ANDROID_KEY_ALIAS and ANDROID_KEYSTORE_PASSWORD (ANDROID_KEY_PASSWORD if the key's own differs). Nothing from
        /// them is logged, and the passwords, keystore and alias are wiped from the player settings after the build, so
        /// ProjectSettings.asset never holds them. Play re-signs with the app signing key it keeps. ANDROID_VERSION_CODE
        /// must grow with every upload. Exits 1 in batch mode when the build fails.
        /// </summary>
        [MenuItem("Ironclad/Build Google Play bundle")]
        public static void BuildPlayBundle()
        {
            string line = PlayBundleRun();
            Debug.Log(line);
            if (Application.isBatchMode && !line.Contains("Succeeded")) EditorApplication.Exit(1);
        }

        static string PlayBundleRun()
        {
#if !UNITY_ANDROID
            return "[Ironclad] Android build Failed: the Editor is not on the Android platform (run with -buildTarget Android)";
#else
            string keystore = ExpandHome(System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE") ?? "");
            string password = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASSWORD") ?? "";
            string alias = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            string aliasPassword = System.Environment.GetEnvironmentVariable("ANDROID_KEY_PASSWORD");
            if (string.IsNullOrEmpty(alias)) alias = "upload";
            if (string.IsNullOrEmpty(aliasPassword)) aliasPassword = password;
            if (!File.Exists(keystore) || password.Length == 0)
                return "[Ironclad] Android build Failed: ANDROID_KEYSTORE names no readable keystore, or ANDROID_KEYSTORE_PASSWORD is empty";
            int versionCode;
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("ANDROID_VERSION_CODE"), out versionCode) || versionCode < 1)
                return "[Ironclad] Android build Failed: ANDROID_VERSION_CODE is not a positive number";

            Time.timeScale = 1f;
            Debug.Log("[Ironclad] " + AddOcclusion());
            KeepShaders();
            ReadyForPlay();
            PlayerSettings.Android.bundleVersionCode = versionCode;
            EditorUserBuildSettings.buildAppBundle = true;
#pragma warning disable 618   // the replacement lives in the Android module's own assembly
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;   // native symbols for Play's crash reports
#pragma warning restore 618

            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes) if (scene.enabled) scenes.Add(scene.path);
            if (scenes.Count == 0) scenes.Add("Assets/Scenes/SampleScene.unity");
            Directory.CreateDirectory(Path.GetDirectoryName(PlayBundle));
            BuildSummary summary;
            try
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = password;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = aliasPassword;
                summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes.ToArray(),
                    locationPathName = PlayBundle,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                }).summary;
            }
            finally
            {
                PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.keystoreName = PlayerSettings.Android.keyaliasName = "";
                PlayerSettings.Android.useCustomKeystore = false;
                AssetDatabase.SaveAssets();
            }
            bool ok = summary.result == BuildResult.Succeeded && summary.totalErrors == 0;
            return string.Format("[Ironclad] Android build {0} in {1}, {2} errors, {3} MB, versionCode {4}",
                ok ? "Succeeded" : "Failed (" + summary.result + ")", summary.totalTime, summary.totalErrors, summary.totalSize / (1024 * 1024), versionCode);
#endif
        }

        static string ExpandHome(string path)
        {
            if (!path.StartsWith("~/", System.StringComparison.Ordinal)) return path;
            return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), path.Substring(2));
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
