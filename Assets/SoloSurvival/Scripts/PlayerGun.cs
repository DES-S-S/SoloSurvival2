using UnityEngine;

namespace SoloSurvival
{
    // Pistol (key 2 takes it in hand): hold RMB to aim (short raise) - a small crosshair appears at the cursor,
    // LMB shoots toward it while aiming, R reloads.
    // 7-round magazine + reserve ammo. The magazine is drawn above the hero as a row of rounds.
    [RequireComponent(typeof(PlayerController))]
    public class PlayerGun : MonoBehaviour
    {
        // The pistol is "in hand" while it lies in the inventory's ranged slot; reserve rounds live in the inventory.
        public bool hasPistol
        {
            get => inv != null ? inv.PistolInHand : pistolNoInv;
            set { if (inv == null) pistolNoInv = value; else if (value && !inv.Contains(ItemType.Pistol)) inv.Add(ItemType.Pistol); }
        }
        /// <summary>Reserve rounds (not in the magazine), stored as an "Ammo" stack in the inventory.</summary>
        public int ammo
        {
            get => inv != null ? inv.CountOf(ItemType.Ammo) : ammoNoInv;
            set { if (inv != null) inv.SetTotal(ItemType.Ammo, Mathf.Max(0, value)); else ammoNoInv = Mathf.Max(0, value); }
        }
        bool pistolNoInv; int ammoNoInv;
        PlayerInventory inv;
        public int inMag;
        public int magazineSize = 7;
        public float range = 20f;
        public float noiseRadius = 30f;
        [Tooltip("How far from the aim line a zombie can be and still get hit (m)")] public float aimAssist = 1.0f;
        public float fireCooldown = 0.35f;
        public float reloadTime = 1.6f;
        [Tooltip("Seconds to raise the pistol after RMB is pressed")] public float aimRaiseTime = 0.18f;

        [Header("Sounds (optional; the new ones in Resources/PistolAudio are used when present)")]
        public AudioClip shotClip;
        public AudioClip emptyClip;
        public AudioClip magOutClip, magInClip, slideClip;

        public bool IsAiming { get; private set; }
        public bool AimReady => IsAiming && aimTimer >= aimRaiseTime;
        public Vector3 AimDir { get; private set; } = Vector3.back;
        public bool IsReloading { get; private set; }
        public float ReloadProgress => IsReloading ? Mathf.Clamp01(reloadT / reloadTime) : 0f;
        public bool InRecoil => recoilTimer > 0f;
        public int TotalAmmo => inMag + ammo;

        public bool CanShoot => hasPistol && AimReady && !IsReloading && inMag > 0 && cooldown <= 0f;

        float cooldown, aimTimer, reloadT, recoilTimer;
        bool magInPlayed, slidePlayed, hintShown;
        AudioSource src;
        float damageMin = 40f, damageMax = 70f;
        Texture2D white;

        void Awake()
        {
            inv = Comp.Ensure<PlayerInventory>(gameObject);
            src = GetComponent<AudioSource>();
            if (src == null) { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }
            var s = Resources.Load<AudioClip>("PistolAudio/pistol_shot"); if (s != null) shotClip = s;
            var e = Resources.Load<AudioClip>("PistolAudio/pistol_dry"); if (e != null) emptyClip = e;
            if (magOutClip == null) magOutClip = Resources.Load<AudioClip>("PistolAudio/pistol_mag_out");
            if (magInClip == null) magInClip = Resources.Load<AudioClip>("PistolAudio/pistol_mag_in");
            if (slideClip == null) slideClip = Resources.Load<AudioClip>("PistolAudio/pistol_slide");
            white = Texture2D.whiteTexture;
        }

