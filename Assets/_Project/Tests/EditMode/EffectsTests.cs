using System.Collections.Generic;
using ModernDrone.Core;
using ModernDrone.Vehicles;
using NUnit.Framework;
using UnityEngine;

namespace ModernDrone.Tests
{
    public class EffectsTests
    {
        static VentPicker.Vent V(Vector3 p, float area, bool open, VentKind kind = VentKind.Hatch) =>
            new VentPicker.Vent { position = p, normal = Vector3.up, area = area, open = open, kind = kind };

        [Test]
        public void FlamesLeaveThroughTheNearestOpenHatch()
        {
            var vents = new List<VentPicker.Vent>
            {
                V(new Vector3(0.6f, 2f, 0f), 0.3f, true),   // commander's hatch, open
                V(new Vector3(-0.5f, 2f, 0f), 0.3f, false),  // gunner's hatch, shut
                V(new Vector3(0f, 1.4f, -2f), 0.8f, true, VentKind.Grille),
            };
            int i = VentPicker.Nearest(new Vector3(0.4f, 1.2f, 0.2f), vents);
            Assert.AreEqual(0, i);
        }

        [Test]
        public void ShutOpeningsAndSeamsNeverCarryFlames()
        {
            var vents = new List<VentPicker.Vent>
            {
                V(new Vector3(0f, 2f, 0f), 0.3f, false),
                V(new Vector3(0f, 2.1f, 0f), 0.05f, false, VentKind.Seam),
            };
            var shares = new List<(int, float)>();
            VentPicker.Share(Vector3.up, vents, shares);
            Assert.IsEmpty(shares);
            Assert.AreEqual(-1, VentPicker.Nearest(Vector3.up, vents));
            // ... but smoke seeps out of the seam.
            Assert.AreEqual(1, VentPicker.Seep(Vector3.up, vents));
        }

        [Test]
        public void FlamesAreSharedByAreaAndNearness()
        {
            var vents = new List<VentPicker.Vent>
            {
                V(new Vector3(0f, 2f, 0f), 3f, true, VentKind.TurretRing), // big and close
                V(new Vector3(0.6f, 2f, 0f), 0.3f, true),
                V(new Vector3(0f, 1.2f, 2.5f), 0.01f, true, VentKind.Hole), // tiny and far: dropped
            };
            var shares = new List<(int index, float share)>();
            VentPicker.Share(new Vector3(0f, 1.2f, 0f), vents, shares);
            Assert.AreEqual(0, shares[0].index);
            Assert.Greater(shares[0].share, 0.7f);
            float sum = 0f;
            foreach (var s in shares) sum += s.share;
            Assert.AreEqual(1f, sum, 1e-4f);
            Assert.IsFalse(shares.Exists(s => s.index == 2));
        }

        [Test]
        public void PropellantPressureBlowsOnlyNearbyShutHatches()
        {
            var vents = new List<VentPicker.Vent>
            {
                V(new Vector3(0.6f, 2f, 0f), 0.3f, false),
                V(new Vector3(0f, 1.4f, 2.1f), 0.2f, false),
                V(new Vector3(0f, 1.4f, 6f), 0.2f, false),             // out of reach
                V(new Vector3(-0.5f, 2f, 0f), 0.3f, true),             // already open
                V(new Vector3(0f, 1.4f, -2f), 0.8f, false, VentKind.Seam),
            };
            var blown = new List<int>();
            VentPicker.Blown(new Vector3(0f, 1f, 0.5f), vents, blown);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, blown);
        }

        [Test]
        public void SoundArrivesAtTheSpeedOfSoundAndLosesItsHighs()
        {
            Assert.AreEqual(1f, SoundPropagation.Delay(343f), 1e-4f);
            Assert.AreEqual(350f / 343f, SoundPropagation.Delay(350f), 1e-4f);
            Assert.AreEqual(0f, SoundPropagation.Delay(-5f));
            Assert.AreEqual(22000f, SoundPropagation.Cutoff(0f), 1f);
            Assert.Less(SoundPropagation.Cutoff(1000f), 2500f);
            Assert.Greater(SoundPropagation.Cutoff(1000f), 1500f);
            Assert.AreEqual(700f, SoundPropagation.Cutoff(10000f), 1f);
        }

