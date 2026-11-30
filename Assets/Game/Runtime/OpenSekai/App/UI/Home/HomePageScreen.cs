using System.Collections.Generic;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>A page whose hidden layout can be prepared in steps before it is presented.</summary>
    public abstract class HomePageScreen : MonoBehaviour
    {
        private IEnumerator<object> _build;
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
                if (_shapes != null && !_shapes.Advance(deadline)) return false;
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
            if (!deferBuild) FinishBuild();
        }

        internal void AdvanceBuild()
        {
            if (_build == null || _build.MoveNext()) return;
            _build.Dispose();
            _build = null;
        }

        internal void FinishBuild()
        {
            while (!IsBuilt) AdvanceBuild();
            _shapes = null;
        }

        protected virtual void OnDestroy() => _build?.Dispose();
    }
}
