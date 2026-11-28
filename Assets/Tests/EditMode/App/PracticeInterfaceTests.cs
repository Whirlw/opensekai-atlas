using System;
using System.Globalization;
using NUnit.Framework;
using OpenSekai.App.UI;
using OpenSekai.Shared.Playback;
using Sekai.Core.Live;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OpenSekai.Tests.EditMode
{
    public sealed class PracticeInterfaceTests
    {
        [TestCase("", "", 0d, null)]
        [TestCase("", "3.25", 0d, 3.25d)]
        [TestCase("-0.5", "12", -0.5d, 12d)]
        [TestCase("0.5001", "", 0.5001d, null)]
        public void RangeAcceptsChartSecondsAndOpenEndedSegments(string from, string to, double start, double? end)
        {
            Assert.That(PracticeForm.ReadRange(from, to), Is.EqualTo((start, end)));
        }

        [TestCase("1:02.5", 62.5d)]
        [TestCase(" 0:05 ", 5d)]
        [TestCase("2：00", 120d)]
        [TestCase("10:00.125", 600.125d)]
        public void TimesReadAsMinutesAndSeconds(string text, double seconds) =>
            Assert.That(PracticeForm.Seconds(text), Is.EqualTo(seconds));

        [TestCase("1:60")]
        [TestCase("1:")]
        [TestCase(":30")]
        [TestCase("1:2:3")]
        [TestCase("-1:00")]
        [TestCase("1:-5")]
        [TestCase("a:05")]
        public void MalformedMinutesAreRefused(string text) =>
            Assert.Throws<FormatException>(() => PracticeForm.Seconds(text));

        [TestCase(62.437d, "1:02.437")]
        [TestCase(5d, "0:05")]
        [TestCase(119.9996d, "2:00")]
        [TestCase(-0.5d, "-0.5")]
        public void TimesAreShownAsMinutesAndReadBack(double seconds, string text)
        {
            Assert.That(PracticeForm.Time(seconds), Is.EqualTo(text));
            Assert.That(PracticeForm.Seconds(text), Is.EqualTo(seconds).Within(0.0005d));
        }

        [Test]
        public void ClipLinesDescribeTheRangeItsLengthAndTheSteps()
        {
            Assert.That(PracticeForm.Range(62.4d, 75.8d), Is.EqualTo("1:02.4 – 1:15.8"));
            Assert.That(PracticeForm.Range(0d, null), Is.EqualTo("0:00 – 谱尾"));
            Assert.That(PracticeForm.Length(62.4d, 75.8d), Is.EqualTo("13.4 秒"));
            Assert.That(PracticeForm.Length(0d, null), Is.Null);
            var template = PracticeForm.ReadSequence("热身", "0.5x, 2s, 1x");
            Assert.That(PracticeForm.Describe(template), Is.EqualTo("0.5x → 休息 2s → 1x"));
        }

        [TestCase("4.2", "4.2")]
        [TestCase("5", "-3")]
        [TestCase("Infinity", "")]
        [TestCase("0", "NaN")]
        public void InvalidRangeCannotLaunch(string from, string to) =>
            Assert.Throws<FormatException>(() => PracticeForm.ReadRange(from, to));

        [Test]
        public void SequenceEditorRoundTripsRatesAndTimedRestsIndependentOfDeviceLocale()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var template = PracticeForm.ReadSequence("渐快", "0.5×， 2S, 0.7123456X, 0.250000000001s");
                Assert.That(template.Steps.Count, Is.EqualTo(4));
                Assert.That(template.Steps[0].Speed, Is.EqualTo(0.5f));
                Assert.That(template.Steps[1].RestSeconds, Is.EqualTo(2d));
                var restored = PracticeForm.ReadSequence(template.Name, PracticeForm.FormatSequence(template));
                Assert.That(restored.Steps[2].Speed, Is.EqualTo(template.Steps[2].Speed));
                Assert.That(restored.Steps[3].RestSeconds, Is.EqualTo(template.Steps[3].RestSeconds));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        [TestCase("1x,")]
        [TestCase("0x")]
        [TestCase("NaNx")]
        [TestCase("Infinityx")]
        [TestCase("2s")]
        [TestCase("1x, -2s")]
        [TestCase("1x, 0s")]
        [TestCase("1z")]
        public void InvalidSequenceIsRejectedAsAWhole(string sequence) =>
            Assert.Throws<FormatException>(() => PracticeForm.ReadSequence("模板", sequence));

        [Test]
        public void MultiplayerAndClipsAreOnTheLeftAndProfileIsOnTheRight()
        {
            int library = HomeView.PageOf(HomeDestination.Library);
            Assert.That(HomeView.PageOf(HomeDestination.Profile), Is.EqualTo(library + 1));
            Assert.That(HomeView.PageOf(HomeDestination.Multiplayer), Is.EqualTo(library - 1));
            Assert.That(HomeView.PageOf(HomeDestination.Clips), Is.EqualTo(library - 1));
            Assert.That((int)HomeDestination.Multiplayer % 3, Is.Zero);
        }

        [Test]
        public void DeathLocksAutomaticAndPracticeWhileConstantScrollStacks()
        {
            LibraryMode previous = LibraryModes.Selected;
            void Clear()
            {
                foreach (var mode in new[] { LibraryMode.Auto, LibraryMode.Practice, LibraryMode.ConstantScroll })
                    if (LibraryModes.Enabled(mode)) LibraryModes.Toggle(mode);
                // 死亡's slot steps through 死亡 and 完美 before it is off again.
                while (LibraryModes.Enabled(LibraryMode.Death | LibraryMode.Perfect)) LibraryModes.Toggle(LibraryMode.Death);
            }
            try
            {
                Clear();
                LibraryModes.Toggle(LibraryMode.Death);
                Assert.That(LibraryModes.Unranked, Is.False);
                LibraryModes.Toggle(LibraryMode.Practice);
                LibraryModes.Toggle(LibraryMode.Auto);
                Assert.That(LibraryModes.Selected, Is.EqualTo(LibraryMode.Death));
                LibraryModes.Toggle(LibraryMode.ConstantScroll);
                Assert.That(LibraryModes.Unranked, Is.True);
                LibraryModes.Toggle(LibraryMode.Death);
                Assert.That(LibraryModes.Selected, Is.EqualTo(LibraryMode.Perfect | LibraryMode.ConstantScroll));
                Assert.That(LibraryModes.Shown(LibraryMode.Death), Is.EqualTo(LibraryMode.Perfect));
                Assert.That(LibraryModes.Locked(LibraryMode.Auto), Is.True);
                LibraryModes.Toggle(LibraryMode.Death);
                Assert.That(LibraryModes.Selected, Is.EqualTo(LibraryMode.ConstantScroll));
                LibraryModes.Toggle(LibraryMode.Practice);
                LibraryModes.Toggle(LibraryMode.Auto);
                Assert.That(LibraryModes.Locked(LibraryMode.Death), Is.True);
                Assert.That(LibraryModes.Selected, Is.EqualTo(LibraryMode.Practice | LibraryMode.Auto | LibraryMode.ConstantScroll));
            }
            finally
            {
                Clear();
                foreach (var mode in new[] { LibraryMode.Auto, LibraryMode.Practice, LibraryMode.ConstantScroll })
                    if ((previous & mode) != 0) LibraryModes.Toggle(mode);
                if ((previous & (LibraryMode.Death | LibraryMode.Perfect)) != 0) LibraryModes.Toggle(LibraryMode.Death);
                if ((previous & LibraryMode.Perfect) != 0) LibraryModes.Toggle(LibraryMode.Death);
            }
        }

        [Test]
        public void PlayingPracticeKeepsThePauseMenuHiddenAndLeavesTheLaneTouchable()
        {
            var root = new GameObject("Live");
            try
            {
                PracticeLiveControls.Create(root.transform, new Controls { Paused = false });
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                Assert.That(view.transform.Find("PauseMenu").gameObject.activeSelf, Is.False);
                Assert.That(view.ContainsControl(Vector2.zero), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private sealed class Area : IPracticeInputArea
        {
            public bool ContainsControl(Vector2 point) => point.y > 100f;
        }

        [Test]
        public void UiGestureRemainsCapturedAfterSeekingAndLaneGesturesRemainPlayable()
        {
            var collector = new LiveInputCollector(4) { PracticeInputArea = new Area() };
            var bar = new Vector2(40, 150);
            var lane = new Vector2(40, 50);
            Assert.That(collector.IsPracticeControlTouch(3, TouchPhase.Began, bar), Is.True);
            Assert.That(collector.IsPracticeControlTouch(4, TouchPhase.Began, lane), Is.False);
            collector.Reset();
            Assert.That(collector.IsPracticeControlTouch(3, TouchPhase.Moved, lane), Is.True);
            Assert.That(collector.IsPracticeControlTouch(4, TouchPhase.Moved, bar), Is.False);
            Assert.That(collector.IsPracticeControlTouch(3, TouchPhase.Ended, lane), Is.True);
            Assert.That(collector.IsPracticeControlTouch(3, TouchPhase.Began, lane), Is.False);
            // First gameplay sample can be a drag if the original press occurred while paused.
            Assert.That(collector.IsPracticeControlTouch(7, TouchPhase.Moved, bar), Is.True);
        }

        [Test]
        public void LiveControlsSubmitExactRateAndSeekAgainstTheFullChart()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls);
                var speed = root.GetComponentInChildren<TMP_InputField>();
                speed.onEndEdit.Invoke("0.75321");
                Assert.That(controls.Rate, Is.EqualTo(0.75321d).Within(1e-6));
                var slider = root.GetComponentInChildren<Slider>(true);
                slider.value = 0.75f;
                Assert.That(controls.PositionSeconds, Is.EqualTo(74d));
                controls.Paused = false;
                slider.value = 0.5f;
                Assert.That(controls.PositionSeconds, Is.EqualTo(74d));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private sealed class Controls : IPracticeControls
        {
            public double PositionSeconds { get; private set; }
            public double MinimumSeconds => -1d;
            public double MaximumSeconds => 99d;
            public double Rate { get; private set; } = 1d;
            public bool Paused { get; set; } = true;
            public bool Resting => false;
            public bool Completed => false;
            public void SetRate(double speed) => Rate = speed;
            public void Seek(double seconds) => PositionSeconds = seconds;
            public void TogglePause() => Paused = !Paused;
            public void Restart() { }
            public void Quit() { }
        }
    }
}