        [Test]
        public void FarBlastsAreMostlyTheBoom()
        {
            Assert.AreEqual(0f, SoundPropagation.FarMix(20f, 1f), 1e-4f);
            Assert.AreEqual(1f, SoundPropagation.FarMix(400f, 1f), 1e-4f);
            // A bigger charge keeps its crack further out.
            Assert.Less(SoundPropagation.FarMix(150f, 8f), SoundPropagation.FarMix(150f, 1f));
        }

        [Test]
        public void EchoComesAfterTheDirectSound()
        {
            float d = 350f, reflector = 200f;
            float extra = SoundPropagation.EchoDelay(d, reflector);
            Assert.Greater(extra, 0f);
            Assert.AreEqual((Mathf.Sqrt(d * d + 4f * reflector * reflector) - d) / 343f, extra, 1e-4f);
        }

        [Test]
        public void BlastFrontReachesTreesInOrderAndFades()
        {
            Assert.Less(Shockwaves.Arrival(10f), Shockwaves.Arrival(40f));
            Assert.AreEqual(36f / 360f, Shockwaves.Arrival(36f), 1e-4f);
            Assert.AreEqual(0f, Shockwaves.Push(1f, 10f, -0.01f));         // not there yet
            Assert.Greater(Shockwaves.Push(1f, 10f, 0.05f), 0f);           // shoved away
            Assert.Greater(Shockwaves.Push(1f, 5f, 0.05f), Shockwaves.Push(1f, 30f, 0.05f));
            Assert.AreEqual(0f, Shockwaves.Push(1f, 10f, Shockwaves.Ring + 0.1f));
        }

        /// <summary>Seconds a target 50 m straight behind a fresh cloud stays hidden (0.1 s steps).</summary>
        static float HiddenFor(SmokeVolumes.Kind kind, bool thermal)
        {
            SmokeVolumes.Clear();
            var cloud = new Vector3(0f, 2f, 0f);
            SmokeVolumes.Add(SmokeVolumes.Cloud(kind, cloud, 1f, 0f, Vector3.zero));
            var eye = new Vector3(0f, 2f, -60f);
            float hidden = 0f;
            for (float t = 0f; t < 60f; t += 0.1f)
            {
                // Aim at where the cloud is (it rises): the worst case for the observer.
                var target = SmokeVolumes.Volumes[0].CentreAt(t) + new Vector3(0f, 0f, 50f);
                if (!SmokeVolumes.Visible(eye, target, thermal, t)) hidden = t;
            }
            SmokeVolumes.Clear();
            return hidden;
        }

        [Test]
        public void AirBurstHidesForAboutTwoSeconds()
        {
            float t = HiddenFor(SmokeVolumes.Kind.AirBurst, false);
            Assert.That(t, Is.InRange(1f, 3f));
            Assert.AreEqual(0f, HiddenFor(SmokeVolumes.Kind.AirBurst, true), 1e-4f, "soot barely stops a thermal sight");
        }

        [Test]
        public void GroundBurstHidesForSecondsThenHangsAsHaze()
        {
            float t = HiddenFor(SmokeVolumes.Kind.GroundBurst, false);
            Assert.That(t, Is.InRange(3f, 6f));
            Assert.Less(HiddenFor(SmokeVolumes.Kind.GroundBurst, true), t, "dust hinders a thermal sight less than the eye");
            // Thin haze still dims the view after 15 s, but is gone within a minute.
            var v = SmokeVolumes.Cloud(SmokeVolumes.Kind.GroundBurst, Vector3.zero, 1f, 0f, Vector3.zero);
            Assert.Greater(v.DensityAt(15f), 0f);
            Assert.AreEqual(0f, v.DensityAt(61f));
        }

