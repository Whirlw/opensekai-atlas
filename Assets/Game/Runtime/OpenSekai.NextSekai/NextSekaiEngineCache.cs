using System.IO;
using System.Threading.Tasks;
using Sekai;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// Loads the compiled Next SEKAI play mode once per process. Parsing its node graph takes a moment, so the
    /// bytes are read on the main thread and parsed on the thread pool.
    /// </summary>
    public static class NextSekaiEngineCache
    {
        private static Task<SonolusEngine> _loading;

        /// <summary>Starts loading if needed; call from the main thread.</summary>
        public static Task<SonolusEngine> LoadAsync()
        {
            if (_loading != null && !_loading.IsFaulted && !_loading.IsCanceled) return _loading;
            byte[] play = ResourceCatalog.NextSekaiEnginePlay.Load()?.bytes;
            byte[] configuration = ResourceCatalog.NextSekaiEngineConfiguration.Load()?.bytes;
            byte[] rom = ResourceCatalog.NextSekaiEngineRom.Load()?.bytes;
            if (play == null || configuration == null || rom == null)
            {
                return Task.FromException<SonolusEngine>(new InvalidDataException("The Next SEKAI engine is missing from Resources."));
            }

            _loading = Task.Run(() => SonolusEngine.Load(new MemoryStream(play, false), new MemoryStream(configuration, false), rom));
            return _loading;
        }
    }
}
