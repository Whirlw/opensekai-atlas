using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sekai.Live
{
    /// <summary>Signed input offsets on a common scale, with recent hits above the rail and song totals below.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class AccuracyBarView : MaskableGraphic
    {
        private const float HALF_WIDTH = 180f;
        private const float HEIGHT = 64f;
        private const int HISTORY_SIZE = 24;
        private static readonly Color32[] _railColors =
        {
            new(101, 240, 119, 255), new(234, 248, 96, 255), new(255, 165, 92, 255),
            new(254, 91, 85, 255), new(211, 126, 243, 255)
        };

        private readonly float[] _history = new float[HISTORY_SIZE];
        // The grade each sample was given, which decides its colour and counter (R-B-g3).
        private readonly int[] _historyBands = new int[HISTORY_SIZE];
        private readonly int[] _counts = new int[9];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[9];
        private readonly float[] _edges = new float[5];
        private int _samples;
        private GameObject _canvasRoot;
        private RectTransform _countRoot;

        internal static AccuracyBarView Create(Transform parent)
        {
            var root = new GameObject("Accuracy HUD", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(parent, false);
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var go = new GameObject("Timing distribution", typeof(RectTransform), typeof(AccuracyBarView));
            go.transform.SetParent(root.transform, false);
            var bar = go.GetComponent<AccuracyBarView>();
            bar._canvasRoot = root;
            bar.raycastTarget = false;
            bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = Vector2.zero;
            bar.rectTransform.sizeDelta = new Vector2(2 * HALF_WIDTH + 44, HEIGHT);
            var window = LiveConfig.GetJudgeWindow(JudgeFrameType.Normal);
            bar._edges[0] = window.PerfectAfterJudgeTime * 1000f;
            bar._edges[1] = window.GreatAfterJudgeTime * 1000f;
            bar._edges[2] = window.GoodAfterJudgeTime * 1000f;
            bar._edges[3] = window.BadAfterJudgeTime * 1000f;
            bar._edges[4] = bar._edges[3] + 1000f / 60f;

            // The counters live on a canvas of their own: a count changing does not rebatch the rail,
            // and the rail's new samples do not rebatch the counters (X-B8).
            var counts = new GameObject("Counts", typeof(RectTransform), typeof(Canvas));
            counts.transform.SetParent(go.transform, false);
            bar._countRoot = (RectTransform)counts.transform;
            bar._countRoot.anchorMin = Vector2.zero;
            bar._countRoot.anchorMax = Vector2.one;
            bar._countRoot.sizeDelta = Vector2.zero;
            var font = ResourceCatalog.BoldBaseFont.Load();
            for (int i = 0; i < bar._labels.Length; i++)
                bar._labels[i] = bar.Counter(i, font);
            bar.ClearSamples();
            go.SetActive(false);
            return bar;
        }

        private TextMeshProUGUI Counter(int index, TMP_FontAsset font)
        {
            var go = new GameObject("Count " + index, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_countRoot, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.raycastTarget = false;
            text.alignment = TextAlignmentOptions.Center;
            text.color = _railColors[Math.Abs(index - 4)];
            // A fixed size: auto sizing lays the text out several times on every count (X-B8).
            text.enableAutoSizing = false;
            text.fontSize = 15f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.rectTransform.sizeDelta = new Vector2(44f, 24f);
            text.rectTransform.anchoredPosition = new Vector2((index - 4) * HALF_WIDTH / 4, -23f);
            // A dark outline keeps small counters legible over bright jackets and videos.
            var outline = go.AddComponent<Shadow>();
            outline.effectColor = new Color(0, 0, 0, 0.9f);
            outline.effectDistance = new Vector2(1, -1);
            return text;
        }

        internal void PlaceBelowLine(Vector2 screenLine, Rect safe, float height)
        {
            float top = Mathf.Min(screenLine.y, safe.yMax);
            float available = Mathf.Max(0f, top - safe.yMin);
            float scale = Mathf.Min(Screen.height / 900f, safe.width / (2f * HALF_WIDTH + 48f));
            scale = Mathf.Min(scale, available / (HEIGHT + 12f));
            float half = rectTransform.sizeDelta.x * scale * 0.5f;
            rectTransform.localScale = Vector3.one * scale;
            float inset = (HEIGHT / 2 + 6f) * scale;
            float centerY = Mathf.Lerp(safe.yMin + inset, top - inset, height);
            rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(screenLine.x, safe.xMin + half, safe.xMax - half), centerY);
        }

        internal void Remove() => Destroy(_canvasRoot);

        internal void ClearSamples()
        {
            _samples = 0;
            Array.Clear(_counts, 0, _counts.Length);
            foreach (var label in _labels) label.text = "0";
            SetVerticesDirty();
        }

        internal void Record(NoteBase note)
        {
            if (note?.TimingSample is not float sample || !note.HasJudgment || note.IsSkip
                || !RecordsInputTime(note.Category) || GradeBand(note.Result) is not int band) return;

            float ms = (sample - note.MusicScoreInfo.time) * 1000f;
            _history[_samples % HISTORY_SIZE] = ms;
            _historyBands[_samples % HISTORY_SIZE] = band;
            _samples++;
            // The note's own grade picks the counter. Its window depends on the note type and on the
            // practice rate, so the Normal rail cannot tell a Critical's late Perfect from a Great.
            int bin = 4 + Math.Sign(ms) * band;
            _labels[bin].SetText("{0}", ++_counts[bin]);
            SetVerticesDirty();
        }

        /// <summary>
        /// Only a press, a release or a flick is a moment the player chose. A connection or a trace is
        /// sampled where the finger already lay on the lane, which says nothing about timing (R-B-g3).
        /// </summary>
        internal static bool RecordsInputTime(NoteCategory category)
            => category is NoteCategory.Normal or NoteCategory.Long or NoteCategory.Flick;

        /// <summary>0 PERFECT to 3 BAD; nothing for a grade without an input time.</summary>
        internal static int? GradeBand(NoteResult result) => result switch
        {
            NoteResult.Perfect => 0,
            NoteResult.Great => 1,
            NoteResult.Good => 2,
            NoteResult.Bad => 3,
            _ => null,
        };

        private float X(float ms) => HALF_WIDTH * Mathf.Clamp(ms / _edges[4], -1f, 1f);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_edges[4] == 0f) return;
            Quad(mesh, -HALF_WIDTH - 2, 1, HALF_WIDTH + 2, 12, new Color32(17, 19, 27, 210));
            float previous = 0f;
            for (int i = 0; i < _edges.Length; i++)
            {
                float edge = X(_edges[i]);
                Quad(mesh, -edge, 3, -previous, 10, _railColors[i]);
                Quad(mesh, previous, 3, edge, 10, _railColors[i]);
                previous = edge;
            }
            Quad(mesh, -1.25f, -1, 1.25f, 14, Color.white);
            int count = Math.Min(_samples, HISTORY_SIZE);
            for (int age = count - 1; age >= 0; age--)
            {
                int slot = (_samples - 1 - age) % HISTORY_SIZE;
                float x = X(_history[slot]);
                Color color = _railColors[_historyBands[slot]];
                color.a = 1f - age * 0.8f / (HISTORY_SIZE - 1);
                Quad(mesh, x - 1.6f, 16, x + 1.6f, 26, color);
            }
            if (count == 0) return;
            float last = X(_history[(_samples - 1) % HISTORY_SIZE]);
            int v = mesh.currentVertCount;
            mesh.AddVert(new Vector3(last - 5, -10), Color.white, Vector2.zero);
            mesh.AddVert(new Vector3(last, -2), Color.white, Vector2.zero);
            mesh.AddVert(new Vector3(last + 5, -10), Color.white, Vector2.zero);
            mesh.AddTriangle(v, v + 1, v + 2);
        }

        private static void Quad(VertexHelper mesh, float left, float bottom, float right, float top, Color32 tint)
        {
            int v = mesh.currentVertCount;
            mesh.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, bottom), tint, Vector2.zero);
            mesh.AddTriangle(v, v + 1, v + 2);
            mesh.AddTriangle(v + 2, v + 3, v);
        }
    }
}
