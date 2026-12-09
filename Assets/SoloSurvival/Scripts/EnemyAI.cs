using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    public enum EnemyState { Patrol, Suspicion, Chase, Search, Gone }

    // Enemy from the wave: patrols its group route, goes to noises, chases what it sees,
    // searches when it loses the player, then returns to the route.
    [RequireComponent(typeof(CharacterController))]
    public class EnemyAI : MonoBehaviour
    {
        public static readonly List<EnemyAI> All = new List<EnemyAI>();

        [Header("Wave")]
        public WaveRoute route;
        public Vector3 offset;
        public float startDelay;

        [Header("Speeds")]
        public float patrolSpeed = 3f;
        public float suspicionSpeed = 3.8f;
        public float chaseSpeed = 8f;

        [Header("Senses")]
        public float viewRange = 12f;
        public float viewRangeWhenPlayerRuns = 15f;
        public float viewRangeWhenPlayerInBush = 2.8f;
        public float viewHalfAngle = 43f;
        public float closeSenseDistance = 3f;

        [Header("Timings")]
        public float waypointPause = 1.8f;
        public float searchTime = 5f;
        public float loseSightTime = 1.5f;
        public float catchDistance = 1.6f;
        [Tooltip("Any touch at this distance ends the game, in every state")] public float touchDistance = 1.4f;

        [Header("Death")]
        public Material corpseMaterial;
        public float pixelsPerUnit = 18f;

        public EnemyState State { get; private set; } = EnemyState.Patrol;
        public float HP { get; private set; } = 100f;
        public float MaxHP { get; private set; } = 100f;
        float damage = 30f, damageSpread = 5f, attackCooldown = 1f, attackTimer;
        PlayerHealth playerHealth;
        SpriteFlash flash;
        public event Action<EnemyState, EnemyState> StateChanged;
        public event Action CaughtPlayer;
        public event Action Damaged;

        CharacterController cc;
        PlayerController player;
        int wp = 1;
        float pause, timer, lostTimer, fixedY;
        Vector3 target;
        Vector3 home, wanderTo;
        bool hasWanderTarget;
        [Tooltip("Without a wave route: how far the zombie strolls around its spawn point")] public float wanderRadius = 5f;

        void Awake() { cc = GetComponent<CharacterController>(); fixedY = transform.position.y; }
        void OnEnable() { All.Add(this); NoiseSystem.Noise += OnNoise; }
        void OnDisable() { All.Remove(this); NoiseSystem.Noise -= OnNoise; }

        void Start()
        {
#if UNITY_2023_1_OR_NEWER
            player = FindAnyObjectByType<PlayerController>();
#else
            player = FindObjectOfType<PlayerController>();
#endif
            if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
            flash = GetComponent<SpriteFlash>();

            var b = GameManager.Balance;
            if (b != null)
            {
                MaxHP = Mathf.Round(UnityEngine.Random.Range(b.zombieMinHP, b.zombieMaxHP)); // own HP for this session
                chaseSpeed = b.W(b.zombieSpeed);
                patrolSpeed = b.W(b.zombieSpeed * b.zombiePatrolFactor);
                suspicionSpeed = b.W(b.zombieSpeed * b.zombieSuspicionFactor);
                viewHalfAngle = b.fieldOfViewHalf;
                touchDistance = b.W(b.zombieTouchDistance);
                damage = b.zombieDamage;
                damageSpread = b.zombieDamageSpread;
                attackCooldown = b.zombieAttackCooldown;
                var anim = GetComponent<SpriteSheetAnimator>();
                if (anim != null) anim.referenceSpeed = b.W(b.playerWalkSpeed);
            }
            HP = MaxHP;
            home = transform.position;
        }

        // Pistol hit. The zombie also turns to where the shot came from.
        public void TakeDamage(float amount)
        {
            if (State == EnemyState.Gone) return;
            HP -= amount;
            if (flash != null) flash.Flash();
            Damaged?.Invoke();
            if (HP <= 0f) { GameManager.I?.Log($"влучання {amount:0}: зомбі вбито"); Kill(); return; }
            GameManager.I?.Log($"влучання {amount:0}: у зомбі лишилось {HP:0} з {MaxHP:0} ХП");
            if (State != EnemyState.Chase && player != null)
            {
                target = player.transform.position;
                lostTimer = 0f;
                SetState(EnemyState.Chase);
            }
        }

        // A melee hit knocks the zombie off balance: it can't bite for a moment.
        public void Stagger(float seconds) { attackTimer = Mathf.Max(attackTimer, seconds); }

        void SetState(EnemyState s)
        {
            if (s == State) return;
            var old = State;
            State = s;
            StateChanged?.Invoke(old, s);
        }

        void OnNoise(Vector3 pos, float radius, string kind)
        {
            if (startDelay > 0f || State == EnemyState.Chase || State == EnemyState.Gone) return;
            if (Flat(pos - transform.position).magnitude > radius) return;
            if (State != EnemyState.Suspicion) GameManager.I?.Log($"ворог почув {kind} і йде перевірити");
            target = pos;
            SetState(EnemyState.Suspicion);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;
            if (State == EnemyState.Gone) return;
            if (startDelay > 0f) { startDelay -= Time.deltaTime; return; }
            if (player == null) return;

            float dt = Time.deltaTime;

            // touch = damage (about 30 per hit: the player survives 2-3 hits and dies on the 3rd-4th)
            attackTimer -= dt;
            if (attackTimer <= 0f && Flat(player.transform.position - transform.position).magnitude < touchDistance)
            {
                attackTimer = attackCooldown;
                CaughtPlayer?.Invoke();
                if (playerHealth != null) playerHealth.TakeDamage(Mathf.Round(UnityEngine.Random.Range(damage - damageSpread, damage + damageSpread)), "зомбі");
                else gm?.Lose();
                if (gm != null && gm.IsOver) return;
            }

            bool sees = CanSeePlayer();
            if (sees)
            {
                if (State != EnemyState.Chase)
                {
                    gm?.RegisterSpotted();
                    gm?.Log("ворог побачив гравця і почав погоню");
                }
                SetState(EnemyState.Chase);
                target = player.transform.position;
                lostTimer = 0f;
            }

            switch (State)
            {
                case EnemyState.Patrol:
                    if (route == null || route.points.Count == 0) { Wander(dt); return; }
                    if (pause > 0f) { pause -= dt; transform.Rotate(0f, Mathf.Sin(Time.time * 2f + offset.x) * 90f * dt, 0f); return; }
                    Vector3 wpPos = route.points[wp].position + offset;
                    if (Flat(wpPos - transform.position).magnitude < 0.6f)
                    {
                        wp++;
                        pause = waypointPause;
                        if (wp >= route.points.Count) { SetState(EnemyState.Gone); gameObject.SetActive(false); return; }
                        if (wp == route.points.Count - 1) gm?.LogOnce("wave_leaves", "хвиля пройшла село і йде в наступний сектор");
                        return;
                    }
                    MoveTowards(wpPos, patrolSpeed);
                    break;

                case EnemyState.Suspicion:
                    if (Flat(target - transform.position).magnitude < 1.2f)
                    {
                        SetState(EnemyState.Search); timer = 0f;
                        gm?.Log("ворог на місці шуму, гравця нема, шукає");
                        return;
                    }
                    MoveTowards(target, suspicionSpeed);
                    break;

                case EnemyState.Chase:
                    if (!sees)
                    {
                        lostTimer += dt;
                        if (lostTimer > loseSightTime) { SetState(EnemyState.Search); timer = 0f; gm?.Log("ворог загубив гравця і шукає"); return; }
                    }
                    // close enough to bite: stand and face the player instead of pushing against him
                    // (pushing made the zombie slide sideways and circle around the player)
                    if (sees && Flat(player.transform.position - transform.position).magnitude <= touchDistance * 0.85f)
                    {
                        Vector3 look = Flat(player.transform.position - transform.position);
                        if (look.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 10f * dt);
                        break;
                    }
                    MoveTowards(target, chaseSpeed);
                    break;

                case EnemyState.Search:
                    timer += dt;
                    transform.Rotate(0f, 130f * dt, 0f);
                    if (timer > searchTime)
                    {
                        if (route != null && route.points.Count > 0) wp = NearestWaypoint();
                        else hasWanderTarget = false;
                        SetState(EnemyState.Patrol);
                        gm?.Log("ворог нікого не знайшов і повернувся в патруль");
                    }
                    break;
            }
        }

        // Idle shambling around the spawn point: walk to a random spot, stand and look around, repeat.
        void Wander(float dt)
        {
            if (pause > 0f) { pause -= dt; transform.Rotate(0f, Mathf.Sin(Time.time * 1.3f + home.x) * 50f * dt, 0f); return; }
            if (!hasWanderTarget)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * wanderRadius;
                wanderTo = new Vector3(home.x + r.x, transform.position.y, home.z + r.y);
                hasWanderTarget = true;
            }
            Vector3 before = transform.position;
            MoveTowards(wanderTo, patrolSpeed * 0.7f);
            bool arrived = Flat(wanderTo - transform.position).magnitude < 0.6f;
            bool stuck = Flat(transform.position - before).magnitude < patrolSpeed * dt * 0.1f;
            if (arrived || stuck) { hasWanderTarget = false; pause = UnityEngine.Random.Range(1.5f, 4.5f); }
        }

        bool CanSeePlayer()
        {
            Vector3 to = Flat(player.transform.position - transform.position);
            float d = to.magnitude;
            float range;
            var b = GameManager.Balance;
            if (b != null)
            {
                float baseSight = DayNightCycle.IsNight ? b.sightNight : b.sightDay;   // 15 m by day, 10 m at night
                if (player.IsRunning) range = b.W(baseSight * b.runSightMultiplier);    // running: x1.5
                else if (player.InBush) range = b.W(b.sightInBush);
                else range = b.W(baseSight);
            }
            else range = player.InBush && !player.IsRunning ? viewRangeWhenPlayerInBush
                        : player.IsRunning ? viewRangeWhenPlayerRuns : viewRange;
            if (d > range) return false;
            if (d > closeSenseDistance && Vector3.Angle(transform.forward, to) > viewHalfAngle) return false;

            Vector3 eye = transform.position + Vector3.up * 0.8f;
            Vector3 aim = player.transform.position + Vector3.up * 0.8f;
            var hits = Physics.RaycastAll(eye, (aim - eye).normalized, (aim - eye).magnitude, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider.GetComponentInParent<Obstacle>() != null) return false;
            return true;
        }

        public void Kill()
        {
            if (State == EnemyState.Gone) return;
            SetState(EnemyState.Gone);
            GameManager.I?.RegisterKill();
            if (corpseMaterial != null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = name + "_Corpse";
                Destroy(q.GetComponent<Collider>());
                float size = 24f / pixelsPerUnit;
                q.transform.position = new Vector3(transform.position.x, 0.06f, transform.position.z);
                q.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0, 4) * 90f, 0f);
                q.transform.localScale = new Vector3(size, size, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = corpseMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            gameObject.SetActive(false);
        }

        // Walls are solid: to reach a point in another house (or outside), go through the doors.
        Vector3 ThroughDoors(Vector3 dest)
        {
            var mine = EnterableHouse.At(transform.position);
            var theirs = EnterableHouse.At(dest);
            if (mine == theirs) return dest;
            if (mine != null && mine.DoorCount > 0)
            {
                int d = mine.NearestDoor(dest);                       // leave by the door nearest to where we go
                var di = mine.DoorIn(d); var dout = mine.DoorOut(d);
                if (di != null && dout != null)
                    return Flat(di.position - transform.position).magnitude > 0.7f ? di.position : dout.position;
            }
            if (theirs != null && theirs.DoorCount > 0)
            {
                int d = theirs.NearestDoor(transform.position);       // enter by the door nearest to us
                var di = theirs.DoorIn(d); var dout = theirs.DoorOut(d);
                if (di != null && dout != null)
                    return Flat(dout.position - transform.position).magnitude > 0.7f ? dout.position : di.position;
            }
            return dest;
        }

        void MoveTowards(Vector3 dest, float speed)
        {
            dest = ThroughDoors(dest);
            Vector3 dir = Flat(dest - transform.position);
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);

            Vector3 before = transform.position;
            cc.Move(dir * speed * Time.deltaTime);
            // stuck on a corner: slide sideways (but not when the thing in the way is the player himself)
            bool nearPlayer = player != null && Flat(player.transform.position - transform.position).magnitude < touchDistance + 1.2f;
            if (!nearPlayer && Flat(transform.position - before).magnitude < speed * Time.deltaTime * 0.3f)
                cc.Move(Vector3.Cross(Vector3.up, dir) * speed * Time.deltaTime);

            var p = transform.position; p.y = fixedY; transform.position = p;
        }

        int NearestWaypoint()
        {
            int best = Mathf.Min(wp, route.points.Count - 1);
            float bd = float.MaxValue;
            for (int i = 1; i < route.points.Count - 1; i++)
            {
                float d = Flat(route.points[i].position + offset - transform.position).magnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return Mathf.Max(best, 1);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
            Vector3 l = Quaternion.Euler(0, -viewHalfAngle, 0) * transform.forward * viewRange;
            Vector3 r = Quaternion.Euler(0, viewHalfAngle, 0) * transform.forward * viewRange;
            Gizmos.DrawLine(transform.position, transform.position + l);
            Gizmos.DrawLine(transform.position, transform.position + r);
        }
    }
}
