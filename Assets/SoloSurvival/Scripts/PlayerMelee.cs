using UnityEngine;

namespace SoloSurvival
{
    // Melee (key 1: the weapon in the melee slot, or fists when it is empty).
    // Hold RMB: a red ring around the hero shows the reach, its yellow part the sector the blow will cover
    // (turned toward the mouse; fists the narrowest, machete / axe / crowbar a quarter of the circle).
    // LMB attacks toward the mouse; the hit lands in the middle of the swing (animation frame 3) and only
    // zombies inside the yellow sector are hit. Swings hit up to three, the knife and fists only the nearest one.
    public class PlayerMelee : MonoBehaviour
    {
        public bool IsAttacking { get; private set; }
        public float Progress => IsAttacking ? Mathf.Clamp01(t / Mathf.Max(0.05f, stats.swingTime)) : 0f;
        public ItemType Weapon { get; private set; }
        public Vector3 AttackDir { get; private set; } = Vector3.back;
        /// <summary>RMB held with a melee weapon (or fists) in hand: the range ring is shown.</summary>
        public bool IsAiming { get; private set; }
        public Vector3 AimDir { get; private set; } = Vector3.back;

        [Header("Range ring")]
        public Color ringColor = new Color(0.86f, 0.16f, 0.12f, 0.8f);
        public Color arcColor = new Color(1f, 0.84f, 0.2f, 0.95f);

        PlayerInventory inv;
        PlayerStamina stamina;
        PlayerGun gun;
        AudioSource src;
        AudioClip whoosh, hitFlesh;
        MeleeStats stats;
        float t;
        bool hitDone;
        Texture2D white;

        void Awake()
        {
            inv = Comp.Ensure<PlayerInventory>(gameObject);
            stamina = Comp.Ensure<PlayerStamina>(gameObject);
            gun = GetComponent<PlayerGun>();
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            whoosh = Resources.Load<AudioClip>("MeleeAudio/melee_whoosh");
            hitFlesh = Resources.Load<AudioClip>("MeleeAudio/melee_hit");
            white = Texture2D.whiteTexture;
        }

        bool InHand => inv == null || inv.hand == PlayerInventory.Hand.Melee || !inv.PistolEquipped;

        /// <summary>Reach of the current weapon in world units: weapon length + half a body.</summary>
        public float Reach(ItemType w)
        {
            var b = GameManager.Balance;
            float unit = b != null ? b.unitInWorld : 1.78f;
            return (ItemDB.Stats(w).range + 0.45f) * unit;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) { IsAttacking = IsAiming = false; return; }

            bool busy = InventoryUI.IsOpen || !InHand || (gun != null && gun.IsReloading);
            IsAiming = !busy && GameInput.AimHeld();
            if (IsAiming && PlayerController.MouseGroundPoint(out Vector3 mp))
            {
                Vector3 d = mp - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) AimDir = d.normalized;
            }

            if (IsAttacking)
            {
                t += Time.deltaTime;
                if (!hitDone && Progress >= 0.5f) { hitDone = true; DoHit(); }
                if (t >= stats.swingTime) IsAttacking = false;
                return;
            }

