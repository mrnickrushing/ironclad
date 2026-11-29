using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// The feel of the footplate through the phone's taptic engine: taps for buttons, a knock for a good shovel (its
    /// strength 0..1), a thump when the valve lifts, the warning buzz for a clinker, ticks as the gauge climbs.
    /// Off in Settings stays off.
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
#endif
        }

        static void Signal(Note note)
        {
            if (!On) return;
#if UNITY_IOS && !UNITY_EDITOR
            ironclad_footplate_signal((int)note);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ironclad_footplate_knock(int kind, float strength);
        [DllImport("__Internal")] static extern void ironclad_footplate_signal(int note);
#endif
    }
}
