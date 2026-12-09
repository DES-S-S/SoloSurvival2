using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Build Environment (ground, paths, trees, look).
    // - one baked ground texture for the whole village: lime grass, grass blades, flowers, paths, soft shadows
    // - trees (deciduous and coniferous) from Art/Env/trees.json, trunks block walking and bullets
    // - soft blob shadows under characters (material for BlobShadow)
    // - muted colour grading (global Volume) and post-processing on the game camera
    // The pictures and trees.json are made by Tools/make_ground.py and Tools/make_env_art.py.
    public static class EnvironmentBuilder
    {
        public const string Env = "Assets/SoloSurvival/Art/Env";
        public const string MatDir = "Assets/SoloSurvival/Materials/Env";
        public const string ResEnv = "Assets/SoloSurvival/Resources/Env";
        public const float PPU = 18f;
        const float GroundX0 = -13f, GroundZ1 = 75f, GroundSize = 90f;
        public const float TreeY = 1.6f;
        static readonly float DayIntensity = 0.85f;
        static readonly Color DayAmbient = new Color(0.47f, 0.48f, 0.48f);

        [System.Serializable] class TreeList { public TreeItem[] trees; }
        [System.Serializable] class TreeItem { public string type; public float x, z; }

        [MenuItem("Solo Survival/Build Environment (ground, paths, trees, look)")]
        public static void Build()
        {
            Folder("Assets/SoloSurvival/Materials", "Env");
            Folder("Assets/SoloSurvival/Resources", "Env");

            // ---------- ground
            SetupTexture($"{Env}/ground_baked.png", TextureWrapMode.Clamp, 2048);
            var mGround = Mat($"{MatDir}/PX_GroundBaked.mat", Load($"{Env}/ground_baked.png"), false);
            var level = GameObject.Find("Level");
            var oldGround = GameObject.Find("Level/Ground");
            if (oldGround != null) { var r = oldGround.GetComponent<Renderer>(); if (r != null) { Undo.RecordObject(r, "Ground"); r.enabled = false; } }
            var prev = GameObject.Find("Level/GroundBaked");
            if (prev != null) Undo.DestroyObjectImmediate(prev);
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "GroundBaked";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            if (level != null) g.transform.SetParent(level.transform, false);
            g.transform.position = new Vector3(GroundX0 + GroundSize / 2f, 0.004f, GroundZ1 - GroundSize / 2f);
            g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(GroundSize, GroundSize, 1f);
            var gr = g.GetComponent<MeshRenderer>();
            gr.sharedMaterial = mGround;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            Undo.RegisterCreatedObjectUndo(g, "Ground");

            // ---------- trees
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Env}/trees.json");
            var prevTrees = GameObject.Find("Level/Trees");
            if (prevTrees != null) Undo.DestroyObjectImmediate(prevTrees);
            int made = 0;
            if (json != null)
            {
                var list = JsonUtility.FromJson<TreeList>(json.text);
                var root = new GameObject("Trees");
                Undo.RegisterCreatedObjectUndo(root, "Trees");
                if (level != null) root.transform.SetParent(level.transform, false);
                foreach (var t in list.trees) if (MakeTree(root.transform, t.type, t.x, t.z, true, made) != null) made++;
            }
            else Debug.LogWarning("[Solo Survival] Art/Env/trees.json not found: no trees placed");

            // ---------- bushes: every old big bush becomes a small cluster of different smaller bushes
            var oldBushes = Object.FindObjectsByType<Bush>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var bushRoot = GameObject.Find("Level/Bushes");
            if (bushRoot == null && level != null) { bushRoot = new GameObject("Bushes"); bushRoot.transform.SetParent(level.transform, false); }
            var spots = new List<Vector3>();
            foreach (var b in oldBushes) { spots.Add(b.transform.position); Undo.DestroyObjectImmediate(b.gameObject); }
            var rnd = new System.Random(77);
            int bi = 0;
            foreach (var p in spots)
            {
                int n = 2 + rnd.Next(0, 2);
                for (int k = 0; k < n; k++)
                {
                    float ang = (float)(rnd.NextDouble() * Mathf.PI * 2), r = k == 0 ? 0f : 1.3f + (float)rnd.NextDouble() * 0.8f;
                    MakeBush(bushRoot != null ? bushRoot.transform : null, BushTypes[rnd.Next(BushTypes.Length)], p.x + Mathf.Cos(ang) * r, p.z + Mathf.Sin(ang) * r * 0.7f, bi++);
                }
            }

            ApplyLook();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Solo Survival] Environment built: ground, {made} trees, {bi} bushes, shadows, muted look. Press Play.");
        }

        // Blob shadow material, muted grade volume, camera post-processing and daylight (current scene).
        public static void ApplyLook()
        {
            // ---------- blob shadow material (loaded at runtime from Resources)
            SetupTexture($"{Env}/blob_shadow.png", TextureWrapMode.Clamp, 64);
            var mShadow = Mat($"{ResEnv}/PX_BlobShadow.mat", Load($"{Env}/blob_shadow.png"), true);
            if (mShadow.HasProperty("_QueueOffset")) mShadow.SetFloat("_QueueOffset", -10f);
            mShadow.renderQueue = (int)RenderQueue.Transparent - 10;
            EditorUtility.SetDirty(mShadow);

            // ---------- muted colour grading
            string profPath = "Assets/SoloSurvival/Settings_MutedLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, profPath); }
            if (!profile.TryGet(out ColorAdjustments ca)) ca = profile.Add<ColorAdjustments>(true);
            // the art itself is painted in faded colours; the grade only evens them out and keeps them apart
            ca.saturation.Override(-4f);
            ca.contrast.Override(6f);          // a little contrast so things don't melt into one blob
            ca.postExposure.Override(0f);
            ca.colorFilter.Override(new Color(0.98f, 0.98f, 0.96f));
            if (!profile.TryGet(out Vignette vg)) vg = profile.Add<Vignette>(true);
            vg.intensity.Override(0.2f);
            vg.smoothness.Override(0.45f);
            if (!profile.TryGet(out ShadowsMidtonesHighlights smh)) smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
            foreach (var c in profile.components)
            {
                if (!AssetDatabase.Contains(c)) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, profile); }
                EditorUtility.SetDirty(c);
            }
            EditorUtility.SetDirty(profile);

            var volGo = GameObject.Find("MutedLookVolume");
            if (volGo == null) { volGo = new GameObject("MutedLookVolume"); Undo.RegisterCreatedObjectUndo(volGo, "Volume"); }
            var vol = volGo.GetComponent<Volume>();
            if (vol == null) vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;

            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                Undo.RecordObject(data, "Post");
                data.renderPostProcessing = true;
                EditorUtility.SetDirty(data);
            }

            // daylight: sun + ambient add up to about 1, so the textures show their own colours
            // (grass #6C8119 looks like #6C8119 on screen instead of being lit up 1.5x)
            var dnc = Object.FindAnyObjectByType<DayNightCycle>();
            if (dnc != null)
            {
                Undo.RecordObject(dnc, "Light");
                dnc.dayLightIntensity = DayIntensity;
                dnc.dayAmbient = DayAmbient;
                dnc.nightLightIntensity = 0.75f;
                EditorUtility.SetDirty(dnc);
            }

        }

        public static readonly string[] BushTypes = { "round", "berry", "flower", "dry", "fern", "tallgrass" };
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

        static Material SpriteMat(string kind, string type)
        {
            string key = kind + "_" + type;
            if (matCache.TryGetValue(key, out var m) && m != null) return m;
            string texPath = $"{Env}/{kind}_{type}.png";
            SetupTexture(texPath, TextureWrapMode.Clamp, 256);
            Folder("Assets/SoloSurvival/Materials", "Env");
            m = Mat($"{MatDir}/PX_{char.ToUpper(kind[0]) + kind.Substring(1)}_{type}.mat", Load(texPath), true);
            matCache[key] = m;
            return m;
        }

        // Tree: sprite standing on its trunk base (2 px above the bottom edge), crown fades over the player,
        // optional trunk collider (blocks walking and bullets).
        public static GameObject MakeTree(Transform parent, string type, float x, float z, bool collide, int index)
        {
            var tex = Load($"{Env}/tree_{type}.png");
            if (tex == null) return null;
            var m = SpriteMat("tree", type);
            float w = tex.width / PPU, h = tex.height / PPU;
            var tree = new GameObject($"Tree_{type}_{index}");
            if (parent != null) tree.transform.SetParent(parent, false);
            tree.transform.position = new Vector3(x, 0f, z);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Sprite";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(tree.transform, false);
            float y = TreeY + (75f - z) * 0.002f;          // southern trees draw over northern ones
            q.transform.position = new Vector3(x, y, z + h / 2f - 2f / PPU);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(w, h, 1f);
            var qr = q.GetComponent<MeshRenderer>();
            qr.sharedMaterial = m;
            qr.shadowCastingMode = ShadowCastingMode.Off;
            var canopy = q.AddComponent<TreeCanopy>();
            canopy.trunkBase = new Vector3(x, 0f, z);
            canopy.crownSize = new Vector2(w, h);
            if (collide)
            {
                var trunk = new GameObject("Trunk");
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.position = new Vector3(x, 1.5f, z);
                var cap = trunk.AddComponent<CapsuleCollider>();
                cap.radius = type == "oak_a" || type == "oak_b" ? 0.32f : 0.24f;
                cap.height = 3f;
                trunk.AddComponent<Obstacle>();
            }
            return tree;
        }

        // Small bush: walk-through, hides a player who doesn't run, turns a little see-through when he is behind it.
        public static GameObject MakeBush(Transform parent, string type, float x, float z, int index)
        {
            var tex = Load($"{Env}/bush_{type}.png");
            if (tex == null) return null;
            var m = SpriteMat("bush", type);
            float w = tex.width / PPU * 1.1f, h = tex.height / PPU * 1.1f;
            var bush = new GameObject($"Bush_{type}_{index}");
            if (parent != null) bush.transform.SetParent(parent, false);
            bush.transform.position = new Vector3(x, 0.6f, z + h * 0.35f);
            bush.AddComponent<Bush>().radius = w * 0.45f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Sprite";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(bush.transform, false);
            q.transform.position = new Vector3(x, 1.15f + (200f - z) * 0.0005f, z + h / 2f - 2f / PPU);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(w, h, 1f);
            var qr = q.GetComponent<MeshRenderer>();
            qr.sharedMaterial = m;
            qr.shadowCastingMode = ShadowCastingMode.Off;
            var fade = q.AddComponent<TreeCanopy>();
            fade.trunkBase = new Vector3(x, 0f, z);
            fade.crownSize = new Vector2(w * 1.1f, h * 1.15f);
            fade.fadedAlpha = 0.55f;
            return bush;
        }

        public static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }

        public static Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        public static void SetupTexture(string path, TextureWrapMode wrap, int maxSize)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Solo Survival] Missing texture " + path); return; }
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.wrapMode = wrap;
            ti.maxTextureSize = maxSize;
            ti.SaveAndReimport();
        }

        public static Material Mat(string path, Texture2D tex, bool transparent)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(sh) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            }
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", Vector2.one); }
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }
    }
}
