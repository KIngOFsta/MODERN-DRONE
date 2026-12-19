using ModernDrone.Vehicles;
using NUnit.Framework;
using UnityEngine;

namespace ModernDrone.Tests
{
    /// <summary>Ground bursts grow with the blast within their budget; scorch marks age and dim instead of popping.</summary>
    public class GroundFxTests
    {
        [Test]
        public void GroundBurstAtTheAuthoredSizeIsAsAuthored()
        {
            Assert.AreEqual(70, SimpleVfx.GroundBurstCount(70, 1f, 1000));
            Assert.AreEqual(0, SimpleVfx.GroundBurstCount(0, 3f, 1000), "a layer without a burst stays without one");
        }

        [Test]
        public void BiggerGroundBlastsThrowMoreClodsAndSmallerOnesFewer()
        {
            Assert.Less(SimpleVfx.GroundBurstCount(70, 0.5f, 1000), 70);
            Assert.Greater(SimpleVfx.GroundBurstCount(70, 2f, 1000), 70);
            Assert.AreEqual(Mathf.RoundToInt(70f * Mathf.Pow(2f, SimpleVfx.GroundCountExponent)), SimpleVfx.GroundBurstCount(70, 2f, 1000));
        }

        [Test]
        public void GroundBurstGrowsSubLinearlyWithTheCharge()
        {
            // Scale is the cube root of the charge: 8 times the charge is scale 2. The clods must not follow the charge linearly.
            int one = SimpleVfx.GroundBurstCount(70, 1f, 100000), eight = SimpleVfx.GroundBurstCount(70, 2f, 100000);
            Assert.Greater(eight, one);
            Assert.Less(eight, one * 8);
        }

        [Test]
        public void GroundBurstNeverExceedsItsBudgetOrDropsBelowOne()
        {
            Assert.AreEqual(90, SimpleVfx.GroundBurstCount(70, 4f, 90), "the layer's budget is the ceiling");
            Assert.AreEqual(1, SimpleVfx.GroundBurstCount(70, 0f, 90), "a zero scale still throws one clod");
            for (float s = 0.05f; s <= 10f; s += 0.05f)
                Assert.That(SimpleVfx.GroundBurstCount(70, s, 90), Is.InRange(1, 90), "scale " + s);
        }

        [Test]
        public void FreshScorchMarkIsFullyOpaque()
        {
            Assert.AreEqual(1f, GroundMarks.Opacity(0f));
            Assert.AreEqual(1f, GroundMarks.Opacity(GroundMarks.Hold), 1e-6f);
        }

        [Test]
        public void ScorchMarkDimsToNothingAndStaysThere()
        {
            Assert.AreEqual(0f, GroundMarks.Opacity(GroundMarks.Life), 1e-6f);
            Assert.AreEqual(0f, GroundMarks.Opacity(GroundMarks.Life * 2f));
            Assert.Less(GroundMarks.Opacity(GroundMarks.Hold + (GroundMarks.Life - GroundMarks.Hold) * 0.5f), 1f);
        }

        [Test]
        public void ScorchMarkFadesWithoutJumps()
        {
            // Sampled every half second: never brighter than before, never a step that reads as a pop.
            float prev = 1f;
            for (float t = 0f; t <= GroundMarks.Life + 5f; t += 0.5f)
            {
                float o = GroundMarks.Opacity(t);
                Assert.That(o, Is.InRange(0f, 1f));
                Assert.LessOrEqual(o, prev + 1e-6f, "at " + t + " s");
                Assert.LessOrEqual(prev - o, 0.05f, "at " + t + " s");
                prev = o;
            }
        }
    }
}
