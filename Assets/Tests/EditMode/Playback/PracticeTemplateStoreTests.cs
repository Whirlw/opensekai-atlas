using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using OpenSekai.Shared.Playback;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.EditMode.Playback
{
    public sealed class PracticeTemplateStoreTests
    {
        private string _directory;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "opensekai-practice-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "templates.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void DeletingAClipKeepsTheOthersAndAnUnknownIdChangesNothing()
        {
            var path = Path.Combine(_directory, "clips.json");
            var store = new PracticeClipStore(path);
            var template = new PracticeTemplate("热身", new[] { PracticeStep.Play(1f) });
            store.Save(new PracticeClip { Id = "a", Song = "练习曲", ChartKey = "chart", From = 0, To = 3, Template = template });
            store.Save(new PracticeClip { Id = "b", Song = "练习曲", ChartKey = "chart", From = 4, Template = template });
            store.Delete("a");
            Assert.That(store.Load().Select(c => c.Id), Is.EqualTo(new[] { "b" }));
            string saved = File.ReadAllText(path);
            store.Delete("missing");
            Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
            new PracticeClipStore(Path.Combine(_directory, "none.json")).Delete("a");
            Assert.That(File.Exists(Path.Combine(_directory, "none.json")), Is.False);
        }

        [Test]
        public void ABadClipIsLeftOutAndTheRestCanStillBeSaved()
        {
            string path = Path.Combine(_directory, "clips.json");
            var store = new PracticeClipStore(path);
            var template = new PracticeTemplate("热身", new[] { PracticeStep.Play(1f) });
            store.Save(new PracticeClip { Id = "a", Song = "练习曲", ChartKey = "chart", From = 0, Template = template });
            File.WriteAllText(path, File.ReadAllText(path).TrimEnd().TrimEnd(']') + ",{\"Id\":\"\",\"ChartKey\":\"chart\"},null]");
            LogAssert.Expect(LogType.Warning, new Regex("Left out 2 unreadable"));
            Assert.That(store.Load().Select(c => c.Id), Is.EqualTo(new[] { "a" }));

            LogAssert.Expect(LogType.Warning, new Regex("Left out 2 unreadable"));
            store.Save(new PracticeClip { Id = "b", Song = "练习曲", ChartKey = "chart", From = 4, Template = template });
            Assert.That(store.Load().Select(c => c.Id), Is.EqualTo(new[] { "a", "b" }), "saved, and read without warnings now");
            Assert.That(File.ReadAllText(path + ".bad"), Does.Contain("null]"), "the file as it was is kept beside it");

            File.WriteAllText(path, "{}");
            Assert.Throws<JsonSerializationException>(() => store.Load(), "a file that is no list still fails");
        }

        [Test]
        public void ClipsKeepIndependentRangesAndTemplateSnapshotsOnTheSameChart()
        {
            var store = new PracticeClipStore(Path.Combine(_directory, "clips.json"));
            var template = new PracticeTemplate("热身", new[] { PracticeStep.Play(0.75f) });
            var first = new PracticeClip { Id = "a", Song = "练习曲", ChartKey = "chart", From = -1, To = 3, Template = template };
            store.Save(first);
            store.Save(new PracticeClip { Id = "b", Song = first.Song, ChartKey = first.ChartKey, From = 4, Template = template });
            first.To = 2;
            store.Save(first);
            var clips = store.Load();
            Assert.That(clips.Select(c => c.To), Is.EqualTo(new double?[] { 2, null }));
            Assert.That(clips[1].Template.Steps[0].Speed, Is.EqualTo(0.75f));
        }

        [Test]
        public void FreshStoreReadsTheSameSpeedsAndRestsInOrder()
        {
            var store = new PracticeTemplateStore(_path);
            Assert.That(store.Load(), Is.Empty);
            var template = new PracticeTemplate("低速/热身", new[] { PracticeStep.Play(0.5f),
                PracticeStep.Rest(2), PracticeStep.Play(0.713f), PracticeStep.Rest(2.5) });
            store.Save(template);

            var saved = new PracticeTemplateStore(_path).Load().Single();
            Assert.That(saved.Name, Is.EqualTo("低速/热身"));
            Assert.That(saved.Steps.Select(step => step.Kind), Is.EqualTo(new[] { PracticeStepKind.Play,
                PracticeStepKind.Rest, PracticeStepKind.Play, PracticeStepKind.Rest }));
            Assert.That(saved.Steps[0].Speed, Is.EqualTo(0.5f));
            Assert.That(saved.Steps[1].RestSeconds, Is.EqualTo(2));
            Assert.That(saved.Steps[2].Speed, Is.EqualTo(0.713f));
            Assert.That(saved.Steps[3].RestSeconds, Is.EqualTo(2.5));
        }

        [Test]
        public void ReplacingOneTemplateDoesNotChangeOthersOrPriorSnapshots()
        {
            var store = new PracticeTemplateStore(_path);
            store.Save(new PracticeTemplate("slow", new[] { PracticeStep.Play(0.5f) }));
            store.Save(new PracticeTemplate("fast", new[] { PracticeStep.Play(2) }));
            var before = store.Load();
            store.Save(new PracticeTemplate(" slow ", new[] { PracticeStep.Play(0.625f) }));
            var after = store.Load();
            Assert.That(after.Select(t => t.Name), Is.EqualTo(new[] { "slow", "fast" }));
            Assert.That(before[0].Steps[0].Speed, Is.EqualTo(0.5f));
            Assert.That(after[0].Steps[0].Speed, Is.EqualTo(0.625f));
            Assert.That(after[1].Steps[0].Speed, Is.EqualTo(2));
        }

        [TestCase("unreadable")]
        [TestCase("null")]
        [TestCase("[null]")]
        [TestCase("[{\"name\":\"a\",\"steps\":[]}]")]
        [TestCase("[{\"name\":\"a\",\"steps\":[{\"speed\":1}]}]")]
        [TestCase("[{\"name\":\"a\",\"steps\":[{\"kind\":\"Play\",\"speed\":4000}]}]")]
        [TestCase("[{\"name\":\"a\",\"steps\":[{\"kind\":\"Play\",\"speed\":1}]},{\"name\":\"a\",\"steps\":[{\"kind\":\"Play\",\"speed\":2}]}]")]
        public void SavingDoesNotOverwriteAnUnreadableOrInvalidLibrary(string original)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path, original);
            var store = new PracticeTemplateStore(_path);
            Assert.Catch(() => store.Save(new PracticeTemplate("new", new[] { PracticeStep.Play(1) })));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void IndependentWritersPreserveEachOthersTemplates()
        {
            Parallel.For(0, 12, i => new PracticeTemplateStore(_path).Save(
                new PracticeTemplate("set" + i, new[] { PracticeStep.Play(1) })));
            Assert.That(new PracticeTemplateStore(_path).Load().Select(t => t.Name),
                Is.EquivalentTo(Enumerable.Range(0, 12).Select(i => "set" + i)));
        }

        [Test]
        public void DeletingATemplateKeepsTheOthersAndAnUnknownNameChangesNothing()
        {
            var store = new PracticeTemplateStore(_path);
            store.Save(new PracticeTemplate("热身", new[] { PracticeStep.Play(0.5f) }));
            store.Save(new PracticeTemplate("冲刺", new[] { PracticeStep.Play(1f) }));
            store.Delete("没有这个");
            Assert.That(store.Load().Count, Is.EqualTo(2));
            store.Delete("热身");
            Assert.That(new PracticeTemplateStore(_path).Load().Select(t => t.Name), Is.EqualTo(new[] { "冲刺" }));
        }
    }
}
