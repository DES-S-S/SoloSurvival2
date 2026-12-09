using UnityEngine;

namespace SoloSurvival
{
    // Sound feedback for enemy states. Put your own clips in the slots.
    // The player should understand what the enemy does by sound alone.
    [RequireComponent(typeof(EnemyAI))]
    public class EnemyAudio : MonoBehaviour
    {
        public AudioSource source;
        [Tooltip("Enemy heard something and goes to check")] public AudioClip suspicionClip;
        [Tooltip("Enemy saw the player: growl, chase music")] public AudioClip chaseClip;
        [Tooltip("Enemy lost the player and looks around")] public AudioClip searchClip;
        [Tooltip("Enemy gives up and returns to patrol")] public AudioClip backToPatrolClip;
        [Tooltip("Enemy caught the player")] public AudioClip catchClip;
        [Tooltip("Optional loop while walking")] public AudioClip footstepsLoop;

        [Header("Variants (one is picked at random; used when filled)")]
        public AudioClip[] suspicionClips;
        public AudioClip[] chaseClips;
        public AudioClip[] biteClips;
        public AudioClip[] hurtClips;
        [Tooltip("Seconds between zombie footsteps while it moves")] public float stepInterval = 0.55f;

        SurfaceFootsteps steps;
        Vector3 lastPos;
        float stepTimer;

        EnemyAI ai;

        void Awake()
        {
            ai = GetComponent<EnemyAI>();
            if (source == null) source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = 30f;
        }

        void OnEnable() { ai.StateChanged += OnStateChanged; ai.CaughtPlayer += OnCaught; ai.Damaged += OnDamaged; }
        void OnDisable() { ai.StateChanged -= OnStateChanged; ai.CaughtPlayer -= OnCaught; ai.Damaged -= OnDamaged; }

        static AudioClip Pick(AudioClip[] set, AudioClip fallback) =>
            set != null && set.Length > 0 ? set[Random.Range(0, set.Length)] : fallback;

        void Update()
        {
            if (steps == null) { steps = GetComponent<SurfaceFootsteps>(); lastPos = transform.position; }
            if (steps == null) return;
            Vector3 d = transform.position - lastPos; d.y = 0f;
            lastPos = transform.position;
            if (d.magnitude / Mathf.Max(Time.deltaTime, 0.0001f) < 0.3f) { stepTimer = 0f; return; }
            stepTimer += Time.deltaTime;
            float interval = ai.State == EnemyState.Chase ? stepInterval * 0.7f : stepInterval;
            if (stepTimer >= interval) { stepTimer = 0f; steps.Step(ai.State == EnemyState.Chase); }
        }

        void OnDamaged()
        {
            var c = Pick(hurtClips, null);
            if (c != null) { source.pitch = Random.Range(0.9f, 1.1f); source.PlayOneShot(c); }
        }

        void Start()
        {
            if (footstepsLoop != null)
            {
                var loop = gameObject.AddComponent<AudioSource>();
                loop.clip = footstepsLoop; loop.loop = true; loop.spatialBlend = 1f; loop.volume = 0.5f; loop.Play();
            }
        }

        void OnStateChanged(EnemyState from, EnemyState to)
        {
            AudioClip clip = null;
            switch (to)
            {
                case EnemyState.Suspicion: clip = Pick(suspicionClips, suspicionClip); break;
                case EnemyState.Chase: clip = Pick(chaseClips, chaseClip); break;
                case EnemyState.Search: clip = searchClip; break;
                case EnemyState.Patrol: clip = from == EnemyState.Search ? backToPatrolClip : null; break;
            }
            if (clip != null) { source.pitch = Random.Range(0.9f, 1.1f); source.PlayOneShot(clip); }
        }

        void OnCaught()
        {
            var c = Pick(biteClips, catchClip);
            if (c != null) AudioSource.PlayClipAtPoint(c, transform.position, 1f); // keeps playing after game over
        }
    }
}
