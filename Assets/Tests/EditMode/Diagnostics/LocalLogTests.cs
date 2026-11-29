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
        public void ExpiryDeletesAllSegmentsOfOneRoundAndRecognizesLegacyLogs()
        {
            const string oldest = "20261129-110000-638900000000000000";
            const string newest = "20261129-110001-638900000000000001";
            const string segment = "ff7e011ba84042a98648746149c00bc2";
            string[] retained = { $"live-{newest}.log", $"latency-{newest}-{segment}.tsv" };
            string[] removed = { $"live-{oldest}.log", $"latency-{oldest}-{segment}.tsv.tmp",
                $"latency-{oldest}-{segment}.tsv", "live-20261128-145835.log", $"latency-20261128-145839-{segment}.tsv" };
            string[] unrelated = { "system.log", "notes.txt", "live-personal.log" };
            foreach (string name in retained.Concat(removed).Concat(unrelated))
                File.WriteAllText(Path.Combine(_root, name), "sample");
            LocalLogs.TrimRounds(_root, 1, newest);
            Assert.That(Directory.GetFiles(_root).Select(Path.GetFileName), Is.EquivalentTo(retained.Concat(unrelated)));
            LocalLogs.TrimRounds(_root, 0, null);
            Assert.That(Directory.GetFiles(_root).Select(Path.GetFileName), Is.EquivalentTo(unrelated));
        }
    }
}
