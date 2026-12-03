using System;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using OpenSekai.Infrastructure.Packages;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>
    /// The entry count and directory size are read from the ZIP's end record before ZipArchive builds an
    /// object for every header, so a crafted archive is refused without allocating its directory (R-C-g4).
    /// </summary>
    public sealed class MaterialPackArchiveTests
    {
        private string _root;

        [SetUp]
        public void SetUp() => _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "OpenSekai-PackArchive-" + Guid.NewGuid().ToString("N"))).FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        private string Zip(int entries, string comment = null)
        {
            string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".zip");
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                for (int i = 0; i < entries; i++) zip.CreateEntry("f" + i + ".wav");
            }
            if (comment != null)
            {
                // The end record is the last 22 bytes; its final two give the comment's length.
                byte[] bytes = File.ReadAllBytes(path);
                bytes[bytes.Length - 2] = (byte)(comment.Length & 0xFF);
                bytes[bytes.Length - 1] = (byte)(comment.Length >> 8);
                using var stream = new FileStream(path, FileMode.Create);
                stream.Write(bytes, 0, bytes.Length);
                byte[] text = System.Text.Encoding.ASCII.GetBytes(comment);
                stream.Write(text, 0, text.Length);
            }
            return path;
        }

        private static void Check(string path)
        {
            using var stream = File.OpenRead(path);
            MaterialPackArchive.CheckDirectory(stream);
        }

        [Test]
        public void AnArchiveWithinTheLimitPassesEvenWithATrailingComment()
        {
            Assert.DoesNotThrow(() => Check(Zip(MaterialPackArchive.MAX_ENTRIES)));
            Assert.DoesNotThrow(() => Check(Zip(3, new string('c', 4000))));
        }

        [Test]
        public void TooManyEntriesAreRefusedFromTheEndRecord()
        {
            var e = Assert.Throws<InvalidDataException>(() => Check(Zip(MaterialPackArchive.MAX_ENTRIES + 1)));
            StringAssert.Contains("256", e.Message);
        }

        [Test]
        public void BytesWithoutAnEndRecordAreNotAZip()
        {
            string path = Path.Combine(_root, "plain.zip");
            File.WriteAllBytes(path, new byte[100]);
            Assert.Throws<InvalidDataException>(() => Check(path));
        }
    }
}
