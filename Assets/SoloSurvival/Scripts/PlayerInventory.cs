using System;
using UnityEngine;

namespace SoloSurvival
{
    public enum SlotArea { Grid, Quick, Melee, Ranged }

    public struct SlotRef
    {
        public SlotArea area; public int index;
        public SlotRef(SlotArea a, int i) { area = a; index = i; }
        public bool Same(SlotRef o) => area == o.area && index == o.index;
    }

    // What the player carries: 5x5 grid, 4 quick slots ("Речі") and two weapon slots.
    // The weapon in the melee slot is used for LMB attacks, the pistol must be in the ranged slot to aim.
    // Added to the player at runtime by PlayerController.
    public class PlayerInventory : MonoBehaviour
    {
        public const int GridSize = 25, QuickSize = 4;

        public readonly InvItem[] grid = new InvItem[GridSize];
        public readonly InvItem[] quick = new InvItem[QuickSize];
        public InvItem melee, ranged;
        [Tooltip("Without a backpack only the 4 quick slots and the hand slots can be used")]
        public bool hasBackpack = true;
        public string LastAddFail { get; private set; }

        public event Action Changed;

        public ItemType MeleeWeapon => melee.IsEmpty ? ItemType.None : melee.type;
        public bool PistolEquipped => !ranged.IsEmpty && ranged.type == ItemType.Pistol;

        public enum Hand { Melee, Ranged }
        /// <summary>What is in the hands: 1 = the melee slot (or fists), 2 = the ranged slot.</summary>
        public Hand hand = Hand.Melee;
        public bool PistolInHand => hand == Hand.Ranged && PistolEquipped;

        /// <summary>Switches hands (keys 1 / 2). Returns false when there is nothing to take.</summary>
        public bool SelectHand(Hand h)
        {
            if (h == Hand.Ranged && !PistolEquipped) return false;
            if (hand != h) { hand = h; Changed?.Invoke(); }
            return true;
        }

        void Awake()
        {
            // story level: start with empty hands and no backpack (everything is found on the way)
            if (StoryDirector.I != null && StoryDirector.I.startEmpty) { hasBackpack = false; return; }
            // test scene: pistol in the hand slot, a knife for melee (the rest is lying in the houses)
            ranged = new InvItem(ItemType.Pistol);
            melee = new InvItem(ItemType.Knife);
        }

        void Start()
        {
            if (StoryDirector.I != null) return;   // the story director places its own loot
            // body quad of the player: its alpha-clipped material is reused for the loot on the floor
            var anim = GetComponent<PlayerAnimator>();
            Renderer body = anim != null && anim.target != null ? anim.target : GetComponentInChildren<Renderer>();
            float ppu = 18f;
            if (body != null) ppu = 48f / Mathf.Max(0.01f, body.transform.lossyScale.x);
            ItemPickup.SpawnMeleeLoot(body, ppu);
        }

        public InvItem Get(SlotRef s)
        {
            switch (s.area)
            {
                case SlotArea.Grid: return grid[s.index];
                case SlotArea.Quick: return quick[s.index];
                case SlotArea.Melee: return melee;
                default: return ranged;
            }
        }

        void Set(SlotRef s, InvItem it)
        {
            if (it.count <= 0) it = InvItem.Empty;
            switch (s.area)
            {
                case SlotArea.Grid: grid[s.index] = it; break;
                case SlotArea.Quick: quick[s.index] = it; break;
                case SlotArea.Melee: melee = it; break;
                default: ranged = it; break;
            }
        }

        public bool CanPut(SlotArea a, InvItem it)
        {
            if (a == SlotArea.Grid && !hasBackpack && !it.IsEmpty) return false;
            if (a == SlotArea.Quick && ItemDB.NeedsBackpack(it.type)) return false;
            return Accepts(a, it);
        }

        public static bool Accepts(SlotArea a, InvItem it)
        {
            if (it.IsEmpty) return true;
            if (a == SlotArea.Melee) return ItemDB.IsMelee(it.type);
            if (a == SlotArea.Ranged) return ItemDB.IsRanged(it.type);
            return true;
        }