        void Start()
        {
            var b = GameManager.Balance;
            if (b == null) { inMag = Mathf.Min(magazineSize, ammo); ammo -= inMag; return; }
            magazineSize = Mathf.Max(1, b.magazineSize);
            bool story = StoryDirector.I != null && StoryDirector.I.startEmpty;   // the pistol is found in the first house
            inMag = story ? 0 : Mathf.Min(magazineSize, b.startAmmo);
            if (!story) ammo = b.startAmmo - inMag;
            damageMin = b.pistolDamageMin;
            damageMax = b.pistolDamageMax;
            fireCooldown = 60f / Mathf.Max(1f, b.pistolFireRate);
            range = b.W(b.pistolRange);
            noiseRadius = b.W(b.runNoise);   // a shot is heard as far as running
            reloadTime = b.reloadTime;
            aimRaiseTime = b.aimRaiseTime;
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            if (IsReloading && !hasPistol) IsReloading = false;   // put away while reloading
            recoilTimer -= Time.deltaTime;

            var gm = GameManager.I;
            bool blocked = !hasPistol || (gm != null && gm.IsOver) || InventoryUI.IsOpen;

            // aim with RMB held
            bool wantAim = !blocked && !IsReloading && GameInput.AimHeld();
            if (wantAim)
            {
                if (!IsAiming) aimTimer = 0f;
                IsAiming = true;
                aimTimer += Time.deltaTime;
                if (PlayerController.MouseGroundPoint(out Vector3 p))
                {
                    Vector3 d = p - transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) AimDir = d.normalized;
                }
            }
            else IsAiming = false;
            if (Cursor.visible == IsAiming) Cursor.visible = !IsAiming;   // the crosshair replaces the cursor

            // reload
            if (!blocked && !IsReloading && GameInput.ReloadPressed()) StartReload();
            if (IsReloading) TickReload();

            if (!blocked && !IsAiming && !IsReloading && GameInput.ThrowPressed()) GameManager.I?.ShowHint("Затисніть ПКМ, щоб прицілитись", 1.5f);
            // fire only while aiming
            if (!blocked && AimReady && GameInput.ThrowPressed())
            {
                if (inMag > 0) { if (cooldown <= 0f) Shoot(transform.position + AimDir * 10f); }
                else
                {
                    ClickEmpty();
                    if (ammo > 0 && !hintShown) { hintShown = true; GameManager.I?.Log("магазин порожній: R щоб перезарядити"); }
                }
            }
        }

        void StartReload()
        {
            if (inMag >= magazineSize) return;
            if (ammo <= 0) { GameManager.I?.LogOnce("noammo", "немає патронів для перезарядки"); return; }
            IsReloading = true;
            IsAiming = false;
            reloadT = 0f;
            magInPlayed = slidePlayed = false;
            Play(magOutClip, 0.8f);
            GameManager.I?.Log("гравець перезаряджає пістолет");
        }

        void TickReload()
        {
            reloadT += Time.deltaTime;
            if (!magInPlayed && reloadT >= reloadTime * 0.55f) { magInPlayed = true; Play(magInClip, 0.9f); }
            if (!slidePlayed && reloadT >= reloadTime * 0.82f) { slidePlayed = true; Play(slideClip, 0.9f); }
            if (reloadT < reloadTime) return;
            int take = Mathf.Min(magazineSize - inMag, ammo);
            inMag += take;
            ammo -= take;
            IsReloading = false;
            hintShown = false;
        }

        void Play(AudioClip c, float vol) { if (c != null && src != null) src.PlayOneShot(c, vol); }

        public void GivePistol(int rounds)
        {
            if (inv != null) { if (!inv.Contains(ItemType.Pistol)) inv.Add(ItemType.Pistol); }
            else hasPistol = true;
            ammo += rounds;
            GameManager.I?.Log($"гравець знайшов пістолет ({rounds} набої)");
        }

        public void GiveAmmo(int rounds)
        {
            ammo += rounds;
            GameManager.I?.Log($"гравець знайшов патрони (+{rounds})");
        }

        public void ClickEmpty()
        {
            if (cooldown > 0f) return;
            cooldown = 0.25f;
            Play(emptyClip, 1f);
        }

