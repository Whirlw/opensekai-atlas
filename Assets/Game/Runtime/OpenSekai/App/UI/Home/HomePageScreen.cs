using System;
using System.Collections.Generic;
using OpenSekai.Shared.Diagnostics;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>A page whose hidden layout can be prepared in steps before it is presented.</summary>
    public abstract class HomePageScreen : MonoBehaviour
    {
        private static readonly string[] _stepNames = StepNames(160);

        private IEnumerator<object> _build;
        private int _buildStep;
        private LibraryShapes.RoundPreload _shapes;
        private bool _shapesReady;

        internal bool IsBuilt => _build == null;
        internal abstract void SetPresented(bool presented, bool animate);

        internal virtual bool PrepareSelectedEntry(Vector2 canvasSize, double deadline) => PrepareEntry(canvasSize, deadline);

        internal bool PrepareEntry(Vector2 canvasSize, double deadline)
        {
            if (!_shapesReady && !IsBuilt)
            {
                _shapes ??= ShapesForEntry();
                bool drawn;
                using (FrameSpans.Measure(GetType().Name, "shapes")) drawn = _shapes == null || _shapes.Advance(deadline);
                if (!drawn) return false;
                _shapesReady = true;
                _shapes = null;
            }
            return PrepareContent(canvasSize, deadline);
        }

        internal virtual LibraryShapes.RoundPreload ShapesForEntry() => null;

        internal virtual bool PrepareContent(Vector2 canvasSize, double deadline)
        {
            do { AdvanceBuild(); } while (!IsBuilt && Time.realtimeSinceStartupAsDouble < deadline);
            return IsBuilt;
        }

        protected void BeginLayout(IEnumerator<object> steps, bool deferBuild)
        {
            _build = steps;
            _buildStep = 0;
            if (!deferBuild) FinishBuild();
        }

        internal void AdvanceBuild()
        {
            if (_build == null) return;
            // The long-frame log names the page and the step: a build step that outgrew its frame shows here.
            using (FrameSpans.Measure(GetType().Name, _stepNames[Math.Min(_buildStep++, _stepNames.Length - 1)]))
            {
                if (_build.MoveNext()) return;
            }

            _build.Dispose();
            _build = null;
        }

        internal void FinishBuild()
        {
            while (!IsBuilt) AdvanceBuild();
            _shapes = null;
        }

        protected virtual void OnDestroy() => _build?.Dispose();

        private static string[] StepNames(int count)
        {
            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = "step" + (i + 1);
            names[count - 1] += "+";
            return names;
        }
    }
}
