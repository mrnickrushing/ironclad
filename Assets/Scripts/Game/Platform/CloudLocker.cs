using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Ironclad.Core;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironclad.Game
{
    /// <summary>
    /// The train's save kept in the player's own iCloud key-value store (nothing of ours in between). Sent up at most
    /// once a minute and whenever the game is put away; looked at on launch. A new iPad picks up the campaign at once,
    /// and a newer save from another device is offered, never forced (<see cref="SaveSync"/>). Does nothing without iCloud.
    /// </summary>
    public static class CloudLocker
    {
        const string BodyKey = "ironclad.save", StampKey = "ironclad.meta";
        const string SyncedPref = "ironclad.cloud.synced", SentPref = "ironclad.cloud.sent";
        const string Deflated = "d1:";
        const float MinInterval = 60f;
        static float _quietUntil;

        public static bool Reachable { get { return Native.Ready(); } }

        /// <summary>Who wrote a save, as the stamp names this device.</summary>
        public static string DeviceId { get { return SystemInfo.deviceUniqueIdentifier; } }

        /// <summary>WrittenAt of the newest iCloud save this device has written, taken or chosen to keep over.</summary>
        public static double LastSynced { get { return ReadTime(SyncedPref); } set { WriteTime(SyncedPref, value); } }

        /// <summary>When this device last sent its save up (0 = never), for Settings.</summary>
        public static double LastSent { get { return ReadTime(SentPref); } }

        /// <summary>Fires when another device's newer save shows up while playing; the HUD asks which to keep.</summary>
        public static event Action<SyncStamp> ConflictFound;

        public static SyncStamp RemoteStamp() { return Reachable ? SyncStamp.Decode(Native.Get(StampKey)) : null; }

        /// <summary>The iCloud save, or null when there is none, it can't be read, or there's no iCloud.</summary>
        public static Waybill Pull()
        {
            if (!Reachable) return null;
            try
            {
                Native.Refresh();
                string body = Native.Get(BodyKey);
                if (string.IsNullOrEmpty(body)) return null;
                var state = Logbook.Read(Inflate(body));
                return state != null && state.cars != null && state.cars.Count > 0 ? state : null;
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] iCloud copy unreadable: " + e.Message); return null; }
        }

        /// <summary>Sends the save up (no more than once a minute unless <paramref name="force"/>), unless another
        /// device has written since this one last synced; then <see cref="ConflictFound"/> fires instead.</summary>
        public static void Push(Waybill state, int progress, bool force = false)
        {
            if (!force && Time.unscaledTime < _quietUntil) return;
            _quietUntil = Time.unscaledTime + MinInterval;
            if (state == null || !Reachable) return;
            try
            {
                var remote = RemoteStamp();
                if (SaveSync.Choose(true, remote, DeviceId, LastSynced) == SyncMove.AskFirst)
                {
                    ConflictFound?.Invoke(remote);
                    return;
                }
                Native.Put(BodyKey, Compress(JsonUtility.ToJson(state)));
                Native.Put(StampKey, new SyncStamp { WrittenAt = state.writtenAt, Progress = progress, Writer = DeviceId }.Encode());
                LastSynced = state.writtenAt;
                WriteTime(SentPref, state.writtenAt);
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] iCloud upload failed: " + e.Message); }
        }

        /// <summary>Takes the save out of iCloud (Delete my data).</summary>
        public static void Empty()
        {
            if (Reachable) { Native.Drop(BodyKey); Native.Drop(StampKey); }
            PlayerPrefs.DeleteKey(SyncedPref);
            PlayerPrefs.DeleteKey(SentPref);
            PlayerPrefs.Save();
        }

        static double ReadTime(string pref)
        {
            return double.TryParse(PlayerPrefs.GetString(pref, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 0;
        }

        static void WriteTime(string pref, double t)
        {
            PlayerPrefs.SetString(pref, t.ToString("R", CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        static string Compress(string json)
        {
            byte[] raw = Encoding.UTF8.GetBytes(json);
            var buffer = new MemoryStream();
            using (var deflate = new DeflateStream(buffer, System.IO.Compression.CompressionLevel.Optimal, true))
                deflate.Write(raw, 0, raw.Length);
            return Deflated + Convert.ToBase64String(buffer.ToArray());
        }

        static string Inflate(string body)
        {
            bool deflated = body.StartsWith(Deflated, StringComparison.Ordinal);
            byte[] packed = Convert.FromBase64String(deflated ? body.Substring(Deflated.Length) : body);
            using (var source = new MemoryStream(packed))
            using (Stream unpacked = deflated ? (Stream)new DeflateStream(source, CompressionMode.Decompress) : new GZipStream(source, CompressionMode.Decompress))   // gzip: the first test builds
            using (var text = new StreamReader(unpacked, Encoding.UTF8))
                return text.ReadToEnd();
        }

        /// <summary>The iOS side (IroncladCloud.mm); a closed locker everywhere else.</summary>
        static class Native
        {
#if UNITY_IOS && !UNITY_EDITOR
            [DllImport("__Internal")] static extern int ironclad_locker_open();
            [DllImport("__Internal")] static extern void ironclad_locker_put(string key, string value);
            [DllImport("__Internal")] static extern string ironclad_locker_get(string key);
            [DllImport("__Internal")] static extern void ironclad_locker_drop(string key);
            [DllImport("__Internal")] static extern void ironclad_locker_refresh();
            public static bool Ready() { try { return ironclad_locker_open() != 0; } catch (Exception) { return false; } }
            public static void Put(string k, string v) { ironclad_locker_put(k, v); }
            public static string Get(string k) { return ironclad_locker_get(k); }
            public static void Drop(string k) { ironclad_locker_drop(k); }
            public static void Refresh() { ironclad_locker_refresh(); }
#else
            public static bool Ready() { return false; }
            public static void Put(string k, string v) { }
            public static string Get(string k) { return null; }
            public static void Drop(string k) { }
            public static void Refresh() { }
#endif
        }
    }
}
