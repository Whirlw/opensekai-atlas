using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Graphics
{
    public class RendererSettingsTests
    {
        private static SerializedObject Load(string name)
        {
            string path = "Assets/Graphics/Rendering/" + name + ".asset";
            var objects = AssetDatabase.LoadAllAssetsAtPath(path);
            var asset = objects.OfType<ScriptableObject>().SingleOrDefault();
            Assert.That(asset, Is.Not.Null, path + " contents: " +
                string.Join(", ", objects.Select(item => item == null ? "missing" : item.GetType().FullName)));
            return new SerializedObject(asset);
        }

        [Test]
        public void LibraryRendererLoadsMasksAndPassOrder()
        {
            using var asset = Load("ScreenLayerUI_0");
            Assert.That(asset.FindProperty("blurSettings.blurLayerMask").intValue, Is.EqualTo(64));
            Assert.That(asset.FindProperty("blurSettings.uiLayerMask").intValue, Is.EqualTo(32));
            Assert.That(asset.FindProperty("passSettings.eventDrawBlurUI").intValue, Is.EqualTo(300));
            Assert.That(asset.FindProperty("passSettings.eventBlur").intValue, Is.EqualTo(500));
            Assert.That(asset.FindProperty("passSettings.eventDrawUI").intValue, Is.EqualTo(600));
            Assert.That(asset.FindProperty("areaCameraSettings.eventDrawUI").intValue, Is.EqualTo(450));
            Assert.That(asset.FindProperty("areaCameraSettings.eventCopyScreenToCapture").intValue, Is.EqualTo(500));
        }

        [Test]
        public void SceneRendererLoadsEyelashPassAndOutlineCurve()
        {
            using var draw = Load("Eyelash_1");
            var tags = draw.FindProperty("settings.shaderTagTypes");
            Assert.That(tags.arraySize, Is.EqualTo(1));
            Assert.That(tags.GetArrayElementAtIndex(0).intValue, Is.EqualTo(8));
            Assert.That(draw.FindProperty("settings.passEvent").intValue, Is.EqualTo(450));
            using var outline = Load("SekaiCharacterOutlineFeature_3");
            var curve = outline.FindProperty("settings.fovCurve").animationCurveValue;
            Assert.That(curve.keys[0].value, Is.EqualTo(27.812466f).Within(0.0001f));
        }

        [Test]
        public void RenderersUseAutoIntermediateTextureAndDropUnusedFeatures()
        {
            using var sceneRenderer = Load("SceneSekaiRenderer");
            Assert.That(sceneRenderer.FindProperty("m_IntermediateTextureMode").intValue, Is.EqualTo(0));
            Assert.That(sceneRenderer.FindProperty("m_RendererFeatures").arraySize, Is.EqualTo(0));

            using var uiRenderer = Load("SekaiRendererUI");
            Assert.That(uiRenderer.FindProperty("m_IntermediateTextureMode").intValue, Is.EqualTo(0));
            var uiFeatures = uiRenderer.FindProperty("m_RendererFeatures");
            Assert.That(uiFeatures.arraySize, Is.EqualTo(1));
            Assert.That(uiFeatures.GetArrayElementAtIndex(0).objectReferenceValue?.name, Is.EqualTo("ScreenLayerUI"));
        }

        [Test]
        public void PipelineAssetDisablesUnusedLightingAndPostFeatures()
        {
            using var pipeline = Load("UniversalRenderPipelineAsset");
            Assert.That(pipeline.FindProperty("m_SupportsHDR").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_MSAA").intValue, Is.EqualTo(1));
            Assert.That(pipeline.FindProperty("m_MainLightShadowsSupported").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_AnyShadowsSupported").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_SupportsLightCookies").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_SupportDataDrivenLensFlare").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_SupportScreenSpaceLensFlare").boolValue, Is.False);
            Assert.That(pipeline.FindProperty("m_EnableLODCrossFade").boolValue, Is.False);
        }
    }
}
