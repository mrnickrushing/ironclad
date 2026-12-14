using System;
using System.Text;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// "Sign in with Google", beside <see cref="AppleKey"/>, on Android and on iPhone: optional, and only so that what
    /// the player bought follows their Google Account to a new phone (the ticket office files purchases under it).
    /// On Android Google's sheet is shown by Plugins/Android/GoogleSheet.java. On iPhone and iPad Google's page opens in
    /// the system's secure sign-in window (Plugins/iOS/IroncladGoogleWindow.mm) for the game's iOS client; the code it
    /// returns is traded here (PKCE: no secret on the phone) for an ID token. Either way the game keeps one field of the
    /// token, Google's id for the account, on this device, and nothing else.
    /// </summary>
    public static class GoogleKey
    {
        /// <summary>OAuth web client id from the game's Google Cloud project. Empty: nothing is offered.</summary>
        public const string WebClient = "442756572527-nuuhobkbnh5no0vmfqovhgta4odblo9l.apps.googleusercontent.com";
        /// <summary>OAuth iOS client (bundle com.rushingtech.ironclad) in the same project, for iPhone and iPad.</summary>
        public const string PhoneClient = "442756572527-cvii2ul3r4j5jqje9i1u0qrn2dr6cp46.apps.googleusercontent.com";

        const string IdPref = "ironclad.google.id";
        const string Listener = "GoogleKeyListener";

        public static string GoogleUser { get { return PlayerPrefs.GetString(IdPref, ""); } }
        public static bool Linked { get { return !string.IsNullOrEmpty(GoogleUser); } }
        public static bool Offered
        {
            get
            {
                if (Application.platform == RuntimePlatform.IPhonePlayer) return PhoneClient.Length > 0;
                return Application.platform == RuntimePlatform.Android && WebClient.Length > 0;
            }
        }
        /// <summary>What the ticket office files purchases under; never the shape of an Apple id.</summary>
        public static string OfficeId { get { return "gid." + GoogleUser; } }
        public static event Action Turned;

        static Action<bool, string> _waiting;
        static bool _underWay;      // a sheet, window or code trade not yet answered (also after its caller was dropped)

        public static void Link(Action<bool, string> done)
        {
            if (!Offered) { done(false, "Sign in with Google works on phones and tablets."); return; }
            if (AppleKey.Linked) { done(false, "Sign out of Apple first."); return; }
            if (_underWay) return;     // Google's sheet is already up, or an earlier attempt hasn't answered yet
            AppleKey.DropWaiting();
            _waiting = done; _underWay = true;
            var ear = GameObject.Find(Listener);
            if (ear == null)
            {
                ear = new GameObject(Listener);
                UnityEngine.Object.DontDestroyOnLoad(ear);
                ear.AddComponent<Ear>();
            }
            if (Application.platform == RuntimePlatform.IPhonePlayer) OpenWindow(ear.GetComponent<Ear>());
            else if (!Java("open", WebClient, Listener)) Heard("no:failed");
        }

        /// <summary>Google's sheet or window is up, or its code is being traded.</summary>
        public static bool Busy { get { return _underWay; } }

        public static void Unlink()
        {
            _waiting = null;     // a sign-in still under way is dropped: its answer finds no one waiting
            if (!Linked) return;
            Remember(null);
            if (Application.platform == RuntimePlatform.Android) Java("close");
        }

        static void Remember(string id)
        {
            if (string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(IdPref); else PlayerPrefs.SetString(IdPref, id);
            PlayerPrefs.Save();
            Turned?.Invoke();
        }

        static void Heard(string message)
        {
            var done = _waiting; _waiting = null; _underWay = false;
            if (done == null) return;
            string id = message != null && message.StartsWith("ok:", StringComparison.Ordinal) ? AccountIn(message.Substring(3)) : null;
            if (id != null && AppleKey.Linked) { done(false, null); return; }     // signed in with Apple meanwhile
            if (id != null) { Remember(id); done(true, null); }
            else done(false, message == "no:cancelled" ? null : "Google sign-in didn't finish. Try again in a moment.");
        }

        /// <summary>The account id ("sub") from the body of an ID token (Google's, or Apple's on Android), or null.</summary>
        public static string AccountIn(string token)
        {
            try
            {
                int a = token.IndexOf('.'), b = token.LastIndexOf('.');
                if (a < 1 || b <= a) return null;
                var body = new StringBuilder(token.Substring(a + 1, b - a - 1)).Replace('-', '+').Replace('_', '/');
                while (body.Length % 4 != 0) body.Append('=');
                var claims = JsonUtility.FromJson<Claims>(Encoding.UTF8.GetString(Convert.FromBase64String(body.ToString())));
                return claims != null && !string.IsNullOrEmpty(claims.sub) ? claims.sub : null;
            }
            catch (Exception) { return null; }
        }

        [Serializable] class Claims { public string sub = ""; }

        static bool Java(string method, params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var sheet = new AndroidJavaClass("com.rushingtech.ironclad.GoogleSheet")) sheet.CallStatic(method, args);
                return true;
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

        // ---- iPhone and iPad: Google's page in the secure sign-in window, then the code traded with PKCE ----

        static string _verifier, _state;
        static string PhoneScheme { get { return "com.googleusercontent.apps." + PhoneClient.Substring(0, PhoneClient.IndexOf(".apps.", StringComparison.Ordinal)); } }
        static string PhoneReturn { get { return PhoneScheme + ":/oauth2redirect"; } }

        static void OpenWindow(Ear ear)
        {
            _verifier = Dice(64); _state = Dice(32);
            string challenge;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                challenge = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(_verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            string page = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&scope=openid&prompt=select_account"
                + "&client_id=" + PhoneClient + "&redirect_uri=" + Uri.EscapeDataString(PhoneReturn)
                + "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + _state;
#if UNITY_IOS && !UNITY_EDITOR
            IroncladGoogleWindowOpen(page, PhoneScheme, Listener);
#else
            Heard("no:failed");
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void IroncladGoogleWindowOpen(string page, string scheme, string listener);
#endif

        /// <summary>The window came back with Google's redirect: checks the state and trades the code.</summary>
        static void WindowReturned(Ear ear, string url)
        {
            string code = null, state = null, error = null;
            int q = url.IndexOf('?');
            if (q >= 0)
                foreach (var pair in url.Substring(q + 1).Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    if (eq < 1) continue;
                    string value = Uri.UnescapeDataString(pair.Substring(eq + 1));
                    switch (pair.Substring(0, eq)) { case "code": code = value; break; case "state": state = value; break; case "error": error = value; break; }
                }
            if (code == null || state != _state) { Heard(error == "access_denied" ? "no:cancelled" : "no:failed"); return; }
            ear.StartCoroutine(Trade(code));
        }

        static System.Collections.IEnumerator Trade(string code)
        {
            string form = "grant_type=authorization_code&client_id=" + PhoneClient + "&code=" + Uri.EscapeDataString(code)
                + "&code_verifier=" + _verifier + "&redirect_uri=" + Uri.EscapeDataString(PhoneReturn);
            using (var post = new UnityEngine.Networking.UnityWebRequest("https://oauth2.googleapis.com/token", "POST"))
            {
                post.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(Encoding.UTF8.GetBytes(form)) { contentType = "application/x-www-form-urlencoded" };
                post.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                post.timeout = 20;
                yield return post.SendWebRequest();
                Tokens got = null;
                if (post.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                    try { got = JsonUtility.FromJson<Tokens>(post.downloadHandler.text); } catch (Exception) { got = null; }
                // Only the ID token is read; Google's other tokens are dropped at once (the game calls no Google API).
                Heard(got != null && !string.IsNullOrEmpty(got.id_token) ? "ok:" + got.id_token : "no:failed");
            }
        }

        [Serializable] class Tokens { public string id_token = ""; }

        static string Dice(int length)
        {
            const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
            var raw = new byte[length];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(raw);
            var text = new StringBuilder(length);
            foreach (var b in raw) text.Append(Letters[b & 63]);
            return text.ToString();
        }

        /// <summary>Receives GoogleSheet.java's message (Android), or the sign-in window's (iPhone), on Unity's thread.</summary>
        sealed class Ear : MonoBehaviour
        {
            public void GoogleAnswer(string message) { Heard(message); }
            public void WindowAnswer(string url) { WindowReturned(this, url); }
            public void WindowShut(string why) { Heard(why == "cancelled" ? "no:cancelled" : "no:failed"); }
        }
    }
}
