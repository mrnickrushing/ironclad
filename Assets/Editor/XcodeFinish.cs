#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Ironclad.EditorTools
{
    /// <summary>
    /// Finishes the exported Xcode project: Ironclad.entitlements (iCloud key-value store for the save, Sign in with
    /// Apple, Game Center) with the team and bundle id spelled out, since an ad-hoc signed archive doesn't expand
    /// $(TeamIdentifierPrefix); the two frameworks those need; and the export-compliance flag. Notification permission is
    /// asked for in the game after the first long build, never at launch.
    /// </summary>
    public sealed class XcodeFinish : IPreprocessBuildWithReport
    {
        const string EntitlementsFile = "Ironclad.entitlements";
        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
            Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
            Unity.Notifications.NotificationSettings.iOSSettings.AddRemoteNotificationCapability = false;
        }

        [PostProcessBuild(100)]
        public static void Finish(BuildTarget target, string exported)
        {
            if (target != BuildTarget.iOS) return;
            WriteEntitlements(exported);
            LinkProject(exported);
            MarkEncryptionExempt(exported);
        }

        static void WriteEntitlements(string exported)
        {
            string team = PlayerSettings.iOS.appleDeveloperTeamID;
            string bundle = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            var rights = new PlistDocument();
            rights.root.SetString("com.apple.developer.ubiquity-kvstore-identifier", team + "." + bundle);
            rights.root.CreateArray("com.apple.developer.applesignin").AddString("Default");
            rights.root.SetBoolean("com.apple.developer.game-center", true);
            rights.WriteToFile(Path.Combine(exported, EntitlementsFile));
        }

        static void LinkProject(string exported)
        {
            string file = PBXProject.GetPBXProjectPath(exported);
            var project = new PBXProject();
            project.ReadFromFile(file);
            string app = project.GetUnityMainTargetGuid(), framework = project.GetUnityFrameworkTargetGuid();
            project.AddFile(EntitlementsFile, EntitlementsFile);
            project.SetBuildProperty(app, "CODE_SIGN_ENTITLEMENTS", EntitlementsFile);
            project.AddFrameworkToProject(framework, "GameKit.framework", false);
            project.AddFrameworkToProject(framework, "AuthenticationServices.framework", true);
            project.WriteToFile(file);
        }

        /// <summary>The game only talks HTTPS through the system, so App Store Connect needn't ask at every upload.</summary>
        static void MarkEncryptionExempt(string exported)
        {
            string file = Path.Combine(exported, "Info.plist");
            var info = new PlistDocument();
            info.ReadFromFile(file);
            info.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            info.WriteToFile(file);
        }
    }
}
#endif
