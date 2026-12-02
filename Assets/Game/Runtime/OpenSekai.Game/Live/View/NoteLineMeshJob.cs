using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sekai
{
    // Endpoints are sampled on the presentation clock. Each iteration owns eight vertices
    // in chart order, including the middle quad which shares the two inner edges.
    [BurstCompile]
    internal struct NoteLineMeshJob : IJobParallelFor
    {
        internal struct Row
        {
            public Vector3 Left, Right;
            public float OuterLeftX, OuterRightX, Progress, Alpha;
        }

        internal struct Strip
        {
            public Row Bottom, Top;
            public Color Color;
            public Vector2 Status;
            public float Mode; // Shader modes: ordinary 0, solid guide -1, fullscreen 1 or 2.
        }

        internal struct Vertex
        {
            public Vector3 Position;
            public Color Color;
            public Vector2 UV, Left, Right, LeftOffset, RightOffset;
        }

        internal struct Vertices
        {
            public Vertex A, B, C, D, E, F, G, H;
        }

        internal static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, dimension: 3), new(VertexAttribute.Color, dimension: 4),
            new(VertexAttribute.TexCoord0, dimension: 2), new(VertexAttribute.TexCoord1, dimension: 2),
            new(VertexAttribute.TexCoord2, dimension: 2), new(VertexAttribute.TexCoord3, dimension: 2),
            new(VertexAttribute.TexCoord4, dimension: 2)
        };

        [ReadOnly]
        public NativeArray<Strip> Input;
        [WriteOnly]
        public NativeArray<Vertices> Output;

        public void Execute(int index)
        {
            var strip = Input[index];
            Vertices v;
            WriteRow(strip, strip.Bottom, out v.A, out v.C, out v.E, out v.G);
            WriteRow(strip, strip.Top, out v.B, out v.D, out v.F, out v.H);
            Output[index] = v;
        }

        private static void WriteRow(Strip strip, Row row, out Vertex a, out Vertex b, out Vertex c, out Vertex d)
        {
            var color = strip.Color;
            color.a *= row.Alpha;
            a = new Vertex { Position = row.Left, Color = color, UV = new Vector2(strip.Mode, row.Progress),
                LeftOffset = new Vector2(strip.Status.x, 0), RightOffset = new Vector2(strip.Status.y, 0) };
            if (strip.Mode > 0)
            {
                b = a;
                c = d = a;
                c.Position = d.Position = row.Right;
                return;
            }

            Vector3 innerLeft = row.Left, innerRight = row.Right, outerRight = row.Right;
            if (strip.Mode < 0)
                innerLeft = innerRight = (row.Left + row.Right) * 0.5f;
            else
            {
                a.Position.x = row.OuterLeftX;
                outerRight.x = row.OuterRightX;
            }
            a.Left.y = a.Position.x;
            a.Right.y = innerLeft.x;
            a.RightOffset.y = 0.125f;
            b = a;
            b.Position = innerLeft;
            c = a;
            c.Position = innerRight;
            c.Left.y = innerRight.x;
            c.Right.y = outerRight.x;
            c.LeftOffset.y = 0.875f;
            c.RightOffset.y = 1;
            d = c;
            d.Position = outerRight;
        }
    }
}
