using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OpenSekai.EditorTools
{
    /// <summary>
    /// Moves an APK's v1 (JAR) signature entries to the front of the archive.
    /// </summary>
    /// <remarks>
    /// The Android Gradle plugin writes <c>META-INF/MANIFEST.MF</c>, <c>*.SF</c> and <c>*.RSA</c>
    /// after every other entry. Tools that read the APK front to back, as <c>JarInputStream</c>
    /// does, expect the manifest first; finding none, they report the package as having no
    /// signature files, and some third-party installers then refuse it. The rewrite copies every
    /// entry's bytes unchanged and drops the APK Signing Block, since moving entries invalidates
    /// the v2 signature: the caller signs v2 again afterwards.
    /// </remarks>
    public static class ApkJarSignatureOrder
    {
        public const string MANIFEST_ENTRY = "META-INF/MANIFEST.MF";

        private const uint LOCAL_HEADER_SIGNATURE = 0x04034b50;
        private const uint CENTRAL_HEADER_SIGNATURE = 0x02014b50;
        private const uint END_OF_CENTRAL_DIRECTORY_SIGNATURE = 0x06054b50;
        private const uint DATA_DESCRIPTOR_SIGNATURE = 0x08074b50;
        private const int LOCAL_HEADER_SIZE = 30;
        private const int CENTRAL_HEADER_SIZE = 46;
        private const int END_OF_CENTRAL_DIRECTORY_SIZE = 22;
        private const int MAX_COMMENT_SIZE = 0xFFFF;
        private const ushort DATA_DESCRIPTOR_FLAG = 0x0008;
        private const int COPY_BUFFER_SIZE = 1 << 16;
        private const string META_INF = "META-INF/";
        private const int OTHER_RANK = 3;

        private sealed class CentralEntry
        {
            public string Name;
            public byte[] Header;
            public long LocalHeaderOffset;
            public long CompressedSize;
        }

        /// <summary>
        /// True when the entry belongs to the JAR signature: the manifest, or a signature file or
        /// signature block directly under <c>META-INF/</c>.
        /// </summary>
        public static bool IsJarSignatureEntry(string name)
        {
            return SignatureRank(name) < OTHER_RANK;
        }

        /// <summary>Entry names in archive order (the order of the central directory).</summary>
        public static IReadOnlyList<string> ReadEntryNames(string apkPath)
        {
            using (var stream = new FileStream(apkPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return ReadCentralDirectory(stream, out _).Select(e => e.Name).ToList();
            }
        }

        /// <summary>
        /// True when the archive starts with the manifest followed by every other signature entry,
        /// which is what a front-to-back reader needs.
        /// </summary>
        public static bool SignatureEntriesFirst(string apkPath)
        {
            IReadOnlyList<string> names = ReadEntryNames(apkPath);
            int signatureCount = names.Count(IsJarSignatureEntry);
            if (signatureCount == 0 || names[0] != MANIFEST_ENTRY)
            {
                return false;
            }

            return names.Take(signatureCount).All(IsJarSignatureEntry);
        }

        /// <summary>
        /// Writes <paramref name="destinationPath"/> with the manifest first, then the signature
        /// files, then the signature blocks, then every other entry in its original order. Entry
        /// bytes are copied as they are; the APK Signing Block is not carried over.
        /// </summary>
        public static void MoveSignatureEntriesFirst(string sourcePath, string destinationPath)
        {
            using (var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var destination = new FileStream(destinationPath, FileMode.Create, FileAccess.Write))
            {
                List<CentralEntry> entries = ReadCentralDirectory(source, out byte[] comment);
                if (!entries.Any(e => e.Name == MANIFEST_ENTRY))
                {
                    throw new InvalidDataException("No " + MANIFEST_ENTRY + " in " + sourcePath
                        + "; the APK has no v1 signature to move.");
                }

                // OrderBy is stable, so entries of equal rank keep their original order.
                List<CentralEntry> ordered = entries.OrderBy(e => SignatureRank(e.Name)).ToList();
                var newOffsets = new long[ordered.Count];
                var buffer = new byte[COPY_BUFFER_SIZE];
                for (int i = 0; i < ordered.Count; i++)
                {
                    newOffsets[i] = destination.Position;
                    CopyLocalRecord(source, destination, ordered[i], buffer);
                }

                long centralDirectoryOffset = destination.Position;
                for (int i = 0; i < ordered.Count; i++)
                {
                    byte[] header = (byte[])ordered[i].Header.Clone();
                    WriteUInt32(header, 42, checked((uint)newOffsets[i]));
                    destination.Write(header, 0, header.Length);
                }

                long centralDirectorySize = destination.Position - centralDirectoryOffset;
                var end = new byte[END_OF_CENTRAL_DIRECTORY_SIZE];
                WriteUInt32(end, 0, END_OF_CENTRAL_DIRECTORY_SIGNATURE);
                WriteUInt16(end, 8, checked((ushort)ordered.Count));
                WriteUInt16(end, 10, checked((ushort)ordered.Count));
                WriteUInt32(end, 12, checked((uint)centralDirectorySize));
                WriteUInt32(end, 16, checked((uint)centralDirectoryOffset));
                WriteUInt16(end, 20, (ushort)comment.Length);
                destination.Write(end, 0, end.Length);
                destination.Write(comment, 0, comment.Length);
            }
        }

        private static int SignatureRank(string name)
        {
            if (name == MANIFEST_ENTRY)
            {
                return 0;
            }

            if (!name.StartsWith(META_INF, StringComparison.Ordinal) || name.IndexOf('/', META_INF.Length) >= 0)
            {
                return OTHER_RANK;
            }

            string upper = name.ToUpperInvariant();
            if (upper.EndsWith(".SF", StringComparison.Ordinal))
            {
                return 1;
            }

            if (upper.EndsWith(".RSA", StringComparison.Ordinal) || upper.EndsWith(".DSA", StringComparison.Ordinal)
                || upper.EndsWith(".EC", StringComparison.Ordinal))
            {
                return 2;
            }

            return OTHER_RANK;
        }

        private static List<CentralEntry> ReadCentralDirectory(Stream stream, out byte[] comment)
        {
            long length = stream.Length;
            int tailLength = (int)Math.Min(length, END_OF_CENTRAL_DIRECTORY_SIZE + MAX_COMMENT_SIZE);
            byte[] tail = ReadAt(stream, length - tailLength, tailLength);
            int endIndex = -1;
            for (int i = tailLength - END_OF_CENTRAL_DIRECTORY_SIZE; i >= 0; i--)
            {
                if (ReadUInt32(tail, i) == END_OF_CENTRAL_DIRECTORY_SIGNATURE
                    && i + END_OF_CENTRAL_DIRECTORY_SIZE + ReadUInt16(tail, i + 20) == tailLength)
                {
                    endIndex = i;
                    break;
                }
            }

            if (endIndex < 0)
            {
                throw new InvalidDataException("Not a zip archive: no end of central directory record.");
            }

            int count = ReadUInt16(tail, endIndex + 10);
            uint size = ReadUInt32(tail, endIndex + 12);
            uint offset = ReadUInt32(tail, endIndex + 16);
            if (ReadUInt16(tail, endIndex + 4) != 0 || ReadUInt16(tail, endIndex + 6) != 0
                || count == 0xFFFF || size == 0xFFFFFFFF || offset == 0xFFFFFFFF)
            {
                throw new InvalidDataException("Multi-disk and Zip64 archives are not supported.");
            }

            comment = new byte[ReadUInt16(tail, endIndex + 20)];
            Array.Copy(tail, endIndex + END_OF_CENTRAL_DIRECTORY_SIZE, comment, 0, comment.Length);

            byte[] directory = ReadAt(stream, offset, (int)size);
            var entries = new List<CentralEntry>(count);
            int position = 0;
            for (int i = 0; i < count; i++)
            {
                if (ReadUInt32(directory, position) != CENTRAL_HEADER_SIGNATURE)
                {
                    throw new InvalidDataException("Corrupt central directory at entry " + i + ".");
                }

                int nameLength = ReadUInt16(directory, position + 28);
                int extraLength = ReadUInt16(directory, position + 30);
                int commentLength = ReadUInt16(directory, position + 32);
                int headerLength = CENTRAL_HEADER_SIZE + nameLength + extraLength + commentLength;
                var header = new byte[headerLength];
                Array.Copy(directory, position, header, 0, headerLength);
                uint compressedSize = ReadUInt32(directory, position + 20);
                uint localOffset = ReadUInt32(directory, position + 42);
                if (compressedSize == 0xFFFFFFFF || localOffset == 0xFFFFFFFF)
                {
                    throw new InvalidDataException("Zip64 entries are not supported.");
                }

                entries.Add(new CentralEntry
                {
                    Name = Encoding.UTF8.GetString(directory, position + CENTRAL_HEADER_SIZE, nameLength),
                    Header = header,
                    LocalHeaderOffset = localOffset,
                    CompressedSize = compressedSize,
                });
                position += headerLength;
            }

            return entries;
        }

        private static void CopyLocalRecord(Stream source, Stream destination, CentralEntry entry, byte[] buffer)
        {
            byte[] local = ReadAt(source, entry.LocalHeaderOffset, LOCAL_HEADER_SIZE);
            if (ReadUInt32(local, 0) != LOCAL_HEADER_SIGNATURE)
            {
                throw new InvalidDataException("Corrupt local header for " + entry.Name + ".");
            }

            ushort flags = ReadUInt16(local, 6);
            long recordLength = LOCAL_HEADER_SIZE + ReadUInt16(local, 26) + ReadUInt16(local, 28) + entry.CompressedSize;
            if ((flags & DATA_DESCRIPTOR_FLAG) != 0)
            {
                byte[] marker = ReadAt(source, entry.LocalHeaderOffset + recordLength, 4);
                recordLength += ReadUInt32(marker, 0) == DATA_DESCRIPTOR_SIGNATURE ? 16 : 12;
            }

            source.Position = entry.LocalHeaderOffset;
            long remaining = recordLength;
            while (remaining > 0)
            {
                int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (read <= 0)
                {
                    throw new EndOfStreamException("Truncated data for " + entry.Name + ".");
                }

                destination.Write(buffer, 0, read);
                remaining -= read;
            }
        }

        private static byte[] ReadAt(Stream stream, long offset, int count)
        {
            var bytes = new byte[count];
            stream.Position = offset;
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(bytes, total, count - total);
                if (read <= 0)
                {
                    throw new EndOfStreamException("Unexpected end of archive.");
                }

                total += read;
            }

            return bytes;
        }

        private static ushort ReadUInt16(byte[] bytes, int index)
        {
            return (ushort)(bytes[index] | (bytes[index + 1] << 8));
        }

        private static uint ReadUInt32(byte[] bytes, int index)
        {
            return (uint)(bytes[index] | (bytes[index + 1] << 8) | (bytes[index + 2] << 16) | (bytes[index + 3] << 24));
        }

        private static void WriteUInt16(byte[] bytes, int index, ushort value)
        {
            bytes[index] = (byte)value;
            bytes[index + 1] = (byte)(value >> 8);
        }

        private static void WriteUInt32(byte[] bytes, int index, uint value)
        {
            bytes[index] = (byte)value;
            bytes[index + 1] = (byte)(value >> 8);
            bytes[index + 2] = (byte)(value >> 16);
            bytes[index + 3] = (byte)(value >> 24);
        }
    }
}
