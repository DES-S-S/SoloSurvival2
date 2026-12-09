using UnityEngine;

namespace SoloSurvival
{
    public class PlayerHealth : MonoBehaviour
    {
        public float HP { get; private set; }
        public float MaxHP { get; private set; }
        public AudioClip hurtClip;

        SpriteFlash flash;
        float invulnerable, invulnerableTime = 0.5f;

        void Start()
        {
            MaxHP = GameManager.Balance != null ? GameManager.Balance.playerMaxHP : 100f;
            HP = MaxHP;
            if (GameManager.Balance != null) invulnerableTime = GameManager.Balance.playerHitInvulnerability;
            flash = GetComponent<SpriteFlash>();
        }

        void Update() { invulnerable -= Time.deltaTime; }

        public void TakeDamage(float amount, string source)
        {
            if (HP <= 0f || invulnerable > 0f) return;
            invulnerable = invulnerableTime;
            HP = Mathf.Max(0f, HP - amount);
            GameManager.I?.Log($"{source} завдав {amount:0} шкоди, у гравця {HP:0} ХП");
            if (flash != null) flash.Flash();
            if (hurtClip != null) AudioSource.PlayClipAtPoint(hurtClip, transform.position);
            if (HP <= 0f) GameManager.I?.Lose();
        }
    }
}
