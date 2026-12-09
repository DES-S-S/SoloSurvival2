using UnityEngine;

namespace SoloSurvival
{
    // Stamina: running drains it, melee swings cost it, it comes back after a short rest.
    // After running out the player can't run until it is back to staminaRunAgainAt.
    // Also draws the small status HUD in the bottom-right corner: HP (red, top) and stamina (yellow, bottom).
    public class PlayerStamina : MonoBehaviour
    {
        public float Max { get; private set; } = 100f;
        public float Current { get; private set; } = 100f;
        public bool Exhausted { get; private set; }
        public bool CanRun => !Exhausted && Current > 0f;

        float drain = 18f, regen = 24f, regenDelay = 0.8f, runAgainAt = 25f;
        float restTimer;
        PlayerController pc;
        PlayerHealth hp;
        Texture2D white;
        GUIStyle barText;
        float shownHp = -1f, shownSt = -1f;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            hp = GetComponent<PlayerHealth>();
            white = Texture2D.whiteTexture;
        }

        void Start()
        {
            var b = GameManager.Balance;
            if (b == null) return;
            Max = b.staminaMax; Current = Max;
            drain = b.staminaRunDrain; regen = b.staminaRegen; regenDelay = b.staminaRegenDelay; runAgainAt = b.staminaRunAgainAt;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;
            if (pc != null && pc.IsRunning)
            {
                Spend(drain * Time.deltaTime);
            }
            else
            {
                restTimer += Time.deltaTime;
                if (restTimer >= regenDelay) Current = Mathf.Min(Max, Current + regen * Time.deltaTime);
            }
            if (Exhausted && Current >= runAgainAt) Exhausted = false;
        }

        public bool Has(float amount) => Current >= amount;

        public void Spend(float amount)
        {
            Current = Mathf.Max(0f, Current - amount);
            restTimer = 0f;
            if (Current <= 0f && !Exhausted)
            {
                Exhausted = true;
                GameManager.I?.Log("гравець видихся і не може бігти");
            }
        }

        // ---------------------------------------------------------------- HUD, bottom right
        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;
            float k = Mathf.Clamp(Screen.height / 720f, 0.75f, 2f);
            float w = 200f * k, barH = 12f * k, pad = 6f * k, gap = 4f * k, margin = 12f * k;
            float h = pad * 2f + barH * 2f + gap;
            var box = new Rect(Screen.width - w - margin, Screen.height - h - margin, w, h);

            if (barText == null)
            {
                barText = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0) };
                barText.normal.textColor = Color.white;
            }
            barText.fontSize = Mathf.RoundToInt(9f * k);

            float hpNow = hp != null ? hp.HP : 0f, hpMax = hp != null ? Mathf.Max(1f, hp.MaxHP) : 1f;
            // smooth the bars a little so changes are readable
            shownHp = shownHp < 0f ? hpNow : Mathf.MoveTowards(shownHp, hpNow, hpMax * 2f * Time.unscaledDeltaTime);
            shownSt = shownSt < 0f ? Current : Mathf.MoveTowards(shownSt, Current, Max * 3f * Time.unscaledDeltaTime);

            Fill(box, new Color(0.05f, 0.05f, 0.07f, 0.8f));
            var hpRect = new Rect(box.x + pad, box.y + pad, w - pad * 2f, barH);
            var stRect = new Rect(hpRect.x, hpRect.yMax + gap, hpRect.width, barH);
            Bar(hpRect, shownHp / hpMax, new Color(0.85f, 0.16f, 0.14f), $"ХП {hpNow:0}");
            Color st = Exhausted ? new Color(0.65f, 0.55f, 0.15f) : new Color(0.98f, 0.82f, 0.18f);
            Bar(stRect, shownSt / Mathf.Max(1f, Max), st, "");

            // hand slots above the bars: 1 melee (fists), 2 pistol; the one in hand is framed
            var inv = GetComponent<PlayerInventory>();
            if (inv == null) return;
            float sz = 30f * k, sg = 6f * k;
            for (int i = 0; i < 2; i++)
            {
                var r = new Rect(box.xMax - (2 - i) * sz - (1 - i) * sg, box.y - sz - sg, sz, sz);
                bool active = i == 0 ? !inv.PistolInHand : inv.PistolInHand;
                Fill(new Rect(r.x - 2f * k, r.y - 2f * k, r.width + 4f * k, r.height + 4f * k), active ? new Color(1f, 0.84f, 0.25f, 0.95f) : new Color(0f, 0f, 0f, 0.5f));
                Fill(r, new Color(0.05f, 0.05f, 0.07f, 0.85f));
                ItemType t = i == 0 ? inv.MeleeWeapon : (inv.PistolEquipped ? ItemType.Pistol : ItemType.None);
                var icon = ItemDB.Icon(t);
                if (icon != null) GUI.DrawTexture(new Rect(r.x + 3f * k, r.y + 3f * k, r.width - 6f * k, r.height - 6f * k), icon, ScaleMode.ScaleToFit);
                else if (i == 0) GUI.Label(r, "кулаки", barText);
                var num = new Rect(r.x + 1f * k, r.y, 10f * k, 12f * k);
                GUI.Label(num, (i + 1).ToString(), barText);
            }
        }

        void Bar(Rect r, float t, Color c, string label)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), c);
            if (!string.IsNullOrEmpty(label)) GUI.Label(r, label, barText);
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
