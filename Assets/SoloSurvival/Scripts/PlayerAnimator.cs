using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Player animation built on the original player model (Resources/PlayerAnim, made by Tools/make_player_sheet.py).
    // 48x48 cells (the 32x32 character sits at 8,12 so long weapons fit), columns = direction * 6 + frame
    // (down, up, right, left). Body sheet + one overlay sheet per item (hands + weapon) drawn on a second quad.
    // Walk/run: 6 frames = 2 steps, frames 0 and 3 are foot contacts and fire Footstep (sound + noise).
    // Replaces SpriteSheetAnimator on the player at runtime: nothing to set up in the scene.
    [DefaultExecutionOrder(50)]
    public class PlayerAnimator : MonoBehaviour
    {
        const int Columns = 24, Rows = 12, FramesPerCycle = 6;
        const float CellPx = 48f, CharPx = 32f, CharOffsetY = 4f; // character centre is 4 px below the cell centre
        enum Row { Idle, Walk, Run, Aim, AimWalk, Recoil, Raise, Reload, Swing, Stab, CrouchIdle, CrouchWalk }
        [Tooltip("Walking diagonally the sprite switches between the two sides only this often (s)")] public float diagonalFlipDelay = 1f;
        float diagTimer;

        public Renderer target;
        public float idleFps = 2f;

        /// <summary>Fired on every foot contact while moving. Argument: running.</summary>
        public event Action<bool> Footstep;

        PlayerController pc;
        PlayerGun gun;
        PlayerMelee melee;
        PlayerInventory inv;
        Texture2D sheet;
        readonly Dictionary<string, Texture2D> overlays = new Dictionary<string, Texture2D>();
        Renderer overlay;
        MaterialPropertyBlock mpb, mpbOv;
        Vector3 lastPos;
        int dir;            // 0 down, 1 up, 2 right, 3 left
        float cycle, idleT; // cycle: 0..6 frames
        bool wasMoving;
        int lastCell = -1, lastOvCell = -1;
        string lastOvKey, noKey;
        float baseY, shiftZ;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            gun = GetComponent<PlayerGun>();
            melee = GetComponent<PlayerMelee>();
            inv = GetComponent<PlayerInventory>();
            var old = GetComponent<SpriteSheetAnimator>();
            if (old != null)
            {
                if (target == null) target = old.target;
                old.enabled = false;
            }
            if (target == null) target = GetComponentInChildren<Renderer>();
            sheet = Load("PlayerAnim/player_anim");
            if (sheet == null || target == null)
            {
                Debug.LogWarning("[Solo Survival] Resources/PlayerAnim/player_anim.png not found, keeping the old animation");
                if (old != null) old.enabled = true;
                enabled = false;
                return;
            }
            mpb = new MaterialPropertyBlock();
            mpbOv = new MaterialPropertyBlock();

            // the quad was sized for 32 px frames: grow it to 48 px and move it so the character stays in place
            var tr = target.transform;
            float worldPerPx = tr.lossyScale.x / CharPx;
            tr.localScale *= CellPx / CharPx;
            shiftZ = CharOffsetY * worldPerPx;
            baseY = tr.position.y;

            // second quad for hands + weapon
            var ovGo = Instantiate(target.gameObject, tr.parent);
            ovGo.name = "ItemSprite";
            overlay = ovGo.GetComponent<Renderer>();
            overlay.enabled = false;
            lastPos = transform.position;
        }

        static Texture2D Load(string path)
        {
            var t = Resources.Load<Texture2D>(path);
            if (t != null) t.filterMode = FilterMode.Point;
            return t;
        }

        Texture2D Overlay(string key)
        {
            if (!overlays.TryGetValue(key, out var t)) { t = Load("PlayerAnim/weapon_" + key); overlays[key] = t; }
            return t;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            Vector3 v = transform.position - lastPos; v.y = 0f;
            lastPos = transform.position;
            bool moving = pc != null ? pc.IsMoving : v.magnitude > 0.001f;
            bool running = pc != null && pc.IsRunning;
            bool aiming = gun != null && gun.IsAiming;
            bool reloading = gun != null && gun.IsReloading;
            bool attacking = melee != null && melee.IsAttacking;

            bool meleeAim = melee != null && melee.IsAiming;
            bool crouching = pc != null && pc.IsCrouching;

            // facing: aim / attack direction, otherwise where we walk (WASD, so sliding along walls does not flicker)
            if (aiming) dir = DirOf(gun.AimDir);
            else if (attacking) dir = DirOf(melee.AttackDir);
            else if (meleeAim) dir = DirOf(melee.AimDir);
            else if (moving)
            {
                Vector2 mi = pc != null ? pc.MoveInput : new Vector2(v.x, v.z);
                dir = WalkDir(mi, dir, ref diagTimer, diagonalFlipDelay, dt);
            }

            // leg cycle: 6 frames per 2 steps, speed taken from the step intervals
            if (moving)
            {
                if (!wasMoving) cycle = 1f; // first contact comes soon after starting
                float interval = pc == null ? 0.5f : running ? pc.runStepInterval : pc.walkStepInterval;
                if ((aiming || attacking || meleeAim) && pc != null) interval = pc.walkStepInterval / Mathf.Max(0.2f, pc.aimMoveFactor);
                if (crouching && pc != null) interval = Mathf.Max(interval, pc.walkStepInterval / Mathf.Max(0.2f, pc.crouchSpeedFactor));
                int before = (int)cycle;
                cycle += dt * 3f / Mathf.Max(0.05f, interval);
                int after = (int)cycle;
                for (int f = before + 1; f <= after; f++)
                    if (f % 3 == 0) Footstep?.Invoke(running);
                cycle %= FramesPerCycle;
            }
            wasMoving = moving;
            idleT += dt * idleFps;

            int frame = (int)cycle % FramesPerCycle;
            Row row;
            string item = null;
            if (reloading) { row = Row.Reload; frame = Mathf.Min(5, (int)(gun.ReloadProgress * 6f)); item = "pistol"; }
            else if (aiming)
            {
                item = "pistol";
                if (!gun.AimReady) { row = Row.Raise; frame = 0; }
                else if (gun.InRecoil) { row = Row.Recoil; frame = 0; }
                else if (moving) row = Row.AimWalk;
                else { row = Row.Aim; frame = 0; }
            }
            else if (attacking)
            {
                row = ItemDB.IsStab(melee.Weapon) ? Row.Stab : Row.Swing;
                frame = Mathf.Min(5, (int)(melee.Progress * 6f));
                item = ItemDB.Key(melee.Weapon); // "fists" when the slot is empty
            }
            else
            {
                if (crouching) { row = moving ? Row.CrouchWalk : Row.CrouchIdle; if (!moving) frame = 0; }
                else if (moving) row = running ? Row.Run : Row.Walk;
                else { row = Row.Idle; frame = (int)idleT % FramesPerCycle; }
                // what is in the hands: key 2 = the pistol, key 1 = the melee weapon (fists show nothing)
                if (gun != null && gun.hasPistol) item = "pistol";
                else if (inv != null && inv.MeleeWeapon != ItemType.None) item = ItemDB.Key(inv.MeleeWeapon);
            }

            int col = dir * FramesPerCycle + frame;
            var p = transform.position;
            target.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            target.transform.position = new Vector3(p.x, baseY, p.z + shiftZ);
            SetCell(target, mpb, sheet, col, (int)row, ref lastCell, null, ref noKey);

            var ovTex = item != null ? Overlay(item) : null;
            overlay.enabled = ovTex != null;
            if (ovTex != null)
            {
                // facing away from the camera the weapon goes behind the body
                float y = dir == 1 ? baseY - 0.02f : baseY + 0.02f;
                overlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                overlay.transform.position = new Vector3(p.x, y, p.z + shiftZ);
                SetCell(overlay, mpbOv, ovTex, col, (int)row, ref lastOvCell, item, ref lastOvKey);
            }
        }

        // Walking straight: that side. Walking diagonally: keep the current side if it fits and switch
        // to the other fitting side only every `delay` seconds (softer than flipping every frame).
        public static int WalkDir(Vector2 m, int current, ref float timer, float delay, float dt)
        {
            int h = m.x > 0.01f ? 2 : m.x < -0.01f ? 3 : -1;
            int vtc = m.y > 0.01f ? 1 : m.y < -0.01f ? 0 : -1;
            if (h < 0 || vtc < 0) { timer = 0f; return h >= 0 ? h : vtc >= 0 ? vtc : current; }
            if (current != h && current != vtc) { timer = 0f; return h; }
            timer += dt;
            if (timer < delay) return current;
            timer = 0f;
            return current == h ? vtc : h;
        }

        static int DirOf(Vector3 d)
        {
            if (Mathf.Abs(d.x) > Mathf.Abs(d.z)) return d.x > 0f ? 2 : 3;
            return d.z > 0f ? 1 : 0;
        }

        static void SetCell(Renderer r, MaterialPropertyBlock block, Texture2D tex, int col, int row, ref int last, string key, ref string lastKey)
        {
            int cell = row * Columns + col;
            if (cell == last && key == lastKey) return;
            last = cell;
            lastKey = key;
            r.GetPropertyBlock(block); // keep SpriteFlash colour
            var st = new Vector4(1f / Columns, 1f / Rows, (float)col / Columns, (float)(Rows - 1 - row) / Rows);
            block.SetTexture("_BaseMap", tex);
            block.SetTexture("_MainTex", tex);
            block.SetVector("_BaseMap_ST", st);
            block.SetVector("_MainTex_ST", st);
            r.SetPropertyBlock(block);
        }
    }
}
