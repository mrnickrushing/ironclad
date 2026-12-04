using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// The one time Ironclad asks for a review: after a run past mile 20 once the player has 12 stars, a moment after
    /// the end screen closes. A riveted plate asks; TAKE ME THERE opens Apple's rating sheet (on Android, the game's page in
    /// the Play Store app, or on the Play website without it). Whatever the answer, it never asks again on this device.
    /// Settings keeps a row that goes straight to the store's review page.
    /// </summary>
    public sealed partial class Cab
    {
        const string ReviewAskedPref = "ironclad.review.asked";
        const int ReviewStars = 12;
        const float ReviewDelay = 2.5f;
        public const string StarsUrl = "https://apps.apple.com/app/id6834888824?action=write-review";
        const string PlayPackage = "com.rushingtech.ironclad";
        const string PlayAppUrl = "market://details?id=" + PlayPackage, PlayWebUrl = "https://play.google.com/store/apps/details?id=" + PlayPackage;

        float _reviewCountdown = -1;
        RectTransform _reviewPlate;

        static bool ReviewAsked
        {
            get { return PlayerPrefs.GetInt(ReviewAskedPref, 0) != 0; }
            set { PlayerPrefs.SetInt(ReviewAskedPref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>A long run has just ended well: queue the question for when nothing else is open.</summary>
        void RateSoon()
        {
            if (!ReviewAsked && S.Stars >= ReviewStars) _reviewCountdown = ReviewDelay;
        }

        void UpdateRate()
        {
            if (_reviewCountdown < 0 || CardUp || SheetOpen || ScreenOpen) return;
            _reviewCountdown -= Time.unscaledDeltaTime;
            if (_reviewCountdown > 0) return;
            _reviewCountdown = -1;
            if (ReviewAsked) return;
            ReviewAsked = true;
            BuildReviewPlate();
        }

        void BuildReviewPlate()
        {
            var shade = Plates.Swatch("Review", _root, new Color(0.08f, 0.06f, 0.04f, 0.62f));
            shade.raycastTarget = true;
            _reviewPlate = shade.rectTransform;
            _reviewPlate.Spread();

            var plate = Plates.Painted("Plate", _reviewPlate, "panel", Color.white, 60).rectTransform;
            plate.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(940, 500));
            var board = Plates.Nameboard("Board", plate, Plates.Red).rectTransform;
            board.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(620, 96));
            Plates.Lettering("T", board, "A WORD FROM THE LINE", 40, Color.white).rectTransform.Spread(10);

            Plates.Lettering("B", plate, "Holding the line with us? A short review on " + TicketOffice.StoreName + " tells other engineers this train is worth the ride.", 34, Plates.Ink, TextAnchor.MiddleCenter, false)
                .rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(820, 170));

            var go = Plates.Button("Go", plate, "TAKE ME THERE", Plates.Green, () => { CloseReviewPlate(); AskApple(); }, 40);
            ((RectTransform)go.transform).Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 48), new Vector2(390, 110));
            var later = Plates.Button("Later", plate, "NOT NOW", Plates.Off, CloseReviewPlate, 40);
            ((RectTransform)later.transform).Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 48), new Vector2(330, 110));
            Calliope.Play("open");
        }

        void CloseReviewPlate()
        {
            if (_reviewPlate != null) Destroy(_reviewPlate.gameObject);
            _reviewPlate = null;
        }

        /// <summary>Apple's rating sheet where iOS allows it, otherwise the store's review page.</summary>
        static void AskApple()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (UnityEngine.iOS.Device.RequestStoreReview()) return;
#endif
            OpenReviewPage();
        }

        /// <summary>The Settings row.</summary>
        static void AskForStars()
        {
            ReviewAsked = true;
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
