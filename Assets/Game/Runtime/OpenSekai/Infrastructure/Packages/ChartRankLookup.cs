using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Packages;
using UnityEngine.Networking;

namespace OpenSekai.Infrastructure.Packages
{
    internal enum RankCheckOutcome
    {
        /// <summary>A verdict is on record, or the source has none to give.</summary>
        Known,
        /// <summary>The server could not be reached or refused for now; the same check may work later.</summary>
        RetryLater,
        /// <summary>The local chart could not be read.</summary>
        Unreadable
    }

    internal readonly struct RankCheck
    {
        internal static readonly RankCheck Known = new(RankCheckOutcome.Known, null);

        internal RankCheck(RankCheckOutcome outcome, string reason)
        {
            Outcome = outcome;
            Reason = reason;
        }

        internal RankCheckOutcome Outcome { get; }

        /// <summary>Why no verdict came back, worded for the player; null when <see cref="Outcome"/> is Known.</summary>
        internal string Reason { get; }
    }

    internal static class ChartRankLookup
    {
        internal const string RANKED = "Ranked";
        internal const string UNRANKED = "Unranked";
        internal const string PENDING = "待确认";
        private static readonly HashSet<string> _active = new();
        private static readonly Dictionary<string, DateTime> _refreshAfter = new();

        internal static async UniTask<ChartRankCache.Verdict> ReadInstalledAsync(SongPackageSource source, SongPackage package)
        {
            string key = ChartRankCache.Key(source);
            var known = ChartRankCache.Read(key);
            if (known != null || key == null || !key.StartsWith("sbuga-", StringComparison.Ordinal)) return known;
            if (SonolusServerAddress.TryParse(source.SonolusLevelUrl, out var server, out var name, out _))
                await SonolusLevelInstaller.Shared.RestoreSbugaRankAsync(server, name, package);
            return ChartRankCache.Read(key);
        }

        // The library calls this only when the player chooses 检查 Ranked 状态.
        internal static UniTask<RankCheck> CheckAsync(SongPackageSource source, SongPackage package, string hash)
        {
            string key = ChartRankCache.Key(source);
            if (key == null) return UniTask.FromResult(RankCheck.Known);
            if (string.IsNullOrEmpty(hash))
                return UniTask.FromResult(new RankCheck(RankCheckOutcome.Unreadable, "缺少谱面文件，无法核验"));
            return CheckRemoteAsync(key, hash, package.Manifest.playLevel, known => FetchVerdictAsync(key, source, package, hash, known));
        }

        internal static async UniTask<RankCheck> CheckRemoteAsync(
            string key, string hash, int level, Func<ChartRankCache.Verdict, UniTask<ChartRankCache.Verdict>> fetchVerdict)
        {
            var now = DateTime.UtcNow;
            if (_refreshAfter.TryGetValue(key, out var next) && now < next)
                return new RankCheck(RankCheckOutcome.RetryLater, "刚收到服务器响应，请 " + Math.Ceiling((next - now).TotalMinutes) + " 分钟后再试");
            if (!_active.Add(key))
                return new RankCheck(RankCheckOutcome.RetryLater, "正在核验 Ranked 状态");
            _refreshAfter.Remove(key);
            // Only an answer from the server starts the wait; a local file that could not be read, or a
            // network that failed, can be retried at once, and the message says which it was (X-C9).
            bool answered = false;
            try
            {
                var known = ChartRankCache.Read(key);
                ChartRankCache.Verdict verdict;
                try { verdict = await fetchVerdict(known); }
                catch (Exception e) when (e is InvalidDataException or JsonException or FormatException or InvalidOperationException
                    or CryptographicException or SonolusException { IsInvalidResponse: true })
                {
                    verdict = ChartRankCache.FromUnreadableResponse(hash, level);
                }
                answered = true;
                if (ReferenceEquals(known, ChartRankCache.Read(key))) ChartRankCache.Save(key, verdict);
                return RankCheck.Known;
            }
            catch (SonolusException e)
            {
                answered = !e.IsNetworkFailure;
                return new RankCheck(RankCheckOutcome.RetryLater, e.Message.TrimEnd('。'));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return new RankCheck(RankCheckOutcome.Unreadable, "无法读取本地谱面文件");
            }
            finally
            {
                if (answered)
                {
                    DateTime at = DateTime.UtcNow;
                    // Past waits are dropped, so the table holds only the charts checked in the last ten minutes.
                    foreach (string expired in _refreshAfter.Where(pair => pair.Value <= at).Select(pair => pair.Key).ToList())
                        _refreshAfter.Remove(expired);
                    _refreshAfter[key] = at.AddMinutes(10);
                }
                _active.Remove(key);
            }
        }

