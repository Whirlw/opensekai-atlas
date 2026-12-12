using System.Collections.Generic;
using OpenSekai.Shared.Localization;

namespace OpenSekai.App.UI
{
    /// <summary>Punctuation that differs between languages, for text the pages put together.</summary>
    internal static class UiText
    {
        /// <summary>Items in a running list: "音符皮肤、音效" in Chinese, "Note skin, Sounds" in English.</summary>
        // L10N: Goes between the items of a list, as in "Note skin, Sounds, Lane".
        internal static string List(IEnumerable<string> items) => string.Join(L.T("、"), items);

        /// <summary>A name set off in quotes: 「万键之路」 in Chinese.</summary>
        // L10N: Sets off a name (an achievement, a preset, a song) within a line.
        internal static string Quoted(string name) => L.T("「{0}」", name);
    }
}
