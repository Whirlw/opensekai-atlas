using NUnit.Framework;
using OpenSekai.Shared.Localization;
using Sekai;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Localization
{
    /// <summary>
    /// The PO files shipped under Resources/Localization import as text, parse cleanly and carry the plural
    /// rule the language table uses; the loader and the legacy wording keys read through <see cref="L"/>.
    /// </summary>
    public class LocalizationFilesTests
    {
        [TearDown]
        public void TearDown() => L.Reset();

        [Test]
        public void EveryTranslatedLanguageHasAFileThatParsesCleanly()
        {
            foreach (LanguageInfo language in Languages.All)
            {
                if (language.Tier == LanguageTier.Source || language.Tier == LanguageTier.Pseudo) continue;
                var asset = Resources.Load<TextAsset>("Localization/" + language.Code + ".po");
                Assert.That(asset, Is.Not.Null, language.Code + ".po.txt did not import as a TextAsset");
                PoCatalog catalog = PoCatalog.Parse(asset.text);
                Assert.That(catalog.Errors, Is.Empty, language.Code);
                StringAssert.Contains("\"Plural-Forms: " + language.PluralFormsHeader + "\\n\"", asset.text, language.Code);
                StringAssert.Contains("\"Language: " + language.Code.Replace('-', '_') + "\\n\"", asset.text, language.Code);
            }
        }

        [Test]
        public void TheLoaderSwitchesToTheSavedLanguageWhenItIsOffered()
        {
            Assert.That(LocalizationStartup.Development, Is.True, "the editor counts as a development build");
            Assert.That(LocalizationStartup.Apply(Languages.PSEUDO).Code, Is.EqualTo(Languages.PSEUDO));
            Assert.That(L.T("设置"), Does.StartWith("[设置 "));

            // A language that is not offered yet leads back to the source language.
            Assert.That(LocalizationStartup.Apply("ja").Tier, Is.EqualTo(LanguageTier.Source));
            Assert.That(L.T("设置"), Is.EqualTo("设置"));
        }

        [Test]
        public void LegacyWordingKeysReadThroughL()
        {
            Assert.That(WordingManager.Get("WORD_CANCEL"), Is.EqualTo("取消"));
            Assert.That(WordingManager.Get("MSG_PAUSE_LIVE_RETRY"), Is.EqualTo("要从头重新开始这一局吗？"));
            Assert.That(WordingManager.Get("WORD_INSTRUMENTLE_VERSION_NAMES"), Is.EqualTo("-"));
            Assert.That(WordingManager.Get("MSG_NOT_A_KEY"), Is.Empty);
            Assert.That(WordingManager.Get(null), Is.Empty);

            L.Load(Languages.Find(Languages.PSEUDO), _ => null);
            Assert.That(WordingManager.Get("WORD_CANCEL"), Does.StartWith("[取消 "));
        }
    }
}
