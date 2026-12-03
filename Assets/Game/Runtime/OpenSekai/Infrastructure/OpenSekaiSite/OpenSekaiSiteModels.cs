using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;

namespace OpenSekai.Infrastructure.OpenSekaiSite
{
    /// <summary>
    /// One chart as opensekai.com's JSON API lists it (<c>/web-api/catalog.php</c> items and
    /// <c>chart.php</c>'s <c>data.chart</c>): the fields its new site (opensekai.com/next/) reads.
    /// </summary>
    public sealed class OpenSekaiChart
    {
        internal static readonly string[] DIFFICULTIES = { "easy", "normal", "hard", "expert", "master", "append" };
        internal static readonly string[] ZONES = { "quality", "beginner", "abstract" };

        public long Id { get; private set; }
        public string Title { get; private set; }
        public string TranslatedTitle { get; private set; }
        public string Difficulty { get; private set; }
        public int PlayLevel { get; private set; }
        public string Zone { get; private set; }
        public string CoverUrl { get; private set; }
        public string Author { get; private set; }
        public IReadOnlyList<string> Cocreators { get; private set; }
        public IReadOnlyList<string> Tags { get; private set; }
        public int Likes { get; private set; }
        public double? RatingAverage { get; private set; }
        public int RatingCount { get; private set; }
        public string CreatedAt { get; private set; }

        /// <summary>Where the uploader set the preview to start, or else the detected climax; null when neither.</summary>
        public double? PreviewSeconds { get; private set; }

        public double? AudioSeconds { get; private set; }

        /// <summary>Charts in the 上架 zone, the site's Ranked ones.</summary>
        public bool IsRanked => Zone == "quality";

        /// <summary>The key its Ranked verdict and installed copies are recorded under.</summary>
        public string RankKey => "os-" + Id.ToString(CultureInfo.InvariantCulture);

        /// <summary>The chart's page on the new site.</summary>
        public string PageUrl => PageUrlOf(Id);

        public string ZoneLabel => ZoneLabelOf(Zone);

        /// <summary>Everything a tile or the chart page shows of it as text, run together: what the fonts need ahead of time.</summary>
        internal string ShownText => string.Concat(Title, TranslatedTitle, Author, ZoneLabel,
            string.Concat(Cocreators ?? Array.Empty<string>()), string.Concat(Tags ?? Array.Empty<string>()));

        internal static string PageUrlOf(long id) => OpenSekaiSiteClient.BASE_URL + "/next/chart?id=" + id.ToString(CultureInfo.InvariantCulture);

        internal static string ZoneLabelOf(string zone) => zone switch
        {
            "quality" => "上架",
            "beginner" => "未上架",
            "abstract" => "抽象区",
            _ => "全部分区"
        };

        /// <summary>The chart, or null when the item lacks what a tile needs (an ID, a known difficulty and zone).</summary>
        internal static OpenSekaiChart From(JToken token)
        {
            if (!(token is JObject value) || !(Integer(value["id"]) is long id) || id <= 0) return null;
            string difficulty = Text(value["difficulty"]);
            string zone = Text(value["zone"]);
            if (Array.IndexOf(DIFFICULTIES, difficulty) < 0 || Array.IndexOf(ZONES, zone) < 0) return null;
            long level = Integer(value["playLevel"]) ?? 0;
            var author = value["author"] as JObject;
            var cocreators = new List<string>();
            if (value["cocreators"] is JArray people)
            {
                foreach (JToken person in people)
                {
                    string name = person is JObject named ? Text(named["username"]) : null;
                    if (!string.IsNullOrWhiteSpace(name)) cocreators.Add(name);
                }
            }

            var tags = new List<string>();
            if (value["tags"] is JArray tagList)
            {
                foreach (JToken tag in tagList)
                {
                    string text = Text(tag);
                    if (!string.IsNullOrWhiteSpace(text)) tags.Add(text.Trim());
                }
            }

            string title = Text(value["title"]);
            return new OpenSekaiChart
            {
                Id = id,
                Title = string.IsNullOrWhiteSpace(title) ? Text(value["scoreTitle"]) ?? "#" + id : title,
                TranslatedTitle = Text(value["translatedTitle"]) ?? string.Empty,
                Difficulty = difficulty,
                PlayLevel = level is > 0 and <= 99 ? (int)level : 0,
                Zone = zone,
                CoverUrl = SitePath(Text(value["coverUrl"])),
                Author = (author != null ? Text(author["username"]) : null) ?? string.Empty,
                Cocreators = cocreators,
                Tags = tags,
                Likes = (int)Math.Clamp(Integer(value["likes"]) ?? 0, 0, int.MaxValue),
                RatingAverage = Real(value["ratingAverage"]),
                RatingCount = (int)Math.Clamp(Integer(value["ratingCount"]) ?? 0, 0, int.MaxValue),
                CreatedAt = Text(value["createdAt"]) ?? string.Empty,
                PreviewSeconds = Real(value["previewStartSec"]) ?? Real(value["previewClimaxSec"]),
                AudioSeconds = Real(value["audioDurationSec"])
            };
        }

