using System;
using System.IO;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The engineer's logbook: the save, as JSON in the app's private folder. A new page is written beside the old one
    /// and then swapped in, the previous page kept as a spare (.bak); if the logbook is ever missing or torn, the spare
    /// is read instead.
    /// </summary>
    public static class Logbook
    {
        const string FileName = "ironclad_save.json";

        static string Page { get { return Path.Combine(Application.persistentDataPath, FileName); } }
        static string Spare { get { return Page + ".bak"; } }
        static string Draft { get { return Page + ".tmp"; } }

        /// <summary>Seconds since 1970, UTC, to the millisecond.</summary>
        public static double Now { get { return (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds / 1000.0; } }

        /// <summary>The save, or null when there is none (a first launch).</summary>
        public static Waybill Load()
        {
            var state = Open(Page);
            if (state != null || !File.Exists(Spare)) return state;
            state = Open(Spare);
            if (state != null) Debug.LogWarning("[Ironclad] the save was read from its spare copy");
            return state;
        }

        static Waybill Open(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var state = Read(File.ReadAllText(file));
                // Every save this game writes is stamped. One without a stamp is an emptied or damaged file that still
                // parses: turning it down lets the spare copy be read instead of being overwritten by a blank campaign.
                if (state != null && state.writtenAt <= 0) { Debug.LogWarning("[Ironclad] " + Path.GetFileName(file) + " holds no save"); return null; }
                state?.Tidy();
                return state;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ironclad] couldn't read " + Path.GetFileName(file) + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Saves written before the save's fields were renamed (builds 8 and earlier), and their new names.</summary>
        static readonly string[,] OldKeys =
        {
            { "owned", "holdings" }, { "transactions", "serialsSeen" }, { "pending", "openTickets" },
            { "product", "item" }, { "since", "opened" }, { "achieved", "honours" }, { "seenFeatures", "noticed" },
            { "taskDay", "orderDay" }, { "taskClaimed", "ordersPaid" }, { "taskBase", "orderBase" },
            { "taskIds", "orderIds" }, { "giftDay", "parcelDay" }, { "giftStreak", "parcelRun" },
            { "adDay", "prizeDay" }, { "adCount", "prizesToday" }, { "adsWatched", "advertsSeen" },
            { "tutorialStep", "lessonStep" }, { "playerName", "driverName" }, { "savedAt", "writtenAt" },
            { "firstDay", "startDay" }, { "starterOffered", "starterShown" }, { "goalIndex", "aimIndex" },
            { "cohort", "testGroup" }, { "doubleDay", "doubledOn" },
        };

        /// <summary>A save from its JSON, older field names included.</summary>
        public static Waybill Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            for (int i = 0; i < OldKeys.GetLength(0); i++)
            {
                string was = "\"" + OldKeys[i, 0] + "\":", now = "\"" + OldKeys[i, 1] + "\":";
                if (json.Contains(was) && !json.Contains(now)) json = json.Replace(was, now);
            }
            return JsonUtility.FromJson<Waybill>(json);
        }

        public static void Save(Waybill state)
        {
            try
            {
                state.writtenAt = Now;
                File.WriteAllText(Draft, JsonUtility.ToJson(state));
                if (File.Exists(Page)) SwapIn();
                else File.Move(Draft, Page);
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] couldn't save: " + e.Message); }
        }

        /// <summary>The draft becomes the page and the old page the spare, atomically where the file system allows;
        /// otherwise by copies in an order that always leaves a whole save on disk.</summary>
        static void SwapIn()
        {
            try { File.Replace(Draft, Page, Spare); return; }
            catch (Exception) { }
            File.Copy(Page, Spare, true);
            File.Copy(Draft, Page, true);
            File.Delete(Draft);
        }

        /// <summary>Delete my data: the page, the spare and any draft.</summary>
        public static void Delete()
        {
            foreach (string file in new[] { Page, Spare, Draft })
            {
                try { File.Delete(file); }
                catch (Exception e) { Debug.LogWarning("[Ironclad] couldn't remove " + Path.GetFileName(file) + ": " + e.Message); }
            }
        }
    }
}
