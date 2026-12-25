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
        static float _checking = -1;        // when the sign-in check on coming back went out, -1 = none
        // Sign-in and load requests carry a ticket the Java side echoes; an answer whose ticket isn't the one awaited
        // (superseded, or meant for the player before a switch) is dropped. Saves use their write id (WriteAck).
        static int _tickets;
        static string _authTicket = "", _loadTicket = "";
        static string NextTicket() { return (++_tickets).ToString(); }

        public static bool Supported { get { return Application.platform == RuntimePlatform.Android; } }
        public static bool SignedIn { get; private set; }
        public static string PlayerName { get; private set; } = "";
        /// <summary>Play Games' id for the signed-in player ("" when signed out).</summary>
        public static string PlayerId { get; private set; } = "";
        const string HolderPref = "ironclad.play.holder";
        /// <summary>The Play Games player whose saved game this device last worked with (signed in now, or before).</summary>
        public static string Holder { get { return PlayerId.Length > 0 ? PlayerId : PlayerPrefs.GetString(HolderPref, ""); } }

        /// <summary>Finding out who is signed in after coming back to the front (the player may have switched Google
        /// accounts meanwhile): until the answer nothing is posted or written under the old player.</summary>
        public static bool Checking { get { return _checking >= 0; } }

        /// <summary>A score or achievement sent to Play Games came back: its ticket and whether Play took it.</summary>
        public static event Action<string, bool> Posted;

        /// <summary>Posts a score to a Play Games leaderboard (Play id). False if nothing went out.</summary>
        public static bool PostScore(string playId, long value, string ticket) { return SignedIn && Call("score", playId, value, ticket); }

        /// <summary>Unlocks a Play Games achievement (Play id). False if nothing went out.</summary>
        public static bool Unlock(string playId, string ticket) { return SignedIn && Call("unlock", playId, ticket); }

        /// <summary>Play Games' own leaderboards screen: one board (Play id) or all ("").</summary>
        public static void ShowLadders(string playId, bool weekly = false) { if (SignedIn) Call("showLadders", playId ?? "", weekly); }

        /// <summary>One board, opened on today's scores (Play Games starts its day at 07:00 UTC).</summary>
        public static void ShowLadderToday(string playId) { if (SignedIn) Call("showLadderToday", playId ?? ""); }

        /// <summary>Play Games' own achievements screen.</summary>
        public static void ShowHonours() { if (SignedIn) Call("showHonours"); }

        // A sign-in check with no answer is asked again; Play's own sign-in sheet gets five minutes.
        void Update()
        {
            if (_checking < 0 || Time.unscaledTime - _checking <= GiveUp) return;
            if (_asked != null && Time.unscaledTime - _checking <= 5 * 60f) return;
            Answer(false);
            Check();
        }

        static void Check()
        {
            _checking = Time.unscaledTime;
            _authTicket = NextTicket();
            Call("begin", Host, _authTicket);
        }

        /// <summary>Signed in and the saved game has been read: only then can it be looked at or written.</summary>
        public static bool Ready { get { return SignedIn && _remote != null && !Checking; } }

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
            Check();    // asked again by Update if no answer comes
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
            _checking = Time.unscaledTime;
            _authTicket = NextTicket();
            Call("signIn", _authTicket);
        }

        /// <summary>The app is back in front: sign-in may have changed, and another device may have saved.</summary>
        public static void Resume()
        {
            if (_host == null) return;
            // Always ask again: the player may have switched Google accounts while the game was in the background.
            // Signed in, the answer reads the saved game again.
            if (Checking || _asked != null) return;
            Check();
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
            _loadTicket = NextTicket();
            Call("load", SavedGame, _loadTicket);
        }

        static void Flush()
        {
            if (!_dirty || Checking || !SignedIn || Busy(ref _saving) || Busy(ref _loading)) return;
            if (_loading < 0) _loadTicket = "";   // a read given up on: its answer, if it comes, is old
            _dirty = false;
            _saving = Time.unscaledTime;
            int id = Ack.Sent();      // its own number: the answer names it, and an answer to an older write is ignored
            if (!Call("save", SavedGame, Encode(CloudBox.Write(Box)), _remote ?? "", _force, _note, id))
            {
                _dirty = true; _saving = -1; Ack.Failed(id);   // never went out: kept for the next Commit
                return;
            }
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

        void OnSignedIn(string answer)
        {
            string who;
            if (!Mine(answer, ref _authTicket, out who)) return;
            _checking = -1;
            var p = who.Split('\n');
            string before = PlayerId;
            PlayerId = p.Length > 0 ? p[0] : "";
            if (PlayerId.Length > 0 && PlayerPrefs.GetString(HolderPref, "") != PlayerId) { PlayerPrefs.SetString(HolderPref, PlayerId); PlayerPrefs.Save(); }
            PlayerName = p.Length > 1 ? p[1] : "";
            bool was = SignedIn;
            if (was && before != PlayerId) Forget();   // another player now: nothing of the last one's save carries over
            SignedIn = true;
            Answer(true);
            if ((!was || before != PlayerId) && Changed != null) Changed();
            Load();
        }

        void OnSignedOut(string answer)
        {
            string why;
            if (!Mine(answer, ref _authTicket, out why)) return;
            _checking = -1;
            if (SignedIn) Forget();
            PlayerId = "";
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

        // The saved game as known for the last player goes; answers still owed for it are dropped when they come.
        static void Forget()
        {
            _loadTicket = "";
            _loading = _saving = -1;
            _remote = null;
            Box.Clear();
            _dirty = _force = false;
            Ack.Clear();
        }

        // Splits "ticket\npayload"; false (drop it) unless the ticket is the one awaited, which is then used up.
        static bool Mine(string answer, ref string awaited, out string payload)
        {
            answer = answer ?? "";
            int n = answer.IndexOf('\n');
            string ticket = n < 0 ? answer : answer.Substring(0, n);
            payload = n < 0 ? "" : answer.Substring(n + 1);
            if (awaited.Length == 0 || ticket != awaited) return false;
            awaited = "";
            return true;
        }

        void OnPosted(string answer) { var p = (answer ?? "").Split('\n'); if (Posted != null) Posted(p[0], p.Length > 1 && p[1] == "1"); }

        void OnLoaded(string answer)
        {
            string data;
            if (!Mine(answer, ref _loadTicket, out data)) return;
            _loading = -1;
            if (_dirty) { Flush(); return; }   // ours is on its way out; the write itself checks what is there
            Take(data);
        }

        void OnLoadFailed(string answer)
        {
            string why;
            if (!Mine(answer, ref _loadTicket, out why)) return;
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
        static bool Call(string method, params object[] args)
        {
            try { using (var c = new AndroidJavaClass(Java)) c.CallStatic(method, args); return true; }
            catch (Exception e) { Debug.LogWarning("[PlayCloud] " + method + ": " + e.Message); return false; }
        }
#else
        static bool Call(string method, params object[] args) { return false; }
#endif
    }
}
