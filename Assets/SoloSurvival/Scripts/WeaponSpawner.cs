using UnityEngine;

namespace SoloSurvival
{
    // On every start puts a box of ammo (and, if enabled, a pistol) into one random house.
    public class WeaponSpawner : MonoBehaviour
    {
        public Material pistolMaterial;
        public Material ammoMaterial;
        public float pixelsPerUnit = 18f;
        [Tooltip("Off: the player already has the pistol from the start")] public bool spawnPistol = false;
        public int roundsInPistol = 2;
        public int roundsInBox = 6;
        public AudioClip pickupClip;

        void Start()
        {
            if (EnterableHouse.All.Count == 0) return;
            var house = EnterableHouse.All[Random.Range(0, EnterableHouse.All.Count)];
            Vector3 a = house.RandomInteriorPoint();
            Vector3 b = house.RandomInteriorPoint();
            for (int i = 0; i < 10 && Vector3.Distance(a, b) < 1.5f; i++) b = house.RandomInteriorPoint();

            var bal = GameManager.Balance;
            if (bal != null) roundsInBox = bal.ammoBoxRounds;
            if (spawnPistol) Spawn("Pistol", a, pistolMaterial, 16f, PickupKind.Pistol, roundsInPistol);
            Spawn("AmmoBox", b, ammoMaterial, 12f, PickupKind.Ammo, roundsInBox);
            Debug.Log($"[Хвиля] патрони лежать у {house.name}");
        }

        void Spawn(string name, Vector3 pos, Material m, float pixels, PickupKind kind, int rounds)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            float size = pixels / pixelsPerUnit;
            q.transform.position = new Vector3(pos.x, 0.12f, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, Random.Range(0, 4) * 90f, 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = q.AddComponent<WeaponPickup>();
            p.kind = kind;
            p.rounds = rounds;
            p.pickupClip = pickupClip;
        }
    }
}
