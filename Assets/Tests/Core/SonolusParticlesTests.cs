using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.MaterialPacks;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.Core
{
    /// <summary>
    /// <see cref="SonolusParticles"/> draws the upstream engine's particle effects with the live's hit effect atlas:
    /// each effect name gets a kind and a colour set, effects live for their duration (or until destroyed, when
    /// looped), their quads stay inside the atlas's cells and the effect's quad, and an upstream level's run spawns
    /// effects that all go out by its end.
    /// </summary>
    public class SonolusParticlesTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string FIXTURE_DIRECTORY = "Tools/fixtures/next-sekai-stage";
        private const double DELTA_TIME = 1.0 / 60.0;

        private static SonolusEngine _engine;

        [OneTimeSetUp]
        public void LoadEngine()
        {
            if (_engine != null) return;
            using (var play = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes")))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                _engine = SonolusEngine.Load(play, configuration,
                    File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }
        }

        [TestCase("#NOTE_CIRCULAR_TAP_CYAN", SonolusParticleKind.Circular, SonolusParticlePalette.Tap)]
        [TestCase("#NOTE_LINEAR_TAP_RED", SonolusParticleKind.Linear, SonolusParticlePalette.Flick)]
        [TestCase("#NOTE_CIRCULAR_TAP_YELLOW", SonolusParticleKind.Circular, SonolusParticlePalette.Critical)]
        [TestCase("#NOTE_LINEAR_ALTERNATIVE_RED", SonolusParticleKind.Directional, SonolusParticlePalette.Flick)]
        [TestCase("#NOTE_CIRCULAR_HOLD_GREEN", SonolusParticleKind.HoldCircular, SonolusParticlePalette.Hold)]
        [TestCase("#NOTE_LINEAR_HOLD_GREEN", SonolusParticleKind.HoldLinear, SonolusParticlePalette.Hold)]
        [TestCase("#NOTE_CIRCULAR_ALTERNATIVE_GREEN", SonolusParticleKind.Tick, SonolusParticlePalette.Hold)]
        [TestCase("#LANE_LINEAR", SonolusParticleKind.Lane, SonolusParticlePalette.Tap)]
        public void StandardEffectsGetTheirKindAndColour(string name, SonolusParticleKind kind, SonolusParticlePalette palette)
        {
            SonolusParticleStyle style = SonolusParticleStyle.For(name);
            Assert.That(style.Kind, Is.EqualTo(kind));
            Assert.That(style.Palette, Is.EqualTo(palette));
        }

        [Test]
        public void EffectsDrawWithTheirHitEffectSlotsAtlas()
        {
            var slots = new HashSet<string>();
            foreach (string name in _engine.ParticleEffectNames)
            {
                string slot = SonolusParticleSlots.SlotOf(name);
                Assert.That(slot != null, Is.EqualTo(SonolusParticleStyle.For(name).IsDrawn && !IsSlotOrTrail(name)), name);
                if (slot == null) continue;
                Assert.That(MaterialHitFxSlots.HasSlot(slot), Is.True, $"{name} -> {slot}");
                Assert.That(MaterialHitFxSlots.IsTrail(slot), Is.False, name);
                slots.Add(slot);
            }

            // Every common-atlas slot but the Great and Good ones, which upstream never plays, and the damage flash.
            var expected = MaterialHitFxSlots.Slots.Where(slot => !MaterialHitFxSlots.IsTrail(slot) && !slot.Contains(".great.")
                && !slot.Contains(".good.") && slot != "hitFx.screen.damage");
            Assert.That(slots, Is.EquivalentTo(expected));
        }

        [Test]
        public void EachEffectsQuadsCarryItsTextureLayer()
        {
            var particles = new SonolusParticles(new[] { "#NOTE_CIRCULAR_TAP_CYAN", "#NOTE_LINEAR_TAP_CYAN" });
            particles.SetLayer(1, 2);
            particles.BeginFrame(0);
            particles.Spawn(0, -1, -1, -1, 1, 1, 1, 1, -1, 1.0, false);
            particles.Emit(0.1);
            int first = particles.QuadCount;
            particles.Spawn(1, -1, -1, -1, 1, 1, 1, 1, -1, 1.0, false);
            particles.Emit(0.1);
            Assert.That(first, Is.GreaterThan(0));
            Assert.That(particles.QuadCount, Is.GreaterThan(first));
            Assert.That(particles.Layers.Take(first), Is.All.EqualTo(0));
            Assert.That(particles.Layers.Skip(first).Take(particles.QuadCount - first), Is.All.EqualTo(2));
        }

        [TestCase("#LANE_LINEAR", "hitFx.lane.tap")]
        [TestCase("Sekai Critical Down Flick Lane Linear", "hitFx.lane.critical.flick")]
        [TestCase("Sekai Normal Note Circular", "hitFx.normal.perfect.aura")]
        [TestCase("Sekai Critical Slide Note Linear", "hitFx.critical.long.particles")]
        [TestCase("Sekai Flick Note Directional", "hitFx.flick.flash")]
        [TestCase("Sekai Critical Trace Note Circular", "hitFx.critical.trace.aura")]
        [TestCase("Sekai Normal Slide Tick Note", "hitFx.tick.aura")]
        [TestCase("Sekai Normal Slide Connector Linear", "hitFx.long.hold.particles")]
        // A colour picks the art: red the flick set, yellow the critical set, green the hold set.
        [TestCase("Sekai Slide Note Circular Red", "hitFx.flick.aura")]
        [TestCase("#NOTE_LINEAR_TAP_YELLOW", "hitFx.critical.particles")]
        [TestCase("#NOTE_CIRCULAR_HOLD_GREEN", "hitFx.long.hold.aura")]
        public void AnEffectTakesTheSlotOfItsKindAndColour(string name, string slot) =>
            Assert.That(SonolusParticleSlots.SlotOf(name), Is.EqualTo(slot));

        private static bool IsSlotOrTrail(string name)
        {
            SonolusParticleKind kind = SonolusParticleStyle.For(name).Kind;
            return kind == SonolusParticleKind.Slot || kind == SonolusParticleKind.Trail;
        }

        [Test]
        public void EmptyLaneLightIsPlainWhite()
        {
            SonolusParticleStyle style = SonolusParticleStyle.For("#LANE_LINEAR");
            Assert.That(style.Plain, Is.True);
            Assert.That(style.Tint, Is.EqualTo(0xFFFFFFu));
            Assert.That(SonolusParticleStyle.For("#NOTE_LINEAR_TAP_PURPLE").Tint, Is.Not.EqualTo(0xFFFFFFu), "no purple set: tinted");
            Assert.That(SonolusParticleStyle.For(null).IsDrawn, Is.False);
            Assert.That(SonolusParticleStyle.For("Something Else").IsDrawn, Is.False);
        }

        // The engine's own effects: every one its notes and connectors spawn has a kind, and the note-named ones
        // take the note's colours unless the name ends with a colour (a level's own note colours).
        [Test]
        public void TheEnginesEffectsAreDrawn()
        {
            IReadOnlyList<string> names = _engine.ParticleEffectNames;
            var styles = names.Select(SonolusParticleStyle.For).ToList();
            var undrawn = names.Where((name, i) => !styles[i].IsDrawn).ToList();
            TestContext.WriteLine($"{names.Count} effects; not drawn: {string.Join(", ", undrawn.Take(20))}");
            foreach (SonolusParticleKind kind in Enum.GetValues(typeof(SonolusParticleKind)))
            {
                TestContext.WriteLine($"{kind}: {styles.Count(s => s.Kind == kind)}");
            }

            Assert.That(undrawn.Count, Is.LessThan(names.Count / 10), "almost every effect is drawn");
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (!name.StartsWith("Sekai ", StringComparison.Ordinal) || !styles[i].IsDrawn) continue;
                string last = name.Substring(name.LastIndexOf(' ') + 1);
                if (_colors.Contains(last))
                {
                    Assert.That(styles[i].Palette, Is.EqualTo(PaletteOf(last)), name);
                    continue;
                }

                if (name.Contains("Critical")) Assert.That(styles[i].Palette, Is.EqualTo(SonolusParticlePalette.Critical), name);
                else if (name.Contains("Flick")) Assert.That(styles[i].Palette, Is.EqualTo(SonolusParticlePalette.Flick), name);
            }
        }

        private static readonly string[] _colors = { "Neutral", "Red", "Green", "Blue", "Yellow", "Purple", "Cyan", "Black" };

        private static SonolusParticlePalette PaletteOf(string color)
        {
            switch (color)
            {
                case "Red": return SonolusParticlePalette.Flick;
                case "Green": return SonolusParticlePalette.Hold;
                case "Yellow": return SonolusParticlePalette.Critical;
                default: return SonolusParticlePalette.Tap;
            }
        }

        [Test]
        public void AnEffectLivesForItsDurationAndALoopUntilDestroyed()
        {
            var particles = new SonolusParticles(new[] { "#NOTE_CIRCULAR_TAP_CYAN", "#NOTE_CIRCULAR_HOLD_GREEN", "Unknown" });
            particles.BeginFrame(1.0);
            particles.Spawn(0, -1, -1, -1, 1, 1, 1, 1, -1, 0.5, false);
            int loop = particles.Spawn(1, -1, -1, -1, 1, 1, 1, 1, -1, 1.0, true);
            int unknown = particles.Spawn(2, -1, -1, -1, 1, 1, 1, 1, -1, 1.0, false);
            Assert.That(particles.Has(2), Is.False);
            Assert.That(unknown, Is.Not.Zero, "a handle all the same");
            Assert.That(particles.Count, Is.EqualTo(2));

            particles.Emit(1.25);
            Assert.That(particles.Count, Is.EqualTo(2));
            Assert.That(particles.QuadCount, Is.GreaterThan(0));
            particles.Emit(1.5);
            Assert.That(particles.Count, Is.EqualTo(1), "the hit is over");
            particles.Emit(10.3);
            Assert.That(particles.Count, Is.EqualTo(1), "the loop goes round");
            Assert.That(particles.QuadCount, Is.GreaterThan(0));
            particles.Destroy(loop);
            particles.Destroy(loop);
            particles.Emit(10.4);
            Assert.That(particles.Count, Is.Zero);
            Assert.That(particles.QuadCount, Is.Zero);
        }

        [Test]
        public void DestroyingOneEffectKeepsTheOthersHandles()
        {
            var particles = new SonolusParticles(new[] { "#NOTE_CIRCULAR_HOLD_GREEN" });
            int[] handles = Enumerable.Range(0, 100)
                .Select(i => particles.Spawn(0, i, 0, i, 1, i + 1, 1, i + 1, 0, 1.0, true)).ToArray();
            for (int i = 0; i < handles.Length; i += 2) particles.Destroy(handles[i]);
            for (int i = 1; i < handles.Length; i += 2) particles.Move(handles[i], -1, -1, -1, 1, 1, 1, 1, -1);

            particles.Emit(0.25);
            Assert.That(particles.Count, Is.EqualTo(50));
            float[] corners = particles.Corners;
            for (int i = 0; i < particles.QuadCount * 8; i++)
            {
                Assert.That(Math.Abs(corners[i]), Is.LessThanOrEqualTo(1.0001f), "every live effect was moved to the middle");
            }
        }

        // Each quad lies inside its effect's quad (the cells are scaled within it) and samples one cell of the atlas.
        [Test]
        public void QuadsStayInsideTheirEffectAndTheAtlas()
        {
            var names = new[]
            {
                "#LANE_LINEAR", "Sekai Note Lane Linear", "#NOTE_CIRCULAR_TAP_YELLOW", "#NOTE_LINEAR_TAP_GREEN",
                "#NOTE_LINEAR_ALTERNATIVE_RED", "#NOTE_CIRCULAR_ALTERNATIVE_GREEN", "Sekai Slot Linear Tap Cyan",
                "Sekai Trail Linear", "#NOTE_CIRCULAR_HOLD_YELLOW", "#NOTE_LINEAR_HOLD_GREEN",
            };
            var particles = new SonolusParticles(names);
            for (int id = 0; id < names.Length; id++)
            {
                Assert.That(particles.StyleOf(id).IsDrawn, names[id]);
                particles.Spawn(id, 2, 3, 2, 5, 4, 5, 4, 3, 1.0, id >= 8);
            }

            for (double now = 0; now < 1; now += 0.05)
            {
                particles.Emit(now);
                for (int q = 0; q < particles.QuadCount; q++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float x = particles.Corners[q * 8 + k * 2], y = particles.Corners[q * 8 + k * 2 + 1];
                        Assert.That(x, Is.InRange(2f - 1e-4f, 4f + 1e-4f));
                        Assert.That(y, Is.InRange(3f - 1e-4f, 5f + 1e-4f));
                    }

                    float left = particles.TextureRects[q * 4], bottom = particles.TextureRects[q * 4 + 1];
                    float right = particles.TextureRects[q * 4 + 2], top = particles.TextureRects[q * 4 + 3];
                    Assert.That(left, Is.InRange(0f, 1f));
                    Assert.That(top, Is.InRange(0f, 1f));
                    Assert.That(right, Is.GreaterThan(left));
                    Assert.That(top, Is.GreaterThan(bottom));
                    Assert.That((right - left) * SonolusParticles.ATLAS_SIZE, Is.LessThanOrEqualTo(128f));
                }
            }
        }

        // The engine spawns the hits' effects as it judges the notes and keeps the holds' effects while they are
        // held; by the end of the level every one has gone out.
        [TestCase("test")]
        [TestCase("color-demo")]
        public void AnUpstreamLevelsEffectsAllGoOut(string level)
        {
            SonolusLevel sonolusLevel;
            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, level, "level-data.json.gz")))
            {
                sonolusLevel = SonolusLevel.Load(stream);
            }

            var particles = new SonolusParticles(_engine.ParticleEffectNames);
            var host = new ParticleHost(particles);
            var runtime = new SonolusPlayRuntime(_engine, sonolusLevel.PlayableBy(_engine), host, 16.0 / 9.0,
                new Dictionary<string, double>());
            runtime.Prepare();
            var autoplay = new SonolusAutoplay(runtime);
            double end = Enumerable.Range(0, runtime.LevelEntityCount)
                .Where(e => _engine.Archetypes[runtime.ArchetypeOf(e)].HasInput)
                .Max(e => runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME)) + 2;
            int most = 0, mostQuads = 0;
            for (int n = 0; n * DELTA_TIME < end; n++)
            {
                double time = n * DELTA_TIME;
                particles.BeginFrame(time);
                runtime.Step(time, DELTA_TIME, autoplay.Touches(time, DELTA_TIME));
                particles.Emit(time);
                most = Math.Max(most, particles.Count);
                mostQuads = Math.Max(mostQuads, particles.QuadCount);
            }

            TestContext.WriteLine($"{host.Spawned} spawned, {host.Looped} looped; at most {most} effects, {mostQuads} quads");
            Assert.That(host.Spawned, Is.GreaterThan(0));
            Assert.That(host.Looped, Is.GreaterThan(0), "the holds' effects");
            Assert.That(particles.Count, Is.Zero, "every effect went out");
        }

        private sealed class ParticleHost : NullSonolusPlayHost
        {
            private readonly SonolusParticles _particles;

            internal ParticleHost(SonolusParticles particles) => _particles = particles;

            internal int Spawned;
            internal int Looped;

            public override bool HasParticleEffect(int effectId) => _particles.Has(effectId);

            public override int SpawnParticleEffect(int effectId, double x1, double y1, double x2, double y2, double x3,
                double y3, double x4, double y4, double duration, bool loop)
            {
                if (_particles.Has(effectId))
                {
                    Spawned++;
                    if (loop) Looped++;
                }

                return _particles.Spawn(effectId, x1, y1, x2, y2, x3, y3, x4, y4, duration, loop);
            }

            public override void MoveParticleEffect(int handle, double x1, double y1, double x2, double y2, double x3,
                double y3, double x4, double y4) => _particles.Move(handle, x1, y1, x2, y2, x3, y3, x4, y4);

            public override void DestroyParticleEffect(int handle) => _particles.Destroy(handle);
        }
    }
}
