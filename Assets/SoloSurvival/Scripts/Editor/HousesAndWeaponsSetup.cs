using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Make Houses Enterable + Pistol. Safe to run again: rebuilds doors of hollow houses.
    // Works on the open scene: turns every solid house block into walls with a doorway,
    // a floor and a roof that hides when the player is inside; adds the pistol spawner,
    // gun on the player, and corpse decals for enemies.
    public static class HousesAndWeaponsSetup
    {
        const string Art = "Assets/SoloSurvival/Art";
        const string MatDir = "Assets/SoloSurvival/Materials";
        const float PPU = 18f;
        const float Wall = 0.3f, WallH = 3f, Door = 2.4f;
        static readonly Vector2 MapCenter = new Vector2(32f, 30f);

        [MenuItem("Solo Survival/Make Houses Enterable + Pistol")]
        public static void Apply()
        {
            foreach (var n in new[] { "floor", "wall" }) SetupTexture(n, TextureWrapMode.Repeat);
            foreach (var n in new[] { "pistol", "ammo", "blood" }) SetupTexture(n, TextureWrapMode.Clamp);

            var mWall = Mat("Wall", null, Vector2.one, false); // wall tops seen from above: flat dark stone colour
            if (mWall.HasProperty("_BaseColor")) mWall.SetColor("_BaseColor", new Color32(62, 62, 66, 255));
            mWall.color = new Color32(62, 62, 66, 255);
            EditorUtility.SetDirty(mWall);
            var mFloor = Mat("Floor", Tex("floor"), new Vector2(6.4f * PPU / 32f, 4.9f * PPU / 32f), false);
            var mPorch = Mat("Porch", Tex("floor"), new Vector2(Door * PPU / 32f, 1.2f * PPU / 32f), false);
            var mPistol = Mat("Pistol", Tex("pistol"), Vector2.one, true);
            var mAmmo = Mat("Ammo", Tex("ammo"), Vector2.one, true);
            var mBlood = Mat("Blood", Tex("blood"), Vector2.one, true);

            // --- houses ---
            var houses = GameObject.Find("Level/Houses");
            int made = 0;
            if (houses != null)
            {
                var blocks = new System.Collections.Generic.List<Transform>();
                foreach (Transform h in houses.transform) blocks.Add(h);
                foreach (var block in blocks)
                {
                    var existing = block.GetComponent<EnterableHouse>();
                    if (existing != null && existing.GetComponentInChildren<HouseDoor>(true) != null) { made++; continue; } // 3/4 house: leave it alone
                    if (existing != null) { RebuildShell(existing, mWall, mFloor, mPorch); made++; continue; } // already hollow: redo doors
                    if (block.GetComponent<MeshRenderer>() == null) continue;
                    MakeHouse(block, houses.transform, mWall, mFloor, mPorch);
                    made++;
                }
            }

            // --- slimmer colliders so characters pass doors easily ---
            if (true)
            {
                var pc = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                if (pc != null) { var cc = pc.GetComponent<CharacterController>(); if (cc != null) { Undo.RecordObject(cc, "Radius"); cc.radius = 0.35f; } }
                foreach (var en in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { var cc = en.GetComponent<CharacterController>(); if (cc != null) { Undo.RecordObject(cc, "Radius"); cc.radius = 0.35f; } }
            }

            // --- player gun ---
            var player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null && player.GetComponent<PlayerGun>() == null) Undo.AddComponent<PlayerGun>(player.gameObject);

            // --- enemies: corpse decal ---
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(e, "Corpse");
                e.corpseMaterial = mBlood;
                e.pixelsPerUnit = PPU;
                EditorUtility.SetDirty(e);
            }

            // --- weapon spawner ---
            var spGo = GameObject.Find("WeaponSpawner");
            if (spGo == null) { spGo = new GameObject("WeaponSpawner"); Undo.RegisterCreatedObjectUndo(spGo, "Spawner"); }
            var sp = spGo.GetComponent<WeaponSpawner>();
            if (sp == null) sp = Undo.AddComponent<WeaponSpawner>(spGo);
            sp.pistolMaterial = mPistol;
            sp.ammoMaterial = mAmmo;
            sp.pixelsPerUnit = PPU;
            EditorUtility.SetDirty(sp);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Solo Survival] Houses made enterable: {made}. Pistol spawner ready. Press Play.");
        }

        static void MakeHouse(Transform block, Transform parent, Material mWall, Material mFloor, Material mPorch)
        {
            Vector3 c = block.position; c.y = 0f;
            Vector3 size = block.localScale; // e.g. 7 x 3 x 5.5

            var root = new GameObject(block.name);
            Undo.RegisterCreatedObjectUndo(root, "House");
            root.transform.SetParent(parent, false);
            root.transform.position = c;
            root.transform.SetSiblingIndex(block.GetSiblingIndex());

            // old block becomes the roof
            Undo.SetTransformParent(block, root.transform, "Roof");
            block.name = "Roof";
            Undo.RecordObject(block, "Roof");
            block.position = new Vector3(c.x, WallH + 0.1f, c.z);
            block.localScale = new Vector3(size.x, 0.2f, size.z);
            var col = block.GetComponent<Collider>(); if (col != null) Undo.DestroyObjectImmediate(col);
            var obs = block.GetComponent<Obstacle>(); if (obs != null) Undo.DestroyObjectImmediate(obs);
            var roofR = block.GetComponent<MeshRenderer>();
            roofR.shadowCastingMode = ShadowCastingMode.Off;

            var eh = root.AddComponent<EnterableHouse>();
            eh.roof = roofR;
            BuildShell(eh, size.x, size.z, mWall, mFloor, mPorch);
        }

        static void RebuildShell(EnterableHouse eh, Material mWall, Material mFloor, Material mPorch)
        {
            var roof = eh.transform.Find("Roof");
            Vector3 size = roof != null ? roof.localScale : new Vector3(eh.interiorSize.x + 2 * Wall, 0f, eh.interiorSize.y + 2 * Wall);
            foreach (var n in new[] { "Walls", "Floor", "DoorInside", "DoorOutside", "Doors", "Porches" })
            {
                Transform t;
                while ((t = eh.transform.Find(n)) != null) Undo.DestroyObjectImmediate(t.gameObject);
            }
            Undo.RecordObject(eh, "Doors");
            BuildShell(eh, size.x, size.z, mWall, mFloor, mPorch);
        }

        // Walls with two doorways (front faces the village centre, back is opposite), floor, porches, door points.
        static void BuildShell(EnterableHouse eh, float sx, float sz, Material mWall, Material mFloor, Material mPorch)
        {
            Transform root = eh.transform;
            Vector3 c = root.position; c.y = 0f;
            float hx = sx * 0.5f, hz = sz * 0.5f;

            Vector2 toMid = MapCenter - new Vector2(c.x, c.z);
            char front = Mathf.Abs(toMid.x) > Mathf.Abs(toMid.y) ? (toMid.x > 0 ? 'E' : 'W') : (toMid.y > 0 ? 'N' : 'S');
            char back = front == 'N' ? 'S' : front == 'S' ? 'N' : front == 'E' ? 'W' : 'E';
            bool HasDoor(char side) => side == front || side == back;

            var walls = new GameObject("Walls").transform;
            walls.SetParent(root, false);
            WallLine(walls, 'N', c + new Vector3(0, 0, hz - Wall / 2), sx, HasDoor('N'), true, mWall);
            WallLine(walls, 'S', c + new Vector3(0, 0, -hz + Wall / 2), sx, HasDoor('S'), true, mWall);
            WallLine(walls, 'E', c + new Vector3(hx - Wall / 2, 0, 0), sz, HasDoor('E'), false, mWall);
            WallLine(walls, 'W', c + new Vector3(-hx + Wall / 2, 0, 0), sz, HasDoor('W'), false, mWall);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(root, false);
            floor.transform.position = new Vector3(c.x, 0.03f, c.z);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(sx - 2 * Wall, sz - 2 * Wall, 1f);
            var fr = floor.GetComponent<MeshRenderer>();
            fr.sharedMaterial = mFloor;
            fr.shadowCastingMode = ShadowCastingMode.Off;

            var doors = new GameObject("Doors").transform; doors.SetParent(root, false);
            var porches = new GameObject("Porches").transform; porches.SetParent(root, false);
            var ins = new System.Collections.Generic.List<Transform>();
            var outs = new System.Collections.Generic.List<Transform>();
            foreach (char side in new[] { front, back })
            {
                Vector3 n = side == 'N' ? Vector3.forward : side == 'S' ? Vector3.back : side == 'E' ? Vector3.right : Vector3.left;
                Vector3 doorCenter = c + new Vector3(n.x * hx, 0f, n.z * hz);
                var inside = new GameObject("DoorInside_" + side).transform; inside.SetParent(doors, false); inside.position = doorCenter - n * 1.0f + Vector3.up;
                var outside = new GameObject("DoorOutside_" + side).transform; outside.SetParent(doors, false); outside.position = doorCenter + n * 1.4f + Vector3.up;
                ins.Add(inside); outs.Add(outside);

                // wooden porch outside the doorway: shows where the door is even with the roof on
                var porch = GameObject.CreatePrimitive(PrimitiveType.Quad);
                porch.name = "Porch_" + side;
                Object.DestroyImmediate(porch.GetComponent<Collider>());
                porch.transform.SetParent(porches, false);
                porch.transform.position = doorCenter + n * 0.6f + Vector3.up * 0.035f;
                bool alongX = side == 'N' || side == 'S';
                porch.transform.rotation = Quaternion.Euler(90f, alongX ? 0f : 90f, 0f);
                porch.transform.localScale = new Vector3(Door, 1.2f, 1f);
                var pr = porch.GetComponent<MeshRenderer>();
                pr.sharedMaterial = mPorch;
                pr.shadowCastingMode = ShadowCastingMode.Off;
            }

            eh.interiorSize = new Vector2(sx - 2 * Wall, sz - 2 * Wall);
            eh.doorsInside = ins.ToArray();
            eh.doorsOutside = outs.ToArray();
            eh.doorInside = ins[0];
            eh.doorOutside = outs[0];
            eh.revealDistance = 2.5f;
            EditorUtility.SetDirty(eh);
        }

        // One wall side; with a door it is two pieces with a gap in the middle.
        static void WallLine(Transform parent, char name, Vector3 center, float length, bool door, bool alongX, Material m)
        {
            if (!door) { WallPiece(parent, "Wall_" + name, center, length, alongX, m); return; }
            float piece = (length - Door) * 0.5f;
            float offset = Door * 0.5f + piece * 0.5f;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            WallPiece(parent, "Wall_" + name + "_A", center - axis * offset, piece, alongX, m);
            WallPiece(parent, "Wall_" + name + "_B", center + axis * offset, piece, alongX, m);
        }

        static void WallPiece(Transform parent, string name, Vector3 center, float length, bool alongX, Material m)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = name;
            w.transform.SetParent(parent, false);
            w.transform.position = new Vector3(center.x, WallH * 0.5f, center.z);
            w.transform.localScale = alongX ? new Vector3(length, WallH, Wall) : new Vector3(Wall, WallH, length);
            var r = w.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            w.AddComponent<Obstacle>();
        }

        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{n}.png");

        static void SetupTexture(string n, TextureWrapMode wrap)
        {
            string path = $"{Art}/{n}.png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Solo Survival] Missing texture " + path); return; }
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.wrapMode = wrap;
            ti.SaveAndReimport();
        }

        static Material Mat(string name, Texture2D tex, Vector2 tiling, bool cutout)
        {
            string path = $"{MatDir}/PX_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh) { name = "PX_" + name };
            }
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", tiling); }
            if (tex != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (cutout)
            {
                if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
                if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }
    }
}
