using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// The feel of the footplate through the phone's taptic engine: taps for buttons, a knock for a good shovel (its
    /// strength 0..1), a thump when the valve lifts, the warning buzz for a clinker, ticks as the gauge climbs.
    /// On Android the same moments go through the view's own haptic feedback (no VIBRATE permission, and the phone's
    /// touch-feedback setting is respected). Off in Settings stays off.
    /// </summary>
    public static class Footplate
    {
        const string MutedPref = "ironclad.haptics.muted";

        enum Kind { Tap = 0, Thud = 1, Slam = 2, Soft = 3, Rigid = 4 }
        enum Note { Cheer = 0, Alarm = 1, Click = 2 }

        public static bool On
        {
            get { return PlayerPrefs.GetInt(MutedPref, 0) == 0; }
            set { PlayerPrefs.SetInt(MutedPref, value ? 0 : 1); PlayerPrefs.Save(); }
        }

        public static void Tap() { Knock(Kind.Tap, 1); }
        public static void Thud() { Knock(Kind.Thud, 1); }
        public static void Slam() { Knock(Kind.Slam, 1); }
        public static void Soft(float strength) { Knock(Kind.Soft, strength); }
        public static void Rigid(float strength) { Knock(Kind.Rigid, strength); }
        public static void Cheer() { Signal(Note.Cheer); }
        public static void Alarm() { Signal(Note.Alarm); }
        public static void Click() { Signal(Note.Click); }

        static void Knock(Kind kind, float strength)
        {
            if (!On) return;
#if UNITY_IOS && !UNITY_EDITOR
            ironclad_footplate_knock((int)kind, Mathf.Clamp01(strength));
#elif UNITY_ANDROID && !UNITY_EDITOR
            bool firm = strength >= 0.5f;
            Rumble.Feel(kind == Kind.Tap ? Rumble.KeyboardTap : kind == Kind.Thud ? Rumble.VirtualKey : kind == Kind.Slam ? Rumble.LongPress
                : kind == Kind.Soft ? (firm ? Rumble.KeyboardTap : Rumble.ClockTick) : (firm ? Rumble.VirtualKey : Rumble.KeyboardTap));
#endif
        }

        static void Signal(Note note)
        {
            if (!On) return;
#if UNITY_IOS && !UNITY_EDITOR
            ironclad_footplate_signal((int)note);
#elif UNITY_ANDROID && !UNITY_EDITOR
            Rumble.Feel(note == Note.Cheer ? (Rumble.Modern ? Rumble.Confirm : Rumble.VirtualKey)
                : note == Note.Alarm ? (Rumble.Modern ? Rumble.Reject : Rumble.LongPress) : Rumble.ClockTick);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ironclad_footplate_knock(int kind, float strength);
        [DllImport("__Internal")] static extern void ironclad_footplate_signal(int note);
#elif UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>android.view.HapticFeedbackConstants played on the game's window, on the UI thread.</summary>
        static class Rumble
        {
            public const int LongPress = 0, VirtualKey = 1, KeyboardTap = 3, ClockTick = 4, Confirm = 16, Reject = 17;
            const float Gap = 0.03f;   // the gauge ticks fast; the same buzz once per 30 ms is plenty

            static AndroidJavaObject _cab;
            static int _api, _lastEffect = -1;
            static float _last;

            /// <summary>CONFIRM and REJECT need Android 11 (API 30).</summary>
            public static bool Modern
            {
                get
                {
                    if (_api == 0)
                        using (var build = new AndroidJavaClass("android.os.Build$VERSION")) _api = build.GetStatic<int>("SDK_INT");
                    return _api >= 30;
                }
            }

            public static void Feel(int effect)
            {
                float now = Time.unscaledTime;
                if (effect == _lastEffect && now - _last < Gap) return;
                _last = now; _lastEffect = effect;
                try
                {
                    if (_cab == null)
                        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                            _cab = player.GetStatic<AndroidJavaObject>("currentActivity");
                    var cab = _cab;
                    cab.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        using (var window = cab.Call<AndroidJavaObject>("getWindow"))
                        using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                            decor.Call<bool>("performHapticFeedback", effect);
                    }));
                }
                catch (System.Exception) { }   // a missed buzz must never cost a tap
            }
        }
#endif
    }
}
