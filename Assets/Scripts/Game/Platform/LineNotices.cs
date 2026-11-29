using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Collections;
using Unity.Notifications.iOS;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// Notices from the line, left with iOS when the game is put away and taken back when it returns
    /// (<see cref="Ironclad.Core.Sim.ReminderPlan"/>). Permission is asked once, after the second run, never at launch;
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

        /// <summary>Shows iOS's permission prompt the first time only.</summary>
        public static void AskLeave()
        {
            if (PlayerPrefs.GetInt(AskedPref, 0) != 0) return;
            PlayerPrefs.SetInt(AskedPref, 1);
            PlayerPrefs.Save();
#if UNITY_IOS && !UNITY_EDITOR
            IroncladGame.Instance.StartCoroutine(Request());
#endif
        }

        /// <summary>Takes back every notice, sent or waiting, and the badge (launch, coming back).</summary>
        public static void Sweep()
        {
#if UNITY_IOS && !UNITY_EDITOR
            iOSNotificationCenter.RemoveAllScheduledNotifications();
            iOSNotificationCenter.RemoveAllDeliveredNotifications();
            iOSNotificationCenter.ApplicationBadge = 0;
#endif
        }

        /// <summary>Leaves the plan with iOS as the game goes to the background.</summary>
        public static void Queue()
        {
            Sweep();
            var sim = IroncladGame.Rules;
            if (sim == null || !On) return;
#if UNITY_IOS && !UNITY_EDITOR
            if (iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus != AuthorizationStatus.Authorized) return;
            var plan = sim.NudgePlan();
            for (int n = 0; n < plan.Count; n++)
            {
                var due = TimeSpan.FromSeconds(Math.Max(1, plan[n].In));
                iOSNotificationCenter.ScheduleNotification(new iOSNotification
                {
                    Identifier = IdPrefix + n,
                    Title = plan[n].Title,
                    Body = plan[n].Body,
                    ShowInForeground = false,
                    ForegroundPresentationOption = PresentationOption.Alert | PresentationOption.Sound,
                    Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = due, Repeats = false },
                });
            }
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        static IEnumerator Request()
        {
            using (var ask = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound | AuthorizationOption.Badge, false))
                while (!ask.IsFinished) yield return null;
        }
#endif
    }
}
