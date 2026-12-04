using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.Core
{
    /// <summary>
    /// Runs the upstream Next SEKAI test levels through <see cref="SonolusPlayRuntime"/> and compares the result
    /// with baselines the pinned upstream engine produced under sonolus.py's reference interpreter
    /// (Tools/next-sekai-baseline.ps1): level data and entity fields after preprocessing, and on sampled frames
    /// the level memory, every stage's shared memory and every draw call.
    /// </summary>
    public class NextSekaiStageGoldenTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string FIXTURE_DIRECTORY = "Tools/fixtures/next-sekai-stage";

        // Baselines are rounded to six decimals.
        private const double TOLERANCE = 2e-6;
        private const int MAX_REPORTED = 25;

        private static SonolusEngine _engine;
        private static string _engineSha1;
        private static JObject _layout;

        private static readonly string[] _levels =
        {
            "arc-test", "color-demo", "elevation-demo", "note-elevation-test", "mask-notes-test", "test", "easing-demo",
            "lane-color-demo",
        };

        private static IEnumerable<string> Levels => _levels;

        // Levels with a scripted-touch baseline (baseline-touches.json.gz, from Tools/next-sekai-baseline/touch_script.py).
        private static readonly string[] _touchLevels = { "arc-test", "color-demo", "note-elevation-test" };

        private static IEnumerable<string> TouchLevels => _touchLevels;

        [OneTimeSetUp]
        public void LoadEngine()
        {
            if (_engine != null) return;
            byte[] play = File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes"));
            using (var playStream = new MemoryStream(play))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                _engine = SonolusEngine.Load(playStream, configuration,
                    File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }

            using (var stream = SonolusEngineFile.Decompress(new MemoryStream(play)))
            using (var sha1 = SHA1.Create())
            {
                _engineSha1 = Hex(sha1.ComputeHash(stream));
            }

            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, "engine-layout.json.gz")))
            {
                _layout = SonolusEngineFile.ReadObject(stream);
            }
        }

        [Test]
        public void EngineLoadsEveryArchetype()
        {
            Assert.That(_engine.Archetypes, Has.Count.EqualTo(89));
            Assert.That(_engine.ArchetypeId("Stage"), Is.GreaterThanOrEqualTo(0));
            Assert.That(_engine.EntityDataLength, Is.EqualTo(37));
        }

        [TestCaseSource(nameof(Levels))]
        public void LevelMatchesUpstream(string level) => Compare(level, "baseline.json.gz");

        /// <summary>
        /// The same comparison with the baseline's touch script fed in (on time, late, early and missing fingers,
        /// swipes both ways, released holds), and at the end every scored note's state and EntityInput.
        /// </summary>
        [TestCaseSource(nameof(TouchLevels))]
        public void ScriptedTouchesMatchUpstream(string level) => Compare(level, "baseline-touches.json.gz");

        private static void Compare(string level, string baselineFile)
        {
            string directory = Path.Combine(FIXTURE_DIRECTORY, level);
            JObject baseline;
            using (var stream = File.OpenRead(Path.Combine(directory, baselineFile)))
            {
                baseline = SonolusEngineFile.ReadObject(stream);
            }

            Assert.That((string)baseline["engineSha1"], Is.EqualTo(_engineSha1),
                "The baseline was made with another engine build; regenerate it with Tools/next-sekai-baseline.ps1.");

            SonolusLevel sonolusLevel;
            using (var stream = File.OpenRead(Path.Combine(directory, "level-data.json.gz")))
            {
                sonolusLevel = SonolusLevel.Load(stream);
            }

            var host = new RecordingHost();
            var runtime = new SonolusPlayRuntime(_engine, sonolusLevel, host, (double)baseline["aspectRatio"]);
            var report = new Report(level);
            runtime.Prepare();

            CompareGlobals(runtime, (JObject)baseline["levelData"], "levelData", report);
            foreach (JObject entity in (JArray)baseline["entities"])
            {
                int index = (int)entity["index"];
                string archetype = (string)entity["archetype"];
                report.Equal($"entity {index} archetype", _engine.Archetypes[runtime.ArchetypeOf(index)].Name, archetype);
                CompareFields(runtime, index, archetype, "data", (JObject)entity["data"], $"entity {index} data", report);
                CompareFields(runtime, index, archetype, "shared", (JObject)entity["shared"], $"entity {index} shared", report);
            }

            double fps = (double)baseline["fps"];
            double deltaTime = 1 / fps;
            var frames = (JArray)baseline["frames"];
            int lastFrame = (int)frames[frames.Count - 1]["frame"];
            var script = new TouchScript((JArray)baseline["touches"]);
            int next = 0;
            for (int n = 0; n <= lastFrame && !report.Full; n++)
            {
                host.Draws.Clear();
                double time = n * deltaTime;
                runtime.Step(time, deltaTime, script.Frame(time, deltaTime));
                var frame = (JObject)frames[next];
                if ((int)frame["frame"] != n) continue;
                next++;
                string where = $"frame {n}";
                CompareGlobals(runtime, (JObject)frame["levelMemory"], where + " levelMemory", report);
                foreach (JObject stage in (JArray)frame["stages"])
                {
                    int index = (int)stage["index"];
                    report.Equal($"{where} stage {index} state", runtime.StateOf(index).ToString(CultureInfo.InvariantCulture),
                        ((int)stage["state"]).ToString(CultureInfo.InvariantCulture));
                    CompareFields(runtime, index, "Stage", "shared", (JObject)stage["shared"], $"{where} stage {index}", report);
                }

                if (frame["draws"] is JArray draws) CompareDraws(host.Draws, draws, where, report);
            }

            if (baseline["inputs"] is JArray inputs)
            {
                foreach (JObject entity in inputs)
                {
                    int index = (int)entity["index"];
                    string where = $"entity {index} ({_engine.Archetypes[runtime.ArchetypeOf(index)].Name})";
                    report.Equal($"{where} state", runtime.StateOf(index).ToString(CultureInfo.InvariantCulture),
                        ((int)entity["state"]).ToString(CultureInfo.InvariantCulture));
                    var values = (JArray)entity["input"];
                    for (int k = 0; k < values.Count; k++) report.Close($"{where} input[{k}]", runtime.EntityInput(index, k), (double)values[k]);
                }
            }

            report.AssertClean();
        }

        private static void CompareGlobals(SonolusPlayRuntime runtime, JObject expected, string where, Report report)
        {
            var globals = (JObject)_layout["globals"];
            foreach (var global in expected)
            {
                var info = (JObject)globals[global.Key];
                int block = (int)info["block"];
                int offset = (int)info["offset"];
                var fields = (JObject)info["fields"];
                foreach (var field in (JObject)global.Value)
                {
                    double actual = runtime.ReadGlobal(block, offset + (int)fields[field.Key]);
                    report.Close($"{where} {global.Key}.{field.Key}", actual, (double)field.Value);
                }
            }
        }

        private static void CompareFields(SonolusPlayRuntime runtime, int entity, string archetype, string storage,
            JObject expected, string where, Report report)
        {
            var offsets = (JObject)_layout["archetypes"][archetype]?[storage];
            foreach (var field in expected)
            {
                int offset = (int)offsets[field.Key];
                double actual = storage == "data" ? runtime.EntityData(entity, offset) : runtime.EntitySharedMemory(entity, offset);
                report.Close($"{where} {field.Key}", actual, (double)field.Value);
            }
        }

        private static void CompareDraws(List<double[]> actual, JArray expected, string where, Report report)
        {
            report.Equal($"{where} draw count", actual.Count.ToString(CultureInfo.InvariantCulture),
                expected.Count.ToString(CultureInfo.InvariantCulture));
            int count = Math.Min(actual.Count, expected.Count);
            for (int i = 0; i < count && !report.Full; i++)
            {
                var draw = actual[i];
                var row = (JArray)expected[i];
                report.Equal($"{where} draw {i} sprite", _engine.SpriteNames[(int)draw[0]], (string)row[0]);
                for (int k = 1; k < row.Count; k++) report.Close($"{where} draw {i} [{k}]", draw[k], (double)row[k]);
            }
        }

        private static string Hex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }

        /// <summary>
        /// Feeds a baseline's touch script the way Tools/next-sekai-baseline/sonolus_play.py does: each touch is a
        /// polyline of (time, x, y), live from its first point until the frame that reaches its last, in script order.
        /// </summary>
        private sealed class TouchScript
        {
            private readonly List<(int Id, double[][] Path)> _touches = new List<(int, double[][])>();
            private readonly List<SonolusTouch> _frame = new List<SonolusTouch>();
            private readonly Dictionary<int, (double X, double Y)> _last = new Dictionary<int, (double, double)>();
            private readonly HashSet<int> _ended = new HashSet<int>();

            public TouchScript(JArray script)
            {
                if (script == null) return;
                foreach (JObject touch in script)
                {
                    var path = ((JArray)touch["path"]).Select(p => p.Select(v => (double)v).ToArray()).ToArray();
                    _touches.Add(((int)touch["id"], path));
                }
            }

            public ReadOnlySpan<SonolusTouch> Frame(double time, double deltaTime)
            {
                _frame.Clear();
                foreach (var (id, path) in _touches)
                {
                    double start = path[0][0];
                    double end = path[path.Length - 1][0];
                    if (start > time || _ended.Contains(id)) continue;
                    var (x, y) = Position(path, time);
                    bool started = !_last.ContainsKey(id);
                    bool ended = time >= end;
                    var (lastX, lastY) = started ? (x, y) : _last[id];
                    double dx = x - lastX;
                    double dy = y - lastY;
                    double vx = deltaTime > 0 ? dx / deltaTime : 0.0;
                    double vy = deltaTime > 0 ? dy / deltaTime : 0.0;
                    var (startX, startY) = Position(path, start);
                    _frame.Add(new SonolusTouch
                    {
                        Id = id, Started = started, Ended = ended, Time = Math.Min(time, end), StartTime = start,
                        X = x, Y = y, StartX = startX, StartY = startY, DeltaX = dx, DeltaY = dy,
                        VelocityX = vx, VelocityY = vy, Speed = Math.Sqrt(vx * vx + vy * vy), Angle = Math.Atan2(vy, vx),
                    });
                    _last[id] = (x, y);
                    if (ended) _ended.Add(id);
                }

                return _frame.ToArray();
            }

            private static (double X, double Y) Position(double[][] path, double time)
            {
                if (time <= path[0][0]) return (path[0][1], path[0][2]);
                for (int i = 1; i < path.Length; i++)
                {
                    if (time > path[i][0]) continue;
                    double t0 = path[i - 1][0];
                    double t1 = path[i][0];
                    double u = t1 == t0 ? 0.0 : (time - t0) / (t1 - t0);
                    return (path[i - 1][1] + (path[i][1] - path[i - 1][1]) * u, path[i - 1][2] + (path[i][2] - path[i - 1][2]) * u);
                }

                var last = path[path.Length - 1];
                return (last[1], last[2]);
            }
        }

        private sealed class RecordingHost : NullSonolusPlayHost
        {
            public readonly List<double[]> Draws = new List<double[]>();

            public override void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3,
                double x4, double y4, double z, double alpha)
            {
                Draws.Add(new double[] { spriteId, x1, y1, x2, y2, x3, y3, x4, y4, z, alpha });
            }
        }

        private sealed class Report
        {
            private readonly string _level;
            private readonly List<string> _mismatches = new List<string>();
            private int _total;

            public Report(string level)
            {
                _level = level;
            }

            public bool Full => _mismatches.Count >= MAX_REPORTED;

            public void Close(string what, double actual, double expected)
            {
                if (double.IsNaN(expected) ? double.IsNaN(actual) : Math.Abs(actual - expected) <= TOLERANCE + Math.Abs(expected) * 1e-12)
                {
                    return;
                }

                if (!double.IsNaN(expected) && double.IsInfinity(expected) && actual == expected) return;
                Add($"{what}: {actual.ToString("R", CultureInfo.InvariantCulture)}, expected {expected.ToString("R", CultureInfo.InvariantCulture)}");
            }

            public void Equal(string what, string actual, string expected)
            {
                if (actual != expected) Add($"{what}: {actual}, expected {expected}");
            }

            private void Add(string mismatch)
            {
                _total++;
                if (_mismatches.Count < MAX_REPORTED) _mismatches.Add(mismatch);
            }

            public void AssertClean()
            {
                if (_total == 0) return;
                Assert.Fail($"{_level}: {_total} mismatches (stopped at {MAX_REPORTED}):\n" + string.Join("\n", _mismatches));
            }
        }
    }
}
