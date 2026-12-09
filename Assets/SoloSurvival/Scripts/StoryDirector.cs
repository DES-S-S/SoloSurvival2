using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Level 01 "Дорога": story goals, loot, random zombies, the car and the ending cutscene.
    // Forest trail -> house (pistol + ammo) -> backpack -> road -> village (loot, zombies) -> petrol station (jerrycan)
    // -> the bridge is down -> trail through the forest -> car: F refuels it -> fade out, engine, "Далі ще буде...".
    // Set up by Solo Survival > Build Level 01. Runs before the other scripts so the inventory knows it starts empty.
    [DefaultExecutionOrder(-200)]
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector I { get; private set; }

        [Header("Start")]
        public bool startEmpty = true;

        [Header("Zombies (random spots, picked at the start of every session)")]
        public GameObject zombieTemplate;
        public Vector3[] villageSpots;
        public Vector3[] forestSpots;
        public Vector2Int villageCount = new Vector2Int(7, 9);
        public Vector2Int forestCount = new Vector2Int(3, 5);

        [Header("Places")]
        public EnterableHouse startHouse;
        public EnterableHouse shopHouse;
        public EnterableHouse[] villageHouses;
        public Vector3 roadPoint, villagePoint, stationPoint, bridgePoint, forestExit;
        public Transform car;
        public float carReach = 5f;

        [Header("Loot")]
        public Material pickupMaterial;
        public float pixelsPerUnit = 18f;
        public int startAmmo = 14;

        public string Goal { get; private set; } = "";

        PlayerController player;
        PlayerInventory inv;
        PlayerGun gun;
        GameManager gm;
        bool reachedRoad, reachedVillage, reachedStation, sawBridge, nearCar;
        AudioSource src;
        AudioClip refuelClip, engineClip;
        GUIStyle hintStyle, titleStyle, smallStyle;

        // cutscene
        enum Phase { Play, Refuel, Fade, Drive, Title }
        Phase phase = Phase.Play;
        float phaseT, fade;

        void Awake()
        {
            I = this;
            SpawnZombies();
        }

        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            gm = GameManager.I;
            player = FindAnyObjectByType<PlayerController>();
            if (player != null) { inv = player.GetComponent<PlayerInventory>(); gun = player.GetComponent<PlayerGun>(); }
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            refuelClip = Resources.Load<AudioClip>("StoryAudio/refuel");
            engineClip = Resources.Load<AudioClip>("StoryAudio/engine_drive");
            SpawnLoot();
            gm?.Log("гравець прокинувся в лісі на стежці");
        }

        // ---------------------------------------------------------------- setup
        void SpawnZombies()
        {
            if (zombieTemplate == null) return;
            zombieTemplate.SetActive(false);
            int n = 0;
            foreach (var p in Pick(villageSpots, Random.Range(villageCount.x, villageCount.y + 1))) Zombie(p, "Zombie_Village_" + (++n));
            n = 0;
            foreach (var p in Pick(forestSpots, Random.Range(forestCount.x, forestCount.y + 1))) Zombie(p, "Zombie_Forest_" + (++n));
        }

        void Zombie(Vector3 p, string name)
        {
            var z = Instantiate(zombieTemplate, new Vector3(p.x, zombieTemplate.transform.position.y, p.z), Quaternion.Euler(0f, Random.Range(0, 360f), 0f), zombieTemplate.transform.parent);
            z.name = name;
            var ai = z.GetComponent<EnemyAI>();
            if (ai != null) { ai.route = null; ai.startDelay = 0f; ai.offset = Vector3.zero; }
            z.SetActive(true);
        }

        static List<Vector3> Pick(Vector3[] spots, int count)
        {
            var list = new List<Vector3>(spots ?? new Vector3[0]);
            for (int i = 0; i < list.Count; i++) { int j = Random.Range(i, list.Count); (list[i], list[j]) = (list[j], list[i]); }
            if (count < list.Count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        void SpawnLoot()
        {
            if (pickupMaterial == null) return;
            if (startHouse != null)
            {
                Drop(ItemType.Pistol, 1, startHouse.RandomInteriorPoint(1.2f));
                Drop(ItemType.Ammo, startAmmo, startHouse.RandomInteriorPoint(1.2f));
            }
            if (shopHouse != null)
            {
                Drop(ItemType.Jerrycan, 1, shopHouse.RandomInteriorPoint(1.0f));
                Drop(ItemType.Ammo, Random.Range(5, 9), shopHouse.RandomInteriorPoint(1.0f));
            }
            // village: a bit of everything, not in every house
            ItemType[] melee = { ItemType.Knife, ItemType.Machete, ItemType.Axe, ItemType.Crowbar, ItemType.Stick };
            var meleeLeft = new List<ItemType>(melee);
            if (villageHouses == null) return;
            foreach (var h in villageHouses)
            {
                if (h == null) continue;
                int items = Random.value < 0.25f ? 0 : Random.value < 0.75f ? 1 : 2;
                for (int i = 0; i < items; i++)
                {
                    if (meleeLeft.Count > 0 && Random.value < 0.4f)
                    {
                        int k = Random.Range(0, meleeLeft.Count);
                        Drop(meleeLeft[k], 1, h.RandomInteriorPoint(1.2f));
                        meleeLeft.RemoveAt(k);
                    }
                    else Drop(ItemType.Ammo, Random.Range(4, 9), h.RandomInteriorPoint(1.2f));
                }
            }
        }

        void Drop(ItemType t, int count, Vector3 p)
        {
            var pick = ItemPickup.Spawn(t, p, pickupMaterial, pixelsPerUnit);
            pick.count = count;
        }

        // ---------------------------------------------------------------- goals
        void Update()
        {
            if (player == null || gm == null) return;
            if (phase != Phase.Play) { Cutscene(); return; }
            if (gm.IsOver) return;

            Vector3 p = player.transform.position;
            bool hasPistol = inv != null && inv.Contains(ItemType.Pistol);
            bool hasCan = inv != null && inv.Contains(ItemType.Jerrycan);

            if (!reachedRoad && Flat(p - roadPoint).magnitude < 9f) { reachedRoad = true; gm.Log("гравець вийшов до дороги"); }
            if (!reachedVillage && p.x > villagePoint.x && Mathf.Abs(p.z - villagePoint.z) < 22f) { reachedVillage = true; reachedRoad = true; gm.Log("гравець зайшов у селище"); gm.ShowHint("Селище", 2f); }
            if (!reachedStation && Flat(p - stationPoint).magnitude < 14f) { reachedStation = true; gm.Log("гравець дійшов до АЗС"); }
            if (!sawBridge && Flat(p - bridgePoint).magnitude < 12f)
            {
                sawBridge = true;
                gm.Log("міст обвалився, дорогою далі не пройти");
                gm.ShowHint("Міст обвалився. Треба шукати обхід через ліс", 3f);
            }

            if (!hasPistol && !gm.HasLoot) Goal = "Огляньте дім біля стежки";
            else if (!gm.HasLoot) Goal = "Візьміть рюкзак біля дому";
            else if (!reachedRoad) Goal = "Йдіть стежкою до дороги";
            else if (!hasCan && !reachedStation) Goal = "Пройдіть селище до АЗС (у домах є припаси)";
            else if (!hasCan) Goal = "Знайдіть каністру з бензином на АЗС";
            else if (!nearCar && Flat(p - forestExit).magnitude > 12f) Goal = "Далі міст обвалений: йдіть стежкою від АЗС через ліс до дороги";
            else Goal = "Заправте машину (F)";

            nearCar = car != null && Flat(p - car.position).magnitude < carReach;
            if (nearCar && !InventoryUI.IsOpen && GameInput.InteractPressed())
            {
                if (hasCan) StartRefuel();
                else gm.ShowHint("Бак порожній. Потрібна каністра з бензином", 2.5f);
            }
        }

        // ---------------------------------------------------------------- ending
        void StartRefuel()
        {
            inv.Remove(ItemType.Jerrycan, 1);
            gm.EndStory();
            phase = Phase.Refuel; phaseT = 0f;
            if (refuelClip != null) src.PlayOneShot(refuelClip, 0.9f);
        }

        void Cutscene()
        {
            phaseT += Time.deltaTime;
            switch (phase)
            {
                case Phase.Refuel:
                    if (phaseT > 2.2f) { phase = Phase.Fade; phaseT = 0f; }
                    break;
                case Phase.Fade:
                    fade = Mathf.Clamp01(phaseT / 1.6f);
                    if (phaseT > 1.7f)
                    {
                        phase = Phase.Drive; phaseT = 0f;
                        if (engineClip != null) src.PlayOneShot(engineClip, 1f);
                        AudioListener.volume = 1f;
                    }
                    break;
                case Phase.Drive:
                    fade = 1f;
                    if (phaseT > 4.6f) { phase = Phase.Title; phaseT = 0f; }
                    break;
                case Phase.Title:
                    if (phaseT > 1.5f && GameInput.RestartPressed())
                        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                    break;
            }
        }

        void OnGUI()
        {
            Styles();
            float k = Mathf.Clamp(Screen.height / 720f, 0.75f, 2f);

            if (phase == Phase.Play && nearCar && !InventoryUI.IsOpen && gm != null && !gm.IsOver)
            {
                bool hasCan = inv != null && inv.Contains(ItemType.Jerrycan);
                string text = hasCan ? "Натисніть F, щоб заправити машину" : "Машина без пального (F)";
                hintStyle.fontSize = Mathf.RoundToInt(15f * k);
                Vector2 size = hintStyle.CalcSize(new GUIContent(text)) + new Vector2(24f, 10f) * k;
                GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.78f, size.x, size.y), text, hintStyle);
            }

            if (phase == Phase.Refuel)
            {
                hintStyle.fontSize = Mathf.RoundToInt(15f * k);
                string text = "Заправка...";
                Vector2 size = hintStyle.CalcSize(new GUIContent(text)) + new Vector2(24f, 10f) * k;
                GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.78f, size.x, size.y), text, hintStyle);
            }

            if (fade > 0f)
            {
                var c = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = c;
            }

            if (phase == Phase.Title)
            {
                float a = Mathf.Clamp01(phaseT / 1.2f);
                var c = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                titleStyle.fontSize = Mathf.RoundToInt(30f * k);
                GUI.Label(new Rect(0, Screen.height * 0.42f, Screen.width, 50f * k), "Далі ще буде...", titleStyle);
                if (phaseT > 1.5f)
                {
                    smallStyle.fontSize = Mathf.RoundToInt(14f * k);
                    string stats = gm != null ? $"Час: {gm.TimeSinceStart / 60f:0}:{gm.TimeSinceStart % 60f:00}   Вбито зомбі: {gm.Kills}\nR: почати заново" : "R: почати заново";
                    GUI.Label(new Rect(0, Screen.height * 0.42f + 60f * k, Screen.width, 50f * k), stats, smallStyle);
                }
                GUI.color = c;
            }
        }

        void Styles()
        {
            if (hintStyle != null) return;
            hintStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            hintStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color(0.92f, 0.9f, 0.84f);
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter };
            smallStyle.normal.textColor = new Color(0.75f, 0.74f, 0.7f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            if (villageSpots != null) foreach (var p in villageSpots) Gizmos.DrawWireSphere(p, 0.6f);
            Gizmos.color = new Color(1f, 0.5f, 0f);
            if (forestSpots != null) foreach (var p in forestSpots) Gizmos.DrawWireSphere(p, 0.6f);
        }
    }
}
