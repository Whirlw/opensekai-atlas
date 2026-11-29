using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>过段 (DANPASS): dan plates stacked one behind another, I to III.</summary>
        private static SpecialPlateArt DanClears(in MedalStep step) => new DanClearsArt(step.Level);

        /// <summary>
        /// 过段: every dan course passed leaves a plate. The medal is the newest dan plate, its corners cut,
        /// with the plates passed before it stacked behind, each set a step up and to the right so that its top
        /// and right edges peek out past the one in front: one plate behind at I, two at II, three at III.
        /// Every level uses the same lavender at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the lavender, its face lifted and evenly lit.
        /// II spreads the lavender toward its deep and pale ends, shades every rim from deep to pale and adds a
        /// fine inner line. III has the full ramp: a white glint along each stacked plate's top edge and a stone
        /// at each end of the stack.
        /// None of them moves.
        /// </summary>
        private sealed class DanClearsArt : SpecialPlateArt
        {
            // The lavender series: the lavender is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesLavender = Ink.Of(150, 140, 255);
            private static readonly Ink _seriesDeep = Ink.Of(98, 84, 222);
            private static readonly Ink _seriesPale = Ink.Of(212, 206, 255);
            private static readonly Ink _seriesLight = Ink.Of(246, 244, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(246, 244, 255);
            private static readonly Ink _textBottom = Ink.Of(198, 192, 255);

            /// <summary>How far each plate's corners are cut, along each side.</summary>
            private const float CUT = 0.1f;

            private const float SQRT2 = 1.4142135f;

            private readonly int _level;
            private readonly Ink _lavender;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _backTop;
            private readonly Ink _backBottom;

            public DanClearsArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the lavender's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _lavender = _seriesLavender;
                _deep = Ink.Lerp(_seriesLavender, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesLavender, _seriesPale, tone);
                _light = Ink.Lerp(_seriesLavender, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(50, 43, 122), Ink.Of(22, 18, 62), tone);
                _groundTop = Ink.Lerp(Ink.Of(63, 54, 144), Ink.Of(42, 36, 96), tone);
                _groundBottom = Ink.Lerp(Ink.Of(36, 31, 100), Ink.Of(14, 12, 40), tone);
                // The plates behind are a shade nearer the lavender than the face, so their edges read as plates.
                _backTop = Ink.Lerp(_groundTop, _seriesLavender, 0.22f);
                _backBottom = Ink.Lerp(_groundBottom, _seriesLavender, 0.16f);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>How far each plate behind is set up and to the right of the one in front; never past the cut.</summary>
            private float Step => Space.Compact ? 0.095f : 0.078f;

            private float LineWidth => Space.Compact ? 0.042f : 0.026f;

            /// <summary>The front plate and the stack behind it: the cut corners of all of them line up, so it has eight sides.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float c = CUT + grow * (2f - SQRT2);
                float d = _level * Step;
                path.Add(-w, 0f);
                path.Add(-w, h - c);
                path.Add(-w + c + d, h + d);
                path.Add(w - c + d, h + d);
                path.Add(w + d, h - c + d);
                path.Add(w + d, -h + c + d);
                path.Add(w - c, -h);
                path.Add(-w + c, -h);
                path.Add(-w, -h + c);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float step = Step;
                float line = LineWidth * 0.75f;
                // The plates passed before, from the farthest back to the nearest; the face hides all but their top and right edges.
                for (int k = _level; k >= 1; k--)
                {
                    float shift = k * step;
                    float fade = 1f - 0.14f * (k - 1);
                    Path back = m.NewPath();
                    Plate(back, shift, 0f);
                    m.Fill(back, new Point(shift, shift), new VectorMesh.Rise(_backBottom, _backTop, -h + shift, h + shift));
                    if (_level == 1) m.Stroke(back, true, line, _lavender);
                    else m.Stroke(back, true, line, new VectorMesh.Rise(_deep.With(fade), _pale.With(fade), -h + shift, h + shift));
                    // A white glint along the top edge at III.
                    if (_level >= 3) m.Line(-w + CUT + shift + 0.02f, h + shift, w - CUT + shift, h + shift, line * 0.4f, _light.With(0.85f * fade));
                }

                Path face = m.NewPath();
                Plate(face, 0f, 0f);
                m.Fill(face, new Point(0f, 0f), new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                // The grade's divider: a short upright rule, flat at I, deep to pale from II.
                if (HasGrade)
                {
                    float rule = h * (Space.Compact ? 0.7f : 0.62f);
                    m.Line(Space.Grade, rule, Space.Grade, -rule, Space.Compact ? 0.03f : 0.018f, _pale, _deep);
                }

                if (Space.Compact) return;

                // The colour band on the left, cut like the plate.
                float band = Space.Band;
                Path left = m.NewPath();
                left.Add(-w, 0f);
                left.Add(-w, h - CUT);
                left.Add(-w + CUT, h);
                left.Add(band, h);
                left.Add(band, -h);
                left.Add(-w + CUT, -h);
                left.Add(-w, -h + CUT);
                m.Fill(left, new Point((band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _lavender.With(0.34f), -h, h));
                m.Line(band, h, band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _deep.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                // The front plate's rim: one flat lavender at I, deep to pale from II.
                Path face = m.NewPath();
                Plate(face, 0f, 0f);
                if (_level == 1) m.Stroke(face, true, LineWidth, _lavender);
                else m.Stroke(face, true, LineWidth, new VectorMesh.Rise(_deep, _pale, -h, h));

                // A fine inner line from II.
                if (_level >= 2)
                {
                    Path inner = m.NewPath();
                    Plate(inner, 0f, compact ? -0.07f : -0.048f);
                    m.Stroke(inner, true, compact ? 0.016f : 0.009f, _pale.With(_level >= 3 ? 0.7f : 0.5f));
                }

                if (_level < 3) return;
                // A stone at each end of the stack: on the front plate's left end and the last plate's right end.
                float size = compact ? 0.075f : 0.058f;
                float d = _level * Step;
                m.Diamond(-w, 0f, size, _lavender, _light);
                m.Diamond(w + d, d, size, _lavender, _light);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a dan plate with one passed plate stacked behind it for each level.
                const float EMBLEM_STEP = 0.09f;
                float start = -_level * EMBLEM_STEP * 0.5f;
                for (int k = _level; k >= 0; k--)
                {
                    float x = start + k * EMBLEM_STEP;
                    Path rim = m.NewPath();
                    EmblemPlate(rim, x, x, 0.335f, 0.2f, 0.085f);
                    m.Fill(rim, new Point(x, x), _rim);
                    Path plate = m.NewPath();
                    EmblemPlate(plate, x, x, 0.3f, 0.165f, 0.07f);
                    m.Fill(plate, new Point(x, x), k == 0 ? _textTop : _lavender.With(0.9f - 0.15f * (k - 1)));
                }

                // The front plate's name line.
                m.Line(start - 0.17f, start, start + 0.17f, start, 0.05f, _deep);
            }

            /// <summary>A plate's eight sides, set <paramref name="shift"/> up and to the right and grown by <paramref name="grow"/>.</summary>
            private void Plate(Path path, float shift, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float c = CUT + grow * (2f - SQRT2);
                path.Add(-w + shift, shift);
                path.Add(-w + shift, h - c + shift);
                path.Add(-w + c + shift, h + shift);
                path.Add(w - c + shift, h + shift);
                path.Add(w + shift, h - c + shift);
                path.Add(w + shift, -h + c + shift);
                path.Add(w - c + shift, -h + shift);
                path.Add(-w + c + shift, -h + shift);
                path.Add(-w + shift, -h + c + shift);
            }

            /// <summary>A small plate with cut corners for the emblem.</summary>
            private static void EmblemPlate(Path path, float x, float y, float half, float tall, float cut)
            {
                path.Add(x - half, y + tall - cut);
                path.Add(x - half + cut, y + tall);
                path.Add(x + half - cut, y + tall);
                path.Add(x + half, y + tall - cut);
                path.Add(x + half, y - tall + cut);
                path.Add(x + half - cut, y - tall);
                path.Add(x - half + cut, y - tall);
                path.Add(x - half, y - tall + cut);
            }
        }
    }
}
