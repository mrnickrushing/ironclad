using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>The phone's taptic engine: a light tap, a firmer one, the success pattern; and for the firebox a rigid
    /// knock (its strength 0..1), a soft one, a heavy thump, the warning pattern and a selection tick. Settings can turn it off.</summary>
    public static class Haptics
    {
        const string OffKey = "re_haptics_off";
        public static bool On
        {
            get { return PlayerPrefs.GetInt(OffKey, 0) == 0; }
            set { PlayerPrefs.SetInt(OffKey, value ? 0 : 1); PlayerPrefs.Save(); }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void REHapticImpact(int style);
        [DllImport("__Internal")] static extern void REHapticImpactAt(int style, float intensity);
        [DllImport("__Internal")] static extern void REHapticSuccess();
        [DllImport("__Internal")] static extern void REHapticWarning();
        [DllImport("__Internal")] static extern void REHapticTick();
        public static void Light() { if (On) REHapticImpact(0); }
        public static void Medium() { if (On) REHapticImpact(1); }
        public static void Heavy() { if (On) REHapticImpact(2); }
        public static void Soft(float strength) { if (On) REHapticImpactAt(3, strength); }
        public static void Rigid(float strength) { if (On) REHapticImpactAt(4, strength); }
        public static void Success() { if (On) REHapticSuccess(); }
        public static void Warning() { if (On) REHapticWarning(); }
        public static void Tick() { if (On) REHapticTick(); }
#else
        public static void Light() { }
        public static void Medium() { }
        public static void Heavy() { }
        public static void Soft(float strength) { }
        public static void Rigid(float strength) { }
        public static void Success() { }
        public static void Warning() { }
        public static void Tick() { }
#endif
    }
}
