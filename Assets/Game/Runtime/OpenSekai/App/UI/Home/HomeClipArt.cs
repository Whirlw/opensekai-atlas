using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// 剪辑: a stretch of a song's waveform with trim brackets round the part that is kept. A
    /// playhead loops through it under a practice template, once at each of three speeds in turn
    /// (the speed playing is lit in the row above) with a short rest after each play; the bars it
    /// has played light up and the bars under it jump. A tap snaps the brackets out and back.
    /// </summary>
    internal sealed class HomeClipArt : IHomeCardArt
    {
        private const int BARS = 24;
        private const float PITCH = 10f;
        private const float BAR_WIDTH = 5.5f;
        private const float PANEL_WIDTH = 272f;
        private const float PANEL_HEIGHT = 132f;
        private const float PANEL_Y = -10f;

        /// <summary>The first and last bars the clip keeps.</summary>
        private const int FIRST = 5;
        private const int LAST = 15;
        private const float CLIP_IN = (FIRST - (BARS - 1) * 0.5f) * PITCH - PITCH * 0.5f;
        private const float CLIP_OUT = (LAST - (BARS - 1) * 0.5f) * PITCH + PITCH * 0.5f;

        /// <summary>How far the brackets snap out on a tap.</summary>
        private const float SNAP = 12f;

        /// <summary>One play of the clip at 1x.</summary>
        private const float PLAY_SECONDS = 0.9f;
        private const float REST_SECONDS = 0.45f;
        private const float WOBBLE_SECONDS = 1.2f;
        private const float FLOAT = 3f;
        private const float FLOAT_SECONDS = 4.8f;
        private const float PILL_WIDTH = 64f;
        private const float PILL_HEIGHT = 30f;
        private const float PILL_GAP = 76f;

        private static readonly float[] _speeds = { 0.5f, 0.7f, 1f };
        private static readonly string[] _speedLabels = { "0.5x", "0.7x", "1x" };

        /// <summary>The loud part is the part kept.</summary>
        private static readonly float[] _heights =
        {
            18f, 30f, 42f, 34f, 52f, 66f, 50f, 86f, 68f, 98f, 76f, 108f,
            92f, 72f, 102f, 64f, 46f, 58f, 38f, 48f, 30f, 36f, 24f, 16f
        };

        private static readonly float _cycle = Cycle();

        private readonly RectTransform _body;
        private readonly Image[] _bars = new Image[BARS];
        private readonly Image _kept;
        private readonly RectTransform _in;
        private readonly RectTransform _out;
        private readonly RectTransform _playhead;
        private readonly CanvasGroup _playheadGroup;
        private readonly Image[] _pills = new Image[3];
        private readonly TextMeshProUGUI[] _pillLabels = new TextMeshProUGUI[3];
        private float _poke;
        private MotionHandle _pokeMotion;

        internal HomeClipArt(RectTransform root)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            Color32 tint = HomeTheme.Colors.Violet;
            Color bracket = Color.Lerp(tint, Color.white, 0.45f);

            _body = LibraryUi.CreateRect("Body", root);
            LibraryUi.Stretch(_body);

            Image glow = LibraryUi.CreateImage("Glow", _body, HomeTheme.Colors.WithAlpha(tint, 50));
            glow.sprite = LibraryShapes.Glow();
            glow.raycastTarget = false;
            LibraryWidgets.Place(glow.rectTransform, center, center, new Vector2(0f, PANEL_Y), new Vector2(340f, 300f));

            // The template: three speeds, one after another.
            float pillY = PANEL_Y + PANEL_HEIGHT * 0.5f + 34f;
            for (int i = 0; i < _pills.Length; i++)
            {
                if (i > 0)
                {
                    Image link = LibraryWidgets.Panel("Link" + i, _body, 1f, HomeTheme.Colors.WithAlpha(tint, 110));
                    LibraryWidgets.Place(link.rectTransform, center, center, new Vector2((i - 1.5f) * PILL_GAP, pillY), new Vector2(8f, 2f));
                }

                Image pill = LibraryWidgets.Panel("Speed" + i, _body, PILL_HEIGHT * 0.5f, Color.white);
                LibraryWidgets.Place(pill.rectTransform, center, center, new Vector2((i - 1) * PILL_GAP, pillY), new Vector2(PILL_WIDTH, PILL_HEIGHT));
                TextMeshProUGUI label = LibraryWidgets.Label("Label", pill.transform, _speedLabels[i], 20f,
                    LibraryTheme.Colors.TextPrimary, FontStyles.Normal, TextAlignmentOptions.Center);
                LibraryUi.UseCondensedFont(label);
                label.overflowMode = TextOverflowModes.Overflow;
                LibraryUi.Stretch(label.rectTransform);
                _pills[i] = pill;
                _pillLabels[i] = label;
            }

            // The waveform on its panel; the part kept is shaded.
            RectTransform panel = LibraryUi.CreateRect("Panel", _body);
            LibraryWidgets.Place(panel, center, center, new Vector2(0f, PANEL_Y), new Vector2(PANEL_WIDTH, PANEL_HEIGHT));
            LibraryWidgets.Shadow(panel, 18f, 26f, 10f, 120);
            Image face = LibraryWidgets.Panel("Face", panel, 18f, Color.Lerp(HomeTheme.Colors.Card, tint, 0.14f));
            LibraryUi.Stretch(face.rectTransform);
            face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _kept = LibraryWidgets.Panel("Kept", face.transform, 6f, HomeTheme.Colors.WithAlpha(tint, 40));
            LibraryWidgets.Place(_kept.rectTransform, center, center, Vector2.zero, new Vector2(CLIP_OUT - CLIP_IN, PANEL_HEIGHT - 16f));
            Image midline = LibraryUi.CreateImage("Midline", face.transform, HomeTheme.Colors.WithAlpha(Color.white, 22));
            midline.raycastTarget = false;
            LibraryWidgets.Place(midline.rectTransform, center, center, Vector2.zero, new Vector2(PANEL_WIDTH - 24f, 1.5f));
            for (int i = 0; i < BARS; i++)
            {
                Image bar = LibraryWidgets.Panel("Bar" + i, face.transform, BAR_WIDTH * 0.5f, Color.white);
                LibraryWidgets.Place(bar.rectTransform, center, center, new Vector2(BarX(i), 0f), new Vector2(BAR_WIDTH, _heights[i]));
                _bars[i] = bar;
            }

            Image rim = LibraryWidgets.Shape("Rim", panel, LibraryShapes.Ring(18f, 1.5f), HomeTheme.Colors.WithAlpha(tint, 120));
            LibraryUi.Stretch(rim.rectTransform);

            _in = Bracket("In", 1f, bracket);
            _out = Bracket("Out", -1f, bracket);

            // The playhead: a line with a knob on top and a glow, over everything on the panel.
            _playhead = LibraryUi.CreateRect("Playhead", _body);
            LibraryWidgets.Place(_playhead, center, center, new Vector2(CLIP_IN, PANEL_Y), new Vector2(14f, PANEL_HEIGHT + 20f));
            _playheadGroup = _playhead.gameObject.AddComponent<CanvasGroup>();
            Image headGlow = LibraryUi.CreateImage("Glow", _playhead, HomeTheme.Colors.WithAlpha(tint, 120));
            headGlow.sprite = LibraryShapes.Glow();
            headGlow.raycastTarget = false;
            LibraryWidgets.Place(headGlow.rectTransform, center, center, Vector2.zero, new Vector2(46f, PANEL_HEIGHT + 60f));
            Image line = LibraryWidgets.Panel("Line", _playhead, 1.5f, Color.white);
            LibraryWidgets.Place(line.rectTransform, center, center, Vector2.zero, new Vector2(3f, PANEL_HEIGHT + 20f));
            Image knob = LibraryWidgets.Panel("Knob", _playhead, 6f, Color.white);
            LibraryWidgets.Place(knob.rectTransform, center, center, new Vector2(0f, PANEL_HEIGHT * 0.5f + 10f), new Vector2(12f, 12f));

            // Where the clip starts and ends in the song.
            float stampY = PANEL_Y - PANEL_HEIGHT * 0.5f - 24f;
            Stamp("InTime", "1:02.4", CLIP_IN, stampY);
            Stamp("OutTime", "1:15.8", CLIP_OUT, stampY);

            Tick(0d);
        }

        public void Tick(double time)
        {
            float bob = Mathf.Sin((float)(time % FLOAT_SECONDS / FLOAT_SECONDS) * Mathf.PI * 2f);
            _body.anchoredPosition = new Vector2(0f, FLOAT * bob);

            Locate((float)(time % _cycle), out int step, out float play, out float rest, out float sinceStep);

            float clipIn = CLIP_IN - _poke * SNAP;
            float clipOut = CLIP_OUT + _poke * SNAP;
            _in.anchoredPosition = new Vector2(clipIn, PANEL_Y);
            _out.anchoredPosition = new Vector2(clipOut, PANEL_Y);
            _kept.rectTransform.anchoredPosition = new Vector2((clipIn + clipOut) * 0.5f, 0f);
            _kept.rectTransform.sizeDelta = new Vector2(clipOut - clipIn, PANEL_HEIGHT - 16f);
            // A flash when a play ends, and when the brackets snap.
            float flash = Mathf.Max(rest >= 0f ? (1f - rest) * (1f - rest) : 0f, _poke);
            _kept.color = HomeTheme.Colors.WithAlpha(HomeTheme.Colors.Violet, (byte)Mathf.RoundToInt(40f + 60f * flash));

            float head = Mathf.Lerp(clipIn, clipOut, play);
            _playhead.anchoredPosition = new Vector2(head, PANEL_Y);
            _playheadGroup.alpha = rest >= 0f ? 1f - rest : Mathf.Clamp01(play * 12f);

            Color played = Color.Lerp(HomeTheme.Colors.Violet, Color.white, 0.45f);
            Color waiting = HomeTheme.Colors.WithAlpha(HomeTheme.Colors.Violet, 190);
            Color outside = HomeTheme.Colors.WithAlpha(Color.white, 48);
            float wobblePhase = (float)(time % WOBBLE_SECONDS / WOBBLE_SECONDS) * Mathf.PI * 2f;
            for (int i = 0; i < BARS; i++)
            {
                float x = BarX(i);
                bool kept = x >= clipIn && x <= clipOut;
                _bars[i].color = !kept ? outside : x <= head ? played : waiting;
                float height = _heights[i] * (0.9f + 0.1f * Mathf.Sin(wobblePhase + i * 0.8f));
                if (rest < 0f)
                {
                    float near = 1f - Mathf.Clamp01(Mathf.Abs(x - head) / (PITCH * 1.6f));
                    height *= 1f + 0.22f * near * near;
                }

                _bars[i].rectTransform.sizeDelta = new Vector2(BAR_WIDTH, Mathf.Min(height, PANEL_HEIGHT - 10f));
            }

            Color32 tint = HomeTheme.Colors.Violet;
            for (int i = 0; i < _pills.Length; i++)
            {
                bool now = i == step;
                Color32 fill = now ? tint : i < step ? HomeTheme.Colors.WithAlpha(tint, 60) : LibraryTheme.Colors.Control;
                _pills[i].color = fill;
                _pillLabels[i].color = now ? LibraryTheme.Colors.TextOnAccent : i < step ? LibraryTheme.Colors.TextSecondary : LibraryTheme.Colors.TextMuted;
                float pop = now ? 1f + 0.12f * Mathf.Clamp01(sinceStep / 0.05f) * Mathf.Exp(-sinceStep * 7f) : 1f;
                _pills[i].rectTransform.localScale = new Vector3(pop, pop, 1f);
            }
        }

        public void Poke()
        {
            _pokeMotion.TryCancel();
            _pokeMotion = LSequence.Create()
                .Append(LMotion.Create(_poke, 1f, 0.14f).WithEase(Ease.OutCubic).WithScheduler(HomeMotion.Scheduler).Bind(v => _poke = v))
                .Append(LMotion.Create(1f, 0f, 0.6f).WithEase(Ease.OutBack).WithScheduler(HomeMotion.Scheduler).Bind(v => _poke = v))
                .Run();
        }

        public void Dispose() => _pokeMotion.TryCancel();

        private static float BarX(int index) => (index - (BARS - 1) * 0.5f) * PITCH;

        private static float Cycle()
        {
            float cycle = 0f;
            foreach (float speed in _speeds) cycle += PLAY_SECONDS / speed + REST_SECONDS;
            return cycle;
        }

        /// <summary>
        /// Where the template is <paramref name="time"/> seconds into a cycle: which speed, how far
        /// through the clip the playhead is, and how far through the rest after it (-1 while playing).
        /// </summary>
        private static void Locate(float time, out int step, out float play, out float rest, out float sinceStep)
        {
            for (step = 0; step < _speeds.Length; step++)
            {
                sinceStep = time;
                float playing = PLAY_SECONDS / _speeds[step];
                if (time < playing)
                {
                    play = time / playing;
                    rest = -1f;
                    return;
                }

                time -= playing;
                if (time < REST_SECONDS)
                {
                    play = 1f;
                    rest = time / REST_SECONDS;
                    return;
                }

                time -= REST_SECONDS;
            }

            step = _speeds.Length - 1;
            sinceStep = PLAY_SECONDS / _speeds[step] + REST_SECONDS;
            play = 1f;
            rest = 1f;
        }

        /// <summary>A trim bracket: a bar standing on the clip's edge, with its feet and grip pointing inward.</summary>
        /// <param name="inward">1 when the clip lies to the right of it, -1 to the left.</param>
        private RectTransform Bracket(string name, float inward, Color color)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            float height = PANEL_HEIGHT + 14f;
            RectTransform bracket = LibraryUi.CreateRect(name, _body);
            LibraryWidgets.Place(bracket, center, center, new Vector2(0f, PANEL_Y), new Vector2(24f, height));
            Image stem = LibraryWidgets.Panel("Stem", bracket, 2.5f, color);
            LibraryWidgets.Place(stem.rectTransform, center, center, Vector2.zero, new Vector2(5f, height));
            for (int i = 0; i < 2; i++)
            {
                Image foot = LibraryWidgets.Panel(i == 0 ? "Top" : "Bottom", bracket, 2.5f, color);
                LibraryWidgets.Place(foot.rectTransform, center, center,
                    new Vector2(inward * 6f, (i == 0 ? 1f : -1f) * (height * 0.5f - 2.5f)), new Vector2(17f, 5f));
            }

            Image grip = LibraryWidgets.Panel("Grip", bracket, 5f, color);
            LibraryWidgets.Place(grip.rectTransform, center, center, new Vector2(-inward * 3f, 0f), new Vector2(11f, 30f));
            for (int i = 0; i < 2; i++)
            {
                Image groove = LibraryWidgets.Panel("Groove" + i, grip.transform, 0.75f, HomeTheme.Colors.WithAlpha(HomeTheme.Colors.Card, 170));
                LibraryWidgets.Place(groove.rectTransform, center, center, new Vector2(i == 0 ? -2f : 2f, 0f), new Vector2(1.5f, 14f));
            }

            return bracket;
        }

        private void Stamp(string name, string text, float x, float y)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            TextMeshProUGUI label = LibraryWidgets.Label(name, _body, text, 18f, LibraryTheme.Colors.TextMuted,
                FontStyles.Normal, TextAlignmentOptions.Center);
            LibraryUi.UseCondensedFont(label);
            label.overflowMode = TextOverflowModes.Overflow;
            LibraryWidgets.Place(label.rectTransform, center, center, new Vector2(x, y), new Vector2(90f, 24f));
        }
    }
}