        // Drag and drop: move, merge stacks or swap. Returns false if the target slot can't take the item.
        public bool TryMove(SlotRef from, SlotRef to)
        {
            if (from.Same(to)) return false;
            var a = Get(from); var b = Get(to);
            if (a.IsEmpty) return false;
            if (!CanPut(to.area, a) || !CanPut(from.area, b)) return false;
            if (!b.IsEmpty && a.type == b.type && ItemDB.Stackable(a.type))
            {
                Set(to, new InvItem(a.type, a.count + b.count));
                Set(from, InvItem.Empty);
            }
            else { Set(to, a); Set(from, b); }

            if (to.area == SlotArea.Melee || to.area == SlotArea.Ranged)
                GameManager.I?.Log($"гравець взяв у руки: {ItemDB.Name(a.type).ToLower()}");
            else if (from.area == SlotArea.Melee || from.area == SlotArea.Ranged)
                GameManager.I?.Log($"гравець прибрав {ItemDB.Name(a.type).ToLower()} в інвентар");
            Changed?.Invoke();
            return true;
        }

        public int CountOf(ItemType t)
        {
            int n = 0;
            foreach (var it in grid) if (it.type == t) n += it.count;
            foreach (var it in quick) if (it.type == t) n += it.count;
            if (melee.type == t) n += melee.count;
            if (ranged.type == t) n += ranged.count;
            return n;
        }

        public bool Contains(ItemType t) => CountOf(t) > 0;

        // Weapons go to their empty hand slot first, stacks merge, the rest goes to the first free grid cell.
        public bool Add(ItemType t, int count = 1)
        {
            LastAddFail = null;
            if (t == ItemType.None || count <= 0) return false;
            if (ItemDB.NeedsBackpack(t) && !hasBackpack) { LastAddFail = $"{ItemDB.Name(t)}: нема куди покласти, потрібен рюкзак"; return false; }
            if (ItemDB.Stackable(t))
            {
                for (int i = 0; i < grid.Length; i++)
                    if (grid[i].type == t) { grid[i].count += count; Changed?.Invoke(); return true; }
                for (int i = 0; i < quick.Length; i++)
                    if (quick[i].type == t) { quick[i].count += count; Changed?.Invoke(); return true; }
            }
            else
            {
                if (ItemDB.IsMelee(t) && melee.IsEmpty) { melee = new InvItem(t); Changed?.Invoke(); return true; }
                if (ItemDB.IsRanged(t) && ranged.IsEmpty) { ranged = new InvItem(t); Changed?.Invoke(); return true; }
            }
            if (hasBackpack)
            {
                for (int i = 0; i < grid.Length; i++)
                    if (grid[i].IsEmpty) { grid[i] = new InvItem(t, count); Changed?.Invoke(); return true; }
            }
            if (!ItemDB.NeedsBackpack(t))   // pockets: the quick slots
                for (int i = 0; i < quick.Length; i++)
                    if (quick[i].IsEmpty) { quick[i] = new InvItem(t, count); Changed?.Invoke(); return true; }
            LastAddFail = hasBackpack ? "інвентар повний" : "кишені повні, потрібен рюкзак";
            return false;
        }

        public void GiveBackpack()
        {
            if (hasBackpack) return;
            hasBackpack = true;
            GameManager.I?.Log("рюкзак за плечима: тепер є місце для речей");
            Changed?.Invoke();
        }

        public void Remove(ItemType t, int count)
        {
            for (int pass = 0; pass < 2 && count > 0; pass++)
            {
                var arr = pass == 0 ? grid : quick;
                for (int i = arr.Length - 1; i >= 0 && count > 0; i--)
                {
                    if (arr[i].type != t) continue;
                    int take = Mathf.Min(count, arr[i].count);
                    arr[i].count -= take; count -= take;
                    if (arr[i].count <= 0) arr[i] = InvItem.Empty;
                }
            }
            Changed?.Invoke();
        }

        public void SetTotal(ItemType t, int value)
        {
            int cur = CountOf(t);
            if (value > cur) Add(t, value - cur);
            else if (value < cur) Remove(t, cur - value);
        }
    }
}
