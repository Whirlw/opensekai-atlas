using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Infrastructure.Sonolus;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenSekai.Infrastructure.OpenSekaiSite
{
    /// <summary>
    /// opensekai.com's JSON API (<c>/web-api/</c>), the one its new site reads: the catalog, a
    /// chart's detail, and the signed link its download button asks for. Requests go through the
    /// Sonolus client's sender, so they share its limits, errors and editor capture.
    /// </summary>
    internal sealed class OpenSekaiSiteClient
    {
        internal const string BASE_URL = "https://opensekai.com";
        internal const int PER_PAGE = 30;
        private const string STORAGE_HOST = "tzi998.oss-cn-shanghai.aliyuncs.com";
        private const long JSON_MAX_BYTES = 4L * 1024 * 1024;
        private const long ZIP_MAX_BYTES = 256L * 1024 * 1024;

        /// <summary>The site as a server address, so covers and previews load through the Sonolus pages' loaders.</summary>
        internal static readonly SonolusServerAddress Address = SonolusServerAddress.Parse(BASE_URL);

        /// <summary>Whether a saved website server is opensekai.com, which the game browses itself.</summary>
        internal static bool IsSite(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out Uri uri) && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort && string.Equals(uri.Host, "opensekai.com", StringComparison.OrdinalIgnoreCase);

        internal async UniTask<OpenSekaiCatalogPage> ListAsync(OpenSekaiCatalogQuery query, int page, CancellationToken cancellationToken)
        {
            string json = await GetJsonAsync("/web-api/catalog.php?" + query.ToQueryString(page, PER_PAGE), cancellationToken);
            return await ReadAsync(() => OpenSekaiCatalogPage.Parse(json), cancellationToken);
        }

        internal async UniTask<OpenSekaiChartDetail> GetChartAsync(long id, CancellationToken cancellationToken)
        {
            string json = await GetJsonAsync("/web-api/chart.php?id=" + id.ToString(CultureInfo.InvariantCulture), cancellationToken);
            return await ReadAsync(() => OpenSekaiChartDetail.Parse(json, id), cancellationToken);
        }

        /// <summary>Downloads the chart's package (manifest, score, audio, jacket) into a new file under <paramref name="directory"/>.</summary>
        internal async UniTask<string> DownloadPackageAsync(long id, string directory, Action<float> progress, CancellationToken cancellationToken)
        {
            Uri link;
            using (var request = new UnityWebRequest(BASE_URL + "/web-api/chart-download.php", UnityWebRequest.kHttpVerbPOST))
            {
                byte[] body = Encoding.UTF8.GetBytes("{\"id\":" + id.ToString(CultureInfo.InvariantCulture) + "}");
                request.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/json" };
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 20;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Accept", "application/json");
                // The site's own download button sends these; without them it answers nothing.
                request.SetRequestHeader("X-OJSK-Action", "chart-download");
                request.SetRequestHeader("Origin", BASE_URL);
                await SonolusClient.SendAsync(request, JSON_MAX_BYTES, null, cancellationToken);
                string json = request.downloadHandler.text;
                link = Read(() => DownloadLink(json, id));
            }

            using (var request = UnityWebRequest.Get(link.AbsoluteUri))
            {
                request.timeout = 180;
                await SonolusClient.SendAsync(request, ZIP_MAX_BYTES, progress, cancellationToken);
                byte[] bytes = request.downloadHandler.data;
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".zip");
                await UniTask.RunOnThreadPool(() => File.WriteAllBytes(path, bytes), cancellationToken: cancellationToken);
                return path;
            }
        }

        /// <summary>
        /// The signed package link in the download answer
        /// (<c>{"ok":true,"data":{"chartId":761,"url":"https://…aliyuncs.com/ojskcommunity/….zip?…","expiresAt":…}}</c>),
        /// accepted only for this chart and from the site's own storage.
        /// </summary>
        internal static Uri DownloadLink(string json, long id)
        {
            JObject data = Data(json);
            if (OpenSekaiChart.Integer(data["chartId"]) == id && OpenSekaiChart.Text(data["url"]) is string url
                && SongPackageSource.TryHttps(url, out Uri uri) && uri.IsDefaultPort && uri.Host == STORAGE_HOST
                && uri.AbsolutePath.StartsWith("/ojskcommunity/", StringComparison.Ordinal))
                return uri;
            throw new InvalidDataException("下载链接无效。");
        }

        /// <summary><c>data</c> of an <c>{"ok":true,"data":{...}}</c> answer; throws with the site's message otherwise.</summary>
        internal static JObject Data(string json)
        {
            if (!(JToken.Parse(json ?? string.Empty) is JObject root)) throw new InvalidDataException("服务器返回的数据格式异常。");
            if (root["ok"]?.Type == JTokenType.Boolean && (bool)root["ok"] && root["data"] is JObject data) return data;
            string message = root["error"] is JObject error ? OpenSekaiChart.Text(error["message"]) : null;
            throw new InvalidDataException(string.IsNullOrWhiteSpace(message) ? "服务器返回的数据格式异常。" : message.Trim());
        }

        private static async UniTask<string> GetJsonAsync(string path, CancellationToken cancellationToken)
        {
            using var request = UnityWebRequest.Get(BASE_URL + path);
            request.timeout = 20;
            request.SetRequestHeader("Accept", "application/json");
            await SonolusClient.SendAsync(request, JSON_MAX_BYTES, null, cancellationToken);
            return request.downloadHandler.text;
        }

        // Parsed on a worker thread (the models are plain JSON reading), back on the caller's thread after.
        private static UniTask<T> ReadAsync<T>(Func<T> parse, CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => Read(parse), cancellationToken: cancellationToken);

        // Unreadable answers surface as the same exception the pages already show for Sonolus servers.
        private static T Read<T>(Func<T> parse)
        {
            try
            {
                return parse();
            }
            catch (Exception exception) when (exception is InvalidDataException or Newtonsoft.Json.JsonException)
            {
                Debug.LogWarning("[OpenSekai] " + exception.Message);
                throw SonolusException.InvalidResponse(exception is InvalidDataException ? exception.Message : "服务器返回的数据格式异常。");
            }
        }
    }
}
