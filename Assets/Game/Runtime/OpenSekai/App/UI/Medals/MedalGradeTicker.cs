using System;
using TMPro;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Keeps a grade's letters changing while a medal that wants that is on show (ω's heartbeat): every
    /// frame it asks for the letters at the medals' clock (<see cref="MedalClock"/>) and writes them only
    /// when they change. It is added to a grade's label the first time such a medal shows there.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    internal sealed class MedalGradeTicker : MonoBehaviour
    {
        private TextMeshProUGUI _label;
        private Func<float, string> _letters;
        private string _shown;
        private Canvas _canvas;

        private void OnTransformParentChanged() => _canvas = null;

        /// <summary>Starts it on <paramref name="label"/> with <paramref name="letters"/>, or stops it there with null.</summary>
        internal static void Run(TextMeshProUGUI label, Func<float, string> letters)
        {
            MedalGradeTicker ticker = label.GetComponent<MedalGradeTicker>();
            if (letters == null)
            {
                if (ticker != null) ticker.enabled = false;
                return;
            }

            if (ticker == null) ticker = label.gameObject.AddComponent<MedalGradeTicker>();
            ticker._label = label;
            ticker._letters = letters;
            ticker._shown = label.text;
            ticker.enabled = true;
        }

        private void Update()
        {
            // A hidden page keeps its objects active with only its canvas or camera off; nothing to write there.
            if (_canvas == null) _canvas = LibraryUi.RootCanvasOf(this);
            if (_canvas != null && !LibraryUi.IsShown(_canvas)) return;
            string letters = _letters(MedalClock.Now) ?? string.Empty;
            if (string.Equals(letters, _shown, StringComparison.Ordinal)) return;
            _shown = letters;
            _label.text = letters;
        }
    }
}
