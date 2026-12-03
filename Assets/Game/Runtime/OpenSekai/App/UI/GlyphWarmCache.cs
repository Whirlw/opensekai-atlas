using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The characters each page font had to add while the game ran, kept between launches so the
    /// next one can add them all before the home is drawn. A glyph added later costs a long frame
    /// every time, however few there are.
    /// </summary>
    internal static class GlyphWarmCache
    {
        /// <summary>Medium, bold and condensed, in that order.</summary>
        internal const int FONT_COUNT = 3;

        /// <summary>Per font. Past it the oldest go, so a long browse of other people's titles cannot grow start-up without end.</summary>
        internal const int MAX_GLYPHS = 512;

        private const string HEADER = "glyphs 1";

        /// <summary>One string per font; empty ones when the file is missing or unreadable.</summary>
        internal static string[] Read(string path)
        {
            var glyphs = new string[FONT_COUNT];
            for (int i = 0; i < FONT_COUNT; i++) glyphs[i] = string.Empty;
            if (string.IsNullOrEmpty(path)) return glyphs;

            try
            {
                if (!File.Exists(path)) return glyphs;
                string[] lines = File.ReadAllLines(path);
                if (lines.Length == 0 || lines[0] != HEADER) return glyphs;
                for (int i = 0; i < FONT_COUNT && i + 1 < lines.Length; i++)
                {
                    glyphs[i] = Newest(ParseLine(lines[i + 1]), MAX_GLYPHS);
                }
            }
            catch (Exception)
            {
                // Only a cache: without it the fonts fill up the way they did before it existed. Whatever
                // made it unreadable is dropped with it, so a damaged file cannot fail every start (R-I10).
                for (int i = 0; i < FONT_COUNT; i++) glyphs[i] = string.Empty;
                try { File.Delete(path); }
                catch (Exception) { }
            }

            return glyphs;
        }

        internal static void Write(string path, IReadOnlyList<string> glyphs)
        {
            var text = new StringBuilder(HEADER).Append('\n');
            for (int i = 0; i < FONT_COUNT; i++)
            {
                string line = i < glyphs.Count ? glyphs[i] ?? string.Empty : string.Empty;
                for (int c = 0; c < line.Length; c++)
                {
                    int codePoint = char.ConvertToUtf32(line, c);
                    if (char.IsHighSurrogate(line[c])) c++;
                    text.Append(codePoint.ToString("X", CultureInfo.InvariantCulture)).Append(' ');
                }

                text.Append('\n');
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, text.ToString());
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }

        /// <summary>
        /// What to keep after a session: the characters kept before that this session did not show
        /// again, then the ones it did, trimmed to the newest <paramref name="max"/>.
        /// </summary>
        internal static string Merge(string kept, string current, int max)
        {
            var seen = new HashSet<int>();
            foreach (int codePoint in CodePoints(current)) seen.Add(codePoint);
            var merged = new StringBuilder();
            foreach (int codePoint in CodePoints(kept))
            {
                if (seen.Add(codePoint)) merged.Append(char.ConvertFromUtf32(codePoint));
            }

            return Newest(merged.Append(current).ToString(), max);
        }

        /// <summary>The last <paramref name="max"/> distinct printable characters, in order.</summary>
        internal static string Newest(string glyphs, int max)
        {
            var distinct = new List<int>();
            var seen = new HashSet<int>();
            foreach (int codePoint in CodePoints(glyphs))
            {
                if (codePoint > ' ' && seen.Add(codePoint)) distinct.Add(codePoint);
            }

            var newest = new StringBuilder();
            for (int i = Math.Max(0, distinct.Count - max); i < distinct.Count; i++)
            {
                newest.Append(char.ConvertFromUtf32(distinct[i]));
            }

            return newest.ToString();
        }

        private static string ParseLine(string line)
        {
            var text = new StringBuilder();
            foreach (string token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codePoint)
                    // A hex token like FFFFFFFF parses as a negative number.
                    && codePoint >= 0 && codePoint <= 0x10FFFF && (codePoint < 0xD800 || codePoint > 0xDFFF))
                {
                    text.Append(char.ConvertFromUtf32(codePoint));
                }
            }

            return text.ToString();
        }

        /// <summary>Code points of <paramref name="text"/>; a lone surrogate is skipped.</summary>
        private static IEnumerable<int> CodePoints(string text)
        {
            if (text == null) yield break;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    yield return char.ConvertToUtf32(c, text[++i]);
                }
                else if (!char.IsSurrogate(c))
                {
                    yield return c;
                }
            }
        }
    }
}
