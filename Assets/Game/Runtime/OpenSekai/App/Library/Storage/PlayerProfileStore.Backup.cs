using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenSekai.Shared.Packages;
using OpenSekai.Shared.Storage;
using UnityEngine;

namespace OpenSekai.App.Library
{
    public sealed class ProfileImportPreview
    {
        public string Id { get; internal set; }
        public int Added { get; internal set; }
        public int Duplicates { get; internal set; }
        public IReadOnlyList<string> ConflictingIds { get; internal set; }
        public IReadOnlyList<int> MissingIdLines { get; internal set; }
        public int DanDefinitionsAdded { get; internal set; }
        public int DanAttemptsAdded { get; internal set; }
        public int DanDuplicates { get; internal set; }
        public IReadOnlyList<string> DanConflictingIds { get; internal set; }
        public int AchievementsAdded { get; internal set; }
        public int RetryStartsAdded { get; internal set; }
        public int PurchasesAdded { get; internal set; }
        public int PurchasesRemoved { get; internal set; }
        public bool HasChanges => PurchasesRemoved > 0 || PurchasesAdded > 0 || RetryStartsAdded > 0 || Added > 0 || RestoresAppearance || DanDefinitionsAdded > 0 || DanAttemptsAdded > 0 || AchievementsAdded > 0;
        public bool RestoresAppearance { get; internal set; }
        public PlayerProfileSnapshot Result { get; internal set; }

        /// <summary>Goals the merged records newly reach, waiting to be unlocked.</summary>
        public IReadOnlyList<string> ReachedAchievementIds { get; internal set; }
    }

    public sealed partial class PlayerProfileStore
    {
        private ProfileImportPreview _preview;
        private RankingHistory _preparedHistory;
        private PlayHistorySummaryCache _preparedSummaries;
        private long _previewHistoryLength;
        private bool _busy;

        private void RequireIdle()
        {
            if (_busy) throw new InvalidOperationException("A backup operation is in progress.");
        }

        public void ExportBackup(string destination)
        {
            RequireIdle();
            long bytes = HistoryLength();
            ProfileBackupArchive.Write(destination, HistoryPath, ReadAppearance(), DanWithoutDebugSlots(), ReadClaims(), Spending);
            MarkBackupSaved(_directory, bytes);
        }

        public async Task ExportBackupAsync(string destination, CancellationToken cancel = default)
        {
            var copy = await WriteBackupCopyAsync(destination, cancel);
            MarkBackupSaved(copy.Directory, copy.Bytes);
        }

        internal Task<(string Directory, long Bytes)> WriteBackupCopyAsync(string destination, CancellationToken cancel)
        {
            RequireIdle();
            string directory = _directory;
            string history = HistoryPath;
            long bytes = HistoryLength();
            var appearance = ReadAppearance();
            var dan = DanWithoutDebugSlots();
            var claims = ReadClaims();
            var spending = Spending;
            return RunBackupAsync(() =>
            {
                ProfileBackupArchive.Write(destination, history, appearance, dan, claims, spending, cancel);
                return (directory, bytes);
            }, cancel);
        }

        public Task<ProfileImportPreview> PreviewBackupAsync(string zipPath, CancellationToken cancel = default)
        {
            RequireIdle();
            long bytes = HistoryLength();
            var before = ReadAchievements();
            var debug = DebugProfile;
            return RunBackupAsync(() => Prepare(zipPath, bytes, before, debug, cancel), cancel);
        }

        private async Task<T> RunBackupAsync<T>(Func<T> operation, CancellationToken cancel)
        {
            RequireIdle();
            _busy = true;
            try { return await Task.Run(operation, cancel); }
            finally { _busy = false; }
        }

        public ProfileImportPreview PreviewBackup(string zipPath)
        {
            RequireIdle();
            return Prepare(zipPath, HistoryLength(), ReadAchievements(), DebugProfile, default);
        }

