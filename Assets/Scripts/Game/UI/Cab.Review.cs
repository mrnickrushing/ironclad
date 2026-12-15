using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Asking for a review: after a run past mile 20 once the player has 12 stars, a moment after the end screen closes,
    /// the store's own prompt is requested (Apple's rating sheet; on Android Google Play's in-app review through
    /// Plugins/Android/CommentBook.java). Nothing of the game's own comes before it (App Review 5.6.1), and the store
    /// decides whether it shows. Three requests at most, 120 days apart; a request counts once the store accepted it (Play:
    /// once its card was prepared), since neither store says whether a prompt actually appeared.
    /// Settings keeps a row that goes straight to the store's review page.
    /// </summary>
    public sealed partial class Cab
    {
        const string ReviewAskedPref = "ironclad.review.asked", ReviewPunchesPref = "ironclad.review.punches", ReviewLastPref = "ironclad.review.last";
        const int ReviewStars = 12, ReviewPunches = 3;
        const double ReviewGapDays = 120;
        const float ReviewDelay = 2.5f;
        public const string StarsUrl = "https://apps.apple.com/app/id6834888824?action=write-review";
        const string PlayPackage = "com.rushingtech.ironclad";
        const string PlayAppUrl = "market://details?id=" + PlayPackage, PlayWebUrl = "https://play.google.com/store/apps/details?id=" + PlayPackage;

        float _reviewCountdown = -1;
        float _reviewAwait = -1;    // Android: seconds left to hear whether Play put its review card up

        static double DayNumber { get { return (System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalDays; } }

        static bool ReviewDue
        {
            get
            {
                // Earlier versions asked once with a plate of their own: that was the first ask, counted from now.
                if (PlayerPrefs.GetInt(ReviewAskedPref, 0) != 0 && !PlayerPrefs.HasKey(ReviewPunchesPref))
                {
                    PlayerPrefs.DeleteKey(ReviewAskedPref);
                    PunchReview();
                }
                if (PlayerPrefs.GetInt(ReviewPunchesPref, 0) >= ReviewPunches) return false;
                double last;
                string raw = PlayerPrefs.GetString(ReviewLastPref, "");
                return raw.Length == 0 || !double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out last)
                    || DayNumber - last >= ReviewGapDays;
            }
        }

        static void PunchReview()
        {
            PlayerPrefs.SetInt(ReviewPunchesPref, PlayerPrefs.GetInt(ReviewPunchesPref, 0) + 1);
            PlayerPrefs.SetString(ReviewLastPref, DayNumber.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        /// <summary>A long run has just ended well: queue the request for when nothing else is open.</summary>
        void RateSoon()
        {
            if (ReviewDue && S.Stars >= ReviewStars) _reviewCountdown = ReviewDelay;
        }

        void UpdateRate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_reviewAwait >= 0)
            {
                int outcome = CommentBookOutcome();
                if (outcome == 1) { _reviewAwait = -1; PunchReview(); PlayStats.Jot("Rate.prompted"); }
                else if (outcome < 0 || (_reviewAwait -= Time.unscaledDeltaTime) < 0) _reviewAwait = -1;
            }
#endif
            if (_reviewCountdown < 0 || CardUp || SheetOpen || ScreenOpen) return;
            _reviewCountdown -= Time.unscaledDeltaTime;
            if (_reviewCountdown > 0) return;
            _reviewCountdown = -1;
            if (!ReviewDue) return;
            AskTheStore();
        }

        /// <summary>The store's own review prompt.</summary>
        void AskTheStore()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (UnityEngine.iOS.Device.RequestStoreReview()) { PunchReview(); PlayStats.Jot("Rate.prompted"); }
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var book = new AndroidJavaClass("com.rushingtech.ironclad.CommentBook"))
                    book.CallStatic("open", activity);
                _reviewAwait = 30f;
            }
            catch (System.Exception e) { Debug.LogWarning("review: " + e.Message); }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static int CommentBookOutcome()
        {
            try { using (var book = new AndroidJavaClass("com.rushingtech.ironclad.CommentBook")) return book.CallStatic<int>("outcome"); }
            catch (System.Exception) { return -1; }
        }
#endif

        /// <summary>The Settings row.</summary>
        static void AskForStars()
        {
            OpenReviewPage();
        }

        static void OpenReviewPage()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (OpenPlayStoreApp()) return;
            Application.OpenURL(PlayWebUrl);
#else
            Application.OpenURL(StarsUrl);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>The game's page in the Play Store app; false when no app takes market:// links (no Play Store).</summary>
        static bool OpenPlayStoreApp()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var uris = new AndroidJavaClass("android.net.Uri"))
                using (var page = uris.CallStatic<AndroidJavaObject>("parse", PlayAppUrl))
                using (var view = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW", page))
                    activity.Call("startActivity", view);
                return true;
            }
            catch (System.Exception) { return false; }   // ActivityNotFoundException comes back as an AndroidJavaException
        }
#endif
    }
}
