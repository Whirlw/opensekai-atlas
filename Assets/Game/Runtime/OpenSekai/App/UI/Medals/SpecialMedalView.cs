using System.Collections.Generic;
using OpenSekai.App.Library;
using TMPro;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The drawing of a medal drawn its own way (<see cref="SpecialPlateArt"/>) on a plate, a chip or a
    /// thumbnail: its face under the owner's text and its frame over it. A rare medal also gets what
    /// moves on them, each on a canvas of its own; nothing for that is built until a rare one shows.
    /// </summary>
    internal sealed class SpecialMedalView
    {
        private readonly RectTransform _back;
        private readonly RectTransform _front;
        private VectorGraphic _ground;
        private VectorGraphic _groundMotion;
        private VectorGraphic _frame;
        private VectorGraphic _frameMotion;
        private string _faceId;

        /// <param name="back">Where the face goes, centered on the plate.</param>
        /// <param name="front">Where the frame goes, centered on the plate.</param>
        internal SpecialMedalView(RectTransform back, RectTransform front)
        {
            _back = back;
            _front = front;
        }

        /// <summary>The medal on show; null when it is not a special one.</summary>
        internal SpecialPlateArt Art { get; private set; }

        /// <summary>Takes the medal <paramref name="faceId"/>; false, with nothing drawn, for one that is not special.</summary>
        internal bool Set(string faceId)
        {
            if (faceId != _faceId)
            {
                _faceId = faceId;
                Art = SpecialPlateArt.Create(faceId);
            }

            if (Art != null) return true;
            _ground?.Hide();
            _groundMotion?.Hide();
            _frame?.Hide();
            _frameMotion?.Hide();
            return false;
        }

        /// <summary>Draws the medal on a plate of <paramref name="size"/>; its measures are in plate heights.</summary>
        internal void Draw(Vector2 size, in PlateSpace space, bool muted = false)
        {
            if (Art == null) return;
            if (_ground == null)
            {
                _ground = VectorGraphic.Create("SpecialGround", _back);
                _frame = VectorGraphic.Create("SpecialFrame", _front);
            }

            SpecialPlateArt art = Art;
            art.SetSpace(space);
            // Only a medal whose art moves (a rare one, 皆传's VII and VIII), and not before it is earned;
            // and only where its motion draws anything: on a chip or a thumbnail most draw none (X-F1).
            (bool ground, bool frame) moves = art.Animated && !muted ? MovesIn(_faceId, art, space.Compact) : default;
            if ((moves.ground || moves.frame) && _groundMotion == null)
            {
                _groundMotion = VectorGraphic.Create("SpecialGroundMotion", _back, ownCanvas: true);
                _frameMotion = VectorGraphic.Create("SpecialFrameMotion", _front, ownCanvas: true);
            }

            Vector2 reach = size + Vector2.one * (size.y * SpecialPlateArt.MARGIN * 2f);
            Place(_ground, size);
            Place(_frame, reach);
            _ground.Show((mesh, time) => art.Ground(mesh), size.y, false, muted);
            _frame.Show((mesh, time) => art.Frame(mesh), size.y, false, muted);
            if (_groundMotion == null) return;
            Place(_groundMotion, size);
            Place(_frameMotion, reach);
            _groundMotion.Show(moves.ground ? art.GroundMotion : null, size.y, true);
            _frameMotion.Show(moves.frame ? art.FrameMotion : null, size.y, true);
        }

        /// <summary>Gives <paramref name="label"/> the medal's letters, or its own again.</summary>
        internal void Paint(TextMeshProUGUI label, bool muted)
        {
            bool painted = Art != null && !muted;
            label.enableVertexGradient = painted;
            if (!painted) return;
            Color top = ToColor(Art.TextTop);
            Color bottom = ToColor(Art.TextBottom);
            label.color = Color.white;
            label.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        /// <summary>
        /// Writes <paramref name="grade"/> into <paramref name="roman"/> or <paramref name="greek"/> as the art
        /// wants it: nothing when it draws the grade itself, letters that keep changing when it asks for
        /// that (held still when <paramref name="muted"/>), else the grade as it is. Gives back the label
        /// that shows it.
        /// </summary>
        internal TextMeshProUGUI ShowGrade(string grade, TextMeshProUGUI roman, TextMeshProUGUI greek, bool muted)
        {
            SpecialPlateArt art = grade != null ? Art : null;
            string changing = art?.GradeAt(0f);
            bool drawn = art != null && art.DrawsGrade;
            bool isRoman = changing == null && !drawn && MedalGrades.IsRoman(grade);
            roman.text = isRoman ? grade : string.Empty;
            greek.text = isRoman || drawn || grade == null ? string.Empty : changing ?? grade;
            MedalGradeTicker.Run(greek, changing != null && !muted && art.Animated ? art.GradeAt : null);
            return isRoman ? roman : greek;
        }

        private static readonly Dictionary<(string Id, bool Compact), (bool Ground, bool Frame)> _moves =
            new Dictionary<(string Id, bool Compact), (bool Ground, bool Frame)>();

        private static readonly VectorMesh _probe = new VectorMesh();

        /// <summary>Whether each motion of <paramref name="art"/>, in the space it was just given, draws anything over a few seconds.</summary>
        internal static (bool Ground, bool Frame) MovesIn(string id, SpecialPlateArt art, bool compact)
        {
            if (_moves.TryGetValue((id, compact), out var moves)) return moves;
            for (float time = 0f; time < 4f && !(moves.Ground && moves.Frame); time += 0.37f)
            {
                _probe.Begin(1f, 0.02f);
                art.GroundMotion(_probe, time);
                moves.Ground |= _probe.Vertices.Count > 0;
                _probe.Begin(1f, 0.02f);
                art.FrameMotion(_probe, time);
                moves.Frame |= _probe.Vertices.Count > 0;
            }

            _moves[(id, compact)] = moves;
            return moves;
        }

        internal static Color ToColor(VectorMesh.Ink ink) => new Color(ink.R, ink.G, ink.B, ink.A);

        internal static VectorMesh.Ink ToInk(Color color) => new VectorMesh.Ink(color.r, color.g, color.b, color.a);

        private static void Place(VectorGraphic graphic, Vector2 size)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            LibraryWidgets.Place(graphic.rectTransform, center, center, Vector2.zero, size);
        }
    }

    /// <summary>
    /// The emblem of an achievement's medal: its series', in one color, or a drawn medal's own. It
    /// fills a square that the owner sizes. On the achievement list's disc only a medal that draws the
    /// disc (<see cref="SpecialPlateArt.HasDisc"/>) shows its own; the others keep the series'.
    /// </summary>
    internal sealed class MedalEmblemView
    {
        private readonly VectorGraphic _graphic;
        private (string Id, Color Ink, float Size, bool Muted, bool Disc) _drawn;

        internal MedalEmblemView(string name, Transform parent)
        {
            _graphic = VectorGraphic.Create(name, parent);
        }

        internal RectTransform Root => _graphic.rectTransform;

        /// <param name="id">A series or a medal; null hides it.</param>
        /// <param name="ink">Its color, for a series.</param>
        /// <param name="disc">On the achievement list's disc rather than a plate.</param>
        internal void Show(string id, Color ink, float size, bool muted = false, bool disc = false)
        {
            // The disc is in the key: the same medal draws its own emblem on the disc and the series' elsewhere (X-F5).
            var wanted = (id, ink, size, muted, disc);
            if (wanted.Equals(_drawn)) return;
            _drawn = wanted;
            if (id == null)
            {
                _graphic.Hide();
                return;
            }

            _graphic.rectTransform.sizeDelta = new Vector2(size, size);
            SpecialPlateArt special = SpecialPlateArt.Create(id);
            if (disc && special != null && !special.HasDisc) special = null;
            VectorMesh.Ink tone = SpecialMedalView.ToInk(ink);
            if (special != null) _graphic.Show((mesh, time) => special.Emblem(mesh), size, false, muted);
            else _graphic.Show((mesh, time) => MedalEmblemArt.Draw(mesh, id, tone), size);
        }

        internal void Hide() => Show(null, Color.clear, 0f);
    }
}
