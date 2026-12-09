using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // An item lying on the floor (melee weapons in the houses). Walk over it to put it into the inventory.
    public class ItemPickup : MonoBehaviour
    {
        public ItemType type;
        public int count = 1;
        public float radius = 1.2f;

        PlayerInventory inv;
        bool fullWarned;
        Renderer glow;
        MaterialPropertyBlock glowBlock;
        float phase;

        static Material pickupMat, glowMat;
        static bool matsLoaded;
        static Texture2D glowTex;

        // Own materials (Resources/Env, made by the editor script PickupMaterials): alpha-clipped unlit icon + soft glow.
        static void LoadMats()
        {
            if (matsLoaded) return;
            matsLoaded = true;
            pickupMat = Resources.Load<Material>("Env/PX_Pickup");
            glowMat = Resources.Load<Material>("Env/PX_PickupGlow");
            glowTex = Resources.Load<Texture2D>("Env/pickup_glow");
        }

        void Start()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) inv = pc.GetComponent<PlayerInventory>();
        }

        void Update()
        {
            if (glow != null)
            {
                phase += Time.deltaTime;
                float a = 0.32f + 0.18f * Mathf.Sin(phase * 3.2f);
                glowBlock.SetColor("_BaseColor", new Color(1f, 0.92f, 0.62f, a));
                glow.SetPropertyBlock(glowBlock);
            }
            if (inv == null) return;
            Vector3 d = inv.transform.position - transform.position; d.y = 0f;
            if (d.magnitude > radius) { fullWarned = false; return; }
            if (inv.Add(type, count))
            {
                if (type == ItemType.Pistol)   // a found pistol comes with a loaded magazine
                {
                    var gun = inv.GetComponent<PlayerGun>();
                    if (gun != null && gun.inMag == 0) gun.inMag = gun.magazineSize;
                    GameManager.I?.ShowHint("Пістолет: натисніть 2, щоб взяти в руки", 2.5f);
                    GameManager.I?.Log("гравець підібрав: пістолет");
                    Destroy(gameObject);
                    return;
                }
                GameManager.I?.Log(type == ItemType.Ammo ? $"гравець підібрав патрони (+{count})" : $"гравець підібрав: {ItemDB.Name(type).ToLower()}");
                GameManager.I?.ShowHint(type == ItemType.Ammo ? $"Патрони +{count}" : ItemDB.Name(type), 1.6f);
                Destroy(gameObject);
            }
            else if (!fullWarned)
            {
                fullWarned = true;
                GameManager.I?.Log(inv.LastAddFail ?? "інвентар повний");
                GameManager.I?.ShowHint(inv.LastAddFail ?? "Інвентар повний", 2.5f);
            }
        }

        // Puts the melee weapons into random houses (different houses while there are enough).
        public static void SpawnMeleeLoot(Renderer lookFrom, float pixelsPerUnit)
        {
            var houses = new List<EnterableHouse>(EnterableHouse.All);
            if (houses.Count == 0 || lookFrom == null) return;
            ItemType[] loot = { ItemType.Machete, ItemType.Axe, ItemType.Crowbar, ItemType.Stick };
            var pool = new List<EnterableHouse>();
            foreach (var t in loot)
            {
                if (pool.Count == 0) pool.AddRange(houses);
                var h = pool[Random.Range(0, pool.Count)];
                pool.Remove(h);
                Spawn(t, h.RandomInteriorPoint(1.0f), lookFrom.sharedMaterial, pixelsPerUnit);
                Debug.Log($"[Хвиля] {ItemDB.Name(t).ToLower()} лежить у {h.name}");
            }
        }

        public static ItemPickup Spawn(ItemType t, Vector3 pos, Material mat, float pixelsPerUnit)
        {
            LoadMats();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Pickup_" + ItemDB.Key(t);
            Destroy(q.GetComponent<Collider>());
            float size = 16f / pixelsPerUnit * 1.25f;
            q.transform.position = new Vector3(pos.x, 0.13f, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = pickupMat != null ? pickupMat : mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var icon = ItemDB.Icon(t);
            if (icon != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetTexture("_BaseMap", icon);
                block.SetTexture("_MainTex", icon);
                block.SetVector("_BaseMap_ST", new Vector4(1f, 1f, 0f, 0f));
                block.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
                r.SetPropertyBlock(block);
            }
            var p = q.AddComponent<ItemPickup>();
            p.type = t;
            p.phase = Random.value * 6f;

            // soft pulsing glow under the item so it can be found on a dark floor
            if (glowMat != null && glowTex != null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                g.name = "Glow";
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(q.transform, false);
                g.transform.localPosition = new Vector3(0f, 0f, 0.05f);   // just below the icon (local z points down)
                g.transform.localRotation = Quaternion.identity;
                g.transform.localScale = new Vector3(1.9f, 1.9f, 1f);
                p.glow = g.GetComponent<MeshRenderer>();
                p.glow.sharedMaterial = glowMat;
                p.glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.glow.receiveShadows = false;
                p.glowBlock = new MaterialPropertyBlock();
                p.glowBlock.SetTexture("_BaseMap", glowTex);
            }
            return p;
        }
    }
}
