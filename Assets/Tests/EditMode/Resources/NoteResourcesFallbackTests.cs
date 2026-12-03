using NUnit.Framework;
using Sekai;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.ResourceLoading
{
    /// <summary>
    /// Note prefabs are served from <c>Resources</c> before any bundle, because a stale note bundle is
    /// far more expensive than the megabytes it saves. The lookup has to survive the flat bundle names
    /// ("FlickNote", "longNoteLine.png") against the on-disk layout, so these pin the two pieces that
    /// make that work: the extension strip and the sub-folder candidates.
    /// </summary>
    public class NoteResourcesFallbackTests
    {
        private const string NOTE_BUNDLE = "live/note/custom01";

        [Test]
        public void ANotePrefabIsServedFromResources()
        {
            GameObject prefab = AssetBundleUtility.LoadAsset<GameObject>(NOTE_BUNDLE, "FlickNote");

            Assert.That(prefab, Is.Not.Null, "live/note/custom01/FlickNote.prefab");
        }

        /// <summary>Bundle callers pass the old names with an extension; Resources paths must not.</summary>
        [Test]
        public void TheExtensionIsStrippedBeforeTheLookup()
        {
            GameObject prefab = AssetBundleUtility.LoadAsset<GameObject>(NOTE_BUNDLE, "FlickNote.prefab");

            Assert.That(prefab, Is.Not.Null);
        }

        /// <summary>
        /// Only the note bundle is served from Resources. Any other bundle name must not accidentally
        /// resolve through this path, or a stale asset could shadow the real bundle.
        /// </summary>
        [Test]
        public void OtherBundlesAreNotServedFromResources()
        {
            GameObject prefab = AssetBundleUtility.LoadAsset<GameObject>("live/note/__none__", "FlickNote");

            Assert.That(prefab, Is.Null);
        }
    }
}
