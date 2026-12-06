using System;
using System.Collections.Generic;
using System.Text;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Google Play Games on Android: the sign-in (Play Games signs the player in by itself at launch; Settings has a
    /// button for when it couldn't) and one saved game in the player's Google account holding a few named strings,
    /// the way iCloud's key-value store does on iPhone (<see cref="CloudLocker"/> keeps the save in it).
    /// The saved game is read after sign-in and again each time the app comes back to the front. Writes go out one
    /// at a time and never over a copy another device wrote since this one last looked: then nothing is written,
    /// the newer copy is taken in and <see cref="Changed"/> fires. Everywhere but an Android device every call does
    /// nothing. The Java side is Plugins/Android/PlayCloud.java (answers arrive as messages to this object).
    /// </summary>
    public sealed class PlayCloud : MonoBehaviour
    {
        const string Host = "PlayCloud", SavedGame = "save", Java = "com.rushingtech.playcloud.PlayCloud";
        const float GiveUp = 30f;   // a read or write with no answer after this long counts as failed

        static PlayCloud _host;
        static readonly Dictionary<string, string> Box = new Dictionary<string, string>();
        static string _remote;      // the saved game as last read or written (base64); null = not read yet
        static bool _dirty, _force;
        static float _saving = -1, _loading = -1;   // when the write / read went out (unscaled time), -1 = none
        static string _note = "";
        static Action<bool> _asked;

        public static bool Supported { get { return Application.platform == RuntimePlatform.Android; } }
        public static bool SignedIn { get; private set; }
        public static string PlayerName { get; private set; } = "";

        /// <summary>Signed in and the saved game has been read: only then can it be looked at or written.</summary>
        public static bool Ready { get { return SignedIn && _remote != null; } }

        /// <summary>Signed in or out, or the saved game was read and isn't what it was (first read, or another device wrote).</summary>
        public static event Action Changed;

        /// <summary>Play Games has confirmed a write: the tag is the largest one committed with it (the save's WrittenAt,
        /// see <see cref="CloudLocker"/>). A write turned away because another device saved first never fires it.</summary>
        public static event Action<double> Written;
        static readonly WriteAck Ack = new WriteAck();

        /// <summary>Call once at launch: starts Play Games and finds out whether the player is signed in.</summary>
        public static void Begin()
        {
            if (!Supported || _host != null) return;
            MakeHost();
            Call("begin", Host);
        }

        static void MakeHost()
        {
            var go = new GameObject(Host);
            DontDestroyOnLoad(go);
            _host = go.AddComponent<PlayCloud>();
        }

        /// <summary>The Settings button: asks the player to sign in to Play Games.</summary>
        public static void SignIn(Action<bool> done)
        {
            if (!Supported) { if (done != null) done(false); return; }
            if (_host == null) MakeHost();
            _asked = done;
            Call("signIn");
        }

        /// <summary>The app is back in front: sign-in may have changed, and another device may have saved.</summary>
        public static void Resume()
        {
            if (_host == null) return;
            if (!SignedIn) Call("begin", Host);
            else Load();
        }

        public static string Get(string key)
        {
            string v;
            return Ready && Box.TryGetValue(key, out v) ? v : null;
        }

        public static void Set(string key, string value)
        {
            if (!Ready) return;
            string old;
            if (Box.TryGetValue(key, out old) && old == value) return;
            Box[key] = value;
            _dirty = true;
        }

        public static void Remove(string key)
        {
            if (Ready && Box.Remove(key)) _dirty = true;
        }

        /// <summary>Sends what <see cref="Set"/> and <see cref="Remove"/> changed. <paramref name="note"/> is what Play
        /// Games shows beside the saved game; <paramref name="force"/> writes even over another device's newer copy.</summary>
        public static void Commit(string note = "", bool force = false, double tag = 0)
        {
            if (!Ready) return;
            _note = note ?? "";
            _force |= force;
            if (tag > 0) Ack.Committed(tag);
            Flush();
        }

        static bool Busy(ref float since)
        {
            if (since < 0) return false;
            if (Time.unscaledTime - since < GiveUp) return true;
            since = -1;
            return false;
        }

        static void Load()
        {
            if (Busy(ref _loading) || Busy(ref _saving)) return;
            _loading = Time.unscaledTime;
            Call("load", SavedGame);
        }

        static void Flush()
        {
            if (!_dirty || Busy(ref _saving) || Busy(ref _loading)) return;
            _dirty = false;
            _saving = Time.unscaledTime;
            int id = Ack.Sent();      // its own number: the answer names it, and an answer to an older write is ignored
            Call("save", SavedGame, Encode(CloudBox.Write(Box)), _remote ?? "", _force, _note, id);
            _force = false;
        }

        /// <summary>Takes in the saved game as it is in the player's account.</summary>
        static void Take(string data)
        {
            data = data ?? "";
            bool same = _remote == data;
            _remote = data;
            if (same) return;
            try { CloudBox.Read(Decode(data), Box); }
            catch (Exception e) { Box.Clear(); Debug.LogWarning("[PlayCloud] saved game unreadable: " + e.Message); }
            if (Changed != null) Changed();
        }

        // ---- answers from PlayCloud.java (UnitySendMessage, on the main thread) ----

        void OnSignedIn(string who)
        {
            var p = (who ?? "").Split('\n');
            PlayerName = p.Length > 1 ? p[1] : "";
            bool was = SignedIn;
            SignedIn = true;
            Answer(true);
            if (!was && Changed != null) Changed();
            Load();
        }

        void OnSignedOut(string why)
        {
            if (!string.IsNullOrEmpty(why)) Debug.Log("[PlayCloud] not signed in: " + why);
            bool was = SignedIn;
            SignedIn = false;
            PlayerName = "";
            _remote = null;
            Box.Clear();
            _dirty = false; Ack.Clear();
            Answer(false);
            if (was && Changed != null) Changed();
        }

        static void Answer(bool ok)
        {
            var done = _asked;
            _asked = null;
            if (done != null) done(ok);
        }

        void OnLoaded(string data)
        {
            _loading = -1;
            if (_dirty) { Flush(); return; }   // ours is on its way out; the write itself checks what is there
            Take(data);
        }

        void OnLoadFailed(string why)
        {
            _loading = -1;
            Debug.LogWarning("[PlayCloud] saved game not read: " + why);
        }

        // Every save answer is "id\npayload". A write given up on (GiveUp) is superseded by the next: a late answer to it
        // must not confirm, reject or fail the write now in flight, so it is ignored.
        void OnSaved(string answer)
        {
            string data; int id = WriteAck.Split(answer, out data);
            if (!Ack.Current(id)) { Debug.Log("[PlayCloud] late answer for write " + id + " ignored"); return; }
            _saving = -1;
            _remote = data;
            double tag = Ack.Saved(id);
            if (tag > 0 && Written != null) Written(tag);
            if (_dirty) Flush();
        }

        void OnChanged(string answer)
        {
            string data; int id = WriteAck.Split(answer, out data);
            if (!Ack.Current(id)) return;
            _saving = -1;
            _dirty = false;   // ours was not written: another device's copy is newer
            Ack.Rejected(id);      // and so is not confirmed: the player is asked which to keep (CloudLocker.Recheck)
            Take(data);
        }

        void OnSaveFailed(string answer)
        {
            string why; int id = WriteAck.Split(answer, out why);
            if (!Ack.Current(id)) return;
            _saving = -1;
            _dirty = true;    // goes out with the next Commit
            Ack.Failed(id);
            Debug.LogWarning("[PlayCloud] saved game not written: " + why);
        }

        static string Encode(string text) { return string.IsNullOrEmpty(text) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(text)); }
        static string Decode(string data) { return string.IsNullOrEmpty(data) ? "" : Encoding.UTF8.GetString(Convert.FromBase64String(data)); }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Call(string method, params object[] args)
        {
            try { using (var c = new AndroidJavaClass(Java)) c.CallStatic(method, args); }
            catch (Exception e) { Debug.LogWarning("[PlayCloud] " + method + ": " + e.Message); }
        }
#else
        static void Call(string method, params object[] args) { }
#endif
    }
}
