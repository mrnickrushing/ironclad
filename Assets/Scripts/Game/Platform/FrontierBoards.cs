using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.SocialPlatforms;
#if UNITY_IOS
using UnityEngine.SocialPlatforms.GameCenter;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Ironclad on Game Center: the leaderboards (furthest mile, total miles, raiders, the fireman's best chain, miles
    /// in the gulch, and the weekly board) and the achievements. The player's own Game Center account; nothing of ours
    /// in between. Ids match Tools/appstore/gamecenter.py: <c>ironclad.board.*</c> and <c>ironclad.ach.&lt;id&gt;</c>.
    /// On Android the same boards and achievements live in Google Play Games (made to match, ids in
    /// docs/play/games.json; Play keeps each board's day, week and all-time) and go out through <see cref="PlayCloud"/>
    /// once the player is signed in there; what was reported is remembered per Play player. Quiet elsewhere.
    /// </summary>
    public static class FrontierBoards
    {
        public const string Miles = "ironclad.board.miles", Distance = "ironclad.board.distance", Raiders = "ironclad.board.raiders";
        public const string Fireman = "ironclad.board.fireman", Gulch = "ironclad.board.gulch";
        /// <summary>Starts over every week: the furthest mile of a single run.</summary>
        public const string Weekly = "ironclad.board.week";
        public const string TrialBoard = "ironclad.board.trial";      // this week's trial: the same train and luck for all
        /// <summary>Today's Dispatch: starts over every day at 07:00 UTC (<see cref="Railroad.DispatchDay"/>).</summary>
        public const string DispatchBoard = "ironclad.board.dispatch";
        public const string HonourPrefix = "ironclad.ach.";

        const string ReportedPref = "ironclad.gc.reported";
        const string WaitingPref = "ironclad.gc.waiting";      // weekly scores not yet taken: "board value week" per line
        const float Interval = 20f;

        static readonly Dictionary<string, long> Posted = new Dictionary<string, long>();
        static HashSet<string> _reported;
        static float _nextLook;

        static bool OnDevice { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }
        static bool OnPlay { get { return PlayCloud.Supported; } }
        public static bool Seated
        {
            get { return OnDevice ? Social.localUser.authenticated : OnPlay && PlayCloud.SignedIn && !PlayCloud.Checking && PlayCloud.PlayerId.Length > 0; }
        }

        // Google Play Games' ids for the same boards and achievements (docs/play/games.json).
        static readonly Dictionary<string, string> PlayLadders = new Dictionary<string, string>
        {
            { "ironclad.board.miles", "CgkI78rksvEMEAIQAQ" },
            { "ironclad.board.distance", "CgkI78rksvEMEAIQAg" },
            { "ironclad.board.raiders", "CgkI78rksvEMEAIQAw" },
            { "ironclad.board.fireman", "CgkI78rksvEMEAIQBA" },
            { "ironclad.board.gulch", "CgkI78rksvEMEAIQBQ" },
            { "ironclad.board.week", "CgkI78rksvEMEAIQBg" },
            { "ironclad.board.trial", "CgkI78rksvEMEAIQBw" }
        };
        static readonly Dictionary<string, string> PlayHonours = new Dictionary<string, string>
        {
            { "mile10", "CgkI78rksvEMEAIQCA" },
            { "mile25", "CgkI78rksvEMEAIQCQ" },
            { "mile50", "CgkI78rksvEMEAIQCg" },
            { "mile100", "CgkI78rksvEMEAIQCw" },
            { "badlands", "CgkI78rksvEMEAIQDA" },
            { "pass", "CgkI78rksvEMEAIQDQ" },
            { "canyon", "CgkI78rksvEMEAIQDg" },
            { "kills1k", "CgkI78rksvEMEAIQDw" },
            { "kills25k", "CgkI78rksvEMEAIQEA" },
            { "boss5", "CgkI78rksvEMEAIQEQ" },
            { "boss50", "CgkI78rksvEMEAIQEg" },
            { "wagons4", "CgkI78rksvEMEAIQEw" },
            { "wagons9", "CgkI78rksvEMEAIQFA" },
            { "long", "CgkI78rksvEMEAIQFQ" },
            { "cards30", "CgkI78rksvEMEAIQFg" },
            { "whistle50", "CgkI78rksvEMEAIQFw" },
            { "runs100", "CgkI78rksvEMEAIQGA" }
        };

        // Requests out to Play Games by ticket: the answer's handler, what it is for (one at a time each), when sent.
        sealed class Out { public Action<bool> Done; public string What; public float At; }
        static readonly Dictionary<string, Out> _out = new Dictionary<string, Out>();
        static int _ticket;
        static bool _listening;
        static string _seatedAs;    // the player Posted and _reported belong to ("" on Game Center)

        static string ReportedKey { get { return OnDevice ? ReportedPref : ReportedPref + ".play." + Digest(PlayCloud.PlayerId); } }

        static void Listen()
        {
            if (_listening || !OnPlay) return;
            _listening = true;
            PlayCloud.Posted += (ticket, ok) =>
            {
                Out o;
                if (_out.TryGetValue(ticket, out o)) { _out.Remove(ticket); o.Done(ok); }
            };
            PlayCloud.Changed += () => _nextLook = 0;
        }

        static void DropOut()
        {
            var all = new List<Out>(_out.Values);
            _out.Clear();
            foreach (var o in all) o.Done(false);
        }

        static bool Dispatch(string what, Action<bool> done, Func<string, bool> go)
        {
            foreach (var o in _out.Values) if (o.What == what) return false;
            string ticket = (++_ticket).ToString();
            _out[ticket] = new Out { Done = done, What = what, At = Time.unscaledTime };
            if (go(ticket)) return true;
            _out.Remove(ticket);
            return false;
        }

        // False when nothing went out (the caller doesn't count it as sent).
        static bool SendScore(string board, long value, Action<bool> done)
        {
            if (OnDevice) { Social.ReportScore(value, board, done); return true; }
            string play;
            return PlayLadders.TryGetValue(board, out play) && Dispatch("board:" + board, done, t => PlayCloud.PostScore(play, value, t));
        }

        static bool SendHonour(string id, Action<bool> done)
        {
            if (OnDevice) { Social.ReportProgress(HonourPrefix + id, 100.0, done); return true; }
            string play;
            return PlayHonours.TryGetValue(id, out play) && Dispatch("honour:" + id, done, t => PlayCloud.Unlock(play, t));
        }

        static string Digest(string id)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(id ?? ""))).Replace("-", "").Substring(0, 16);
        }

        /// <summary>Why the boards can't open right now, or null when they can.</summary>
        public static string Barred
        {
            get
            {
                if (OnPlay) return Seated ? null : "Sign in to Google Play Games first";
                if (!OnDevice) return "On iPhone and iPad";
                return Seated ? null : "Sign in to Game Center in Settings";
            }
        }

        /// <summary>At launch: iOS signs in quietly, or shows its own sheet the very first time.</summary>
        public static void Wake()
        {
            Listen();
            if (!OnDevice) return;
#if UNITY_IOS
            GameCenterPlatform.ShowDefaultAchievementCompletionBanner(true);
#endif
            Social.localUser.Authenticate(_ => _nextLook = 0);
        }

        /// <summary>Posts what has grown since last time; cheap to call every frame (it looks every 20 s).</summary>
        public static void PostAll(Railroad sim)
        {
            if (OnPlay)
            {
                List<string> stale = null;    // no answer from Play Games within 30 s: counts as not taken
                foreach (var kv in _out) if (Time.unscaledTime - kv.Value.At > 30f) (stale ?? (stale = new List<string>())).Add(kv.Key);
                if (stale != null) foreach (var t in stale) { var o = _out[t]; _out.Remove(t); o.Done(false); }
            }
            if (sim == null || !Seated || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + Interval;
            string who = OnDevice ? "" : PlayCloud.PlayerId;
            if (who != _seatedAs) { _seatedAs = who; _reported = null; Posted.Clear(); DropOut(); }
            var st = sim.State;
            Post(Miles, sim.BestMile);
            Post(Distance, st.miles);
            Post(Raiders, st.kills);
            Post(Fireman, st.bestChain);
            Post(Gulch, st.gulchMiles);
            Award(sim);
            SendWaiting(sim.Week, sim.DispatchDay);
        }

        static void Post(string board, long value)
        {
            if (value <= 0) return;
            if (Posted.TryGetValue(board, out long best) && best >= value) return;
            Posted[board] = value;
            if (!SendScore(board, value, ok => { if (!ok && Posted.TryGetValue(board, out long now) && now == value) Posted.Remove(board); }))
                Posted.Remove(board);
        }

        static void Award(Railroad sim)
        {
            string key = ReportedKey;
            if (_reported == null)
                _reported = new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries));
            var reported = _reported;
            foreach (var a in Railroad.Honours)
            {
                if (reported.Contains(a.Id) || !sim.HonourEarned(a)) continue;
                string id = a.Id;
                reported.Add(id);    // in flight; forgotten again if the store refuses it
                if (!SendHonour(id, ok =>
                {
                    if (!ok) { reported.Remove(id); return; }
                    if (reported != _reported) return;
                    // Only what the store confirmed is written down, not others still on their way.
                    var kept = new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries));
                    if (kept.Add(id)) { PlayerPrefs.SetString(key, string.Join(" ", kept)); PlayerPrefs.Save(); }
                })) reported.Remove(id);
            }
        }

        /// <summary>A run ended at this mile; Game Center keeps the week's best.</summary>
        public static void ReportRun(int mile, long week)
        {
            if (mile > 1) Submit(Weekly, mile, week);
        }

        /// <summary>A trial run cleared this mile in this (UTC) week; Game Center keeps the week's best.</summary>
        public static void ReportTrial(int cleared, long week)
        {
            if (cleared > 0) Submit(TrialBoard, cleared, week);
        }

        /// <summary>A dispatch run cleared this mile on this dispatch day; the store keeps the day's best.</summary>
        public static void ReportDispatch(int cleared, long day)
        {
            if (cleared > 0) Submit(DispatchBoard, cleared, day);
        }

        /// <summary>Sends a weekly score now, or keeps it (signed out, offline, refused) to send again while its week
        /// is still on (<see cref="SendWaiting"/>), instead of losing it.</summary>
        static void Submit(string board, long value, long week)
        {
            if (!OnDevice && !OnPlay) return;
            if (!Seated) { Keep(board, value, week); return; }
            if (!SendScore(board, value, ok => { if (!ok) Keep(board, value, week); })) Keep(board, value, week);
        }

        static List<string[]> Waiting()
        {
            var list = new List<string[]>();
            foreach (var line in PlayerPrefs.GetString(WaitingPref, "").Split('\n'))
            {
                var f = line.Split(' ');
                if (f.Length == 3) list.Add(f);
            }
            return list;
        }

        static void Store(List<string[]> list)
        {
            var lines = new List<string>();
            foreach (var f in list) lines.Add(string.Join(" ", f));
            PlayerPrefs.SetString(WaitingPref, string.Join("\n", lines));
            PlayerPrefs.Save();
        }

        /// <summary>Keeps the best score waiting for each board and week.</summary>
        static void Keep(string board, long value, long week)
        {
            var list = Waiting();
            string w = week.ToString();
            var same = list.Find(f => f[0] == board && f[2] == w);
            if (same != null) { if (long.TryParse(same[1], out long had) && had >= value) return; same[1] = value.ToString(); }
            else list.Add(new[] { board, value.ToString(), w });
            Store(list);
        }

        /// <summary>Sends the scores kept while their week is still Game Center's current one; older ones are dropped
        /// (that week's board has closed, and a score sent now would land on this week's).</summary>
        static void SendWaiting(long week, long day)
        {
            var list = Waiting();
            if (list.Count == 0) return;
            // Other weeks are dropped now; this week's stay kept until the store has taken them.
            var current = list.FindAll(f => long.TryParse(f[2], out long w) && w == (f[0] == DispatchBoard ? day : week));
            if (current.Count != list.Count) Store(current);
            foreach (var f in current)
            {
                if (!long.TryParse(f[1], out long value)) continue;
                string board = f[0], v = f[1], wk = f[2];
                SendScore(board, value, ok =>
                {
                    if (!ok) return;
                    var now = Waiting();
                    if (now.RemoveAll(x => x[0] == board && x[1] == v && x[2] == wk) > 0) Store(now);
                });
            }
        }

        public static void ShowTrial()
        {
            if (!Seated) return;
            if (OnPlay) { PlayCloud.ShowLadders(PlayLadders[TrialBoard], true); return; }
#if UNITY_IOS
            GameCenterPlatform.ShowLeaderboardUI(TrialBoard, TimeScope.AllTime);
#else
            Social.ShowLeaderboardUI();
#endif
        }

        public static void ShowDispatch()
        {
            if (!Seated) return;
            if (OnPlay) { string play; if (PlayLadders.TryGetValue(DispatchBoard, out play)) PlayCloud.ShowLadders(play, true); else PlayCloud.ShowLadders(""); return; }
#if UNITY_IOS
            GameCenterPlatform.ShowLeaderboardUI(DispatchBoard, TimeScope.AllTime);
#else
            Social.ShowLeaderboardUI();
#endif
        }

        public static void ShowLadders() { if (!Seated) return; if (OnPlay) PlayCloud.ShowLadders(""); else Social.ShowLeaderboardUI(); }
        public static void ShowHonours() { if (!Seated) return; if (OnPlay) PlayCloud.ShowHonours(); else Social.ShowAchievementsUI(); }

        public static void ShowWeekly()
        {
            if (!Seated) return;
            if (OnPlay) { PlayCloud.ShowLadders(PlayLadders[Weekly], true); return; }
#if UNITY_IOS
            GameCenterPlatform.ShowLeaderboardUI(Weekly, TimeScope.AllTime);
#else
            Social.ShowLeaderboardUI();
#endif
        }

        /// <summary>Delete my data: this device forgets what it posted (Game Center keeps the player's own record).</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(ReportedPref);
            if (OnPlay && PlayCloud.PlayerId.Length > 0) PlayerPrefs.DeleteKey(ReportedKey);
            _reported = null;
            Posted.Clear();
            DropOut();
        }
    }
}
