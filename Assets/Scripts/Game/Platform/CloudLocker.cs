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
    /// On Android the same save lives in the player's Google Play Games saved game (<see cref="PlayCloud"/>), which is
    /// read over the network after launch: see <see cref="Fresh"/>.
    /// </summary>
    public static class CloudLocker
    {
        const string BodyKey = "ironclad.save", StampKey = "ironclad.meta";
        const string SyncedPref = "ironclad.cloud.synced", SentPref = "ironclad.cloud.sent", FreshPref = "ironclad.cloud.fresh";
        const string ErasePref = "ironclad.cloud.erase";      // when "Delete account" asked for the cloud copy to go, until it has
        const string Deflated = "d1:";
        const float MinInterval = 60f;
        static float _quietUntil;

        public static bool Reachable { get { return Native.Ready(); } }

        /// <summary>Who wrote a save, as the stamp names this device.</summary>
        public static string DeviceId { get { return SystemInfo.deviceUniqueIdentifier; } }

        /// <summary>WrittenAt of the newest iCloud save this device has written, taken or chosen to keep over.</summary>
        public static double LastSynced { get { return ReadTime(SyncedPref); } set { PlayerPrefs.DeleteKey(FreshPref); WriteTime(SyncedPref, value); } }

        /// <summary>
        /// Android: this game was begun with nothing saved on the device, before the Google Play Games copy had been
        /// read (it arrives a few seconds after launch). Until the player has taken that copy, kept this game over it,
        /// or the copy turned out to be empty, this game never replaces it (<see cref="SaveSync.Choose"/>).
        /// </summary>
        public static bool Fresh
        {
            get { return PlayerPrefs.GetInt(FreshPref, 0) != 0; }
            set { if (value) PlayerPrefs.SetInt(FreshPref, 1); else PlayerPrefs.DeleteKey(FreshPref); PlayerPrefs.Save(); }
        }

        /// <summary>What to do about the cloud copy now that there is a game on this device.</summary>
        static SyncMove Move(SyncStamp remote)
        {
            if (remote == null) { if (Fresh) Fresh = false; return SyncMove.Push; }   // nothing there to protect
            return SaveSync.Choose(true, remote, DeviceId, LastSynced, Fresh);
        }

        /// <summary>Looks at the cloud copy again and raises <see cref="ConflictFound"/> if the player has to choose.
        /// Android calls it when the saved game has been read (after sign-in, and when the app comes back).</summary>
        public static void Recheck()
        {
            if (!Reachable) return;
            if (ErasePending) { TryErase(); if (EraseOurs) return; }      // the copy being erased is never offered back
            var remote = RemoteStamp();
            if (Move(remote) == SyncMove.AskFirst && ConflictFound != null) ConflictFound(remote);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static CloudLocker() { PlayCloud.Changed += Recheck; PlayCloud.Written += Confirmed; }
#endif

        /// <summary>A save of this device's is safely in the cloud: only now is it the newest this device has synced.
        /// (Moving LastSynced when the write was only queued let a rejected write hide another device's newer save.)</summary>
        static void Confirmed(double writtenAt)
        {
            // Any write confirmed at or after the erase replaced the old copy: the erase is done.
            if (EraseOurs && writtenAt >= EraseAt) { PlayerPrefs.DeleteKey(ErasePref); PlayerPrefs.DeleteKey(EraseHolderPref); PlayerPrefs.Save(); }
            if (writtenAt == EraseAt) return;      // the erase itself is no save of this device's
            if (writtenAt > LastSynced) LastSynced = writtenAt;
            WriteTime(SentPref, writtenAt);
        }

        /// <summary>When this device last sent its save up (0 = never), for Settings.</summary>
        public static double LastSent { get { return ReadTime(SentPref); } }

        /// <summary>Fires when another device's newer save shows up while playing; the HUD asks which to keep.</summary>
        public static event Action<SyncStamp> ConflictFound;

        public static SyncStamp RemoteStamp() { return Reachable && !EraseOurs ? SyncStamp.Decode(Native.Get(StampKey)) : null; }

        /// <summary>The iCloud save, or null when there is none, it can't be read, or there's no iCloud.</summary>
        public static Waybill Pull()
        {
            if (!Reachable || EraseOurs) return null;      // a copy the player deleted is never taken or offered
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
            TryErase();      // a deletion still owed goes first; the new game's save then lands on an empty locker
            try
            {
                var remote = RemoteStamp();
                if (Move(remote) == SyncMove.AskFirst)
                {
                    ConflictFound?.Invoke(remote);
                    return;
                }
                Native.Put(BodyKey, Compress(JsonUtility.ToJson(state)));
                Native.Put(StampKey, new SyncStamp { WrittenAt = state.writtenAt, Progress = progress, Writer = DeviceId }.Encode());
                Native.Commit(progress + " miles", false, state.writtenAt);
                if (Native.ConfirmsAtOnce) Confirmed(state.writtenAt);      // iCloud's store takes it there and then; Play Games answers later
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] iCloud upload failed: " + e.Message); }
        }

        /// <summary>
        /// Takes the save out of the cloud (Delete account). The deletion is remembered until the cloud confirms it:
        /// iCloud at once; Google Play Games when it answers, which it can't while signed out or still reading the
        /// saved game. Until then the old copy is neither taken nor offered, and the deletion is tried again whenever
        /// the cloud can be reached (<see cref="Push"/>, <see cref="Recheck"/>).
        /// </summary>
        public static void Empty()
        {
            PlayerPrefs.DeleteKey(FreshPref);
            PlayerPrefs.DeleteKey(SyncedPref);
            PlayerPrefs.DeleteKey(SentPref);
            PlayerPrefs.SetString(EraseHolderPref, PlayCloud.Holder);      // the holder first: a deletion is never on record without its player
            WriteTime(ErasePref, Math.Max(1, Logbook.Now));
            PlayerPrefs.Save();
            TryErase();
        }

        /// <summary>The player deleted their progress and the cloud copy hasn't been confirmed gone yet.</summary>
        public static bool ErasePending { get { return PlayerPrefs.HasKey(ErasePref); } }
        const string EraseHolderPref = "ironclad.cloud.erase.holder";
        /// <summary>The deletion owed is this player's to carry out: always on iPhone (the phone's own iCloud); on
        /// Android only for the Play Games player it was asked under. A second player on the phone keeps their locker.</summary>
        static bool EraseOurs
        {
            get
            {
                if (!ErasePending) return false;
                if (!PlayCloud.Supported || !PlayerPrefs.HasKey(EraseHolderPref)) return true;      // (no holder noted: asked by an older build)
                string holder = PlayerPrefs.GetString(EraseHolderPref, "");
                return holder.Length > 0 && holder == PlayCloud.PlayerId;
            }
        }
        static double EraseAt { get { return ReadTime(ErasePref); } }

        /// <summary>Sends the deletion if one is owed and the cloud can be reached. True while it is still owed.</summary>
        static bool TryErase()
        {
            if (!ErasePending) return false;
            if (!Reachable) return true;
            if (PlayCloud.Supported && PlayerPrefs.HasKey(EraseHolderPref) && PlayerPrefs.GetString(EraseHolderPref, "").Length == 0)
            {
                // Deleted before Play Games was ever signed in on this phone: no copy of theirs was put there.
                PlayerPrefs.DeleteKey(ErasePref); PlayerPrefs.DeleteKey(EraseHolderPref); PlayerPrefs.Save();
                return false;
            }
            if (!EraseOurs) return false;      // another player's session: their locker is left alone, the deletion waits
            try
            {
                Native.Drop(BodyKey); Native.Drop(StampKey);
                Native.Commit("", true, EraseAt);
                if (Native.ConfirmsAtOnce) Confirmed(EraseAt);
            }
            catch (Exception e) { Debug.LogWarning("[Ironclad] cloud deletion not sent: " + e.Message); }
            return ErasePending;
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

        /// <summary>The iOS side (IroncladCloud.mm), the Google Play Games saved game on Android (PlayCloud); a closed
        /// locker everywhere else.</summary>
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
            public static void Commit(string note, bool force, double tag = 0) { }
            public static bool ConfirmsAtOnce { get { return true; } }
#elif UNITY_ANDROID && !UNITY_EDITOR
            public static bool Ready() { return PlayCloud.Ready; }
            public static void Put(string k, string v) { PlayCloud.Set(k, v); }
            public static string Get(string k) { return PlayCloud.Get(k); }
            public static void Drop(string k) { PlayCloud.Remove(k); }
            public static void Refresh() { }
            public static void Commit(string note, bool force, double tag = 0) { PlayCloud.Commit(note, force, tag); }
            public static bool ConfirmsAtOnce { get { return false; } }
#else
            public static bool Ready() { return false; }
            public static void Put(string k, string v) { }
            public static string Get(string k) { return null; }
            public static void Drop(string k) { }
            public static void Refresh() { }
            public static void Commit(string note, bool force, double tag = 0) { }
            public static bool ConfirmsAtOnce { get { return true; } }
#endif
        }
    }
}
