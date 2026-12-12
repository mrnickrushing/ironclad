using System;
using System.Text;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// "Sign in with Google" on Android, beside <see cref="AppleKey"/> on iPhone: optional, and only so that what
    /// the player bought follows their Google Account to a new phone (the ticket office files purchases under it).
    /// Google's sheet is shown by Plugins/Android/GoogleSheet.java, which answers with a message to the object
    /// made here. Of the token it returns the game keeps one field, Google's id for the account, on this device.
    /// </summary>
    public static class GoogleKey
    {
        /// <summary>OAuth web client id from the game's Google Cloud project. Empty: nothing is offered.</summary>
        public const string WebClient = "442756572527-nuuhobkbnh5no0vmfqovhgta4odblo9l.apps.googleusercontent.com";

        const string IdPref = "ironclad.google.id";
        const string Listener = "GoogleKeyListener";

        public static string GoogleUser { get { return PlayerPrefs.GetString(IdPref, ""); } }
        public static bool Linked { get { return !string.IsNullOrEmpty(GoogleUser); } }
        public static bool Offered { get { return Application.platform == RuntimePlatform.Android && WebClient.Length > 0; } }
        /// <summary>What the ticket office files purchases under; never the shape of an Apple id.</summary>
        public static string OfficeId { get { return "gid." + GoogleUser; } }
        public static event Action Turned;

        static Action<bool, string> _waiting;

        public static void Link(Action<bool, string> done)
        {
            if (!Offered) { done(false, "Sign in with Google works on Android phones and tablets."); return; }
            if (_waiting != null) { done(false, null); return; }
            _waiting = done;
            if (GameObject.Find(Listener) == null)
            {
                var go = new GameObject(Listener);
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Ear>();
            }
            if (!Java("open", WebClient, Listener)) Heard("no:failed");
        }

        public static void Unlink()
        {
            if (!Linked) return;
            Remember(null);
            Java("close");
        }

        static void Remember(string id)
        {
            if (string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(IdPref); else PlayerPrefs.SetString(IdPref, id);
            PlayerPrefs.Save();
            Turned?.Invoke();
        }

        static void Heard(string message)
        {
            var done = _waiting; _waiting = null;
            if (done == null) return;
            string id = message != null && message.StartsWith("ok:", StringComparison.Ordinal) ? AccountIn(message.Substring(3)) : null;
            if (id != null) { Remember(id); done(true, null); }
            else done(false, message == "no:cancelled" ? null : "Google sign-in didn't finish. Try again in a moment.");
        }

        /// <summary>The account id ("sub") from the body of a Google ID token, or null.</summary>
        static string AccountIn(string token)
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

        /// <summary>Receives GoogleSheet.java's message on Unity's thread.</summary>
        sealed class Ear : MonoBehaviour
        {
            public void GoogleAnswer(string message) { Heard(message); }
        }
    }
}
