using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.App.Playback;
using OpenSekai.App.UI;
using OpenSekai.Shared.Playback;
using UnityEngine;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>段位 granted a special plate: which one it is, that its plate wears it, and that every granted row holds up.</summary>
    public sealed class DanSpecialPlatesTests
    {
        private static readonly string[] _songs = { "https://charts.test/levels/a", "https://charts.test/levels/b" };

        private sealed class FramedArt : SpecialPlateArt
        {
            internal override bool KeepsTierFrame => true;
            internal override Ink TextTop => Ink.Of(255, 255, 255);
            internal override Ink TextBottom => Ink.Of(220, 220, 255);
            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);
            internal override void Ground(VectorMesh m) { }
            internal override void Frame(VectorMesh m) { }
        }

        private sealed class PlainArt : SpecialPlateArt
        {
            internal override Ink TextTop => Ink.Of(255, 255, 255);
            internal override Ink TextBottom => Ink.Of(220, 220, 255);
            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);
            internal override void Ground(VectorMesh m) { }
            internal override void Frame(VectorMesh m) { }
        }

        private static DanDefinition Course(string label) =>
            new DanDefinition(100, new DanDamage(0, 1, 3, 6, 10), _songs, label, "diamond", "#526dc8");

        [TearDown]
        public void Forget() => DanSpecialPlates.ResetForTests();

        [Test]
        public void GrantedCourseWearsItsPlateEverywhere()
        {
            DanDefinition course = Course("双曲");
            // Spacing and line breaks as they might come out of an issue.
            string pasted = "  " + course.ShareText.Replace(",", ",\n    ").Replace("\n", "\r\n") + "\n\n";
            DanSpecialPlates.RegisterForTests(new DanSpecialPlates.Entry("TEST", 1, DanCopy.Fingerprint(course), pasted, () => new PlainArt()));

            Assert.That(DanSpecialPlates.FaceOf(course), Is.EqualTo(DanSpecialPlates.PREFIX + "TEST"));
            Assert.That(DanSpecialPlates.FaceOf(Course("别的段位")), Is.Null);
            Assert.That(MedalLook.Of(Course("别的段位")).Art, Is.Null);

            MedalLook look = MedalLook.Of(course);
            Assert.That(look.Art, Is.EqualTo(DanSpecialPlates.PREFIX + "TEST"));
            Assert.That(look.Tier, Is.EqualTo(course.Tier), "the course's own tier, which its share text can hold");
            Assert.That(look.Patterned, Is.False);
            Assert.That(look.Label, Is.EqualTo("双曲"));
            Assert.That(MedalLook.Of(Medal.Of(course)).Art, Is.EqualTo(look.Art));

            SpecialPlateArt art = SpecialPlateArt.Create(look.Art);
            Assert.That(art, Is.InstanceOf<PlainArt>());
            Assert.That(art.Animated, Is.True);
        }

        [Test]
        public void PlateWithoutADrawingKeepsItsOwnLook()
        {
            DanDefinition course = Course("双曲");
            DanSpecialPlates.RegisterForTests(new DanSpecialPlates.Entry("UNDRAWN", 1, DanCopy.Fingerprint(course), course.ShareText, () => null));
            MedalLook owned = MedalLook.Of(course);
            Assert.That(owned.Art, Is.Null);
            Assert.That(owned.Tier, Is.EqualTo(course.Tier));
        }

        [Test]
        public void SpecialPlateDrawsOnAPlate()
        {
            DanDefinition course = Course("双曲");
            DanSpecialPlates.RegisterForTests(new DanSpecialPlates.Entry("TEST", 1, DanCopy.Fingerprint(course), course.ShareText, () => new PlainArt()));
            var root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var plate = new MedalPlate((RectTransform)root.transform, "Plate", new Vector2(400f, 80f));
                plate.SetLook(MedalLook.Of(course));
                plate.SetLocked(false);
                Assert.That(plate.Root.GetComponentsInChildren<VectorGraphic>().Any(graphic => graphic.enabled), Is.True,
                    "the special drawing is on the plate");
                // Not passed yet: the plate is locked, and still special.
                plate.SetLocked(true);
                Assert.That(plate.Root.GetComponentsInChildren<VectorGraphic>().Any(graphic => graphic.enabled), Is.True);
                plate.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ADrawingThatKeepsTheTierFrameGetsTheCoursesTier()
        {
            var course = new DanDefinition(100, new DanDamage(0, 1, 3, 6, 10), _songs, "双曲", "diamond", "#526dc8", 3, "III");
            DanSpecialPlates.RegisterForTests(new DanSpecialPlates.Entry("FRAMED", 1, DanCopy.Fingerprint(course), course.ShareText, () => new FramedArt()));
            var root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var plate = new MedalPlate((RectTransform)root.transform, "Plate", new Vector2(400f, 80f));
                plate.SetLook(MedalLook.Of(course));
                UnityEngine.UI.Image frame = plate.Root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(image => image.name == "Frame");
                Assert.That(frame.enabled, Is.True);
                Assert.That(frame.sprite.texture.name, Does.StartWith("Medal3-"), "星阶's frame, as the course is 星阶");
                plate.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryGrantedPlateNamesACourseAndIsDrawn()
        {
            var granted = DanSpecialPlates.Granted;
            Assert.That(granted.Select(entry => entry.Face).Distinct().Count(), Is.EqualTo(granted.Count), "faces are unique");
            foreach (var entry in granted) Assert.That(Problem(entry), Is.Null, entry.Face);
        }

        [Test]
        public void TheGrantedRowChecksCatchAWrongRow()
        {
            // The table is empty so far, so the checks above run on nothing: they are tried here on rows made for it (X-F7).
            DanDefinition course = Course("双曲");
            var good = new DanSpecialPlates.Entry("GOOD", 1, DanCopy.Fingerprint(course), course.ShareText, () => new PlainArt());
            DanSpecialPlates.RegisterForTests(good);
            Assert.That(Problem(good), Is.Null);
            DanSpecialPlates.ResetForTests();

            DanDefinition other = Course("别的段位");
            foreach (var bad in new[]
            {
                new DanSpecialPlates.Entry("lower", 1, DanCopy.Fingerprint(other), other.ShareText, () => new PlainArt()),
                new DanSpecialPlates.Entry("NOISSUE", 0, DanCopy.Fingerprint(other), other.ShareText, () => new PlainArt()),
                new DanSpecialPlates.Entry("WRONGCODE", 1, DanCopy.Fingerprint(course), other.ShareText, () => new PlainArt()),
                new DanSpecialPlates.Entry("UNDRAWN", 1, DanCopy.Fingerprint(other), other.ShareText, () => null)
            })
            {
                DanSpecialPlates.RegisterForTests(bad);
                Assert.That(Problem(bad), Is.Not.Null, bad.Face);
                DanSpecialPlates.ResetForTests();
            }
        }

        /// <summary>What is wrong with a granted row; null when it holds up.</summary>
        private static string Problem(DanSpecialPlates.Entry entry)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(entry.Face, "^[A-Z][A-Z0-9]*$")) return "the face is not a short upper-case name";
            if (entry.Issue <= 0) return "no issue";
            DanDefinition course = DanDefinition.Parse(entry.ShareText);
            if (DanCopy.Fingerprint(course) != entry.Code) return "the share text is not the 段位 the issue names";
            if (DanSpecialPlates.FaceOf(course) != DanSpecialPlates.PREFIX + entry.Face) return "the course does not wear the face";
            if (!SpecialPlateArt.Has(DanSpecialPlates.PREFIX + entry.Face)) return "no drawing";
            return null;
        }
    }
}
