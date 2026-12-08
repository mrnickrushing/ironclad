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
    /// Quiet off the device.
    /// </summary>
    public static class FrontierBoards
    {
        public const string Miles = "ironclad.board.miles", Distance = "ironclad.board.distance", Raiders = "ironclad.board.raiders";
        public const string Fireman = "ironclad.board.fireman", Gulch = "ironclad.board.gulch";
        /// <summary>Starts over every week: the furthest mile of a single run.</summary>
        public const string Weekly = "ironclad.board.week";
        public const string TrialBoard = "ironclad.board.trial";      // this week's trial: the same train and luck for all
        public const string HonourPrefix = "ironclad.ach.";

        const string ReportedPref = "ironclad.gc.reported";
        const float Interval = 20f;

        static readonly Dictionary<string, long> Posted = new Dictionary<string, long>();
        static HashSet<string> _reported;
        static float _nextLook;

        static bool OnDevice { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }
        public static bool Seated { get { return OnDevice && Social.localUser.authenticated; } }

        /// <summary>Why the boards can't open right now, or null when they can.</summary>
        public static string Barred
        {
            get
            {
                if (!OnDevice) return "On iPhone and iPad";
                return Seated ? null : "Sign in to Game Center in Settings";
            }
        }

        /// <summary>At launch: iOS signs in quietly, or shows its own sheet the very first time.</summary>
        public static void Wake()
        {
            if (!OnDevice) return;
#if UNITY_IOS
            GameCenterPlatform.ShowDefaultAchievementCompletionBanner(true);
#endif
            Social.localUser.Authenticate(_ => _nextLook = 0);
        }

        /// <summary>Posts what has grown since last time; cheap to call every frame (it looks every 20 s).</summary>
        public static void PostAll(Railroad sim)
        {
            if (sim == null || !Seated || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + Interval;
            var st = sim.State;
            Post(Miles, sim.BestMile);
            Post(Distance, st.miles);
            Post(Raiders, st.kills);
            Post(Fireman, st.bestChain);
            Post(Gulch, st.gulchMiles);
            Award(sim);
        }

        static void Post(string board, long value)
        {
            if (value <= 0) return;
            if (Posted.TryGetValue(board, out long best) && best >= value) return;
            Posted[board] = value;
            Social.ReportScore(value, board, ok => { if (!ok) Posted.Remove(board); });
        }

        static void Award(Railroad sim)
        {
            if (_reported == null)
                _reported = new HashSet<string>(PlayerPrefs.GetString(ReportedPref, "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (var a in Railroad.Honours)
            {
                if (_reported.Contains(a.Id) || !sim.HonourEarned(a)) continue;
                string id = a.Id;
                _reported.Add(id);   // in flight; forgotten again if Game Center refuses it
                Social.ReportProgress(HonourPrefix + id, 100.0, ok =>
                {
                    if (ok) PlayerPrefs.SetString(ReportedPref, string.Join(" ", _reported));
                    else _reported.Remove(id);
                });
            }
        }

        /// <summary>A run ended at this mile; Game Center keeps the week's best.</summary>
        public static void ReportRun(int mile)
        {
            if (Seated && mile > 1) Social.ReportScore(mile, Weekly, _ => { });
        }

        /// <summary>A trial run ended at this mile; Game Center keeps the week's best.</summary>
        public static void ReportTrial(int mile)
        {
            if (Seated && mile > 1) Social.ReportScore(mile, TrialBoard, _ => { });
        }

        public static void ShowTrial()
        {
            if (!Seated) return;
#if UNITY_IOS
            GameCenterPlatform.ShowLeaderboardUI(TrialBoard, TimeScope.AllTime);
#else
            Social.ShowLeaderboardUI();
#endif
        }

        public static void ShowLadders() { if (Seated) Social.ShowLeaderboardUI(); }
        public static void ShowHonours() { if (Seated) Social.ShowAchievementsUI(); }

        public static void ShowWeekly()
        {
            if (!Seated) return;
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
            _reported = null;
            Posted.Clear();
        }
    }
}
