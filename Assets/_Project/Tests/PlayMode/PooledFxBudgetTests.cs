using System.Collections;
using ModernDrone.Core;
using ModernDrone.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ModernDrone.Tests
{
    /// <summary>
    /// A pooled recipe effect re-spawned at a different effects quality must carry the particle budget of the quality now in
    /// force, not the one it was built with: SimpleVfx.Play runs ApplyBudgets on every spawn. Goes through the runtime entry
    /// (SimpleVfx.Play, which takes the instance from FxPool), not SimpleVfx.Build.
    /// </summary>
    public class PooledFxBudgetTests
    {
        // Layer budget authored in the recipe. Quality 3 keeps all of it; quality 1 keeps 35 % (SimpleVfx.cs:882, abstract).
        const int Authored = 100;
        const int BudgetAtLowQuality = 35;
        // Burst size: above the quality-1 budget, below the quality-3 one, so the cap is visible in the live count.
        const int BurstCount = 40;

        [UnityTest]
        public IEnumerator ReusedPooledInstance_CarriesTheBudgetOfTheQualityNowInForce()
        {
            int savedQuality = FxRecipe.Quality;
            var recipe = ScriptableObject.CreateInstance<FxRecipe>();
            recipe.name = "BudgetProbe";
            recipe.layers = new[]
            {
                new FxLayer { kind = FxLayerKind.Smoke, maxParticles = Authored, count = BurstCount, lifetime = 3f },
            };
            FxEffect first = null;
            try
            {
                // 1. Spawn at the top quality through the runtime entry, from the pool, and let it play.
                FxRecipe.Quality = 3;
                first = SimpleVfx.Play(recipe, Vector3.zero, Quaternion.identity);
                Assert.IsNotNull(first);
                Assert.AreEqual(1, FxPool.LiveCount(first.Key), "the first spawn is a live pool instance");
                for (int i = 0; i < 5; i++) yield return null;
                Assert.AreEqual(Authored, OnlySystem(first).main.maxParticles, "built at the top quality: full budget");

                // 2. Return it, change the quality, spawn the same recipe again: the pooled instance is reused.
                first.Release();
                Assert.AreEqual(0, FxPool.LiveCount(first.Key), "released back to the pool");
                FxRecipe.Quality = 1;
                var second = SimpleVfx.Play(recipe, Vector3.zero, Quaternion.identity);
                Assert.AreSame(first, second, "the same pooled instance is handed out again");
                for (int i = 0; i < 5; i++) yield return null;

                // 3. The reused instance's system must carry the budget of the new quality, not the one it was built with.
                var system = OnlySystem(second);
                Assert.AreEqual(BudgetAtLowQuality, system.main.maxParticles,
                    "reused instance still has the budget it was built with (ApplyBudgets did not run or did not stick)");

                // The budget also has to cap the live particles of the playing system. Expect at most 35 alive out of the
                // 40-particle burst; if maxParticles only took effect at Play, all 40 would be alive. Some particles must
                // have emitted, otherwise this check says nothing.
                Assert.Greater(system.particleCount, 0, "the burst did not emit: the live cap was not tested");
                Assert.LessOrEqual(system.particleCount, BudgetAtLowQuality,
                    "the playing system holds more particles than the new budget: maxParticles does not take effect on a playing system");
            }
            finally
            {
                FxRecipe.Quality = savedQuality;
                if (first != null) Object.Destroy(first.gameObject);
                Object.DestroyImmediate(recipe);
            }
        }

        /// <summary>The recipe has one layer, so the effect has exactly one particle system.</summary>
        static ParticleSystem OnlySystem(FxEffect fx)
        {
            var systems = fx.GetComponentsInChildren<ParticleSystem>(true);
            Assert.AreEqual(1, systems.Length, "one particle system per layer");
            return systems[0];
        }
    }
}
