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
                Assert.That(controls.PositionSeconds, Is.EqualTo(74.25d));
                controls.Paused = false;
                slider.value = 0.5f;
                Assert.That(controls.PositionSeconds, Is.EqualTo(74.25d));
                controls.Paused = true;
                slider.value = 0f;
                Assert.That(controls.PositionSeconds, Is.EqualTo(0d), "the bar starts at zero even when the chart clock starts below it");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void StepButtonsMoveThePausedCursorByTenthsAndHundredths()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls);
                Transform scrub = root.GetComponentInChildren<PracticeLiveControls>().transform.Find("PauseMenu/Scrub");
                void Press(string id) => scrub.Find(id).GetComponent<Button>().onClick.Invoke();
                Press("Forward100");
                Assert.That(controls.PositionSeconds, Is.EqualTo(0.1d).Within(1e-9));
                Press("Forward10");
                Assert.That(controls.PositionSeconds, Is.EqualTo(0.11d).Within(1e-9));
                Press("Back100");
                Press("Back10");
                Assert.That(controls.PositionSeconds, Is.EqualTo(0d).Within(1e-9));
                Press("Back100");
                Assert.That(controls.PositionSeconds, Is.EqualTo(0d), "a step never goes below zero");
                root.GetComponentInChildren<Slider>(true).value = 0.9995f;
                Press("Forward100");
                Assert.That(controls.PositionSeconds, Is.EqualTo(99d));
                controls.Paused = false;
                Press("Back100");
                Assert.That(controls.PositionSeconds, Is.EqualTo(99d));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DraggingTheProgressBarSeeksEveryFrameAtFullPrecision()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls);
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                var slider = root.GetComponentInChildren<PracticeSeekSlider>(true);
                var finger = new UnityEngine.EventSystems.PointerEventData(null) { pointerId = 1 };
                slider.OnPointerDown(finger);
                Assert.That(slider.Scrubbing, Is.True);
                slider.SetValueWithoutNotify(0.75f);
                view.Refresh();
                Assert.That(controls.PositionSeconds, Is.EqualTo(74.25d));
                slider.SetValueWithoutNotify(0.50123f);
                view.Refresh();
                Assert.That(controls.PositionSeconds, Is.EqualTo(49.62177d).Within(1e-4));
                int seeks = controls.Seeks;
                view.Refresh();
                Assert.That(controls.Seeks, Is.EqualTo(seeks));
                slider.OnPointerUp(finger);
                Assert.That(slider.Scrubbing, Is.False);
                Assert.That(controls.PositionSeconds, Is.EqualTo(49.62177d).Within(1e-4));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheThumbStaysWhereItWasPutWhileTheFillFollowsTheSongAndReplayReturnsToTheThumb()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls { Paused = false, PositionSeconds = 19.8d };
                PracticeLiveControls.Create(root.transform, controls);
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                var slider = root.GetComponentInChildren<Slider>(true);
                var fill = (RectTransform)view.transform.Find("PauseMenu/Scrub/Progress/Track/Played/Fill");
                controls.Paused = true;
                view.Refresh();
                Assert.That(slider.value, Is.EqualTo(0.2f).Within(1e-5f), "the first pause drops the thumb at the cursor");
                Assert.That(fill.anchorMax.x, Is.EqualTo(0.2f).Within(1e-5f));

                controls.Paused = false;
                controls.PositionSeconds = 59.4d;
                view.Refresh();
                controls.Paused = true;
                view.Refresh();
                Assert.That(slider.value, Is.EqualTo(0.2f).Within(1e-5f), "a later pause leaves the thumb alone");
                Assert.That(fill.anchorMax.x, Is.EqualTo(0.6f).Within(1e-5f), "the fill runs past it to the cursor");

                int seeks = controls.Seeks;
                view.transform.Find("PauseMenu/Actions/Restart").GetComponent<Button>().onClick.Invoke();
                Assert.That((controls.PositionSeconds, controls.Paused, controls.Seeks - seeks),
                    Is.EqualTo((19.8d, false, 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void MarkersAreAddedJumpedToTappedRemovedAndKeptForTheChart()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OpenSekai-Marks-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            var store = new PracticeMarkerStore(System.IO.Path.Combine(folder, "marks.json"));
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls, false, store, "chart-a");
                Transform menu = root.GetComponentInChildren<PracticeLiveControls>().transform.Find("PauseMenu");
                var slider = root.GetComponentInChildren<Slider>(true);
                Transform marks = menu.Find("Scrub/Progress/Marks");
                void Press(string id) => menu.Find("Status/" + id).GetComponent<Button>().onClick.Invoke();
                string Toggle() => menu.Find("Status/Toggle").GetComponentInChildren<TextMeshProUGUI>().text;

                slider.value = 0.25f;
                Press("Toggle");
                slider.value = 0.5f;
                root.GetComponentInChildren<PracticeLiveControls>().Refresh();
                Assert.That(Toggle(), Is.EqualTo("添加标记"));
                Press("Toggle");
                root.GetComponentInChildren<PracticeLiveControls>().Refresh();
                Assert.That(Toggle(), Is.EqualTo("删除标记"));
                Assert.That(store.Load("chart-a"), Is.EqualTo(new[] { 24.75d, 49.5d }));
                Assert.That(store.Load("chart-b"), Is.Empty);
                Assert.That(marks.childCount, Is.EqualTo(2));

                Press("Prev");
                Assert.That(controls.PositionSeconds, Is.EqualTo(24.75d));
                Press("Prev");
                Assert.That(controls.PositionSeconds, Is.EqualTo(24.75d), "there is no marker before the first");
                Press("Next");
                Assert.That(controls.PositionSeconds, Is.EqualTo(49.5d));
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                Assert.That(menu.Find("Scrub/Progress/MarkHits").childCount, Is.EqualTo(2));
                slider.value = 0.9f;
                Assert.That(view.TapMark(0.7f, 0.1f), Is.False, "a tap out of every marker's reach is not theirs");
                Assert.That(view.TapMark(0.33f, 0.1f), Is.True);
                Assert.That((controls.PositionSeconds, slider.value), Is.EqualTo((24.75d, 0.25f)), "anywhere in its reach puts the anchor on the marker");
                Assert.That(view.TapMark(0.38f, 0.2f), Is.True);
                Assert.That(controls.PositionSeconds, Is.EqualTo(49.5d), "where two reaches overlap the nearer marker wins");
                Assert.That(view.TapMark(0.37f, 0.2f), Is.True);
                Assert.That(controls.PositionSeconds, Is.EqualTo(24.75d));
                Press("Toggle");
                Assert.That(store.Load("chart-a"), Is.EqualTo(new[] { 49.5d }));

                UnityEngine.Object.DestroyImmediate(root);
                root = new GameObject("Live");
                PracticeLiveControls.Create(root.transform, new Controls(), false, store, "chart-a");
                menu = root.GetComponentInChildren<PracticeLiveControls>().transform.Find("PauseMenu");
                Assert.That(menu.Find("Scrub/Progress/Marks").childCount, Is.EqualTo(1), "the next take loads them");
                menu.Find("Status/Reset").GetComponent<Button>().onClick.Invoke();
                Assert.That(menu.Find("Scrub/Progress/Marks").childCount, Is.EqualTo(0));
                Assert.That(store.Load("chart-a"), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void QuittingFadesTheControlsOutAndQuitsOnce()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls);
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                Transform menu = view.transform.Find("PauseMenu");
                var group = menu.GetComponent<CanvasGroup>();
                Button quit = menu.Find("Actions/Quit").GetComponent<Button>();
                quit.onClick.Invoke();
                quit.onClick.Invoke();
                Assert.That((controls.Quits, group.blocksRaycasts, menu.gameObject.activeSelf), Is.EqualTo((1, false, true)));
                view.Fade(0.1f);
                Assert.That(group.alpha, Is.EqualTo(0.6f).Within(1e-5f));
                view.Fade(0.2f);
                Assert.That((group.alpha, menu.gameObject.activeSelf), Is.EqualTo((0f, false)));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheClockShowsMinutesAndTheRateMovesInTwentieths()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls { PositionSeconds = 75.9d };
                PracticeLiveControls.Create(root.transform, controls);
                Transform status = root.GetComponentInChildren<PracticeLiveControls>().transform.Find("PauseMenu/Status");
                Assert.That(status.Find("Time").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("01:15 / 01:39"));
                status.Find("Faster").GetComponent<Button>().onClick.Invoke();
                Assert.That(controls.Rate, Is.EqualTo(1.05d).Within(1e-6));
                status.Find("Slower").GetComponent<Button>().onClick.Invoke();
                status.Find("Slower").GetComponent<Button>().onClick.Invoke();
                Assert.That(controls.Rate, Is.EqualTo(0.95d).Within(1e-6));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private sealed class Controls : IPracticeControls
        {
            public double PositionSeconds { get; set; }
            public double MinimumSeconds => -1d;
            public double MaximumSeconds => 99d;
            public double Rate { get; private set; } = 1d;
            public bool Paused { get; set; } = true;
            public bool Resting => false;
            public bool Switching { get; set; }
            public bool Completed { get; set; }
            public void SetRate(double speed) => Rate = speed;
            public int Seeks { get; private set; }
            public void Seek(double seconds)
            {
                PositionSeconds = seconds;
                Seeks++;
            }
            public void TogglePause() => Paused = !Paused;
            public void Restart() { }
            public int Quits { get; private set; }
            public void Quit() => Quits++;
        }
    }
}
