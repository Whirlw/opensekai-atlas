using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.Shared.UI
{
    /// <summary>
    /// Keeps a prefab graphic on one color of the preset in use. A prefab bakes its colors when it
    /// is built; this puts the current one back on enable and whenever the preset changes. The
    /// alpha the layout gave the graphic stays unless <see cref="keepAlpha"/> is off.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    [DisallowMultipleComponent]
    public sealed class UiPaletteTint : MonoBehaviour
    {
        [SerializeField]
        private UiColorToken token;

        [SerializeField]
        private bool keepAlpha = true;

        private Graphic _graphic;

        /// <summary>Sets what the graphic follows; called by the tools that build prefabs.</summary>
        public void Bind(UiColorToken colorToken, bool keepLayoutAlpha)
        {
            token = colorToken;
            keepAlpha = keepLayoutAlpha;
        }

        private void OnEnable()
        {
            UiTheme.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            UiTheme.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (_graphic == null) _graphic = GetComponent<Graphic>();
            if (_graphic == null) return;
            Color color = UiTheme.Current.Get(token);
            if (keepAlpha) color.a = _graphic.color.a;
            _graphic.color = color;
        }
    }
}
