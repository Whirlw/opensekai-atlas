using System;
using System.IO;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Infrastructure.Sonolus;

namespace OpenSekai.Tests.EditMode.Packages
{
    public sealed class ChartRankPreviewTests
    {
        private const string PREVIEW = "https://chartview.unipjsk.com/preview?cfg=example&mode=preview";

        // Shaped like opensekai.com/web-api/chart-preview.php, which the new site reads.
        private static string Answer(string url, long chartId = 761) =>
            "{\"ok\":true,\"data\":{\"chartId\":" + chartId + ",\"url\":\"" + url + "\",\"expiresAt\":1796233570,\"offsetMs\":7930}}";

        [TestCase(429)]
        [TestCase(503)]
        public void PreviewHttpErrorKeepsThePublishedRank(long status)
        {
            string key = "os-" + Guid.NewGuid().ToString("N");
            var known = ChartRankCache.FromWeb("quality", 30, "published");
            ChartRankCache.Save(key, known);
            string file = Path.Combine(UnityEngine.Application.persistentDataPath, "ChartRanks", key + ".json");
            try
            {
                string saved = File.ReadAllText(file);
                UniTask<ChartRankCache.Verdict> Fetch(ChartRankCache.Verdict previous) =>
                    throw new SonolusException(SonolusClient.DescribeStatus(status), status);

                var check = ChartRankLookup.CheckRemoteAsync(key, "installed", 30, Fetch).GetAwaiter().GetResult();
                Assert.That(check.Outcome, Is.EqualTo(RankCheckOutcome.RetryLater));
                Assert.That(ChartRankCache.Read(key), Is.SameAs(known));
                Assert.That(File.ReadAllText(file), Is.EqualTo(saved));
            }
            finally { File.Delete(file); }
        }

        [Test]
        public void PreviewAnswerNamesThePublishersPreviewPage()
        {
            Assert.That(ChartRankLookup.PreviewTarget(Answer(PREVIEW), "761").AbsoluteUri, Is.EqualTo(PREVIEW));
        }

        [TestCase("https://evil.example/preview?cfg=example", 761L)]
        [TestCase("http://chartview.unipjsk.com/preview?cfg=example", 761L)]
        [TestCase("https://chartview.unipjsk.com/other?cfg=example", 761L)]
        [TestCase(PREVIEW, 99L)]
        public void PreviewAnswerForAnotherPageOrChartIsRefused(string url, long chartId)
        {
            Assert.Throws<InvalidDataException>(() => ChartRankLookup.PreviewTarget(Answer(url, chartId), "761"));
        }

        [Test]
        public void RefusedOrBrokenPreviewAnswerIsUnreadable()
        {
            Assert.Throws<InvalidDataException>(() =>
                ChartRankLookup.PreviewTarget("{\"ok\":false,\"error\":{\"code\":\"CHART_NOT_FOUND\"}}", "761"));
            Assert.Throws<InvalidDataException>(() => ChartRankLookup.PreviewTarget("[]", "761"));
            Assert.Catch<JsonException>(() => ChartRankLookup.PreviewTarget("<html>", "761"));
        }
    }
}
