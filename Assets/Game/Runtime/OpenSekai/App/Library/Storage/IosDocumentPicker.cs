using System;
using System.Threading.Tasks;

namespace OpenSekai.App.Library
{
    /// <summary>
    /// The iOS document picker and export sheet, through NativeFilePicker. A cancelled pick yields
    /// null and a cancelled export false. The picked file is a copy the caller may delete.
    /// </summary>
    internal static class IosDocumentPicker
    {
        /// <summary>Declared in Info.plist by <c>IosPlistBuildStep</c>, so .oskp files are selectable.</summary>
        internal const string SONG_PACKAGE_TYPE = "io.github.opensekai.oskp";

        internal const string ZIP_TYPE = "public.zip-archive";

        internal static Task<string> OpenSongPackageAsync() => PickAsync(ZIP_TYPE, SONG_PACKAGE_TYPE);

        internal static Task<string> OpenZipAsync() => PickAsync(ZIP_TYPE);

        private static Task<string> PickAsync(params string[] types)
        {
            EnsureIdle();
            var result = new TaskCompletionSource<string>();
            NativeFilePicker.PickFile(path => result.TrySetResult(string.IsNullOrEmpty(path) ? null : path), types);
            return result.Task;
        }

        /// <summary>Offers the file to the system's export sheet; true once the player saved it somewhere.</summary>
        internal static Task<bool> ExportAsync(string path)
        {
            EnsureIdle();
            var result = new TaskCompletionSource<bool>();
            NativeFilePicker.ExportFile(path, success => result.TrySetResult(success));
            return result.Task;
        }

        private static void EnsureIdle()
        {
            if (NativeFilePicker.IsFilePickerBusy())
            {
                throw new InvalidOperationException("已有文件选择操作正在进行。");
            }
        }
    }
}
