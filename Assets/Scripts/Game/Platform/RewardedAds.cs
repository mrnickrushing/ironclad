using System;
using UnityEngine;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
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
            // Google's consent answer is delivered on the plugin's own main-thread queue; that queue is normally made
            // when the ad SDK starts, which here must wait for the answer. Make it first.
            GoogleMobileAds.Common.MobileAdsEventExecutor.Initialize();
            CheckSignal();
#endif
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        static bool _clear;              // consent allows ad requests and the SDK is awake
        static float _recheckAt = -1;    // when to ask the consent service again after it gave no usable answer
        static int _ruling;              // bumped when the player changes their privacy choices

        /// <summary>Asks Google's consent service where this player stands. Its form is shown where one is due; the ad
        /// SDK wakes only when requests are allowed.</summary>
        static void CheckSignal()
        {
            _recheckAt = -1;
            ConsentInformation.Update(new ConsentRequestParameters(), unreachable =>
            {
                if (unreachable != null) { Proceed(); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => Proceed());
            });
        }

        static void Proceed()
        {
            if (_clear) return;
            if (!ConsentInformation.CanRequestAds()) { _recheckAt = Time.unscaledTime + 300; return; }
            _clear = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G });
            MobileAds.Initialize(_ => LoadNext());
        }
#endif

        /// <summary>Where the law requires it, Settings keeps a way back to the ad privacy choices.</summary>
        public static bool ChoicesRowDue
        {
            get
            {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                return _running && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
                return false;
#endif
            }
        }

        /// <summary>Shows Google's privacy choices again; an ad fetched under the earlier choice is scrapped.</summary>
        public static void RevisitChoices(Action<bool> opened)
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            ConsentForm.ShowPrivacyOptionsForm(trouble =>
            {
                _ruling++;
                if (_waiting != null) { _waiting.Destroy(); _waiting = null; }
                if (_clear) { if (ConsentInformation.CanRequestAds()) LoadNext(); } else Proceed();
                opened(trouble == null);
            });
#else
            opened(false);
#endif
        }

        /// <summary>Every frame: a failed fetch is tried again after a minute.</summary>
        public static void Tend()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (_running && !_clear && _recheckAt >= 0 && Time.unscaledTime >= _recheckAt) CheckSignal();
            if (_clear && _waiting == null && !_fetching && _retryAt >= 0 && Time.unscaledTime >= _retryAt) LoadNext();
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
            if (_fetching || !_clear || !ConsentInformation.CanRequestAds()) return;
            _fetching = true;
            _retryAt = -1;
            var ask = new AdRequest();
            ask.Extras.Add("npa", "1");
            int ruling = _ruling;
            RewardedAd.Load(Unit, ask, (ad, error) =>
            {
                _fetching = false;
                if (ad == null || error != null) { _retryAt = Time.unscaledTime + RetryAfter; return; }
                if (ruling != _ruling) { ad.Destroy(); _retryAt = Time.unscaledTime + 2; return; }      // the choices changed while it was on its way
                _waiting = ad;
            });
        }
#endif
    }
}
