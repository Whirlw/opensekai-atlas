#if UNITY_EDITOR
using System.Reflection;
using LitMotion;
using NUnit.Framework;
using Sekai;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.Tests.PlayMode
{
    public class LiveMotionTests
    {
        private GameObject _root;
        private ManualMotionDispatcher _clock;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Live animation test");
            _clock = new ManualMotionDispatcher();
            LiveMotion.CaptureScheduler = _clock.Scheduler;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            LiveMotion.CaptureScheduler = null;
            _clock.Reset();
        }

        [Test]
        public void DisablingAFaderCancelsThePendingCallbackAndAllowsReplay()
        {
            var sprite = _root.AddComponent<SpriteRenderer>();
            var fader = _root.AddComponent<ColorFader>();
            int completions = 0;
            fader.Play(Color.red, 1f, 0.5f, () => completions++);
            Assert.That(fader.IsPlayFading, Is.True);
            _root.SetActive(false);
            Assert.That(fader.IsPlayFading, Is.False);
            _root.SetActive(true);
            fader.Play(Color.blue, 0f, 0f, () => completions++);
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(sprite.color, Is.EqualTo(Color.blue));
        }

        [Test]
        public void DisabledIntroCancelsItsPendingCallbacks()
        {
            MusicInfoView view = CreateIntro(out _);
            int callbacks = 0;
            view.Play(onFinish: () => callbacks++, onFinishViewGroupFade: () => callbacks++);
            _root.SetActive(false);
            _clock.Update(4);
            Assert.That(callbacks, Is.Zero);
        }

        private MusicInfoView CreateIntro(out CanvasGroup page)
        {
            page = _root.AddComponent<CanvasGroup>();
            var view = _root.AddComponent<MusicInfoView>();
            SetField(view, "viewGroup", page);
            view.Setup(null);
            return view;
        }

        private static void SetField<T>(T component, string field, Object value)
        {
            typeof(T).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(component, value);
        }
    }
}
#endif
