using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.App.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>The achievements' emblems, the medals drawn their own way and avatars, as drawings and on the widgets that wear them.</summary>
    public sealed class AchievementMedalArtTests
    {
        private static readonly string[] _special = AchievementGoals.All.Where(goal => goal.MedalTier == MedalTiers.SPECIAL)
            .Select(goal => goal.Id).ToArray();

        /// <summary>Every medal whose series is drawn so far.</summary>
        private static readonly string[] _drawn = AchievementGoals.All.Where(goal => SpecialPlateArt.Has(goal.Id)).Select(goal => goal.Id).ToArray();

        /// <summary>The plate worn on the profile and chosen in the picker, a home chip and a reward thumbnail.</summary>
        private static readonly (string Name, PlateSpace Space)[] _spaces =
        {
            ("plate", Plate(5f, 1.1f)), ("chip", new PlateSpace(4f, true, -2f, 0.72f, 0.4f)),
            ("thumb", new PlateSpace(2f, true, -1f, 1f, 1f))
        };

        private GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
        }

        [TearDown]
        public void TearDown()
        {
            MedalClock.Held = null;
            UnityEngine.Object.DestroyImmediate(_canvas);
        }

        [Test]
        public void EveryGoalHasAnEmblemAndEveryDrawnMedalAFaceOfItsOwn()
        {
            Assert.That(_special.Length, Is.EqualTo(11));
            Assert.That(_drawn, Is.SupersetOf(_special), "every 特殊 medal is drawn");
            foreach (AchievementGoal goal in AchievementGoals.All)
            {
                AchievementLook look = AchievementCopy.For(goal.Id);
                Assert.That(look.Glyph, Is.EqualTo(AchievementGlyph.Emblem), goal.Id);
                bool drawn = _drawn.Contains(goal.Id);
                if (drawn) Assert.That(goal.GivesMedal, Is.True, goal.Id + " gives no medal to draw");
                Assert.That(SpecialPlateArt.Has(look.Emblem), Is.EqualTo(drawn), goal.Id);
                // The 特殊 ones draw their own emblem; any other drawn medal falls back on its series'.
                Assert.That(_special.Contains(goal.Id) || MedalEmblemArt.Has(look.Emblem), Is.True, goal.Id);
                MedalLook medal = MedalLook.Of(look);
                Assert.That(medal.Art, Is.EqualTo(look.Emblem), goal.Id);
                if (!goal.GivesMedal) continue;
                Assert.That((medal.Label, medal.Grade, medal.Tier), Is.EqualTo((goal.MedalName, goal.MedalGrade, goal.MedalFrameTier)), goal.Id);
            }
        }

        [Test]
        public void ASeriesKeepsOneColorAndEmblemExceptTheRankingScores()
        {
            foreach (IGrouping<string, AchievementGoal> steps in AchievementGoals.All.GroupBy(goal => goal.Series))
            {
                // A drawn medal carries its own face instead of the series' emblem.
                List<AchievementLook> looks = steps.Where(goal => !_drawn.Contains(goal.Id)).Select(goal => AchievementCopy.For(goal.Id)).ToList();
                if (looks.Count == 0) continue;
                bool ranking = steps.Key == "B30";
                Assert.That(looks.Select(look => look.Emblem).Distinct().Count(), Is.EqualTo(ranking ? 6 : 1), steps.Key);
                Assert.That(looks.Select(look => look.Tint).Distinct().Count(), Is.EqualTo(ranking ? 6 : 1), steps.Key);
            }

            Assert.That(AchievementCopy.For("B30-04").Tint, Is.EqualTo(RankingTiers.Color(4)), "the color of the tier it is named after");
        }

        [Test]
        public void CopyFitsItsRow()
        {
            foreach (AchievementGoal goal in AchievementGoals.All)
            {
                AchievementLook look = AchievementCopy.For(goal.Id);
                Assert.That(look.Goal, Does.Not.EndWith("。"), goal.Id);
                // Two half-width characters are one full-width; the row has room for about thirty of those.
                Assert.That(Width(look.Goal), Is.LessThanOrEqualTo(30f), goal.Id + " " + look.Goal);
                Assert.That(Width(look.Rule), Is.InRange(1f, 68f), goal.Id + " " + look.Rule);
                Assert.That(look.Latin, Is.Not.Empty.And.Not.EqualTo(goal.Id), goal.Id);
            }

            Assert.That(AchievementCopy.For("EAR-05").Goal, Does.Contain("15 局").And.Contain("99.5%"));
            Assert.That(AchievementCopy.For("FC-04").Goal, Is.EqualTo("在 10 张 Lv.30+、1,000 键以上的谱面取得全连"));
            Assert.That(AchievementCopy.Count(new AchievementProgress(AchievementGoals.Find("DAY-03"), 4)), Is.EqualTo("4 / 30 天"));
        }

        [Test]
        public void ALegacyMedalKeepsItsMark()
        {
            MedalLook look = MedalLook.Of(AchievementCopy.For("manual_hits_50000"));
            Assert.That((look.Mark, look.Art, look.Label), Is.EqualTo(("50K", (string)null, "五万键之路")));
        }

        [Test]
        public void EveryDrawingIsSoundAndStaysNearItsMedal([ValueSource(nameof(_drawn))] string id)
        {
            var mesh = new VectorMesh();
            foreach ((string name, PlateSpace space) in _spaces)
            {
                SpecialPlateArt art = SpecialPlateArt.Create(id);
                art.SetSpace(space);
                Action<VectorMesh>[] still = { art.Ground, art.Frame };
                int vertices = 0;
                foreach (Action<VectorMesh> draw in still)
                {
                    mesh.Begin(1f, 0.02f);
                    draw(mesh);
                    Check(mesh, space.HalfWidth + SpecialPlateArt.MARGIN + 0.1f, 0.5f + SpecialPlateArt.MARGIN, id + " " + name);
                    vertices += mesh.Vertices.Count;
                }

                // Every plate on a page keeps its still layers; a rare medal may spend more on them.
                Assert.That(vertices, Is.LessThan(AchievementGoals.Find(id).MedalRare ? 6000 : 3000), id + " " + name + " still layers");
                if (!art.Animated) continue;
                for (float time = 0f; time < 9f; time += 0.37f)
                {
                    mesh.Begin(1f, 0.02f);
                    art.GroundMotion(mesh, time);
                    art.FrameMotion(mesh, time);
                    Check(mesh, space.HalfWidth + SpecialPlateArt.MARGIN + 0.2f, 0.5f + SpecialPlateArt.MARGIN + 0.15f, id + " " + name + " at " + time);
                    Assert.That(mesh.Vertices.Count, Is.LessThan(5000), id + " " + name + " is drawn every frame");
                }
            }

            SpecialPlateArt plain = SpecialPlateArt.Create(id);
            mesh.Begin(1f, 0.02f);
            plain.Emblem(mesh);
            Check(mesh, 0.72f, 0.6f, id + " emblem");
            Assert.That(mesh.Indices, Is.Not.Empty);
            if (!plain.HasDisc) return;
            mesh.Begin(1f, 0.02f);
            plain.Disc(mesh);
            plain.DiscMotion(mesh, 1.3f);
            Check(mesh, 0.85f, 0.85f, id + " disc");
            Assert.That(mesh.Indices, Is.Not.Empty);
        }

        [Test]
        public void TheDrawnMedalsDifferFromOneAnotherAndOnlyTheRareOnesMove()
        {
            var seen = new HashSet<string>();
            foreach (string id in _drawn)
            {
                AchievementGoal goal = AchievementGoals.Find(id);
                // 皆传 and 真·皆传 VII and VIII move a little below their rare levels.
                int number = int.Parse(id.Substring(id.IndexOf('-') + 1));
                bool moves = goal.MedalRare || goal.Series is "FCLVL" or "APLVL" && number is 7 or 8;
                Assert.That(SpecialPlateArt.Create(id).Animated, Is.EqualTo(moves), id);
                foreach ((string name, PlateSpace space) in _spaces)
                {
                    SpecialPlateArt art = SpecialPlateArt.Create(id);
                    art.SetSpace(space);
                    string still = Print(mesh =>
                    {
                        art.Ground(mesh);
                        art.Frame(mesh);
                    });
                    Assert.That(seen.Add(name + still), Is.True, id + " looks like another one as a " + name);
                    if (!art.Animated) continue;
                    Assert.That(Paint(mesh => art.FrameMotion(mesh, 0.4f)), Is.Not.EqualTo(Paint(mesh => art.FrameMotion(mesh, 0.9f))), id + " " + name);
                }

                SpecialPlateArt disc = SpecialPlateArt.Create(id);
                if (!disc.HasDisc || !disc.Animated) continue;
                Assert.That(Paint(mesh => disc.DiscMotion(mesh, 0.4f)), Is.Not.EqualTo(Paint(mesh => disc.DiscMotion(mesh, 0.9f))), id);
            }
        }

        [Test]
        public void AMedalsLevelFollowsTheNumberInItsId()
        {
            // MedalStep counts a series' medals in the order the goals are listed; a medal listed out of
            // the order of its id's number would silently take another level's drawing (X-F3).
            foreach (var series in AchievementGoals.All.Where(goal => goal.MedalName != null).GroupBy(goal => goal.Series))
            {
                int before = int.MinValue;
                int level = 0;
                foreach (AchievementGoal goal in series)
                {
                    Assert.That(MedalStep.TryOf(goal.Id, out MedalStep step), Is.True, goal.Id);
                    Assert.That(step.Level, Is.EqualTo(++level), goal.Id);
                    Assert.That(step.Number, Is.GreaterThan(before), goal.Id + " is listed after a medal with a higher number");
                    before = step.Number;
                }
            }
        }

        [Test]
        public void EachMasteryLevelAddsToTheOneBelowItsSequence()
        {
            // I to VI and VII to X are a drawing each, and within each a level only adds. 11 to 14 (α,
            // ω, the star or galaxy, the garble) are four drawings of their own.
            foreach (string series in new[] { "FCLVL", "APLVL" })
            {
                foreach ((int first, int last) in new[] { (1, 6), (7, 10) })
                {
                    int before = 0;
                    for (int level = first; level <= last; level++)
                    {
                        SpecialPlateArt art = SpecialPlateArt.Create(series + "-" + level.ToString("00"));
                        art.SetSpace(_spaces[0].Space);
                        int vertices = Count(mesh =>
                        {
                            art.Ground(mesh);
                            art.Frame(mesh);
                        });
                        Assert.That(vertices, Is.GreaterThan(before), series + "-" + level);
                        before = vertices;
                    }
                }
            }
        }

        [Test]
        public void APlateTakesASpecialMedalAndGivesItUpAgain()
        {
            var plate = new MedalPlate(_canvas.transform, "Plate", new Vector2(400f, 80f));
            Assert.That(Graphics(plate.Root), Is.Empty, "nothing is built for a plain medal");
            plate.SetLook(MedalLook.Of(AchievementCopy.For("FCLVL-12")));
            plate.SetLocked(false);
            Assert.That(Graphics(plate.Root).Count(graphic => graphic.enabled), Is.EqualTo(4));
            Assert.That(Graphics(plate.Root).Count(graphic => graphic.enabled && graphic.IsAnimated), Is.EqualTo(2));
            Assert.That(Image(plate.Root, "Rim").enabled || Image(plate.Root, "Frame").enabled, Is.False, "its frame is its own");
            Assert.That(plate.Label.enableVertexGradient, Is.True);

            plate.SetLook(MedalLook.Of(AchievementCopy.For("CODA-01")));
            Assert.That(Image(plate.Root, "Frame").enabled, Is.True, "终乐章 keeps 虹阶's frame");
            Assert.That(Image(plate.Root, "GradeLine").enabled, Is.False, "the final barline divides its grade");

            // A legacy medal keeps its tier frame and mark.
            plate.SetLook(MedalLook.Of(AchievementCopy.For("manual_hits_50000")));
            Assert.That(Graphics(plate.Root).Any(graphic => graphic.enabled), Is.False);
            Assert.That(Image(plate.Root, "Frame").enabled, Is.True);
            Assert.That(plate.Label.enableVertexGradient, Is.False);
            plate.SetEmpty("未佩戴奖牌");
            Assert.That(plate.Label.text, Is.EqualTo("未佩戴奖牌"));
            plate.Dispose();
        }

        [Test]
        public void AStillMedalIsDrawnOnceAndBuildsNothingToMove()
        {
            var plate = new MedalPlate(_canvas.transform, "Plate", new Vector2(400f, 80f));
            plate.SetLook(MedalLook.Of(AchievementCopy.For("GREAT-04")));
            plate.SetLocked(false);
            Assert.That(Graphics(plate.Root).Select(graphic => graphic.name), Is.EquivalentTo(new[] { "SpecialGround", "SpecialFrame" }));
            Assert.That(Graphics(plate.Root).Any(graphic => graphic.IsAnimated), Is.False);
            Assert.That(plate.Root.GetComponentsInChildren<Canvas>(true), Is.Empty, "no canvas of its own");

            plate.SetLook(MedalLook.Of(AchievementCopy.For("GREAT-05")));
            Assert.That(Graphics(plate.Root).Count(graphic => graphic.enabled && graphic.IsAnimated), Is.EqualTo(1),
                "IV is rare; only the layer whose motion draws anything is drawn every frame");
            plate.SetLook(MedalLook.Of(AchievementCopy.For("HOLD-03")));
            Assert.That(Graphics(plate.Root).Count(graphic => graphic.enabled), Is.EqualTo(2), "牵丝 stands still again");
            plate.Dispose();
        }

        [Test]
        public void TheLevelsBelowTheRareMastersMoveALittle()
        {
            foreach (string id in new[] { "FCLVL-07", "APLVL-08" })
            {
                foreach ((string name, PlateSpace space) in _spaces)
                {
                    SpecialPlateArt art = SpecialPlateArt.Create(id);
                    art.SetSpace(space);
                    Assert.That(Print(mesh => art.GroundMotion(mesh, 0.4f)), Is.Empty, id + " " + name + " keeps its face still");
                    int plain = Count(mesh => art.FrameMotion(mesh, 0.4f));
                    SpecialPlateArt rare = SpecialPlateArt.Create(id.Substring(0, 6) + "10");
                    rare.SetSpace(space);
                    Assert.That(plain, Is.GreaterThan(0).And.LessThan(Count(mesh => rare.FrameMotion(mesh, 0.4f))), id + " " + name + " moves less than X");
                }
            }

            var medal = new AchievementMedal(_canvas.transform, "Disc", 108f);
            medal.Bind(AchievementCopy.For("APLVL-08"), AchievementState.Unlocked, 1f);
            Assert.That(Graphics(medal.Root).Count(graphic => graphic.enabled && graphic.IsAnimated), Is.EqualTo(1), "VIII's disc moves too");
        }

        [Test]
        public void AChipBuildsOnlyTheMotionsThatDrawOnIt()
        {
            int idle = 0;
            foreach (string id in _drawn.Where(id => SpecialPlateArt.Create(id).Animated))
            {
                var chip = new MedalChip(_canvas.transform, "Chip");
                chip.SetLook(MedalLook.Of(AchievementCopy.For(id)));
                SpecialPlateArt art = SpecialPlateArt.Create(id);
                art.SetSpace(_spaces[1].Space);
                (bool ground, bool frame) = SpecialMedalView.MovesIn(id, art, true);
                int moving = (ground ? 1 : 0) + (frame ? 1 : 0);
                Assert.That(Graphics(chip.Root).Count(graphic => graphic.enabled && graphic.IsAnimated), Is.EqualTo(moving), id);
                if (moving == 0)
                {
                    idle++;
                    Assert.That(chip.Root.GetComponentsInChildren<Canvas>(true), Is.Empty, id + " moves nothing on a chip: no canvas of its own");
                }

                UnityEngine.Object.DestroyImmediate(chip.Root.gameObject);
            }

            TestContext.WriteLine(idle + " rare medals stand still on a chip");
        }

        [Test]
        public void ASpecialMedalNotEarnedStandsStill()
        {
            var plate = new MedalPlate(_canvas.transform, "Plate", new Vector2(400f, 80f));
            plate.SetLook(MedalLook.Of(AchievementCopy.For("PRISM-01")));
            plate.SetLocked(true);
            Assert.That(Graphics(plate.Root).Count(graphic => graphic.enabled), Is.EqualTo(2));
            plate.Dispose();
        }

        [Test]
        public void AChipIsAsWideAsASpecialMedalsTextAsks()
        {
            var chip = new MedalChip(_canvas.transform, "Chip");
            chip.SetLook(MedalLook.Of(AchievementCopy.For("ENCORE-01")));
            float wide = chip.FitWidth;
            Assert.That(Graphics(chip.Root).Count(graphic => graphic.enabled), Is.EqualTo(4));
            chip.SetWidth(wide - 40f);
            Assert.That(chip.Root.sizeDelta.x, Is.EqualTo(wide - 40f));
            chip.SetLook(MedalLook.Of(AchievementCopy.For("FCLVL-11")));
            Assert.That(chip.FitWidth, Is.LessThan(wide));
            chip.SetEmpty("未佩戴奖牌");
            Assert.That(Graphics(chip.Root).Any(graphic => graphic.enabled), Is.False);
        }

        [Test]
        public void ADiscWearsTheSpecialFaceOnceReached()
        {
            var medal = new AchievementMedal(_canvas.transform, "Disc", 108f);
            AchievementLook look = AchievementCopy.For("APLVL-13");
            medal.Bind(look, AchievementState.InProgress, 0f);
            Assert.That(Graphics(medal.Root).Where(graphic => graphic.enabled).Select(graphic => graphic.name), Is.EqualTo(new[] { "MedalEmblem" }));
            Assert.That(Image(medal.Root, "MedalTrack").enabled, Is.True);
            medal.Bind(look, AchievementState.Claimable, 1f);
            Assert.That(Graphics(medal.Root).Count(graphic => graphic.enabled), Is.EqualTo(3));
            Assert.That(Image(medal.Root, "MedalTrack").enabled || Image(medal.Root, "MedalArc").enabled, Is.False, "its rim takes the ring's place");
            medal.Bind(AchievementCopy.For("APLVL-06"), AchievementState.Unlocked, 1f);
            Assert.That(Graphics(medal.Root).Count(graphic => graphic.enabled), Is.EqualTo(1));
            Assert.That(Image(medal.Root, "MedalArc").enabled, Is.True);
            medal.Bind(AchievementCopy.For("APLVL-08"), AchievementState.Unlocked, 1f);
            Assert.That(Graphics(medal.Root).Count(graphic => graphic.enabled), Is.EqualTo(3), "VIII wears the crystal disc, and it moves");
            medal.Bind(AchievementCopy.For("HOLD-05"), AchievementState.Unlocked, 1f);
            Assert.That(Graphics(medal.Root).Count(graphic => graphic.enabled), Is.EqualTo(1), "牵丝's plate is drawn, its disc is the plain one");
            Assert.That(Image(medal.Root, "MedalArc").enabled, Is.True);
        }

        [Test]
        public void EveryAvatarAnAchievementGivesIsDrawn()
        {
            var mesh = new VectorMesh();
            foreach (AchievementGoal goal in AchievementGoals.All.Where(goal => goal.AvatarId != null))
            {
                Assert.That(ProfileAvatars.IsKnown(goal.AvatarId), Is.True, goal.AvatarId);
                ProfileAvatars.Avatar avatar = ProfileAvatars.Find(goal.AvatarId);
                Assert.That(avatar.Kind == ProfileAvatars.Emblem.Art, Is.EqualTo(AvatarArt.Has(goal.AvatarId)), goal.AvatarId);
                if (avatar.Kind != ProfileAvatars.Emblem.Art) continue;
                mesh.Begin(1f, 0.02f);
                AvatarArt.Draw(mesh, goal.AvatarId, VectorMesh.Ink.Of(avatar.Color.r, avatar.Color.g, avatar.Color.b));
                Assert.That(mesh.Indices, Is.Not.Empty, goal.AvatarId);
                Check(mesh, 0.75f, 0.85f, goal.AvatarId);
            }

            // The three a special medal gives move, in a layer of their own that stays inside the disc at any time.
            foreach (AchievementGoal goal in AchievementGoals.All.Where(goal => goal.AvatarId != null))
            {
                Assert.That(AvatarArt.Moves(goal.AvatarId), Is.EqualTo(goal.MedalTier == MedalTiers.SPECIAL), goal.AvatarId);
                foreach (float time in new[] { 0f, 0.7f, 1.9f, 3.3f, 47.1f })
                {
                    mesh.Begin(1f, 0.02f);
                    AvatarArt.DrawMotion(mesh, goal.AvatarId, VectorMesh.Ink.Of(200, 160, 255), time);
                    Assert.That(mesh.Vertices.Count > 0, Is.EqualTo(goal.MedalTier == MedalTiers.SPECIAL), goal.AvatarId + " at " + time);
                    Check(mesh, 0.75f, 0.85f, goal.AvatarId + " at " + time);
                }
            }

            Assert.That(ProfileAvatars.All.Select(avatar => avatar.Id), Is.Unique);
            var view = new ProfileAvatarView(_canvas.transform, "Avatar", 112f);
            view.SetAvatar("prism_eye");
            Assert.That(Graphics(view.Root).Where(graphic => graphic.enabled).Select(graphic => graphic.name),
                Is.EquivalentTo(new[] { "Art", "ArtMotion", "OwnRim" }), "its emblem, what moves in it, and the 白昼折光 medal's rim in place of the plain one");
            Assert.That(Graphics(view.Root).Single(graphic => graphic.name == "ArtMotion").IsAnimated, Is.True);
            Assert.That(Image(view.Root, "Rim").enabled, Is.False);
            view.SetAvatar("halo");
            Assert.That(Graphics(view.Root).Where(graphic => graphic.enabled), Is.Empty);
            Assert.That(Image(view.Root, "Rim").enabled, Is.True, "the plain rim is back");
        }

        [Test]
        public void AStrokeLeavesOutWhatCannotBeSeen()
        {
            var mesh = new VectorMesh();
            VectorMesh.Path Line()
            {
                VectorMesh.Path path = mesh.NewPath();
                path.Add(0f, 0f);
                path.Add(10f, 0f);
                path.Subdivide(0.1f, false);
                return path;
            }

            mesh.Begin(1f, 0.02f);
            mesh.Stroke(Line(), false, 0.1f, VectorMesh.Ink.White(1f));
            int whole = mesh.Vertices.Count;
            mesh.Begin(1f, 0.02f);
            mesh.Stroke(Line(), false, 0.1f, new VectorMesh.Comet(VectorMesh.Ink.White(1f), VectorMesh.Ink.White(1f), 0.5f, 0.1f, false));
            Assert.That(mesh.Vertices.Count, Is.InRange(8, whole / 4));
            Check(mesh, 10f, 1f, "a comet");
            Assert.That(mesh.Vertices.Min(vertex => vertex.X), Is.GreaterThan(3.8f));
        }

        private static PlateSpace Plate(float aspect, float text)
        {
            float half = aspect * 0.5f - MedalArt.INSET;
            return new PlateSpace(aspect, false, -half + 0.83f, half - 0.93f, -half + 1.04f + text);
        }

        private static string Print(Action<VectorMesh> draw)
        {
            var mesh = new VectorMesh();
            mesh.Begin(1f, 0.02f);
            draw(mesh);
            return string.Join(";", mesh.Vertices.Select(vertex => vertex.X.ToString("F3") + "," + vertex.Y.ToString("F3") + "," + vertex.Ink.A.ToString("F2")));
        }

        /// <summary>Like <see cref="Print"/>, with colors too, for a motion that only shifts them.</summary>
        private static string Paint(Action<VectorMesh> draw)
        {
            var mesh = new VectorMesh();
            mesh.Begin(1f, 0.02f);
            draw(mesh);
            return string.Join(";", mesh.Vertices.Select(vertex => vertex.X.ToString("F3") + "," + vertex.Y.ToString("F3") + ","
                + vertex.Ink.R.ToString("F2") + "," + vertex.Ink.G.ToString("F2") + "," + vertex.Ink.B.ToString("F2") + "," + vertex.Ink.A.ToString("F2")));
        }

        private static int Count(Action<VectorMesh> draw)
        {
            var mesh = new VectorMesh();
            mesh.Begin(1f, 0.02f);
            draw(mesh);
            return mesh.Vertices.Count;
        }

        private static void Check(VectorMesh mesh, float reachX, float reachY, string what)
        {
            Assert.That(mesh.Indices.Count % 3, Is.Zero, what);
            Assert.That(mesh.Indices.All(index => index >= 0 && index < mesh.Vertices.Count), Is.True, what);
            foreach (VectorMesh.Vertex vertex in mesh.Vertices)
            {
                bool near = Math.Abs(vertex.X) <= reachX && Math.Abs(vertex.Y) <= reachY;
                // An edge that has faded out may lie further off.
                Assert.That(near || vertex.Ink.A < 0.004f && Math.Abs(vertex.X) + Math.Abs(vertex.Y) < 100f, Is.True,
                    what + " has a point at " + vertex.X + ", " + vertex.Y + " alpha " + vertex.Ink.A);
                Assert.That(vertex.Ink.A, Is.InRange(0f, 1.0001f), what);
            }
        }

        private static float Width(string text) => text.Sum(character => character < 0x2000 ? 0.5f : 1f);

        /// <summary>Every drawing but the emblem in a plate's band.</summary>
        private static VectorGraphic[] Graphics(RectTransform root) =>
            root.GetComponentsInChildren<VectorGraphic>(true).Where(graphic => graphic.transform.parent.name != "Face").ToArray();

        private static Image Image(RectTransform root, string name) =>
            root.GetComponentsInChildren<Image>(true).Single(image => image.name == name);
    }
}
