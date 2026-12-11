using UnityEngine;

namespace OpenSekai.Shared.Localization
{
    /// <summary>
    /// Puts <see cref="L"/> into the player's language: the saved choice, else the system's. The translations
    /// are the PO files under Resources/Localization, one per language, named <c>&lt;code&gt;.po.txt</c>: Unity 6
    /// imports a plain <c>.po</c> with its own editor-localization importer, but a <c>.txt</c> as a TextAsset.
    /// </summary>
    public static class LocalizationStartup
    {
        private const string RESOURCE_FOLDER = "Localization/";

        private static bool _logging;

        /// <summary>True in the editor and in development builds, where the pseudo-language is offered.</summary>
        public static bool Development => Debug.isDebugBuild;

        /// <summary>
        /// Loads the language for <paramref name="savedLanguage"/> (null follows the system) unless it is the one
        /// in use already, and returns it.
        /// </summary>
        public static LanguageInfo Apply(string savedLanguage)
        {
            if (!_logging)
            {
                _logging = true;
                L.Warned += message => Debug.LogWarning("[Localization] " + message);
            }

            LanguageInfo language = Resolve(savedLanguage);
            if (language != L.Language) L.Load(language, Read);
            return language;
        }

        /// <summary>The language <paramref name="savedLanguage"/> leads to on this device, without loading it.</summary>
        public static LanguageInfo Resolve(string savedLanguage) =>
            Languages.Resolve(savedLanguage, Application.systemLanguage.ToString(), Development);

        private static string Read(string code)
        {
            TextAsset asset = Resources.Load<TextAsset>(RESOURCE_FOLDER + code + ".po");
            return asset != null ? asset.text : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode()
        {
            // Play mode can start without a domain reload; begin each run in the source language as a player would.
            L.Reset();
        }
    }
}
