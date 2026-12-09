using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Build Blockout Scene.
    // Builds the night village (variant C) from grey blocks, the player, two wave groups,
    // bushes, backpack, exit, camera and lights, and saves it as a scene.
    public static class BlockoutSceneBuilder
    {
        const string Root = "Assets/SoloSurvival";
        const string ScenePath = Root + "/Scenes/Blockout_Village.unity";
        const string MatDir = Root + "/Materials";

        // Layout is in "map pixels" (640 x 600, y goes down) like the paper sketch; 10 px = 1 m.
        static Vector3 P(float x, float y, float height = 0f) => new Vector3(x / 10f, height, 60f - y / 10f);

        [MenuItem("Solo Survival/Build Blockout Scene")]
        public static void Build()
        {
            if (!EditorUtility.DisplayDialog("Build Blockout Scene",
                "Це збере сцену Blockout_Village з нуля і зітре всі зміни в ній (пікселізація, будинки, звуки в об'єктах). Продовжити?",
                "Так, зібрати заново", "Скасувати")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var matGround = Mat("Ground", new Color(0.30f, 0.32f, 0.27f));
            var matSquare = Mat("Square", new Color(0.32f, 0.33f, 0.30f));
            var matHouse = Mat("House", new Color(0.55f, 0.54f, 0.51f));
            var matBush = Mat("Bush", new Color(0.30f, 0.52f, 0.27f));
            var matExit = Mat("Exit", new Color(0.18f, 0.42f, 0.25f));
            var matLoot = Mat("Loot", new Color(0.95f, 0.78f, 0.27f));
            var matPlayer = Mat("Player", new Color(0.18f, 0.53f, 0.87f));
            var matEnemy = Mat("Enemy", new Color(0.84f, 0.15f, 0.24f));

            // --- level ---
            var level = new GameObject("Level").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(level);
            ground.transform.position = new Vector3(32f, 0f, 30f);
            ground.transform.localScale = new Vector3(9f, 1f, 9f);
            ground.GetComponent<Renderer>().sharedMaterial = matGround;

            Flat("Square", level, P(240 + 80, 210 + 70, 0.01f), new Vector3(16f, 0.02f, 14f), matSquare);

            var houses = new GameObject("Houses").transform; houses.SetParent(level);
            float[,] h = { { 140, 100 }, { 430, 100 }, { 80, 250 }, { 490, 250 }, { 140, 410 }, { 430, 410 } };
            for (int i = 0; i < h.GetLength(0); i++)
            {
                var house = GameObject.CreatePrimitive(PrimitiveType.Cube);
                house.name = "House_" + (i + 1);
                house.transform.SetParent(houses);
                house.transform.position = P(h[i, 0] + 35, h[i, 1] + 27.5f, 1.5f);
                house.transform.localScale = new Vector3(7f, 3f, 5.5f);
                house.GetComponent<Renderer>().sharedMaterial = matHouse;
                house.AddComponent<Obstacle>();
                GameObjectUtility.SetStaticEditorFlags(house, StaticEditorFlags.BatchingStatic);
            }

            var bushes = new GameObject("Bushes").transform; bushes.SetParent(level);
            float[,] b = { { 60, 130 }, { 570, 380 }, { 570, 450 }, { 300, 490 }, { 350, 520 }, { 70, 530 }, { 250, 140 }, { 395, 300 }, { 40, 330 } };
            for (int i = 0; i < b.GetLength(0); i++)
            {
                var bush = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bush.name = "Bush_" + (i + 1);
                bush.transform.SetParent(bushes);
                bush.transform.position = P(b[i, 0], b[i, 1], 0.6f);
                bush.transform.localScale = new Vector3(4.4f, 0.6f, 4.4f);
                bush.GetComponent<Renderer>().sharedMaterial = matBush;
                Object.DestroyImmediate(bush.GetComponent<Collider>()); // walkable
                bush.AddComponent<Bush>().radius = 2.2f;
            }

            var exitGo = Flat("Exit", level, P(440 + 70, 565 + 17.5f, 0.02f), new Vector3(14f, 0.04f, 3.5f), matExit);
            var exit = exitGo.AddComponent<ExitZone>();
            exit.size = new Vector3(14f, 4f, 3.5f);

            var lootGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lootGo.name = "Backpack";
            lootGo.transform.SetParent(level);
            lootGo.transform.position = P(175, 487, 0.4f);
            lootGo.transform.localScale = Vector3.one * 0.8f;
            lootGo.GetComponent<Renderer>().sharedMaterial = matLoot;
            Object.DestroyImmediate(lootGo.GetComponent<Collider>());
            var loot = lootGo.AddComponent<LootPickup>();

            // --- player ---
            var playerGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            playerGo.name = "Player";
            playerGo.transform.position = P(320, 300, 1f);
            playerGo.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            playerGo.GetComponent<Renderer>().sharedMaterial = matPlayer;
            Object.DestroyImmediate(playerGo.GetComponent<Collider>());
            var pcc = playerGo.AddComponent<CharacterController>();
            pcc.center = Vector3.zero; pcc.height = 2f; pcc.radius = 0.5f;
            playerGo.AddComponent<AudioSource>().playOnAwake = false;
            var player = playerGo.AddComponent<PlayerController>();
            Nose(playerGo.transform, matPlayer);

            var lightGo = new GameObject("PlayerLight");
            lightGo.transform.SetParent(playerGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 4f, 0f);
            var pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point; pl.range = 22f; pl.intensity = 12f; pl.color = new Color(1f, 0.92f, 0.78f);

            // --- wave ---
            var wave = new GameObject("Wave").transform;
            var route1 = Route("Route_Group1", wave, new[] { new Vector2(230, -10), new Vector2(230, 60), new Vector2(110, 180), new Vector2(50, 300), new Vector2(110, 370), new Vector2(110, 490), new Vector2(250, 560), new Vector2(200, 640) });
            var route2 = Route("Route_Group2", wave, new[] { new Vector2(420, -10), new Vector2(420, 60), new Vector2(530, 180), new Vector2(600, 320), new Vector2(520, 380), new Vector2(560, 520), new Vector2(400, 560), new Vector2(300, 640) });
            route2.gizmoColor = new Color(1f, 0.45f, 0.2f, 0.8f);

            var g1 = new[] { new Vector3(0, 0, 0), new Vector3(-2.2f, 0, -1f), new Vector3(2.2f, 0, -1f) };
            var g2 = new[] { new Vector3(0, 0, 0), new Vector3(2f, 0, -1.2f) };
            for (int k = 0; k < g1.Length; k++) Enemy($"Enemy_G1_{k + 1}", wave, route1, g1[k], k * 0.6f, k, matEnemy);
            for (int k = 0; k < g2.Length; k++) Enemy($"Enemy_G2_{k + 1}", wave, route2, g2[k], 2f + k * 0.6f, k, matEnemy);

            // --- camera and lights ---
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 31f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            camGo.transform.position = new Vector3(32f, 50f, 30f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            camGo.AddComponent<AudioListener>();

            var sunGo = new GameObject("Moonlight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.9f;
            sun.color = new Color(0.55f, 0.62f, 0.85f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(60f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.42f);

            // --- game manager ---
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            gm.player = player;
            gm.loot = loot;
            gm.exitZone = exit;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Selection.activeGameObject = gmGo;
            Debug.Log("[Solo Survival] Blockout scene built: " + ScenePath + ". Press Play.");
        }

        static GameObject Flat(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void Nose(Transform body, Material m)
        {
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            nose.transform.SetParent(body, false);
            nose.transform.localPosition = new Vector3(0f, 0.3f, 0.55f);
            nose.transform.localScale = new Vector3(0.3f, 0.3f, 0.4f);
            nose.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(nose.GetComponent<Collider>());
        }

        static WaveRoute Route(string name, Transform parent, Vector2[] pts)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            var r = go.AddComponent<WaveRoute>();
            for (int i = 0; i < pts.Length; i++)
            {
                var wp = new GameObject("Point_" + i).transform;
                wp.SetParent(go.transform);
                wp.position = P(pts[i].x, pts[i].y, 1f);
                r.points.Add(wp);
            }
            return r;
        }

        static void Enemy(string name, Transform parent, WaveRoute route, Vector3 offset, float delay, int indexInGroup, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = route.points[0].position + offset + new Vector3(0f, 0f, indexInGroup * 1.8f);
            go.transform.rotation = Quaternion.LookRotation(Vector3.back);
            go.transform.localScale = new Vector3(1.3f, 1f, 1.3f);
            go.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var cc = go.AddComponent<CharacterController>();
            cc.center = Vector3.zero; cc.height = 2f; cc.radius = 0.45f;
            var ai = go.AddComponent<EnemyAI>();
            ai.route = route;
            ai.offset = offset;
            ai.startDelay = delay;
            go.AddComponent<AudioSource>().playOnAwake = false;
            go.AddComponent<EnemyAudio>();
            Nose(go.transform, m);
        }

        static Material Mat(string name, Color c)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) { existing.color = c; return existing; }
            Shader sh = null;
            if (GraphicsSettings.currentRenderPipeline != null)
                sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("HDRP/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
