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
    /// Optional Sign in with Apple, on iPhone through the system and on Android through Apple's page (see the Android
    /// part below). Only Apple's opaque user id is kept, on this device, so the game can show who is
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

        // Android only: the refresh token the server traded from Apple's code at sign-in, sent back on Delete account.
        const string KeepPref = "ironclad.apple.keep";

        public static void Unlink() { DropWaiting(); PlayerPrefs.DeleteKey(KeepPref); Remember(null); }

        static int _round;      // bumped by anything that ends a request: an answer for an older round is dropped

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
            if (GoogleKey.Linked) { done(false, "Sign out of Google first."); return; }
            if (GoogleKey.Busy) { done(false, null); return; }
            int round = ++_round;
            _manager.LoginWithAppleId(new AppleAuthLoginArgs(LoginOptions.IncludeFullName), credential =>
            {
                if (round != _round || GoogleKey.Linked) { done(false, null); return; }   // signed out, deleted or Google since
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
#elif UNITY_ANDROID
        // Android: Apple's sign-in page in the browser, for the Services ID below (grouped under the app, so it is the same
        // Apple user id as on an iPhone, and the same purchases). The phone keeps a secret (in PlayerPrefs, so it outlives
        // Android closing the game while the browser is up); Apple gets only hashes of it as state and nonce. Apple's
        // answer is parked at the stats server (/apple/arrive), which sends the browser back to ironclad://pass?state=...
        // with nothing else; the game then collects the answer with the secret (PlayStats.CollectApple).
        const string WebId = "com.rushingtech.ironclad.signin";
        const string TicketPref = "ironclad.apple.ticket";   // "secret|unix seconds"
        const long TicketLife = 600;
        static Action<bool, string> _onAndroid;

        public static bool Offered { get { return true; } }
        public static bool ByBrowser { get { return !Application.isEditor; } }
        /// <summary>A ticket is held at launch (Android closed the game, or the pick-up failed): try collecting it.</summary>
        public static void Wake() { }
        public static void Resume()
        {
            if (Application.isEditor) return;
            if (HeldSecret() != null && !Linked && !GoogleKey.Linked) Fetch(HeldSecret(), _round, true);
            var owed = PlayerPrefs.GetString(OwedPref, "").Split('|');
            int tries;
            if (owed.Length == 2 && owed[0].Length > 0 && int.TryParse(owed[1], out tries)) Revoke(owed[0], tries, null);
        }
        public static void Pump() { }

        public static void Link(Action<bool, string> done)
        {
            if (Application.isEditor) { StandIn(done); return; }
            if (GoogleKey.Linked) { done(false, "Sign out of Google first."); return; }
            if (GoogleKey.Busy) { done(false, null); return; }
            _round++;
            string secret = Scramble(43);
            PlayerPrefs.SetString(TicketPref, secret + "|" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            PlayerPrefs.Save();
            _onAndroid = done;
            Application.OpenURL("https://appleid.apple.com/auth/authorize?response_type=code%20id_token&response_mode=form_post&scope=name"
                + "&client_id=" + WebId + "&redirect_uri=" + Uri.EscapeDataString(PlayStats.ServerAddress + "/apple/arrive")
                + "&state=" + Hash64(secret) + "&nonce=" + Hash64("nonce:" + secret));
        }

        /// <summary>The browser coming back (IroncladGame's link handler). True when the link was Apple's answer.</summary>
        public static bool Arrived(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("ironclad://pass?", StringComparison.Ordinal)) return false;
            string state = Field(url, "state"), error = Field(url, "error"), secret = HeldSecret();
            if (secret == null || state != Hash64(secret)) return true;     // not the request this phone is waiting on
            if (error != null)
            {
                // The ticket stays (it lapses by itself): a link anyone could open must not be able to end the request.
                var done = _onAndroid; _onAndroid = null;
                done?.Invoke(false, error == "cancelled" ? null : "Sign in with Apple didn't go through. Please try again.");
                return true;
            }
            Fetch(secret, _round, false);
            return true;
        }

        // Collects the parked answer. The ticket is kept until it arrives, so a dropped connection or Android closing the
        // game is picked up again at the next launch (quietly, until the ticket's ten minutes are up).
        static void Fetch(string secret, int round, bool quiet)
        {
            PlayStats.CollectApple(secret, (token, given, keep) =>
            {
                if (round != _round) return;                                       // signed out, deleted or started again since
                var done = _onAndroid;
                string who = token != null ? GoogleKey.AccountIn(token) : null;
                if (who == null) { if (!quiet) { _onAndroid = null; done?.Invoke(false, "Sign in with Apple didn't go through. Please try again."); } return; }
                DropWaiting();
                if (Linked || GoogleKey.Linked) { done?.Invoke(false, null); return; }     // signed in some other way meanwhile
                if (string.IsNullOrEmpty(keep)) PlayerPrefs.DeleteKey(KeepPref); else PlayerPrefs.SetString(KeepPref, keep);
                Remember(who);
                var sim = IroncladGame.Rules;
                if (!string.IsNullOrEmpty(given) && sim != null && string.IsNullOrEmpty(sim.State.driverName)) sim.Rename(given);
                if (IroncladGame.Instance != null) IroncladGame.Instance.Save();
                if (done != null) done(true, null);
                else if (Cab.Instance != null) Cab.Instance.Wire("Signed in with Apple");
            });
        }

        /// <summary>Signing in with Google, signing out or deleting everything ends an Apple request still open.</summary>
        public static void DropWaiting() { PlayerPrefs.DeleteKey(TicketPref); PlayerPrefs.Save(); _onAndroid = null; _round++; }

        /// <summary>Delete account on Android: forgets the sign-in here at once, then has the server revoke the refresh
        /// token kept from sign-in, which takes the game off the player's Sign in with Apple list. done(false) when there is
        /// none (Apple wouldn't trade the code) or Apple didn't confirm: the game then points to account.apple.com.</summary>
        public static void Release(Action<bool> done)
        {
            string keep = Linked ? PlayerPrefs.GetString(KeepPref, "") : "";
            if (keep.Length > 0) Owe(keep, 1);     // saved before the sign-in is forgotten, so a kill between can't lose it
            Unlink();
            if (keep.Length == 0) { done(false); return; }
            Revoke(keep, 0, done);
        }

        static void Owe(string keep, int tries) { PlayerPrefs.SetString(OwedPref, keep + "|" + tries); PlayerPrefs.Save(); }

        // The revoke is owed until Apple confirms it: offline or the game closed mid-way, it is tried again at the next
        // launches (a few times; after that the player has the account.apple.com directions they were given).
        const string OwedPref = "ironclad.apple.owed";   // "refresh token|tries"
        static void Revoke(string keep, int tries, Action<bool> done)
        {
            Owe(keep, tries + 1);
            PlayStats.UnlinkAppleWeb(keep, gone =>
            {
                if ((gone || tries + 1 >= 5) && PlayerPrefs.GetString(OwedPref, "").StartsWith(keep + "|", StringComparison.Ordinal))
                { PlayerPrefs.DeleteKey(OwedPref); PlayerPrefs.Save(); }
                done?.Invoke(gone);
            });
        }

        static string HeldSecret()
        {
            var bits = PlayerPrefs.GetString(TicketPref, "").Split('|');
            long at;
            if (bits.Length != 2 || bits[0].Length != 43 || !long.TryParse(bits[1], out at)) return null;
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at <= TicketLife ? bits[0] : null;
        }

        static string Field(string url, string name)
        {
            foreach (var pair in url.Substring(url.IndexOf('?') + 1).Split('&'))
                if (pair.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(pair.Substring(name.Length + 1));
            return null;
        }

        static string Hash64(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static string Scramble(int length)
        {
            const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
            var raw = new byte[length];
            using (var dice = System.Security.Cryptography.RandomNumberGenerator.Create()) dice.GetBytes(raw);
            var text = new char[length];
            for (int i = 0; i < length; i++) text[i] = Letters[raw[i] & 63];
            return new string(text);
        }
#else
        public static void Release(Action<bool> done) { Unlink(); done(false); }
        public static bool Offered { get { return Application.isEditor; } }
        public static void Wake() { }
        public static void Pump() { }
        public static void Link(Action<bool, string> done) { if (Application.isEditor) StandIn(done); else done(false, OnlyOnDevice); }
#endif
#if !UNITY_ANDROID
        public static void Resume() { }
        public static bool ByBrowser { get { return false; } }
        public static bool Arrived(string url) { return false; }
        public static void DropWaiting() { _round++; }
#endif

        static void StandIn(Action<bool, string> done)
        {
            Remember("editor." + SystemInfo.deviceName.GetHashCode().ToString("x8"));
            done(true, null);
        }
    }
}
