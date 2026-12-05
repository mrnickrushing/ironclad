using System.Collections.Generic;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>The cloud copy of the save (iCloud on iPhone, Google Play Games on Android) is never replaced unasked.</summary>
    public class CloudTests
    {
        [Test]
        public void ANewPhoneCarriesOnAndALaterSaveIsOffered()
        {
            var remote = new SyncStamp { WrittenAt = 500, Progress = 12, Writer = "ipad" };
            Assert.AreEqual(SyncMove.TakeOver, SaveSync.Choose(false, remote, "phone", 0));
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(false, null, "phone", 0));
            Assert.AreEqual(SyncMove.AskFirst, SaveSync.Choose(true, remote, "phone", 100));
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(true, remote, "phone", 500), "already taken or kept over");
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(true, remote, "ipad", 0), "its own save");
        }

        [Test]
        public void AFreshGameNeverReplacesTheCloudCopy()
        {
            // Android reads Google Play Games after launch: a reinstalled phone has begun a new game by then.
            var remote = new SyncStamp { WrittenAt = 500, Progress = 12, Writer = "this-phone" };
            Assert.AreEqual(SyncMove.AskFirst, SaveSync.Choose(true, remote, "this-phone", 0, fresh: true), "same phone after a reinstall: ask");
            Assert.AreEqual(SyncMove.AskFirst, SaveSync.Choose(true, remote, "new-phone", 0, fresh: true), "a new phone: ask");
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(true, null, "new-phone", 0, fresh: true), "nothing saved yet: send it up");
            Assert.AreEqual(SyncMove.Push, SaveSync.Choose(true, remote, "this-phone", 500, fresh: false), "once answered, this phone's game is the one kept");
        }

        [Test]
        public void TheSavedGameBoxRoundTrips()
        {
            var box = new Dictionary<string, string>
            {
                { "ironclad.save", "d1:H4sIAAAA+/==" }, { "ironclad.meta", "1799999999.25|7|phone-a" }, { "odd", "tab\there\nnew\\line\r" }, { "empty", "" },
            };
            string text = CloudBox.Write(box);
            var back = new Dictionary<string, string> { { "stale", "x" } };
            CloudBox.Read(text, back);
            CollectionAssert.AreEquivalent(box, back);
            Assert.AreEqual(text, CloudBox.Write(back), "the same contents always give the same text");
            CloudBox.Read("", back);
            Assert.AreEqual(0, back.Count);
            CloudBox.Read("no tab here\n\tno name\n", back);
            Assert.AreEqual(0, back.Count, "lines that aren't name TAB value are skipped");
        }
    }
}
