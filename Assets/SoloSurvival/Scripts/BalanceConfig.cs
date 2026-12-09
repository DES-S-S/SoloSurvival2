using UnityEngine;

namespace SoloSurvival
{
    // All balance numbers in one asset. Distances and speeds are in "balance metres":
    // 1 m = the width of one character sprite (32 px), as agreed in the design.
    [CreateAssetMenu(menuName = "Solo Survival/Balance Config", fileName = "Balance")]
    public class BalanceConfig : ScriptableObject
    {
        [Header("Scale")]
        [Tooltip("How many Unity units one balance metre (one sprite width) is in the scene")]
        public float unitInWorld = 32f / 18f;

        [Header("Player")]
        public float playerMaxHP = 100f;
        [Tooltip("m/s")] public float playerWalkSpeed = 2f;
        [Tooltip("m/s")] public float playerRunSpeed = 3f;
        [Tooltip("Seconds after a hit when the player can't be hit again (stops a crowd from killing in one frame)")] public float playerHitInvulnerability = 0.5f;

        [Header("Stamina")]
        public float staminaMax = 100f;
        [Tooltip("Per second while running")] public float staminaRunDrain = 18f;
        [Tooltip("Per second while not running")] public float staminaRegen = 24f;
        [Tooltip("Seconds of rest before stamina starts coming back")] public float staminaRegenDelay = 0.8f;
        [Tooltip("After running out, the player can run again only from this much stamina")] public float staminaRunAgainAt = 25f;

        [Header("Zombies")]
        public float zombieMinHP = 80f;
        public float zombieMaxHP = 120f;
        [Tooltip("m/s, chase speed")] public float zombieSpeed = 2.4f;
        [Tooltip("Share of base speed while patrolling")] public float zombiePatrolFactor = 0.6f;
        [Tooltip("Share of base speed while going to a noise")] public float zombieSuspicionFactor = 0.8f;
        [Tooltip("Average damage per touch. 30 with spread 5 = the player dies from 3-4 hits")] public float zombieDamage = 30f;
        [Tooltip("Each hit deals zombieDamage +/- this")] public float zombieDamageSpread = 5f;
        [Tooltip("Seconds between touches of one zombie")] public float zombieAttackCooldown = 1f;
        [Tooltip("m, touch distance between centres")] public float zombieTouchDistance = 0.8f;

        [Header("Zombie sight (m)")]
        public float sightDay = 15f;
        public float sightNight = 10f;
        [Tooltip("Sight distance multiplier when the player runs")] public float runSightMultiplier = 1.5f;
        [Tooltip("Sight distance when the player stands or walks inside a bush")] public float sightInBush = 1.6f;
        [Tooltip("Half of the field of view, degrees")] public float fieldOfViewHalf = 43f;

        [Header("Noise (m)")]
        public float walkNoise = 2f;
        public float runNoise = 8.5f;
        // a pistol shot is as loud as running, a melee hit as loud as walking (see PlayerGun / PlayerMelee)
        [Tooltip("Doors opened or closed by the player, m")] public float doorNoise = 2f;

        [Header("Pistol")]
        public float pistolDamageMin = 40f;
        public float pistolDamageMax = 70f;
        [Tooltip("Shots per minute")] public float pistolFireRate = 120f;
        [Tooltip("m")] public float pistolRange = 12f;
        public int startAmmo = 8;
        public int ammoBoxRounds = 12;
        public int magazineSize = 7;
        [Tooltip("Seconds")] public float reloadTime = 1.6f;
        [Tooltip("Seconds to raise the pistol after RMB is pressed, before it can fire")] public float aimRaiseTime = 0.18f;
        [Tooltip("Share of walk speed while aiming")] public float aimMoveFactor = 0.6f;

        [Header("Melee (damage, range m, swing s, stamina, stagger s, hits several)")]
        [Tooltip("Half of the hit arc in front of the player, degrees")] public float meleeArcHalf = 60f;
        public MeleeStats fists = DefaultMelee(ItemType.None);
        public MeleeStats knife = DefaultMelee(ItemType.Knife);
        public MeleeStats machete = DefaultMelee(ItemType.Machete);
        public MeleeStats axe = DefaultMelee(ItemType.Axe);
        public MeleeStats crowbar = DefaultMelee(ItemType.Crowbar);
        public MeleeStats stick = DefaultMelee(ItemType.Stick);

        public static MeleeStats DefaultMelee(ItemType t)
        {
            switch (t)
            {
                case ItemType.Knife: return new MeleeStats(25f, 35f, 0.7f, 0.38f, 8f, 0.4f, false);
                case ItemType.Machete: return new MeleeStats(45f, 60f, 0.95f, 0.5f, 14f, 0.6f, true);
                case ItemType.Axe: return new MeleeStats(60f, 85f, 1.0f, 0.75f, 22f, 0.9f, true);
                case ItemType.Crowbar: return new MeleeStats(40f, 55f, 0.95f, 0.55f, 15f, 0.8f, true);
                case ItemType.Stick: return new MeleeStats(22f, 32f, 1.15f, 0.45f, 10f, 0.7f, true);
                default: return new MeleeStats(8f, 12f, 0.5f, 0.4f, 6f, 0.3f, false); // fists
            }
        }

        [Header("Day and night (seconds)")]
        [Tooltip("On: day or night is chosen at random when the session starts")] public bool randomStartTime = true;
        [Tooltip("Used only when Random Start Time is off")] public bool startAtNight = true;
        public float dayLength = 120f;
        public float nightLength = 120f;
        public float transitionTime = 10f;

        public float W(float metres) => metres * unitInWorld; // balance metres -> Unity units
    }
}
