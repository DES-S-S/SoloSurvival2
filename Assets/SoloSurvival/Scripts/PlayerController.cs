using UnityEngine;

namespace SoloSurvival
{
    // Top-down player: walk quietly, run loudly (costs stamina), sneak crouched (C toggles, hold Ctrl) without any noise,
    // hide in bushes. 1: melee weapon / fists in hand, 2: the pistol. RMB: aim (crosshair for the pistol, range ring
    // for melee), LMB: attack / shoot, R: reload. Adds the other player systems at runtime.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 5.5f;
        public float runSpeed = 10.5f;

        [Header("Noise")]
        public float walkNoiseRadius = 3.5f;
        public float runNoiseRadius = 15f;
        [Tooltip("Seconds per step while walking; the walk animation is timed from this")] public float walkStepInterval = 0.5f;
        [Tooltip("Seconds per step while running; the run animation is timed from this")] public float runStepInterval = 0.35f;
        [Tooltip("Share of walk speed while aiming the pistol")] public float aimMoveFactor = 0.6f;
        [Tooltip("Share of walk speed while crouching (crouched steps make no noise)")] public float crouchSpeedFactor = 0.5f;

        [Header("Throwing")]
        public int items = 3;
        public float throwMaxDistance = 22f;
        public float throwNoiseRadius = 19f;

        [Header("Map bounds (x and z)")]
        public Vector2 minBounds = new Vector2(0.8f, 0.8f);
        public Vector2 maxBounds = new Vector2(63.2f, 59.2f);

        [Header("Sounds (optional, add your own)")]
        public AudioClip walkStepClip;
        public AudioClip runStepClip;
        public AudioClip throwClip;
        public AudioClip itemImpactClip;

        public bool IsMoving { get; private set; }
        public bool IsRunning { get; private set; }
        public bool InBush { get; private set; }
        public bool IsCrouching { get; private set; }
        /// <summary>Raw WASD direction this frame (x, z), used by the animation to pick the facing.</summary>
        public Vector2 MoveInput { get; private set; }
        bool crouchToggle;

