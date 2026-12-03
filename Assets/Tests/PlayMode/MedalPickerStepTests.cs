using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.App.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>The 选择奖牌 card in play: its plates are drawn a few a frame however the list changes.</summary>
    public sealed class MedalPickerStepTests
    {
        private string _root;
        private GameObject _canvas;
        private PlayerProfileStore _store;
        private MedalPicker _picker;
        private ScrollRect _scroll;
        private float _volume;

        [SetUp]
        public void SetUp()
        {
            _volume = UiSound.Volume;
            UiSound.Volume = 0f;
            _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "OpenSekai-MedalSteps-" + Guid.NewGuid().ToString("N"))).FullName;
            _store = new PlayerProfileStore(_root);
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            // A world-space canvas keeps the size it is given, whatever the test runner's screen.
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
            _picker = new MedalPicker((RectTransform)_canvas.transform, (_, _) => null, _ => { });
            _scroll = _canvas.GetComponentInChildren<ScrollRect>(true);
        }

        [TearDown]
        public void TearDown()
        {
            _picker.Dispose();
            UnityEngine.Object.Destroy(_canvas);
            UiSound.Volume = _volume;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [UnityTest]
        public IEnumerator AScrollReportWhileOpeningAndARefreshDrawOnlyAFewPlatesAFrame()
        {
            foreach (AchievementGoal goal in AchievementGoals.All.Where(goal => goal.GivesMedal).Take(30)) Assert.That(_store.RedeemDebugCode("DEBUG-MEDAL-" + goal.Id), Is.Not.Null, goal.Id);
            IReadOnlyList<Medal> worn = _store.Read().WornMedals;
            int Shown() => _scroll.content.Cast<Transform>().Count(tile => tile.gameObject.activeSelf);
            yield return null;

            _picker.Open(_store.ReadMedals(), worn, 0);
            yield return null;
            int first = Shown();
            // The scroll view reports the content the opening resized: that draws nothing past the frame's few
            // (R-F-g7).
            _scroll.onValueChanged.Invoke(Vector2.zero);
            Assert.That(Shown(), Is.EqualTo(first), "a scroll report during the stepped opening draws nothing more");
            for (int frame = 0; frame < 30; frame++) yield return null;
            int all = Shown();
            Assert.That(first, Is.LessThan(all), "the opening draws a few plates a frame");

            // 刷新 with a list in another order: every tile but 不佩戴 has another medal to draw, a few a frame
            // rather than all in the frame of the tap (R-F-g5).
            _picker.Refresh(_store.ReadMedals().Reverse().ToArray(), worn, 0);
            int refreshed = Shown();
            Assert.That(refreshed, Is.LessThan(all), "the tap's frame draws a few plates, not the screenful");
            for (int frame = 0; frame < 30; frame++) yield return null;
            Assert.That(Shown(), Is.EqualTo(all), "the rest follow");
        }

        [UnityTest]
        public IEnumerator LeavingALibrarySceneReleasesTheFramesNothingShows()
        {
            // The hook itself, as the scene change runs it: another scene's unloading keeps the frames (R-F-g2).
            var task = MedalFrames.GetAsync(3, new Vector2(317f, 67f));
            while (!task.IsCompleted) yield return null;
            MedalFrames.Frame unused = task.Result;

            Scene other = SceneManager.CreateScene("MedalFramesOther-" + Guid.NewGuid().ToString("N"));
            yield return SceneManager.UnloadSceneAsync(other);
            Assert.That(unused.Strokes != null, Is.True, "another scene's unloading keeps it");

            Scene library = SceneManager.CreateScene("Library");
            yield return SceneManager.UnloadSceneAsync(library);
            yield return null;
            Assert.That(unused.Strokes == null, Is.True, "leaving the Library destroys a frame no image shows");
        }
    }
}
