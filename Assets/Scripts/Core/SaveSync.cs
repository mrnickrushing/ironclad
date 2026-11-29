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
    /// </summary>
    public static class SaveSync
    {
        public static SyncMove Choose(bool savedHere, SyncStamp remote, string thisDevice, double lastSynced)
        {
            if (remote == null) return SyncMove.Push;
            if (!savedHere) return SyncMove.TakeOver;
            bool someoneElse = !string.Equals(remote.Writer, thisDevice, StringComparison.Ordinal);
            return someoneElse && remote.WrittenAt - lastSynced > 1 ? SyncMove.AskFirst : SyncMove.Push;
        }
    }
}
