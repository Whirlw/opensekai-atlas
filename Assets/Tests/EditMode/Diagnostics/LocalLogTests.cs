using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenSekai.Shared.Diagnostics;
using UnityEngine;

namespace EditMode.Diagnostics
{
    public sealed class LocalLogTests
    {
        private string _root;
        private string SystemPath => Path.Combine(_root, "system.log");

        [SetUp]
        public void SetUp() => _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "OpenSekai-Logs-" + Guid.NewGuid().ToString("N"))).FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        [Test]
        public void SystemQuotaCountsPhysicalLinesAndSurvivesRestartAndClear()
        {
            var log = new SystemLogFile(SystemPath, 4);
            log.Receive("old", null, LogType.Log);
            log.Receive("problem\r\ncontext", "frame1\nframe2", LogType.Exception);
            log.Receive("[TL][Judge] note", null, LogType.Log);
            log.Receive("[PerfHud] fps=60", null, LogType.Log);
            log.Flush();
            string[] lines = File.ReadAllLines(SystemPath);
            Assert.That(lines.Length, Is.EqualTo(4));
            StringAssert.Contains("[Exception] problem", lines[0]);
            Assert.That(lines.Skip(1), Is.EqualTo(new[] { "context", "frame1", "frame2" }));
            log.SetLimit(2);
            Assert.That(File.ReadAllLines(SystemPath), Is.EqualTo(new[] { "frame1", "frame2" }));
            var restarted = new SystemLogFile(SystemPath, 1);
            Assert.That(File.ReadAllLines(SystemPath), Is.EqualTo(new[] { "frame2" }));
            Assert.That(restarted.Size(), Is.EqualTo(new FileInfo(SystemPath).Length));
            restarted.Clear();
            Assert.That(restarted.Size(), Is.Zero);
            Assert.That(File.Exists(SystemPath), Is.False);
            restarted.Receive("fresh", null, LogType.Warning);
            restarted.Flush();
            Assert.That(File.ReadAllLines(SystemPath).Single(), Does.EndWith("fresh"));
        }

        [Test]
        public void BackgroundMessagesAndFlushShareAnExactQuota()
        {
            var log = new SystemLogFile(SystemPath, 25);
            Parallel.For(0, 400, i =>
            {
                log.Receive(i.ToString(), null, LogType.Log);
                if (i % 11 == 0) log.Flush();
            });
            log.Flush();
            var lines = File.ReadAllLines(SystemPath);
            Assert.That(lines.Length, Is.EqualTo(25));
            Assert.That(lines.Distinct().Count(), Is.EqualTo(25));
        }

        [Test]
        public void ThePeriodicWriteAppendsAndStartsOverOnlyAQuarterPastTheQuota()
        {
            var log = new SystemLogFile(SystemPath, 8);
            void Receive(int from, int count)
            {
                for (int i = from; i < from + count; i++) log.Receive("line " + i, null, LogType.Log);
            }
            Receive(0, 3);
            log.Append();
            Assert.That(File.ReadAllLines(SystemPath), Has.Length.EqualTo(3));
            Receive(3, 6);
            log.Append();
            // Nine lines: one past the quota of eight is appended, not rewritten (R-B-g7).
            string[] appended = File.ReadAllLines(SystemPath);
            Assert.That(appended, Has.Length.EqualTo(9));
            StringAssert.EndsWith("line 0", appended[0]);
            Receive(9, 2);
            log.Append();
            string[] rewritten = File.ReadAllLines(SystemPath);
            Assert.That(rewritten, Has.Length.EqualTo(8));
            StringAssert.EndsWith("line 3", rewritten[0]);
            StringAssert.EndsWith("line 10", rewritten[7]);
            Receive(11, 1);
            log.Append();
            Assert.That(File.ReadAllLines(SystemPath), Has.Length.EqualTo(9));
            // Reading the log trims it to the quota exactly.
            Assert.That(log.Size(), Is.EqualTo(new FileInfo(SystemPath).Length));
            Assert.That(File.ReadAllLines(SystemPath), Has.Length.EqualTo(8));
        }

        [Test]
        public void ExpiryDeletesAllSegmentsOfOneRoundAndRecognizesLegacyLogs()
        {
            const string OLDEST = "20261129-110000-638900000000000000";
            const string NEWEST = "20261129-110001-638900000000000001";
            const string SEGMENT = "ff7e011ba84042a98648746149c00bc2";
            string[] retained = { $"live-{NEWEST}.log", $"latency-{NEWEST}-{SEGMENT}.tsv" };
            string[] removed = { $"live-{OLDEST}.log", $"latency-{OLDEST}-{SEGMENT}.tsv.tmp",
                $"latency-{OLDEST}-{SEGMENT}.tsv", "live-20261128-145835.log", $"latency-20261128-145839-{SEGMENT}.tsv" };
            string[] unrelated = { "system.log", "notes.txt", "live-personal.log" };
            foreach (string name in retained.Concat(removed).Concat(unrelated))
                File.WriteAllText(Path.Combine(_root, name), "sample");
            LocalLogs.TrimRounds(_root, 1, NEWEST);
            Assert.That(Directory.GetFiles(_root).Select(Path.GetFileName), Is.EquivalentTo(retained.Concat(unrelated)));
            LocalLogs.TrimRounds(_root, 0, null);
            Assert.That(Directory.GetFiles(_root).Select(Path.GetFileName), Is.EquivalentTo(unrelated));
        }

        [Test]
        public void RoundsAreListedNewestFirstWithTheirSongAndExportAllTheirFiles()
        {
            string older = "20261129-110000-638900000000000000";
            string newer = "20261129-110530-638900000000000001";
            string segment = "ff7e011ba84042a98648746149c00bc2";
            File.WriteAllText(Path.Combine(_root, $"live-{older}.log"), "# Open Sekai Atlas live trace 1.0 editor\n# song=Aurora Line\n[TL][Judge] a\n");
            File.WriteAllText(Path.Combine(_root, $"latency-{older}-{segment}.tsv"), "rows");
            // Written before titles were recorded.
            File.WriteAllText(Path.Combine(_root, $"live-{newer}.log"), "# Open Sekai Atlas live trace 1.0 editor\n[TL][Judge] b\n");
            File.WriteAllText(Path.Combine(_root, "system.log"), "not a round");

            var rounds = LocalLogs.ListRounds(_root);
            Assert.That(rounds.Select(round => round.Id), Is.EqualTo(new[] { newer, older }));
            Assert.That(rounds[0].Song, Is.Null);
            Assert.That(rounds[0].StartedAt, Is.EqualTo(new DateTime(2026, 11, 29, 11, 5, 30)));
            Assert.That(rounds[1].Song, Is.EqualTo("Aurora Line"));
            Assert.That(rounds[1].Bytes, Is.EqualTo(new FileInfo(Path.Combine(_root, $"live-{older}.log")).Length + 4));

            string output = Directory.CreateDirectory(Path.Combine(_root, "out")).FullName;
            string archive = LocalLogs.WriteRoundArchive(_root, older, output);
            Assert.That(Path.GetFileName(archive), Is.EqualTo("OpenSekai-play-log-20261129-110000.zip"));
            using (var zip = System.IO.Compression.ZipFile.OpenRead(archive))
            {
                Assert.That(zip.Entries.Select(entry => entry.Name),
                    Is.EquivalentTo(new[] { $"live-{older}.log", $"latency-{older}-{segment}.tsv" }));
            }
            Assert.That(() => LocalLogs.WriteRoundArchive(_root, "20200101-000000", output), Throws.InstanceOf<FileNotFoundException>());
        }
    }
}
