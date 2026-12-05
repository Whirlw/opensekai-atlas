using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// Two bugs in a row came from reading a value that was not the clock: a cached
	/// <c>OffsetJudgeTime</c> that had never been refreshed, and <c>Time.frameCount</c> which counts
	/// engine frames instead of seconds. This test is a ratchet: it forbids the patterns from coming
	/// back, so the next person cannot reintroduce them by accident.
	/// </summary>
	[TestFixture]
	public class SingleTimeSourceTests
	{
		private static readonly string[] _offsetJudgeTimeReaders =
		{
			// The declaration, the refresh in Excute, the pool reset, and the pair note helper that
			// keeps the cache for the view. Nothing on the judging path may read it.
			"NoteBase.cs",
			"LiveUtility.cs",
		};

		private static readonly string[] _frameCountUsers =
		{
			// ReferenceFrame documents the constant; the two views only use the frame number to dedupe
			// feedback inside a single displayed frame, which is a rendering concern.
			"ReferenceFrame.cs",
			"JudgmentView.cs",
			"TapEffectView.cs",
			// The capture exports the frame as a correlation key. Durations use realtime seconds.
			"LatencyCapture.cs",
			// BeginFrame only skips a second anchor update in the same rendered frame; the anchor is
			// computed from the audio clock and the engine time it is given, not from the frame count.
			"NextSekaiSoundOutput.cs",
		};

		private static IEnumerable<FileInfo> RuntimeSources()
		{
			string root = Path.Combine(Application_dataPath(), "Game", "Runtime");
			foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
			{
				yield return new FileInfo(path);
			}
		}

		private static string Application_dataPath()
		{
			return UnityEngine.Application.dataPath;
		}

		[Test]
		public void OnlyTheOwnerRefreshesTheCachedJudgeOffset()
		{
			var offenders = new List<string>();
			foreach (FileInfo file in RuntimeSources())
			{
				if (Array.IndexOf(_offsetJudgeTimeReaders, file.Name) >= 0)
				{
					continue;
				}

				string text = File.ReadAllText(file.FullName);
				if (text.Contains(".OffsetJudgeTime"))
				{
					offenders.Add(file.Name);
				}
			}

			Assert.That(offenders, Is.Empty,
				"Judge against the clock (NoteBase.JudgeOffsetAt / MusicScoreInfo.time), not the cached OffsetJudgeTime: " +
				string.Join(", ", offenders));
		}

		[Test]
		public void JudgingNeverCountsEngineFrames()
		{
			var offenders = new List<string>();
			string interfaceRoot = Path.GetFullPath(Path.Combine(Application_dataPath(), "Game", "Runtime", "OpenSekai", "App", "UI"))
				+ Path.DirectorySeparatorChar;
			foreach (FileInfo file in RuntimeSources())
			{
				if (Array.IndexOf(_frameCountUsers, file.Name) >= 0)
				{
					continue;
				}

				// Interface pages spread their building over rendered frames on purpose (one step per
				// frame, so a tap stays under budget). They judge nothing, so the frame is the right unit.
				if (Path.GetFullPath(file.FullName).StartsWith(interfaceRoot, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				string text = File.ReadAllText(file.FullName);
				if (file.Name == "BaseLiveController.cs")
				{
					// Autoplay samples its DSP clock once per rendered frame. Only the cache check
					// and stamp may read the frame counter; all timing calculations are still checked.
					text = text.Replace("if (_noteClockFrame != Time.frameCount)", string.Empty)
						.Replace("_noteClockFrame = Time.frameCount;", string.Empty);
				}
				if (text.Contains("Time.frameCount"))
				{
					offenders.Add(file.Name);
				}
			}

			Assert.That(offenders, Is.Empty,
				"Engine frames are not a time base (1 frame is 6 ms at 165 Hz and 17 ms at 60). Use ReferenceFrame: " +
				string.Join(", ", offenders));
		}
	}
}
