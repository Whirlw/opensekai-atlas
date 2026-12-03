using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.App.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>The 选择奖牌 card: tiles only for the rows near the viewport, each wearing the medal of its place.</summary>
    public sealed class MedalPickerTests
    {
        private const int MEDALS = 60;

        /// <summary>The rows the card shows at once and one past each edge; the list itself is far longer.</summary>
        private const int MOST_TILES = 16;

        private readonly List<(int Slot, string Key)> _chosen = new List<(int Slot, string Key)>();
        private readonly List<Medal> _inspected = new List<Medal>();
        private string _root;
        private GameObject _canvas;
        private float _previousVolume;
        private PlayerProfileStore _store;
        private MedalPicker _picker;
        private ScrollRect _scroll;
        private bool _accept;

        [SetUp]
        public void SetUp()
        {
            _previousVolume = UiSound.Volume;
            UiSound.Volume = 0f;
            _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "OpenSekai-MedalPicker-" + Guid.NewGuid().ToString("N"))).FullName;
            _store = new PlayerProfileStore(_root);
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
            _accept = false;
            _chosen.Clear();
            _inspected.Clear();
            _picker = new MedalPicker((RectTransform)_canvas.transform, Choose, _ => { }, _inspected.Add);
            _scroll = _canvas.GetComponentInChildren<ScrollRect>(true);
        }

        [TearDown]
        public void TearDown()
        {
            _picker.Dispose();
            UnityEngine.Object.DestroyImmediate(_canvas);
            UiSound.Volume = _previousVolume;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [Test]
        public void LeavingTheLibraryDestroysOnlyTheFramesNothingShows()
        {
            // Out of play mode a frame is drawn at once.
            MedalFrames.Frame shown = MedalFrames.GetAsync(3, new Vector2(311f, 63f)).Result;
            MedalFrames.Frame unused = MedalFrames.GetAsync(3, new Vector2(313f, 65f)).Result;
            Texture2D unusedPixels = unused.Strokes.texture;
            var image = new GameObject("Shown", typeof(RectTransform), typeof(Image));
            image.transform.SetParent(_canvas.transform, false);
            image.GetComponent<Image>().sprite = shown.Strokes;

            MedalFrames.ReleaseUnused();
            Assert.That(shown.Strokes != null && shown.Lights != null, Is.True, "a frame on screen stays");
            Assert.That(unused.Strokes == null && unusedPixels == null, Is.True, "a frame no image shows is destroyed with its texture");
            Assert.That(MedalFrames.GetAsync(3, new Vector2(311f, 63f)).Result.Strokes, Is.SameAs(shown.Strokes));
            MedalFrames.Frame again = MedalFrames.GetAsync(3, new Vector2(313f, 65f)).Result;
            Assert.That(again.Strokes != null, Is.True, "asked again, it is drawn anew");

            UnityEngine.Object.DestroyImmediate(image);
            MedalFrames.ReleaseUnused();
        }

        [Test]
        public void OnlyTheRowsInViewHaveTiles()
        {
            IReadOnlyList<Medal> medals = Medals();
            _picker.Open(medals, _store.Read().WornMedals, 0);
            Assert.That(_picker.IsOpen, Is.True);
            Assert.That(_scroll.content.childCount, Is.LessThanOrEqualTo(MOST_TILES), "the rows in view and one past each edge, not a tile per medal");

            List<Shown> shown = Show(medals);
            Assert.That(shown[0].Place, Is.Zero, "不佩戴 first");
            float pitch = AssertLaidOut(shown, medals.Count + 1);
            Assert.That(_scroll.content.rect.height, Is.EqualTo((medals.Count + 2) / 2 * pitch).Within(0.5f), "as tall as every row");
            Assert.That(Ringed(shown, 0), Is.True, "nothing is worn, so 不佩戴 is the slot's");
            Assert.That(shown.Skip(1).Any(tile => Ringed(shown, tile.Place)), Is.False);
        }

        [Test]
        public void ScrollingToTheEndAndBackKeepsEachMedalInItsPlace()
        {
            IReadOnlyList<Medal> medals = Medals();
            _picker.Open(medals, _store.Read().WornMedals, 0);
            float end = _scroll.content.rect.height - _scroll.viewport.rect.height;
            Assert.That(end, Is.GreaterThan(0f));
            var down = new List<float>();
            for (float offset = 0f; offset < end; offset += 97f) down.Add(offset);
            down.Add(end);

            List<Shown> previous = Show(medals);
            foreach (float offset in down.Concat(Enumerable.Reverse(down)))
            {
                ScrollTo(offset);
                List<Shown> shown = Show(medals);
                AssertLaidOut(shown, medals.Count + 1);
                foreach (Shown tile in shown)
                {
                    Shown[] before = previous.Where(seen => seen.Place == tile.Place).ToArray();
                    if (before.Length == 1)
                        Assert.That(tile.Tile, Is.SameAs(before[0].Tile), "place " + tile.Place + " stays on the tile that drew it, at " + offset);
                }

                Assert.That(_scroll.content.childCount, Is.LessThanOrEqualTo(MOST_TILES), "at " + offset);
                if (offset == end)
                {
                    Shown last = shown[shown.Count - 1];
                    Assert.That(last.Place, Is.EqualTo(medals.Count), "the last medal");
                    Rect view = _scroll.viewport.rect;
                    Assert.That(last.Rect.yMin >= view.yMin - 0.5f && last.Rect.yMax <= view.yMax + 0.5f, Is.True, "in full view");
                }

                previous = shown;
            }

            Assert.That(previous[0].Place, Is.Zero, "back at 不佩戴");
        }

        [Test]
        public void RefreshingKeepsTheOpenCardWhereItWasScrolled()
        {
            IReadOnlyList<Medal> medals = Medals();
            IReadOnlyList<Medal> worn = _store.Read().WornMedals;
            _picker.Open(medals, worn, 0);
            float middle = (_scroll.content.rect.height - _scroll.viewport.rect.height) * 0.5f;
            ScrollTo(middle);

            _picker.Refresh(medals, worn, 0);
            Assert.That(_picker.IsOpen, Is.True);
            Assert.That(_scroll.content.anchoredPosition.y, Is.EqualTo(middle).Within(0.01f), "still where it was");
            AssertLaidOut(Show(medals), medals.Count + 1);

            Medal[] few = medals.Take(3).ToArray();
            _picker.Refresh(few, worn, 0);
            Assert.That(Show(few).Select(tile => tile.Place), Is.EqualTo(new[] { 0, 1, 2, 3 }), "a shorter list pulls the card back to what is left");
        }

        [Test]
        public void WarmingDrawsOnePlateAStepAndAScrollReportOfTheClosedCardDrawsNoMore()
        {
            // The profile warms the closed card's first screenful one plate a frame; the scroll view reports
            // the content it resizes, which must not draw the rest at once (R-F-g7).
            IReadOnlyList<Medal> medals = Medals();
            IReadOnlyList<Medal> worn = _store.Read().WornMedals;
            int Active() => _scroll.content.Cast<Transform>().Count(tile => tile.gameObject.activeSelf);
            System.Collections.IEnumerator warm = _picker.Warm(medals, worn);
            Assert.That(warm.MoveNext(), Is.True);
            Assert.That(Active(), Is.Zero, "nothing in the frame it starts");

            int steps = 0;
            bool more = true;
            while (more && steps < 100)
            {
                more = warm.MoveNext();
                steps++;
                Assert.That(Active(), Is.EqualTo(steps), "one plate a step");
                _scroll.onValueChanged.Invoke(Vector2.zero);
                Assert.That(Active(), Is.EqualTo(steps), "a scroll report while closed draws nothing");
            }

            Assert.That(more, Is.False);
            Assert.That(steps, Is.GreaterThanOrEqualTo(8).And.LessThanOrEqualTo(MOST_TILES), "a screenful");
            Transform[] warmed = _scroll.content.Cast<Transform>().Where(tile => tile.gameObject.activeSelf).ToArray();

            _picker.Open(medals, worn, 0);
            Assert.That(_scroll.content.Cast<Transform>().Where(tile => tile.gameObject.activeSelf).Take(warmed.Length), Is.EqualTo(warmed),
                "opening shows the warmed tiles");
            AssertLaidOut(Show(medals), medals.Count + 1);
            Assert.That(_picker.Warm(medals, worn).MoveNext(), Is.False, "an open card is not warmed again");
        }

        [Test]
        public void APlateGivenItsFirstLookIsInColourAndAGreyedOneStaysGrey()
        {
            // As the 段位 page's welcome plate: a look and nothing else.
            var plate = new MedalPlate(_canvas.transform, "Welcome", new Vector2(560f, 116f), glow: true);
            var look = new MedalLook("你的第一块段位牌", "star", null, new Color32(182, 146, 255, 255), 0, null, true);
            plate.SetLook(look);
            Assert.That(plate.Locked, Is.False, "the empty plate's grey is not the medal's");
            plate.SetLocked(true);
            plate.SetLook(look);
            Assert.That(plate.Locked, Is.True, "a medal not earned stays grey through a new look");
            plate.Dispose();
        }

        [Test]
        public void EverySlotHasANameAndATab()
        {
            // More slots than the copy lists still get a name, rather than an index past the end (X-F4).
            Assert.That(Enumerable.Range(0, Medal.SLOTS + 4).Select(MedalCopy.Slot).Distinct().Count(), Is.EqualTo(Medal.SLOTS + 4));
            Assert.That(Enumerable.Range(0, Medal.SLOTS).Select(MedalCopy.Slot).All(name => _canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                .Any(label => label.text == name)), Is.True, "a tab for each slot");
        }

        [Test]
        public void ReopeningWithFewerMedalsHidesTheSpareTiles()
        {
            IReadOnlyList<Medal> medals = Medals();
            IReadOnlyList<Medal> worn = _store.Read().WornMedals;
            _picker.Open(medals, worn, 0);
            ScrollTo(_scroll.content.rect.height - _scroll.viewport.rect.height);
            int built = _scroll.content.childCount;
            _picker.Close();
            Assert.That(_picker.IsOpen, Is.False);

            Medal[] few = medals.Take(3).ToArray();
            _picker.Open(few, worn, 0);
            Assert.That(_scroll.content.anchoredPosition.y, Is.Zero, "back at the top");
            Assert.That(Show(few).Select(tile => tile.Place), Is.EqualTo(new[] { 0, 1, 2, 3 }), "不佩戴 and the three, nothing left over");
            Assert.That(_scroll.content.childCount, Is.EqualTo(built), "the pool is reused, not built again");

            _picker.Open(medals, worn, 0);
            AssertLaidOut(Show(medals), medals.Count + 1);
            Assert.That(_scroll.content.childCount, Is.EqualTo(built));
        }

        [Test]
        public void TheSlotsMedalIsRingedAndTheOtherSlotsIsMarked()
        {
            IReadOnlyList<Medal> medals = Medals();
            // A medal of another family than the first, so the two can be worn together.
            int other = Enumerable.Range(0, medals.Count).First(i => medals[i].Family != medals[0].Family);
            int place = other + 1;
            Assert.That(place, Is.InRange(3, 7), "near the top, past place 2");
            _store.WearMedal(0, medals[other].Key);
            _store.WearMedal(1, medals[0].Key);
            _picker.Open(medals, _store.Read().WornMedals, 0);
            List<Shown> shown = Show(medals);
            Assert.That(State(shown, place), Is.EqualTo("佩戴中"));
            Assert.That(State(shown, 1), Is.EqualTo(MedalCopy.Slot(1)), "worn in the other slot");
            Assert.That(State(shown, 2), Is.Empty);
            Assert.That(Ringed(shown, place), Is.True);
            Assert.That(Ringed(shown, 0) || Ringed(shown, 1), Is.False, "不佩戴 is only the slot's when it is empty");

            // The tabs switch slots on the open card.
            _canvas.GetComponentsInChildren<Button>(true).Single(button => button.name == "Tab1").onClick.Invoke();
            shown = Show(medals);
            Assert.That(State(shown, 1), Is.EqualTo("佩戴中"));
            Assert.That(State(shown, place), Is.EqualTo(MedalCopy.Slot(0)));
            Assert.That(Ringed(shown, 1) && !Ringed(shown, place), Is.True);

            Tap(shown, place);
            Assert.That(_chosen, Is.EqualTo(new[] { (1, medals[other].Key) }), "worn in the second slot, trading places with the first");
            Assert.That(_picker.IsOpen, Is.True, "a refused choice keeps the card open");
            Assert.That(Ringed(shown, 1) && !Ringed(shown, place), Is.True, "and changes nothing on it");

            _accept = true;
            Tap(shown, place);
            Assert.That(_picker.IsOpen, Is.True, "wearing a medal keeps the card open");
            shown = Show(medals);
            Assert.That(State(shown, place), Is.EqualTo("佩戴中"));
            Assert.That(State(shown, 1), Is.EqualTo(MedalCopy.Slot(0)), "traded into the first slot");
            Assert.That(Ringed(shown, place) && !Ringed(shown, 1), Is.True, "the ring moves on the open card");

            Tap(shown, 0);
            Assert.That(_chosen.Last(), Is.EqualTo((1, (string)null)), "不佩戴 empties the slot");
            Assert.That(_picker.IsOpen, Is.True, "and keeps the card open");
            shown = Show(medals);
            Assert.That(Ringed(shown, 0) && !Ringed(shown, place), Is.True);
            Assert.That(State(shown, place), Is.Empty);
        }

        [Test]
        public void ALongPressShowsTheMedalsRewardAndWearsNothing()
        {
            IReadOnlyList<Medal> medals = Medals();
            _picker.Open(medals, _store.Read().WornMedals, 0);
            _accept = true;
            List<Shown> shown = Show(medals);
            Assert.That(Hold(shown, 0).enabled, Is.False, "不佩戴 has no reward to show");
            Hold(shown, 3).RaiseLongPressed();
            Assert.That(_inspected.Select(medal => medal.Key), Is.EqualTo(new[] { medals[2].Key }));
            Assert.That(_chosen, Is.Empty, "a long press wears nothing");
            Assert.That(_picker.IsOpen, Is.True);

            // A tile that scrolls onto another medal shows that one's.
            ScrollTo(_scroll.content.rect.height - _scroll.viewport.rect.height);
            shown = Show(medals);
            Shown last = shown[shown.Count - 1];
            Hold(shown, last.Place).RaiseLongPressed();
            Assert.That(_inspected.Last().Key, Is.EqualTo(medals[medals.Count - 1].Key));
            Assert.That(_store.Read().WornMedals.All(medal => medal == null), Is.True);
        }

        /// <summary>Wears the medal as the profile page does, unless the test refuses it.</summary>
        private IReadOnlyList<Medal> Choose(int slot, string key)
        {
            _chosen.Add((slot, key));
            if (!_accept) return null;
            _store.WearMedal(slot, key);
            return _store.Read().WornMedals;
        }

        /// <summary>The first <see cref="MEDALS"/> medals the achievements give, granted the way a debug code grants them.</summary>
        private IReadOnlyList<Medal> Medals()
        {
            foreach (AchievementGoal goal in AchievementGoals.All.Where(goal => goal.GivesMedal).Take(MEDALS))
            {
                Assert.That(_store.RedeemDebugCode("DEBUG-MEDAL-" + goal.Id), Is.Not.Null, goal.Id);
            }

            IReadOnlyList<Medal> medals = _store.ReadMedals();
            Assert.That(medals.Count, Is.EqualTo(MEDALS));
            return medals;
        }

        private void ScrollTo(float offset)
        {
            _scroll.content.anchoredPosition = new Vector2(0f, offset);
            // A ScrollRect reports the move in LateUpdate, which an edit mode test never reaches.
            _scroll.onValueChanged.Invoke(Vector2.zero);
        }

        /// <summary>
        /// The tiles on show, by the place of the list each wears when tapped (0 is 不佩戴), and where
        /// each stands in the viewport. A plate must read as the medal its tile wears.
        /// </summary>
        private List<Shown> Show(IReadOnlyList<Medal> medals)
        {
            string[] keys = new string[] { null }.Concat(medals.Select(medal => medal.Key)).ToArray();
            var shown = new List<Shown>();
            // A refused tap names the tile's medal without wearing it.
            bool accept = _accept;
            _accept = false;
            foreach (Transform child in _scroll.content)
            {
                if (!child.gameObject.activeSelf) continue;
                var tile = (RectTransform)child;
                _chosen.Clear();
                tile.GetComponentInChildren<Button>().onClick.Invoke();
                Assert.That(_chosen.Count, Is.EqualTo(1), tile.name);
                int place = Array.IndexOf(keys, _chosen[0].Key);
                Assert.That(place, Is.Not.Negative, tile.name + " wears a medal that is not on the list");
                Medal medal = place == 0 ? null : medals[place - 1];
                Assert.That(Text(tile, "Label"), Is.EqualTo(medal == null ? "不佩戴" : MedalLook.Of(medal).Label), tile.name);
                Assert.That(Text(tile, "Kind"), Is.EqualTo(medal == null ? string.Empty : MedalCopy.Describe(medal)), tile.name);
                shown.Add(new Shown(place, tile, InView(tile)));
            }

            _chosen.Clear();
            _accept = accept;
            Assert.That(shown, Is.Not.Empty);
            return shown.OrderBy(tile => tile.Place).ToList();
        }

        /// <summary>
        /// The tiles on show are a run of the list in whole rows, two to a row and evenly spaced, that
        /// covers the viewport and reaches at most one row past either edge. Returns the row pitch.
        /// </summary>
        private float AssertLaidOut(List<Shown> shown, int places)
        {
            Rect view = _scroll.viewport.rect;
            int first = shown[0].Place;
            Shown last = shown[shown.Count - 1];
            Assert.That(first % 2, Is.Zero, "the run starts a row");
            Assert.That(shown.Select(tile => tile.Place), Is.EqualTo(Enumerable.Range(first, shown.Count)), "no place is missing");
            Assert.That(last.Place % 2 == 1 || last.Place == places - 1, Is.True, "the run ends a row");
            Assert.That(shown.Count, Is.GreaterThanOrEqualTo(3));
            float pitch = shown[0].Rect.yMax - shown[2].Rect.yMax;
            Assert.That(pitch, Is.GreaterThan(shown[0].Rect.height), "rows with a gap between them");
            foreach (Shown tile in shown)
            {
                float top = shown[0].Rect.yMax - (tile.Place / 2 - first / 2) * pitch;
                Assert.That(tile.Rect.yMax, Is.EqualTo(top).Within(0.5f), "place " + tile.Place + "'s row");
                Assert.That(tile.Rect.height, Is.EqualTo(shown[0].Rect.height).Within(0.5f), "place " + tile.Place + "'s height");
                Assert.That(tile.Rect.width, Is.EqualTo(shown[0].Rect.width).Within(0.5f), "place " + tile.Place + "'s width");
                Assert.That(tile.Rect.center.x < view.center.x, Is.EqualTo(tile.Place % 2 == 0), "place " + tile.Place + "'s column");
                Assert.That(tile.Rect.yMin < view.yMax + pitch && tile.Rect.yMax > view.yMin - pitch, Is.True,
                    "place " + tile.Place + " is within a row of the viewport");
            }

            Assert.That(shown[0].Rect.yMax, Is.GreaterThanOrEqualTo(view.yMax - 0.5f), "nothing is missing at the top");
            Assert.That(last.Rect.yMin <= view.yMin + 0.5f || last.Place == places - 1, Is.True, "nothing is missing at the bottom");
            return pitch;
        }

        private void Tap(List<Shown> shown, int place) =>
            shown.Single(tile => tile.Place == place).Tile.GetComponentInChildren<Button>().onClick.Invoke();

        private static LibraryLongPress Hold(List<Shown> shown, int place) =>
            shown.Single(tile => tile.Place == place).Tile.GetComponentInChildren<LibraryLongPress>(true);

        private static string State(List<Shown> shown, int place) =>
            shown.Single(tile => tile.Place == place).Tile.Find("State").GetComponent<TextMeshProUGUI>().text;

        private static bool Ringed(List<Shown> shown, int place) =>
            shown.Single(tile => tile.Place == place).Tile.Find("Ring").GetComponent<Image>().color.a > 0f;

        private static string Text(RectTransform tile, string name) =>
            tile.GetComponentsInChildren<TextMeshProUGUI>(true).First(text => text.name == name).text;

        /// <summary>Where <paramref name="tile"/> stands, in the viewport's own space.</summary>
        private Rect InView(RectTransform tile)
        {
            var corners = new Vector3[4];
            tile.GetWorldCorners(corners);
            Vector2 min = _scroll.viewport.InverseTransformPoint(corners[0]);
            Vector2 max = _scroll.viewport.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private readonly struct Shown
        {
            internal Shown(int place, RectTransform tile, Rect rect)
            {
                Place = place;
                Tile = tile;
                Rect = rect;
            }

            /// <summary>The place in the list: 0 is 不佩戴, i the i-th medal.</summary>
            internal int Place { get; }

            internal RectTransform Tile { get; }

            /// <summary>In the viewport's space.</summary>
            internal Rect Rect { get; }
        }
    }
}