        CharacterController cc;
        AudioSource audioSource;
        float fixedY;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            audioSource = GetComponent<AudioSource>();
            fixedY = transform.position.y;
            gun = GetComponent<PlayerGun>();
            steps = GetComponent<SurfaceFootsteps>();
            inv = Comp.Ensure<PlayerInventory>(gameObject);
            stamina = Comp.Ensure<PlayerStamina>(gameObject);
            melee = Comp.Ensure<PlayerMelee>(gameObject);
            anim = Comp.Ensure<PlayerAnimator>(gameObject);
            anim.Footstep += OnFootstep;
        }

        void OnDestroy() { if (anim != null) anim.Footstep -= OnFootstep; }

        // Called by the animation on every foot contact, so sound, noise and picture match.
        void OnFootstep(bool running)
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;
            if (IsCrouching) return;   // sneaking: no step sound, nothing for the zombies to hear
            NoiseSystem.Emit(transform.position, running ? runNoiseRadius : walkNoiseRadius, running ? "біг" : "кроки");
            if (steps != null) steps.Step(running);
            else PlayClip(running ? runStepClip : walkStepClip);
        }

        void Start()
        {
            var b = GameManager.Balance;
            if (b == null) return;
            walkSpeed = b.W(b.playerWalkSpeed);
            runSpeed = b.W(b.playerRunSpeed);
            walkNoiseRadius = b.W(b.walkNoise);
            runNoiseRadius = b.W(b.runNoise);
            items = 0; // throwing is replaced by the pistol
            aimMoveFactor = b.aimMoveFactor;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) { IsMoving = IsRunning = false; return; }

            HandleHands();

            // movement: slower while aiming or swinging, running needs stamina, crouching is slow and silent
            bool aiming = (gun != null && gun.IsAiming) || (melee != null && melee.IsAiming);
            bool attacking = melee != null && melee.IsAttacking;
            Vector2 input = GameInput.Move();
            MoveInput = input;
            IsMoving = input.sqrMagnitude > 0.01f;
            bool wantRun = IsMoving && GameInput.Run();
            if (!InventoryUI.IsOpen && GameInput.CrouchTogglePressed())
            {
                crouchToggle = !crouchToggle;
                gm?.Log(crouchToggle ? "гравець присів" : "гравець підвівся");
            }
            if (wantRun) crouchToggle = false;
            IsCrouching = (crouchToggle || GameInput.CrouchHeld()) && !wantRun;
            IsRunning = wantRun && !aiming && !attacking && !IsCrouching && (stamina == null || stamina.CanRun);
            if (IsMoving)
            {
                Vector3 dir = new Vector3(input.x, 0f, input.y).normalized;
                float speed = IsRunning ? runSpeed : (aiming || attacking) ? walkSpeed * aimMoveFactor : walkSpeed;
                if (IsCrouching) speed = Mathf.Min(speed, walkSpeed * crouchSpeedFactor);
                cc.Move(dir * speed * Time.deltaTime);
                if (!aiming && !attacking) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 15f * Time.deltaTime);
            }
            if (gun != null && gun.IsAiming) transform.rotation = Quaternion.LookRotation(gun.AimDir);
            else if (melee != null && melee.IsAiming && !attacking) transform.rotation = Quaternion.LookRotation(melee.AimDir);
            else if (attacking) transform.rotation = Quaternion.LookRotation(melee.AttackDir);
            var p = transform.position;
            p.x = Mathf.Clamp(p.x, minBounds.x, maxBounds.x);
            p.z = Mathf.Clamp(p.z, minBounds.y, maxBounds.y);
            p.y = fixedY;
            transform.position = p;

            // bushes
            bool inBushNow = false;
            foreach (var b in Bush.All)
            {
                Vector3 d = b.transform.position - transform.position; d.y = 0f;
                if (d.magnitude < b.radius) { inBushNow = true; break; }
            }
            if (inBushNow && !InBush && gm != null) gm.Log("гравець заліз у кущі");
            InBush = inBushNow;

            // shooting lives in PlayerGun: hold RMB to aim, LMB to fire, R to reload
        }

        // 1: melee weapon (fists when the slot is empty), 2: the pistol from the ranged slot
        void HandleHands()
        {
            if (inv == null) return;
            if (inv.hand == PlayerInventory.Hand.Ranged && !inv.PistolEquipped) inv.SelectHand(PlayerInventory.Hand.Melee);
            if (InventoryUI.IsOpen || (melee != null && melee.IsAttacking)) return;
            if (GameInput.MeleeSlotPressed() && inv.hand != PlayerInventory.Hand.Melee)
            {
                inv.SelectHand(PlayerInventory.Hand.Melee);
                var w = inv.MeleeWeapon;
                GameManager.I?.ShowHint(w == ItemType.None ? "Кулаки" : ItemDB.Name(w), 1f);
            }
            if (GameInput.RangedSlotPressed() && inv.hand != PlayerInventory.Hand.Ranged)
            {
                if (inv.SelectHand(PlayerInventory.Hand.Ranged)) GameManager.I?.ShowHint(ItemDB.Name(ItemType.Pistol), 1f);
                else GameManager.I?.ShowHint("Немає зброї дальнього бою", 1.5f);
            }
        }

        PlayerInventory inv;
        PlayerGun gun;
        SurfaceFootsteps steps;
        PlayerAnimator anim;
        PlayerStamina stamina;
        PlayerMelee melee;

        // Point on the ground under the mouse (works with the pixelated render-texture camera too).
        public static bool MouseGroundPoint(out Vector3 point)
        {
            point = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            Vector2 mouse = GameInput.MousePosition();
            Ray ray = cam.ViewportPointToRay(new Vector3(mouse.x / Screen.width, mouse.y / Screen.height, 0f));
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        void TryThrow()
        {
            if (!MouseGroundPoint(out Vector3 target)) return;
            Vector3 from = transform.position; from.y = 0f;
            Vector3 offset = target - from;
            if (offset.magnitude > throwMaxDistance) target = from + offset.normalized * throwMaxDistance;

            items--;
            ThrowableItem.Launch(transform.position + Vector3.up * 0.5f, target, throwNoiseRadius, itemImpactClip);
            PlayClip(throwClip);
            if (GameManager.I != null) GameManager.I.Log("гравець кинув річ, щоб відволікти");
        }

        void PlayClip(AudioClip clip)
        {
            if (clip == null) return;
            if (audioSource != null) audioSource.PlayOneShot(clip);
            else AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }
}
