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
    /// and the Google Play App Bundle into ./android/ironclad.aab (<c>Shipyard.BuildPlayBundle</c>, from Tools/android-build.sh).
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

        // ---- Google Play ----

        /// <summary>The Play package name: the iOS bundle id, and it can never change once a build is uploaded.</summary>
        public const string PlayPackage = "com.rushingtech.ironclad";
        /// <summary>The API level Play asks of new apps and updates, and the oldest Android the game installs on.</summary>
        public const int PlayTargetApi = 36, PlayMinApi = 24;
        public const string PlayBundle = "android/ironclad.aab";
        /// <summary>The white engine Android shows in the status bar for reminders (Tools/art/notice_icon.py; LineNotices: "icon_0").</summary>
        public const string NoticeIcon = "Assets/Icon/notice_small.png";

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

            string ios = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            string line = ios == PlayPackage ? "Android settings ready for Google Play (" + PlayPackage + ")"
                : "Android settings ready, but the iOS bundle id " + ios + " differs from the Play package " + PlayPackage;
            Debug.Log("[Ironclad] " + line);
            return line;
        }

        /// <summary>
        /// The signed App Bundle for Google Play. The upload key stays outside the repo: <paramref name="keyFile"/> is a
        /// properties file (keystore=, alias=, password=; Tools/android-build.sh passes ~/.android-keys/ironclad-upload.properties).
        /// Nothing from it is logged, and the passwords and keystore path are wiped from the player settings once the build
        /// is done, so ProjectSettings.asset never holds them. Play re-signs with the app signing key it keeps.
        /// <paramref name="versionCode"/> must grow with every upload.
        /// </summary>
        public static string BuildPlayBundle(string keyFile, int versionCode)
        {
#if !UNITY_ANDROID
            const string wrongTarget = "[Ironclad] Android build Failed: the Editor is not on the Android platform (Tools/android-build.sh switches it)";
            Debug.LogError(wrongTarget);
            return wrongTarget;
#else
            var key = ReadKeyFile(keyFile);
            string keystore = key.TryGetValue("keystore", out string k) ? ExpandHome(k) : "";
            string password = key.TryGetValue("password", out string pw) ? pw : "";
            string alias = key.TryGetValue("alias", out string a) && a.Length > 0 ? a : "upload";
            string aliasPassword = key.TryGetValue("keypassword", out string kp) && kp.Length > 0 ? kp : password;
            if (!File.Exists(keystore) || password.Length == 0)
            {
                const string noKey = "[Ironclad] Android build Failed: the key file names no readable keystore or no password";
                Debug.LogError(noKey);
                return noKey;
            }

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
            string line = string.Format("[Ironclad] Android build {0} in {1}, {2} errors, {3} MB, versionCode {4}",
                summary.result, summary.totalTime, summary.totalErrors, summary.totalSize / (1024 * 1024), versionCode);
            Debug.Log(line);
            return line;
#endif
        }

        static Dictionary<string, string> ReadKeyFile(string path)
        {
            var values = new Dictionary<string, string>();
            if (!File.Exists(path)) return values;
            foreach (string raw in File.ReadAllLines(path))
            {
                string row = raw.Trim();
                int eq = row.IndexOf('=');
                if (row.StartsWith("#", System.StringComparison.Ordinal) || eq <= 0) continue;
                values[row.Substring(0, eq).Trim().ToLowerInvariant()] = row.Substring(eq + 1).Trim();
            }
            return values;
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