        internal static string Text(JToken token) => token?.Type == JTokenType.String ? (string)token : null;

        internal static long? Integer(JToken token) => token?.Type == JTokenType.Integer ? (long?)token : null;

        internal static double? Real(JToken token)
        {
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)) return null;
            double value = (double)token;
            return double.IsFinite(value) && value >= 0d ? value : (double?)null;
        }

        /// <summary>A path on the site (<c>/web-api/...</c>), the only kind of link the tile and preview follow.</summary>
        internal static string SitePath(string url) =>
            url != null && url.StartsWith("/", StringComparison.Ordinal) && !url.StartsWith("//", StringComparison.Ordinal) ? url : null;
    }

    /// <summary>What <c>/web-api/chart.php?id=</c> adds to a chart for its page.</summary>
    public sealed class OpenSekaiChartDetail
    {
        public OpenSekaiChart Chart { get; private set; }
        public string OriginalTitle { get; private set; }
        public string Description { get; private set; }
        public string Charter { get; private set; }
        public string Composer { get; private set; }
        public string Lyricist { get; private set; }
        public string Arranger { get; private set; }
        public string Singer { get; private set; }
        public string PublishedAt { get; private set; }
        public string UpdatedAt { get; private set; }
        public int Revision { get; private set; }
        public long Views { get; private set; }
        public long Downloads { get; private set; }
        public long CommentsCount { get; private set; }

        /// <summary>The song, as a path on the site that redirects to the stored file.</summary>
        public string AudioUrl { get; private set; }

        /// <summary>
        /// The silence before the song in its audio (the package's <c>fillerSec</c>, 7–10 s on most
        /// charts), which the site's player skips while its 跳过前置静音 is on, as it is by default; 0 when none.
        /// </summary>
        public double FillerSeconds { get; private set; }

        /// <summary>Where a preview of the song starts: the chart's preview point, but never inside the leading filler.</summary>
        internal double PreviewStartSeconds => Math.Max(Chart.PreviewSeconds ?? 0d, FillerSeconds);

        /// <summary>The chart's own text and the detail's, run together: what the fonts need before the page draws it.</summary>
        internal string ShownText => string.Concat(Chart?.ShownText, OriginalTitle, Description, Charter,
            string.Concat(Composer, Lyricist, Arranger, Singer));

        /// <summary>The detail for chart <paramref name="id"/>; throws when the answer is about another chart or broken.</summary>
        internal static OpenSekaiChartDetail Parse(string json, long id)
        {
            JObject data = OpenSekaiSiteClient.Data(json);
            OpenSekaiChart chart = OpenSekaiChart.From(data["chart"]);
            if (chart == null || chart.Id != id) throw new InvalidDataException("谱面信息无效。");
            var detail = data["detail"] as JObject ?? new JObject();
            var credits = detail["credits"] as JObject ?? new JObject();
            return new OpenSekaiChartDetail
            {
                Chart = chart,
                OriginalTitle = Credit(detail["originalTitle"]),
                Description = OpenSekaiChart.Text(detail["description"])?.Trim() ?? string.Empty,
                Charter = Credit(credits["charter"]),
                Composer = Credit(credits["composer"]),
                Lyricist = Credit(credits["lyricist"]),
                Arranger = Credit(credits["arranger"]),
                Singer = Credit(credits["singer"]),
                PublishedAt = OpenSekaiChart.Text(detail["publishedAt"]) ?? chart.CreatedAt,
                UpdatedAt = OpenSekaiChart.Text(detail["updatedAt"]),
                Revision = (int)Math.Clamp(OpenSekaiChart.Integer(detail["revision"]) ?? 0, 0, int.MaxValue),
                Views = Math.Max(0, OpenSekaiChart.Integer(detail["views"]) ?? 0),
                Downloads = Math.Max(0, OpenSekaiChart.Integer(detail["downloads"]) ?? 0),
                CommentsCount = Math.Max(0, OpenSekaiChart.Integer(detail["commentsCount"]) ?? 0),
                AudioUrl = OpenSekaiChart.SitePath(OpenSekaiChart.Text(detail["audioUrl"])),
                FillerSeconds = OpenSekaiChart.Real(detail["fillerSec"]) ?? 0d
            };
        }

        // Uploaders write "-" for a credit they leave out.
        private static string Credit(JToken token)
        {
            string text = OpenSekaiChart.Text(token)?.Trim();
            return string.IsNullOrEmpty(text) || text == "-" ? string.Empty : text;
        }
    }

    /// <summary>One page of the catalog.</summary>
    public sealed class OpenSekaiCatalogPage
    {
        public IReadOnlyList<OpenSekaiChart> Items { get; private set; }
        public int Page { get; private set; }
        public int Pages { get; private set; }
        public long Total { get; private set; }

        public bool HasMore => Page < Pages;

        internal static OpenSekaiCatalogPage Parse(string json)
        {
            JObject data = OpenSekaiSiteClient.Data(json);
            if (!(data["items"] is JArray items) || !(OpenSekaiChart.Integer(data["page"]) is long page) || page < 1
                || !(OpenSekaiChart.Integer(data["pages"]) is long pages) || pages < 1)
                throw new InvalidDataException("谱面列表格式异常。");
            var charts = new List<OpenSekaiChart>(items.Count);
            foreach (JToken item in items)
            {
                OpenSekaiChart chart = OpenSekaiChart.From(item);
                if (chart != null) charts.Add(chart);
            }

            return new OpenSekaiCatalogPage
            {
                Items = charts,
                Page = (int)Math.Min(page, int.MaxValue),
                Pages = (int)Math.Min(pages, int.MaxValue),
                Total = Math.Max(0, OpenSekaiChart.Integer(data["total"]) ?? charts.Count)
            };
        }
    }

    /// <summary>What the catalog is filtered and sorted by, as the site's own catalog page offers it.</summary>
    public sealed class OpenSekaiCatalogQuery
    {
        internal static readonly (string Value, string Label)[] SORTS =
        {
            ("new", "最新发布"),
            ("hot", "热度优先"),
            ("level_asc", "定数从低到高"),
            ("level_desc", "定数从高到低")
        };

        /// <summary>Words to search for; empty for the whole catalog.</summary>
        public string Keywords { get; set; } = string.Empty;

        /// <summary>One of <see cref="SORTS"/>.</summary>
        public string Sort { get; set; } = "new";

        /// <summary>A zone (quality, beginner, abstract), or null for every zone.</summary>
        public string Zone { get; set; }

        /// <summary>A difficulty (easy..append), or null for every difficulty.</summary>
        public string Difficulty { get; set; }

        public OpenSekaiCatalogQuery Clone() => (OpenSekaiCatalogQuery)MemberwiseClone();

        internal bool IsFiltered => Zone != null || Difficulty != null;

        /// <summary>The query string for page <paramref name="page"/> (from 1), with unknown values left out.</summary>
        internal string ToQueryString(int page, int perPage)
        {
            var parts = new List<string>
            {
                "page=" + Math.Max(1, page).ToString(CultureInfo.InvariantCulture),
                "per_page=" + Math.Clamp(perPage, 1, 30).ToString(CultureInfo.InvariantCulture)
            };
            string keywords = (Keywords ?? string.Empty).Trim();
            if (keywords.Length > 0) parts.Add("q=" + Uri.EscapeDataString(keywords));
            if (Array.Exists(SORTS, sort => sort.Value == Sort) && Sort != "new") parts.Add("sort=" + Sort);
            if (Array.IndexOf(OpenSekaiChart.ZONES, Zone) >= 0) parts.Add("zone=" + Zone);
            if (Array.IndexOf(OpenSekaiChart.DIFFICULTIES, Difficulty) >= 0) parts.Add("difficulty_mode=type&difficulty=" + Difficulty);
            return string.Join("&", parts);
        }
    }
}
