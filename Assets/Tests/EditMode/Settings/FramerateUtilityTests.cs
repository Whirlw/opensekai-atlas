using CP;
using NUnit.Framework;

namespace OpenSekai.Tests.EditMode.Settings
{
    /// <summary>
    /// The settings dropdown lists FramerateUtility.SupportedLimits verbatim, so the list itself is
    /// the contract: which caps exist, their order on screen, and that a saved cap survives loading.
    /// </summary>
    public class FramerateUtilityTests
    {
        [TestCase(90)]
        [TestCase(120)]
        [TestCase(240)]
        public void SupportedCapIsKeptAndLabelledInFps(int limit)
        {
            Assert.That(FramerateUtility.SanitizeLimit(limit), Is.EqualTo(limit));
            Assert.That(FramerateUtility.GetLimitLabel(limit), Is.EqualTo(limit + " FPS"));
        }

        [Test]
        public void UnsupportedCapFallsBackToFollowingTheDisplay()
        {
            Assert.That(FramerateUtility.SanitizeLimit(75), Is.EqualTo(FramerateUtility.FOLLOW_DISPLAY));
        }

        [Test]
        public void DropdownStartsWithFollowDisplayThenListsCapsInAscendingOrder()
        {
            int[] limits = FramerateUtility.SupportedLimits;
            Assert.That(limits[0], Is.EqualTo(FramerateUtility.FOLLOW_DISPLAY));
            for (int i = 2; i < limits.Length; i++)
            {
                Assert.That(limits[i], Is.GreaterThan(limits[i - 1]), $"cap at index {i}");
            }
        }
    }
}
