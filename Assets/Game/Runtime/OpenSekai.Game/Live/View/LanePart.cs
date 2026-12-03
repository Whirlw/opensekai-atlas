using UnityEngine;

namespace Sekai
{
    /// <summary>One layer of the live's lane as <see cref="LaneView"/> draws it (<see cref="LaneView.Describe"/>).</summary>
    public readonly struct LanePart
    {
        public LanePart(Sprite sprite, Vector2 position, Vector2 size, bool sliced, float alpha)
        {
            Sprite = sprite;
            Position = position;
            Size = size;
            Sliced = sliced;
            Alpha = alpha;
        }

        /// <summary>Null when the live has no such layer.</summary>
        public Sprite Sprite { get; }

        /// <summary>Where the sprite's pivot sits, in the live's units.</summary>
        public Vector2 Position { get; }

        /// <summary>The drawn size in the live's units.</summary>
        public Vector2 Size { get; }

        /// <summary>Drawn nine-sliced, so the borders keep their size.</summary>
        public bool Sliced { get; }

        public float Alpha { get; }
    }
}
