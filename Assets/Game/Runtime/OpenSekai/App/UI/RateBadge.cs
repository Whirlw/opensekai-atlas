using System;
using System.Globalization;
using OpenSekai.Shared.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// How a playback rate is written and colored wherever it is marked: the live's corner, the result page
    /// and the 段位 result rows. The color tells only whether the judgement windows follow the rate; whether
    /// the scroll does is not shown.
    /// </summary>
    internal static class RateCopy
    {
        /// <summary>The judgement windows scale with the rate: at 2x each window lasts half as long.</summary>
        internal static readonly Color32 WindowsFollow = new Color32(255, 186, 92, 255);

        /// <summary>The judgement windows last as long as at 1x.</summary>
        internal static readonly Color32 WindowsKept = new Color32(112, 196, 255, 255);

        internal static Color32 Color(bool judgmentFollows) => judgmentFollows ? WindowsFollow : WindowsKept;

        internal static bool IsPlain(double rate) => Math.Abs(rate - 1d) < 0.0005d;

        /// <summary>「2x」, 「0.75x」.</summary>
        internal static string Format(double rate) =>
            ((float)rate).ToString("0.##", CultureInfo.InvariantCulture) + "x";

        /// <summary>One rate, or the lowest and highest a run went through: 「0.7x–1x」.</summary>
        internal static string Format(double low, double high) =>
            IsPlain(high - low + 1d) ? Format(high) : Format(low) + "–" + Format(high);
    }

    /// <summary>The live's playback-rate mark, in the lower right corner; it hides itself at 1x.</summary>
    internal sealed class LiveRateBadge : MonoBehaviour
    {
        private const float HEIGHT = 44f;
        private const float EDGE = 28f;
        private const float PADDING_X = 16f;

        private Func<double> _rate;
        private RectTransform _safe;
        private Image _back;
        private TextMeshProUGUI _label;
        private double _shown = double.NaN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => LiveRateBadges.Factory = (parent, rate, follows) => Create(parent, rate, follows);

        internal static LiveRateBadge Create(Transform parent, Func<double> rate, bool judgmentFollows)
        {
            var root = new GameObject("LiveRateBadge", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var badge = root.AddComponent<LiveRateBadge>();
            badge.Build(rate, judgmentFollows);
            return badge;
        }

        internal string Text => _back.gameObject.activeSelf ? _label.text : null;
        internal Color32 Color => _label.color;

        private void Build(Func<double> rate, bool judgmentFollows)
        {
            _rate = rate;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Under the clip cover (180) and the practice menu (190).
            canvas.sortingOrder = 170;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>();
            _safe.SetParent(transform, false);
            LibraryUi.Stretch(_safe);
            RectTransform safe = _safe;

            Color32 color = RateCopy.Color(judgmentFollows);
            _back = LibraryWidgets.Panel("Back", safe, HEIGHT * 0.5f, LibraryTheme.Colors.Shade(150));
            _back.raycastTarget = false;
            Image ring = LibraryWidgets.Panel("Ring", _back.transform, HEIGHT * 0.5f, new Color32(color.r, color.g, color.b, 40));
            ring.raycastTarget = false;
            LibraryUi.Stretch(ring.rectTransform);
            _label = LibraryWidgets.Label("Rate", _back.transform, string.Empty, 28f, color, FontStyles.Bold, TextAlignmentOptions.Center);
            _label.raycastTarget = false;
            LibraryUi.UseCondensedFont(_label);
            LibraryWidgets.Inset(_label.rectTransform, PADDING_X, 0f, PADDING_X, 0f);
            Refresh();
        }

        private void LateUpdate() => Refresh();

        internal void Refresh()
        {
            double rate = _rate?.Invoke() ?? 1d;
            if (rate == _shown) return;
            _shown = rate;
            bool shown = !RateCopy.IsPlain(rate);
            _back.gameObject.SetActive(shown);
            if (!shown) return;
            // Clear of notches and rounded corners, as the practice controls are.
            if (Screen.width > 0 && Screen.height > 0)
            {
                Rect area = Screen.safeArea;
                _safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
                _safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            }
            _label.text = RateCopy.Format(rate);
            float width = Mathf.Max(HEIGHT * 1.5f, Mathf.Ceil(_label.GetPreferredValues(_label.text).x) + PADDING_X * 2f);
            LibraryWidgets.Place(_back.rectTransform, Vector2.right, Vector2.right, new Vector2(-EDGE, EDGE), new Vector2(width, HEIGHT));
        }
    }
}
