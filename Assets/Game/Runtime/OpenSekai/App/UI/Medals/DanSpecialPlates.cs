using System;
using System.Collections.Generic;
using OpenSekai.App.Playback;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// 段位 whose plate, once passed, is drawn its own way instead of with its tint and frame. Each one
    /// is granted through a 「段位特殊奖牌」 issue and drawn by hand like an achievement's special
    /// medal: its art is a nested class of <see cref="SpecialPlateArt"/> in a file of its own
    /// (<c>SpecialPlateArt.Dan{Name}.cs</c>), and its row below names the 段位 by its share text.
    /// The share text is parsed, so spacing and line breaks copied from the issue do not matter.
    /// Before the 段位 is passed, and on the pages of a run (准备, 休息), the plate keeps its own look.
    /// </summary>
    internal static class DanSpecialPlates
    {
        /// <summary>Starts the face id of every special dan plate; the rest is the entry's <see cref="Entry.Face"/>.</summary>
        internal const string PREFIX = "DANPLATE-";

        internal sealed class Entry
        {
            internal Entry(string face, int issue, string code, string shareText, Func<SpecialPlateArt> art)
            {
                Face = face;
                Issue = issue;
                Code = code;
                ShareText = shareText;
                Art = art;
            }

            /// <summary>A short upper-case name for the plate, unique among entries.</summary>
            internal string Face { get; }

            /// <summary>The issue that granted it.</summary>
            internal int Issue { get; }

            /// <summary>The 段位's 识别码 as given in the issue (<see cref="DanCopy.Fingerprint"/>), checked against the share text by the tests.</summary>
            internal string Code { get; }

            /// <summary>The 段位's share text as given in the issue.</summary>
            internal string ShareText { get; }

            internal Func<SpecialPlateArt> Art { get; }
        }

        /// <summary>
        /// One row per granted plate, oldest first. Example:
        /// <code>
        /// new Entry("AURORA", 12, "3F2A9C", @"OpenSekai-Dan/1
        /// {""initialLife"":100, ...}", () => new SpecialPlateArt.AuroraDanArt()),
        /// </code>
        /// </summary>
        private static readonly Entry[] _granted =
        {
        };

        private static readonly List<Entry> _extra = new List<Entry>();
        private static Dictionary<string, Entry> _byDefinition;
        private static Dictionary<string, Entry> _byFace;

        internal static IReadOnlyList<Entry> Granted => _granted;

        /// <summary>The face id of <paramref name="definition"/>'s special plate; null when it has none.</summary>
        internal static string FaceOf(DanDefinition definition)
        {
            Load();
            return definition != null && _byDefinition.TryGetValue(definition.Id, out Entry entry) ? PREFIX + entry.Face : null;
        }

        /// <summary>A fresh drawing of <paramref name="faceId"/>; null when it is no special dan plate.</summary>
        internal static SpecialPlateArt Create(string faceId)
        {
            if (faceId == null || !faceId.StartsWith(PREFIX, StringComparison.Ordinal)) return null;
            Load();
            return _byFace.TryGetValue(faceId.Substring(PREFIX.Length), out Entry entry) ? entry.Art() : null;
        }

        /// <summary>Adds a plate for a test; <see cref="ResetForTests"/> takes it away again.</summary>
        internal static void RegisterForTests(Entry entry)
        {
            _extra.Add(entry);
            _byDefinition = null;
        }

        internal static void ResetForTests()
        {
            _extra.Clear();
            _byDefinition = null;
        }

        private static void Load()
        {
            if (_byDefinition != null) return;
            var byDefinition = new Dictionary<string, Entry>(StringComparer.Ordinal);
            var byFace = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (Entry entry in Concat())
            {
                try
                {
                    byDefinition[DanDefinition.Parse(entry.ShareText).Id] = entry;
                    byFace[entry.Face] = entry;
                }
                catch (FormatException e)
                {
                    Debug.LogError("[Dan] The special plate " + entry.Face + " names a 段位 that does not parse: " + e.Message);
                }
            }

            _byFace = byFace;
            _byDefinition = byDefinition;
        }

        private static IEnumerable<Entry> Concat()
        {
            foreach (Entry entry in _granted) yield return entry;
            foreach (Entry entry in _extra) yield return entry;
        }
    }
}
