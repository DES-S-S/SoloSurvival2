using UnityEngine;

namespace SoloSurvival
{
    public enum Surface { Grass, Wood, Stone }

    // Footstep sounds that depend on what is underfoot:
    // wood inside houses and on porches, stone on the village square, grass everywhere else.
    public class SurfaceFootsteps : MonoBehaviour
    {
        public AudioClip[] grass;
        public AudioClip[] wood;
        public AudioClip[] stone;
        [Range(0f, 1f)] public float walkVolume = 0.45f;
        [Range(0f, 1f)] public float runVolume = 0.8f;
        [Tooltip("3D sound for enemies, 2D for the player")] public bool spatial = false;

        AudioSource src;
        static Bounds? squareBounds;

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 30f;
        }

        public static Surface SurfaceAt(Vector3 p)
        {
            foreach (var h in EnterableHouse.All)
                if (h.Contains(p, 1.3f)) return Surface.Wood;          // inside or on the porch
            if (squareBounds == null)
            {
                var sq = GameObject.Find("Level/Square");
                var r = sq != null ? sq.GetComponent<Renderer>() : null;
                squareBounds = r != null ? r.bounds : new Bounds(Vector3.zero, Vector3.zero);
            }
            var b = squareBounds.Value;
            if (b.size.x > 0f && p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z) return Surface.Stone;
            return Surface.Grass;
        }

        public void Step(bool running)
        {
            var s = SurfaceAt(transform.position);
            var set = s == Surface.Wood ? wood : s == Surface.Stone ? stone : grass;
            if (set == null || set.Length == 0) return;
            var clip = set[Random.Range(0, set.Length)];
            if (clip == null) return;
            src.pitch = Random.Range(0.92f, 1.08f) * (running ? 1.05f : 1f);
            src.PlayOneShot(clip, running ? runVolume : walkVolume);
        }

        void OnDestroy() { squareBounds = null; }
    }
}
