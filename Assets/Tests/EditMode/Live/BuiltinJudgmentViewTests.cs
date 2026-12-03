using NUnit.Framework;
using Sekai;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Live
{
    public sealed class BuiltinJudgmentViewTests
    {
        [Test]
        public void BuiltinTimingCaptionFollowsTheDisplayedGrade()
        {
            var source = Resources.Load<GameObject>("live/view/FrontUIView");
            var main = Object.Instantiate(source.GetComponentInChildren<JudgmentView>(true));
            var timing = Object.Instantiate(source.GetComponentInChildren<JudgmentDescriptionView>(true));
            try
            {
                var grade = main.GetComponentInChildren<SpriteRenderer>(true);
                var caption = timing.GetComponentInChildren<SpriteRenderer>(true);
                main.Setup(null, false);
                timing.Setup(null, new LiveSettingData { ShowFastLate = true });
                foreach (var result in new[] { NoteResult.Great, NoteResult.Good, NoteResult.Bad })
                {
                    Assert.That(main.Excute((result, default)), Is.True);
                    foreach (var direction in new[] { NoteResultDescription.Fast, NoteResultDescription.Late })
                    {
                        timing.Excute((result, direction));
                        Assert.That(caption.sprite.name, Is.EqualTo("judge_timing_" + direction.ToString().ToLowerInvariant()));
                        float gradeTop = grade.transform.localPosition.y + grade.sprite.bounds.max.y;
                        float captionBottom = caption.transform.localPosition.y + caption.sprite.bounds.min.y;
                        Assert.That(captionBottom, Is.GreaterThan(gradeTop));
                    }
                }
                foreach (var result in new[] { NoteResult.Perfect, NoteResult.Miss, NoteResult.Auto })
                {
                    timing.Excute((NoteResult.Bad, NoteResultDescription.Fast));
                    timing.Excute((result, NoteResultDescription.Late));
                    Assert.That(caption.sprite, Is.Null);
                }
                timing.Excute((NoteResult.Great, NoteResultDescription.FlickMiss));
                Assert.That(caption.sprite, Is.Null);
                timing.Setup(null, new LiveSettingData { ShowFlickMiss = true });
                timing.Excute((NoteResult.Great, NoteResultDescription.FlickMiss));
                Assert.That(caption.sprite.name, Is.EqualTo("judge_timing_flick"));
                timing.Excute((NoteResult.Great, NoteResultDescription.Fast));
                Assert.That(caption.sprite, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(main.gameObject);
                Object.DestroyImmediate(timing.gameObject);
            }
        }
    }
}
