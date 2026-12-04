using System;
using UnityEngine;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
using GoogleMobileAds.Api;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Rewarded AdMob ads, and only those: one plays when the player taps a WATCH button (revive, double the run,
    /// double the depot), and the reward is paid through <c>Sim.Ads</c>. Requests ask for non-personalised, family-rated
    /// ads, so nothing tracks the player and iOS never shows the tracking prompt. Test installs (debug builds, TestFlight)
    /// use Google's test unit. Google Play builds have their own AdMob units. In the Editor every ad counts as watched at once.
    /// </summary>
    public static class RewardedAds
    {
#if UNITY_ANDROID
        const string IroncladUnit = "ca-app-pub-2509790196257770/7189887897";
        const string GoogleTestUnit = "ca-app-pub-3940256099942544/5224354917";
#else
        const string IroncladUnit = "ca-app-pub-2509790196257770/2358884575";
        const string GoogleTestUnit = "ca-app-pub-3940256099942544/1712485313";
#endif
        const float RetryAfter = 60f;

        static bool _running;

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        static RewardedAd _waiting;
        static bool _fetching;
        static float _retryAt = -1;
        static string Unit { get { return PlayStats.TestInstall ? GoogleTestUnit : IroncladUnit; } }
#endif

        /// <summary>True when an ad is loaded and can play now.</summary>
        public static bool Stocked
        {
            get
            {
#if UNITY_EDITOR
                return true;
#elif UNITY_IOS || UNITY_ANDROID
                return _waiting != null && _waiting.CanShowAd();
#else
                return false;
#endif
            }
        }

        /// <summary>Wakes the SDK and fetches the first ad. Not at launch: only once a run has been played.</summary>
        public static void Wake()
        {
            if (_running) return;
            _running = true;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G });
            MobileAds.Initialize(_ => LoadNext());
#endif
        }

        /// <summary>Every frame: a failed fetch is tried again after a minute.</summary>
        public static void Tend()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (_running && _waiting == null && !_fetching && _retryAt >= 0 && Time.unscaledTime >= _retryAt) LoadNext();
#endif
        }

        /// <summary>Plays the waiting ad; <paramref name="done"/> gets true only when the reward was earned.</summary>
        public static void Screen(Action<bool> done)
        {
#if UNITY_EDITOR
            done(true);
#elif UNITY_IOS || UNITY_ANDROID
            if (!Stocked) { done(false); return; }
            var playing = _waiting;
            _waiting = null;
            bool rewarded = false, closed = false;
            void Close()
            {
                if (closed) return;
                closed = true;
                playing.Destroy();
                AudioListener.volume = Calliope.Muted ? 0 : 1;
                LoadNext();
                done(rewarded);
            }
            playing.OnAdFullScreenContentClosed += Close;
            playing.OnAdFullScreenContentFailed += _ => Close();
            AudioListener.volume = 0;
            playing.Show(_ => rewarded = true);
#else
            done(false);
#endif
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        static void LoadNext()
        {
            if (_fetching) return;
            _fetching = true;
            _retryAt = -1;
            var ask = new AdRequest();
            ask.Extras.Add("npa", "1");
            RewardedAd.Load(Unit, ask, (ad, error) =>
            {
                _fetching = false;
                if (ad == null || error != null) { _retryAt = Time.unscaledTime + RetryAfter; return; }
                _waiting = ad;
            });
        }
#endif
    }
}
