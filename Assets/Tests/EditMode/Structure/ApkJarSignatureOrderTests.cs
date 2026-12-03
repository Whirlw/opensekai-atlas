using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using OpenSekai.EditorTools;

namespace OpenSekai.Tests.EditMode.Structure
{
    public sealed class ApkJarSignatureOrderTests
    {
        // The order the Android Gradle plugin writes: signature entries last.
        private static readonly string[] _gradleOrder =
        {
            "META-INF/com/android/build/gradle/app-metadata.properties",
            "classes.dex",
            "lib/arm64-v8a/libmain.so",
            "resources.arsc",
            "assets/bin/Data/data.unity3d",
            "META-INF/CERT.SF",
            "META-INF/CERT.RSA",
            "META-INF/MANIFEST.MF",
        };

        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "apk-order-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void TheManifestAndSignatureFilesMoveToTheFront()
        {
            string source = WriteArchive("gradle.apk", _gradleOrder, stream => stream);
            string moved = Path.Combine(_directory, "moved.apk");

            Assert.That(ApkJarSignatureOrder.SignatureEntriesFirst(source), Is.False);
            ApkJarSignatureOrder.MoveSignatureEntriesFirst(source, moved);

            Assert.That(ApkJarSignatureOrder.ReadEntryNames(moved), Is.EqualTo(new[]
            {
                "META-INF/MANIFEST.MF",
                "META-INF/CERT.SF",
                "META-INF/CERT.RSA",
                "META-INF/com/android/build/gradle/app-metadata.properties",
                "classes.dex",
                "lib/arm64-v8a/libmain.so",
                "resources.arsc",
                "assets/bin/Data/data.unity3d",
            }));
            Assert.That(ApkJarSignatureOrder.SignatureEntriesFirst(moved), Is.True);
        }

        [Test]
        public void EveryEntryKeepsItsContentAndCompression()
        {
            string source = WriteArchive("gradle.apk", _gradleOrder, stream => stream);
            string moved = Path.Combine(_directory, "moved.apk");

            ApkJarSignatureOrder.MoveSignatureEntriesFirst(source, moved);

            Dictionary<string, (byte[] Content, long Compressed)> before = ReadAll(source);
            Dictionary<string, (byte[] Content, long Compressed)> after = ReadAll(moved);
            Assert.That(after.Keys, Is.EquivalentTo(before.Keys));
            foreach (string name in before.Keys)
            {
                Assert.That(after[name].Content, Is.EqualTo(before[name].Content), name);
                Assert.That(after[name].Compressed, Is.EqualTo(before[name].Compressed), name);
            }
        }

        [Test]
        public void EntriesWrittenWithDataDescriptorsAreCopiedWhole()
        {
            // A non-seekable target makes the zip writer follow each entry with a data descriptor.
            string source = WriteArchive("streamed.apk", _gradleOrder, stream => new ForwardOnlyStream(stream));
            string moved = Path.Combine(_directory, "moved.apk");

            ApkJarSignatureOrder.MoveSignatureEntriesFirst(source, moved);

            Dictionary<string, (byte[] Content, long Compressed)> before = ReadAll(source);
            Dictionary<string, (byte[] Content, long Compressed)> after = ReadAll(moved);
            foreach (string name in before.Keys)
            {
                Assert.That(after[name].Content, Is.EqualTo(before[name].Content), name);
            }

            Assert.That(ApkJarSignatureOrder.SignatureEntriesFirst(moved), Is.True);
        }

        [Test]
        public void AnApkWithoutAV1SignatureIsRefused()
        {
            string source = WriteArchive("v2-only.apk", new[] { "classes.dex", "resources.arsc" }, stream => stream);

            Assert.Throws<InvalidDataException>(() =>
                ApkJarSignatureOrder.MoveSignatureEntriesFirst(source, Path.Combine(_directory, "out.apk")));
            Assert.That(ApkJarSignatureOrder.SignatureEntriesFirst(source), Is.False);
        }

        [TestCase("META-INF/MANIFEST.MF", true)]
        [TestCase("META-INF/CERT.SF", true)]
        [TestCase("META-INF/CERT.RSA", true)]
        [TestCase("META-INF/key.ec", true)]
        [TestCase("META-INF/com/android/build/gradle/app-metadata.properties", false)]
        [TestCase("META-INF/version-control-info.textproto", false)]
        [TestCase("assets/CERT.RSA", false)]
        public void SignatureEntriesAreRecognised(string name, bool expected)
        {
            Assert.That(ApkJarSignatureOrder.IsJarSignatureEntry(name), Is.EqualTo(expected));
        }

        private string WriteArchive(string fileName, IEnumerable<string> names, Func<Stream, Stream> wrap)
        {
            string path = Path.Combine(_directory, fileName);
            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (Stream target = wrap(file))
            using (var archive = new ZipArchive(target, ZipArchiveMode.Create))
            {
                foreach (string name in names)
                {
                    // Native libraries and arsc are stored in a real APK; the rest are deflated.
                    CompressionLevel level = name.EndsWith(".arsc", StringComparison.Ordinal)
                        ? CompressionLevel.NoCompression
                        : CompressionLevel.Optimal;
                    ZipArchiveEntry entry = archive.CreateEntry(name, level);
                    using (Stream stream = entry.Open())
                    {
                        byte[] content = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(name + "\n", 64)));
                        stream.Write(content, 0, content.Length);
                    }
                }
            }

            return path;
        }

        private static Dictionary<string, (byte[] Content, long Compressed)> ReadAll(string path)
        {
            var result = new Dictionary<string, (byte[] Content, long Compressed)>();
            using (ZipArchive archive = ZipFileOpen(path))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    using (Stream stream = entry.Open())
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        result[entry.FullName] = (memory.ToArray(), entry.CompressedLength);
                    }
                }
            }

            return result;
        }

        private static ZipArchive ZipFileOpen(string path)
        {
            return new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read), ZipArchiveMode.Read);
        }

        private sealed class ForwardOnlyStream : Stream
        {
            private readonly Stream _inner;
            private long _position;

            public ForwardOnlyStream(Stream inner)
            {
                _inner = inner;
            }

            public override bool CanRead => false;

            public override bool CanSeek => false;

            public override bool CanWrite => true;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => _position;
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
                _inner.Flush();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                _inner.Write(buffer, offset, count);
                _position += count;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }

                base.Dispose(disposing);
            }
        }
    }
}
