using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Ironclad.Core;
using NUnit.Framework;

namespace Ironclad.Tests
{
    /// <summary>App Store Connect's Game Center setup comes from docs/appstore/gamecenter.json: it must match the awards
    /// and boards the game reports.</summary>
    public class FrontierBoardsTests
    {
        static readonly string[] Boards =
        {
            "ironclad.board.miles", "ironclad.board.distance", "ironclad.board.raiders",
            "ironclad.board.fireman", "ironclad.board.gulch", "ironclad.board.week",
        };

        static string Setup()
        {
            string[] roots = { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory };
            foreach (string root in roots)
            {
                for (var dir = new DirectoryInfo(root); dir != null; dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "docs", "appstore", "gamecenter.json");
                    if (File.Exists(candidate)) return File.ReadAllText(candidate);
                }
            }
            Assert.Fail("can't find docs/appstore/gamecenter.json above " + roots[0]);
            return null;
        }

        [Test]
        public void AwardsAndGameCenterAgree()
        {
            string json = Setup();
            var inFile = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"id\": \"ironclad\\.ach\\.([a-z0-9_]+)\"")) inFile.Add(m.Groups[1].Value);
            var inGame = Railroad.Honours.ConvertAll(a => a.Id);
            CollectionAssert.AreEquivalent(inGame, inFile);

            int total = 0;
            foreach (var award in Railroad.Honours)
            {
                var points = Regex.Match(json, "\"id\": \"ironclad\\.ach\\." + award.Id + "\",[^}]*?\"points\": (\\d+)", RegexOptions.Singleline);
                Assert.IsTrue(points.Success, award.Id + " has points");
                Assert.AreEqual(award.Gems, int.Parse(points.Groups[1].Value), award.Id + ": its Game Center points are its gems");
                Assert.LessOrEqual(award.Gems, 100, award.Id + ": Game Center allows 100 points for one award");
                total += award.Gems;
            }
            Assert.LessOrEqual(total, 1000, "Game Center allows 1,000 points in all");
        }

        [Test]
        public void EveryBoardIsSetUpWithAPicture()
        {
            string json = Setup();
            foreach (string board in Boards)
            {
                var entry = Regex.Match(json, "\"id\": \"" + Regex.Escape(board) + "\",[^}]*?\"image\": \"[^\"]+\"", RegexOptions.Singleline);
                Assert.IsTrue(entry.Success, board + " is listed with an image");
            }
        }
    }
}
