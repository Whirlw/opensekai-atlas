using System;
using System.Globalization;
using System.Linq;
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
            var template = PracticeForm.ReadSequence("热身", "0.5x, 0.7x, 1x");
            Assert.That(PracticeForm.Describe(template), Is.EqualTo("0.5x → 0.7x → 1x"));
            var old = new PracticeTemplate("旧", new[] { PracticeStep.Play(0.5f), PracticeStep.Rest(2), PracticeStep.Play(1f) });
            Assert.That(PracticeForm.Describe(old), Is.EqualTo("0.5x → 1x"), "a rest saved by an older version is left out");
            Assert.That(PracticeForm.FormatSequence(old), Is.EqualTo("0.5x, 1x"));
            Assert.That(PracticeForm.WithoutRests(old).Steps.Count, Is.EqualTo(2));
        }

        [TestCase("4.2", "4.2")]
        [TestCase("5", "-3")]
        [TestCase("Infinity", "")]
        [TestCase("0", "NaN")]
        public void InvalidRangeCannotLaunch(string from, string to) =>
            Assert.Throws<FormatException>(() => PracticeForm.ReadRange(from, to));

        [TestCase("125", "", "开始时间超出")]
        [TestCase("10", "130", "结束时间超出")]
        public void ARangePastTheSongIsRefusedWithItsLength(string from, string to, string message)
        {
            var refused = Assert.Throws<FormatException>(() => PracticeForm.ReadRange(from, to, 120d));
            Assert.That(refused.Message, Does.StartWith(message).And.Contain("2:00"));
            Assert.That(PracticeForm.ReadRange("10", "120.5", 120d), Is.EqualTo((10d, (double?)120.5d)), "a second's grace for the offset");
            Assert.That(PracticeForm.ReadRange("125", "", null), Is.EqualTo((125d, (double?)null)), "an unknown length leaves it to the live");
        }

        [Test]
        public void AClipIsCheckedAgainstTheMusicWhenThePackageRecordsNoLength()
        {
            // A Sonolus package records 0 seconds: starting or saving a clip then reads the measured music,
            // without its lead-in, and only a song never loaded leaves the range to the live (X-G3).
            var package = new OpenSekai.Shared.Packages.SongPackage(System.IO.Path.GetTempPath(),
                new OpenSekai.Shared.Packages.SongPackageManifest { secForMusicScoreMaker = 0, fillerSec = 1.5f });
            var song = new OpenSekai.Infrastructure.Packages.SongPackageItem(package, default, true, true, true, false, default);
            Assert.That(ClipsScreen.KnownSongSeconds(song), Is.Null);
            package.AudioLengthMs = 93_500L;
            Assert.That(ClipsScreen.KnownSongSeconds(song), Is.EqualTo(92d).Within(1e-6));
            package.Manifest.secForMusicScoreMaker = 120;
            Assert.That(ClipsScreen.KnownSongSeconds(song), Is.EqualTo(120d), "a recorded length wins");
            Assert.That(ClipsScreen.KnownSongSeconds(null), Is.Null);
        }

        [Test]
        public void SequenceEditorRoundTripsRatesIndependentOfDeviceLocale()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var template = PracticeForm.ReadSequence("渐快", "0.5×， 0.7123456X, 1x");
                Assert.That(template.Steps.Count, Is.EqualTo(3));
                Assert.That(template.Steps[0].Speed, Is.EqualTo(0.5f));
                var restored = PracticeForm.ReadSequence(template.Name, PracticeForm.FormatSequence(template));
                Assert.That(restored.Steps[1].Speed, Is.EqualTo(template.Steps[1].Speed));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        [TestCase("1x,")]
        [TestCase("0x")]
        [TestCase("NaNx")]
        [TestCase("Infinityx")]
        [TestCase("2s")]
        [TestCase("1x, 2s")]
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

        [Test]
        public void AnOpenPauseMenuCapturesOnlyTouchesThatLandOnIt()
        {
            var root = new GameObject("Live");
            try
            {
                PracticeLiveControls.Create(root.transform, new Controls { Paused = true });
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                view.Refresh();
                Canvas.ForceUpdateCanvases();
                Transform menu = view.transform.Find("PauseMenu");
                Assert.That(menu.gameObject.activeSelf, Is.True);
                Assert.That(view.ContainsControl(new Vector2(-50f, -50f)), Is.False);
                // Only the panels and the bar capture; the open space between them stays with the lanes.
                int inside = 0, outside = 0;
                for (int x = 1; x < 20; x++)
                {
                    for (int y = 1; y < 20; y++)
                    {
                        var point = new Vector2(Screen.width * x / 20f, Screen.height * y / 20f);
                        bool onPanel = false;
                        foreach (Transform child in menu)
                            onPanel |= RectTransformUtility.RectangleContainsScreenPoint((RectTransform)child, point, null);
                        Assert.That(view.ContainsControl(point), Is.EqualTo(onPanel), point.ToString());
                        if (onPanel) inside++;
                        else outside++;
                    }
                }
                Assert.That(inside, Is.GreaterThan(0), "the panels capture");
                Assert.That(outside, Is.GreaterThan(0), "the gaps between them do not");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void AChartKeepsAtMostSixtyFourMarkers()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OpenSekai-Marks-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            var store = new PracticeMarkerStore(System.IO.Path.Combine(folder, "marks.json"));
            var root = new GameObject("Live");
            try
            {
                // A file from elsewhere may hold more, out of order and with junk: the lowest 64 are kept.
                var saved = Enumerable.Range(0, 70).Select(i => (double)(69 - i)).Append(double.NaN).ToList();
                store.Save("chart-a", saved);
                Assert.That(store.Load("chart-a"), Is.EqualTo(Enumerable.Range(0, PracticeMarkerStore.MAX_MARKS).Select(i => (double)i)));

                // A full bar refuses another marker and says why.
                var controls = new Controls();
                PracticeLiveControls.Create(root.transform, controls, false, store, "chart-a");
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                Transform menu = view.transform.Find("PauseMenu");
                Assert.That(menu.Find("Scrub/Progress/Marks").childCount, Is.EqualTo(PracticeMarkerStore.MAX_MARKS));
                root.GetComponentInChildren<Slider>(true).value = 0.95f;
                menu.Find("Status/Toggle").GetComponent<Button>().onClick.Invoke();
                Assert.That(menu.Find("Scrub/Progress/Marks").childCount, Is.EqualTo(PracticeMarkerStore.MAX_MARKS));
                Assert.That(store.Load("chart-a"), Has.Count.EqualTo(PracticeMarkerStore.MAX_MARKS));
                Assert.That(menu.Find("Status/Time").GetComponent<TextMeshProUGUI>().text, Does.Contain("64"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                System.IO.Directory.Delete(folder, true);
            }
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
                controls.Paused = true;
                slider.value = 0f;
                Assert.That(controls.PositionSeconds, Is.EqualTo(-1d), "the bar starts where the info page goes away, even below the chart's zero");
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
                root.GetComponentInChildren<Slider>(true).value = 0f;
                Press("Back100");
                Assert.That(controls.PositionSeconds, Is.EqualTo(-1d), "a step never goes before the bar's start");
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
        public void DraggingTheProgressBarSeeksAtMostEveryTenthOfASecondAndLandsWhereItIsLetGoAtFullPrecision()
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
                Assert.That(controls.PositionSeconds, Is.EqualTo(74d), "the first move seeks at once");
                int seeks = controls.Seeks;
                // A seek rebuilds the take: within the same tenth of a second the next move waits (X-A3).
                slider.SetValueWithoutNotify(0.50123f);
                view.Refresh();
                Assert.That(controls.Seeks, Is.EqualTo(seeks));
                slider.OnPointerUp(finger);
                Assert.That(slider.Scrubbing, Is.False);
                view.Refresh();
                Assert.That(controls.PositionSeconds, Is.EqualTo(49.123d).Within(1e-4), "letting go seeks the last place");
                seeks = controls.Seeks;
                view.Refresh();
                Assert.That(controls.Seeks, Is.EqualTo(seeks));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheThumbStaysWhereItWasPutWhileTheFillFollowsTheSongAndReplayReturnsToTheThumb()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls { Paused = false, PositionSeconds = 19d };
                PracticeLiveControls.Create(root.transform, controls);
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                var slider = root.GetComponentInChildren<Slider>(true);
                var fill = (RectTransform)view.transform.Find("PauseMenu/Scrub/Progress/Track/Played/Fill");
                controls.Paused = true;
                view.Refresh();
                Assert.That(slider.value, Is.EqualTo(0.2f).Within(1e-5f), "the first pause drops the thumb at the cursor");
                Assert.That(fill.anchorMax.x, Is.EqualTo(0.2f).Within(1e-5f));

                controls.Paused = false;
                controls.PositionSeconds = 59d;
                view.Refresh();
                controls.Paused = true;
                view.Refresh();
                Assert.That(slider.value, Is.EqualTo(0.2f).Within(1e-5f), "a later pause leaves the thumb alone");
                Assert.That(fill.anchorMax.x, Is.EqualTo(0.6f).Within(1e-5f), "the fill runs past it to the cursor");

                int seeks = controls.Seeks;
                view.transform.Find("PauseMenu/Actions/Restart").GetComponent<Button>().onClick.Invoke();
                Assert.That((controls.PositionSeconds, controls.Paused, controls.Seeks - seeks),
                    Is.EqualTo((19d, false, 1)));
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
                Assert.That(store.Load("chart-a"), Is.EqualTo(new[] { 24d, 49d }));
                Assert.That(store.Load("chart-b"), Is.Empty);
                Assert.That(marks.childCount, Is.EqualTo(2));

                Press("Prev");
                Assert.That(controls.PositionSeconds, Is.EqualTo(24d));
                Press("Prev");
                Assert.That(controls.PositionSeconds, Is.EqualTo(24d), "there is no marker before the first");
                Press("Next");
                Assert.That(controls.PositionSeconds, Is.EqualTo(49d));
                var view = root.GetComponentInChildren<PracticeLiveControls>();
                Assert.That(menu.Find("Scrub/Progress/MarkHits").childCount, Is.EqualTo(2));
                slider.value = 0.9f;
                Assert.That(view.TapMark(0.7f, 0.1f), Is.False, "a tap out of every marker's reach is not theirs");
                Assert.That(view.TapMark(0.33f, 0.1f), Is.True);
                Assert.That((controls.PositionSeconds, slider.value), Is.EqualTo((24d, 0.25f)), "anywhere in its reach puts the anchor on the marker");
                Assert.That(view.TapMark(0.38f, 0.2f), Is.True);
                Assert.That(controls.PositionSeconds, Is.EqualTo(49d), "where two reaches overlap the nearer marker wins");
                Assert.That(view.TapMark(0.37f, 0.2f), Is.True);
                Assert.That(controls.PositionSeconds, Is.EqualTo(24d));
                Press("Toggle");
                Assert.That(store.Load("chart-a"), Is.EqualTo(new[] { 49d }));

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
                Assert.That(status.Find("Time").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("01:16 / 01:40"),
                    "the clock counts from the bar's start, where an ordinary live's info page goes away");
                status.Find("Faster").GetComponent<Button>().onClick.Invoke();
                Assert.That(controls.Rate, Is.EqualTo(1.05d).Within(1e-6));
                status.Find("Slower").GetComponent<Button>().onClick.Invoke();
                status.Find("Slower").GetComponent<Button>().onClick.Invoke();
                Assert.That(controls.Rate, Is.EqualTo(0.95d).Within(1e-6));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheRangePickerMovesOnlyTheSelectedAnchorAndShowsItsFrame()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls { Paused = false };
                (double from, double? to)? saved = null;
                ClipRangePicker.Create(root.transform, controls, 10d, 20d, (from, to) => saved = (from, to));
                var picker = root.GetComponentInChildren<ClipRangePicker>();
                Assert.That(controls.Paused, Is.True, "the chart is held from the start");
                Transform menu = picker.transform.Find("Picker");
                var curtain = picker.transform.Find("Curtain").GetComponent<Image>();
                Assert.That(curtain.color, Is.EqualTo(Color.black));
                Assert.That(menu.Find("Actions").GetComponentsInChildren<Button>().Select(button => button.name),
                    Is.EqualTo(new[] { "Save", "Quit" }));
                picker.Refresh(0f);
                Assert.That(controls.PositionSeconds, Is.EqualTo(10d), "the start anchor is the one shown first");
                picker.Refresh(0.1f);
                Assert.That(curtain.color.a, Is.InRange(0.59f, 0.61f));
                picker.Refresh(0.2f);
                Assert.That(curtain.color.a, Is.Zero);

                menu.Find("Scrub/Forward100").GetComponent<Button>().onClick.Invoke();
                menu.Find("Scrub/Forward10").GetComponent<Button>().onClick.Invoke();
                Assert.That((picker.From, picker.To), Is.EqualTo((10.11d, 20d)).Within(1e-9));
                int seeks = controls.Seeks;
                picker.Refresh(0f);
                picker.Refresh(0f);
                Assert.That((controls.PositionSeconds, controls.Seeks - seeks), Is.EqualTo((10.11d, 1)).Within(1e-9));

                var bar = menu.Find("Scrub/Progress").GetComponent<ClipRangeBar>();
                Assert.That((bar.Nearest(0.05f), bar.Nearest(0.5f)), Is.EqualTo((false, true)), "a press takes the nearer anchor");
                bar.Dragged(true, 31f / 100f);
                Assert.That(picker.EndSelected, Is.True);
                Assert.That(picker.To, Is.EqualTo(30d).Within(1e-5));
                menu.Find("Scrub/Back100").GetComponent<Button>().onClick.Invoke();
                Assert.That(picker.From, Is.EqualTo(10.11d).Within(1e-9), "the steps move the end now");
                Assert.That(picker.To, Is.EqualTo(29.9d).Within(1e-5));
                picker.Refresh(0f);
                Assert.That(controls.PositionSeconds, Is.EqualTo(29.9d).Within(1e-5));

                bar.Dragged(true, 0f);
                Assert.That(picker.To, Is.EqualTo(10.11d + ClipRangePicker.MINIMUM_SECONDS).Within(1e-9), "the end cannot cross the start");
                bar.Dragged(true, 1f);
                menu.Find("Actions/Save").GetComponent<Button>().onClick.Invoke();
                menu.Find("Actions/Save").GetComponent<Button>().onClick.Invoke();
                Assert.That(saved.Value.from, Is.EqualTo(10.11d).Within(1e-9));
                Assert.That(saved.Value.to, Is.Null, "an end on the chart's end means to the end");
                Assert.That(controls.Quits, Is.Zero);
                picker.Refresh(0.1f);
                Assert.That(curtain.color.a, Is.InRange(0.39f, 0.41f));
                Assert.That(controls.Quits, Is.Zero);
                picker.Refresh(0.2f);
                picker.Refresh(1f);
                Assert.That((curtain.color.a, controls.Quits), Is.EqualTo((1f, 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LeavingTheRangePickerKeepsNothing(bool cancel)
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls();
                bool saved = false;
                ClipRangePicker.Create(root.transform, controls, double.MinValue, null, (_, __) => saved = true);
                var picker = root.GetComponentInChildren<ClipRangePicker>();
                Assert.That((picker.From, picker.To), Is.EqualTo((-1d, 99d)), "a new clip starts as the whole bar, as a normal play runs");
                picker.Refresh(0.15f);
                if (cancel) picker.OnCancel(null);
                else picker.transform.Find("Picker/Actions/Quit").GetComponent<Button>().onClick.Invoke();
                Assert.That((saved, controls.Quits), Is.EqualTo((false, 0)));
                picker.Refresh(0.25f);
                Assert.That((saved, controls.Quits), Is.EqualTo((false, 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheClipOverlayDimsOnlyWhileAPassIsSwitching()
        {
            var root = new GameObject("Live");
            try
            {
                var controls = new Controls { Paused = false };
                ClipPassOverlay.Create(root.transform, controls);
                var overlay = root.GetComponentInChildren<ClipPassOverlay>();
                var group = overlay.GetComponent<CanvasGroup>();
                overlay.Refresh();
                Assert.That((group.alpha, group.blocksRaycasts), Is.EqualTo((0f, false)));
                Assert.That((Color32)overlay.transform.Find("Dim").GetComponent<Image>().color, Is.EqualTo(LibraryTheme.Colors.Ground));
                controls.SetRate(0.7d);
                controls.Switching = true;
                foreach (float opacity in new[] { 0.25f, 0.75f, 1f, 0.75f, 0.25f })
                {
                    controls.SwitchOpacity = opacity;
                    overlay.Refresh();
                    Assert.That(group.alpha, Is.EqualTo(opacity));
                }
                var rate = overlay.transform.Find("Rate").GetComponent<TextMeshProUGUI>();
                var previous = overlay.transform.Find("PreviousRate").GetComponent<TextMeshProUGUI>();
                Assert.That((rate.text, rate.alpha, previous.alpha), Is.EqualTo(("0.7x", 1f, 0f)),
                    "the cover opens on the rate just played");

                controls.SetRate(1.25d);
                overlay.Refresh(0.02f);
                Assert.That((rate.text, rate.alpha, previous.text, previous.alpha), Is.EqualTo(("1.25x", 0f, "0.7x", 1f)),
                    "taking the next rate rolls the old figure away");
                overlay.Refresh(ClipPassOverlay.ROLL_SECONDS / 2f);
                Assert.That(rate.alpha, Is.EqualTo(0.5f).Within(1e-4f));
                Assert.That(previous.rectTransform.anchoredPosition.y, Is.GreaterThan(0f));
                Assert.That(rate.rectTransform.anchoredPosition.y, Is.LessThan(0f));
                overlay.Refresh(ClipPassOverlay.ROLL_SECONDS);
                Assert.That((rate.alpha, previous.alpha, rate.rectTransform.anchoredPosition.y), Is.EqualTo((1f, 0f, 0f)));
                controls.Switching = false;
                controls.SwitchOpacity = 0f;
                overlay.Refresh();
                Assert.That(group.alpha, Is.EqualTo(0f));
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
            public float SwitchOpacity { get; set; }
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
