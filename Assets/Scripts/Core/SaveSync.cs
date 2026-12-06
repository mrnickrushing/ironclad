using System;
using System.Globalization;

namespace Ironclad.Core
{
    /// <summary>The note filed beside the save in iCloud: when it was written, how far that train had got, and by which device.</summary>
    public sealed class SyncStamp
    {
        public double WrittenAt;
        public int Progress;
        public string Writer;

        const char Sep = ';';

        public string Encode()
        {
            return string.Join(Sep.ToString(), WrittenAt.ToString("R", CultureInfo.InvariantCulture), Progress.ToString(CultureInfo.InvariantCulture), Writer ?? "");
        }

        /// <summary>Null when the note is missing or unreadable (an older or damaged copy).</summary>
        public static SyncStamp Decode(string note)
        {
            if (string.IsNullOrEmpty(note)) return null;
            string[] f = note.Split(Sep, '|');      // '|' was the separator of the first builds
            if (f.Length < 3) return null;
            if (!double.TryParse(f[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double at)) return null;
            int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int progress);
            return new SyncStamp { WrittenAt = at, Progress = progress, Writer = f[2] };
        }
    }

    /// <summary>What to do with the iCloud copy when the game starts or comes back to the front.</summary>
    public enum SyncMove
    {
        Push,      // this device's save stands: send it up
        TakeOver,  // nothing on this device yet: carry on from the iCloud copy straight away
        AskFirst,  // another device has written since this one last synced: let the player pick
    }

    /// <summary>
    /// The iCloud rule: a device never silently replaces a save another device wrote after the last sync this device
    /// knows of ("lastSynced"), so a fresh game started before iCloud catches up can't wipe a long campaign.
    /// <para>On Android the cloud copy (Google Play Games) is read over the network after launch, so a reinstalled or
    /// new phone has already started a new game when it turns up: that game is <paramref name="fresh"/> (begun before
    /// the cloud copy was ever seen) and never replaces one, whichever device wrote it.</para>
    /// </summary>
    public static class SaveSync
    {
        public static SyncMove Choose(bool savedHere, SyncStamp remote, string thisDevice, double lastSynced, bool fresh = false)
        {
            if (remote == null) return SyncMove.Push;
            if (!savedHere) return SyncMove.TakeOver;
            if (fresh) return SyncMove.AskFirst;
            bool someoneElse = !string.Equals(remote.Writer, thisDevice, StringComparison.Ordinal);
            return someoneElse && remote.WrittenAt - lastSynced > 1 ? SyncMove.AskFirst : SyncMove.Push;
        }
    }

    /// <summary>
    /// Which save a cloud write that answers later (Google Play Games) actually put there. A save counts as synced
    /// only once its write is confirmed: a write turned away because another device saved first confirms nothing, so
    /// that device's save still has to be offered (<see cref="SaveSync.Choose"/> compares against the last confirmed one).
    /// Tags are the saves' WrittenAt. One write is out at a time; later commits ride with the next one.
    /// </summary>
    public sealed class WriteAck
    {
        double _waiting, _flying;      // committed and not yet sent / sent and not yet answered
        int _next, _flyingId;           // each write's own number; the one whose answer counts

        /// <summary>A save was handed over to be written.</summary>
        public void Committed(double tag) { _waiting = Math.Max(_waiting, tag); }
        /// <summary>A write goes out carrying everything committed so far (and anything an unanswered write carried, which
        /// it supersedes: a late answer to that one counts for nothing). Returns the write's number, sent with it.</summary>
        public int Sent() { _flying = Math.Max(_flying, _waiting); _waiting = 0; _flyingId = ++_next; return _flyingId; }
        /// <summary>An answer for this write still counts (it is the latest sent and not yet answered).</summary>
        public bool Current(int id) { return id > 0 && id == _flyingId; }
        /// <summary>Write <paramref name="id"/> is in the cloud: the save it confirms (0: none, or a superseded write).</summary>
        public double Saved(int id) { if (!Current(id)) return 0; double t = _flying; _flying = 0; _flyingId = 0; return t; }
        /// <summary>Another device's newer copy was there: nothing of ours was written or will be.</summary>
        public void Rejected(int id) { if (!Current(id)) return; _flying = 0; _waiting = 0; _flyingId = 0; }
        /// <summary>The write didn't go through: it goes again with the next one.</summary>
        public void Failed(int id) { if (!Current(id)) return; _waiting = Math.Max(_waiting, _flying); _flying = 0; _flyingId = 0; }
        public void Clear() { _flying = 0; _waiting = 0; _flyingId = 0; }

        /// <summary>Splits a native answer, "id\npayload", into the write's number and the rest (id 0: none given).</summary>
        public static int Split(string answer, out string rest)
        {
            answer = answer ?? ""; int cut = answer.IndexOf('\n'); int id;
            if (cut > 0 && int.TryParse(answer.Substring(0, cut), out id)) { rest = answer.Substring(cut + 1); return id; }
            rest = answer; return 0;
        }
    }
}