        [Test]
        public void EraPuffIsGoneInAboutASecond()
        {
            Assert.That(HiddenFor(SmokeVolumes.Kind.Era, false), Is.LessThanOrEqualTo(1.2f));
        }

        [Test]
        public void BiggerChargesMakeBiggerClouds()
        {
            var small = SmokeVolumes.Cloud(SmokeVolumes.Kind.GroundBurst, Vector3.zero, 1f, 0f, Vector3.zero);
            var big = SmokeVolumes.Cloud(SmokeVolumes.Kind.GroundBurst, Vector3.zero, 8f, 0f, Vector3.zero);
            Assert.AreEqual(2f, big.radius / small.radius, 1e-3f); // cube root of the charge
        }

        [Test]
        public void SmokeIsBlownDownwind()
        {
            var v = SmokeVolumes.Cloud(SmokeVolumes.Kind.AirBurst, Vector3.zero, 1f, 0f, new Vector3(4f, 0f, 0f));
            Assert.Greater(v.CentreAt(5f).x, 10f);
        }

        [Test]
        public void FlashDazzlesThermalSightsForOneToThreeSeconds()
        {
            SmokeVolumes.Clear();
            try
            {
                var eye = new Vector3(0f, 2f, -200f);
                var target = new Vector3(3f, 2f, 0f); // just beside the burst
                SmokeVolumes.AddFlash(Vector3.zero, 1f, 0f);
                Assert.IsFalse(SmokeVolumes.Visible(eye, target, true, 0.5f));
                Assert.IsTrue(SmokeVolumes.Visible(eye, target, false, 0.5f), "day optics are not whited out");
                Assert.IsTrue(SmokeVolumes.Visible(eye, target, true, 3.1f));
                Assert.IsTrue(SmokeVolumes.Visible(eye, new Vector3(150f, 2f, 0f), true, 0.5f), "looking away from the flash");
            }
            finally { SmokeVolumes.Clear(); }
        }

        [Test]
        public void BurningColumnHidesWhileRefreshed()
        {
            SmokeVolumes.Clear();
            try
            {
                var a = new Vector3(0f, 6f, -50f);
                var b = new Vector3(0f, 6f, 50f);
                Assert.AreEqual(1f, SmokeVolumes.Transmittance(a, b, false, 0f), 1e-5f);
                SmokeVolumes.Set(1, new Vector3(0f, 6f, 0f), 7f, 0.45f, 10f);
                Assert.Less(SmokeVolumes.Transmittance(a, b, false, 1f), SmokeVolumes.SeeThreshold);
                Assert.Greater(SmokeVolumes.Transmittance(a, b, true, 1f), SmokeVolumes.SeeThreshold);
                SmokeVolumes.Prune(11f);
                Assert.AreEqual(0, SmokeVolumes.Volumes.Count);
            }
            finally { SmokeVolumes.Clear(); }
        }

        [Test]
        public void WindIsCalmAtTheGroundAndFullAtTenMetres()
        {
            Assert.AreEqual(0f, Wind.HeightFactor(0.05f));
            Assert.AreEqual(1f, Wind.HeightFactor(10f), 1e-4f);
            Assert.Less(Wind.HeightFactor(2f), 1f);
            Assert.Greater(Wind.HeightFactor(30f), 1f);
        }

        [Test]
        public void FlashPeaksAtOnceAndIsGoneInATenthOfASecond()
        {
            Assert.AreEqual(0f, FxLight.Curve(FxLight.Mode.Flash, -0.01f, 0.12f, 0f));
            Assert.Greater(FxLight.Curve(FxLight.Mode.Flash, 0.005f, 0.12f, 0f), 0.8f);
            Assert.Less(FxLight.Curve(FxLight.Mode.Flash, 0.15f, 0.12f, 0f), 0.05f);
            Assert.AreEqual(0f, FxLight.Curve(FxLight.Mode.Glow, 0.5f, 0.4f, 0f));
        }

