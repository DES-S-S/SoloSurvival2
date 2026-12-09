using UnityEngine;

namespace SoloSurvival
{
    public enum PickupKind { Pistol, Ammo }

    // Pistol or ammo lying on the floor. Walk over it to pick it up.
    public class WeaponPickup : MonoBehaviour
    {
        public PickupKind kind;
        public int rounds = 6;
        public float radius = 1.2f;
        public AudioClip pickupClip;

        PlayerGun gun;

        void Start()
        {
#if UNITY_2023_1_OR_NEWER
            gun = FindAnyObjectByType<PlayerGun>();
#else
            gun = FindObjectOfType<PlayerGun>();
#endif
        }

        void Update()
        {
            if (gun == null) return;
            Vector3 d = gun.transform.position - transform.position; d.y = 0f;
            if (d.magnitude > radius) return;

            if (kind == PickupKind.Pistol) gun.GivePistol(rounds);
            else gun.GiveAmmo(rounds);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position);
            Destroy(gameObject);
        }
    }
}
