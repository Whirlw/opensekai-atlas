using System;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The settings' way into the timing preview: a picture of a lane with notes coming down and a finger
    /// tapping the judgement line, over a button that opens <see cref="TimingPreviewPanel"/>.
    /// </summary>
    internal static class TimingPreviewEntry
    {
        /// <summary>Height of the block it fills.</summary>
        internal const float HEIGHT = 300f;

        private const float INSET = 18f;
        private const float ART_HEIGHT = 196f;
        private const float BUTTON_WIDTH = 380f;
        private const float BUTTON_HEIGHT = 52f;
        private const float CORNER = 12f;

        private static readonly VectorMesh.Ink _rim = VectorMesh.Ink.Of(96, 226, 240);
        private static readonly VectorMesh.Ink _skinLine = VectorMesh.Ink.Of(38, 38, 60);

        internal static void Build(RectTransform block, string label, Action open)
        {
            VectorGraphic art = VectorGraphic.Create("Art", block);
            LibraryWidgets.TopStrip((RectTransform)art.transform, INSET, INSET, INSET, ART_HEIGHT);
            art.Show((mesh, time) => Draw(mesh, ((RectTransform)art.transform).rect), 1f);

            Button button = LibraryWidgets.PillButton("Open", block, label, () => open(), BUTTON_WIDTH, BUTTON_HEIGHT,
                LibraryTheme.Colors.ControlActive, LibraryTheme.Colors.TextPrimary, sound: UiCue.Forward);
            var rect = (RectTransform)button.transform;
            LibraryWidgets.Place(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, INSET),
                new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT));
            LibraryWidgets.Outline(button.GetComponent<Image>(), BUTTON_HEIGHT * 0.5f);
        }

        private static void Draw(VectorMesh mesh, Rect rect)
        {
            // Drawn about the middle of the rectangle; the mesh's origin is the pivot, at its top.
            Vector2 center = rect.center;
            mesh.Place(center.x, center.y);
            float hw = rect.width * 0.5f;
            float hh = rect.height * 0.5f;
            float h = rect.height;
            mesh.Box(0f, 0f, hw, hh, CORNER,
                new VectorMesh.Rise(VectorMesh.Ink.Of(52, 50, 82), VectorMesh.Ink.Of(80, 78, 118), -hh, hh));

            // The lane narrows towards the top edge, as in a live.
            float topHalf = h * 0.26f;
            float bottomHalf = h * 0.8f;
            float LaneHalf(float y) => Mathf.Lerp(topHalf, bottomHalf, (hh - y) / h);
            mesh.Quad(new VectorMesh.Point(-topHalf, hh), new VectorMesh.Point(topHalf, hh),
                new VectorMesh.Point(bottomHalf, -hh), new VectorMesh.Point(-bottomHalf, -hh), VectorMesh.Ink.Of(34, 34, 56));
            for (int i = 1; i < 4; i++)
            {
                float share = i / 4f * 2f - 1f;
                mesh.Line(share * topHalf, hh, share * bottomHalf, -hh, 1.2f, VectorMesh.Ink.White(0.12f));
            }

            mesh.Line(-topHalf, hh, -bottomHalf, -hh, 2f, VectorMesh.Ink.White(0.55f));
            mesh.Line(topHalf, hh, bottomHalf, -hh, 2f, VectorMesh.Ink.White(0.55f));

            Note(mesh, hh - h * 0.16f, LaneHalf(hh - h * 0.16f) / bottomHalf, LaneHalf(hh - h * 0.16f));
            Note(mesh, hh - h * 0.44f, LaneHalf(hh - h * 0.44f) / bottomHalf, LaneHalf(hh - h * 0.44f));

            // The judgement line: a dark band split into lanes.
            float bandTop = -hh + h * 0.38f;
            float bandBottom = -hh + h * 0.24f;
            float top = LaneHalf(bandTop);
            float bottom = LaneHalf(bandBottom);
            mesh.Quad(new VectorMesh.Point(-top, bandTop), new VectorMesh.Point(top, bandTop),
                new VectorMesh.Point(bottom, bandBottom), new VectorMesh.Point(-bottom, bandBottom), VectorMesh.Ink.Of(18, 18, 30, 0.95f));
            mesh.Line(-top, bandTop, top, bandTop, 2f, VectorMesh.Ink.White(0.85f));
            mesh.Line(-bottom, bandBottom, bottom, bandBottom, 1.5f, VectorMesh.Ink.White(0.45f));
            for (int i = 1; i < 4; i++)
            {
                float share = i / 4f * 2f - 1f;
                mesh.Line(share * top, bandTop, share * bottom, bandBottom, 1.5f, VectorMesh.Ink.White(0.45f));
            }

            float tipX = top * 0.42f;
            float tipY = bandTop - h * 0.02f;
            Ripples(mesh, tipX, tipY, h / 200f);
            Hand(mesh, center, tipX, tipY, h / 200f);
        }

        /// <summary>A tap note, <paramref name="perspective"/> of its size at the judgement line.</summary>
        private static void Note(VectorMesh mesh, float y, float perspective, float laneHalf)
        {
            float halfWidth = laneHalf * 0.5f;
            float halfHeight = 12f * perspective;
            mesh.Glow(0f, y, halfWidth * 1.3f, halfHeight * 3f, _rim.With(0.25f));
            mesh.Box(0f, y, halfWidth, halfHeight, halfHeight * 0.6f, _rim);
            float edge = Mathf.Max(2f, 3f * perspective);
            mesh.Box(0f, y, halfWidth - edge, halfHeight - edge, (halfHeight - edge) * 0.6f, VectorMesh.Ink.White(0.96f));
            mesh.Box(0f, y, halfWidth * 0.5f, halfHeight * 0.28f, halfHeight * 0.14f, VectorMesh.Ink.Of(176, 184, 214));
        }

        private static void Ripples(VectorMesh mesh, float x, float y, float zoom)
        {
            // Three short strokes off the fingertip, up and to the left.
            for (int i = 0; i < 3; i++)
            {
                float angle = (100f + i * 32f) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 from = new Vector2(x, y) + direction * (12f * zoom);
                Vector2 to = new Vector2(x, y) + direction * (22f * zoom);
                mesh.Line(from.x, from.y, to.x, to.y, 3f * zoom, _rim);
            }
        }

        /// <summary>A pointing hand whose fingertip is at (<paramref name="x"/>, <paramref name="y"/>), leaning left.</summary>
        private static void Hand(VectorMesh mesh, Vector2 center, float x, float y, float zoom)
        {
            mesh.Place(center.x + x, center.y + y, 0.42f, zoom);
            HandShape(mesh, 2.5f, _skinLine);
            HandShape(mesh, 0f, VectorMesh.Ink.White(0.97f));
            mesh.Place(center.x, center.y);
        }

        /// <summary>The hand's parts, each grown by <paramref name="grow"/>: the finger points up from the origin.</summary>
        private static void HandShape(VectorMesh mesh, float grow, VectorMesh.Ink ink)
        {
            mesh.Box(0f, -17f, 6.5f + grow, 17f + grow, 6.5f + grow, ink);
            mesh.Box(9f, -46f, 17f + grow, 17f + grow, 9f + grow, ink);
            mesh.Box(13f, -31f, 5.5f + grow, 6f + grow, 5f + grow, ink);
            mesh.Box(21f, -33f, 5.5f + grow, 6f + grow, 5f + grow, ink);
            mesh.Box(28f, -37f, 5f + grow, 5.5f + grow, 5f + grow, ink);
            mesh.Box(-10f, -45f, 5.5f + grow, 10f + grow, 5.5f + grow, ink);
        }
    }
}
