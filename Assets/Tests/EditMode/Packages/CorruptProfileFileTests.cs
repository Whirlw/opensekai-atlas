using System;
using System.IO;
using NUnit.Framework;
using OpenSekai.App.Library;

namespace OpenSekai.Tests.EditMode.Packages
{
    /// <summary>
    /// A 段位 or achievement file that no longer decodes is set aside and read as empty. Before, every
    /// settlement read both files before writing the history, so one bad file failed every play after it
    /// (code review 2026-12-02 I3).
    /// </summary>
    public sealed class CorruptProfileFileTests
    {
        private string _root;

        [SetUp]
        public void SetUp() =>
            _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Profile-" + Guid.NewGuid().ToString("N"))).FullName;

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [TestCase("{\"Definitions\":[\"cut sh")]
        [TestCase("{\"Definitions\":[],\"Attempts\":[{\"Id\":\"a\",\"DefinitionId\":\"missing\"}]}")]
        public void ABrokenDanFileIsSetAsideAndReadAsEmpty(string content)
        {
            File.WriteAllText(Path.Combine(_root, PlayerProfileStore.DAN_FILE), content);
            File.WriteAllText(Path.Combine(_root, PlayerProfileStore.ACHIEVEMENTS_FILE), "{ not json");
            var store = new PlayerProfileStore(_root);

            Assert.That(store.ReadDanHistory(), Is.Empty);
            Assert.DoesNotThrow(() => store.ReadAchievements());
            Assert.That(File.Exists(Path.Combine(_root, PlayerProfileStore.DAN_FILE)), Is.False);
            Assert.That(Directory.GetFiles(_root, PlayerProfileStore.DAN_FILE + ".corrupt-*"), Has.Length.EqualTo(1));
            Assert.That(Directory.GetFiles(_root, PlayerProfileStore.ACHIEVEMENTS_FILE + ".corrupt-*"), Has.Length.EqualTo(1));
        }
    }
}
