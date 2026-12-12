using System;
using UnityEngine;
#if UNITY_IOS
using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Extensions;
using AppleAuth.Interfaces;
using AppleAuth.Native;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Optional Sign in with Apple. Only Apple's opaque user id is kept, on this device, so the game can show who is
    /// signed in and forget it on sign-out or Delete my data; the first time Apple sends a given name it becomes the
    /// engineer's name if none was chosen. Progress itself travels by iCloud (<see cref="CloudLocker"/>). The Editor
    /// signs in a stand-in so the flow can be tried without a device.
    /// </summary>
    public static class AppleKey
    {
        const string IdPref = "ironclad.apple.id";
        const string OnlyOnDevice = "Sign in with Apple works on iPhone and iPad.";

        public static string AppleUser { get { return PlayerPrefs.GetString(IdPref, ""); } }
        public static bool Linked { get { return !string.IsNullOrEmpty(AppleUser); } }
        public static event Action Turned;

        static void Remember(string id)
        {
            if (string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(IdPref); else PlayerPrefs.SetString(IdPref, id);
            PlayerPrefs.Save();
            Turned?.Invoke();
        }

        public static void Unlink() { Remember(null); }

#if UNITY_IOS
        static IAppleAuthManager _manager;
        static bool DeviceCanSignIn { get { return Application.platform == RuntimePlatform.IPhonePlayer && AppleAuthManager.IsCurrentPlatformSupported; } }
        public static bool Offered { get { return Application.isEditor || DeviceCanSignIn; } }

        /// <summary>At launch: makes the manager and drops a sign-in Apple says was revoked (an offline check keeps it).</summary>
        public static void Wake()
        {
            if (!DeviceCanSignIn) return;
            _manager = new AppleAuthManager(new PayloadDeserializer());
            if (Linked)
                _manager.GetCredentialState(AppleUser, state => { if (state == CredentialState.Revoked || state == CredentialState.NotFound) Unlink(); }, _ => { });
        }

        /// <summary>Every frame, so the plugin's callbacks arrive.</summary>
        public static void Pump() { _manager?.Update(); }

        public static void Link(Action<bool, string> done)
        {
            if (Application.isEditor) { StandIn(done); return; }
            if (_manager == null) { done(false, OnlyOnDevice); return; }
            _manager.LoginWithAppleId(new AppleAuthLoginArgs(LoginOptions.IncludeFullName), credential =>
            {
                Remember(credential.User);
                string given = (credential as IAppleIDCredential)?.FullName?.GivenName;   // only sent the very first time
                var sim = IroncladGame.Rules;
                if (!string.IsNullOrEmpty(given) && sim != null && string.IsNullOrEmpty(sim.State.driverName)) sim.Rename(given);
                done(true, null);
            }, error => done(false, error.GetAuthorizationErrorCode() == AuthorizationErrorCode.Canceled ? null : "Sign in with Apple didn't go through. Please try again."));
        }

        /// <summary>Delete account: asks Apple for a one-time code for the Apple ID signed in here (no form; at most
        /// Apple's own short confirmation) and has the server end Sign in with Apple with it, then forgets the sign-in
        /// on this device whatever came of it. done(true) when Apple confirmed the game was removed.</summary>
        public static void Release(Action<bool> done)
        {
            if (_manager == null || !Linked) { Unlink(); done(false); return; }
            string who = AppleUser;
            Unlink();       // forgotten here at once: nothing below can leave the old sign-in behind or touch a newer one
            _manager.QuickLogin(credential =>
            {
                var apple = credential as IAppleIDCredential;
                string code = apple != null && apple.User == who && apple.AuthorizationCode != null && apple.AuthorizationCode.Length > 0
                    ? System.Text.Encoding.UTF8.GetString(apple.AuthorizationCode) : null;
                PlayStats.UnlinkApple(code, done);
            }, _ => done(false));
        }
#else
        public static void Release(Action<bool> done) { Unlink(); done(false); }
        public static bool Offered { get { return Application.isEditor; } }
        public static void Wake() { }
        public static void Pump() { }
        public static void Link(Action<bool, string> done) { if (Application.isEditor) StandIn(done); else done(false, OnlyOnDevice); }
#endif

        static void StandIn(Action<bool, string> done)
        {
            Remember("editor." + SystemInfo.deviceName.GetHashCode().ToString("x8"));
            done(true, null);
        }
    }
}
