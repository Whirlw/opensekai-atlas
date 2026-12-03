using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>复习 (REVIEW): a well-revised book with index tabs standing up from its top edge, I to IV.</summary>
        private static SpecialPlateArt Review(in MedalStep step) => new ReviewArt(step.Level);

        /// <summary>
        /// 复习: a book gone over again and again. The plate is its cover with the spine as the band, index tabs
        /// stand up from behind its top edge, and a ribbon bookmark runs down the grade's divider and hangs out
        /// past the bottom edge in a forked tail.
        /// Every level uses the same blue at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the blue, its face lifted and evenly lit: one frame line,
        /// two tabs and the bookmark.
        /// II adds a third tab; the blue spreads toward its deep and pale ends, so the tabs alternate pale and
        /// deep and the bookmark gets a pale core.
        /// III adds a fourth tab and a fine inner border on the cover, and the tabs get a light top edge.
        /// IV adds a fifth tab, the full ramp and the white highlights, and a white-hearted stone at each end
        /// and on the bookmark.
        /// None of them moves.
        /// </summary>
        private sealed class ReviewArt : SpecialPlateArt
        {
            private const int TOP_LEVEL = 4;

            // The blue series: the blue is the middle of its ramp, the deep blue its dark end, the pale and the white its lights.
            private static readonly Ink _seriesBlue = Ink.Of(141, 182, 253);
            private static readonly Ink _seriesDeep = Ink.Of(78, 132, 240);
            private static readonly Ink _seriesPale = Ink.Of(198, 220, 255);
            private static readonly Ink _seriesLight = Ink.Of(242, 247, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(238, 244, 255);
            private static readonly Ink _textBottom = Ink.Of(176, 204, 255);

            private readonly int _level;
            private readonly Ink _blue;
            private readonly Ink _dark;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            public ReviewArt(int level)
            {
                _level = Math.Max(1, Math.Min(TOP_LEVEL, level));
                // How far the blue's range is spread: flat at I, the full ramp at IV.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.4f : _level == 3 ? 0.72f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _blue = _seriesBlue;
                _dark = Ink.Lerp(_seriesBlue, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesBlue, _seriesPale, tone);
                _light = Ink.Lerp(_seriesBlue, _seriesLight, glint);
                // The darks are lifted below IV at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(40, 72, 146), Ink.Of(14, 27, 60), tone);
                _groundTop = Ink.Lerp(Ink.Of(44, 84, 172), Ink.Of(36, 65, 128), tone);
                _groundBottom = Ink.Lerp(Ink.Of(28, 56, 121), Ink.Of(20, 34, 66), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>Two tabs at I and one more at each level.</summary>
            private int TabCount => _level + 1;

            private float TabHalf => Space.Compact ? 0.1f : 0.12f;

            /// <summary>How high a tab stands over the plate's middle.</summary>
            private float TabTop => Space.HalfHeight + (Space.Compact ? 0.17f : 0.15f);

            private float TabRound => 0.04f;

            private float Rim => Space.Compact ? 0.02f : 0.012f;

            /// <summary>Where the bookmark hangs: on the grade's divider, or near the right end.</summary>
            private float MarkX => HasGrade ? Space.Grade : Space.HalfWidth - (Space.Compact ? 0.36f : 0.4f);

            private float MarkHalf => Space.Compact ? 0.055f : 0.04f;

            /// <summary>How far the bookmark's tail hangs below the bottom edge.</summary>
            private float MarkTail => Space.Compact ? 0.13f : 0.15f;

            /// <summary>The cover with the tabs standing up from its top edge.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.005f, Space.Radius + grow);
                float top = TabTop + grow;
                path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 6);
                for (int i = TabCount - 1; i >= 0; i--)
                {
                    float x = TabX(i);
                    float half = Math.Max(0.01f, TabHalf + grow);
                    // Tabs grown into each other meet halfway instead of crossing.
                    float left = Math.Max(x - half, i < TabCount - 1 ? (x + TabX(i + 1)) * 0.5f : -w + r);
                    float right = Math.Min(x + half, i > 0 ? (x + TabX(i - 1)) * 0.5f : w - r);
                    float round = Math.Max(0.005f, Math.Min(TabRound + grow, (right - left) * 0.5f));
                    path.Add(left, h);
                    path.Arc(left + round, top - round, round, round, PI, PI * 0.5f, 3);
                    path.Arc(right - round, top - round, round, round, PI * 0.5f, 0f, 3);
                    path.Add(right, h);
                }

                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 6);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 6);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 6);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                // The tabs stand behind the cover, so the cover hides their feet.
                for (int i = 0; i < TabCount; i++) Tab(m, TabX(i), i);
                Path face = m.NewPath();
                Cover(face);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                // The spine as the band.
                float band = Space.Band;
                float r = Space.Radius;
                Path spine = m.NewPath();
                spine.Add(band, h);
                spine.Arc(-w + r, h - r, r, r, PI * 0.5f, PI, 6);
                spine.Arc(-w + r, -h + r, r, r, PI, PI * 1.5f, 6);
                spine.Add(band, -h);
                m.Fill(spine, new Point((band - w) * 0.5f, 0f), new VectorMesh.Rise(_dark.With(0.2f), _blue.With(0.34f), -h, h));
                m.Line(band, h, band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _dark.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                if (_level >= 3) InnerBorder(m);
                Bookmark(m);
                // The one frame line round the cover: flat at I, deep below and pale above from II.
                Path face = m.NewPath();
                Cover(face);
                m.Stroke(face, true, compact ? 0.05f : 0.032f, new VectorMesh.Rise(_dark, _pale, -h, h));
                if (_level < TOP_LEVEL) return;

                // A stone at each end and one on the bookmark.
                float size = compact ? 0.075f : 0.055f;
                m.Diamond(-w, 0f, size, _pale, _light);
                m.Diamond(w, 0f, size, _pale, _light);
                if (!compact) m.Diamond(MarkX, 0f, MarkHalf * 1.5f, _pale, _light);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a book with its tabs, one more for each level, and its bookmark's tail.
                // Wide flat tabs from the bookmark's side leftward, each laid over the one to its left as dividers.
                int count = TabCount;
                float pitch = Math.Min(0.13f, 0.44f / (count - 1));
                for (int i = count - 1; i >= 0; i--)
                {
                    float x = 0.2f - i * pitch;
                    Path back = m.NewPath();
                    TabShape(back, x, 0.12f, 0.1f, 0.4f, 0.06f);
                    m.Fill(back, new Point(x, 0.25f), _rim);
                    Path tab = m.NewPath();
                    TabShape(tab, x, 0.09f, 0.1f, 0.37f, 0.04f);
                    m.Fill(tab, new Point(x, 0.25f), (i & 1) == 0 ? _textTop : _blue);
                }

                m.Box(0f, -0.08f, 0.33f, 0.3f, 0.06f, _rim);
                m.BoxLine(0f, -0.08f, 0.3f, 0.27f, 0.05f, 0.06f, _textTop);
                m.Line(-0.17f, 0.0f, 0.08f, 0.0f, 0.045f, _textTop.With(0.6f));
                m.Line(-0.17f, -0.14f, 0.02f, -0.14f, 0.045f, _textTop.With(0.6f));
                Path tail = m.NewPath();
                Ribbon(tail, 0.17f, 0.06f, -0.02f, -0.5f, 0.06f);
                m.Fill(tail, new Point(0.17f, -0.22f), _blue);
            }

            /// <summary>Where tab <paramref name="i"/> stands, 0 the one nearest the bookmark and the rest leftward.</summary>
            private float TabX(int i)
            {
                float right = MarkX - (Space.Compact ? 0.2f : 0.3f);
                float leftmost = -Space.HalfWidth + Space.Radius + TabHalf + 0.04f;
                float pitch = Space.Compact ? 0.27f : 0.34f;
                if (TabCount > 1) pitch = Math.Max(0f, Math.Min(pitch, (right - leftmost) / (TabCount - 1)));
                return right - i * pitch;
            }

            /// <summary>The cover's rounded edge.</summary>
            private void Cover(Path path)
            {
                path.Box(0f, 0f, Space.HalfWidth, Space.HalfHeight, Space.Radius);
            }

            /// <summary>
            /// One index tab: a rimmed flat blue tab at I; from II the tabs alternate deep and pale; from III
            /// with a light top edge.
            /// </summary>
            private void Tab(VectorMesh m, float x, int i)
            {
                float half = TabHalf;
                float top = TabTop;
                float bottom = Space.HalfHeight - 0.05f;
                float round = TabRound;
                float rim = Rim;
                Path back = m.NewPath();
                TabShape(back, x, half + rim, bottom, top + rim, round + rim);
                m.Fill(back, new Point(x, (bottom + top) * 0.5f), _rim);
                Path body = m.NewPath();
                TabShape(body, x, half, bottom, top, round);
                Ink low = (i & 1) == 0 ? _blue : _dark;
                Ink high = (i & 1) == 0 ? _pale : _blue;
                m.Fill(body, new Point(x, (bottom + top) * 0.5f), new VectorMesh.Rise(low, high, Space.HalfHeight, top));
                if (_level < 3) return;
                float edge = top - (Space.Compact ? 0.024f : 0.018f);
                m.Line(x - half + round, edge, x + half - round, edge, Space.Compact ? 0.018f : 0.012f, _light.With(0.85f));
            }

            /// <summary>
            /// The bookmark down the grade's divider: a rimmed flat ribbon with a forked tail at I, a pale core from II.
            /// </summary>
            private void Bookmark(VectorMesh m)
            {
                float x = MarkX;
                float h = Space.HalfHeight;
                float half = MarkHalf;
                float rim = Rim;
                float end = -h - MarkTail;
                float fork = Space.Compact ? 0.06f : 0.05f;
                Path back = m.NewPath();
                Ribbon(back, x, half + rim, h, end - rim, fork);
                m.Fill(back, new Point(x, 0f), _rim);
                Path body = m.NewPath();
                Ribbon(body, x, half, h, end, fork);
                m.Fill(body, new Point(x, 0f), new VectorMesh.Rise(_dark, _blue, end, h));
                if (_level < 2) return;
                m.Line(x, h, x, end + fork + 0.02f, half * 0.5f, _pale.With(0.55f), _pale.With(_level >= 3 ? 0.9f : 0.7f));
            }

            /// <summary>The fine inner border on the cover from III, right of the spine on the larger plates.</summary>
            private void InnerBorder(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Ink ink = _blue.With(0.6f);
                if (Space.Compact)
                {
                    float inset = 0.075f;
                    m.BoxLine(0f, 0f, w - inset, h - inset, Math.Max(0.01f, Space.Radius - inset), 0.024f, ink);
                    return;
                }

                float d = 0.055f;
                float r = Math.Max(0.01f, Space.Radius - d);
                Path line = m.NewPath();
                line.Add(Space.Band, h - d);
                line.Arc(w - d - r, h - d - r, r, r, PI * 0.5f, 0f, 5);
                line.Arc(w - d - r, -h + d + r, r, r, 0f, -PI * 0.5f, 5);
                line.Add(Space.Band, -h + d);
                m.Stroke(line, false, 0.012f, ink);
            }

            /// <summary>A tab's shape: straight sides from its foot, the top corners round.</summary>
            private static void TabShape(Path path, float x, float half, float bottom, float top, float round)
            {
                round = Math.Min(round, half);
                path.Add(x - half, bottom);
                path.Arc(x - half + round, top - round, round, round, PI, PI * 0.5f, 4);
                path.Arc(x + half - round, top - round, round, round, PI * 0.5f, 0f, 4);
                path.Add(x + half, bottom);
            }

            /// <summary>A ribbon from <paramref name="top"/> down to a forked tail at <paramref name="end"/>.</summary>
            private static void Ribbon(Path path, float x, float half, float top, float end, float fork)
            {
                path.Add(x - half, top);
                path.Add(x + half, top);
                path.Add(x + half, end);
                path.Add(x, end + fork);
                path.Add(x - half, end);
            }
        }
    }
}
