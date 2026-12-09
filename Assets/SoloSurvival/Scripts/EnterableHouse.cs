using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // A hollow house: walls, doors, a floor and a roof. Enemies use the door points to walk in and out.
    // With a transparent roof material (3/4 houses from the house builder) the roof fades as the player
    // comes closer and stays barely visible inside; an opaque roof simply hides while the player is near.
    public class EnterableHouse : MonoBehaviour
    {
        public static readonly List<EnterableHouse> All = new List<EnterableHouse>();

        public Renderer roof;
        [Tooltip("Inner floor area (world size, x and z)")] public Vector2 interiorSize = new Vector2(6.4f, 4.9f);
        public Transform doorInside;   // first door (kept for older scenes)
        public Transform doorOutside;
        public Transform[] doorsInside;
        public Transform[] doorsOutside;
        [Tooltip("Roof hides when the player is this close to the house (m, Unity units)")] public float revealDistance = 2.5f;

        [Header("Roof fade (3/4 houses)")]
        [Tooltip("Whole house on the ground: roof + facade (world centre and size x/z). Zero = use the interior")]
        public Vector3 footprintCenter;
        public Vector2 footprintSize;
        [Tooltip("Roof starts fading at this distance from the house (Unity units)")] public float fadeStart = 6f;
        [Tooltip("At this distance and closer (and inside) the roof is at its faintest")] public float fadeEnd = 0.5f;
        [Tooltip("Roof opacity next to / inside the house: barely visible")] [Range(0f, 1f)] public float minRoofAlpha = 0.12f;
        [Tooltip("Front wall, door and windows: they fade with the roof, but stay a bit more visible")]
        public Renderer[] facadeParts;
        [Range(0f, 1f)] public float minFacadeAlpha = 0.3f;

        PlayerController player;
        MaterialPropertyBlock mpb;
        float alpha = 1f;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Start()
        {
#if UNITY_2023_1_OR_NEWER
            player = FindAnyObjectByType<PlayerController>();
#else
            player = FindObjectOfType<PlayerController>();
#endif
        }

        void LateUpdate()
        {
            if (roof == null || player == null) return;
            var mat = roof.sharedMaterial;
            bool fades = mat != null && mat.renderQueue >= 3000; // transparent roof
            if (!fades) { roof.enabled = !Contains(player.transform.position, revealDistance); return; }

            float d = DistanceToFootprint(player.transform.position);
            float t = Mathf.InverseLerp(fadeEnd, fadeStart, d);
            float want = Mathf.Lerp(minRoofAlpha, 1f, t * t * (3f - 2f * t));
            alpha = Mathf.MoveTowards(alpha, want, 2.5f * Time.deltaTime);
            SetAlpha(roof, alpha);

            // the facade follows the same curve but bottoms out higher
            float k = Mathf.InverseLerp(minRoofAlpha, 1f, alpha);
            float facadeAlpha = Mathf.Lerp(minFacadeAlpha, 1f, k);
            if (facadeParts != null)
                foreach (var r in facadeParts)
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000) SetAlpha(r, facadeAlpha);
        }

        void SetAlpha(Renderer r, float a)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);   // keeps the atlas cell of doors / windows
            var mat = r.sharedMaterial;
            Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            c.a = a;
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }

        // 0 inside the house's ground rectangle, otherwise the distance to its edge.
        public float DistanceToFootprint(Vector3 p)
        {
            Vector3 c = footprintSize.sqrMagnitude > 0f ? footprintCenter : transform.position;
            Vector2 half = (footprintSize.sqrMagnitude > 0f ? footprintSize : interiorSize) * 0.5f;
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - c.x) - half.x);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - c.z) - half.y);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public bool Contains(Vector3 p, float margin = 0f)
        {
            Vector3 c = transform.position;
            return Mathf.Abs(p.x - c.x) <= interiorSize.x * 0.5f + margin
                && Mathf.Abs(p.z - c.z) <= interiorSize.y * 0.5f + margin;
        }

        public Vector3 RandomInteriorPoint(float border = 0.8f)
        {
            Vector3 c = transform.position;
            return new Vector3(
                c.x + Random.Range(-interiorSize.x * 0.5f + border, interiorSize.x * 0.5f - border),
                0f,
                c.z + Random.Range(-interiorSize.y * 0.5f + border, interiorSize.y * 0.5f - border));
        }

        public int DoorCount => doorsInside != null && doorsInside.Length > 0 ? doorsInside.Length : (doorInside != null ? 1 : 0);
        public Transform DoorIn(int i) => doorsInside != null && doorsInside.Length > 0 ? doorsInside[i] : doorInside;
        public Transform DoorOut(int i) => doorsOutside != null && doorsOutside.Length > 0 ? doorsOutside[i] : doorOutside;

        // Door whose outside point is closest to p.
        public int NearestDoor(Vector3 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < DoorCount; i++)
            {
                var o = DoorOut(i); if (o == null) continue;
                Vector3 d = o.position - p; d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; }
            }
            return best;
        }

        public static EnterableHouse At(Vector3 p)
        {
            foreach (var h in All) if (h.Contains(p)) return h;
            return null;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.1f, new Vector3(interiorSize.x, 0.1f, interiorSize.y));
            for (int i = 0; i < DoorCount; i++)
            {
                if (DoorIn(i)) Gizmos.DrawSphere(DoorIn(i).position, 0.25f);
                if (DoorOut(i)) Gizmos.DrawSphere(DoorOut(i).position, 0.25f);
            }
        }
    }
}
