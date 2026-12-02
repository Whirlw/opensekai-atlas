using System.Collections.Generic;
using NUnit.Framework;
using Sekai;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Live
{
    /// <summary>
    /// Two halves of a simultaneous pair that would play the same hit sound play it once: two identical
    /// samples on one frame only make it louder (X-B1). Different sounds still both play.
    /// </summary>
    public sealed class PairNoteSoundTests
    {
        private sealed class RecordingTapEffect : TapEffectView
        {
            internal readonly List<string> Cues = new();
            internal override void SubmitSe(string cue, int noteId, double dspTime) => Cues.Add(cue);
        }

        private GameObject _root;
        private RecordingTapEffect _tap;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Tap effects");
            _tap = _root.AddComponent<RecordingTapEffect>();
            _tap.SetupSEDict();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private static NormalNote Note(int id, NoteType type)
        {
            var note = new NormalNote(new MusicScoreInfo { time = 1f }, id, id * 2, id * 2 + 1,
                NoteCategory.Normal, 1, type, 0f);
            note.AutoJudgment(note.MusicScoreInfo);
            return note;
        }

        private static (NormalNote, NormalNote) Pair(NoteType first, NoteType second)
        {
            NormalNote a = Note(1, first), b = Note(2, second);
            a.SetPairNote(b);
            b.SetPairNote(a);
            return (a, b);
        }

        [Test]
        public void ASameSoundingPairPlaysOnceAndTheNextPairPlaysAgain()
        {
            var (a, b) = Pair(NoteType.Default, NoteType.Default);
            _tap.JudgmentInputFeedback(a, null);
            _tap.JudgmentInputFeedback(b, null);
            Assert.That(_tap.Cues, Has.Count.EqualTo(1));

            var (c, d) = Pair(NoteType.Default, NoteType.Default);
            _tap.JudgmentInputFeedback(c, null);
            _tap.JudgmentInputFeedback(d, null);
            Assert.That(_tap.Cues, Has.Count.EqualTo(2));
        }

        [Test]
        public void APairOfDifferentSoundsPlaysBoth()
        {
            var (a, b) = Pair(NoteType.Default, NoteType.Critical);
            _tap.JudgmentInputFeedback(a, null);
            _tap.JudgmentInputFeedback(b, null);
            Assert.That(_tap.Cues, Has.Count.EqualTo(2));
            Assert.That(_tap.Cues[0], Is.Not.EqualTo(_tap.Cues[1]));
        }

        [Test]
        public void AnUnpairedNoteAlwaysSounds()
        {
            _tap.JudgmentInputFeedback(Note(1, NoteType.Default), null);
            _tap.JudgmentInputFeedback(Note(2, NoteType.Default), null);
            Assert.That(_tap.Cues, Has.Count.EqualTo(2));
        }
    }
}
