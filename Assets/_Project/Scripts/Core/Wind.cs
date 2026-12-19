using UnityEngine;

namespace ModernDrone.Core
{
    /// <summary>
    /// One wind for the whole scene, used by smoke, dust and vegetation alike. Mean wind plus slow gusts.
    /// Default is a gentle breeze of 3.5 m/s at 10 m (Beaufort 3, "gentle breeze" 3.4-5.4 m/s,
    /// en.wikipedia.org/wiki/Beaufort_scale); gusts of +-35 % over ~10-20 s are a typical gust factor for open
    /// farmland (abstract: gameplay choice, not measured). Near the ground the wind is weaker: log wind profile with a
    /// roughness length of 0.1 m (crops / grassland, en.wikipedia.org/wiki/Log_wind_profile).
    /// Shader globals: _WindVector (xyz = velocity at 10 m now, w = the gust as 0..1, 0 calmest, 1 strongest; the same
    /// gust that scales xyz), _FxTime (scaled game time, frozen with the world during the killcam replay).
    /// </summary>
    public static class Wind
    {
        static readonly int WindVectorId = Shader.PropertyToID("_WindVector");
        static readonly int FxTimeId = Shader.PropertyToID("_FxTime");

        public const float Roughness = 0.1f;
        public const float ReferenceHeight = 10f;

        /// <summary>Half-width of the gust: the mean is scaled by 1 +- this. Abstract: gameplay choice, not measured.</summary>
        public const float GustAmplitude = 0.35f;

        /// <summary>Mean wind at 10 m, m/s (direction the air moves to).</summary>
        public static Vector3 Mean { get; set; } = new Vector3(2.6f, 0f, 2.3f);

        /// <summary>Game time that only runs while the world does (Time.time also stops at timeScale 0).</summary>
        public static float Time => UnityEngine.Time.time;

        /// <summary>
        /// One gust, from one evaluation of the gust noise. <see cref="Factor"/> scales the mean wind (1 +- GustAmplitude);
        /// <see cref="Normalised"/> is the same gust as 0..1: 0 is the calmest the gust term reaches, 1 the strongest.
        /// </summary>
        public readonly struct Gust
        {
            public readonly float Factor;
            public readonly float Normalised;

            public Gust(float factor)
            {
                Factor = factor;
                Normalised = Mathf.Clamp01((factor - (1f - GustAmplitude)) / (2f * GustAmplitude));
            }
        }

        /// <summary>The gust at game time <paramref name="t"/>.</summary>
        public static Gust GustAt(float t) =>
            new Gust(1f + GustAmplitude * (Mathf.PerlinNoise(t * 0.07f, 0.3f) * 2f - 1f));

        /// <summary>Wind at 10 m at game time <paramref name="t"/>: the mean with slow, smooth gusts.</summary>
        public static Vector3 At(float t) => Blow(t, GustAt(t).Factor);

        static Vector3 Blow(float t, float gust)
        {
            float veer = (Mathf.PerlinNoise(0.8f, t * 0.05f) * 2f - 1f) * 15f; // the direction wanders +-15 deg
            return Quaternion.Euler(0f, veer, 0f) * Mean * gust;
        }

        /// <summary>
        /// What <see cref="Publish"/> writes to _WindVector at game time <paramref name="t"/>. xyz is the wind and w is the
        /// normalised gust of the same evaluation, so w is derived from the gust, not an independent noise.
        /// </summary>
        public static Vector4 WindVectorAt(float t)
        {
            Gust gust = GustAt(t);
            Vector3 w = Blow(t, gust.Factor);
            return new Vector4(w.x, w.y, w.z, gust.Normalised);
        }

        /// <summary>Wind now at height <paramref name="height"/> above the ground (log profile, calm below the roughness).</summary>
        public static Vector3 At(float t, float height) => At(t) * HeightFactor(height);

        public static float HeightFactor(float height) =>
            height <= Roughness ? 0f : Mathf.Log(height / Roughness) / Mathf.Log(ReferenceHeight / Roughness);

        public static Vector3 Current => At(Time);

        /// <summary>
        /// Pushes the wind and the effects clock to shaders (called every frame by <see cref="FxClock"/>). The w of
        /// _WindVector is the normalised gust of the same evaluation as xyz (see <see cref="WindVectorAt"/>).
        /// </summary>
        public static void Publish()
        {
            Shader.SetGlobalVector(WindVectorId, WindVectorAt(Time));
            Shader.SetGlobalFloat(FxTimeId, Time);
        }
    }

    /// <summary>Per-frame host for the shader globals of <see cref="Wind"/> and <see cref="Shockwaves"/>.</summary>
    public sealed class FxClock : MonoBehaviour
    {
        static FxClock _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        // Play mode may start without a domain reload, and Time.time runs on across scene loads: drop blast waves and
        // smoke from the last session and from the last mission.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) Clear();
        }

        static void Clear()
        {
            Shockwaves.Clear();
            SmokeVolumes.Clear();
        }

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("FxClock") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FxClock>();
        }

        void Update()
        {
            Wind.Publish();
            Shockwaves.Publish(UnityEngine.Time.time);
            SmokeVolumes.Prune(UnityEngine.Time.time);
        }
    }
}
