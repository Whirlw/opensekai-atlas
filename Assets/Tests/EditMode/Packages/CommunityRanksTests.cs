using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Infrastructure.Sonolus;

namespace OpenSekai.Tests.EditMode.Packages
{
    public sealed class CommunityRanksTests
    {
        private const string LIST = @"{ ""version"": 1, ""levels"": [
            { ""link"": ""https://open.sonolus.com/charts.example/levels/song%2Fexpert"", ""dataHash"": ""ABC123"", ""rating"": 30, ""issue"": 1 },
            { ""link"": ""not a link"", ""dataHash"": ""x"", ""rating"": 20 },
            { ""link"": ""https://charts.example/levels/no-hash"", ""rating"": 20 }
        ] }";

        [TearDown]
        public void RestoreShippedList() => CommunityRanks.Replace(null);

        [Test]
        public void ShippedListParses()
        {
            var shipped = Sekai.ResourceCatalog.CommunityRankedList.Load();
            Assert.That(shipped, Is.Not.Null);
            Assert.That(JObject.Parse(shipped.text)["levels"], Is.InstanceOf<JArray>());
            var parsed = CommunityRanks.Parse(shipped.text);
            Assert.That(parsed.Count, Is.EqualTo(((JArray)JObject.Parse(shipped.text)["levels"]).Count),
                "every shipped entry should parse");
        }

        [Test]
        public void ListedLevelIsRankedOnlyAtItsApprovedDataAndRating()
        {
            CommunityRanks.Replace(LIST);
            var server = SonolusServerAddress.Parse("https://charts.example");
            SonolusLevel Level(string name, string hash, double rating) =>
                SonolusLevel.From(JObject.FromObject(new { name, rating, data = new { hash, url = "/data" } }));

            Assert.That(ChartRankCache.IsRankedLevel(server, Level("song/expert", "abc123", 30)), Is.True, "hashes compare without case");
            Assert.That(ChartRankCache.IsRankedLevel(server, Level("song/expert", "replaced", 30)), Is.False);
            Assert.That(ChartRankCache.IsRankedLevel(server, Level("song/expert", "ABC123", 31)), Is.False);
            Assert.That(ChartRankCache.IsRankedLevel(server, Level("song/master", "ABC123", 30)), Is.False);
            Assert.That(ChartRankCache.IsRankedLevel(SonolusServerAddress.Parse("https://other.example"), Level("song/expert", "ABC123", 30)),
                Is.False);

            var verdict = ChartRankCache.FromLevel(server, Level("song/expert", "ABC123", 30), "local");
            Assert.That(verdict.Matches("local", 30), Is.True);
        }

        [Test]
        public void ListedLevelGetsAKeySoItsVerdictIsKept()
        {
            CommunityRanks.Replace(LIST);
            string key = ChartRankCache.SonolusKey(SonolusServerAddress.Parse("https://charts.example"), "song/expert");
            Assert.That(key, Does.Match("^community-[0-9a-f]{64}$"));
            Assert.That(ChartRankCache.SonolusKey(SonolusServerAddress.Parse("https://charts.example"), "unlisted"), Is.Null);
            Assert.That(ChartRankCache.Key(SongPackageSource.FromSonolus("sonolus://charts.example", "song/expert")),
                Is.EqualTo(key));
        }

        [Test]
        public void BrokenEntriesAreSkipped()
        {
            Assert.That(CommunityRanks.Parse(LIST).Count, Is.EqualTo(1));
            Assert.That(CommunityRanks.Parse("{ broken").Count, Is.Zero);
        }

        [Test]
        public void AMistypedEntrySkipsOnlyItself()
        {
            // R-H-g1: before, a hash given as an object or a rating past int threw out of Parse and
            // dropped the whole list.
            const string MIXED = @"{ ""levels"": [
                { ""link"": ""https://charts.example/levels/a"", ""dataHash"": { ""x"": 1 }, ""rating"": 20 },
                { ""link"": ""https://charts.example/levels/b"", ""dataHash"": ""B"", ""rating"": 99999999999 },
                42,
                { ""link"": [ ""https://charts.example/levels/c"" ], ""dataHash"": ""C"", ""rating"": 20 },
                { ""link"": ""https://charts.example/levels/kept"", ""dataHash"": ""D"", ""rating"": 20 }
            ] }";
            var parsed = CommunityRanks.Parse(MIXED);
            Assert.That(parsed.Count, Is.EqualTo(1));
        }
    }
}
