using System;
using OpenSekai.App.Library;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    /// <summary>Where things are on a plate that a special medal is drawn on: its height is 1, the origin its center, y up.</summary>
    internal readonly struct PlateSpace
    {
        /// <param name="aspect">How many times as wide as high the plate is.</param>
        /// <param name="compact">A medal drawn small: its face fills the rectangle and has no band.</param>
        /// <param name="grade">The grade's divider, from the center; the right edge when there is no grade.</param>
        /// <param name="textEnd">Where the text ends.</param>
        internal PlateSpace(float aspect, bool compact, float band, float grade, float textEnd)
        {
            Compact = compact;
            float inset = compact ? 0f : MedalArt.INSET;
            HalfWidth = aspect * 0.5f - inset;
            HalfHeight = 0.5f - inset;
            Radius = compact ? MedalArt.COMPACT_RADIUS : MedalArt.RADIUS;
            Band = band;
            Grade = grade;
            TextEnd = textEnd;
        }

        internal readonly bool Compact;
        internal readonly float HalfWidth;
        internal readonly float HalfHeight;
        internal readonly float Radius;

        /// <summary>The band's right edge; the left edge of a compact plate.</summary>
        internal readonly float Band;

        internal readonly float Grade;
        internal readonly float TextEnd;
    }

    /// <summary>Which of its series' medals one is, and whether it is rare enough to move.</summary>
    internal readonly struct MedalStep
    {
        internal MedalStep(string series, int number, int level, int levels, bool rare)
        {
            Series = series;
            Number = number;
            Level = level;
            Levels = levels;
            Rare = rare;
        }

        internal readonly string Series;

        /// <summary>The number in the medal's id: 3 for EAR-03.</summary>
        internal readonly int Number;

        /// <summary>1 for the series' lowest medal; the levels without a medal are not counted.</summary>
        internal readonly int Level;

        /// <summary>How many medals the series gives.</summary>
        internal readonly int Levels;

        /// <summary>See <see cref="AchievementGoal.MedalRare"/>.</summary>
        internal readonly bool Rare;

        /// <summary>0 at the series' lowest medal, 1 at its highest.</summary>
        internal float Rise => Levels > 1 ? (Level - 1f) / (Levels - 1f) : 1f;

        internal bool IsTop => Level == Levels;

        /// <summary>The step of the medal <paramref name="faceId"/>; false for an id that gives no medal.</summary>
        internal static bool TryOf(string faceId, out MedalStep step)
        {
            AchievementGoal goal = AchievementGoals.Find(faceId);
            step = default;
            if (goal == null || goal.MedalName == null) return false;
            int level = 0;
            int levels = 0;
            foreach (AchievementGoal other in AchievementGoals.All)
            {
                if (other.Series != goal.Series || other.MedalName == null) continue;
                levels++;
                if (ReferenceEquals(other, goal)) level = levels;
            }

            MedalEmblemArt.SeriesOf(faceId, out int number);
            step = new MedalStep(goal.Series, number, level, levels, goal.MedalRare);
            return true;
        }
    }

    /// <summary>
    /// An achievement medal drawn its own way: a face, a frame and an emblem of its series instead of
    /// a tint and a tier's frame. One design per series, with a small step up at each level
    /// (<see cref="MedalStep"/>); a rare medal (<see cref="AchievementGoal.MedalRare"/>) moves, and so,
    /// more simply, do 皆传 and 真·皆传 VII and VIII.
    /// They keep the medals' language (a rectangular plate, flat strokes, diamonds) in their series'
    /// color, and are recognised by an outline or a thing of their own:
    /// <list type="bullet">
    /// <item>Practice: 万键之路 a road of keycaps, 再来一曲 repeat signs and first and second endings,
    /// 谱面地图 a folded map with pins, 练习日记 a ring-bound diary with a ribbon, 再试一次 a loop
    /// round the grade.</item>
    /// <item>Technique: 腱鞘炎 bandaged ends, 全连达人 a laurel wreath growing round the plate, 完美无缺
    /// a pair of wings in the pink-to-blue ALL PERFECT gradient, 校音师 a tuning fork's ends and a
    /// settling wave, 毫厘之间 cut before the grade into two pieces whose points stop a hair apart,
    /// 长途旅行 milestones and a road to the horizon, 耐力惊人 lanes of falling notes, 箭羽 an arrow's
    /// shaft and fletching, 牵丝 a jade scroll with a hold strung between two notes.</item>
    /// <item>皆传 and 真·皆传, in three sequences: I to VI string gold diamonds and violet crystal stones;
    /// VII to X are one golden line that rises into a peak per letter, and a plate cut like a crystal
    /// with a crystal per letter, their colors stepping from VIII on toward α's; α gathers X's row into
    /// one great summit and one great stone with a star on the tip, points leaving the plate's ends
    /// and hanging under it; ω is α in moving danger colors with a broken limiter ring; then a sun and
    /// the Milky Way that stand in for the grade; last, an easter egg more than a reward: no plate at
    /// all, only a tear in the screen where the medal would be, black inside for 皆传 and white light
    /// for 真·皆传, pulling debris in, its grade a garble that never settles.</item>
    /// <item>Consistency: 今日歌单 a checklist taped at its corners, 全连接力 interlocking links, 复习
    /// index tabs and a bookmark, 半音阶 a stepped top edge, 断点续接 a crack stitched shut, the
    /// Ranking Score medals a constellation in their tier's color.</item>
    /// <item>Course: 过段 stacked plates with cut corners, 后光 a halo with rays behind the emblem.</item>
    /// <item>特殊: 白昼折光 comes apart into five colors toward its right end, 不落幕的安可 is a ticket
    /// with running lights, 终乐章 keeps 虹阶's frame round a staff that runs into the final
    /// barline.</item>
    /// </list>
    /// A lower level is plainer: fewer things, flat strokes and a lighter, flatter face of the same hue,
    /// never darker or greyer. A medal without a drawing (the legacy ones) keeps the tint and the
    /// tier's frame.
    ///
    /// Four layers: the face and what moves on it lie under the text, the frame and what runs along it
    /// over it. The moving two are drawn again for each moment, and only for a medal whose art moves
    /// (<see cref="Animated"/>); nothing else changes. A plate, a chip and a thumbnail differ only in
    /// their <see cref="PlateSpace"/>; a rare medal may also draw the achievement list's disc
    /// (<see cref="HasDisc"/>).
    ///
    /// Pure math with no Unity types. Each series is a file of its own, SpecialPlateArt.(Series).cs.
    /// </summary>
    internal abstract partial class SpecialPlateArt
    {
        protected const float PI = (float)Math.PI;
        protected const float TAU = VectorMesh.TAU;

        /// <summary>How far past the plate's rectangle a drawing can reach, against its height.</summary>
        internal const float MARGIN = 0.38f;

        /// <summary>The series' emblem in the band, against <see cref="MedalPlate"/>'s larger square for drawn medals.</summary>
        private const float SERIES_EMBLEM = 0.92f;

        private readonly Path _outline = new Path();
        private PlateSpace _space;
        private MedalStep _step;
        private string _faceId;

        protected PlateSpace Space => _space;

        /// <summary>Which of its series' medals this is.</summary>
        protected MedalStep Step => _step;

        /// <summary>The medal's id, which <see cref="MedalEmblemArt"/> draws the series' emblem for.</summary>
        protected string FaceId => _faceId;

        /// <summary>The plate's outline, points close enough for a light to run along it.</summary>
        protected Path OutlinePath => _outline;

        // ---------------------------------------------------------------- what the plates need to know

        internal static bool Has(string faceId) => Create(faceId) != null;

        /// <summary>The series of every special 段位 plate (<see cref="DanSpecialPlates"/>).</summary>
        internal const string DAN_SERIES = "DANPLATE";

        /// <summary>The art of <paramref name="faceId"/>; null for an id that is no medal or whose series has no drawing yet.</summary>
        internal static SpecialPlateArt Create(string faceId)
        {
            SpecialPlateArt dan = DanSpecialPlates.Create(faceId);
            if (dan != null)
            {
                // A 段位's plate is a series of one, and moves if its drawing has motions.
                dan._step = new MedalStep(DAN_SERIES, 1, 1, 1, true);
                dan._faceId = faceId;
                return dan;
            }

            if (!MedalStep.TryOf(faceId, out MedalStep step)) return null;
            SpecialPlateArt art = Of(step);
            if (art == null) return null;
            art._step = step;
            art._faceId = faceId;
            return art;
        }

        /// <summary>
        /// The drawing of each series; a series' own file makes it. <see cref="Step"/> and
        /// <see cref="FaceId"/> are set once the drawing is made, so a constructor that needs the step
        /// takes it from the factory. 皆传 and 真·皆传 are three sequences
        /// each, by how hard they are: levels 1 to 6 (Lv.26 to 31, not hard, drawn as an ordinary
        /// series), 7 to 10 (from Lv.32 the difficulty shows: the golden line and the crystal, one peak
        /// or crystal per level) and 11 to 14 (from Lv.36, the human limit, the grandest of the three),
        /// each drawn in a file of its own (MasteryEarly, Mastery, MasteryLimit).
        /// </summary>
        private static SpecialPlateArt Of(in MedalStep step)
        {
            switch (step.Series)
            {
                case "HIT": return Keystrokes(step);
                case "SET": return AnotherSong(step);
                case "MAP": return ChartMap(step);
                case "DAY": return PracticeDiary(step);
                case "RETRY": return OneMoreTry(step);
                case "COMBO": return Tendon(step);
                case "FC": return FullComboCount(step);
                case "AP": return Flawless(step);
                case "EAR": return Tuner(step);
                case "GREAT": return NearMiss(step);
                case "LONG": return LongJourney(step);
                case "DENSE": return Stamina(step);
                case "FLICK": return Fletching(step);
                case "HOLD": return Silk(step);
                case "FCLVL":
                    return step.Number <= 6 ? EarlyFullCombo(step) : step.Number <= 10 ? new FullComboArt(Rank(step.Number)) : LimitFullCombo(step);
                case "APLVL":
                    return step.Number <= 6 ? EarlyAllPerfect(step) : step.Number <= 10 ? new AllPerfectArt(Rank(step.Number)) : LimitAllPerfect(step);
                case "SETLIST": return Setlist(step);
                case "CHAIN": return ComboRelay(step);
                case "REVIEW": return Review(step);
                case "STAIR": return Chromatic(step);
                case "FIX": return Mended(step);
                case "B30": return RankingStars(step);
                case "DANPASS": return DanClears(step);
                case "GOLRIOLE": return Halo(step);
                case "PRISM": return new DaylightArt();
                case "ENCORE": return new EncoreArt();
                case "CODA": return new CodaArt();
                default: return null;
            }
        }

        /// <summary>1 to 4 within 皆传's and 真·皆传's sequence of 7 to 10, and of 11 to 14.</summary>
        private static int Rank(int number) => (number - 7) % 4 + 1;

        /// <summary>
        /// True when the motions are drawn: for a rare medal, and for a series that gives the levels
        /// just below a little motion of its own (皆传 and 真·皆传 VII and VIII). The others stand still.
        /// </summary>
        internal virtual bool Animated => _step.Rare;

        /// <summary>Runs through the text and the grade, from top to bottom.</summary>
        internal abstract Ink TextTop { get; }

        internal abstract Ink TextBottom { get; }

        /// <summary>True when the frame is one of <see cref="MedalArt"/>'s, under what this draws.</summary>
        internal virtual bool KeepsTierFrame => false;

        /// <summary>
        /// True when the face has a divider of its own before the grade. The plates read it before
        /// <see cref="SetSpace"/>, so it must not depend on the space.
        /// </summary>
        internal virtual bool DividesGrade => false;

        /// <summary>
        /// True when the art draws the grade itself, between <see cref="PlateSpace.Grade"/> and the right
        /// end (皆传 γ's star): the plates leave its letters out but keep its room. Read before
        /// <see cref="SetSpace"/>, so it must not depend on the space.
        /// </summary>
        internal virtual bool DrawsGrade => false;

        /// <summary>
        /// For a grade whose letters keep changing (ω's letter on its heartbeat, the last level's garble): the letters at <paramref name="time"/>,
        /// in seconds; null keeps the medal's own grade. A plate asks every frame while the medal moves and
        /// shows the letters at 0 while it stands still, so keep it cheap and give back the same string
        /// while it does not change. Must not depend on the space.
        /// </summary>
        internal virtual string GradeAt(float time) => null;

        /// <summary>True when it draws the achievement list's disc (<see cref="Disc"/>); the others keep the plain one.</summary>
        internal virtual bool HasDisc => false;

        /// <summary>The series' emblem in its own colour; a series may draw one of its own instead.</summary>
        protected virtual Ink EmblemInk => TextTop;

        internal void SetSpace(in PlateSpace space)
        {
            _space = space;
            _outline.Clear();
            Outline(_outline, 0f);
            _outline.Subdivide(space.Compact ? 0.16f : 0.12f, true);
            Arrange();
        }

        /// <summary>The face, its band and what stands still on it.</summary>
        internal abstract void Ground(VectorMesh m);

        /// <summary>What moves on the face, under the text; drawn only when <see cref="Animated"/>.</summary>
        internal virtual void GroundMotion(VectorMesh m, float time)
        {
        }

        internal abstract void Frame(VectorMesh m);

        /// <summary>What runs along the frame, over the text; drawn only when <see cref="Animated"/>.</summary>
        internal virtual void FrameMotion(VectorMesh m, float time)
        {
        }

        /// <summary>The emblem in the band, in a square of -0.5..0.5: the series' own, unless a series draws one.</summary>
        internal virtual void Emblem(VectorMesh m)
        {
            m.Place(0f, 0f, 0f, SERIES_EMBLEM);
            MedalEmblemArt.Draw(m, _faceId, EmblemInk);
            m.Place(0f, 0f);
        }

        /// <summary>A disc's face and rim; the disc is 1 across. Only with <see cref="HasDisc"/>.</summary>
        internal virtual void Disc(VectorMesh m)
        {
        }

        /// <summary>What moves round a disc.</summary>
        internal virtual void DiscMotion(VectorMesh m, float time)
        {
        }

        /// <summary>The closed outline grown by <paramref name="grow"/>, from the middle of the left end, over the top.</summary>
        protected abstract void Outline(Path path, float grow);

        /// <summary>Works out what depends on the plate's size.</summary>
        protected virtual void Arrange()
        {
        }

        // ---------------------------------------------------------------- parts they share

        protected enum Corner { Round, Cut }

        /// <summary>The plate's outline with peaks along the top and the bottom; none for a plain one.</summary>
        protected void PlateOutline(Path path, float grow, Corner corner, float cut, Peak[] top = null, Peak[] bottom = null, float notch = 0f)
        {
            float w = _space.HalfWidth + grow;
            float h = _space.HalfHeight + grow;
            float r = corner == Corner.Round ? _space.Radius + grow : cut + grow * 0.42f;
            if (notch > 0f)
            {
                // A bite out of the end, shallower for the lines outside it.
                float bite = Math.Max(0.02f, notch - grow * 0.6f);
                path.Arc(-w, 0f, bite, bite, -PI * 0.5f, PI * 0.5f, 8);
            }
            else
            {
                path.Add(-w, 0f);
            }

            AddCorner(path, -w, h, r, corner, 0);
            AddPeaks(path, top, h, grow, 1f);
            AddCorner(path, w, h, r, corner, 1);
            if (notch > 0f)
            {
                float bite = Math.Max(0.02f, notch - grow * 0.6f);
                path.Arc(w, 0f, bite, bite, PI * 0.5f, PI * 1.5f, 8);
            }
            else
            {
                path.Add(w, 0f);
            }

            AddCorner(path, w, -h, r, corner, 2);
            AddPeaks(path, bottom, -h, grow, -1f);
            AddCorner(path, -w, -h, r, corner, 3);
        }

        private static void AddCorner(Path path, float x, float y, float r, Corner corner, int index)
        {
            float cx = x > 0f ? x - r : x + r;
            float cy = y > 0f ? y - r : y + r;
            float from = PI - index * PI * 0.5f;
            if (corner == Corner.Round)
            {
                path.Arc(cx, cy, r, r, from, from - PI * 0.5f, 7);
                return;
            }

            Point a = Point.Polar(from, r);
            Point b = Point.Polar(from - PI * 0.5f, r);
            path.Add(cx + a.X, cy + a.Y);
            path.Add(cx + b.X, cy + b.Y);
        }

        private static void AddPeaks(Path path, Peak[] peaks, float edge, float grow, float up)
        {
            if (peaks == null || peaks.Length == 0) return;
            const int STEPS = 9;
            // Over the top from left to right; under the bottom from right to left.
            float first = peaks[0].X - peaks[0].Half - grow;
            float last = peaks[peaks.Length - 1].X + peaks[peaks.Length - 1].Half + grow;
            float from = up > 0f ? first : last;
            for (int i = 0; i <= peaks.Length * 2; i++)
            {
                // Knots: an end, then each tip and the valley after it.
                int at = up > 0f ? i : peaks.Length * 2 - i;
                float knot = at == 0 ? first : at == peaks.Length * 2 ? last
                    : at % 2 == 1 ? peaks[at / 2].X : (peaks[at / 2 - 1].X + peaks[at / 2].X) * 0.5f;
                for (int step = i == 0 ? STEPS : 1; step <= STEPS; step++)
                {
                    float x = VectorMesh.Mix(from, knot, (float)step / STEPS);
                    path.Add(x, edge + up * Rise(peaks, x, grow));
                }

                from = knot;
            }
        }

        /// <summary>How high the peaks stand over their edge at <paramref name="x"/>.</summary>
        private static float Rise(Peak[] peaks, float x, float grow)
        {
            float rise = 0f;
            foreach (Peak peak in peaks)
            {
                float near = 1f - Math.Abs(x - peak.X) / (peak.Half + grow);
                if (near > 0f) rise = Math.Max(rise, (peak.Height + grow * 0.5f) * (float)Math.Pow(near, 2.4d));
            }

            return rise;
        }

        /// <summary>The part of the face left of <paramref name="right"/>, corners and all.</summary>
        protected void LeftPart(Path path, float right, Corner corner, float cut)
        {
            float w = _space.HalfWidth;
            float h = _space.HalfHeight;
            float r = corner == Corner.Round ? _space.Radius : cut;
            AddCorner(path, -w, h, r, corner, 0);
            path.Add(right, h);
            path.Add(right, -h);
            AddCorner(path, -w, -h, r, corner, 3);
        }

        /// <summary>A row of diamonds along the long sides, out from <paramref name="start"/> on both sides of the middle.</summary>
        protected static void SideDiamonds(VectorMesh m, float start, float y, Ink ink, Ink heart)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                m.Diamond(side * start, y, 0.052f, ink, heart);
                m.Diamond(side * (start + 0.11f), y, 0.032f, ink, default);
            }
        }

        /// <summary>The diamonds out of an end, the nearest largest.</summary>
        protected static void EndDiamonds(VectorMesh m, float x, float side, Ink ink, Ink heart, int count)
        {
            m.Diamond(x, 0f, 0.115f, ink, heart);
            if (count > 1) m.Diamond(x + side * 0.16f, 0f, 0.052f, ink, heart);
            if (count > 2) m.Diamond(x + side * 0.235f, 0f, 0.03f, ink, default);
        }

        /// <summary>The four corners of a frame line grown by <paramref name="grow"/>.</summary>
        protected void CornerDiamonds(VectorMesh m, float grow, float round, float size, Ink ink, Ink heart)
        {
            float turn = (round + grow) * (1f - 0.7071f);
            float x = _space.HalfWidth + grow - turn;
            float y = _space.HalfHeight + grow - turn;
            for (int i = 0; i < 4; i++) m.Diamond(i % 2 == 0 ? x : -x, i < 2 ? y : -y, size, ink, heart);
        }

        /// <summary>A light that runs round the outline.</summary>
        protected void RunAround(VectorMesh m, Ink head, Ink tail, float width, float at, float length) =>
            m.Stroke(_outline, true, width, new VectorMesh.Comet(head, tail, at, length, true));

        /// <summary>1 as <paramref name="at"/> passes <paramref name="point"/>, fading after; both 0 to 1 on a loop.</summary>
        protected static float Passed(float at, float point, float fade)
        {
            float since = at - point;
            since -= (float)Math.Floor(since);
            return since < fade ? (1f - since / fade) * (1f - since / fade) : 0f;
        }

        /// <summary>A sharp rise out of the plate's edge.</summary>
        protected readonly struct Peak
        {
            internal readonly float X;
            internal readonly float Half;
            internal readonly float Height;

            internal Peak(float x, float half, float height)
            {
                X = x;
                Half = half;
                Height = height;
            }
        }
    }
}
