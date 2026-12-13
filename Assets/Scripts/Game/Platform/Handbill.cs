using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Passing the game on: the phone's own share sheet with a line about Ironclad and its store link, which the player
    /// can change before sending. Android sends an ACTION_SEND chooser; iOS a UIActivityViewController
    /// (Plugins/iOS/IroncladShare.mm). The Editor only logs what would be sent.
    /// </summary>
    public static class Handbill
    {
        const string AppStoreUrl = "https://apps.apple.com/app/id6834888824";
        const string PlayUrl = "https://play.google.com/store/apps/details?id=com.rushingtech.ironclad";

        public static string Link { get { return Application.platform == RuntimePlatform.Android ? PlayUrl : AppStoreUrl; } }

        public static string Words
        {
            get { return "I'm running an armoured train across the frontier in Ironclad: Rail Defence. Fire the guns, keep the boiler hot and see how far you get: " + Link; }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ironclad_share_text(string text);
#endif

        /// <summary>Opens the share sheet. Returns false where there is none (the Editor).</summary>
        public static bool Pass()
        {
            string text = Words;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", "Ironclad: Rail Defence").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                    using (var chooser = new AndroidJavaClass("android.content.Intent").CallStatic<AndroidJavaObject>("createChooser", intent, "Share Ironclad"))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[Handbill] share failed: " + e.Message); return false; }
#elif UNITY_IOS && !UNITY_EDITOR
            ironclad_share_text(text);
            return true;
#else
            Debug.Log("[Handbill] would share: " + text);
            return false;
#endif
        }

        /// <summary>Back out of the game at the line's end: Android sends the task behind the home screen, the way its
        /// own back gesture would, so nothing is lost and the game picks up where it was.</summary>
        public static void StepOff()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    activity.Call<bool>("moveTaskToBack", true);
            }
            catch (System.Exception e) { Debug.LogWarning("[Handbill] leave failed: " + e.Message); Application.Quit(); }
#else
            Application.Quit();
#endif
        }
    }
}
