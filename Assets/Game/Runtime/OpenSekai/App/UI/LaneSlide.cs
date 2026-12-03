using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Lays a note flat on the lane the way the live's note shader does (<c>note-slide.shader</c>): each vertex's
    /// x, from the lane's middle, is multiplied by <c>1 − ly / LaneDepth</c>, where <c>ly</c> is how far up the
    /// note the vertex is at full size. The far edge narrows towards the lane's vanishing point and the near edge
    /// widens, so a note follows the lane's lines instead of standing on it.
    /// </summary>
    /// <remarks>
    /// The graphic must sit, unrotated, in a parent whose middle is the lane's middle. Its mesh depends on where
    /// it is, so whoever moves it calls <see cref="Place"/>.
    /// </remarks>
    [RequireComponent(typeof(Graphic))]
    internal sealed class LaneSlide : BaseMeshEffect
    {
        /// <summary>The shader's <c>LaneDepth</c>, in the live's units.</summary>
        private const float LANE_DEPTH = 8.42f;

        private readonly List<UIVertex> _vertices = new List<UIVertex>();
        private float _anchorY;
        private float _unit = 1f;

        /// <summary>
        /// Squeezes about a note whose own position is <paramref name="anchorY"/> in the parent, at
        /// <paramref name="unit"/> parent units per live unit at full size (the lane's scale times the note's
        /// perspective scale).
        /// </summary>
        internal void Place(float anchorY, float unit)
        {
            if (Mathf.Approximately(anchorY, _anchorY) && Mathf.Approximately(unit, _unit)) return;
            _anchorY = anchorY;
            _unit = unit;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive() || _unit <= 0f) return;
            var rect = (RectTransform)transform;
            Vector2 at = rect.anchoredPosition;
            Vector3 scale = rect.localScale;
            if (Mathf.Approximately(scale.x, 0f)) return;

            _vertices.Clear();
            helper.GetUIVertexStream(_vertices);
            for (int i = 0; i < _vertices.Count; i++)
            {
                UIVertex vertex = _vertices[i];
                float x = at.x + vertex.position.x * scale.x;
                float y = at.y + vertex.position.y * scale.y;
                float q = Mathf.Max(1f - (y - _anchorY) / _unit / LANE_DEPTH, 1e-4f);
                vertex.position.x = (x * q - at.x) / scale.x;
                _vertices[i] = vertex;
            }

            helper.Clear();
            helper.AddUIVertexTriangleStream(_vertices);
        }
    }
}
