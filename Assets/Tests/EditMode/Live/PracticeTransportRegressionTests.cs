using System;
using System.Reflection;
using NUnit.Framework;
using OpenSekai.Shared.Live.Simulation;
using OpenSekai.Shared.Playback;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OpenSekai.Tests.EditMode.Live
{
    public sealed class PracticeTransportRegressionTests
    {
        private bool _previousVisualLatency;
        private float _previousViewLead;

        [SetUp]
        public void SaveCalibration()
        {
            _previousVisualLatency = LiveConfig.HasVisualLatency;
            _previousViewLead = LiveConfig.ViewLeadSeconds;
        }

        [TearDown]
        public void RestoreCalibration()
        {
            LiveConfig.HasVisualLatency = _previousVisualLatency;
            LiveConfig.ViewLeadSeconds = _previousViewLead;
        }

        private sealed class Probe : SoloLiveController
        {
            protected override void OnAwake() { }
            protected override void OnExit() { }
            internal (float logic, float view) Sample(double speed)
            {
                var boot = new FreeLiveBootData(0, "master", 0);
                boot.Practice = new PracticePlan(10, 11, new PracticeTemplate("test", new[] { PracticeStep.Play(1) }), (_, _) => { });
                BootData = boot;
                TimelinePlaybackRate = speed;
                currentMusicTimeMs = 10000;
                timingCompensation = new TimingCompensation(200, 50, 30);
                return (CurrentLogicChartTime, CurrentViewTimeSeconds);
            }
        }

        private sealed class RangeProbe : SoloLiveController
        {
            protected override void OnAwake() { }
            protected override void OnExit() { }
            internal FreeLiveBootData Align(LiveTimelineSpan span, double bgmOffset)
            {
                var boot = new FreeLiveBootData(0, "master", 0);
                boot.MusicData.NativeBgmOffsetSeconds = bgmOffset;
                boot.Practice = new PracticePlan(double.MinValue, null, new PracticeTemplate("test", new[] { PracticeStep.Play(1) }), (_, _) => { });
                BootData = boot;
                timelineSpan = span;
                AlignPracticeRange();
                return boot;
            }
        }

        [TestCase(0d)]
        [TestCase(1.5d)]
        public void ThePracticeBarRunsFromTheInfoPageToTheResultEffect(double bgmOffset)
        {
            var go = new GameObject("RangeProbe");
            try
            {
                // Music 0..120 s, notes 5..110 s on the audio clock: an ordinary live starts at -2 s,
                // when its info page goes away, and plays its result effect at 121 s.
                var span = new LiveTimelineSpan(0f, 120f, 5f, 110f, 1f);
                FreeLiveBootData boot = go.AddComponent<RangeProbe>().Align(span, bgmOffset);
                Assert.That(boot.PracticeMinimum, Is.EqualTo(-2d - bgmOffset).Within(1e-9));
                Assert.That(boot.PracticeMaximum, Is.EqualTo(121d - bgmOffset).Within(1e-9));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // Attach the same logic as the live scene; only replace the physical audio clock and
        // the visual prefab array. Every input below goes through SoloLiveController.OnUpdate.
        private sealed class FrameProbe : SoloLiveController
        {
            private long _nextSourceMs;
            private double _wall;
            protected override void OnAwake() { }
            protected override void OnExit() { }
            protected override void UpdateMusicTime()
            {
                currentMusicTimeMs = _nextSourceMs;
                currentGameTime = _wall;
                RefreshPracticeViewLead();
            }
            internal void Begin(LiveHarness harness, MusicScore score, bool practice = true, double bgmOffset = 0)
            {
                var boot = new FreeLiveBootData(0, "master", 0);
                boot.MusicData.MusicScore = score;
                boot.MusicData.NativeBgmOffsetSeconds = bgmOffset;
                if (practice)
                {
                    boot.Practice = new PracticePlan(0, 1, new PracticeTemplate("take", new[] { PracticeStep.Play(1) }), (_, _) => { });
                    boot.ResolvePracticeRange(2);
                }
                BootData = boot;
                var views = harness.Logic.Session.Views ?? Array.Empty<LiveViewBase>();
                if (score.EventArray != null) harness.Logic.Session.Bind(boot, views);
                musicLength = 2000;
                const BindingFlags FIELDS = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(SoloLiveController).GetField("_liveLogic", FIELDS).SetValue(this, harness.Logic);
                typeof(SoloLiveController).GetField("_liveViews", FIELDS).SetValue(this, views);
                OnRhythmGameStart();
            }
            internal void Calibrate(float visual, float judge)
            {
                timingCompensation = new TimingCompensation(0, visual, judge);
                LiveConfig.HasVisualLatency = visual != 0;
                RefreshPracticeViewLead();
            }
            internal void ChangeRate(double rate, double wall) => ChangePracticeRate(rate, wall);
            // The take has left for its result effect, as a skipped outro leaves it; then the keys are pressed.
            internal bool PracticeOpensAfterLeaving()
            {
                state = LiveControllerState.Finish;
                OnBackKey();
                Pause();
                var practice = typeof(SoloLiveController).GetField("_practice", BindingFlags.NonPublic | BindingFlags.Instance)
                    .GetValue(this);
                return (bool)practice.GetType().GetProperty("Paused").GetValue(practice);
            }
            internal void Frame(long sourceMs, double wall)
            {
                _nextSourceMs = sourceMs;
                _wall = wall;
                OnUpdate();
            }
        }

        private sealed class FeedbackView : LiveViewBase
        {
            internal int Judgments;
            internal float ChartTime;
            internal bool Spawned;
            public override void SpawnNote(NoteBase note) => Spawned = true;
            public override void JudgmentNote(NoteBase note) => Judgments++;
            internal override void OnUpdateFrame(float musicTime, float chartTime) => ChartTime = chartTime;
        }

        [TestCase(-100, 30, 70)]
        [TestCase(-100, 100, 0)]
        [TestCase(-100, 150, 0)]
        [TestCase(-100, -50, 150)]
        [TestCase(50, -100, 50)]
        [TestCase(100, -100, 0)]
        [TestCase(100, 100, 0)]
        [TestCase(-200, -200, 400)]
        public void CombinedOffsetsShowAPerfectOnceAtTheCorrectFrame(int visual, int judge, int waitMs)
        {
            using var harness = new LiveHarness();
            const long PRESS = 2502;
            const double ORIGIN = 1.5;
            float target = (float)((PRESS - judge) / 1000d - ORIGIN);
            NormalNote Key(int id, float time) => new(new MusicScoreInfo { time = time, speedRatio = 1 }, id, 4, 4,
                NoteCategory.Normal, 1, NoteType.Default, 0);
            var key = Key(1, target);
            var score = new MusicScore(null, null, new NoteBase[] { key, Key(2, 3) });
            var host = new GameObject();
            try
            {
                var view = host.AddComponent<FeedbackView>();
                harness.Arrange(score);
                harness.BindViews(view);
                var probe = host.AddComponent<FrameProbe>();
                probe.Begin(harness, score, practice: false, bgmOffset: ORIGIN);
                probe.Calibrate(visual, judge);
                probe.Frame(PRESS - 300, 10.002);
                harness.AddTouch(1, LiveConfig.JudgmentPositions[4], 10.302);
                probe.Frame(PRESS, 10.302);
                Assert.That(key.Result, Is.EqualTo(NoteResult.Perfect));
                Assert.That(key.TimingSample, Is.EqualTo(target));
                Assert.That(view.ChartTime, Is.EqualTo((float)((PRESS + visual) / 1000d - ORIGIN)));
                Assert.That(view.Judgments, Is.EqualTo(waitMs == 0 ? 1 : 0));
                harness.Source.Clear();
                if (waitMs > 0)
                {
                    probe.Frame(PRESS + waitMs - 1, 10.302 + (waitMs - 1) / 1000d);
                    Assert.That(view.Judgments, Is.Zero);
                    probe.Frame(PRESS + waitMs, 10.302 + waitMs / 1000d);
                    Assert.That(view.Judgments, Is.EqualTo(1));
                }
                probe.Frame(PRESS + waitMs + 20, 10.322 + waitMs / 1000d);
                Assert.That(view.Judgments, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void LeadingPictureDrawsAKeyBeforeItsLogicDisplayWindowOpens()
        {
            using var harness = new LiveHarness();
            var key = new NormalNote(new MusicScoreInfo { time = 2, speedRatio = 1 }, 1, 4, 4,
                NoteCategory.Normal, 1, NoteType.Default, 0);
            var score = new MusicScore(null, null, new NoteBase[] { key });
            var host = new GameObject();
            try
            {
                var view = host.AddComponent<FeedbackView>();
                harness.Arrange(score, displayTimeOffset: 1f);
                harness.BindViews(view);
                var probe = host.AddComponent<FrameProbe>();
                probe.Begin(harness, score, practice: false);
                probe.Calibrate(100, 150);
                probe.Frame(950, 10);
                Assert.That(view.Spawned, Is.True);
                Assert.That(LiveConfig.ViewProgressOf(key, view.ChartTime), Is.EqualTo(.05f).Within(.00001));
                Assert.That(key.State, Is.EqualTo(NoteState.Wait));
                Assert.That(harness.Logic.Input.JudgmentNotes, Has.No.Member(key));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void PracticeCutDisplaysTheLastDueVerdictAcrossARateChange()
        {
            using var harness = new LiveHarness();
            var key = new NormalNote(new MusicScoreInfo { time = .833f, speedRatio = 1 }, 1, 4, 4,
                NoteCategory.Normal, 1, NoteType.Default, 0);
            var score = new MusicScore(null, null, new NoteBase[] { key });
            var host = new GameObject();
            try
            {
                var view = host.AddComponent<FeedbackView>();
                harness.Arrange(score);
                harness.BindViews(view);
                var probe = host.AddComponent<FrameProbe>();
                probe.Begin(harness, score);
                probe.Calibrate(-100, 50);
                probe.ChangeRate(2, 100.935);
                probe.Frame(850, 100.925);
                harness.AddTouch(1, LiveConfig.JudgmentPositions[4], 100.948);
                probe.Frame(896, 100.948);
                Assert.That(key.Result, Is.EqualTo(NoteResult.Perfect));
                Assert.That(view.Judgments, Is.Zero);
                harness.Source.Clear();
                // Cut at wall 101.000. The projected view is .835 there, but using the
                // clock difference at delivery (101.020) would only reach .815.
                probe.Frame(1040, 101.020);
                Assert.That(view.Judgments, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [TestCase(.995f, .995d, 1000, true)]
        [TestCase(1f, .985d, 990, false)]
        [TestCase(1.030f, .985d, 990, false)]
        [TestCase(.995f, 1.005d, 1010, false)]
        public void SegmentJudgesOnlyRealTouchesAndNotesInsideItsHalfOpenInterval(float noteTime,
            double sampleTime, long deliveryMs, bool shouldJudge)
        {
            using var harness = new LiveHarness();
            var info = new MusicScoreInfo(0, 0, noteTime, 120, 4, 1, 1);
            var note = new NormalNote(info, 1, 4, 4, NoteCategory.Normal, 1, NoteType.Default, 0);
            var score = new MusicScore(null, null, new NoteBase[] { note });
            harness.Arrange(score);
            harness.BindViews();
            var obj = new GameObject();
            try
            {
                var probe = obj.AddComponent<FrameProbe>();
                probe.Begin(harness, score);
                probe.Frame(950, 100.95);
                harness.AddTouch(1, LiveConfig.JudgmentPositions[4], 100 + sampleTime);
                probe.Frame(deliveryMs, 100 + deliveryMs / 1000d);
                Assert.That(note.Result != NoteResult.None, Is.EqualTo(shouldJudge));
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [Test]
        public void LastFrameExecutesTheEventBeforeTheCutAndLeavesTheEndEventPending()
        {
            using var harness = new LiveHarness();
            var before = new EventBase(new MusicScoreInfo(0, 0, .996f, 120, 4, 1, 1));
            var end = new EventBase(new MusicScoreInfo(0, 0, 1, 120, 4, 1, 1));
            var score = new MusicScore(null, new[] { before, end }, Array.Empty<NoteBase>());
            var obj = new GameObject();
            try
            {
                var probe = obj.AddComponent<FrameProbe>();
                probe.Begin(harness, score);
                probe.Frame(950, 100.95);
                probe.Frame(1000, 101);
                Assert.That(before.State, Is.EqualTo(EventState.Done));
                Assert.That(end.State, Is.EqualTo(EventState.Wait));
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [Test]
        public void PracticeControlsStayClosedOnceTheTakeHasLeftForItsResultEffect()
        {
            using var harness = new LiveHarness();
            var score = new MusicScore(null, null, Array.Empty<NoteBase>());
            var obj = new GameObject();
            try
            {
                var probe = obj.AddComponent<FrameProbe>();
                probe.Begin(harness, score);
                probe.Frame(500, 100.5);
                Assert.That(probe.PracticeOpensAfterLeaving(), Is.False,
                    "the back key and the pause call must not hold a practice that is already showing its result effect");
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [TestCase(.5d)]
        [TestCase(2d)]
        public void DeviceOffsetsRemainWallTimeWhenMusicSpeedChanges(double speed)
        {
            var obj = new GameObject();
            try
            {
                var clocks = obj.AddComponent<Probe>().Sample(speed);
                // Practice clock 10 is source second 10. Subtract 200 ms of physical output
                // latency before computing the visual (+50) and input (-30) corrections.
                Assert.That(clocks.logic, Is.EqualTo(10 - .230 * speed).Within(.00001));
                Assert.That(clocks.view, Is.EqualTo(10 - .150 * speed).Within(.00001));
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [Test]
        public void EarlyPresentationClockCannotCutAudioBeforeTheScheduledSample()
        {
            const long END = 11000;
            Assert.That(SoloLiveController.LimitPracticeTimeMs(11031, END, 55.8, 55.85), Is.LessThan(END),
                "PracticePlayback sees this time and pauses the source as soon as it reaches the segment end");
            Assert.That(SoloLiveController.LimitPracticeTimeMs(10901, END, 55.85, 55.85), Is.EqualTo(END));
            Assert.That(SoloLiveController.LimitPracticeTimeMs(11031, END, 55.8, double.PositiveInfinity), Is.EqualTo(END));
        }

        [Test]
        public void RateChangesInsideDeviceLatencyWindowsUseOnlyTimeActuallyPlayedAtEachSpeed()
        {
            var history = new PracticeRateHistory(1);
            history.Change(10, 2);
            history.Change(10.05, .5);
            Assert.That(history.Distance(9.9, 10.15), Is.EqualTo(.1 + .1 + .05).Within(1e-9));
            Assert.That(history.Distance(10.15, 9.9), Is.EqualTo(-.25).Within(1e-9));
            // A late sample acquired before the rate switch belongs to the old portion of the
            // timeline, even when the current device delay puts the whole interval in the past.
            using var h = new LiveHarness();
            h.Arrange(new MusicScore(null, null, Array.Empty<NoteBase>()));
            h.Logic.Clock.Rates = history;
            h.Logic.Clock.InputWallOffset = -.1;
            h.OnUpdate(100, 10.15);
            Assert.That(h.Logic.ResolveInputMusicTime(10.05), Is.EqualTo(99.85).Within(.00001));
            history.Reset(3);
            Assert.That(history.Distance(9.9, 10.15), Is.EqualTo(.75).Within(1e-9));
        }

        [Test]
        public void ScrubbingKeepsTheMouseButtonHeldAcrossMultipleSeeks()
        {
            using var h = new LiveHarness();
            h.Arrange(new MusicScore(null, null, Array.Empty<NoteBase>()));
            var mouse = Mouse.current;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            InputSystem.Update();
            Assert.That(mouse.leftButton.isPressed, Is.True);
            h.Logic.SeekPractice(1);
            h.Logic.SeekPractice(2);
            Assert.That(mouse.leftButton.isPressed, Is.True);
        }
    }
}
