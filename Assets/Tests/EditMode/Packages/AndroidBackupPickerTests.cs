using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenSekai.App.Library;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Packages
{
    public sealed class AndroidBackupPickerTests
    {
        private GameObject _host;
        private AndroidDocumentPicker _picker;
        private float _now;
        private readonly Queue<string> _states = new Queue<string>();
        private int _polls;
        private int _abandoned;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("PickerTest");
            _picker = _host.AddComponent<AndroidDocumentPicker>();
            _now = 100f;
            _states.Clear();
            _polls = 0;
            _abandoned = 0;
            _picker.Clock = () => _now;
            _picker.PollPlugin = () =>
            {
                _polls++;
                return _states.Count > 0 ? _states.Dequeue() : null;
            };
            _picker.AbandonPlugin = () => _abandoned++;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_host);

        [Test]
        public void PickerPassesTheCompleteV4ArchiveBudgetToAndroid()
        {
            const long MEBIBYTE = 1024L * 1024;
            // A v4 backup can hold 64 MiB each of history, challenges, achievements and purchases, plus ZIP overhead.
            var arguments = AndroidDocumentPicker.PlayerBackupArguments("backup-test");
            Assert.That(arguments, Is.EqualTo(new object[] { "backup-test", "OnDocument", 257 * MEBIBYTE }));
        }

        [Test]
        public void AnAnswerWhoseMessagesWereLostIsAskedFor()
        {
            // Neither "received" nor the answer arrived as a message: the poll finds the copy, then its file (X-G1).
            _picker.SetFocus(true);
            _states.Enqueue("received");
            _picker.Tick();
            Assert.That(_picker.Result.IsCompleted, Is.False);
            Advance(10f);
            Assert.That(_picker.Result.IsCompleted, Is.False, "a copy under way is not taken for a cancelled pick");
            _states.Enqueue("success:/cache/opensekai-import-1.zip");
            Advance(1f);
            Assert.That(_picker.Result.Result, Is.EqualTo("/cache/opensekai-import-1.zip"));
            Assert.That(_abandoned, Is.Zero);
        }

        [Test]
        public void APickerClosedWithoutAnAnswerIsCancelledAfterOneLastAsk()
        {
            _picker.SetFocus(true);
            Advance(AndroidDocumentPicker.RESULT_GRACE_SECONDS - 0.5f);
            Assert.That(_picker.Result.IsCompleted, Is.False);
            int before = _polls;
            Advance(1f);
            Assert.That(_polls, Is.GreaterThan(before), "asked once more before giving up");
            Assert.That(_picker.Result.Result, Is.Null, "cancelled");
            Assert.That(_abandoned, Is.EqualTo(1), "the plugin drops the pick and anything it copies later");
        }

        [Test]
        public void ACopyPastItsDeadlineFailsTheImport()
        {
            _picker.OnDocument("received");
            Advance(AndroidDocumentPicker.COPY_DEADLINE_SECONDS - 1f);
            Assert.That(_picker.Result.IsCompleted, Is.False);
            Advance(2f);
            Assert.That(_picker.Result.IsFaulted, Is.True);
            Assert.That(_picker.Result.Exception.InnerException, Is.TypeOf<IOException>());
            Assert.That(_abandoned, Is.EqualTo(1));
        }

        [Test]
        public void TheMessageAndThePollGiveOneAnswer()
        {
            _picker.OnDocument("received");
            _picker.OnDocument("cancelled");
            _states.Enqueue("cancelled");
            Advance(1f);
            Assert.That(_picker.Result.Result, Is.Null);
            Assert.That(_polls, Is.Zero, "a finished pick asks nothing more");
        }

        /// <summary>Moves the clock in steps of a frame or a poll, ticking the picker as Update would.</summary>
        private void Advance(float seconds)
        {
            float end = _now + seconds;
            while (_now < end)
            {
                _now = Mathf.Min(end, _now + 0.5f);
                _picker.Tick();
            }
        }
    }
}
