using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace OpenSekai.EditorTools.Screenshots
{
    // Install beside ScreenshotSession.cs in the patched OpenSekai project.
    [InitializeOnLoad]
    internal static class PackEditorTimeline
    {
        private const string FOLDER_KEY = "OpenSekai.PackEditorTimeline.Folder";
        private const string MARKER = "opensekai-timeline.txt";
        // A .ready file the pack editor still holds is tried again on later scans, this many times (X-H6).
        private const int READY_TRIES = 12;
        private static double _nextScan;
        private static readonly Dictionary<string, int> _busyReady = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static PackEditorTimeline()
        {
            EditorApplication.update += Poll;
            EditorApplication.quitting += Disconnect;
        }

        [MenuItem("OpenSekai/Screenshots/Connect Pack Editor")]
        private static void Connect()
        {
            string root = EditorUtility.OpenFolderPanel("选择与资源包编辑器共用的定帧目录", "", "");
            if (string.IsNullOrEmpty(root)) return;
            if (root != SessionState.GetString(FOLDER_KEY, "")) Disconnect();
            File.WriteAllText(Path.Combine(root, MARKER), "OpenSekai timeline v1");
            SessionState.SetString(FOLDER_KEY, root);
            Debug.Log("[Screenshots] Waiting for the pack editor in " + root);
        }

        [MenuItem("OpenSekai/Screenshots/Disconnect Pack Editor")]
        private static void Disconnect()
        {
            string root = SessionState.GetString(FOLDER_KEY, "");
            SessionState.EraseString(FOLDER_KEY);
            if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
            {
                try { File.Delete(Path.Combine(root, MARKER)); }
                catch (IOException error) { Debug.LogWarning(error.Message); }
                catch (UnauthorizedAccessException error) { Debug.LogWarning(error.Message); }
            }
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextScan) return;
            _nextScan = EditorApplication.timeSinceStartup + 0.25;
            string root = SessionState.GetString(FOLDER_KEY, "");
            if (string.IsNullOrEmpty(root) || ScreenshotSession.IsBusy || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            try
            {
                foreach (string dir in Directory.EnumerateDirectories(root, "atlas-session-*"))
                {
                    foreach (string ready in Directory.EnumerateFiles(dir, "shot-*.ready"))
                    {
                        string id = Path.GetFileNameWithoutExtension(ready).Substring("shot-".Length);
                        if (!Guid.TryParseExact(id, "D", out _)) continue;
                        if (!TryTake(dir, ready)) continue;
                        Start(dir, id);
                        return;
                    }
                }
            }
            // A session folder the pack editor removed mid-scan is simply gone; only a lost root ends the link.
            catch (DirectoryNotFoundException) { if (!Directory.Exists(root)) Disconnect(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("[Screenshots] Pack editor folder busy, trying again: " + error.Message);
            }
            catch (Exception error)
            {
                Disconnect();
                Debug.LogWarning("[Screenshots] Pack editor disconnected: " + error.Message);
            }
        }

        /// <summary>
        /// Removes <paramref name="ready"/> to take its frame. A file still held is left for a later scan;
        /// one held past <see cref="READY_TRIES"/> scans fails its frame, so the pack editor is not left waiting.
        /// </summary>
        private static bool TryTake(string dir, string ready)
        {
            // Already failed: the pack editor has its answer for that frame.
            if (_busyReady.TryGetValue(ready, out int given) && given >= READY_TRIES) return false;
            try
            {
                File.Delete(ready);
                _busyReady.Remove(ready);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _busyReady.TryGetValue(ready, out int tries);
                _busyReady[ready] = ++tries;
                if (tries < READY_TRIES) return false;
                Debug.LogWarning("[Screenshots] Pack editor frame skipped, its file stays locked: " + error.Message);
                WriteFailed(dir, "The ready file stayed locked: " + error.Message);
                return false;
            }
        }

        private static void WriteFailed(string dir, string message)
        {
            try
            {
                File.WriteAllText(Path.Combine(dir, "request.status.json"),
                    JsonConvert.SerializeObject(new { status = "failed", message }));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("[Screenshots] Could not tell the pack editor: " + error.Message);
            }
        }

        private static void Start(string dir, string id)
        {
            try
            {
                string path = Path.Combine(dir, "request.json");
                ShotRequest request = ShotRequest.Load(path);
                if (request.editorPreview?.id != id || request.quitWhenDone || request.shots.Count != 1 ||
                    request.width != 1920 || request.height != 1080)
                    throw new InvalidDataException("Invalid pack editor timeline request.");
                var shot = request.shots[0];
                if (shot.times?.Count != 1 || shot.to.HasValue || shot.from.HasValue || !string.IsNullOrEmpty(shot.name))
                    throw new InvalidDataException("Expected a single timeline frame.");
                ScreenshotSession.Start(path);
            }
            catch (Exception error)
            {
                WriteFailed(dir, error.Message);
            }
        }
    }
}
