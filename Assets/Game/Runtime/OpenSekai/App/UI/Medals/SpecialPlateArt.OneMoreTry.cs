using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>再试一次 (RETRY): a frame whose right end curls back into a retry arrow, I and II.</summary>
        private static SpecialPlateArt OneMoreTry(in MedalStep step) => new OneMoreTryArt(step.Level);

        /// <summary>
        /// 再试一次: one more try. The plate's right end is a round end, and the frame line that runs along the
        /// top turns down round it and, where it meets the bottom line, curls back up inside as a retry arrow:
        /// a ring round the grade whose head aims back at the top line it came from.
        /// Both levels use the same green at the same hue and saturation; only the light and dark range widens.
        /// I is flat: the frame, the curl and its head all in one mid-tone of the green, the face lifted and
        /// evenly lit, a plain retry arrow in the band.
        /// II spreads the green from its deep to its pale end with a dark rim under the frame and white on the
        /// heads, and adds a second turn: a fine outer line that loops round the whole plate and comes back
        /// round the ring to a head of its own, with a stone where it rounds the left end and a stone where it
        /// starts, which that head comes back to; its band arrow gets an inner turn as well.
        /// Neither moves.
        /// </summary>
        private sealed class OneMoreTryArt : SpecialPlateArt
        {
            // The green series: the series green is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesGreen = Ink.Of(152, 220, 124);
            private static readonly Ink _seriesDeep = Ink.Of(142, 218, 116);
            private static readonly Ink _seriesPale = Ink.Of(206, 246, 188);
            private static readonly Ink _seriesLight = Ink.Of(246, 255, 240);

            // The light text, the same at both levels.
            private static readonly Ink _textTop = Ink.Of(240, 255, 232);
            private static readonly Ink _textBottom = Ink.Of(180, 232, 156);

            /// <summary>Where the curl ends on its ring: 150°, upper left, so its head aims back at the top line.</summary>
            private const float CURL_END = -PI * 7f / 6f;

            /// <summary>Where II's outer turn ends: lower right, its head aiming at the bottom line it starts from.</summary>
            private const float LOOP_END = -PI * 0.38f;

            private readonly int _level;
            private readonly Ink _green;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at II.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _frame = new Path();
            private readonly Path _curl = new Path();
            private readonly Path _loop = new Path();

            public OneMoreTryArt(int level)
            {
                _level = Math.Max(1, Math.Min(2, level));
                bool top = _level >= 2;
                // The lines start as one flat green and spread toward the deep and the pale at II.
                _green = _seriesGreen;
                _deep = top ? _seriesDeep : _seriesGreen;
                _pale = top ? _seriesPale : _seriesGreen;
                _light = top ? _seriesLight : _seriesGreen;
                // The darks are lifted at I at the same hue and saturation: the face lighter and flatter.
                _rim = top ? Ink.Of(10, 22, 8) : Ink.Of(40, 73, 26);
                _groundTop = top ? Ink.Of(55, 103, 34) : Ink.Of(68, 125, 43);
                _groundBottom = top ? Ink.Of(27, 55, 14) : Ink.Of(44, 84, 26);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool IsTop => _level >= 2;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float LineWidth => Space.Compact ? 0.066f : 0.044f;

            /// <summary>How far the frame line runs in from the face's edge.</summary>
            private float LineInset => Space.Compact ? 0.034f : 0.024f;

            /// <summary>How far out II's outer turn runs from the face's edge.</summary>
            private float OuterGap => Space.Compact ? 0.085f : 0.064f;

            /// <summary>The middle of the round right end: on the grade's middle, so the ring goes round the grade.</summary>
            private float RingX
            {
                get
                {
                    float x = Space.HalfWidth - Space.HalfHeight;
                    if (!HasGrade) return x;
                    return Math.Max(x - 0.12f, Math.Min((Space.Grade + Space.HalfWidth) * 0.5f, x + 0.12f));
                }
            }

            /// <summary>The plate: round corners at the left end, a half circle round the ring at the right.</summary>
            protected override void Outline(Path path, float grow)
            {
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.005f, Math.Min(Space.Radius + grow, h));
                float left = -Space.HalfWidth - grow;
                path.Add(left, 0f);
                path.Arc(left + r, h - r, r, r, PI, PI * 0.5f, 5);
                path.Arc(RingX, 0f, h, h, PI * 0.5f, -PI * 0.5f, 24);
                path.Arc(left + r, -h + r, r, r, -PI * 0.5f, -PI, 5);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _green.With(0.3f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.018f, _pale.With(IsTop ? 0.7f : 0.5f), _deep.With(0.5f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float width = LineWidth;
                float x = RingX;
                float r = h - LineInset;
                float headLength = compact ? 0.17f : 0.12f;
                float headHalf = compact ? 0.1f : 0.07f;

                // The frame line along the top, round the right end and back along the bottom.
                Path frame = _frame;
                frame.Clear();
                Outline(frame, -LineInset);
                // The curl: from the bottom of the ring back up inside it to its head. Without a grade (the
                // reward thumbnail) the emblem sits in the middle and the ring is left open.
                bool curls = HasGrade;
                Path curl = _curl;
                curl.Clear();
                curl.Arc(x, 0f, r, r, -PI * 0.5f, CURL_END - 0.3f * headLength / r, 14);

                if (IsTop)
                {
                    float rim = compact ? 0.026f : 0.018f;
                    m.Stroke(frame, true, width + rim, _rim);
                    if (curls)
                    {
                        m.Stroke(curl, false, width + rim, _rim);
                        Head(m, x, r, CURL_END, headLength + rim, headHalf + rim * 0.8f, _rim);
                    }

                    var shade = new VectorMesh.Rise(_deep, _pale, -h, h);
                    m.Stroke(frame, true, width, shade);
                    if (curls)
                    {
                        m.Stroke(curl, false, width, shade);
                        Head(m, x, r, CURL_END, headLength, headHalf, _pale);
                        Head(m, x, r, CURL_END, headLength * 0.55f, headHalf * 0.4f, _light);
                    }

                    OuterTurn(m);
                    return;
                }

                m.Stroke(frame, true, width, _green);
                if (!curls) return;
                m.Stroke(curl, false, width, _green);
                Head(m, x, r, CURL_END, headLength, headHalf, _green);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a retry arrow, a ring curling round to its head; at II a second turn inside it.
                const float END = -PI * 1.25f;
                float r = 0.3f;
                Path ring = _curl;
                ring.Clear();
                ring.Arc(0f, 0f, r, r, PI * 0.3f, END - 0.06f / r, 20);
                if (IsTop) m.Stroke(ring, false, 0.08f, new VectorMesh.Ramp(_deep, _pale));
                else m.Stroke(ring, false, 0.08f, _green);
                Head(m, 0f, r, END, 0.2f, 0.13f, _pale);
                if (!IsTop) return;

                Head(m, 0f, r, END, 0.11f, 0.05f, _light);
                float inner = 0.13f;
                Path turn = _loop;
                turn.Clear();
                turn.Arc(0f, 0f, inner, inner, -PI * 0.7f, -PI * 1.95f - 0.04f / inner, 14);
                m.Stroke(turn, false, 0.06f, new VectorMesh.Ramp(_deep, _green));
                Head(m, 0f, inner, -PI * 1.95f, 0.12f, 0.08f, _green);
            }

            /// <summary>
            /// II's second turn: a fine line that starts under the ring, runs back along the bottom, round the left
            /// end and along the top, and comes round the ring once more to a head aimed at where it started;
            /// a stone where it rounds the left end and one where it starts.
            /// </summary>
            private void OuterTurn(VectorMesh m)
            {
                bool compact = Space.Compact;
                float gap = OuterGap;
                float h = Space.HalfHeight + gap;
                float r = Space.Radius + gap;
                float left = -Space.HalfWidth - gap;
                float x = RingX;
                float width = compact ? 0.036f : 0.018f;
                float headLength = compact ? 0.14f : 0.085f;
                float headHalf = compact ? 0.08f : 0.05f;
                Path loop = _loop;
                loop.Clear();
                float start = x - (compact ? 0.08f : 0.06f);
                loop.Add(start, -h);
                loop.Arc(left + r, -h + r, r, r, -PI * 0.5f, -PI, 5);
                loop.Arc(left + r, h - r, r, r, PI, PI * 0.5f, 5);
                loop.Arc(x, 0f, h, h, PI * 0.5f, LOOP_END - 0.3f * headLength / h, 16);
                m.Stroke(loop, false, width, new VectorMesh.Across(_deep, _green, left, x + h));
                Head(m, x, h, LOOP_END, headLength, headHalf, _green);

                // A stone where the loop rounds the left end, and one where it starts, which its head comes back to.
                float stone = compact ? 0.075f : 0.056f;
                m.Diamond(left, 0f, stone, _green, _light);
                m.Diamond(start, -h, stone * 0.8f, _pale, _light);
            }

            /// <summary>
            /// An arrow's head at <paramref name="angle"/> on a ring of radius <paramref name="r"/> round
            /// (<paramref name="x"/>, 0), pointing on clockwise; its back is notched like a dart's.
            /// </summary>
            private static void Head(VectorMesh m, float x, float r, float angle, float length, float half, Ink ink)
            {
                float c = (float)Math.Cos(angle);
                float s = (float)Math.Sin(angle);
                var foot = new Point(x + r * c, r * s);
                var tip = new Point(foot.X + s * length, foot.Y - c * length);
                var notch = new Point(foot.X + s * length * 0.25f, foot.Y - c * length * 0.25f);
                var outer = new Point(foot.X + c * half, foot.Y + s * half);
                var inner = new Point(foot.X - c * half, foot.Y - s * half);
                m.Triangle(tip, outer, notch, ink);
                m.Triangle(tip, notch, inner, ink);
            }
        }
    }
}
