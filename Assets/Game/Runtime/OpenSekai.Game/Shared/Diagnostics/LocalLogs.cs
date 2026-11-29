using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using OpenSekai.Shared.Storage;
using UnityEngine;

namespace OpenSekai.Shared.Diagnostics
{
    // Unity calls the threaded log callback on the emitting thread. Only queue lines there.
    internal sealed class SystemLogFile
    {
        private readonly object _gate = new object();
        private readonly object _disk = new object();
        private readonly string _path;
        private readonly Queue<string> _lines = new Queue<string>();
        private int _limit;
        private bool _dirty;

        internal SystemLogFile(string path, int limit)
        {
            _path = path;
            _limit = limit;
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path)) AddLine(line);
            Flush();
        }

        internal void Receive(string message, string stack, LogType type)
        {
            if (message == null || message.StartsWith("[TL][", StringComparison.Ordinal)
                || message.StartsWith("[PerfHud]", StringComparison.Ordinal)
                || (type == LogType.Log && message.StartsWith("[LatencyCapture]", StringComparison.Ordinal))) return;

            lock (_gate)
            {
                AddText($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{type}] {message}");
                if (type != LogType.Log && !string.IsNullOrEmpty(stack)) AddText(stack);
                _dirty = true;
            }
        }

        private void AddText(string text)
        {
            using var reader = new StringReader(text);
            string line;
            while ((line = reader.ReadLine()) != null) AddLine(line);
        }

        private void AddLine(string line)
        {
            _lines.Enqueue(line);
            if (_lines.Count > _limit)
            {
                _lines.Dequeue();
                _dirty = true;
            }
        }

        internal void SetLimit(int value)
        {
            lock (_gate)
            {
                _limit = value;
                while (_lines.Count > value)
                {
                    _lines.Dequeue();
                    _dirty = true;
                }
            }
            Flush();
        }

        internal void Flush()
        {
            lock (_disk)
            {
                string[] snapshot;
                lock (_gate)
                {
                    if (!_dirty) return;
                    snapshot = _lines.ToArray();
                    _dirty = false;
                }
                try { AtomicFile.Write(_path, temp => File.WriteAllLines(temp, snapshot)); }
                catch
                {
                    lock (_gate) _dirty = true;
                    throw;
                }
            }
        }

        internal long Size()
        {
            lock (_disk)
            {
                Flush();
                return File.Exists(_path) ? new FileInfo(_path).Length : 0;
            }
        }

        /// <summary>Hands the file to <paramref name="read"/> with everything queued so far written to it.</summary>
        internal void Read(Action<string> read)
        {
            lock (_disk)
            {
                Flush();
                if (!File.Exists(_path)) throw new FileNotFoundException("系统日志是空的。");
                read(_path);
            }
        }

        internal void Clear()
        {
            lock (_disk)
            {
                lock (_gate)
                {
                    if (File.Exists(_path)) File.Delete(_path);
                    _lines.Clear();
                    _dirty = false;
                }
            }
        }
    }

    /// <summary>One round's play logs: its trace file and the latency captures taken during it.</summary>
    public readonly struct PlayLogRound
    {
        internal PlayLogRound(string id, DateTime startedAt, string song, long bytes)
        {
            Id = id;
            StartedAt = startedAt;
            Song = song;
            Bytes = bytes;
        }

        /// <summary>What the round's files share in their names.</summary>
        public string Id { get; }

        /// <summary>Local time the round started, from the file name.</summary>
        public DateTime StartedAt { get; }

        /// <summary>The song's title; null for logs written before titles were recorded.</summary>
        public string Song { get; }

        public long Bytes { get; }
    }

    public static class LocalLogs
    {
        /// <summary>Starts the line of a trace file that names the round's song.</summary>
        internal const string SONG_HEADER = "# song=";

        private const string LinesKey = "diagnostics.system.lines";
        private const string RoundsKey = "diagnostics.play.rounds";
        public const int MaxLines = 100000;
        public const int MaxRounds = 1000;
        public static int LineLimit => Mathf.Clamp(PlayerPrefs.GetInt(LinesKey, 2000), 1, MaxLines);
        public static int RoundLimit => Mathf.Clamp(PlayerPrefs.GetInt(RoundsKey, 10), 1, MaxRounds);

        private static SystemLogFile _system;
        private static Timer _timer;
#if UNITY_EDITOR
        private static string _editorTestDirectory;
        private static readonly bool HeadlessTests = Array.Exists(Environment.GetCommandLineArgs(),
            a => string.Equals(a, "-runTests", StringComparison.OrdinalIgnoreCase));
#endif
        internal static string DirectoryPath
        {
            get
            {
#if UNITY_EDITOR
                // Tests and edit-time tools must never expire the editor player's logs.
                if (!Application.isPlaying || HeadlessTests)
                    return _editorTestDirectory ??= Path.GetFullPath(Path.Combine("Temp", "LocalLogTests", Guid.NewGuid().ToString("N")));
#endif
                return Path.Combine(Application.persistentDataPath, "logs");
            }
        }

        private static SystemLogFile SystemFile => _system ??= new SystemLogFile(Path.Combine(DirectoryPath, "system.log"), LineLimit);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Start()
        {
            Stop();
            try
            {
                var file = SystemFile;
                Application.logMessageReceivedThreaded += file.Receive;
                _timer = new Timer(_ => TryFlush(file), null, 500, 500);
                Application.quitting += Stop;
                TrimRounds(DirectoryPath, RoundLimit, null);
            }
            catch (Exception e) when (IsStorageError(e))
            {
                Debug.LogWarning("本地日志初始化失败：" + e.Message);
            }
        }

        internal static bool IsStorageError(Exception e) => e is IOException || e is UnauthorizedAccessException;

        private static void TryFlush(SystemLogFile file)
        {
            try { file?.Flush(); }
            catch (Exception e) when (IsStorageError(e)) { /* Dirty lines are retried on the next flush. */ }
        }

        internal static void FlushSystem() => TryFlush(_system);

        private static void Stop()
        {
            Application.quitting -= Stop;
            if (_system != null) Application.logMessageReceivedThreaded -= _system.Receive;
            _timer?.Dispose();
            _timer = null;
            FlushSystem();
            _system = null;
        }

        public static void SetLineLimit(int value)
        {
            value = Mathf.Clamp(value, 1, MaxLines);
            SystemFile.SetLimit(value);
            PlayerPrefs.SetInt(LinesKey, value);
            PlayerPrefs.Save();
        }

        public static long SystemBytes => SystemFile.Size();
        public static void ClearSystem() => SystemFile.Clear();

        /// <summary>Writes the system log as a zip into <paramref name="directory"/> and returns the file.</summary>
        public static string WriteSystemArchive(string directory)
        {
            string archive = Path.Combine(directory, "OpenSekai-system-log-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".zip");
            SystemFile.Read(path => WriteArchive(archive, new[] { path }));
            return archive;
        }

        // Old files lack a round ID. Each old standalone capture counts as one historical entry.
        private static readonly Regex PlayName = new Regex(
            @"^(?:live-(?<id>[0-9]{8}-[0-9]{6}(?:-[0-9]+)?)\.log|latency-(?<id>[0-9]{8}-[0-9]{6}(?:-[0-9]+)?)-(?<segment>[a-f0-9]{32})\.tsv(?:\.tmp)?)$");
        internal static readonly object PlayGate = new object();

        private static IEnumerable<IGrouping<string, FileInfo>> Groups(string directory)
        {
            if (!Directory.Exists(directory)) return Enumerable.Empty<IGrouping<string, FileInfo>>();
            return new DirectoryInfo(directory).EnumerateFiles()
                .Select(file => (file, match: PlayName.Match(file.Name)))
                .Where(item => item.match.Success)
                .GroupBy(item =>
                {
                    string id = item.match.Groups["id"].Value;
                    // Original latency filenames had only a timestamp and a random segment ID.
                    return id.Length == 15 && item.match.Groups["segment"].Success
                        ? id + "-" + item.match.Groups["segment"].Value : id;
                }, item => item.file);
        }

        /// <summary>Newest round first, after the one being played.</summary>
        private static IEnumerable<IGrouping<string, FileInfo>> Ordered(string directory, string activeId)
        {
            return Groups(directory).OrderByDescending(g => g.Key == activeId)
                .ThenByDescending(g => g.Key.Substring(0, 15), StringComparer.Ordinal)
                .ThenByDescending(g => g.Key.Length > 16 && long.TryParse(g.Key.Substring(16), out var suffix) ? suffix : 0);
        }

        internal static void TrimRounds(string directory, int keep, string activeId)
        {
            lock (PlayGate)
            {
                var groups = Ordered(directory, activeId).Skip(keep).ToArray();
                foreach (var group in groups)
                    foreach (FileInfo file in group) file.Delete();
            }
        }

        /// <summary>The rounds that have play logs, newest first.</summary>
        public static IReadOnlyList<PlayLogRound> ListRounds() => ListRounds(DirectoryPath);

        internal static IReadOnlyList<PlayLogRound> ListRounds(string directory)
        {
            lock (PlayGate)
            {
                return Ordered(directory, null).Select(group =>
                {
                    DateTime.TryParseExact(group.Key.Substring(0, 15), "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out DateTime startedAt);
                    FileInfo trace = group.FirstOrDefault(file => file.Extension == ".log");
                    return new PlayLogRound(group.Key, startedAt, trace == null ? null : ReadSong(trace.FullName), group.Sum(file => file.Length));
                }).ToArray();
            }
        }

        // The title is one of the first lines; the round being played still has the file open for writing.
        private static string ReadSong(string trace)
        {
            using var stream = new FileStream(trace, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            for (int i = 0; i < 4; i++)
            {
                string line = reader.ReadLine();
                if (line == null) break;
                if (line.StartsWith(SONG_HEADER, StringComparison.Ordinal))
                {
                    string song = line.Substring(SONG_HEADER.Length).Trim();
                    return song.Length == 0 ? null : song;
                }
            }
            return null;
        }

        /// <summary>Writes every file of one round as a zip into <paramref name="directory"/> and returns the file.</summary>
        public static string WriteRoundArchive(string id, string directory) => WriteRoundArchive(DirectoryPath, id, directory);

        internal static string WriteRoundArchive(string source, string id, string directory)
        {
            lock (PlayGate)
            {
                var group = Groups(source).FirstOrDefault(g => g.Key == id)
                    ?? throw new FileNotFoundException("这一局的日志已经被清理。");
                if (id == LiveTrace.RoundId) LiveTrace.Flush();
                string archive = Path.Combine(directory, "OpenSekai-play-log-" + id.Substring(0, 15) + ".zip");
                WriteArchive(archive, group.Select(file => file.FullName));
                return archive;
            }
        }

        private static void WriteArchive(string archive, IEnumerable<string> files)
        {
            using var zip = new ZipArchive(new FileStream(archive, FileMode.Create), ZipArchiveMode.Create);
            foreach (string file in files)
            {
                using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using Stream output = zip.CreateEntry(Path.GetFileName(file), System.IO.Compression.CompressionLevel.Optimal).Open();
                input.CopyTo(output);
            }
        }

        public static long PlayBytes
        {
            get
            {
                lock (PlayGate) return Groups(DirectoryPath).SelectMany(g => g).Sum(f => f.Length);
            }
        }

        public static void SetRoundLimit(int value)
        {
            value = Mathf.Clamp(value, 1, MaxRounds);
            TrimRounds(DirectoryPath, value, LiveTrace.RoundId);
            PlayerPrefs.SetInt(RoundsKey, value);
            PlayerPrefs.Save();
        }

        public static void ClearPlay()
        {
            LiveTrace.Shutdown();
            LiveTrace.ClearBuffer();
            TrimRounds(DirectoryPath, 0, null);
        }
    }
}
