using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Collections;
using Unity.Notifications.iOS;
#elif UNITY_ANDROID && !UNITY_EDITOR
using System.Collections;
using Unity.Notifications.Android;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Notices from the line, left with the phone (iOS, or Android's scheduler on one "line" channel) when the game is
    /// put away and taken back when it returns (<see cref="Ironclad.Core.Sim.ReminderPlan"/>). Permission is asked once,
    /// after the second run, never at launch (Android 13+ asks through POST_NOTIFICATIONS; older Android needs no ask);
    /// Settings switches them off.
    /// </summary>
    public static class LineNotices
    {
        const string AskedPref = "ironclad.notices.asked", MutedPref = "ironclad.notices.muted";
        const string IdPrefix = "ironclad.notice.";

        public static bool On
        {
            get { return PlayerPrefs.GetInt(MutedPref, 0) == 0; }
            set
            {
                PlayerPrefs.SetInt(MutedPref, value ? 0 : 1);
                PlayerPrefs.Save();
                if (value) AskLeave(); else Sweep();
            }
        }

        /// <summary>Shows the system's permission prompt the first time only.</summary>
        public static void AskLeave()
        {
            if (PlayerPrefs.GetInt(AskedPref, 0) != 0) return;
            PlayerPrefs.SetInt(AskedPref, 1);
            PlayerPrefs.Save();
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            IroncladGame.Instance.StartCoroutine(Request());
#endif
        }

        static string _rangBefore;

        /// <summary>Launch and coming back: notes a sitting the player began by tapping a notice. Each set of notices
        /// carries the time it was left with the phone, and one set is counted once (the phone repeats the last tap).</summary>
        public static void Tapped()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (IroncladGame.Instance == null) return;
            IroncladGame.Instance.StartCoroutine(WhoRang(tag =>
            {
                if (string.IsNullOrEmpty(tag) || tag == _rangBefore) return;
                _rangBefore = tag;
                PlayStats.Jot("Notices.opened");
            }));
#endif
        }

        /// <summary>Takes back every notice, sent or waiting, and the badge (launch, coming back).</summary>
        public static void Sweep()
        {
#if UNITY_IOS && !UNITY_EDITOR
            iOSNotificationCenter.RemoveAllScheduledNotifications();
            iOSNotificationCenter.RemoveAllDeliveredNotifications();
            iOSNotificationCenter.ApplicationBadge = 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.CancelAllNotifications();   // waiting and already shown
#endif
        }

        /// <summary>Leaves the plan with the phone as the game goes to the background.</summary>
        public static void Queue()
        {
            Sweep();
            var sim = IroncladGame.Rules;
            if (sim == null || !On) return;
#if UNITY_IOS && !UNITY_EDITOR
            if (iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus != AuthorizationStatus.Authorized) return;
            var plan = sim.NudgePlan();
            string left = "ic" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            for (int n = 0; n < plan.Count; n++)
            {
                var due = TimeSpan.FromSeconds(Math.Max(1, plan[n].In));
                iOSNotificationCenter.ScheduleNotification(new iOSNotification
                {
                    Data = left,
                    Identifier = IdPrefix + n,
                    Title = plan[n].Title,
                    Body = plan[n].Body,
                    ShowInForeground = false,
                    ForegroundPresentationOption = PresentationOption.Alert | PresentationOption.Sound,
                    Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = due, Repeats = false },
                });
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed) return;
            OpenLine();
            var plan = sim.NudgePlan();
            string left = "ic" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            for (int n = 0; n < plan.Count; n++)
            {
                AndroidNotificationCenter.SendNotification(new AndroidNotification
                {
                    IntentData = left,
                    Title = plan[n].Title,
                    Text = plan[n].Body,
                    SmallIcon = NoticeGlyph,
                    FireTime = DateTime.Now.AddSeconds(Math.Max(1, plan[n].In)),
                }, LineChannel);
            }
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        static IEnumerator Request()
        {
            using (var ask = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound | AuthorizationOption.Badge, false))
            {
                while (!ask.IsFinished) yield return null;
                PlayStats.Jot("Notices.permission", ("Notices.granted", ask.Granted ? "true" : "false"));
            }
        }

        static IEnumerator WhoRang(Action<string> heard)
        {
            var op = iOSNotificationCenter.QueryLastRespondedNotification();
            yield return op;
            heard(op.State == QueryLastRespondedNotificationState.HaveRespondedNotification && op.Notification != null ? op.Notification.Data : null);
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>The status-bar glyph: Assets/Icon/notice_small.png, registered under this id in Project Settings ›
        /// Mobile Notifications (Shipyard.ReadyForPlay does it).</summary>
        const string NoticeGlyph = "icon_0";
        const string LineChannel = "line";
        static bool _lineOpen;

        /// <summary>Android 8+ files every notice under a channel the player can mute on its own in the system settings.</summary>
        static void OpenLine()
        {
            if (_lineOpen) return;
            _lineOpen = true;
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(LineChannel, "News from the line",
                "The depot is full, the train is waiting, today's gift is ready.", Importance.Default));
        }

        static IEnumerator Request()
        {
            OpenLine();
            var ask = new PermissionRequest();   // the prompt on Android 13+; earlier versions answer Allowed at once
            while (ask.Status == PermissionStatus.RequestPending) yield return null;
            PlayStats.Jot("Notices.permission", ("Notices.granted", ask.Status == PermissionStatus.Allowed ? "true" : "false"));
        }

        static IEnumerator WhoRang(Action<string> heard)
        {
            string tag = null;
            try { var opened = AndroidNotificationCenter.GetLastNotificationIntent(); if (opened != null) tag = opened.Notification.IntentData; }
            catch (Exception) { }
            heard(tag);
            yield break;
        }
#endif
    }
}