        public void Shoot(Vector3 aimPoint)
        {
            if (!CanShoot) return;
            inMag--;
            cooldown = fireCooldown;
            recoilTimer = 0.09f;

            Vector3 origin = transform.position; origin.y = 1f;
            Vector3 dir = aimPoint - origin; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();

            float maxDist = range;
            var hits = Physics.RaycastAll(origin + dir * 0.7f, dir, range, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider.GetComponentInParent<Obstacle>() != null && h.distance + 0.7f < maxDist) maxDist = h.distance + 0.7f;

            EnemyAI target = null;
            float best = float.MaxValue;
            foreach (var e in EnemyAI.All)
            {
                if (e.State == EnemyState.Gone) continue;
                Vector3 to = e.transform.position - origin; to.y = 0f;
                float along = Vector3.Dot(to, dir);
                if (along < 0f || along > maxDist) continue;
                float side = (to - dir * along).magnitude;
                if (side > aimAssist) continue;
                if (along < best) { best = along; target = e; }
            }

            Vector3 end = origin + dir * (target != null ? best : maxDist);
            Tracer.Spawn(origin + dir * 0.9f, end);
            if (shotClip != null && src != null) { src.pitch = Random.Range(0.95f, 1.05f); src.PlayOneShot(shotClip); src.pitch = 1f; }
            NoiseSystem.Emit(transform.position, noiseRadius, "постріл");
            GameManager.I?.Log("гравець вистрілив");

            if (target != null) target.TakeDamage(Mathf.Round(Random.Range(damageMin, damageMax)));
        }

        void OnDisable() { Cursor.visible = true; }

        // Small pixel crosshair at the cursor while aiming: the shot goes there.
        void DrawCrosshair()
        {
            if (!IsAiming || Event.current.type != EventType.Repaint) return;
            float s = Mathf.Max(1f, Mathf.Floor(Screen.height / 270f));
            Vector2 m = GameInput.MousePosition();
            float cx = Mathf.Floor(m.x / s) * s, cy = Mathf.Floor((Screen.height - m.y) / s) * s;
            float k = Mathf.Clamp01(aimTimer / Mathf.Max(0.01f, aimRaiseTime));
            float gap = Mathf.Round(Mathf.Lerp(4f, 1f, k)) * s, len = 2f * s;   // closes in while the pistol is raised
            var col = inMag > 0 ? new Color(1f, 0.95f, 0.85f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f);
            var shadow = new Color(0f, 0f, 0f, 0.55f);
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? s : 0f;
                var c = pass == 0 ? shadow : col;
                Fill(new Rect(cx - gap - len + o, cy + o, len, s), c);
                Fill(new Rect(cx + gap + s + o, cy + o, len, s), c);
                Fill(new Rect(cx + o, cy - gap - len + o, s, len), c);
                Fill(new Rect(cx + o, cy + gap + s + o, s, len), c);
                if (AimReady) Fill(new Rect(cx + o, cy + o, s, s), c);
            }
        }

        // Magazine above the hero: one small round per bullet, empty slots dimmed.
        void OnGUI()
        {
            DrawCrosshair();
            if (!hasPistol || Camera.main == null) return;
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;

            Vector3 vp = Camera.main.WorldToViewportPoint(transform.position + Vector3.forward * 1.25f);
            if (vp.z < 0f) return;
            float s = Mathf.Max(1f, Mathf.Floor(Screen.height / 270f)); // one pixel of the pixel-art camera
            float bw = 2f * s, bh = 5f * s, gap = 1f * s;
            float total = magazineSize * bw + (magazineSize - 1) * gap;
            float x0 = vp.x * Screen.width - total / 2f;
            float y0 = (1f - vp.y) * Screen.height - bh;

            int shown = inMag;
            if (IsReloading) shown = Mathf.FloorToInt(ReloadProgress * Mathf.Min(magazineSize, inMag + ammo));

            for (int i = 0; i < magazineSize; i++)
            {
                var r = new Rect(x0 + i * (bw + gap), y0, bw, bh);
                if (i < shown)
                {
                    Fill(new Rect(r.x, r.y, r.width, s), new Color(0.78f, 0.45f, 0.25f));           // copper tip
                    Fill(new Rect(r.x, r.y + s, r.width, r.height - s), new Color(0.93f, 0.76f, 0.3f)); // brass case
                }
                else Fill(r, new Color(0f, 0f, 0f, 0.45f));
            }
            if (IsReloading)
            {
                var bar = new Rect(x0, y0 + bh + s, total, s);
                Fill(bar, new Color(0f, 0f, 0f, 0.5f));
                Fill(new Rect(bar.x, bar.y, bar.width * ReloadProgress, bar.height), Color.white);
            }
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }
    }
}
