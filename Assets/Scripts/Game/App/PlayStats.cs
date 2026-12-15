using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Anonymous play statistics for Ironclad's own Cloudflare Worker (Tools/stats-worker, kept in D1), to learn where
    /// the line loses players: sittings, stations reached, runs ended, wagons built, lines opened, cards taken, the shop
    /// and how each purchase ended (product id only, never a price or receipt), rewarded ads, Settings switches, sign-in
    /// and the cloud save's choices, the reminder permission, uncaught errors (a short cleaned message and where), and a
    /// frame-rate reading every five minutes. The player is a random id made on this device and hashed before it is
    /// sent; no name, no advertising id, no tracking. Never from the Editor, and not at all once Settings turns it off.
    /// Events wait in a short queue that survives a restart and go out in batches.
    /// </summary>
    public sealed class PlayStats : MonoBehaviour
    {
        public const string Endpoint = "https://ironclad-stats.mrnickrushing.workers.dev/ingest";
        const string Pepper = "ironclad-2b9e";   // fixed, so one device keeps one hashed id
        const string IdPref = "ironclad.stats.id", MutedPref = "ironclad.stats.muted", BacklogPref = "ironclad.stats.waiting";
        const int Keep = 200, Batch = 50;
        const float PostEvery = 60f, FrameReadingEvery = 300f;

        static PlayStats _live;

        /// <summary>The Settings switch: on unless the player turned it off. Turning it off drops what was waiting.</summary>
        public static bool Consent
        {
            get { return PlayerPrefs.GetInt(MutedPref, 0) == 0; }
            set
            {
                PlayerPrefs.SetInt(MutedPref, value ? 0 : 1);
                PlayerPrefs.DeleteKey(BacklogPref);
                PlayerPrefs.Save();
                if (!value && _live != null) { _live._outbox.Clear(); _live._outboxRound++; }
            }
        }

        /// <summary>A debug or TestFlight install: its statistics are flagged as test data and it gets test ads.</summary>
        public static bool TestInstall { get { return Debug.isDebugBuild || InstalledForTesting(); } }

        /// <summary>The last events built, sent or not, for the Editor and tests.</summary>
        public static readonly List<string> Recent = new List<string>();

        /// <summary>Queues an event if statistics are running (safe from anywhere, at any time).</summary>
        public static void Jot(string type, params (string key, string value)[] extra) { _live?.Record(type, float.NaN, extra); }

        /// <summary>A Settings switch thrown: its name and which way it now points.</summary>
        public static void Flipped(string what, bool nowOn) { Jot("Settings.changed", ("Settings.name", what), ("Settings.on", nowOn ? "true" : "false")); }

        // ---- the fault log: exceptions nobody caught ----
        const int FaultsEachSitting = 10;
        readonly List<string> _faultsHeard = new List<string>();
        bool _inFault;

        void Overheard(string message, string trace, LogType kind)
        {
            if (kind != LogType.Exception || _inFault) return;
            _inFault = true;     // a fault while recording one is never recorded in turn
            try
            {
                string said = Blank(message, 100);
                if (_faultsHeard.Count >= FaultsEachSitting || _faultsHeard.Contains(said)) return;
                _faultsHeard.Add(said);
                string spot = "";
                foreach (var row in (trace ?? "").Split('\n'))
                    if (row.Trim().Length > 0) { spot = Blank(row, 150); break; }
                Record("Error.caught", float.NaN, ("Error.message", said), ("Error.site", spot));
            }
            catch (Exception) { }
            finally { _inFault = false; }
        }

        static readonly System.Text.RegularExpressions.Regex MailBits = new System.Text.RegularExpressions.Regex(@"\S+@\S+\.\S+"),
            LongCodes = new System.Text.RegularExpressions.Regex(@"(?=[A-Za-z0-9_\-+/=]*\d)[A-Za-z0-9_\-+/=]{24,}"),
            HomePaths = new System.Text.RegularExpressions.Regex(@"(?<=/(?:Users|home|var/mobile/Containers/Data/Application|data/user/\d+)/)[^/\s]+");

        /// <summary>Text cleared for sending: one line, with e-mail addresses, long codes or tokens and the folder under a
        /// home or app container blanked, and no longer than <paramref name="most"/> characters.</summary>
        public static string Blank(string text, int most)
        {
            var t = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            t = MailBits.Replace(t, "~mail~");
            t = HomePaths.Replace(t, "~");
            t = LongCodes.Replace(t, "~code~");
            return t.Length > most ? t.Substring(0, most) : t;
        }

        void OnDestroy() { Application.logMessageReceived -= Overheard; }

        /// <summary>Delete my data: drops the queue and starts again under a brand-new random id.</summary>
        public static void Forget()
        {
            // What this install already sent is deleted on the server too. The old hashed id waits in ErasePref until
            // the server has confirmed, so a deletion made offline still happens (tried again at each launch).
            string old = PlayerPrefs.GetString(IdPref, "");
            if (old.Length > 0) PlayerPrefs.SetString(ErasePref, Sha256Hex(old + Pepper));
            PlayerPrefs.DeleteKey(BacklogPref);
            PlayerPrefs.SetString(IdPref, Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
            if (_live == null) return;
            _live._outbox.Clear();
            _live._outboxRound++;
            _live._who = Sha256Hex(PlayerPrefs.GetString(IdPref) + Pepper);
            _live.NewSitting();
            _live.EraseOwed();
        }

        const string ErasePref = "ironclad.stats.erase";
        static string Server { get { return Endpoint.Substring(0, Endpoint.LastIndexOf('/')); } }
        /// <summary>The stats server's address (Sign in with Apple on Android sends Apple's answer through it).</summary>
        public static string ServerAddress { get { return Server; } }

        /// <summary>Sign in with Apple on Android: picks up Apple's answer parked at the server, with the secret only this
        /// phone holds. done(identity token, given name, refresh token for Delete account or "") or done(null, null, null).</summary>
        public static void CollectApple(string secret, Action<string, string, string> done)
        {
            if (_live == null) { done(null, null, null); return; }
            _live.StartCoroutine(_live.Collect(secret, done));
        }

        IEnumerator Collect(string secret, Action<string, string, string> done)
        {
            using (var post = new UnityWebRequest(Server + "/apple/collect", UnityWebRequest.kHttpVerbPOST))
            {
                post.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"secret\":\"" + secret + "\"}")) { contentType = "application/json" };
                post.downloadHandler = new DownloadHandlerBuffer();
                post.timeout = 15;
                yield return post.SendWebRequest();
                Parcel got = null;
                if (post.responseCode == 200) { try { got = JsonUtility.FromJson<Parcel>(post.downloadHandler.text); } catch (Exception) { got = null; } }
                if (got == null || string.IsNullOrEmpty(got.token)) done(null, null, null); else done(got.token, got.given, got.keep ?? "");
            }
        }

        [Serializable] sealed class Parcel { public string token = ""; public string given = ""; public string keep = ""; }

        void EraseOwed()
        {
            string owed = PlayerPrefs.GetString(ErasePref, "");
            if (owed.Length == 64 && !Application.isEditor) StartCoroutine(Erase(owed));
        }

        IEnumerator Erase(string device)
        {
            using (var post = new UnityWebRequest(Server + "/erase", UnityWebRequest.kHttpVerbPOST))
            {
                post.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"device\":\"" + device + "\"}")) { contentType = "application/json" };
                post.downloadHandler = new DownloadHandlerBuffer();
                post.timeout = 15;
                yield return post.SendWebRequest();
                // Erased, or refused for good: either way there is nothing more to ask. Offline or busy: next launch.
                if ((post.responseCode == 200 || post.responseCode == 422) && PlayerPrefs.GetString(ErasePref, "") == device)
                { PlayerPrefs.DeleteKey(ErasePref); PlayerPrefs.Save(); }
            }
        }

        /// <summary>Delete account: hands Apple's one-time code to the server, which ends Sign in with Apple for the game.
        /// done(true) only when Apple confirmed it.</summary>
        public static void UnlinkApple(string code, Action<bool> done)
        {
            if (_live == null || string.IsNullOrEmpty(code) || Application.isEditor) { done(false); return; }
            _live.StartCoroutine(_live.Unlink("code", code, done));
        }

        /// <summary>Delete account for a sign-in made on Android: hands the server the refresh token it traded for when
        /// the player signed in (CollectApple), and the server has Apple revoke it. done(true) only when Apple confirmed it.</summary>
        public static void UnlinkAppleWeb(string keep, Action<bool> done)
        {
            if (_live == null || string.IsNullOrEmpty(keep) || Application.isEditor) { done(false); return; }
            _live.StartCoroutine(_live.Unlink("keep", keep, done));
        }

        IEnumerator Unlink(string field, string value, Action<bool> done)
        {
            using (var post = new UnityWebRequest(Server + "/unlink", UnityWebRequest.kHttpVerbPOST))
            {
                string body = "{\"" + field + "\":\"" + value.Replace("\\", "").Replace("\"", "") + "\"}";
                post.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                post.downloadHandler = new DownloadHandlerBuffer();
                post.timeout = 15;
                yield return post.SendWebRequest();
                done(post.responseCode == 200);
            }
        }

        readonly List<string> _outbox = new List<string>();
        int _outboxRound;   // goes up when the outbox is emptied, so a batch already in the air leaves the new one alone
        readonly Watch _watch = new Watch();
        string _who, _sitting;
        bool _newPlayer, _greeted, _posting, _testInstall;
        float _postIn = 10f, _readingIn = FrameReadingEvery, _frameTime, _sittingFrom;
        int _frameCount;

        static bool Sending { get { return !Application.isEditor && Consent; } }

        void Awake()
        {
            _live = this;
            Application.logMessageReceived += Overheard;
            EraseOwed();
            _newPlayer = !PlayerPrefs.HasKey(IdPref);
            if (_newPlayer) { PlayerPrefs.SetString(IdPref, Guid.NewGuid().ToString("N")); PlayerPrefs.Save(); }
            _who = Sha256Hex(PlayerPrefs.GetString(IdPref) + Pepper);
            _testInstall = TestInstall;
            NewSitting();
            string backlog = PlayerPrefs.GetString(BacklogPref, "");
            PlayerPrefs.DeleteKey(BacklogPref);
            if (Consent && backlog.Length > 0) _outbox.AddRange(backlog.Split('\n'));
        }

        void NewSitting()
        {
            _sitting = Guid.NewGuid().ToString();
            _sittingFrom = Time.realtimeSinceStartup;
            _faultsHeard.Clear();
        }

        void Update()
        {
            var sim = IroncladGame.Rules;
            if (sim == null) return;
            if (!_greeted) { _greeted = true; Record("Session.started", float.NaN, ("Session.firstLaunch", _newPlayer ? "true" : "false")); }
            _watch.Look(sim, this);
            ReadFrames();
            _postIn -= Time.unscaledDeltaTime;
            if (_postIn <= 0 || _outbox.Count >= Batch) { _postIn = PostEvery; PostSome(); }
        }

        void ReadFrames()
        {
            _frameTime += Time.unscaledDeltaTime;
            _frameCount++;
            _readingIn -= Time.unscaledDeltaTime;
            if (_readingIn > 0) return;
            float fps = _frameCount / Mathf.Max(0.001f, _frameTime);
            Record("Performance.sample", fps, ("Performance.fps", Mathf.RoundToInt(fps).ToString(CultureInfo.InvariantCulture)), ("Performance.screen", Screen.width + "x" + Screen.height));
            _readingIn = FrameReadingEvery;
            _frameTime = 0;
            _frameCount = 0;
        }

        /// <summary>Notices what changed in the save since last frame and logs it as events.</summary>
        sealed class Watch
        {
            Railroad _sim;
            int _stations, _wagons, _lines, _engines, _tutorial, _upgrades, _lastMile, _markedMile;
            long _runs, _cards;
            RunState _run;
            bool _lastTrial, _lastPractice;

            // The miles a run is marked at, so the first sessions show where players stop (only early on, to keep it small).
            static readonly int[] Marks = { 1, 2, 3, 5, 7, 10, 12, 15, 20, 25, 30, 40, 50, 75, 100 };
            const int MarkRuns = 20;

            public void Look(Railroad sim, PlayStats stats)
            {
                var st = sim.State;
                if (sim != _sim)
                {
                    _sim = sim;
                    _stations = sim.BestMile / 10; _runs = st.runs; _wagons = st.cars.Count; _lines = LinesOpen(sim);
                    _engines = st.engines; _tutorial = st.lessonStep; _cards = st.cardsTaken; _upgrades = st.upgrades.Count;
                    _run = st.run; _markedMile = _run != null ? _run.mile : 0;
                }
                var inv = CultureInfo.InvariantCulture;
                if (st.run != _run)
                {
                    _run = st.run;
                    if (_run != null)
                    {
                        _markedMile = 0;
                        stats.Record("Run.started", _run.startMile, ("Run.trial", _run.trial ? "true" : "false"), ("Run.practice", _run.practice ? "true" : "false"),
                            ("Run.number", (st.runs + 1).ToString(inv)));
                    }
                }
                if (_run != null)
                {
                    _lastMile = _run.mile; _lastTrial = _run.trial; _lastPractice = _run.practice;
                    if (st.runs < MarkRuns && _run.mile > _markedMile && !_run.practice)
                    {
                        _markedMile = _run.mile;
                        if (System.Array.IndexOf(Marks, _run.mile) >= 0)
                            stats.Record("Run.mile", _run.mile, ("Run.hull", (_run.hullMax > 0 ? _run.hull / _run.hullMax : 0).ToString("0.00", inv)), ("Run.number", (st.runs + 1).ToString(inv)));
                    }
                }
                if (st.lessonStep != _tutorial) { _tutorial = st.lessonStep; stats.Record("Tutorial.step", _tutorial); }
                if (st.cardsTaken != _cards)
                {
                    _cards = st.cardsTaken;
                    var run = st.run;
                    if (run != null && run.cards.Count > 0)
                    {
                        var card = run.cards[run.cards.Count - 1];
                        stats.Record("Card.taken", float.NaN, ("Card.id", card.card), ("Card.rarity", card.rarity.ToString(CultureInfo.InvariantCulture)), ("Card.mile", run.mile.ToString(CultureInfo.InvariantCulture)));
                    }
                }
                int stations = sim.BestMile / 10;
                if (stations > _stations) stats.Record("Progress.station", float.NaN);
                _stations = stations;
                if (st.runs != _runs) { _runs = st.runs; stats.Record("Run.ended", _lastMile, ("Run.trial", _lastTrial ? "true" : "false"), ("Run.practice", _lastPractice ? "true" : "false")); }
                if (st.cars.Count > _wagons) stats.Record("Wagon.built", float.NaN, ("Wagon.id", st.cars[st.cars.Count - 1].id));   // fewer means a new engine, not a build
                if (st.upgrades.Count > _upgrades) stats.Record("Upgrade.first", st.upgrades.Count, ("Upgrade.id", st.upgrades[st.upgrades.Count - 1].id));
                _upgrades = st.upgrades.Count;
                _wagons = st.cars.Count;
                if (st.engines != _engines) { _engines = st.engines; stats.Record("Engine.renewed", st.charters); }
                int lines = LinesOpen(sim);
                if (lines != _lines) { _lines = lines; stats.Record("Line.opened", float.NaN); }
            }
        }

        static int LinesOpen(Railroad sim)
        {
            int open = 0;
            for (int i = 0; i < Roster.Routes.Count; i++) if (sim.RouteOpen(i)) open++;
            return open;
        }

        static string Platform()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer) return Application.platform.ToString();
            return SystemInfo.deviceModel.StartsWith("iPad", StringComparison.Ordinal) ? "iPadOS" : "iOS";
        }

        void Record(string type, float value, params (string key, string value)[] extra)
        {
            var inv = CultureInfo.InvariantCulture;
            var fields = new List<(string, string)>(24)
            {
                ("App.version", Application.version),
                ("App.debug", Debug.isDebugBuild ? "true" : "false"),
                ("Device.platform", Platform()),
                ("Device.model", SystemInfo.deviceModel),
                ("Device.os", SystemInfo.operatingSystem),
                ("Device.locale", CultureInfo.CurrentCulture.Name),
            };
            var sim = IroncladGame.Rules;
            if (sim != null)
            {
                var st = sim.State;
                fields.Add(("Game.bestMile", sim.BestMile.ToString(inv)));
                fields.Add(("Game.line", Roster.Routes[st.route].Id));
                fields.Add(("Game.lines", LinesOpen(sim).ToString(inv)));
                fields.Add(("Game.runs", st.runs.ToString(inv)));
                fields.Add(("Game.wagons", (st.cars.Count - 1).ToString(inv)));
                fields.Add(("Game.mile", (sim.Run != null ? sim.Run.mile : 0).ToString(inv)));
                fields.Add(("Game.minutesPlayed", ((long)(st.played / 60)).ToString(inv)));
                fields.Add(("Player.cohort", st.testGroup.ToString(inv)));
                fields.Add(("Player.starter", sim.StarterVariant));
                fields.Add(("Player.pass", sim.SkipsAds ? "true" : "false"));
                fields.Add(("Player.adsWatched", st.advertsSeen.ToString(inv)));
            }
            fields.Add(("Session.minutes", ((int)((Time.realtimeSinceStartup - _sittingFrom) / 60f)).ToString(inv)));
            fields.AddRange(extra);

            var json = new JsonLine()
                .Field("name", type).Field("device", _who).Field("sitting", _sitting)
                .Field("at", DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", inv))
                .Flag("test", _testInstall);
            if (!float.IsNaN(value)) json.Number("n", value);
            string line = json.Object("data", fields).Close();

            Recent.Add(line);
            while (Recent.Count > 30) Recent.RemoveAt(0);
            if (!Sending) return;
            _outbox.Add(line);
            if (_outbox.Count > Keep) { _outbox.RemoveRange(0, _outbox.Count - Keep); _outboxRound++; }   // a batch in the air no longer lines up with the head
        }

        void Record(string type, float value) { Record(type, value, Array.Empty<(string, string)>()); }

        /// <summary>A tiny JSON writer for one event: string fields, one bool, one number and a flat object.</summary>
        sealed class JsonLine
        {
            readonly StringBuilder _b = new StringBuilder(640);
            bool _first = true;

            public JsonLine() { _b.Append('{'); }

            JsonLine Key(string k) { if (!_first) _b.Append(','); _first = false; Quote(_b, k); _b.Append(':'); return this; }
            public JsonLine Field(string k, string v) { Key(k); Quote(_b, v ?? ""); return this; }
            public JsonLine Flag(string k, bool v) { Key(k); _b.Append(v ? "true" : "false"); return this; }
            public JsonLine Number(string k, float v) { Key(k); _b.Append(v.ToString("0.###", CultureInfo.InvariantCulture)); return this; }

            public JsonLine Object(string k, List<(string, string)> fields)
            {
                Key(k);
                _b.Append('{');
                for (int i = 0; i < fields.Count; i++)
                {
                    if (i > 0) _b.Append(',');
                    Quote(_b, fields[i].Item1);
                    _b.Append(':');
                    Quote(_b, fields[i].Item2 ?? "");
                }
                _b.Append('}');
                return this;
            }

            public string Close() { return _b.Append('}').ToString(); }

            static void Quote(StringBuilder b, string s)
            {
                b.Append('"');
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': b.Append("\\\""); break;
                        case '\\': b.Append("\\\\"); break;
                        default:
                            if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else b.Append(c);
                            break;
                    }
                }
                b.Append('"');
            }
        }

        void PostSome()
        {
            if (!Sending || _posting || _outbox.Count == 0) return;
            if (Application.internetReachability == NetworkReachability.NotReachable) return;
            StartCoroutine(PostBatch(Math.Min(Batch, _outbox.Count)));
        }

        IEnumerator PostBatch(int count)
        {
            _posting = true;
            int round = _outboxRound;
            byte[] body = Encoding.UTF8.GetBytes("{\"events\":[" + string.Join(",", _outbox.GetRange(0, count)) + "]}");
            using (var post = new UnityWebRequest(Endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                post.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/json; charset=utf-8" };
                post.downloadHandler = new DownloadHandlerBuffer();
                post.timeout = 15;
                yield return post.SendWebRequest();
                switch (post.responseCode)
                {
                    // Taken, or refused in a way that would only be refused again: off the queue either way.
                    case 200: case 400: case 413: case 422: if (round == _outboxRound) _outbox.RemoveRange(0, Math.Min(count, _outbox.Count)); break;
                    // The Worker is busy: try again soon. Anything else (offline, timeouts) waits for the next round.
                    case 503: _postIn = 10f; break;
                }
            }
            _posting = false;
        }

        // Unity also calls OnApplicationPause(false) as the app starts: only a return from a real pause is a new sitting,
        // or every launch was counted twice.
        bool _wasPaused;

        void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                if (!_wasPaused) return;
                _wasPaused = false;
                NewSitting();   // back after a while: a new sitting
                Record("Session.started", float.NaN, ("Session.firstLaunch", "false"));
                return;
            }
            _wasPaused = true;
            Record("Session.paused", float.NaN, ("Session.seconds", ((int)(Time.realtimeSinceStartup - _sittingFrom)).ToString(CultureInfo.InvariantCulture)));
            Stash();
            PostSome();
        }

        void OnApplicationQuit() { Stash(); }

        /// <summary>Whatever hasn't been sent waits for the next launch.</summary>
        void Stash()
        {
            if (!Sending) return;
            if (_outbox.Count == 0) PlayerPrefs.DeleteKey(BacklogPref);
            else PlayerPrefs.SetString(BacklogPref, string.Join("\n", _outbox));
            PlayerPrefs.Save();
        }

        static string Sha256Hex(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++) hex.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int ironclad_install_is_test();
        static bool InstalledForTesting() { try { return ironclad_install_is_test() != 0; } catch (Exception) { return false; } }
#else
        static bool InstalledForTesting() { return false; }
#endif
    }
}
