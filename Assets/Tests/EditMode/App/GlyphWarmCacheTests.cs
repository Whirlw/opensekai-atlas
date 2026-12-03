using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.UI;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Shared.Packages;

namespace OpenSekai.Tests.EditMode
{
    public sealed class GlyphWarmCacheTests
    {
        private string _root;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "GlyphCache-" + Guid.NewGuid().ToString("N"))).FullName;
            _path = Path.Combine(_root, "nested", "glyph-cache.txt");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        [Test]
        public void TheHomeWarmsEachLibraryCharacterOnceAndStopsAtItsBudget()
        {
            SongPackageItem Song(string title, string singer = null) => new SongPackageItem(
                new SongPackage(_root, new SongPackageManifest { title = title, singer = singer, description = "说明" }),
                default, true, true, true, false, default);

            string few = HomeScreen.LibraryText(new[] { Song("夜に駆ける", "夜 🎵"), Song("駆ける🎵") });
            Assert.That(few, Is.EqualTo("夜に駆ける🎵"), "each character once, spaces and descriptions left out");

            var many = Enumerable.Range(0, 3000).Select(i => Song(((char)(0x4E00 + i)).ToString())).ToArray();
            string capped = HomeScreen.LibraryText(many);
            Assert.That(capped.Length, Is.EqualTo(HomeScreen.LIBRARY_WARM_GLYPHS));
            Assert.That(capped[0], Is.EqualTo((char)0x4E00), "the first songs come first");
        }

        [Test]
        public void WhatIsWrittenIsReadBackPerFont()
        {
            string[] glyphs = { "輪廻玲々×", "二集\U0001F3B5", "−–" };
            GlyphWarmCache.Write(_path, glyphs);
            Assert.That(GlyphWarmCache.Read(_path), Is.EqualTo(glyphs));

            // A second save replaces the first and leaves no temporary file behind.
            GlyphWarmCache.Write(_path, new[] { "a", string.Empty, "b" });
            Assert.That(GlyphWarmCache.Read(_path), Is.EqualTo(new[] { "a", string.Empty, "b" }));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(_path)).Select(Path.GetFileName), Is.EqualTo(new[] { "glyph-cache.txt" }));
        }

        [Test]
        public void AMissingOrForeignFileReadsAsNothing()
        {
            string[] empty = { string.Empty, string.Empty, string.Empty };
            Assert.That(GlyphWarmCache.Read(_path), Is.EqualTo(empty));
            Assert.That(GlyphWarmCache.Read(null), Is.EqualTo(empty));

            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(_path, "something else\n4E8C\n");
            Assert.That(GlyphWarmCache.Read(_path), Is.EqualTo(empty));

            // Damaged entries are dropped one by one; a short file leaves the later fonts empty.
            // FFFFFFFF parses as -1: it is dropped, not handed to ConvertFromUtf32 (R-I10).
            File.WriteAllText(_path, "glyphs 1\n4E8C zz D800 110000 FFFFFFFF 80000000 96C6\n");
            Assert.That(GlyphWarmCache.Read(_path), Is.EqualTo(new[] { "二集", string.Empty, string.Empty }));
        }

        [Test]
        public void ASessionKeepsEarlierGlyphsItDidNotShowAndPutsItsOwnLast()
        {
            Assert.That(GlyphWarmCache.Merge("甲乙丙", "乙丁", 10), Is.EqualTo("甲丙乙丁"));
            Assert.That(GlyphWarmCache.Merge("甲乙丙", "乙丁", 3), Is.EqualTo("丙乙丁"), "the oldest go first");
            Assert.That(GlyphWarmCache.Merge("甲乙", "甲乙", 10), Is.EqualTo("甲乙"), "nothing new leaves the file as it is");
            Assert.That(GlyphWarmCache.Merge(null, "\U0001F3B5甲", 1), Is.EqualTo("甲"));
            Assert.That(GlyphWarmCache.Merge("\U0001F3B5", "甲", 2), Is.EqualTo("\U0001F3B5甲"), "a surrogate pair counts once and stays whole");
        }

        [Test]
        public void OnlyDistinctPrintableCharactersAreKept()
        {
            Assert.That(GlyphWarmCache.Newest("a a\n\tb\uD800a", 10), Is.EqualTo("ab"));
        }
    }
}