        [Test]
        public void CloudListStaysBoundedAndKeepsTheNewest()
        {
            SmokeVolumes.Clear();
            try
            {
                Vector3 last = Vector3.zero;
                for (int i = 0; i < SmokeVolumes.MaxVolumes * 3; i++)
                {
                    last = new Vector3(i, 0f, 0f);
                    SmokeVolumes.Add(SmokeVolumes.Cloud(SmokeVolumes.Kind.GroundBurst, last, 1f, 0f, Vector3.zero), 0f);
                }
                Assert.AreEqual(SmokeVolumes.MaxVolumes, SmokeVolumes.Volumes.Count);
                Assert.AreEqual(last, SmokeVolumes.Volumes[SmokeVolumes.Volumes.Count - 1].centre);
            }
            finally { SmokeVolumes.Clear(); }
        }

        [Test]
        public void FullCloudListDropsTheThinnestCloudNotTheOldest()
        {
            SmokeVolumes.Clear();
            try
            {
                // The oldest cloud is a big, thick ground burst; the rest are thin era puffs.
                SmokeVolumes.Add(SmokeVolumes.Cloud(SmokeVolumes.Kind.GroundBurst, Vector3.zero, 8f, 0f, Vector3.zero), 0f);
                for (int i = 1; i < SmokeVolumes.MaxVolumes; i++)
                    SmokeVolumes.Add(SmokeVolumes.Cloud(SmokeVolumes.Kind.Era, new Vector3(i, 0f, 0f), 0.1f, 0f, Vector3.zero), 0f);
                SmokeVolumes.Add(SmokeVolumes.Cloud(SmokeVolumes.Kind.Era, new Vector3(-1f, 0f, 0f), 0.1f, 0f, Vector3.zero), 0f);
                Assert.AreEqual(SmokeVolumes.MaxVolumes, SmokeVolumes.Volumes.Count);
                Assert.AreEqual(Vector3.zero, SmokeVolumes.Volumes[0].centre, "the thick, old cloud survives");
                // All the puffs weigh the same, so the first of them (the one that started first) is the one that goes.
                Assert.AreEqual(new Vector3(2f, 0f, 0f), SmokeVolumes.Volumes[1].centre);
                Assert.AreEqual(new Vector3(-1f, 0f, 0f), SmokeVolumes.Volumes[SmokeVolumes.Volumes.Count - 1].centre);
            }
            finally { SmokeVolumes.Clear(); }
        }

