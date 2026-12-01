using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenSekai.Infrastructure.Sonolus;
using UnityEngine;

namespace OpenSekai.Infrastructure.Packages
{
    /// <summary>
    /// Sonolus levels the project ranks on top of the publishers' own rules, each approved through a
    /// 「申请 Ranked」 issue. The list ships with the app (<c>Resources/Ranked/community-ranked.json</c>),
    /// so it changes with a release. An entry names one version of a level: it counts only while the
    /// server still serves the same chart data at the same rating, so a replaced chart drops out.
    /// </summary>
    internal static class CommunityRanks
    {
        internal const string RESOURCE = "Ranked/community-ranked";

        internal sealed class Entry
        {
            internal Entry(SonolusServerAddress server, string level, string dataHash, int rating)
            {
                Server = server;
                Level = level;
                DataHash = dataHash;
                Rating = rating;
            }

            internal SonolusServerAddress Server { get; }
            internal string Level { get; }
            internal string DataHash { get; }
            internal int Rating { get; }
        }

        private static Dictionary<string, Entry> _entries;

        internal static Entry Find(SonolusServerAddress server, string level) =>
            server != null && level != null && Entries.TryGetValue(KeyOf(server, level), out var entry) ? entry : null;

        /// <summary>True when the list names this level at exactly this chart data and rating.</summary>
        internal static bool Approves(SonolusServerAddress server, SonolusLevel level)
        {
            var entry = Find(server, level?.Name);
            return entry != null && level.Rating > 0 && entry.Rating == (int)Math.Round(level.Rating)
                && string.Equals(entry.DataHash, level.Data?.Hash, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Reads a list in the shipped format; entries that do not parse are skipped with a warning.</summary>
        internal static Dictionary<string, Entry> Parse(string json)
        {
            var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(json)) return entries;
            JToken root;
            try { root = JToken.Parse(json); }
            catch (JsonException e)
            {
                Debug.LogWarning("[Ranked] The community list does not parse: " + e.Message);
                return entries;
            }

            if (root["levels"] is not JArray levels) return entries;
            foreach (JToken item in levels)
            {
                string link = (string)item["link"];
                string hash = (string)item["dataHash"];
                int rating = item["rating"]?.Type == JTokenType.Integer ? (int)item["rating"] : 0;
                if (!SonolusServerAddress.TryParse(link, out var server, out string level, out _) || string.IsNullOrEmpty(level)
                    || string.IsNullOrWhiteSpace(hash) || rating <= 0)
                {
                    Debug.LogWarning("[Ranked] Skipped a community list entry: " + link);
                    continue;
                }

                entries[KeyOf(server, level)] = new Entry(server, level, hash.Trim(), rating);
            }

            return entries;
        }

        /// <summary>Uses <paramref name="json"/> in place of the shipped list, for tests; null goes back to the shipped one.</summary>
        internal static void Replace(string json) => _entries = json == null ? null : Parse(json);

        private static Dictionary<string, Entry> Entries => _entries ??= Parse(Resources.Load<TextAsset>(RESOURCE)?.text);

        private static string KeyOf(SonolusServerAddress server, string level) => server.Key + "\n" + level;
    }
}
