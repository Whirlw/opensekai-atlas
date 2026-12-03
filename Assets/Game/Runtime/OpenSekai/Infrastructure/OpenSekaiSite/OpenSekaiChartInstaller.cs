using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Packages;
using UnityEngine;

namespace OpenSekai.Infrastructure.OpenSekaiSite
{
    /// <summary>
    /// Puts opensekai.com charts into the library: the site's own package, imported like a
    /// download from its website, with the chart's page as its source so its Ranked verdict is
    /// kept under the same key (<c>os-&lt;id&gt;</c>) whichever way it was downloaded.
    /// </summary>
    internal sealed class OpenSekaiChartInstaller
    {
        private readonly SongPackageManager _packages;
        private readonly OpenSekaiSiteClient _client;
        private readonly string _downloads;
        private readonly Func<string, UniTask<string>> _publishedScoreHash;

        /// <param name="publishedScoreHash">The SHA-256 of a chart's public score, by ID; the site's preview by default.</param>
        internal OpenSekaiChartInstaller(SongPackageManager packages, OpenSekaiSiteClient client, string downloads,
            Func<string, UniTask<string>> publishedScoreHash = null)
        {
            _packages = packages;
            _client = client;
            _downloads = downloads;
            _publishedScoreHash = publishedScoreHash ?? ChartRankLookup.PreviewHashAsync;
        }

        internal static OpenSekaiChartInstaller CreateShared(OpenSekaiSiteClient client) =>
            new OpenSekaiChartInstaller(SongPackageManager.Shared, client, Path.Combine(Application.temporaryCachePath, "OpenSekaiDownloads"));

        /// <summary>The library's copy of the chart with a score and audio, whichever way it came in; null when none.</summary>
        internal SongPackageItem FindInstalled(long chartId)
        {
            string key = "os-" + chartId;
            string own = Path.Combine(_packages.RootDirectory, SongPackageManager.OpenSekaiReceipt(chartId));
            SongPackageItem found = null;
            foreach (SongPackageItem item in _packages.LoadItems())
            {
                if (item.RankKey != key || !item.HasScore || !item.HasAudio) continue;
                // The game's own download first; the newest website download otherwise (the list is newest first).
                if (_packages.PathsEqual(item.Entry.RootDirectory, own)) return item;
                found ??= item;
            }

            return found;
        }

        /// <summary>The charts the library holds a playable copy of, by ID: for marking a whole page of tiles at once.</summary>
        internal HashSet<long> InstalledIds()
        {
            var ids = new HashSet<long>();
            foreach (SongPackageItem item in _packages.LoadItems())
            {
                if (item.HasScore && item.HasAudio && item.RankKey != null && item.RankKey.StartsWith("os-", StringComparison.Ordinal)
                    && long.TryParse(item.RankKey.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        /// <summary>Downloads the chart and adds it to the library, recording <paramref name="revision"/> (the detail's; 0 when unknown).</summary>
        /// <param name="progress">0–1 while downloading; then the import, which reports nothing.</param>
        internal UniTask<SongPackage> InstallAsync(OpenSekaiChart chart, int revision, Action<float> progress, CancellationToken cancellationToken) =>
            DownloadAndPublishAsync(chart, revision, null, progress, cancellationToken);

        /// <summary>Downloads the chart's current package and puts it in place of <paramref name="installed"/>, in the same folder.</summary>
        internal UniTask<SongPackage> UpdateAsync(OpenSekaiChart chart, int revision, SongPackageItem installed, Action<float> progress,
            CancellationToken cancellationToken) =>
            DownloadAndPublishAsync(chart, revision, installed ?? throw new ArgumentNullException(nameof(installed)), progress, cancellationToken);

        /// <summary>
        /// Whether the site has a newer version than the library's copy. A copy downloaded in the game
        /// carries the revision it was; one from the website does not, so its score is compared with the
        /// site's public one instead, and a match records the current revision for next time. False
        /// when that cannot be told (offline, no public score).
        /// </summary>
        internal async UniTask<bool> IsOutdatedAsync(SongPackageItem installed, OpenSekaiChartDetail detail, CancellationToken cancellationToken)
        {
            int revision = SongPackageSource.ReadRevision(installed.Entry);
            if (revision > 0)
            {
                return detail.Revision > revision;
            }

            string published;
            try
            {
                published = await _publishedScoreHash(detail.Chart.Id.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception exception) when (exception is SonolusException or InvalidDataException or FormatException or Newtonsoft.Json.JsonException)
            {
                Debug.LogWarning("[OpenSekai] 无法核对曲包版本：" + exception.Message);
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(published) || string.IsNullOrEmpty(installed.ScoreKey))
            {
                return false;
            }

            if (published != installed.ScoreKey)
            {
                return true;
            }

            if (detail.Revision > 0)
            {
                try { SongPackageSource.FromWeb(detail.Chart.PageUrl, null).WithRevision(detail.Revision).WriteWeb(installed.Entry.RootDirectory); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { Debug.LogWarning("[OpenSekai] " + exception.Message); }
            }

            return false;
        }

        private async UniTask<SongPackage> DownloadAndPublishAsync(OpenSekaiChart chart, int revision, SongPackageItem replacing,
            Action<float> progress, CancellationToken cancellationToken)
        {
            string zip = await _client.DownloadPackageAsync(chart.Id, _downloads, progress, cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var source = SongPackageSource.FromWeb(chart.PageUrl, null).WithRevision(revision);
                SongPackage package = replacing == null
                    ? await _packages.ImportOpenSekaiZipAsync(zip, chart.Id, source)
                    : await _packages.ReplaceWithZipAsync(zip, replacing.Entry.RootDirectory, source);
                string key = ChartRankCache.Key(source);
                if (key != null)
                {
                    ChartRankCache.RecordWebDownload(key, chart.Zone, chart.PlayLevel, _packages.ScoreKeyOf(package), package.Manifest.playLevel);
                }

                return package;
            }
            finally
            {
                try { File.Delete(zip); }
                catch (IOException exception) { Debug.LogWarning("[OpenSekai] " + exception.Message); }
            }
        }
    }
}
