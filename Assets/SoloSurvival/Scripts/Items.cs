using System;
using UnityEngine;

namespace SoloSurvival
{
    public enum ItemType { None, Pistol, Ammo, Knife, Machete, Axe, Crowbar, Stick, Jerrycan }

    [Serializable]
    public struct InvItem
    {
        public ItemType type;
        public int count;
        public InvItem(ItemType t, int c = 1) { type = t; count = c; }
        public bool IsEmpty => type == ItemType.None || count <= 0;
        public static readonly InvItem Empty = new InvItem(ItemType.None, 0);
    }

    // Numbers for one melee weapon. Distances are balance metres (1 m = one sprite width).
    [Serializable]
    public class MeleeStats
    {
        public float damageMin, damageMax;
        [Tooltip("m, from the body edge")] public float range;
        [Tooltip("Seconds for the whole swing; the hit lands in the middle")] public float swingTime;
        public float staminaCost;
        [Tooltip("How long a hit zombie can't bite back (s)")] public float stagger;
        [Tooltip("Hits every zombie in the arc (swing) or only the nearest (stab)")] public bool hitsSeveral;

        public MeleeStats(float dMin, float dMax, float range, float swing, float stamina, float stagger, bool several)
        { damageMin = dMin; damageMax = dMax; this.range = range; swingTime = swing; staminaCost = stamina; this.stagger = stagger; hitsSeveral = several; }
    }

    public static class Comp
    {
        // GetComponent or AddComponent (explicit null check: Unity's fake-null breaks the ?? operator).
        public static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }
    }

    public static class ItemDB
    {
        public static string Name(ItemType t)
        {
            switch (t)
            {
                case ItemType.Pistol: return "Пістолет";
                case ItemType.Ammo: return "Патрони";
                case ItemType.Knife: return "Ніж";
                case ItemType.Machete: return "Мачете";
                case ItemType.Axe: return "Сокира";
                case ItemType.Crowbar: return "Монтировка";
                case ItemType.Stick: return "Палка";
                case ItemType.Jerrycan: return "Каністра з бензином";
                default: return "";
            }
        }

        public static bool IsMelee(ItemType t) => t == ItemType.Knife || t == ItemType.Machete || t == ItemType.Axe || t == ItemType.Crowbar || t == ItemType.Stick;
        public static bool IsRanged(ItemType t) => t == ItemType.Pistol;
        public static bool Stackable(ItemType t) => t == ItemType.Ammo;
        /// <summary>Too big for the pockets: only fits into the backpack.</summary>
        public static bool NeedsBackpack(ItemType t) => t == ItemType.Jerrycan;
        /// <summary>Width of the melee hit sector in degrees: fists the narrowest, machete / axe / crowbar a quarter of the circle.</summary>
        public static float MeleeArc(ItemType t)
        {
            switch (t)
            {
                case ItemType.Machete: case ItemType.Axe: case ItemType.Crowbar: return 90f;
                case ItemType.Stick: return 70f;
                case ItemType.Knife: return 45f;
                default: return 30f;   // fists
            }
        }
        public static bool IsStab(ItemType t) => t == ItemType.Knife || t == ItemType.None; // knife and fists stab/punch, the rest swing

        // key used for Resources/PlayerAnim/weapon_<key>.png and Resources/Icons/icon_<key>.png
        public static string Key(ItemType t)
        {
            switch (t)
            {
                case ItemType.Pistol: return "pistol";
                case ItemType.Ammo: return "ammo";
                case ItemType.Knife: return "knife";
                case ItemType.Machete: return "machete";
                case ItemType.Axe: return "axe";
                case ItemType.Crowbar: return "crowbar";
                case ItemType.Stick: return "stick";
                case ItemType.Jerrycan: return "jerrycan";
                default: return "fists";
            }
        }

        static readonly System.Collections.Generic.Dictionary<ItemType, Texture2D> icons = new System.Collections.Generic.Dictionary<ItemType, Texture2D>();
        public static Texture2D Icon(ItemType t)
        {
            if (t == ItemType.None) return null;
            if (icons.TryGetValue(t, out var tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>("Icons/icon_" + Key(t));
            if (tex != null) tex.filterMode = FilterMode.Point;
            icons[t] = tex;
            return tex;
        }

        public static MeleeStats Stats(ItemType t)
        {
            var b = GameManager.Balance;
            if (b != null)
            {
                switch (t)
                {
                    case ItemType.Knife: return b.knife;
                    case ItemType.Machete: return b.machete;
                    case ItemType.Axe: return b.axe;
                    case ItemType.Crowbar: return b.crowbar;
                    case ItemType.Stick: return b.stick;
                    default: return b.fists;
                }
            }
            return BalanceConfig.DefaultMelee(t);
        }
    }
}
