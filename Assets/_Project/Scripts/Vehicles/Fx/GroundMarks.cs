using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ModernDrone.Vehicles
{
    /// <summary>
    /// Scorched, blackened ground where blasts and wreck fires were: URP decals (the hit-mark atlas' scorch cell)
    /// projected along the ground normal, with a random roll. A ring of 16; the oldest is reused, as URP draws decals
    /// one by one. Each mark has a life: it holds its darkness for <see cref="Hold"/> s, then dims to nothing by
    /// <see cref="Life"/> s (game time, so a frozen world keeps it), so the mark the ring recycles has usually faded out
    /// already. A barrage of 16 scorching blasts inside <see cref="Hold"/> s still recycles a mark at full darkness, and
    /// that one does pop. Diameters are look values from strike photos (a drone warhead blackens a 2-4 m patch; abstract).
    /// </summary>
    public static class GroundMarks
    {
        const int Max = 16;
        const float Depth = 2f;

        /// <summary>Darkness of a fresh mark (the decal's fadeFactor at full strength). Look value, deliberately abstract (no public source).</summary>
        public const float Peak = 0.9f;
        /// <summary>Game seconds a mark keeps its full darkness before it starts to dim. Look value, deliberately abstract (no public source).</summary>
        public const float Hold = 30f;
        /// <summary>Game seconds until a mark has faded to nothing. Look value, deliberately abstract (no public source).</summary>
        public const float Life = 90f;

        static readonly ScorchMark[] _ring = new ScorchMark[Max];
        static int _next;
        static Material _material;

        /// <summary>Share of full darkness left on a mark <paramref name="age"/> s old: full until <see cref="Hold"/>, smoothly 0 at <see cref="Life"/>.</summary>
        public static float Opacity(float age)
        {
            if (age <= Hold) return 1f;
            if (age >= Life) return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, (age - Hold) / (Life - Hold));
        }

        public static void Place(Vector3 point, Vector3 normal, float diameter)
        {
            if (_material == null) _material = Resources.Load<Material>("Decals/HitMarks");
            if (_material == null) return;
            var mark = _ring[_next];
            if (mark == null)
            {
                var go = new GameObject("VFX_GroundMark");
                var d = go.AddComponent<DecalProjector>();
                d.material = _material;
                d.uvScale = new Vector2(0.5f, 0.5f);
                d.uvBias = new Vector2(0f, 0f); // scorch cell
                d.drawDistance = 900f;
                d.startAngleFade = 70f;
                d.endAngleFade = 88f;
                mark = go.AddComponent<ScorchMark>();
                mark.Decal = d;
                _ring[_next] = mark;
            }
            mark.transform.SetPositionAndRotation(point + normal * (Depth * 0.4f),
                Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            mark.Decal.size = new Vector3(diameter, diameter, Depth);
            mark.Decal.pivot = Vector3.zero;
            mark.Restart();
            _next = (_next + 1) % Max;
        }
    }

    /// <summary>
    /// One scorch mark's life: ages in game time (not while the world is frozen, like the effects) and sets its decal's
    /// fadeFactor from <see cref="GroundMarks.Opacity"/>. Switches itself and the decal off once it has faded out.
    /// </summary>
    public sealed class ScorchMark : MonoBehaviour
    {
        float _age;

        public DecalProjector Decal { get; internal set; }

        /// <summary>Starts the mark over, fully dark (the ring reuses it for a new blast).</summary>
        public void Restart()
        {
            _age = 0f;
            Decal.enabled = true;
            enabled = true;
            Apply();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _age += dt;
            if (_age >= GroundMarks.Life)
            {
                Decal.enabled = false;
                enabled = false;
                return;
            }
            Apply();
        }

        void Apply() => Decal.fadeFactor = GroundMarks.Peak * GroundMarks.Opacity(_age);
    }
}