        private static async UniTask<ChartRankCache.Verdict> FetchVerdictAsync(
            string key, SongPackageSource source, SongPackage package, string hash, ChartRankCache.Verdict known)
        {
            bool readingDetails = true;
            try
            {
                if (key.StartsWith("os-", StringComparison.Ordinal))
                {
                    string id = key.Substring(3);
                    using var page = Api("https://opensekai.com/web-api/chart.php?id=" + id);
                    await SonolusClient.SendAsync(page, 1024 * 1024, null, default);
                    var verdict = ChartRankCache.ParseChart(page.downloadHandler.text, id);
                    if (verdict == null) throw new InvalidDataException("未能识别上架状态");
                    // A publisher may replace the file under the same ID. Bind each fresh positive lookup to its bytes.
                    readingDetails = false;
                    verdict.ScoreKey = verdict.Ranked ? await PreviewHashAsync(id) : hash;
                    return verdict;
                }

                if (!SonolusServerAddress.TryParse(source.SonolusLevelUrl, out var address, out var name, out _))
                    throw new InvalidDataException("无法识别 Sonolus 谱面链接");
                var client = new SonolusClient(address);
                var details = await client.ReadLevelDetailsAsync(name, CancellationToken.None);
                readingDetails = false;
                await client.CheckNextSekaiPublicationAsync(details.Level, CancellationToken.None);
                string verified = await VerifyLocalAsync(package, details.Level);
                if (verified == null && known?.DataHash != null && known.DataHash == details.Level.Data?.Hash)
                    verified = known.ScoreKey;
                return ChartRankCache.FromLevel(address, details.Level, verified);
            }
            catch (SonolusException e) when (readingDetails && (e.Status == 404 || e.Status == 410))
            {
                return new ChartRankCache.Verdict { ScoreKey = hash };
            }
        }

        internal static string Label(ChartRankCache.Verdict verdict, string hash, int level) =>
            verdict == null ? PENDING : verdict.Matches(hash, level) ? RANKED : UNRANKED;

        internal static string CachedLabel(SongPackageItem item) => item.RankKey == null ? UNRANKED
            : Label(ChartRankCache.Read(item.RankKey), item.ScoreKey, item.Entry.Manifest.playLevel);

        internal static async UniTask<string> VerifyLocalAsync(SongPackage package, SonolusLevel level)
        {
            if (string.IsNullOrEmpty(level.Data?.Hash)) return null;
            return await UniTask.RunOnThreadPool(() =>
            {
                using var file = File.OpenRead(package.ScorePath);
                using var sha = SHA1.Create();
                string actual = Hex(sha.ComputeHash(file));
                if (!string.Equals(actual, level.Data.Hash, StringComparison.OrdinalIgnoreCase)) return null;
                file.Position = 0;
                using var sha256 = SHA256.Create();
                return Hex(sha256.ComputeHash(file));
            });
        }

        // opensekai.com's JSON API, the one its new site (opensekai.com/next/) reads.
        private static UnityWebRequest Api(string url)
        {
            var request = UnityWebRequest.Get(url);
            request.timeout = 8;
            request.SetRequestHeader("Accept", "application/json");
            return request;
        }

        private static string Hex(byte[] digest) => BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();

        /// <summary>
        /// The chartview preview link in opensekai.com's preview answer
        /// (<c>/web-api/chart-preview.php?id=</c>): <c>{"ok":true,"data":{"chartId":761,"url":"https://chartview.unipjsk.com/preview?cfg=...&amp;mode=preview",...}}</c>.
        /// </summary>
        internal static Uri PreviewTarget(string json, string id)
        {
            if (JToken.Parse(json) is JObject root && root["ok"]?.Type == JTokenType.Boolean && (bool)root["ok"]
                && root["data"] is JObject data && data["chartId"]?.Type == JTokenType.Integer && data["chartId"].ToString() == id
                && data["url"]?.Type == JTokenType.String && SongPackageSource.TryHttps((string)data["url"], out var uri) && uri.IsDefaultPort
                && uri.Host == "chartview.unipjsk.com" && uri.AbsolutePath == "/preview")
                return uri;
            throw new InvalidDataException("无法获取用于核验的谱面数据");
        }

        internal static async UniTask<string> PreviewHashAsync(string id)
        {
            // Read only the preview link. The preview editor, jacket and audio are not needed.
            using var preview = Api("https://opensekai.com/web-api/chart-preview.php?id=" + id);
            await SonolusClient.SendAsync(preview, 1024 * 1024, null, default);
            var uri = PreviewTarget(preview.downloadHandler.text, id);
            foreach (string field in uri.Query.TrimStart('?').Split('&'))
            {
                if (!field.StartsWith("cfg=", StringComparison.Ordinal)) continue;
                string encoded = Uri.UnescapeDataString(field.Substring(4)).Replace('-', '+').Replace('_', '/');
                var config = JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(encoded.PadRight((encoded.Length + 3) / 4 * 4, '='))));
                string url = (string)(config["j"] ?? config["s"]);
                if (!SongPackageSource.TryHttps(url, out var asset) || !asset.IsDefaultPort ||
                    asset.Host != "tzi998.oss-cn-shanghai.aliyuncs.com" || !asset.AbsolutePath.StartsWith("/ojskcommunity/", StringComparison.Ordinal)) break;
                using var chart = UnityWebRequest.Get(asset.AbsoluteUri);
                chart.timeout = 15;
                await SonolusClient.SendAsync(chart, 32 * 1024 * 1024, null, default);
                byte[] bytes = chart.downloadHandler.data;
                return await UniTask.RunOnThreadPool(() => { using var sha = SHA256.Create(); return Hex(sha.ComputeHash(bytes)); });
            }
            throw new InvalidDataException("缺少公开的谱面文件");
        }
    }
}
