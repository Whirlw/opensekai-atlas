using System.Globalization;
using OpenSekai.Shared.Playback;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// What a clip shows between two passes: the picture dims while the old pass is held, the
    /// next pass's rate stands in the middle, and both clear as the count-in begins on the new
    /// start. Nothing else is on screen while a clip plays; it pauses with the ordinary menu.
    /// </summary>
    internal sealed class ClipPassOverlay : MonoBehaviour
    {
        private const float DIM = 0.82f;
        // The pass is held for PracticePlayback.SWITCH_SECONDS; the dim has to be down by then.
        private const float FADE_SECONDS = 0.28f;

        private IPracticeControls _controls;
        private CanvasGroup _group;
        private TextMeshProUGUI _rate;
        private double _shownRate = double.NaN;

        internal static void Create(Transform parent, IPracticeControls controls)
        {
            var root = new GameObject("ClipPassOverlay", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            root.AddComponent<ClipPassOverlay>().Build(controls);
        }

        private void Build(IPracticeControls controls)
        {
            _controls = controls;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 180;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            Color32 ground = LibraryTheme.Colors.Ground;
            ground.a = (byte)(DIM * 255f);
            Image dim = LibraryUi.CreateImage("Dim", transform, ground);
            dim.raycastTarget = false;
            LibraryUi.Stretch(dim.rectTransform);
            _rate = LibraryWidgets.Label("Rate", transform, string.Empty, 96f, LibraryTheme.Colors.TextPrimary, FontStyles.Bold,
                TextAlignmentOptions.Center);
            _rate.raycastTarget = false;
            LibraryUi.Stretch(_rate.rectTransform);
        }

        private void Update() => Step(Time.unscaledDeltaTime);

        internal void Step(float seconds)
        {
            if (_controls == null) return;
            bool switching = _controls.Switching;
            if (switching && _shownRate != _controls.Rate)
            {
                _shownRate = _controls.Rate;
                _rate.text = ((float)_shownRate).ToString("0.###", CultureInfo.InvariantCulture) + "x";
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, switching ? 1f : 0f, seconds / FADE_SECONDS);
        }
    }
}
