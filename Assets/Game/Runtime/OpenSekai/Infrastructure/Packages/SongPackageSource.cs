using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Packages;
using OpenSekai.Shared.Storage;

namespace OpenSekai.Infrastructure.Packages
{
    public sealed class SongPackageSource
    {
        internal const string WEB_FILE_NAME = "web-source.json";

        public string PageUrl { get; }
        public string DownloadUrl { get; }
        public string SonolusServerUrl { get; }
        public string SonolusLevelUrl { get; }
        internal string SonolusLevelName { get; }

        /// <summary>The publisher's version of the chart when it was downloaded (opensekai.com's <c>revision</c>); 0 when unknown.</summary>
        internal int Revision { get; private set; }
        internal bool IsWeb => PageUrl != null || DownloadUrl != null;

        private SongPackageSource(string pageUrl, string downloadUrl, SonolusServerAddress server, string name)
        {
            PageUrl = pageUrl;
            DownloadUrl = downloadUrl;
            SonolusServerUrl = server?.BaseUrl;
            SonolusLevelUrl = server?.LevelPage(name);
            SonolusLevelName = name;
        }

        internal static bool TryHttps(string value, out Uri uri)
        {
            uri = null;
            return !string.IsNullOrEmpty(value) && !value.Any(char.IsControl) && !value.Contains("\\")
                && Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps
                && uri.Host.Length > 0 && uri.UserInfo.Length == 0;
        }

        internal static SongPackageSource FromWeb(string pageUrl, string downloadUrl)
        {
            string page = TryHttps(pageUrl, out _) ? pageUrl : null;
            string download = TryHttps(downloadUrl, out _) ? downloadUrl : null;
            return page != null || download != null ? new SongPackageSource(page, download, null, null) : null;
        }

        /// <summary>The same web source, recording the publisher's version of what was downloaded.</summary>
        internal SongPackageSource WithRevision(int revision)
        {
            var copy = (SongPackageSource)MemberwiseClone();
            copy.Revision = Math.Max(0, revision);
            return copy;
        }

        /// <summary>The version recorded with a web download, or 0 when none was (a download from the website).</summary>
        internal static int ReadRevision(SongPackage package)
        {
            JToken revision = package == null ? null : ReadRecord(package, WEB_FILE_NAME)?["revision"];
            return revision?.Type == JTokenType.Integer && (long)revision is > 0 and <= int.MaxValue ? (int)(long)revision : 0;
        }

        internal static SongPackageSource FromSonolus(string serverUrl, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." || name.Any(char.IsControl)
                || !SonolusServerAddress.TryParse(serverUrl, out var server, out var level, out _)
                || level != null) return null;
            return new SongPackageSource(null, null, server, name);
        }

        public static SongPackageSource Read(SongPackage package)
        {
            if (package == null) return null;
            var web = ReadTopLevelText(package, WEB_FILE_NAME, "pageUrl", "downloadUrl");
            SongPackageSource source = FromWeb(web[0], web[1]);
            if (source != null) return source;

            var sonolus = ReadTopLevelText(package, SonolusLevelInstaller.SOURCE_FILE_NAME, "server", "name");
            return FromSonolus(sonolus[0], sonolus[1]);
        }

        /// <summary>
        /// Reads only the named top-level string fields and stops once all are found. The library scan
        /// and the v3→v4 snapshot upgrade call this for every package, and sonolus-source.json carries
        /// the server's whole details record after server and name (R-C-g10).
        /// </summary>
        private static string[] ReadTopLevelText(SongPackage package, string fileName, params string[] fields)
        {
            var values = new string[fields.Length];
            string path = Path.Combine(package.RootDirectory, fileName);
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > 16 * 1024 * 1024) return values;
                SongPackageStorage.RejectReparsePoint(path);
                // JsonReader.CloseInput is true by default, so disposing the reader closed the file already;
                // the stream has its own using so that no longer rests on a default.
                using var text = new StreamReader(path);
                using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
                if (!reader.Read() || reader.TokenType != JsonToken.StartObject) return values;
                int found = 0;
                while (found < fields.Length && reader.Read() && reader.TokenType == JsonToken.PropertyName)
                {
                    int index = Array.IndexOf(fields, (string)reader.Value);
                    if (!reader.Read()) break;
                    if (index >= 0 && values[index] == null && reader.TokenType == JsonToken.String)
                    {
                        values[index] = (string)reader.Value;
                        found++;
                    }
                    else reader.Skip();
                }
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                Unreadable(path, exception);
                return new string[fields.Length];
            }
            return values;
        }

        internal static SonolusLevel ReadSavedLevel(SongPackage package)
        {
            var details = ReadRecord(package, SonolusLevelInstaller.SOURCE_FILE_NAME)?["details"] as JObject;
            return SonolusLevel.From(details?["item"]);
        }

        private static JObject ReadRecord(SongPackage package, string fileName)
        {
            string path = Path.Combine(package.RootDirectory, fileName);
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > 16 * 1024 * 1024) return null;
                SongPackageStorage.RejectReparsePoint(path);
                return JObject.Parse(File.ReadAllText(path));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                Unreadable(path, exception);
                return null;
            }
        }

        // A damaged source file reads as "no source" (a chart that loses its Ranked label among others);
        // say so in the log instead of nowhere (X-C9).
        private static void Unreadable(string path, Exception exception) =>
            UnityEngine.Debug.LogWarning("[SongPackageSource] 无法读取来源记录 " + path + "：" + exception.Message);

        internal void WriteWeb(string directory)
        {
            var record = new JObject { ["pageUrl"] = PageUrl, ["downloadUrl"] = DownloadUrl };
            if (Revision > 0) record["revision"] = Revision;
            string path = Path.Combine(directory, WEB_FILE_NAME);
            SongPackageStorage.RejectReparsePoint(path);
            AtomicFile.WriteAllText(path, record.ToString(Formatting.Indented));
        }
    }
}