            if (!busy && GameInput.ThrowPressed()) StartAttack();
        }

        void StartAttack()
        {
            Weapon = inv != null ? inv.MeleeWeapon : ItemType.None;
            stats = ItemDB.Stats(Weapon);
            if (stamina != null && !stamina.Has(stats.staminaCost))
            {
                GameManager.I?.LogOnce("tired_melee", "не вистачає сил на удар, треба перепочити");
                return;
            }
            if (PlayerController.MouseGroundPoint(out Vector3 p))
            {
                Vector3 d = p - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) AttackDir = d.normalized;
            }
            else AttackDir = transform.forward;
            stamina?.Spend(stats.staminaCost);
            IsAttacking = true;
            hitDone = false;
            t = 0f;
            if (whoosh != null) { src.pitch = Weapon == ItemType.Axe ? 0.8f : Weapon == ItemType.Knife ? 1.3f : Random.Range(0.95f, 1.1f); src.PlayOneShot(whoosh, 0.6f); }
        }

        void DoHit()
        {
            var b = GameManager.Balance;
            float unit = b != null ? b.unitInWorld : 1.78f;
            float reach = Reach(Weapon);
            float halfArc = ItemDB.MeleeArc(Weapon) * 0.5f + 8f;   // a little tolerance for the zombie's body

            EnemyAI nearest = null; float best = float.MaxValue; int hits = 0;
            foreach (var e in EnemyAI.All.ToArray())
            {
                if (e == null || e.State == EnemyState.Gone) continue;
                Vector3 to = e.transform.position - transform.position; to.y = 0f;
                float dist = to.magnitude;
                if (dist > reach || Vector3.Angle(AttackDir, to) > halfArc) continue;
                if (stats.hitsSeveral) { Hit(e); hits++; if (hits >= 3) break; }
                else if (dist < best) { best = dist; nearest = e; }
            }
            if (!stats.hitsSeveral && nearest != null) { Hit(nearest); hits = 1; }
            if (hits > 0 && hitFlesh != null) { src.pitch = Random.Range(0.9f, 1.1f); src.PlayOneShot(hitFlesh, 0.9f); }
            // the fight is heard as far as walking, hit or miss
            NoiseSystem.Emit(transform.position, b != null ? b.W(b.walkNoise) : 2f * unit, hits > 0 ? "звуки бійки" : "замах");
        }

        void Hit(EnemyAI e)
        {
            float dmg = Mathf.Round(Random.Range(stats.damageMin, stats.damageMax));
            e.Stagger(stats.stagger);
            GameManager.I?.Log($"{(Weapon == ItemType.None ? "кулак" : ItemDB.Name(Weapon).ToLower())}: удар по зомбі");
            e.TakeDamage(dmg);
        }

        // Range ring, drawn in the pixel size of the game camera so it looks like part of the picture.
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!(IsAiming || (IsAttacking && GameInput.AimHeld())) || Camera.main == null) return;
            var cam = Camera.main;
            var w = inv != null ? inv.MeleeWeapon : ItemType.None;
            float r = Reach(w);
            float halfArc = ItemDB.MeleeArc(w) * 0.5f;
            Vector3 dir = IsAttacking ? AttackDir : AimDir;
            float aimAng = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
            float s = Mathf.Max(1f, Mathf.Floor(Screen.height / 270f));   // one pixel of the pixel-art camera
            Vector3 c = transform.position; c.y = 0.05f;
            float rPx = Mathf.Abs(ToGui(cam, c + Vector3.right * r).x - ToGui(cam, c).x);
            int n = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * rPx / s * 1.5f), 24, 720);
            float inner = r * (1f - s / Mathf.Max(1f, rPx));   // one game pixel further in
            var old = GUI.color;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float ang = 360f * i / n;
                    bool inArc = Mathf.Abs(Mathf.DeltaAngle(ang, aimAng)) <= halfArc;
                    if ((pass == 0) == inArc) continue;   // red first, yellow on top
                    float rad = ang * Mathf.Deg2Rad;
                    var u = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                    GUI.color = inArc ? arcColor : ringColor;
                    Dot(ToGui(cam, c + u * r), s);
                    if (inArc) Dot(ToGui(cam, c + u * inner), s);   // the sector is two pixels thick
                }
            GUI.color = old;
        }

        // world -> GUI pixels (the camera renders into a small texture that is stretched over the screen)
        static Vector2 ToGui(Camera cam, Vector3 w)
        {
            Vector3 vp = cam.WorldToViewportPoint(w);
            return new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
        }

        void Dot(Vector2 p, float s) => GUI.DrawTexture(new Rect(Mathf.Floor(p.x / s) * s, Mathf.Floor(p.y / s) * s, s, s), white);
    }
}
