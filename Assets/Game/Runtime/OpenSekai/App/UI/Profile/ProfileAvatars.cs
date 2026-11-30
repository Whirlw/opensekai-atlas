using System;
using System.Collections.Generic;
using OpenSekai.App.Library;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The built-in avatars. The profile stores only the stable id; this table turns it into a
    /// drawing: a disc in the avatar's color with one emblem in the middle, built from the
    /// library's shapes or drawn by <see cref="AvatarArt"/>, so no image ships with it. Ids are never renamed or reused. An id this
    /// table does not know (a newer version's, or one from a backup) is kept as it is and drawn as
    /// the default. Some are given by achievements and some are sold in the 商店
    /// (<see cref="ShopAvatars"/>); <see cref="PlayerProfileStore.OwnsAvatar"/> says which a player has.
    /// </summary>
    internal static class ProfileAvatars
    {
        internal const string DEFAULT_ID = "default";

        /// <summary>What sits in the middle of the disc.</summary>
        internal enum Emblem
        {
            Icon,
            Note,
            Flick,
            Hexagon,
            Diamond,
            Halo,
            Orbit,
            Beat,
            Crest,
            Sparkle,

            /// <summary>One of <see cref="AvatarArt"/>'s, by the avatar's id.</summary>
            Art
        }

        internal readonly struct Avatar
        {
            internal Avatar(string id, Color32 color, Emblem emblem, LibraryIcon icon = LibraryIcon.User)
            {
                Id = id;
                Color = color;
                Kind = emblem;
                Icon = icon;
            }

            internal string Id { get; }
            internal Color32 Color { get; }
            internal Emblem Kind { get; }
            internal LibraryIcon Icon { get; }
        }

        /// <summary>In the picker's order: the free ones, then what the 商店 sells by price, then the achievements'.</summary>
        private static readonly Avatar[] _all =
        {
            new Avatar(DEFAULT_ID, new Color32(182, 146, 255, 255), Emblem.Icon, LibraryIcon.User),
            new Avatar("wave", new Color32(124, 200, 245, 255), Emblem.Icon, LibraryIcon.Wave),
            new Avatar("heart", new Color32(242, 128, 160, 255), Emblem.Icon, LibraryIcon.Heart),
            new Avatar("globe", new Color32(157, 184, 255, 255), Emblem.Icon, LibraryIcon.Globe),
            new Avatar("trophy", new Color32(245, 196, 81, 255), Emblem.Icon, LibraryIcon.Trophy),
            new Avatar("play", new Color32(123, 216, 143, 255), Emblem.Icon, LibraryIcon.Play),
            new Avatar("note", new Color32(255, 140, 186, 255), Emblem.Note),
            new Avatar("flick", new Color32(122, 182, 255, 255), Emblem.Flick),
            new Avatar("hexagon", new Color32(255, 198, 112, 255), Emblem.Hexagon),
            new Avatar("diamond", new Color32(110, 214, 192, 255), Emblem.Diamond),
            new Avatar("halo", new Color32(194, 174, 255, 255), Emblem.Halo),
            new Avatar("orbit", new Color32(242, 176, 222, 255), Emblem.Orbit),
            new Avatar("headphones", new Color32(110, 196, 255, 255), Emblem.Art),
            new Avatar("microphone", new Color32(186, 140, 255, 255), Emblem.Art),
            new Avatar("metronome", new Color32(255, 184, 92, 255), Emblem.Art),
            new Avatar("cassette", new Color32(96, 210, 196, 255), Emblem.Art),
            new Avatar("penlights", new Color32(255, 120, 190, 255), Emblem.Art),
            new Avatar("snare_drum", new Color32(255, 128, 108, 255), Emblem.Art),
            new Avatar("star_crown", new Color32(255, 206, 96, 255), Emblem.Art),
            new Avatar("crystal_note", new Color32(150, 220, 255, 255), Emblem.Art),
            new Avatar("galaxy_record", new Color32(150, 120, 255, 255), Emblem.Art),
            new Avatar("corona", new Color32(255, 150, 110, 255), Emblem.Art),
            new Avatar("star_whale", new Color32(90, 200, 230, 255), Emblem.Art),
            new Avatar("phoenix_feather", new Color32(255, 96, 110, 255), Emblem.Art),
            new Avatar("beat", new Color32(110, 200, 255, 255), Emblem.Beat),
            new Avatar("crest", new Color32(255, 176, 96, 255), Emblem.Crest),
            new Avatar("sparkle", new Color32(206, 158, 255, 255), Emblem.Sparkle),
            new Avatar("encore_light", new Color32(255, 170, 128, 255), Emblem.Art),
            new Avatar("tour_book", new Color32(96, 212, 188, 255), Emblem.Art),
            new Avatar("practice_moon", new Color32(160, 172, 255, 255), Emblem.Art),
            new Avatar("long_kite", new Color32(255, 122, 134, 255), Emblem.Art),
            new Avatar("flawless_atlas", new Color32(206, 150, 255, 255), Emblem.Art),
            new Avatar("flying_arrow", new Color32(255, 132, 176, 255), Emblem.Art),
            new Avatar("silk_moon", new Color32(130, 226, 160, 255), Emblem.Art),
            new Avatar("setlist", new Color32(224, 214, 120, 255), Emblem.Art),
            new Avatar("baton", new Color32(255, 176, 88, 255), Emblem.Art),
            new Avatar("chromatic_keys", new Color32(142, 150, 255, 255), Emblem.Art),
            new Avatar("ranker", new Color32(176, 150, 255, 255), Emblem.Art),
            new Avatar("aureole", new Color32(255, 220, 140, 255), Emblem.Art),
            new Avatar("prism_eye", new Color32(132, 150, 255, 255), Emblem.Art),
            new Avatar("seventh_light", new Color32(236, 92, 120, 255), Emblem.Art),
            new Avatar("final_barline", new Color32(232, 214, 184, 255), Emblem.Art)
        };

        internal static IReadOnlyList<Avatar> All => _all;

        /// <summary>The avatar for <paramref name="id"/>; the default for an id this table does not know.</summary>
        internal static Avatar Find(string id)
        {
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].Id, id, StringComparison.Ordinal))
                {
                    return _all[i];
                }
            }

            return _all[0];
        }

        internal static bool IsKnown(string id) => Array.Exists(_all, avatar => string.Equals(avatar.Id, id, StringComparison.Ordinal));
    }

    /// <summary>
    /// One avatar disc at a fixed size: a dark disc washed with the avatar's color from below, a
    /// rim in that color and the emblem; the full-color emblems paint a sky of their own over the
    /// disc and its wash. <see cref="SetAvatar"/> redraws it for another id.
    /// </summary>
    internal sealed class ProfileAvatarView
    {
        private readonly float _size;
        private readonly Image _glow;
        private readonly Image _disc;
        private readonly Image _wash;
        private readonly Image _rim;
        private readonly RectTransform _emblem;

        /// <summary>The rim an avatar draws for itself in place of <see cref="_rim"/>; made the first time one needs it.</summary>
        private VectorGraphic _ownRim;

        private string _id;

        internal static void PrepareShapes(LibraryShapes.RoundPreload shapes, float size)
        {
            shapes.Add(size * 0.5f);
            shapes.Add(size * 0.5f, Mathf.Max(2f, size * 0.025f));
        }

        internal ProfileAvatarView(Transform parent, string name, float size, bool glow = true)
        {
            _size = size;
            Root = LibraryUi.CreateRect(name, parent);
            Root.sizeDelta = new Vector2(size, size);
            float radius = size * 0.5f;

            _glow = LibraryUi.CreateImage("Glow", Root, Color.clear);
            _glow.sprite = LibraryShapes.Glow();
            _glow.raycastTarget = false;
            _glow.enabled = glow;
            LibraryWidgets.Place(_glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size * 1.9f, size * 1.9f));

            _disc = LibraryWidgets.Panel("Disc", Root, radius, Color.white);
            LibraryUi.Stretch(_disc.rectTransform);
            _disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _wash = LibraryWidgets.Shape("Wash", _disc.transform, HomeShapes.FadeUp(), Color.white);
            _wash.type = Image.Type.Simple;
            _wash.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
            LibraryUi.Stretch(_wash.rectTransform);
            _emblem = LibraryUi.CreateRect("Emblem", _disc.transform);
            LibraryUi.Stretch(_emblem);
            _rim = LibraryWidgets.Shape("Rim", Root, LibraryShapes.Ring(radius, Mathf.Max(2f, size * 0.025f)), Color.white);
            LibraryUi.Stretch(_rim.rectTransform);
        }

        internal RectTransform Root { get; }

        internal string Id => _id;

        internal void SetAvatar(string id)
        {
            ProfileAvatars.Avatar avatar = ProfileAvatars.Find(id);
            if (string.Equals(_id, avatar.Id, StringComparison.Ordinal))
            {
                return;
            }

            _id = avatar.Id;
            Color32 color = avatar.Color;
            _disc.color = Color.Lerp(LibraryTheme.Colors.Surface, color, 0.16f);
            _wash.color = HomeTheme.Colors.WithAlpha(color, 92);
            _rim.color = HomeTheme.Colors.WithAlpha(color, 210);
            _glow.color = HomeTheme.Colors.WithAlpha(color, 56);
            ShowRim(avatar);
            for (int i = _emblem.childCount - 1; i >= 0; i--)
            {
                GameObject child = _emblem.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }

            DrawEmblem(avatar);
        }

        private void DrawEmblem(ProfileAvatars.Avatar avatar)
        {
            Color32 color = avatar.Color;
            Color32 light = Color.Lerp(color, Color.white, 0.55f);
            float s = _size;
            switch (avatar.Kind)
            {
                case ProfileAvatars.Emblem.Note:
                {
                    Glow(color, new Vector2(0f, 0f), new Vector2(s * 0.95f, s * 0.55f), 110);
                    Image note = Block("Note", light, s * 0.09f, new Vector2(s * 0.58f, s * 0.18f));
                    note.rectTransform.anchoredPosition = new Vector2(0f, -s * 0.02f);
                    Image line = Block("Line", HomeTheme.Colors.WithAlpha(Color.white, 120), s * 0.01f, new Vector2(s * 0.78f, s * 0.02f));
                    line.rectTransform.anchoredPosition = new Vector2(0f, -s * 0.2f);
                    break;
                }
                case ProfileAvatars.Emblem.Flick:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.9f, s * 0.7f), 100);
                    Image note = Block("Note", light, s * 0.08f, new Vector2(s * 0.5f, s * 0.16f));
                    note.rectTransform.anchoredPosition = new Vector2(0f, -s * 0.12f);
                    for (int i = 0; i < 2; i++)
                    {
                        Image arrow = LibraryWidgets.Shape("Arrow" + i, _emblem, LibraryShapes.Chevron(),
                            HomeTheme.Colors.WithAlpha(light, (byte)(i == 0 ? 255 : 150)));
                        arrow.type = Image.Type.Simple;
                        LibraryWidgets.Place(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(0f, s * (0.1f + i * 0.13f)), new Vector2(s * 0.3f, s * 0.15f));
                        arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
                    }

                    break;
                }
                case ProfileAvatars.Emblem.Hexagon:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.9f, s * 0.9f), 90);
                    Shape("Outer", LibraryShapes.Hexagon(0.06f), light, s * 0.56f, 0f);
                    Shape("Inner", LibraryShapes.Hexagon(), HomeTheme.Colors.WithAlpha(light, 200), s * 0.26f, 0f);
                    break;
                }
                case ProfileAvatars.Emblem.Diamond:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.9f, s * 0.9f), 90);
                    Image outer = LibraryWidgets.Shape("Outer", _emblem, LibraryShapes.Ring(s * 0.05f, Mathf.Max(2f, s * 0.03f)), light);
                    Center(outer.rectTransform, s * 0.38f, 45f);
                    Image inner = Block("Inner", light, s * 0.03f, new Vector2(s * 0.16f, s * 0.16f));
                    inner.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                    break;
                }
                case ProfileAvatars.Emblem.Halo:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.8f, s * 0.8f), 120);
                    for (int i = 0; i < 3; i++)
                    {
                        float diameter = s * (0.24f + i * 0.17f);
                        Image ring = LibraryWidgets.Shape("Ring" + i, _emblem,
                            LibraryShapes.Ring(diameter * 0.5f, Mathf.Max(1.5f, s * (0.03f - i * 0.007f))),
                            HomeTheme.Colors.WithAlpha(light, (byte)(255 - i * 70)));
                        Center(ring.rectTransform, diameter, 0f);
                    }

                    break;
                }
                case ProfileAvatars.Emblem.Orbit:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.8f, s * 0.8f), 100);
                    Image planet = Block("Planet", light, s * 0.15f, new Vector2(s * 0.3f, s * 0.3f));
                    planet.rectTransform.anchoredPosition = Vector2.zero;
                    RectTransform orbit = LibraryUi.CreateRect("Orbit", _emblem);
                    Center(orbit, s * 0.7f, -24f);
                    Image path = LibraryWidgets.Shape("Path", orbit, LibraryShapes.Ring(s * 0.35f, Mathf.Max(1.5f, s * 0.018f)),
                        HomeTheme.Colors.WithAlpha(light, 190));
                    LibraryUi.Stretch(path.rectTransform);
                    orbit.localScale = new Vector3(1f, 0.36f, 1f);
                    Image moon = Block("Moon", Color.white, s * 0.04f, new Vector2(s * 0.08f, s * 0.08f));
                    moon.rectTransform.anchoredPosition = new Vector2(s * 0.3f, s * 0.06f);
                    break;
                }
                case ProfileAvatars.Emblem.Beat:
                {
                    // Notes coming down the lanes, the nearest one widest.
                    Glow(color, new Vector2(0f, -s * 0.16f), new Vector2(s * 0.95f, s * 0.5f), 110);
                    for (int i = 0; i < 3; i++)
                    {
                        Image note = Block("Note" + i, HomeTheme.Colors.WithAlpha(light, (byte)(255 - i * 75)), s * (0.075f - i * 0.015f),
                            new Vector2(s * (0.58f - i * 0.13f), s * (0.15f - i * 0.03f)));
                        note.rectTransform.anchoredPosition = new Vector2(0f, s * (-0.17f + i * 0.18f));
                    }

                    break;
                }
                case ProfileAvatars.Emblem.Crest:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.95f, s * 0.95f), 100);
                    Shape("Outer", LibraryShapes.Hexagon(0.055f), light, s * 0.62f, 0f);
                    Image heart = Block("Heart", light, s * 0.03f, new Vector2(s * 0.18f, s * 0.18f));
                    heart.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * 90f * Mathf.Deg2Rad;
                        Image gem = Block("Gem" + i, HomeTheme.Colors.WithAlpha(light, 200), s * 0.012f, new Vector2(s * 0.06f, s * 0.06f));
                        gem.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (s * 0.19f);
                        gem.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                    }

                    break;
                }
                case ProfileAvatars.Emblem.Sparkle:
                {
                    // ALL PERFECT's colors: a star between a pink and a cyan diamond.
                    Glow(color, Vector2.zero, new Vector2(s * 0.95f, s * 0.95f), 120);
                    RectTransform star = LibraryUi.CreateRect("Star", _emblem);
                    Center(star, s * 0.62f, 0f);
                    DanEmblemArt.Draw(star, "star", light, s * 0.62f);
                    Color32[] stops = LibraryTheme.Colors.AllPerfectStops;
                    for (int i = 0; i < 2; i++)
                    {
                        float side = i == 0 ? -1f : 1f;
                        Image gem = Block("Gem" + i, stops[i == 0 ? 0 : stops.Length - 1], s * 0.015f, new Vector2(s * 0.085f, s * 0.085f));
                        gem.rectTransform.anchoredPosition = new Vector2(side * s * 0.24f, -side * s * 0.24f);
                        gem.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                    }

                    break;
                }
                case ProfileAvatars.Emblem.Art:
                {
                    VectorGraphic art = VectorGraphic.Create("Art", _emblem);
                    LibraryUi.Stretch(art.rectTransform);
                    string id = avatar.Id;
                    VectorMesh.Ink ink = SpecialMedalView.ToInk((Color)color);
                    art.Show((mesh, time) => AvatarArt.Draw(mesh, id, ink), s);
                    if (AvatarArt.Moves(id))
                    {
                        // Redrawn every frame, so on a canvas of its own: the page around it is not batched again.
                        VectorGraphic motion = VectorGraphic.Create("ArtMotion", _emblem, ownCanvas: true);
                        LibraryUi.Stretch(motion.rectTransform);
                        motion.Show((mesh, time) => AvatarArt.DrawMotion(mesh, id, ink, time), s, animated: true);
                    }

                    break;
                }
                default:
                {
                    Glow(color, Vector2.zero, new Vector2(s * 0.8f, s * 0.8f), 80);
                    Image icon = LibraryWidgets.Icon(_emblem, avatar.Icon, light, s * 0.46f);
                    icon.name = "Icon";
                    break;
                }
            }
        }

        /// <summary>The plain rim in the avatar's color, or the one the avatar draws itself, over the disc's edge and past it.</summary>
        private void ShowRim(ProfileAvatars.Avatar avatar)
        {
            bool own = avatar.Kind == ProfileAvatars.Emblem.Art && AvatarArt.HasRim(avatar.Id);
            _rim.enabled = !own;
            if (!own)
            {
                if (_ownRim != null) _ownRim.Hide();
                return;
            }

            if (_ownRim == null)
            {
                _ownRim = VectorGraphic.Create("OwnRim", Root);
                LibraryUi.Stretch(_ownRim.rectTransform);
            }

            string id = avatar.Id;
            _ownRim.Show((mesh, time) => AvatarArt.DrawRim(mesh, id), _size);
        }

        private Image Block(string name, Color32 color, float radius, Vector2 size)
        {
            Image block = LibraryWidgets.Panel(name, _emblem, radius, color);
            LibraryWidgets.Place(block.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return block;
        }

        private void Shape(string name, Sprite sprite, Color32 color, float size, float angle)
        {
            Image image = LibraryWidgets.Shape(name, _emblem, sprite, color);
            image.type = Image.Type.Simple;
            Center(image.rectTransform, size, angle);
        }

        private void Glow(Color32 color, Vector2 position, Vector2 size, byte alpha)
        {
            Image glow = LibraryUi.CreateImage("Glow", _emblem, HomeTheme.Colors.WithAlpha(color, alpha));
            glow.sprite = LibraryShapes.Glow();
            glow.raycastTarget = false;
            LibraryWidgets.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
        }

        private static void Center(RectTransform rect, float size, float angle)
        {
            LibraryWidgets.Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            rect.localEulerAngles = new Vector3(0f, 0f, angle);
        }
    }
}
