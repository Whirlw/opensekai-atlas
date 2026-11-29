using System.Globalization;
using OpenSekai.Shared.Playback;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Covers the seek between clip passes with the song info page's ground and the next rate.
    /// The next pass is revealed before its count-in.
    /// </summary>
    internal sealed class ClipPassOverlay : MonoBehaviour
    {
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

            Image dim = LibraryUi.CreateImage("Dim", transform, LibraryTheme.Colors.Ground);
            dim.raycastTarget = false;
            LibraryUi.Stretch(dim.rectTransform);
            _rate = LibraryWidgets.Label("Rate", transform, string.Empty, 96f, LibraryTheme.Colors.TextPrimary, FontStyles.Bold,
                TextAlignmentOptions.Center);
            _rate.raycastTarget = false;
            LibraryUi.Stretch(_rate.rectTransform);
            Refresh();
        }

        private void LateUpdate() => Refresh();

        internal void Refresh()
        {
            if (_controls == null) return;
            bool switching = _controls.Switching;
            if (switching && _shownRate != _controls.Rate)
            {
                _shownRate = _controls.Rate;
                _rate.text = ((float)_shownRate).ToString("0.###", CultureInfo.InvariantCulture) + "x";
            }
            _group.alpha = _controls.SwitchOpacity;
        }
    }
}
