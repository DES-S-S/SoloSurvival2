using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Build Level 01 (Road).
    // Makes Scenes/Level_01_Road.unity from a copy of the test village (player, camera, lights, UI, balance),
    // removes the test layout and builds the story level from Art/Level01 (made by Tools/make_level01.py):
    // ground chunks, houses, petrol station, car, trees, bushes, invisible borders (map edges, river, north forest)
    // and the StoryDirector with zombie spots. Puts the level first in the build.
    public static class Level01Builder
    {
        const string SourceScene = "Assets/SoloSurvival/Scenes/Blockout_Village.unity";
        public const string ScenePath = "Assets/SoloSurvival/Scenes/Level_01_Road.unity";
        const string Art = "Assets/SoloSurvival/Art/Level01";
        const string MatDir = "Assets/SoloSurvival/Materials/Level01";
        const float PPU = 18f;

        [System.Serializable] class V2 { public float x, z; }
        [System.Serializable] class HouseItem { public string name; public float x, z; public int kind; public string tag; }
        [System.Serializable] class TreeItem { public string type; public float x, z; public bool collide; }
        [System.Serializable] class BushItem { public string type; public float x, z; }
        [System.Serializable] class Canopy { public float x, z, w, d; }
        [System.Serializable] class MapInfo { public float w, h, chunk, northLimit, riverX0, riverX1; }
        [System.Serializable]
        class Data
        {
            public MapInfo map;
            public float[] start, backpack, car, roadPoint, villagePoint, stationPoint, bridgePoint, forestExit;
            public HouseItem[] houses;
            public Canopy canopy;
            public float[][] pumps, zombiesVillage, zombiesForest;
            public TreeItem[] trees;
            public BushItem[] bushes;
        }

        [MenuItem("Solo Survival/Build Level 01 (Road)")]
        public static void Build()
        {
            var jsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/level01.json");
            if (jsonAsset == null) { Debug.LogError("[Solo Survival] Art/Level01/level01.json not found"); return; }
            var d = Parse(jsonAsset.text);

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.CopyAsset(SourceScene, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EnvironmentBuilder.Folder("Assets/SoloSurvival/Materials", "Level01");

            // ---------- clear the test layout, keep player, camera, lights, UI, game manager
            var level = GameObject.Find("Level");
            var keepBackpack = GameObject.Find("Level/Backpack");
            if (keepBackpack != null) keepBackpack.transform.SetParent(null);
            if (level != null) Object.DestroyImmediate(level);
            level = new GameObject("Level");
            foreach (var n in new[] { "WeaponSpawner", "AmmoBox" })
            { var o = GameObject.Find(n); if (o != null) Object.DestroyImmediate(o); }
            foreach (var pick in Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(pick.gameObject);
            foreach (var w in Object.FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(w.gameObject);

            // zombie template: one zombie of the old wave, the rest and the routes go
            var wave = GameObject.Find("Wave");
            GameObject template = null;
            var zombiesRoot = new GameObject("Zombies");
            if (wave != null)
            {
                var enemies = wave.GetComponentsInChildren<EnemyAI>(true);
                if (enemies.Length > 0)
                {
                    template = enemies[0].gameObject;
                    template.transform.SetParent(zombiesRoot.transform, true);
                    template.name = "ZombieTemplate";
                    var ai = template.GetComponent<EnemyAI>();
                    ai.route = null; ai.startDelay = 0f; ai.offset = Vector3.zero;
                    template.SetActive(false);
                }
                Object.DestroyImmediate(wave);
            }

            // ---------- ground chunks
            var groundRoot = new GameObject("Ground");
            groundRoot.transform.SetParent(level.transform, false);
            int cxN = Mathf.RoundToInt(d.map.w / d.map.chunk), czN = Mathf.RoundToInt(d.map.h / d.map.chunk);
            for (int cx = 0; cx < cxN; cx++)
                for (int cz = 0; cz < czN; cz++)
                {
                    string path = $"{Art}/l1_ground_{cx}_{cz}.png";
                    EnvironmentBuilder.SetupTexture(path, TextureWrapMode.Clamp, 2048);
                    var m = EnvironmentBuilder.Mat($"{MatDir}/PX_L1_Ground_{cx}_{cz}.mat", EnvironmentBuilder.Load(path), false);
                    var q = Quad(groundRoot.transform, $"Ground_{cx}_{cz}", new Vector3(cx * d.map.chunk + d.map.chunk / 2f, 0.004f, cz * d.map.chunk + d.map.chunk / 2f), new Vector2(d.map.chunk, d.map.chunk), m);
                    q.receiveShadows = true;
                }

            // ---------- houses
            var housesRoot = new GameObject("Houses").transform;
            housesRoot.SetParent(level.transform, false);
            EnterableHouse startHouse = null, shop = null;
            var village = new List<EnterableHouse>();
            int seed = 500;
            foreach (var h in d.houses)
            {
                var eh = HouseBuilder.BuildHouse(housesRoot, h.name, new Vector3(h.x, 0f, h.z), h.kind, seed++);
                if (eh == null) continue;
                if (h.tag == "start") startHouse = eh;
                else if (h.tag == "shop") shop = eh;
                else village.Add(eh);
            }

            // ---------- petrol station: canopy over two pumps
            var station = new GameObject("PetrolStation").transform;
            station.SetParent(level.transform, false);
            var mCanopy = SpriteMat("canopy", true);
            var c = d.canopy;
            var canopy = Quad(station, "Canopy", new Vector3(c.x, 3.0f, c.z), new Vector2(c.w, c.d), mCanopy);
            var cf = canopy.gameObject.AddComponent<TreeCanopy>();
            cf.trunkBase = new Vector3(c.x, 0f, c.z - c.d / 2f);
            cf.crownSize = new Vector2(c.w * 1.05f, c.d * 1.05f);
            cf.fadedAlpha = 0.3f;
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    Solid(station, "Pillar", new Vector3(c.x + sx * (c.w / 2f - 0.6f), 1.5f, c.z + sz * (c.d / 2f - 0.6f)), new Vector3(0.4f, 3f, 0.4f));
            var mPump = SpriteMat("fuel_pump", true);
            int pi = 0;
            foreach (var p in d.pumps)
            {
                var pump = Quad(station, "FuelPump_" + (++pi), new Vector3(p[0], 0.5f, p[1] + 30f / PPU / 2f - 2f / PPU), new Vector2(18f / PPU, 30f / PPU), mPump);
                Solid(station, "PumpBlock_" + pi, new Vector3(p[0], 1f, p[1] + 0.3f), new Vector3(0.8f, 2f, 0.6f));
            }

            // ---------- the car
            var carGo = new GameObject("Car");
            carGo.transform.SetParent(level.transform, false);
            carGo.transform.position = new Vector3(d.car[0], 0f, d.car[1]);
            var mCar = SpriteMat("car_suv", true);
            float cw = 140f / PPU, ch = 66f / PPU;
            Quad(carGo.transform, "CarSprite", new Vector3(d.car[0], 0.55f, d.car[1] + ch / 2f - 2f / PPU), new Vector2(cw, ch), mCar);
            Solid(carGo.transform, "CarBody", new Vector3(d.car[0], 1f, d.car[1] + 0.9f), new Vector3(cw * 0.92f, 2f, 1.6f));

            // ---------- trees and bushes
            var treesRoot = new GameObject("Trees").transform;
            treesRoot.SetParent(level.transform, false);
            int ti = 0;
            foreach (var t in d.trees) EnvironmentBuilder.MakeTree(treesRoot, t.type, t.x, t.z, t.collide, ti++);
            var bushRoot = new GameObject("Bushes").transform;
            bushRoot.SetParent(level.transform, false);
            int bi = 0;
            foreach (var b in d.bushes) EnvironmentBuilder.MakeBush(bushRoot, b.type, b.x, b.z, bi++);

            // ---------- invisible borders: map edges, the dense forest in the north, the river
            var borders = new GameObject("Borders").transform;
            borders.SetParent(level.transform, false);
            float W = d.map.w, H = d.map.h;
            Solid(borders, "West", new Vector3(-0.5f, 1.5f, H / 2f), new Vector3(1f, 3f, H + 2f));
            Solid(borders, "East", new Vector3(W + 0.5f, 1.5f, H / 2f), new Vector3(1f, 3f, H + 2f));
            Solid(borders, "South", new Vector3(W / 2f, 1.5f, -0.5f), new Vector3(W + 2f, 3f, 1f));
            Solid(borders, "NorthForest", new Vector3(W / 2f, 1.5f, d.map.northLimit + 0.5f), new Vector3(W + 2f, 3f, 1f));
            Solid(borders, "River", new Vector3((d.map.riverX0 + d.map.riverX1) / 2f, 1.5f, H / 2f), new Vector3(d.map.riverX1 - d.map.riverX0, 3f, H + 2f), false);

            // ---------- backpack next to the first house
            if (keepBackpack != null)
            {
                keepBackpack.transform.SetParent(level.transform, true);
                keepBackpack.transform.position = new Vector3(d.backpack[0], keepBackpack.transform.position.y, d.backpack[1]);
            }

            // ---------- player, camera, game manager
            var player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null) player.transform.position = new Vector3(d.start[0], player.transform.position.y, d.start[1]);
            if (player != null) { player.minBounds = new Vector2(0.8f, 0.8f); player.maxBounds = new Vector2(W - 0.8f, d.map.northLimit); EditorUtility.SetDirty(player); }
            var cam = Object.FindAnyObjectByType<CameraFollow>(FindObjectsInactive.Include);
            if (cam != null)
            {
                cam.mapMin = new Vector2(0f, 0f);
                cam.mapMax = new Vector2(W, H);
                if (player != null) cam.transform.position = new Vector3(d.start[0], cam.transform.position.y, d.start[1]);
            }
            var gm = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
            if (gm != null)
            {
                gm.loot = keepBackpack != null ? keepBackpack.GetComponent<LootPickup>() : null;
                gm.exitZone = null;
            }

            // ---------- story director
            var dirGo = new GameObject("StoryDirector");
            var dir = dirGo.AddComponent<StoryDirector>();
            dir.zombieTemplate = template;
            dir.villageSpots = Points(d.zombiesVillage);
            dir.forestSpots = Points(d.zombiesForest);
            dir.startHouse = startHouse;
            dir.shopHouse = shop;
            dir.villageHouses = village.ToArray();
            dir.roadPoint = V(d.roadPoint); dir.villagePoint = V(d.villagePoint); dir.stationPoint = V(d.stationPoint);
            dir.bridgePoint = V(d.bridgePoint); dir.forestExit = V(d.forestExit);
            dir.car = carGo.transform;
            var playerQuad = player != null ? player.GetComponentInChildren<Renderer>(true) : null;
            dir.pickupMaterial = playerQuad != null ? playerQuad.sharedMaterial : null;

            EnvironmentBuilder.ApplyLook();
            AddToBuild();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Solo Survival] Level 01 built: {d.houses.Length} houses, {ti} trees, {bi} bushes, {dir.villageSpots.Length} + {dir.forestSpots.Length} zombie spots. Press Play.");
        }

        static void AddToBuild()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(s);
            if (!list.Exists(s => s.path == SourceScene)) list.Add(new EditorBuildSettingsScene(SourceScene, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static Material SpriteMat(string name, bool transparent)
        {
            string path = $"{Art}/{name}.png";
            EnvironmentBuilder.SetupTexture(path, TextureWrapMode.Clamp, 512);
            return EnvironmentBuilder.Mat($"{MatDir}/PX_L1_{name}.mat", EnvironmentBuilder.Load(path), transparent);
        }

        static MeshRenderer Quad(Transform parent, string name, Vector3 pos, Vector2 size, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        // Invisible solid box. Obstacle = also blocks bullets and zombie sight (not for the river: you can shoot across it).
        static GameObject Solid(Transform parent, string name, Vector3 pos, Vector3 size, bool obstacle = true)
        {
            var b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = pos;
            b.transform.localScale = size;
            b.AddComponent<BoxCollider>();
            if (obstacle) b.AddComponent<Obstacle>();
            return b;
        }

        static Vector3 V(float[] p) => p != null && p.Length >= 2 ? new Vector3(p[0], 0f, p[1]) : Vector3.zero;

        static Vector3[] Points(float[][] list)
        {
            var r = new Vector3[list != null ? list.Length : 0];
            for (int i = 0; i < r.Length; i++) r[i] = V(list[i]);
            return r;
        }

        // JsonUtility can't read arrays of arrays, so turn [[x, z], ...] into flat lists first.
        static Data Parse(string json)
        {
            var d = JsonUtility.FromJson<Data>(json);
            d.pumps = Pairs(json, "pumps");
            d.zombiesVillage = Pairs(json, "zombiesVillage");
            d.zombiesForest = Pairs(json, "zombiesForest");
            return d;
        }

        static float[][] Pairs(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"");
            if (i < 0) return new float[0][];
            int start = json.IndexOf('[', i);
            int depth = 0, end = start;
            for (int k = start; k < json.Length; k++)
            {
                if (json[k] == '[') depth++;
                else if (json[k] == ']') { depth--; if (depth == 0) { end = k; break; } }
            }
            var inner = json.Substring(start + 1, end - start - 1);
            var res = new List<float[]>();
            foreach (var part in inner.Split(new[] { "], [", "],[" }, System.StringSplitOptions.None))
            {
                var nums = part.Trim('[', ']', ' ').Split(',');
                if (nums.Length < 2) continue;
                res.Add(new[] { float.Parse(nums[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(nums[1], System.Globalization.CultureInfo.InvariantCulture) });
            }
            return res.ToArray();
        }
    }
}
