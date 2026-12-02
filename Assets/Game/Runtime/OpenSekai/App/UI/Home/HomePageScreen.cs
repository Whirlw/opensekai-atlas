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
        private bool _canvasKeptOn;

        internal bool IsBuilt => _build == null;

        private string _spanName;

        /// <summary>The page's type name for the frame spans, read once: under IL2CPP <c>Type.Name</c> makes a new string each call, every idle frame (R-G-g3).</summary>
        internal string SpanName => _spanName ??= GetType().Name;
        internal abstract void SetPresented(bool presented, bool animate);

        internal virtual bool PrepareSelectedEntry(Vector2 canvasSize, double deadline) => PrepareEntry(canvasSize, deadline);

        internal bool PrepareEntry(Vector2 canvasSize, double deadline)
        {
            if (!_shapesReady && !IsBuilt)
            {
                _shapes ??= ShapesForEntry();
                bool drawn;
                using (FrameSpans.Measure(SpanName, "shapes")) drawn = _shapes == null || _shapes.Advance(deadline);
                if (!drawn) return false;
                _shapesReady = true;
                _shapes = null;
            }
            return PrepareContent(canvasSize, deadline);
        }

        /// <summary>
        /// What the home asks while it is idle: <see cref="PrepareEntry"/>, then, once the page is drawn
        /// ahead, one step of its own that switches the page's canvas on behind its switched-off camera.
        /// Switching a canvas on batches the whole page, so this way that happens while it is hidden, once,
        /// and opening the page only switches its camera on (12.1). True once both are done.
        /// </summary>
        internal bool PrepareIdle(Vector2 canvasSize, double deadline)
        {
            if (!PrepareEntry(canvasSize, deadline)) return false;
            if (_canvasKeptOn || PageCanvas == null || !IsDrawnAhead) return true;
            _canvasKeptOn = true;
            using (FrameSpans.Measure(SpanName, "canvasOn")) PageCanvas.enabled = true;
            return false;
        }

        /// <summary>The page's outermost canvas, set by the page as it builds it.</summary>
        protected Canvas PageCanvas { get; set; }

        /// <summary>
        /// False while the page still draws its content ahead in later steps; its canvas stays off until
        /// then, or every one of those steps would batch the whole page again.
        /// </summary>
        protected virtual bool IsDrawnAhead => true;

        /// <summary>
        /// The canvas half of <see cref="SetPresented"/>, after the camera and raycaster: showing switches the
        /// canvas on and it stays on; hiding leaves it on behind the switched-off camera and tells the
        /// page's gestures in progress, which do not hear that as a change to their canvas.
        /// </summary>
        protected void ShowCanvas(bool presented)
        {
            if (presented)
            {
                PageCanvas.enabled = true;
                _canvasKeptOn = true;
            }
            else if (PageCanvas.enabled)
            {
                LibraryUi.RaisePageHidden(PageCanvas);
            }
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
            using (FrameSpans.Measure(SpanName, _stepNames[Math.Min(_buildStep++, _stepNames.Length - 1)]))
            {
                if (_build.MoveNext()) return;
            }

            _build.Dispose();
            _build = null;
        }

        /// <summary>True while <see cref="FinishBuild"/> runs the rest of the build in one frame: a step that only spreads work over frames can leave it.</summary>
        protected bool IsFinishing { get; private set; }

        internal void FinishBuild()
        {
            IsFinishing = true;
            try
            {
                while (!IsBuilt) AdvanceBuild();
            }
            finally
            {
                IsFinishing = false;
            }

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
