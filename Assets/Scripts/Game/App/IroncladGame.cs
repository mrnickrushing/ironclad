using System;
using System.Collections;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ironclad.Game
{
    /// <summary>
    /// Ironclad's entry point. It needs no scene content: on load it clears whatever camera and light the scene has,
    /// reads the save (and iCloud's copy), lights the frontier and brings up the train and the HUD behind the loading
    /// screen. Then it drives the simulation, the sound and the saving every frame.
    /// </summary>
    public sealed class IroncladGame : MonoBehaviour
    {
        public static IroncladGame Instance { get; private set; }
        public static Railroad Rules { get; private set; }
        /// <summary>Game seconds per real second (PlayBot runs it faster in the Editor).</summary>
        public static float Throttle = 1f;

        /// <summary>Seconds the game was away, until the welcome-back card has been shown (then 0).</summary>
        public double IdleSeconds { get; private set; }

        /// <summary>Another device's newer save, waiting on the player's choice (null when there is none).</summary>
        public Waybill CloudOffer { get; private set; }
        public SyncStamp PendingStamp { get; private set; }

        const float AutosaveEvery = 10f, AwakeAfterTouch = 300f;
        float _autosave = AutosaveEvery, _touchedAt;
        bool _live;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Kindle()
        {
            if (Instance == null) new GameObject("Ironclad").AddComponent<IroncladGame>();
        }

        static void OnLink(string url) { AppleKey.Arrived(url); }

        void Awake()
        {
            Instance = this;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            ClearScene();

            AppleKey.Wake();
            // Android's Sign in with Apple comes back through ironclad://pass (also when Android had closed the game).
            Application.deepLinkActivated -= OnLink; Application.deepLinkActivated += OnLink;
            FrontierBoards.Wake();
            PlayCloud.Begin();   // Android: Google Play Games sign-in and the saved game (read over the network, a moment later)
            LineNotices.Sweep();
            OpenSave();
            TicketOffice.Wake();

            var sun = LightTheFrontier();
            gameObject.AddComponent<PlayStats>();
            if (_tookCloud) PlayStats.Jot("Cloud.adopted");      // a new device carried on from the cloud copy at launch
            LineNotices.Tapped();
            // After PlayStats, which collects: Apple's answer arriving with the launch, or one still owed from before.
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnLink(Application.absoluteURL);
            AppleKey.Resume();      // a second pick-up of the same answer is dropped (the round has moved on)
            gameObject.AddComponent<SteamGovernor>();
            Calliope.Init(transform);
            var rig = TrackCamera.Create();
            Daylight.Create(rig.Cam, sun);
            StartCoroutine(RaiseSteam());
        }

        /// <summary>Everything is built from code: whatever the scene opened with (its camera, its light) goes.</summary>
        void ClearScene()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject) Destroy(root);
        }

        /// <summary>The save on this device, or iCloud's: taken at once on a device with none, offered when another
        /// device wrote it later; a new game when there's neither.</summary>
        bool _tookCloud;

        void OpenSave()
        {
            Waybill local = Logbook.Load(), state = local;
            var remote = CloudLocker.Pull();
            if (remote != null)
            {
                var stamp = CloudLocker.RemoteStamp();
                switch (SaveSync.Choose(local != null, stamp, CloudLocker.DeviceId, CloudLocker.LastSynced))
                {
                    case SyncMove.TakeOver: remote.Tidy(); state = remote; CloudLocker.LastSynced = remote.writtenAt; _tookCloud = true; break;
                    case SyncMove.AskFirst: CloudOffer = remote; PendingStamp = stamp; break;
                }
            }
            CloudLocker.ConflictFound += OnConflict;
            // Android reads its cloud copy (Google Play Games) after launch: a new game begun before it has been seen
            // must not replace it (CloudLocker.Fresh; the player is asked when it turns up).
            if (state == null) { state = Waybill.New(); if (PlayCloud.Supported) CloudLocker.Fresh = true; }
            else if (state.writtenAt > 0) IdleSeconds = Math.Max(0, Logbook.Now - state.writtenAt);
            Rules = NewSim(state);
        }

        static Railroad NewSim(Waybill state)
        {
            return new Railroad(state) { UtcOffset = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalSeconds };
        }

        void OnConflict(SyncStamp stamp)
        {
            if (CloudOffer != null) return;
            var remote = CloudLocker.Pull();
            if (remote == null) return;
            CloudOffer = remote; PendingStamp = stamp;
            if (Cab.Instance != null) Cab.Instance.AskCloudPick();
        }

        /// <summary>A warm late-afternoon sun, the prairie sky, three-tone ambient and dust haze on the horizon.</summary>
        static Light LightTheFrontier()
        {
            var sun = new GameObject("Sunlight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38, -128, 0);
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.5f;

            var cube = Resources.Load<Cubemap>("Sky/sky");
            if (cube != null)
            {
                var skybox = new Material(Shader.Find("Skybox/Cubemap"));
                skybox.SetTexture("_Tex", cube);
                skybox.SetFloat("_Exposure", 1.05f);
                skybox.SetFloat("_Rotation", 200);
                RenderSettings.skybox = skybox;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = cube;
                RenderSettings.reflectionIntensity = 0.15f;
            }
            Daylight.Prime();
            return sun;
        }

        /// <summary>Behind the loading screen, one heavy step per frame: the train and country, then the HUD.</summary>
        IEnumerator RaiseSteam()
        {
            var gauge = SteamUpScreen.Show();
            for (int i = 0; i < 2; i++) yield return null;
            gauge.Progress = 0.25f;
            if (Consist.Instance == null) Consist.Create(transform);
            gauge.Progress = 0.7f;
            yield return null;
            if (Cab.Instance == null) Cab.Create();
            gauge.Progress = 0.9f;
            yield return null;
            _live = true;
            gauge.Done = true;
        }

        void Update()
        {
            AppleKey.Pump();
            if (!_live) return;
            float real = Time.unscaledDeltaTime;
            // A card over the fight (the pause menu, which save to keep) holds it: no raider moves while the player reads.
            bool held = Rules.Running && Cab.Instance != null && Cab.Instance.Holding;
            SlowMo.Tick(held ? 0 : real, Rules.Running);
            if (!held) Rules.Tick(Time.deltaTime * Throttle);
            FrontierBoards.PostAll(Rules);
            if (Rules.State.runs > 0) RewardedAds.Wake();   // the ad SDK waits until the first run is over
            RewardedAds.Tend();
            Soundtrack(real);
            _autosave -= real;
            if (_autosave <= 0) { _autosave = AutosaveEvery; Save(); }
            StayAwake();
        }

        void Soundtrack(float real)
        {
            bool rolling = Rules.Running;
            var run = Rules.Run;
            Calliope.KeepTune(rolling ? 0 : 1, real, 1f, rolling ? Daylight.Danger : 0);
            Calliope.KeepAir(rolling ? 1 : 0, real, (float)Rules.Speed);
            Calliope.TickBoiler(rolling && run != null, run != null ? (float)run.pressure : 0, (float)Rules.SteamUp, Rules.FullSteam, real);
        }

        /// <summary>The screen stays lit while playing and five minutes past the last touch; then auto-lock is the
        /// device's again (the depot keeps earning while it sleeps).</summary>
        void StayAwake()
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.isPressed) _touchedAt = Time.unscaledTime;
            int wanted = Time.unscaledTime - _touchedAt < AwakeAfterTouch ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (Screen.sleepTimeout != wanted) Screen.sleepTimeout = wanted;
        }

        public void IdleShown() { IdleSeconds = 0; }

        /// <summary>Writes the save here, and to iCloud unless a choice between saves is still open.</summary>
        public void Save(bool now = false)
        {
            Logbook.Save(Rules.State);
            if (CloudOffer == null) CloudLocker.Push(Rules.State, Rules.Stars, now);
        }

        /// <summary>The player's answer to "continue from your other device?".</summary>
        public void SettleCloud(bool takeTheirs)
        {
            var remote = CloudOffer;
            var stamp = PendingStamp;
            CloudOffer = null;
            PendingStamp = null;
            if (remote == null) return;
            CloudLocker.LastSynced = stamp != null ? stamp.WrittenAt : remote.writtenAt;
            if (!takeTheirs) { Save(true); return; }
            remote.Tidy();
            Rerail(remote);
            Logbook.Save(Rules.State);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SlowMo.Clear();
                Save(true);
                LineNotices.Queue();
                return;
            }
            LineNotices.Sweep();
            LineNotices.Tapped();
            PlayCloud.Resume();
            if (Rules == null || Rules.State.writtenAt <= 0) return;
            IdleSeconds = Math.Max(0, Logbook.Now - Rules.State.writtenAt);
            if (Cab.Instance != null) Cab.Instance.ShowIdlePay();
        }

        void OnApplicationQuit() { Save(true); }

        /// <summary>A brand-new game (Settings, the Editor): the save goes, here and in iCloud.</summary>
        public void StartOver()
        {
            Logbook.Delete();
            CloudLocker.Empty();
            Rerail(Waybill.New());
        }

        void Rerail(Waybill state)
        {
            Rules = NewSim(state);
            IdleSeconds = 0;
            if (Consist.Instance != null) Destroy(Consist.Instance.gameObject);
            if (Cab.Instance != null) Destroy(Cab.Instance.gameObject);
            Consist.Create(transform);
            Cab.Create();
        }
    }
}