        [Test]
        public void FireBrightnessStaysInZeroToOneInAnyWind()
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float wind in new[] { -5f, 0f, 3.5f, 10f, 40f })
                for (int seed = 0; seed < 20; seed++)
                    for (float t = 0f; t < 10f; t += 0.01f)
                    {
                        float k = FxLight.Curve(FxLight.Mode.Fire, t, 0f, seed * 7.3f, wind);
                        lo = Mathf.Min(lo, k);
                        hi = Mathf.Max(hi, k);
                    }
            Assert.GreaterOrEqual(lo, 0f);
            Assert.LessOrEqual(hi, 1f);
            Assert.Greater(hi, 0.8f, "the flicker does reach its peak, so the clamp is not hiding a dead signal");
        }

        /// <summary>Times a fire's brightness crosses 0.75 over 20 s (after its 0.6 s ramp), summed over 20 seeds.</summary>
        static int FireCrossings(float windSpeed)
        {
            int crossings = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                bool above = false;
                for (float t = 1f; t < 21f; t += 0.002f)
                {
                    bool now = FxLight.Curve(FxLight.Mode.Fire, t, 0f, seed * 7.3f, windSpeed) > 0.75f;
                    if (t > 1f && now != above) crossings++;
                    above = now;
                }
            }
            return crossings;
        }

        [Test]
        public void StrongerWindMakesTheFireFlickerFaster()
        {
            int still = FireCrossings(0f);
            Assert.Greater(FireCrossings(3.5f), still);
            Assert.Greater(FireCrossings(10f), FireCrossings(3.5f));
            Assert.AreEqual(FireCrossings(10f), FireCrossings(40f), "the speed is capped, so a gale above the cap changes nothing");
        }

        [Test]
        public void PublishedGustinessIsTheGustThatScalesTheWind()
        {
            Vector3 saved = Wind.Mean;
            Wind.Mean = new Vector3(3f, 0f, 4f); // 5 m/s
            try
            {
                for (float t = 0f; t < 120f; t += 0.37f)
                {
                    Wind.Gust gust = Wind.GustAt(t);
                    Assert.That(gust.Normalised, Is.InRange(0f, 1f));
                    Assert.AreEqual(5f * gust.Factor, Wind.At(t).magnitude, 1e-3f, "At is scaled by the gust");
                    Assert.AreEqual(gust.Factor, 1f + Wind.GustAmplitude * (2f * gust.Normalised - 1f), 1e-4f, "normalised maps back to the factor");

                    // The shader global is WindVectorAt, read here without touching Shader or the clock.
                    Vector4 published = Wind.WindVectorAt(t);
                    Vector3 wind = Wind.At(t);
                    Assert.AreEqual(wind.x, published.x, 1e-5f);
                    Assert.AreEqual(wind.y, published.y, 1e-5f);
                    Assert.AreEqual(wind.z, published.z, 1e-5f);
                    Assert.AreEqual(gust.Normalised, published.w, 1e-6f, "w is the normalised gust of the same evaluation");
                }
            }
            finally { Wind.Mean = saved; }
        }

        static FlameRation.Fire Burn(int id, Vector3 at, float heat) =>
            new FlameRation.Fire { id = id, position = at, compartment = -1, heat = heat, serial = id };

        [Test]
        public void TwoFiresNeverPutAFlameOnTheSameOpening()
        {
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 5; i++) vents.Add(V(new Vector3(i * 0.6f, 2f, 0f), 0.3f, true));
            var at = new Vector3(0.6f, 1.2f, 0f);
            var fires = new List<FlameRation.Fire> { Burn(1, at, 4f), Burn(2, at, 4f) };
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 10, null, claims);

            var openings = new HashSet<int>();
            var owners = new HashSet<int>();
            foreach (var c in claims)
            {
                if (c.seep) continue;
                Assert.IsTrue(openings.Add(c.vent), $"opening {c.vent} carries two flames");
                owners.Add(c.fire);
            }
            // The fire that loses the nearest openings takes the next ones, it is not left out.
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, owners);
        }

        [Test]
        public void AFireThatGetsNoOpeningSmokesFromItsNearestOneInsteadOfVanishing()
        {
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 3; i++) vents.Add(V(new Vector3(i * 0.5f, 2f, 0f), 0.3f, true));
            var at = new Vector3(0.5f, 1.2f, 0f);
            var fires = new List<FlameRation.Fire> { Burn(1, at, 6f), Burn(2, at, 2f) };
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 10, null, claims);

            // The hotter fire takes all three openings; the other has none left.
            Assert.AreEqual(3, claims.FindAll(c => c.fire == 1 && !c.seep).Count);
            var loser = claims.FindAll(c => c.fire == 2);
            Assert.AreEqual(1, loser.Count);
            Assert.IsTrue(loser[0].seep, "a fire without a flame smokes");
            Assert.AreEqual(0f, loser[0].share);
            Assert.That(loser[0].vent, Is.InRange(0, vents.Count - 1));
            Assert.AreEqual(3, vents.FindAll(v => !v.open).Count, "every opening given out is taken");
        }

        [Test]
        public void PerVehicleFlameCapHoldsAndTheHottestFiresKeepTheirFlames()
        {
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 18; i++) vents.Add(V(new Vector3(i * 0.5f, 2f, 0f), 0.3f, true));
            var at = new Vector3(0f, 1f, 0f);
            var fires = new List<FlameRation.Fire>();
            for (int id = 1; id <= 6; id++) fires.Add(Burn(id, at, id)); // heat 1..6: fire 6 is the hottest
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 4, null, claims);

            int flames = 0;
            var flamesOf = new int[7];
            var smokes = new bool[7];
            foreach (var c in claims)
            {
                if (c.seep) { smokes[c.fire] = true; continue; }
                flames++;
                flamesOf[c.fire]++;
            }
            Assert.LessOrEqual(flames, 4, "no more flames than the cap");
            Assert.AreEqual(3, flamesOf[6], "the hottest fire keeps its full three openings");
            Assert.AreEqual(1, flamesOf[5], "the next hottest keeps the last flame");
            for (int id = 1; id <= 4; id++)
            {
                Assert.AreEqual(0, flamesOf[id], $"fire {id} is cooler than the ones that keep their flames");
                Assert.IsTrue(smokes[id], $"fire {id} still smokes");
            }
        }

        [Test]
        public void WithNoFlameBudgetEveryFireOnlySmokes()
        {
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 4; i++) vents.Add(V(new Vector3(i * 0.5f, 2f, 0f), 0.3f, true));
            var at = new Vector3(0f, 1f, 0f);
            var fires = new List<FlameRation.Fire> { Burn(1, at, 4f), Burn(2, at, 3f) };
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 0, null, claims);
            Assert.AreEqual(2, claims.Count);
            foreach (var c in claims) Assert.IsTrue(c.seep);
        }

        [Test]
        public void AnEndedFiresStoppingFlamesFreeTheirOpeningsAndSlotsForTheLiveFire()
        {
            // Two ended fires left six flames on six openings. Their emission is off, so they hold no cap slot and no opening.
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 6; i++) vents.Add(V(new Vector3(i * 0.5f, 2f, 0f), 0.3f, true));
            var lit = new List<FlameRation.Lit>();
            for (int i = 0; i < 6; i++) lit.Add(new FlameRation.Lit { stopping = true, vent = i });

            Assert.AreEqual(0, FlameRation.Reserve(vents, lit), "an ended fire takes no cap slot");
            Assert.AreEqual(6, vents.FindAll(v => v.open).Count, "and blocks no opening");

            // A live fire under the openings then gets three flames, not a seep, on the full cap.
            var fires = new List<FlameRation.Fire> { Burn(7, new Vector3(0.5f, 1.2f, 0f), 4f) };
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 4 - 0, null, claims);
            Assert.AreEqual(3, claims.FindAll(c => c.fire == 7 && !c.seep).Count, "the live fire takes its three nearest openings");
            Assert.AreEqual(0, claims.FindAll(c => c.fire == 7 && c.seep).Count, "it does not fall back to a seep");
        }

        [Test]
        public void APoolFireTakesOneCapSlotButNoOpening()
        {
            // A pool fire burns on the ground: its flame is live, so it takes one of the four slots, and no opening.
            var vents = new List<VentPicker.Vent>();
            for (int i = 0; i < 5; i++) vents.Add(V(new Vector3(i * 0.5f, 2f, 0f), 0.3f, true));
            var lit = new List<FlameRation.Lit> { new FlameRation.Lit { stopping = false, vent = -1 } };

            Assert.AreEqual(1, FlameRation.Reserve(vents, lit), "a live pool flame holds a cap slot");
            Assert.AreEqual(5, vents.FindAll(v => v.open).Count, "and no opening");

            // The live fires share the three slots left: the hotter takes all three openings, the cooler one smokes.
            var at = new Vector3(0.5f, 1.2f, 0f);
            var fires = new List<FlameRation.Fire> { Burn(1, at, 6f), Burn(2, at, 2f) };
            var claims = new List<FlameRation.Claim>();
            FlameRation.Allocate(vents, fires, 4 - 1, null, claims);
            Assert.AreEqual(3, claims.FindAll(c => !c.seep).Count, "three flames in all, the cap less the pool's slot");
            Assert.AreEqual(1, claims.FindAll(c => c.fire == 2 && c.seep).Count, "the cooler fire smokes");
        }
    }
}
