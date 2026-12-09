using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Apply Pixel Art Style.
    // Works on the scene that is open now (does NOT rebuild it):
    // sets up the pixel-art textures, makes materials, puts the sprite sheets on the player
    // and enemies, flat bushes, roofs, ground, and a following pixel-snapped camera.
    public static class PixelArtSetup
    {
        const string Art = "Assets/SoloSurvival/Art";
        const string MatDir = "Assets/SoloSurvival/Materials";
        const string PixelRT = "Assets/SoloSurvival/PixelRT.renderTexture";
        const float PPU = 18f;              // pixels per metre: 32 px character = ~1.8 m
        const int RtWidth = 480, RtHeight = 270;   // closer camera: 26.7 x 15 m in view

        [MenuItem("Solo Survival/Apply Pixel Art Style")]
        public static void Apply()
        {
            // 1. textures: crisp pixels, no compression, no resizing
            string[] tiles = { "ground", "roof", "cobble", "road" };
            string[] singles = { "player_sheet", "enemy_sheet", "bush", "backpack" };
            foreach (var n in tiles) SetupTexture(n, TextureWrapMode.Repeat);
            foreach (var n in singles) SetupTexture(n, TextureWrapMode.Clamp);

            // 2. materials
            var mGround = Mat("Ground", Tex("ground"), new Vector2(90f * PPU / 64f, 90f * PPU / 64f), false);
            var mRoof = Mat("Roof", Tex("roof"), new Vector2(7f * PPU / 32f, 5.5f * PPU / 32f), false);
            var mCobble = Mat("Square", Tex("cobble"), new Vector2(16f * PPU / 32f, 14f * PPU / 32f), false);
            var mRoad = Mat("Exit", Tex("road"), new Vector2(14f * PPU / 32f, 3.5f * PPU / 32f), false);
            var mBush = Mat("Bush", Tex("bush"), Vector2.one, true);
            var mPack = Mat("Backpack", Tex("backpack"), Vector2.one, true);
            var mPlayer = Mat("Player", Tex("player_sheet"), new Vector2(1f / 6f, 1f), true);
            var mEnemy = Mat("Enemy", Tex("enemy_sheet"), new Vector2(1f / 6f, 1f), true);

            // 3. level
            SetMat("Level/Ground", mGround);
            SetMat("Level/Square", mCobble);
            SetMat("Level/Exit", mRoad);
            var houses = GameObject.Find("Level/Houses");
            if (houses != null) foreach (Transform h in houses.transform) SetMat(h.gameObject, mRoof);

            foreach (var b in Object.FindObjectsByType<Bush>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                HideOwnMesh(b.gameObject);
                Quad(b.transform, "BushSprite", mBush, 80f / PPU, 1.25f); // above characters: hides them
            }

            var loot = Object.FindAnyObjectByType<LootPickup>(FindObjectsInactive.Include);
            if (loot != null)
            {
                HideOwnMesh(loot.gameObject);
                Quad(loot.transform, "BackpackSprite", mPack, 16f / PPU, 0.15f);
            }

            // 4. characters
            var player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null) Character(player.gameObject, mPlayer);
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Character(e.gameObject, mEnemy);

            // 5. camera: 640x360 pixels, follows the player, snaps to pixels
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(PixelRT);
            if (rt != null)
            {
                rt.Release();
                rt.width = RtWidth; rt.height = RtHeight;
                rt.filterMode = FilterMode.Point;
                EditorUtility.SetDirty(rt);
            }
            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "Pixel camera");
                cam.orthographic = true;
                cam.orthographicSize = RtHeight / (2f * PPU);
                var follow = cam.GetComponent<CameraFollow>();
                if (follow == null) follow = Undo.AddComponent<CameraFollow>(cam.gameObject);
                follow.target = player != null ? player.transform : null;
                follow.pixelsPerUnit = PPU;
                if (player != null)
                {
                    var p = cam.transform.position;
                    cam.transform.position = new Vector3(player.transform.position.x, p.y, player.transform.position.z);
                }
            }

            // 6. show the low-res picture on screen: canvas + raw image + empty screen camera
            if (cam != null && rt != null)
            {
                cam.targetTexture = rt;
                var canvasGo = GameObject.Find("PixelCanvas");
                if (canvasGo == null)
                {
                    canvasGo = new GameObject("PixelCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
                    Undo.RegisterCreatedObjectUndo(canvasGo, "Pixel canvas");
                    var canvas = canvasGo.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = -100;
                    var imgGo = new GameObject("PixelImage", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
                    imgGo.transform.SetParent(canvasGo.transform, false);
                    var rtf = imgGo.GetComponent<RectTransform>();
                    rtf.anchorMin = Vector2.zero; rtf.anchorMax = Vector2.one;
                    rtf.offsetMin = Vector2.zero; rtf.offsetMax = Vector2.zero;
                    var raw = imgGo.GetComponent<UnityEngine.UI.RawImage>();
                    raw.texture = rt;
                    raw.raycastTarget = false;
                }
                if (GameObject.Find("ScreenCamera") == null)
                {
                    var sc = new GameObject("ScreenCamera", typeof(Camera));
                    Undo.RegisterCreatedObjectUndo(sc, "Screen camera");
                    var c2 = sc.GetComponent<Camera>();
                    c2.cullingMask = 0;
                    c2.clearFlags = CameraClearFlags.SolidColor;
                    c2.backgroundColor = Color.black;
                    c2.depth = -10;
                    sc.transform.position = new Vector3(0f, -100f, 0f);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Solo Survival] Pixel art style applied. Press Play.");
        }

        static void Character(GameObject go, Material m)
        {
            HideOwnMesh(go);
            var marker = go.transform.Find("FacingMarker");
            if (marker != null) { var r = marker.GetComponent<Renderer>(); if (r != null) r.enabled = false; }
            var quad = Quad(go.transform, "CharacterSprite", m, 32f / PPU, 0.3f);
            var anim = go.GetComponent<SpriteSheetAnimator>();
            if (anim == null) anim = Undo.AddComponent<SpriteSheetAnimator>(go);
            anim.target = quad;
            EditorUtility.SetDirty(anim);
        }

        static Renderer Quad(Transform parent, string name, Material m, float worldSize, float worldY)
        {
            var t = parent.Find(name);
            GameObject q;
            if (t == null)
            {
                q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = name;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(q, "Pixel quad");
            }
            else q = t.gameObject;

            var ps = parent.lossyScale;
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(worldSize / ps.x, worldSize / ps.z, 1f / ps.y);
            q.transform.position = new Vector3(parent.position.x, worldY, parent.position.z);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        static void HideOwnMesh(GameObject go)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) { Undo.RecordObject(r, "Hide mesh"); r.enabled = false; }
        }

        static void SetMat(string path, Material m)
        {
            var go = GameObject.Find(path);
            if (go != null) SetMat(go, m);
        }

        static void SetMat(GameObject go, Material m)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            Undo.RecordObject(r, "Pixel material");
            r.sharedMaterial = m;
            r.enabled = true;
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
            ti.sRGBTexture = true;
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
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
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
