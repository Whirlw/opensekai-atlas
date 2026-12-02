using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using OpenSekai.Infrastructure.Packages;
using UnityEngine;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>
    /// Import checks each staged PNG on a worker thread instead of decoding it on Unity's thread
    /// (R-C-g1). The check has to accept what Unity encodes and refuse what Unity would fail to decode.
    /// </summary>
    public sealed class MaterialPackTextureTests
    {
        [Test]
        public void ImagesUnityEncodesPassTheCheck()
        {
            foreach (var format in new[] { TextureFormat.RGBA32, TextureFormat.RGB24 })
            {
                var texture = new Texture2D(33, 17, format, false);
                try
                {
                    var pixels = new Color32[33 * 17];
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32((byte)i, (byte)(i * 7), (byte)(i * 13), (byte)(255 - i));
                    texture.SetPixels32(pixels);
                    Assert.DoesNotThrow(() => MaterialPackTexture.Verify(texture.EncodeToPNG(), "unity.png"), format.ToString());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }
        }

        [Test]
        public void AHandBuiltImageThatUnityDecodesAlsoPasses()
        {
            byte[] png = Build(4, 3, Rows(4, 3));
            Assert.DoesNotThrow(() => MaterialPackTexture.Verify(png, "built.png"));
            MaterialPackTexture.Release(MaterialPackTexture.Decode(png, "built.png"));
        }

        [Test]
        public void DamagedImagesAreRefusedEvenWhenTheirChunksAreWellFormed()
        {
            byte[] good = Build(4, 3, Rows(4, 3));
            byte[] flipped = (byte[])good.Clone();
            flipped[45] ^= 0x40;
            Assert.Throws<InvalidDataException>(() => MaterialPackTexture.Verify(flipped, "crc.png"), "a changed byte breaks the chunk CRC");

            byte[] rows = Rows(4, 3);
            Assert.Throws<InvalidDataException>(() => MaterialPackTexture.Verify(Build(4, 3, rows[..^17]), "short.png"), "a missing row");
            Assert.Throws<InvalidDataException>(() => MaterialPackTexture.Verify(Build(4, 3, Concat(rows, new byte[17])), "long.png"), "an extra row");

            rows[17] = 9;
            Assert.Throws<InvalidDataException>(() => MaterialPackTexture.Verify(Build(4, 3, rows), "filter.png"), "an unknown row filter");
        }

        // Each RGBA row: the filter byte (0, none) and four pixels.
        private static byte[] Rows(int width, int height)
        {
            var rows = new byte[height * (1 + width * 4)];
            for (int i = 0; i < rows.Length; i++) rows[i] = i % (1 + width * 4) == 0 ? (byte)0 : (byte)(i * 31);
            return rows;
        }

        private static byte[] Build(int width, int height, byte[] rows)
        {
            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            var header = new byte[13];
            Put(header, 0, width);
            Put(header, 4, height);
            header[8] = 8;
            header[9] = 6;
            Chunk(png, "IHDR", header);
            using (var data = new MemoryStream())
            {
                data.WriteByte(0x78);
                data.WriteByte(0x9C);
                using (var deflate = new DeflateStream(data, System.IO.Compression.CompressionLevel.Optimal, true)) deflate.Write(rows);
                var adler = new byte[4];
                Put(adler, 0, (int)Adler(rows));
                data.Write(adler);
                Chunk(png, "IDAT", data.ToArray());
            }
            Chunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
        }

        private static void Chunk(Stream png, string type, byte[] data)
        {
            var body = Concat(Encoding.ASCII.GetBytes(type), data);
            var word = new byte[4];
            Put(word, 0, data.Length);
            png.Write(word);
            png.Write(body);
            Put(word, 0, (int)Crc(body));
            png.Write(word);
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            var all = new byte[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        private static void Put(byte[] target, int at, int value)
        {
            target[at] = (byte)(value >> 24);
            target[at + 1] = (byte)(value >> 16);
            target[at + 2] = (byte)(value >> 8);
            target[at + 3] = (byte)value;
        }

        private static uint Crc(byte[] bytes)
        {
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint Adler(byte[] bytes)
        {
            uint a = 1, b = 0;
            foreach (byte x in bytes)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }
            return b << 16 | a;
        }
    }
}
