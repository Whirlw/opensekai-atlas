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
            Assert.That(look.Tier, Is.EqualTo(MedalTiers.SPECIAL));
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
        public void EveryGrantedPlateNamesACourseAndIsDrawn()
        {
            var granted = DanSpecialPlates.Granted;
            Assert.That(granted.Select(entry => entry.Face).Distinct().Count(), Is.EqualTo(granted.Count), "faces are unique");
            foreach (var entry in granted)
            {
                Assert.That(entry.Face, Does.Match("^[A-Z][A-Z0-9]*$"), entry.Face);
                Assert.That(entry.Issue, Is.Positive, entry.Face);
                DanDefinition course = DanDefinition.Parse(entry.ShareText);
                Assert.That(DanCopy.Fingerprint(course), Is.EqualTo(entry.Code), entry.Face + "'s share text is not the 段位 the issue names");
                Assert.That(DanSpecialPlates.FaceOf(course), Is.EqualTo(DanSpecialPlates.PREFIX + entry.Face));
                Assert.That(SpecialPlateArt.Has(DanSpecialPlates.PREFIX + entry.Face), Is.True, entry.Face + " has no drawing");
            }
        }
    }
}
