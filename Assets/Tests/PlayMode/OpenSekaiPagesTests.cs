using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenSekai.App.Server;
using OpenSekai.App.UI;
using OpenSekai.Infrastructure.OpenSekaiSite;
using OpenSekai.Infrastructure.Packages;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// The in-game opensekai.com pages with the site's answers stubbed: the catalog grid and its
    /// filters, and a chart's page. Items carry no cover or audio link, so nothing is fetched.
    /// </summary>
    public sealed class OpenSekaiPagesTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "opensekai-pages-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        private static OpenSekaiChart Chart(long id, string title, string zone = "quality", string difficulty = "master") =>
            OpenSekaiChart.From(new JObject
            {
                ["id"] = id, ["title"] = title, ["difficulty"] = difficulty, ["playLevel"] = 33, ["zone"] = zone,
                ["author"] = new JObject { ["username"] = "charter" }, ["cocreators"] = new JArray(),
                ["tags"] = new JArray(Enumerable.Range(1, 14).Select(i => (object)("tag number " + i)).ToArray())
            });

        private OpenSekaiSession Session(SongPackageManager manager = null)
        {
            var entry = new ServerEntry("os", ServerKind.WebView, "OpenSekai", "https://opensekai.com/next/");
            var client = new OpenSekaiSiteClient();
            var installer = new OpenSekaiChartInstaller(manager ?? new SongPackageManager(Path.Combine(_root, "library")), client,
                Path.Combine(_root, "downloads"), _ => UniTask.FromResult<string>(null));
            return new OpenSekaiSession(entry, client, installer);
        }

        private static OpenSekaiChartDetail DetailOf(long id, int revision) => OpenSekaiChartDetail.Parse(new JObject
        {
            ["ok"] = true,
            ["data"] = new JObject
            {
                ["chart"] = new JObject
                {
                    ["id"] = id, ["title"] = "Sacrosanct", ["difficulty"] = "master", ["playLevel"] = 33, ["zone"] = "quality",
                    ["author"] = new JObject { ["username"] = "charter" }
                },
                ["detail"] = new JObject { ["revision"] = revision }
            }
        }.ToString(), id);

        [UnityTest]
        public IEnumerator InstalledCopyOfAnOlderRevisionOffersAnUpdate()
        {
            var manager = new SongPackageManager(Path.Combine(_root, "library"), Path.Combine(_root, "temp"));
            string zip = manager.ExportZip(manager.CreateNewEntry(), Path.Combine(_root, "package.zip"));
            var import = manager.ImportOpenSekaiZipAsync(zip, 1102, SongPackageSource.FromWeb(OpenSekaiChart.PageUrlOf(1102), null).WithRevision(1));
            while (!import.IsCompleted) yield return null;
            var package = import.GetAwaiter().GetResult();
            // A playable copy: the library counts it once its music is there.
            File.WriteAllBytes(package.AudioPath, new byte[] { 1 });
            manager.RefreshCachedDirectory(package.RootDirectory);

            var screen = ServerScreen.Create();
            try
            {
                screen.SetPresented(true, false);
                foreach (int revision in new[] { 1, 2 })
                {
                    using var page = new OpenSekaiChartPage(screen, Session(manager), Chart(1102, "Sacrosanct"),
                        (_, __) => UniTask.FromResult(DetailOf(1102, revision)));
                    yield return null;
                    yield return null;

                    Assert.That(page.IsCheckingVersion, Is.False);
                    Assert.That(page.IsOutdated, Is.EqualTo(revision == 2));
                    var labels = page.Root.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToList();
                    Assert.That(labels, Does.Contain("游玩"));
                    Assert.That(labels, Does.Contain(revision == 2 ? "更新" : "已下载"));
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }

        private static OpenSekaiCatalogPage CatalogPage(params OpenSekaiChart[] charts)
        {
            var items = new JArray(charts.Select(chart => new JObject
            {
                ["id"] = chart.Id, ["title"] = chart.Title, ["difficulty"] = chart.Difficulty, ["playLevel"] = chart.PlayLevel,
                ["zone"] = chart.Zone, ["author"] = new JObject { ["username"] = chart.Author }
            }));
            string json = new JObject { ["ok"] = true, ["data"] = new JObject { ["items"] = items, ["page"] = 1, ["pages"] = 1, ["total"] = charts.Length } }.ToString();
            return OpenSekaiCatalogPage.Parse(json);
        }

        [UnityTest]
        public IEnumerator CatalogListsChartsAndFiltersRestartIt()
        {
            var queries = new List<OpenSekaiCatalogQuery>();
            var screen = ServerScreen.Create();
            try
            {
                screen.SetPresented(true, false);
                using var page = new OpenSekaiBrowsePage(screen, Session(), (query, number, _) =>
                {
                    queries.Add(query.Clone());
                    return UniTask.FromResult(CatalogPage(Chart(1102, "Sacrosanct"), Chart(1117, "Chronomia", "beginner", "append")));
                });
                page.OnShown();
                // The tiles bind one a frame.
                for (int frame = 0; frame < 30 && (!page.IsListReady || page.IsFilling); frame++) yield return null;

                Assert.That(page.IsListReady, Is.True);
                Assert.That(page.IsFilling, Is.False);
                Assert.That(page.Results.Select(chart => chart.Title), Is.EqualTo(new[] { "Sacrosanct", "Chronomia" }));
                var texts = page.Root.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToList();
                Assert.That(texts, Is.SupersetOf(new[] { "Sacrosanct", "MASTER 33", "APPEND 33", "charter  ·  上架", "最新发布", "抽象区", "难度：全部" }));

                page.Root.GetComponentsInChildren<Button>(true).Single(button => button.name == "Filter-上架").onClick.Invoke();
                page.Root.GetComponentsInChildren<Button>(true).Single(button => button.name == "Filter-难度：全部").onClick.Invoke();
                page.Search("夜");
                Assert.That(queries.Last().Zone, Is.EqualTo("quality"));
                Assert.That(queries.Last().Difficulty, Is.EqualTo("easy"));
                Assert.That(queries.Last().Keywords, Is.EqualTo("夜"));
                Assert.That(page.TryHandleBack(), Is.True, "back clears the search first");
                Assert.That(queries.Last().Keywords, Is.Empty);
                Assert.That(queries.Last().Zone, Is.EqualTo("quality"), "the filters stay");
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ChartPageShowsCreditsZoneAndWrapsTags()
        {
            OpenSekaiChart chart = Chart(1102, "Sacrosanct");
            var detailJson = new JObject
            {
                ["ok"] = true,
                ["data"] = new JObject
                {
                    ["chart"] = new JObject
                    {
                        ["id"] = 1102, ["title"] = "Sacrosanct", ["translatedTitle"] = "圣域", ["difficulty"] = "master", ["playLevel"] = 33,
                        ["zone"] = "quality", ["author"] = new JObject { ["username"] = "charter" },
                        ["cocreators"] = new JArray(new JObject { ["username"] = "helper" }),
                        ["tags"] = new JArray(Enumerable.Range(1, 14).Select(i => (object)("tag number " + i)).ToArray())
                    },
                    ["detail"] = new JObject
                    {
                        ["originalTitle"] = "⊥⊬", ["description"] = "<b>not markup</b>", ["revision"] = 1, ["views"] = 39, ["downloads"] = 3,
                        ["credits"] = new JObject { ["charter"] = "-", ["composer"] = "Silentroom", ["singer"] = "Inst ver." },
                        ["publishedAt"] = "2026-11-22 13:01:53"
                    }
                }
            }.ToString();
            OpenSekaiChartDetail detail = OpenSekaiChartDetail.Parse(detailJson, 1102);
            var screen = ServerScreen.Create();
            try
            {
                screen.SetPresented(true, false);
                using var page = new OpenSekaiChartPage(screen, Session(), chart, (_, __) => UniTask.FromResult(detail));
                yield return null;

                Assert.That(page.HasDetail, Is.True);
                var texts = page.Root.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToList();
                Assert.That(texts, Is.SupersetOf(new[]
                {
                    "Sacrosanct", "圣域  ·  ⊥⊬", "charter（合作：helper）", "作曲 Silentroom   演唱 Inst ver.", "LV 33", "MASTER",
                    "Ranked · 上架", "#tag number 1", "<b>not markup</b>", "下载并游玩", "下载", "1102"
                }));
                Assert.That(page.Root.GetComponentsInChildren<TMP_Text>(true).Single(text => text.text == "<b>not markup</b>").richText, Is.False);

                var tags = (RectTransform)page.Root.Find("Main/Right/Tags");
                var chips = tags.Cast<RectTransform>().ToList();
                Assert.That(chips.Select(chip => chip.anchoredPosition.y).Distinct().Count(), Is.GreaterThan(1), "the tags wrap");
                var panel = (RectTransform)page.Root.Find("Main/Right/Panel");
                Assert.That(-panel.offsetMax.y, Is.GreaterThanOrEqualTo(-tags.offsetMin.y), "the panel sits below the tags");
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AStepwiseCatalogListsOnceItsGridIsBuilt()
        {
            // Opened from the server list, the filters and the grid come a frame or two after the tap; the
            // listing waits for the grid.
            int requests = 0;
            var screen = ServerScreen.Create();
            try
            {
                screen.SetPresented(true, false);
                using var page = new OpenSekaiBrowsePage(screen, Session(), (query, number, _) =>
                {
                    requests++;
                    return UniTask.FromResult(CatalogPage(Chart(1102, "Sacrosanct")));
                }, stepwise: true);
                screen.Push(page, animate: false);
                Assert.That(page.Root.Find("Body"), Is.Null, "only the bar on the tap frame");
                Assert.That(requests, Is.Zero);

                while (page.Steps.MoveNext()) yield return null;
                for (int frame = 0; frame < 30 && (!page.IsListReady || page.IsFilling); frame++) yield return null;

                Assert.That(requests, Is.EqualTo(1));
                Assert.That(page.Results.Select(chart => chart.Title), Is.EqualTo(new[] { "Sacrosanct" }));
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AStepwisePageShowsItsChartOnceTheStepsRun()
        {
            // Opened from a tile, the right column is built a frame or two after the tap.
            var screen = ServerScreen.Create();
            try
            {
                screen.SetPresented(true, false);
                using var page = new OpenSekaiChartPage(screen, Session(), Chart(1102, "Sacrosanct"),
                    (_, __) => UniTask.Never<OpenSekaiChartDetail>(System.Threading.CancellationToken.None), stepwise: true);
                screen.Push(page, animate: false);
                Assert.That(page.Root.Find("Main/Right"), Is.Null, "only the bar and the left column on the tap frame");

                while (page.Steps.MoveNext()) yield return null;

                var texts = page.Root.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToList();
                Assert.That(texts, Does.Contain("Sacrosanct"));
                Assert.That(page.Root.Find("Main/Right/Panel"), Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }
    }
}