        private ProfileImportPreview Prepare(string zipPath, long bytes, IReadOnlyList<AchievementProgress> before, ProfileDebugGrants debug, CancellationToken cancel)
        {
            if (SongPackageStorage.ActivePlayerDirectory(_root) != _directory)
                throw new InvalidOperationException("The active archive changed.");
            CancelPendingPreview();
            // Any unselected generation from an interrupted preview/commit is disposable.
            if (Directory.Exists(Archives))
                foreach (string previous in Directory.GetDirectories(Archives))
                    if (previous != _directory && Guid.TryParseExact(Path.GetFileName(previous), "N", out _))
                        DiscardDirectory(previous);

            string id = Guid.NewGuid().ToString("N");
            string stage = Path.Combine(Archives, id);
            Directory.CreateDirectory(stage);
            try
            {
                string incoming = Path.Combine(stage, "incoming.jsonl");
                var (appearance, incomingDan, incomingClaims, incomingSpending) = ProfileBackupArchive.Unpack(zipPath, incoming);
                string merged = Path.Combine(stage, ProfileBackupArchive.HISTORY);
                var preview = Merge(incoming, merged, cancel);
                File.Delete(incoming);
                var dan = LoadDanArchive();
                if (dan.Definitions.Count != 0 || dan.Attempts.Count != 0) preview.RestoresAppearance = false;
                dan.Merge(incomingDan, preview);
                File.WriteAllText(Path.Combine(stage, DAN_FILE), JsonConvert.SerializeObject(dan));
                var claims = LoadClaims();
                int priorRetries = claims.RetryCount;
                preview.AchievementsAdded = claims.Merge(incomingClaims);
                preview.RetryStartsAdded = claims.RetryCount - priorRetries;
                File.WriteAllText(Path.Combine(stage, ACHIEVEMENTS_FILE), JsonConvert.SerializeObject(claims));
                var spending = LoadSpending();
                int localPurchases = spending.Count;
                var addedPurchases = spending.Merge(incomingSpending);
                // Keep the receipts until activation so even an interrupted commit can finish resetting equipped items.
                if (spending.Count > 0)
                    File.WriteAllText(Path.Combine(stage, SPENDING_FILE), JsonConvert.SerializeObject(spending));
                if (!preview.RestoresAppearance) appearance = ReadAppearance();
                File.WriteAllText(Path.Combine(stage, PROFILE_FILE), JsonConvert.SerializeObject(appearance));
                var (history, summaries) = IndexHistory(merged);
                history.DanSource = () => dan;
                history.ClaimsSource = () => claims;
                var after = claims.Apply(history);
                var pending = new HashSet<string>(after.Where(goal => goal.State == AchievementState.Claimable).Select(goal => goal.Id));
                preview.ReachedAchievementIds = AchievementIndex.NewlyReached(before, after).Where(pending.Contains).ToList().AsReadOnly();
                var retained = spending.Reconcile(CoinIncome(history, claims), out long balance);
                preview.PurchasesAdded = addedPurchases.Count(retained.ContainsId);
                preview.PurchasesRemoved = localPurchases - (retained.Count - preview.PurchasesAdded);
                preview.Result = new PlayerProfileSnapshot(appearance, history.Read(), dan, () => claims.Rewards(history), retained, balance, debug);
                cancel.ThrowIfCancellationRequested();
                preview.Id = id;
                _previewHistoryLength = bytes;
                _preparedHistory = history;
                _preparedSummaries = summaries;
                _preview = preview;
                return preview;
            }
            catch
            {
                DiscardDirectory(stage);
                throw;
            }
        }

        public PlayerProfileSnapshot ConfirmImport(string previewId)
        {
            RequirePreview(previewId);
            if (HistoryLength() != _previewHistoryLength ||
                SongPackageStorage.ActivePlayerDirectory(_root) != _directory)
            {
                CancelPendingPreview();
                throw new InvalidOperationException("Local player data changed. Preview the backup again.");
            }
            var result = _preview.Result;
            if (!_preview.HasChanges)
            {
                CancelPendingPreview();
                return result;
            }
            History.TransferPendingTo(_preparedHistory);
            ActivateHistory(previewId, _preparedHistory, _preparedSummaries);
            ForgetPreview();
            ReadCoins();
            return result;
        }

        public void CancelImport(string previewId)
        {
            RequirePreview(previewId);
            CancelPendingPreview();
        }

        private void RequirePreview(string id)
        {
            RequireIdle();
            if (_preview == null || _preview.Id != id) throw new InvalidOperationException("Unknown backup preview.");
        }

        private void CancelPendingPreview()
        {
            if (_preview == null) return;
            DiscardDirectory(Path.Combine(Archives, _preview.Id));
            ForgetPreview();
        }

        private void ForgetPreview()
        {
            _preview = null;
            _preparedHistory = null;
            _preparedSummaries = null;
        }

        private static void DiscardDirectory(string directory)
        {
            try { Directory.Delete(directory, true); }
            catch (DirectoryNotFoundException) { }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Profile] Could not clean temporary archive: " + e.Message);
            }
        }

        private long HistoryLength() => File.Exists(HistoryPath) ? new FileInfo(HistoryPath).Length : 0;

        private ProfileImportPreview Merge(string incoming, string merged, CancellationToken cancel)
        {
            var known = new Dictionary<string, string>(StringComparer.Ordinal);
            var missing = new List<int>();
            var conflicts = new List<string>();
            var preview = new ProfileImportPreview();
            bool hasLocalPlays = false;
            using var writer = new StreamWriter(merged, false, ProfileBackupArchive.Utf8);
            if (File.Exists(HistoryPath))
                foreach (string line in ProfileBackupArchive.LocalLines(HistoryPath))
                {
                    cancel.ThrowIfCancellationRequested();
                    // Preserve legacy, unknown fields and even a torn local line verbatim.
                    writer.WriteLine(line);
                    var row = ProfileBackupArchive.TryLocalRow(line);
                    if (row == null) continue;
                    hasLocalPlays = true;
                    string id = (string)row["recordId"];
                    if (!string.IsNullOrWhiteSpace(id)) known.TryAdd(id, line);
                }
            preview.RestoresAppearance = !hasLocalPlays && !File.Exists(ProfilePath);
            int lineNumber = 0;
            foreach (string line in File.ReadLines(incoming, ProfileBackupArchive.Utf8))
            {
                cancel.ThrowIfCancellationRequested();
                lineNumber++;
                var (row, record) = ProfileBackupArchive.ReadHistoryRow(line, lineNumber);
                if (string.IsNullOrWhiteSpace(record.RecordId))
                {
                    // In an empty journal even identical legacy runs can be restored verbatim.
                    // During a merge they have no stable key for deduplication.
                    if (hasLocalPlays) { missing.Add(lineNumber); continue; }
                    writer.WriteLine(line);
                    preview.Added++;
                    continue;
                }
                if (known.TryGetValue(record.RecordId, out string previous))
                {
                    if (JToken.DeepEquals(ProfileBackupArchive.Parse(previous), row)) preview.Duplicates++;
                    else conflicts.Add(record.RecordId);
                    continue;
                }
                writer.WriteLine(line);
                known.Add(record.RecordId, line);
                preview.Added++;
            }
            preview.ConflictingIds = conflicts.AsReadOnly();
            preview.MissingIdLines = missing.AsReadOnly();
            return preview;
        }

    }
}
