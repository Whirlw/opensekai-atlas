using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using OpenSekai.App.UI;
using OpenSekai.Infrastructure.Sonolus;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.EditMode.Sonolus
{
    public sealed class RemoteCoversTests
    {
        private double _now;
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _now = 100;
            _tempDirectory = Path.Combine(Path.GetTempPath(), "OpenSekai-RemoteCovers-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }

        [Test]
        public void CoverRateLimiterLimitsConcurrencyPerHost()
        {
            var limiter = new RemoteCovers.CoverRateLimiter(() => _now);
            var leases = new List<IDisposable>();
            for (int i = 0; i < RemoteCovers.MAX_PARALLEL; i++)
            {
                leases.Add(limiter.TryEnter("charts.test"));
            }

            Assert.That(leases, Has.None.Null);
            Assert.That(limiter.TryEnter("charts.test"), Is.Null, "additional covers wait for an in-flight download");
            Assert.That(limiter.TryEnter("other.test"), Is.Not.Null, "another host has its own limit");

            leases[0].Dispose();
            leases[0].Dispose();
            Assert.That(limiter.TryEnter("charts.test"), Is.Not.Null);
            Assert.That(limiter.TryEnter("charts.test"), Is.Null, "disposing a lease twice frees one slot");
        }

        [Test]
        public void CoverRateLimiterAllowsBurstThenRefillsAtConfiguredRate()
        {
            var limiter = new RemoteCovers.CoverRateLimiter(() => _now);
            int allowed = 0;
            for (int i = 0; i < 20; i++)
            {
                using IDisposable lease = limiter.TryEnter("charts.test");
                if (lease == null)
                {
                    break;
                }

                allowed++;
            }

            Assert.That(allowed, Is.EqualTo((int)RemoteCovers.RATE_BURST));
            Assert.That(limiter.TryEnter("charts.test"), Is.Null);

            _now += 1;
            int refilled = 0;
            while (true)
            {
                using IDisposable lease = limiter.TryEnter("charts.test");
                if (lease == null)
                {
                    break;
                }

                refilled++;
            }

            Assert.That(refilled, Is.EqualTo((int)RemoteCovers.RATE_PER_SECOND));
        }

        [Test]
        public void CancellingAllWaitersCancelsTheSharedDownloadAndAllowsRetry()
        {
            var server = SonolusServerAddress.Parse("charts.test");
            var cover = new SonolusSrl("abcdef0123456789abcdef0123456789abcdef01", "/covers/a.png");
            var tokens = new List<CancellationToken>();
            var pendingDownloads = new List<UniTaskCompletionSource<byte[]>>();

            using var covers = new RemoteCovers(_tempDirectory, (_, _, token) =>
            {
                tokens.Add(token);
                var source = new UniTaskCompletionSource<byte[]>();
                pendingDownloads.Add(source);
                return source.Task.AttachExternalCancellation(token);
            }, () => _now);

            using var firstCts = new CancellationTokenSource();
            using var secondCts = new CancellationTokenSource();
            UniTask<string> first = covers.FetchAsync(server, cover, firstCts.Token);
            UniTask<string> second = covers.FetchAsync(server, cover, secondCts.Token);

            Assert.That(tokens, Has.Count.EqualTo(1), "concurrent callers share one download");
            Assert.That(tokens[0].IsCancellationRequested, Is.False);

            firstCts.Cancel();
            Assert.Throws<OperationCanceledException>(() => first.GetAwaiter().GetResult());
            Assert.That(tokens[0].IsCancellationRequested, Is.False, "another caller is still waiting");

            secondCts.Cancel();
            Assert.Throws<OperationCanceledException>(() => second.GetAwaiter().GetResult());
            Assert.That(tokens[0].IsCancellationRequested, Is.True, "download cancels once every caller cancels");

            using var thirdCts = new CancellationTokenSource();
            UniTask<string> third = covers.FetchAsync(server, cover, thirdCts.Token);
            Assert.That(tokens, Has.Count.EqualTo(2), "a later caller starts a fresh download");
            Assert.That(tokens[1].IsCancellationRequested, Is.False);
            thirdCts.Cancel();
            Assert.Throws<OperationCanceledException>(() => third.GetAwaiter().GetResult());
        }

        [Test]
        public void CachedCoverOnDiskBypassesDownloaderAndRateLimiter()
        {
            var server = SonolusServerAddress.Parse("charts.test");
            var cover = new SonolusSrl("0123456789abcdef0123456789abcdef01234567", "/covers/cached.png");
            string cachedPath = SonolusCoverCache.PathOf(_tempDirectory, server, cover);
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllBytes(cachedPath, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

            int downloads = 0;
            using var covers = new RemoteCovers(_tempDirectory, (_, _, _) =>
            {
                downloads++;
                return UniTask.FromResult(Array.Empty<byte>());
            }, () => _now);

            string resolved = covers.FetchAsync(server, cover, default).GetAwaiter().GetResult();
            Assert.That(resolved, Is.EqualTo(cachedPath));
            Assert.That(downloads, Is.Zero);
        }

        // A cover whose bytes match its SHA-1 is one file, whatever URL (signed, mirrored, another level) serves it.
        [UnityTest]
        public IEnumerator ACoverThatMatchesItsSha1IsSharedByEveryUrlServingIt() => UniTask.ToCoroutine(async () =>
        {
            var server = SonolusServerAddress.Parse("charts.test");
            byte[] png = Png(1);
            string sha1 = SonolusLevelInstaller.Sha1Hex(png);
            int downloads = 0;
            using var covers = new RemoteCovers(_tempDirectory, (_, _, _) =>
            {
                downloads++;
                return UniTask.FromResult(png);
            }, () => _now);

            var signed = new SonolusSrl(sha1, "/covers/a.png?signature=1");
            string first = await covers.FetchAsync(server, signed, default);
            string second = await covers.FetchAsync(SonolusServerAddress.Parse("mirror.test"),
                new SonolusSrl(sha1.ToUpperInvariant(), "/covers/a.png?signature=2"), default);

            Assert.That(downloads, Is.EqualTo(1));
            Assert.That(first, Is.EqualTo(SonolusCoverCache.VerifiedPathOf(_tempDirectory, signed)));
            Assert.That(File.GetLastWriteTimeUtc(first).Ticks % TimeSpan.TicksPerSecond, Is.Zero,
                "a stored cover's write time is in whole seconds, as utime() keeps it on a phone");
            Assert.That(second, Is.EqualTo(first));

            var stale = new SonolusSrl(new string('0', 40), "/covers/b.png");
            string third = await covers.FetchAsync(server, stale, default);
            Assert.That(downloads, Is.EqualTo(2));
            Assert.That(third, Is.EqualTo(SonolusCoverCache.PathOf(_tempDirectory, server, stale)),
                "bytes that do not match their SHA-1 stay scoped to their URL");
        });

        // Updating from 1.1.3 does not download the covers it already kept under their bare hash again.
        [UnityTest]
        public IEnumerator ACoverThe113CacheKeptIsCheckedAndTakenOver() => UniTask.ToCoroutine(async () =>
        {
            var server = SonolusServerAddress.Parse("charts.test");
            byte[] png = Png(2);
            var kept = new SonolusSrl(SonolusLevelInstaller.Sha1Hex(png), "/covers/kept.png");
            var wrong = new SonolusSrl(SonolusLevelInstaller.Sha1Hex(Png(3)), "/covers/wrong.png");
            Directory.CreateDirectory(_tempDirectory);
            string keptLegacy = SonolusCoverCache.LegacyPathOf(_tempDirectory, kept, ".img");
            string wrongLegacy = SonolusCoverCache.LegacyPathOf(_tempDirectory, wrong, ".img");
            File.WriteAllBytes(keptLegacy, png);
            File.WriteAllBytes(wrongLegacy, png);
            var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(keptLegacy, old);
            File.SetLastAccessTimeUtc(keptLegacy, old);
            int downloads = 0;
            using var covers = new RemoteCovers(_tempDirectory, (_, _, _) =>
            {
                downloads++;
                return UniTask.FromResult(Png(3));
            }, () => _now);

            string adopted = await covers.FetchAsync(server, kept, default);
            Assert.That(downloads, Is.Zero);
            Assert.That(adopted, Is.EqualTo(SonolusCoverCache.VerifiedPathOf(_tempDirectory, kept)));
            Assert.That(File.ReadAllBytes(adopted), Is.EqualTo(png));
            Assert.That(File.Exists(keptLegacy), Is.False);
            Assert.That(SonolusCoverCache.LastUsedUtc(new FileInfo(adopted)), Is.GreaterThan(DateTime.UtcNow.AddMinutes(-5)),
                "a cover taken over is marked used, so the next trim does not pick it first");

            string downloaded = await covers.FetchAsync(server, wrong, default);
            Assert.That(downloads, Is.EqualTo(1), "a kept file that is not the declared cover is downloaded again");
            Assert.That(File.Exists(wrongLegacy), Is.False);
            Assert.That(File.ReadAllBytes(downloaded), Is.EqualTo(Png(3)));
        });

        // A cover downloaded again after the trim deleted it must not hit the failed load of the deleted file.
        [Test]
        public void ACoverWrittenAgainGetsANewThumbnailKey()
        {
            Directory.CreateDirectory(_tempDirectory);
            string path = Path.Combine(_tempDirectory, "cover.img");
            long missing = RemoteCovers.VersionOf(path);
            File.WriteAllBytes(path, Png(4));
            File.SetLastWriteTimeUtc(path, new DateTime(2026, 12, 7, 10, 0, 0, 500, DateTimeKind.Utc));
            RemoteCovers.StampWritten(path);
            long written = RemoteCovers.VersionOf(path);
            Assert.That(written, Is.Not.EqualTo(missing));
            Assert.That(File.GetLastWriteTimeUtc(path), Is.EqualTo(new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc)));

            File.Delete(path);
            File.WriteAllBytes(path, Png(4));
            RemoteCovers.StampWritten(path);
            Assert.That(RemoteCovers.VersionOf(path), Is.Not.EqualTo(written));
        }

        private static byte[] Png(byte seed) => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, seed };

        // P3-24: the thumbnails are named after the cover's write time, so a reuse marks the access time instead.
        [Test]
        public void ReusingACachedCoverKeepsTheWriteTimeItsThumbnailsAreNamedAfter()
        {
            var server = SonolusServerAddress.Parse("charts.test");
            var cover = new SonolusSrl("0123456789abcdef0123456789abcdef01234567", "/covers/cached.png");
            string cachedPath = SonolusCoverCache.PathOf(_tempDirectory, server, cover);
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllBytes(cachedPath, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            DateTime written = DateTime.UtcNow.AddHours(-3);
            File.SetLastWriteTimeUtc(cachedPath, written);
            File.SetLastAccessTimeUtc(cachedPath, written);
            string[] before = RemoteCovers.ThumbnailsOf(cachedPath, 8, written.Ticks).ToArray();

            using var covers = new RemoteCovers(_tempDirectory, (_, _, _) => UniTask.FromResult(Array.Empty<byte>()), () => _now);
            covers.FetchAsync(server, cover, default).GetAwaiter().GetResult();
            SonolusCoverCache.TryRead(_tempDirectory, server, cover);

            var file = new FileInfo(cachedPath);
            Assert.That(file.LastWriteTimeUtc, Is.EqualTo(written));
            Assert.That(SonolusCoverCache.LastUsedUtc(file), Is.GreaterThan(written.AddHours(1)), "the reuse is still seen by the trim");
            Assert.That(RemoteCovers.ThumbnailsOf(cachedPath, file.Length, file.LastWriteTimeUtc.Ticks), Is.EqualTo(before));
        }

        // P3-24: covers and their thumbnails share the quota, a deleted cover takes its thumbnails, orphans go first.
        [Test]
        public void TrimCountsThumbnailsAndDeletesThemWithTheirCover()
        {
            string covers = Path.Combine(_tempDirectory, "covers");
            string thumbnails = Path.Combine(_tempDirectory, "thumbnails");
            Directory.CreateDirectory(covers);
            Directory.CreateDirectory(thumbnails);
            var paths = new string[3];
            var names = new string[3][];
            DateTime now = DateTime.UtcNow;
            for (int i = 0; i < paths.Length; i++)
            {
                paths[i] = Path.Combine(covers, "cover" + i + ".img");
                File.WriteAllBytes(paths[i], new byte[100]);
                DateTime used = now.AddMinutes(-30 + i * 10);
                File.SetLastWriteTimeUtc(paths[i], used.AddHours(-1));
                File.SetLastAccessTimeUtc(paths[i], used);
                names[i] = ThumbnailsOf(paths[i]).ToArray();
                foreach (string name in names[i])
                {
                    File.WriteAllBytes(Path.Combine(thumbnails, name), new byte[50]);
                }
            }
            string orphan = Path.Combine(thumbnails, "0000000000000000.thumb");
            File.WriteAllBytes(orphan, new byte[50]);

            // 300 bytes of covers and 300 of their thumbnails: over 450 until the cover used longest ago goes.
            RemoteCovers.TrimCache(covers, null, thumbnails, 450);

            Assert.That(File.Exists(orphan), Is.False, "a thumbnail of no cover goes first");
            Assert.That(File.Exists(paths[0]), Is.False);
            Assert.That(names[0].Select(name => File.Exists(Path.Combine(thumbnails, name))), Has.All.False,
                "the deleted cover's thumbnails go with it");
            Assert.That(File.Exists(paths[1]) && File.Exists(paths[2]), Is.True);
            Assert.That(names[2].Select(name => File.Exists(Path.Combine(thumbnails, name))), Has.All.True);

            // The cover just stored stays even when it is the one used longest ago.
            File.SetLastAccessTimeUtc(paths[1], now.AddDays(-1));
            RemoteCovers.TrimCache(covers, paths[1], thumbnails, 250);
            Assert.That(File.Exists(paths[1]), Is.True);
            Assert.That(File.Exists(paths[2]), Is.False);
        }

        private static IEnumerable<string> ThumbnailsOf(string coverPath)
        {
            var file = new FileInfo(coverPath);
            return RemoteCovers.ThumbnailsOf(coverPath, file.Length, file.LastWriteTimeUtc.Ticks);
        }
    }
}
