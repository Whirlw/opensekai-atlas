using System;
using System.IO;
using System.Linq;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Storage;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Preview clips kept on disk, so opening a level again does not download its preview again.
    /// A clip whose bytes match its declared SHA-1 is kept under that SHA-1, shared by every URL serving
    /// it; any other clip is keyed to its endpoint and resource declaration.
    /// Past <see cref="LimitBytes"/> the clips used longest ago are deleted, never the one just stored.
    /// </summary>
    internal sealed class SonolusPreviewCache
    {
        internal const long DEFAULT_LIMIT_BYTES = 50L * 1024 * 1024;

        private static readonly string[] _extensions = { ".mp3", ".ogg", ".wav" };

        internal SonolusPreviewCache(string directory, long limitBytes = DEFAULT_LIMIT_BYTES)
        {
            Directory = directory;
            LimitBytes = limitBytes;
        }

        internal string Directory { get; }

        internal long LimitBytes { get; }

        /// <summary>The cached clip for <paramref name="resource"/>, marked as just used; null when there is none.</summary>
        internal string Find(SonolusServerAddress server, SonolusSrl resource) =>
            FindNamed(resource?.VerifiedCacheKey) ?? FindNamed(NameOf(server, resource));

        /// <summary>
        /// Adopts a clip the 1.1.3 cache kept under its bare declared hash: bytes that match it move to the verified
        /// name, others are deleted. Returns the clip's path when adopted. Reads the file: call off Unity's thread.
        /// </summary>
        internal string AdoptLegacy(SonolusSrl resource)
        {
            string verified = resource?.VerifiedCacheKey;
            if (verified == null)
            {
                return null;
            }

            foreach (string extension in _extensions)
            {
                string adopted = SonolusCoverCache.AdoptLegacyFile(SonolusCoverCache.LegacyPathOf(Directory, resource, extension),
                    Path.Combine(Directory, verified + extension), resource);
                if (adopted != null)
                {
                    SonolusCoverCache.MarkUsed(adopted);
                    return adopted;
                }
            }

            return null;
        }

        /// <summary>Whether a clip the 1.1.3 cache kept for <paramref name="resource"/> may be on disk.</summary>
        internal bool HasLegacy(SonolusSrl resource) =>
            _extensions.Any(extension => SonolusCoverCache.LegacyPathOf(Directory, resource, extension) is string path && File.Exists(path));

        private string FindNamed(string name)
        {
            if (name == null)
            {
                return null;
            }

            foreach (string extension in _extensions)
            {
                string path = Path.Combine(Directory, name + extension);
                if (!File.Exists(path))
                {
                    continue;
                }

                SonolusCoverCache.MarkUsed(path);
                return path;
            }

            return null;
        }

        /// <summary>
        /// Writes a downloaded clip and trims the cache. Returns its path. Call off Unity's thread:
        /// a long preview can be several megabytes.
        /// </summary>
        internal string Store(SonolusServerAddress server, SonolusSrl resource, byte[] bytes, string extension)
        {
            // Bytes that match the declared SHA-1 go under it, shared by every URL that serves them.
            string name = (resource != null && resource.IsVerifiedBy(bytes) ? resource.VerifiedCacheKey : NameOf(server, resource))
                ?? Guid.NewGuid().ToString("N");
            string path = Path.Combine(Directory, name + extension);
            AtomicFile.Write(path, temporary => File.WriteAllBytes(temporary, bytes));

            Trim(path);
            return path;
        }

        /// <summary>Deletes the clips used longest ago until the folder fits <see cref="LimitBytes"/>, keeping <paramref name="keep"/>.</summary>
        internal void Trim(string keep)
        {
            if (!System.IO.Directory.Exists(Directory))
            {
                return;
            }

            string kept = keep != null ? Path.GetFullPath(keep) : null;
            FileInfo[] files = new DirectoryInfo(Directory).GetFiles().OrderBy(file => file.LastWriteTimeUtc).ToArray();
            long total = files.Sum(file => file.Length);
            foreach (FileInfo file in files)
            {
                if (total <= LimitBytes)
                {
                    break;
                }

                if (string.Equals(file.FullName, kept, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    long length = file.Length;
                    file.Delete();
                    total -= length;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
        }

        internal static string NameOf(SonolusServerAddress server, SonolusSrl resource) => resource?.MediaCacheKey(server);
    }
}
