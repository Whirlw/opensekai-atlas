using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenSekai.Infrastructure.OpenSekaiSite;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Packages;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.EditMode.Sonolus
{
    /// <summary>
    /// opensekai.com's JSON API as the game reads it: catalog items, a chart's detail, the
    /// catalog query, the signed download link, and where its packages are installed. Answers
    /// are shaped like the live site's (2026-12), with nothing fetched.
    /// </summary>
    public sealed class OpenSekaiSiteTests
    {
        private const string STORAGE = "https://tzi998.oss-cn-shanghai.aliyuncs.com/ojskcommunity/119610dbcb59/package.zip?Expires=1&Signature=x";
        private string _root;

        private static JObject Item(long id = 1117, string zone = "beginner", string difficulty = "append") => JObject.Parse(@"{
            ""id"": " + id + @", ""title"": ""Chronomia"", ""scoreTitle"": ""Chronomia"", ""translatedTitle"": """",
            ""difficulty"": """ + difficulty + @""", ""playLevel"": 32, ""zone"": """ + zone + @""", ""createdAt"": ""2026-11-30 23:57:43"",
            ""coverUrl"": ""/web-api/cover.php?id=" + id + @"&v=1"",
            ""author"": { ""id"": 451, ""username"": ""szk"", ""avatarUrl"": """", ""verificationType"": """" },
            ""cocreators"": [ { ""id"": 9, ""username"": ""helper"" } ], ""likes"": 3, ""ratingAverage"": 4.5, ""ratingCount"": 2,
            ""tags"": [ ""Chronomia"", "" "" ], ""webUrl"": ""https://opensekai.com/chart?id=" + id + @""",
            ""previewStartSec"": null, ""previewClimaxSec"": 123.5, ""audioDurationSec"": 149.86 }");

        private static string Ok(JObject data) => new JObject { ["ok"] = true, ["data"] = data }.ToString();

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "opensekai-site-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        [Test]
        public void ReadsACatalogItem()
        {
            OpenSekaiChart chart = OpenSekaiChart.From(Item());
            Assert.That(chart.Id, Is.EqualTo(1117));
            Assert.That(chart.Title, Is.EqualTo("Chronomia"));
            Assert.That(chart.Difficulty, Is.EqualTo("append"));
            Assert.That(chart.PlayLevel, Is.EqualTo(32));
            Assert.That(chart.ZoneLabel, Is.EqualTo("未上架"));
            Assert.That(chart.IsRanked, Is.False);
            Assert.That(chart.Author, Is.EqualTo("szk"));
            Assert.That(chart.Cocreators, Is.EqualTo(new[] { "helper" }));
            Assert.That(chart.Tags, Is.EqualTo(new[] { "Chronomia" }), "blank tags are left out");
            Assert.That(chart.CoverUrl, Is.EqualTo("/web-api/cover.php?id=1117&v=1"));
            Assert.That(chart.PreviewSeconds, Is.EqualTo(123.5), "the detected climax when the uploader set no start");
            Assert.That(chart.RankKey, Is.EqualTo("os-1117"));
            Assert.That(chart.PageUrl, Is.EqualTo("https://opensekai.com/next/chart?id=1117"));
            Assert.That(OpenSekaiChart.From(Item(zone: "quality")).IsRanked, Is.True);
        }

        [Test]
        public void UploaderPreviewStartWinsOverTheClimax()
        {
            JObject item = Item();
            item["previewStartSec"] = 86.5;
            Assert.That(OpenSekaiChart.From(item).PreviewSeconds, Is.EqualTo(86.5));
            item["previewStartSec"] = -1;
            item["previewClimaxSec"] = null;
            Assert.That(OpenSekaiChart.From(item).PreviewSeconds, Is.Null);
        }

        [Test]
        public void ItemsTheGameCannotPlaceAreSkipped()
        {
            Assert.That(OpenSekaiChart.From(Item(zone: "secret")), Is.Null);
            Assert.That(OpenSekaiChart.From(Item(difficulty: "special")), Is.Null);
            Assert.That(OpenSekaiChart.From(Item(id: 0)), Is.Null);
            Assert.That(OpenSekaiChart.From(new JArray()), Is.Null);
            JObject item = Item();
            item["coverUrl"] = "https://elsewhere.example/cover.jpg";
            Assert.That(OpenSekaiChart.From(item).CoverUrl, Is.Null, "only the site's own paths are followed");
            item["coverUrl"] = "//elsewhere.example/cover.jpg";
            Assert.That(OpenSekaiChart.From(item).CoverUrl, Is.Null);
        }

        [Test]
        public void ReadsACatalogPageAndSkipsBrokenItems()
        {
            var data = new JObject
            {
                ["items"] = new JArray(Item(), Item(zone: "secret"), Item(1102, "quality", "master")),
                ["page"] = 2, ["pages"] = 29, ["per_page"] = 30, ["total"] = 854
            };
            OpenSekaiCatalogPage page = OpenSekaiCatalogPage.Parse(Ok(data));
            Assert.That(page.Items.Select(chart => chart.Id), Is.EqualTo(new long[] { 1117, 1102 }));
            Assert.That(page.Page, Is.EqualTo(2));
            Assert.That(page.Pages, Is.EqualTo(29));
            Assert.That(page.Total, Is.EqualTo(854));
            Assert.That(page.HasMore, Is.True);
            data["page"] = 29;
            Assert.That(OpenSekaiCatalogPage.Parse(Ok(data)).HasMore, Is.False);
        }

        [Test]
        public void RefusedAnswersCarryTheSitesMessage()
        {
            var error = Assert.Throws<InvalidDataException>(() => OpenSekaiCatalogPage.Parse(
                "{\"ok\":false,\"error\":{\"code\":\"CHART_NOT_FOUND\",\"message\":\"谱面不存在\"}}"));
            Assert.That(error.Message, Is.EqualTo("谱面不存在"));
            Assert.Throws<InvalidDataException>(() => OpenSekaiCatalogPage.Parse("{\"ok\":true,\"data\":{\"items\":[]}}"));
            Assert.Throws<InvalidDataException>(() => OpenSekaiCatalogPage.Parse("[]"));
        }

        [Test]
        public void ReadsAChartDetail()
        {
            var data = new JObject
            {
                ["chart"] = Item(1102, "quality", "master"),
                ["detail"] = JObject.Parse(@"{ ""originalTitle"": ""⊥⊬"", ""description"": "" 说明 "", ""revision"": 2,
                    ""credits"": { ""charter"": ""-"", ""composer"": ""Silentroom"", ""lyricist"": """", ""arranger"": ""Silentroom"", ""singer"": ""Inst ver."" },
                    ""publishedAt"": ""2026-11-22 13:01:53"", ""updatedAt"": null, ""views"": 39, ""downloads"": 3, ""commentsCount"": 0,
                    ""audioUrl"": ""/web-api/chart-media.php?id=1102&kind=audio"" }")
            };
            OpenSekaiChartDetail detail = OpenSekaiChartDetail.Parse(Ok(data), 1102);
            Assert.That(detail.Chart.Id, Is.EqualTo(1102));
            Assert.That(detail.OriginalTitle, Is.EqualTo("⊥⊬"));
            Assert.That(detail.Description, Is.EqualTo("说明"));
            Assert.That(detail.Charter, Is.Empty, "uploaders write '-' for a credit they leave out");
            Assert.That(detail.Composer, Is.EqualTo("Silentroom"));
            Assert.That(detail.Revision, Is.EqualTo(2));
            Assert.That(detail.UpdatedAt, Is.Null);
            Assert.That(detail.Views, Is.EqualTo(39));
            Assert.That(detail.AudioUrl, Is.EqualTo("/web-api/chart-media.php?id=1102&kind=audio"));
            Assert.That(detail.FillerSeconds, Is.Zero, "no filler when the detail names none");
            Assert.Throws<InvalidDataException>(() => OpenSekaiChartDetail.Parse(Ok(data), 761), "an answer about another chart");
        }

        [Test]
        public void PreviewStartsPastTheLeadingSilence()
        {
            JObject item = Item(1100);
            item["previewClimaxSec"] = null;
            var data = new JObject { ["chart"] = item, ["detail"] = JObject.Parse(@"{ ""fillerSec"": 9.2, ""previewMode"": ""midpoint-fallback"" }") };
            OpenSekaiChartDetail detail = OpenSekaiChartDetail.Parse(Ok(data), 1100);
            Assert.That(detail.FillerSeconds, Is.EqualTo(9.2));
            Assert.That(detail.PreviewStartSeconds, Is.EqualTo(9.2), "most charts set no preview point: past the filler, as the site's player starts");

            item["previewStartSec"] = 111;
            Assert.That(OpenSekaiChartDetail.Parse(Ok(data), 1100).PreviewStartSeconds, Is.EqualTo(111d), "a preview point past the filler is kept");
            item["previewStartSec"] = 1;
            Assert.That(OpenSekaiChartDetail.Parse(Ok(data), 1100).PreviewStartSeconds, Is.EqualTo(9.2), "a point inside the filler would start on silence");

            data["detail"]["fillerSec"] = -3;
            Assert.That(OpenSekaiChartDetail.Parse(Ok(data), 1100).FillerSeconds, Is.Zero, "a broken filler is ignored");
        }

        [Test]
        public void QueryLeavesOutDefaultsAndUnknownValues()
        {
            var query = new OpenSekaiCatalogQuery();
            Assert.That(query.ToQueryString(1, 30), Is.EqualTo("page=1&per_page=30"));
            query.Keywords = " 夜 & 雨 ";
            query.Sort = "hot";
            query.Zone = "quality";
            query.Difficulty = "append";
            Assert.That(query.ToQueryString(3, 99),
                Is.EqualTo("page=3&per_page=30&q=%E5%A4%9C%20%26%20%E9%9B%A8&sort=hot&zone=quality&difficulty_mode=type&difficulty=append"));
            query.Sort = "random";
            query.Zone = "everything";
            query.Difficulty = "special";
            query.Keywords = string.Empty;
            Assert.That(query.ToQueryString(0, 12), Is.EqualTo("page=1&per_page=12"));
            Assert.That(query.Clone(), Is.Not.SameAs(query));
        }

        [Test]
        public void DownloadLinkMustBeThisChartsFromTheSitesStorage()
        {
            string Answer(string url, long id = 1102) => Ok(new JObject { ["chartId"] = id, ["url"] = url, ["expiresAt"] = 1796233570 });
            Assert.That(OpenSekaiSiteClient.DownloadLink(Answer(STORAGE), 1102).AbsoluteUri, Is.EqualTo(STORAGE));
            Assert.Throws<InvalidDataException>(() => OpenSekaiSiteClient.DownloadLink(Answer(STORAGE, 761), 1102));
            Assert.Throws<InvalidDataException>(() => OpenSekaiSiteClient.DownloadLink(Answer(STORAGE.Replace("https:", "http:")), 1102));
            Assert.Throws<InvalidDataException>(() => OpenSekaiSiteClient.DownloadLink(Answer("https://evil.example/ojskcommunity/a.zip"), 1102));
            Assert.Throws<InvalidDataException>(() => OpenSekaiSiteClient.DownloadLink(
                Answer("https://tzi998.oss-cn-shanghai.aliyuncs.com/other/a.zip"), 1102));
        }

        [TestCase("https://opensekai.com", true)]
        [TestCase("https://opensekai.com/next/", true)]
        [TestCase("https://OpenSekai.com/chart?id=1", true)]
        [TestCase("https://opensekai.com:8443/", false)]
        [TestCase("https://www.opensekai.com", false)]
        [TestCase("https://charts.example", false)]
        [TestCase("not a url", false)]
        public void OnlyTheSiteItselfIsBrowsedInTheGame(string address, bool site)
        {
            Assert.That(OpenSekaiSiteClient.IsSite(address), Is.EqualTo(site));
        }

        [UnityTest]
        public IEnumerator SitePackagesGetTheirOwnFolderAndRankKey()
        {
            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            string zip = manager.ExportZip(manager.CreateNewEntry(), Path.Combine(_root, "package.zip"));
            var source = SongPackageSource.FromWeb(OpenSekaiChart.PageUrlOf(42), null);
            var site = manager.ImportOpenSekaiZipAsync(zip, 42, source);
            while (!site.IsCompleted) yield return null;
            // An Android download with the same number is another chart: it must not land in the same folder.
            var webView = manager.ImportDownloadedZipAsync(zip, "42");
            while (!webView.IsCompleted) yield return null;

            string installed = site.GetAwaiter().GetResult().RootDirectory;
            Assert.That(Path.GetFileName(installed), Is.EqualTo("opensekai-42"));
            Assert.That(Path.GetFileName(webView.GetAwaiter().GetResult().RootDirectory), Is.EqualTo("server-42"));
            var item = manager.LoadItems().Single(entry => manager.PathsEqual(entry.Entry.RootDirectory, installed));
            Assert.That(item.RankKey, Is.EqualTo("os-42"));
            Assert.That(ChartRankCache.Key(source), Is.EqualTo("os-42"));
        }

        private SongPackageItem ItemIn(SongPackageManager manager, string directory) =>
            manager.LoadItems().Single(entry => manager.PathsEqual(entry.Entry.RootDirectory, directory));

        private static OpenSekaiChartDetail Detail(long id, int revision)
        {
            var data = new JObject { ["chart"] = Item(id, "quality", "master"), ["detail"] = new JObject { ["revision"] = revision } };
            return OpenSekaiChartDetail.Parse(Ok(data), id);
        }

        [UnityTest]
        public IEnumerator UpdateReplacesThePackageInItsFolderAndRecordsTheRevision()
        {
            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            string zip = manager.ExportZip(manager.CreateNewEntry(), Path.Combine(_root, "package.zip"));
            var source = SongPackageSource.FromWeb(OpenSekaiChart.PageUrlOf(42), null);
            var first = manager.ImportOpenSekaiZipAsync(zip, 42, source.WithRevision(1));
            while (!first.IsCompleted) yield return null;
            string folder = first.GetAwaiter().GetResult().RootDirectory;
            Assert.That(SongPackageSource.ReadRevision(first.GetAwaiter().GetResult()), Is.EqualTo(1));
            File.WriteAllText(Path.Combine(folder, "left-over.txt"), "old");

            var replaced = manager.ReplaceWithZipAsync(zip, folder, source.WithRevision(3));
            while (!replaced.IsCompleted) yield return null;
            SongPackage package = replaced.GetAwaiter().GetResult();
            Assert.That(package.RootDirectory, Is.EqualTo(folder), "the library keeps its folder");
            Assert.That(File.Exists(Path.Combine(folder, "left-over.txt")), Is.False, "the old package's files are gone");
            Assert.That(SongPackageSource.ReadRevision(package), Is.EqualTo(3));
            Assert.That(ItemIn(manager, folder).RankKey, Is.EqualTo("os-42"));
            Assert.That(Directory.GetDirectories(_root, ".chart-import-*"), Is.Empty);
            Assert.That(manager.LoadItems().Count(entry => entry.RankKey == "os-42"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ReplacingAMissingPackageFailsAndLeavesNothingBehind()
        {
            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            string zip = manager.ExportZip(manager.CreateNewEntry(), Path.Combine(_root, "package.zip"));
            var replaced = manager.ReplaceWithZipAsync(zip, Path.Combine(manager.RootDirectory, "opensekai-7"), null);
            while (!replaced.IsCompleted) yield return null;
            Assert.That(replaced.Exception?.GetBaseException(), Is.TypeOf<InvalidDataException>());
            Assert.That(Directory.Exists(Path.Combine(manager.RootDirectory, "opensekai-7")), Is.False);
        }

        [UnityTest]
        public IEnumerator OutdatedByRevisionOrElseByThePublicScore() => UniTask.ToCoroutine(async () =>
        {
            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            string zip = manager.ExportZip(manager.CreateNewEntry(), Path.Combine(_root, "package.zip"));
            var source = SongPackageSource.FromWeb(OpenSekaiChart.PageUrlOf(42), null);
            string published = null;
            Exception unreachable = null;
            UniTask<string> Published(string id)
            {
                Assert.That(id, Is.EqualTo("42"));
                return unreachable != null ? UniTask.FromException<string>(unreachable) : UniTask.FromResult(published);
            }

            var installer = new OpenSekaiChartInstaller(manager, new OpenSekaiSiteClient(), Path.Combine(_root, "downloads"), Published);
            SongPackage ours = await manager.ImportOpenSekaiZipAsync(zip, 42, source.WithRevision(2));
            SongPackageItem item = ItemIn(manager, ours.RootDirectory);
            Assert.That(await installer.IsOutdatedAsync(item, Detail(42, 2), default), Is.False);
            Assert.That(await installer.IsOutdatedAsync(item, Detail(42, 3), default), Is.True);

            // A website download carries no revision: its score is compared with the site's public one.
            SongPackage web = await manager.ImportDownloadedZipAsync(zip, "9", source: source);
            item = ItemIn(manager, web.RootDirectory);
            published = "different";
            Assert.That(await installer.IsOutdatedAsync(item, Detail(42, 3), default), Is.True);
            unreachable = new SonolusException("offline");
            Assert.That(await installer.IsOutdatedAsync(item, Detail(42, 3), default), Is.False, "unknown is not outdated");
            unreachable = null;
            published = item.ScoreKey;
            Assert.That(await installer.IsOutdatedAsync(item, Detail(42, 3), default), Is.False);
            Assert.That(SongPackageSource.ReadRevision(web), Is.EqualTo(3), "a matching score adopts the current revision");
        });

        /// <summary>
        /// Optional, against the live site: lists Ranked charts, reads the first one's detail, then
        /// downloads and installs it into a scratch library (which counts one download on the site).
        /// Runs only when asked for (<c>-IncludeExplicit</c>).
        /// </summary>
        [UnityTest]
        [Explicit("Downloads from opensekai.com.")]
        public IEnumerator BrowsesAndInstallsFromTheLiveSite() => UniTask.ToCoroutine(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var client = new OpenSekaiSiteClient();
            OpenSekaiCatalogPage page = await client.ListAsync(new OpenSekaiCatalogQuery { Zone = "quality", Sort = "hot" }, 1, timeout.Token);
            Assert.That(page.Items, Is.Not.Empty);
            Assert.That(page.Items.All(chart => chart.IsRanked), Is.True);
            OpenSekaiChart chart = page.Items[0];
            OpenSekaiChartDetail detail = await client.GetChartAsync(chart.Id, timeout.Token);
            Assert.That(detail.Chart.Id, Is.EqualTo(chart.Id));
            Assert.That(detail.AudioUrl, Is.Not.Null);

            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            var installer = new OpenSekaiChartInstaller(manager, client, Path.Combine(_root, "downloads"));
            // The verdict is recorded in the profile's ChartRanks folder: put back what was there.
            string rankFile = Path.Combine(UnityEngine.Application.persistentDataPath, "ChartRanks", chart.RankKey + ".json");
            string saved = File.Exists(rankFile) ? File.ReadAllText(rankFile) : null;
            try
            {
                float progress = 0f;
                SongPackage package = await installer.InstallAsync(chart, detail.Revision, value => progress = Math.Max(progress, value), timeout.Token);
                Assert.That(progress, Is.EqualTo(1f));
                Assert.That(Path.GetFileName(package.RootDirectory), Is.EqualTo("opensekai-" + chart.Id));
                Assert.That(installer.FindInstalled(chart.Id)?.Entry.RootDirectory, Is.EqualTo(package.RootDirectory));
                Assert.That(installer.InstalledIds(), Does.Contain(chart.Id));
                Assert.That(Directory.GetFiles(Path.Combine(_root, "downloads")), Is.Empty, "the downloaded zip is removed");
                ChartRankCache.Verdict verdict = ChartRankCache.Read(chart.RankKey);
                Assert.That(verdict?.Ranked, Is.True);
                Assert.That(verdict.ScoreKey, Is.EqualTo(manager.ScoreKeyOf(package)));
            }
            finally
            {
                ChartRankCache.Forget(chart.RankKey);
                if (saved != null) File.WriteAllText(rankFile, saved);
            }
        });
    }
}
