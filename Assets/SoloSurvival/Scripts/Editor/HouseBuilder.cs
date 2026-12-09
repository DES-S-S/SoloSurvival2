using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using System.IO;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Rebuild Houses (3/4 template).
    // Replaces every house under Level/Houses with the 3/4 house template from the map sketch:
    // a roof on top (fades when the player comes close), a front wall (facade) under it with a door and a window.
    // Wall materials: logs, brick, plaster. Door materials: wood, painted, metal. Windows: 4 states.
    // House positions are kept; materials, door and window states are picked at random (fixed seed per house).
    public static class HouseBuilder
    {
        const string Art = "Assets/SoloSurvival/Art/Houses";
        const string MatDir = "Assets/SoloSurvival/Materials/Houses";
        const float PPU = 18f;

        // template "Cottage" (metres = Unity units here)
        const float Width = 8f, RoofDepth = 5f, FacadeDepth = 2.5f, Wall = 0.3f, WallH = 3f;
        // door and window positions in facade pixels (facade is 144 x 45 px), so they sit exactly on the pixel grid
        const int DoorPxL = 36, WinPxL = 92, WinPxTop = 8;
        const float DoorX = (DoorPxL + 11) / PPU - Width * 0.5f;
        const float DoorW = 22f / PPU, DoorH = 38f / PPU, WinW = 22f / PPU, WinH = 20f / PPU;
        const float WindowSill = 0.95f;   // window bottom above the ground line of the facade
        const float FacadeY = 0.45f, PartY = 0.47f, RoofY = 3.2f;

        enum WallKind { Log, Brick, Plaster }
        static readonly string[] FacadeTex = { "facade_log", "facade_brick", "facade_plaster" };
        static readonly string[] RoofTex = { "roof_shingle", "roof_tile", "roof_slate" };
        static readonly Color[] WallTop = { new Color32(104, 72, 44, 255), new Color32(122, 60, 46, 255), new Color32(132, 132, 128, 255) };

        // where the village houses of the test scene stand (centre of roof + facade); used to undo the drift
        // of the first builds, which moved every house 1.1 m north on each rebuild
        static readonly System.Collections.Generic.Dictionary<string, Vector2> Original = new System.Collections.Generic.Dictionary<string, Vector2>
        {
            { "House_1", new Vector2(17.5f, 47.25f) }, { "House_2", new Vector2(46.5f, 47.25f) },
            { "House_3", new Vector2(11.5f, 32.25f) }, { "House_4", new Vector2(52.5f, 32.25f) },
            { "House_5", new Vector2(17.5f, 16.25f) }, { "House_6", new Vector2(46.5f, 16.25f) },
        };
        static bool restoreOriginal;

        [MenuItem("Solo Survival/Rebuild Houses (3-4 template)")]
        public static void Rebuild() { restoreOriginal = false; RebuildAll(); }

        [MenuItem("Solo Survival/Debug/Rebuild Houses At Original Places")]
        public static void RebuildAtOriginal() { restoreOriginal = true; RebuildAll(); restoreOriginal = false; }

        public static void RebuildAll()
        {
            foreach (var n in FacadeTex) SetupTexture(n);
            foreach (var n in RoofTex) SetupTexture(n);
            SetupTexture("doors"); SetupTexture("windows");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/SoloSurvival/Materials", "Houses");

            var housesGo = GameObject.Find("Level/Houses");
            if (housesGo == null) { Debug.LogError("[Solo Survival] Level/Houses not found in the open scene"); return; }
            var houses = housesGo.transform;

            var olds = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in houses) olds.Add(t);
            int i = 0;
            foreach (var old in olds)
            {
                // centre of the whole house on the ground: 3/4 houses store it, older houses keep their root there
                var oldEh = old.GetComponent<EnterableHouse>();
                Vector3 c = oldEh != null && oldEh.footprintSize.sqrMagnitude > 0f ? oldEh.footprintCenter : old.position;
                if (Original.TryGetValue(old.name, out var orig) && restoreOriginal) c = new Vector3(orig.x, 0f, orig.y);
                c.y = 0f;
                string name = old.name; int sibling = old.GetSiblingIndex();
                Undo.DestroyObjectImmediate(old.gameObject);
                var rnd = new System.Random(1000 + i * 7919);
                var kind = (WallKind)(i % 3);
                if (rnd.NextDouble() < 0.35) kind = (WallKind)rnd.Next(0, 3);
                Build(houses, name, sibling, c, kind, rnd);
                i++;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Solo Survival] Houses rebuilt with the 3/4 template: {i}. Press Play.");
        }

        /// <summary>One 3/4 house centred at c (roof + facade). kind: 0 logs, 1 brick, 2 plaster.</summary>
        public static EnterableHouse BuildHouse(Transform parent, string name, Vector3 c, int kind, int seed)
        {
            foreach (var n in FacadeTex) SetupTexture(n);
            foreach (var n in RoofTex) SetupTexture(n);
            SetupTexture("doors"); SetupTexture("windows");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/SoloSurvival/Materials", "Houses");
            Build(parent, name, parent != null ? parent.childCount : 0, c, (WallKind)Mathf.Clamp(kind, 0, 2), new System.Random(seed));
            var t = parent != null ? parent.Find(name) : GameObject.Find(name)?.transform;
            return t != null ? t.GetComponent<EnterableHouse>() : null;
        }

        static void Build(Transform parent, string name, int sibling, Vector3 c, WallKind kind, System.Random rnd)
        {
            int k = (int)kind;
            float north = c.z + (RoofDepth + FacadeDepth) * 0.5f;
            float eave = north - RoofDepth;                 // roof meets the top of the facade
            float bottom = eave - FacadeDepth;              // ground line of the facade
            float facadeZ = (eave + bottom) * 0.5f;

            var root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "House");
            root.transform.SetParent(parent, false);
            root.transform.SetSiblingIndex(sibling);
            Vector2 interior = new Vector2(Width - 2f * Wall, RoofDepth - Wall);
            root.transform.position = new Vector3(c.x, 0f, eave + interior.y * 0.5f);
            Vector3 inC = root.transform.position;

            // materials
            // per-house facade picture: the window is painted into the wall (so both fade as one surface)
            // and the wall has a hole where the door is (so the half-transparent door never shows bricks through it)
            var frame = kind == WallKind.Log ? WindowFrame.CarvedWood : (kind == WallKind.Plaster && rnd.NextDouble() < 0.3 ? WindowFrame.CarvedWood : WindowFrame.White);
            double r = rnd.NextDouble();
            var state = r < 0.35 ? WindowState.Intact : r < 0.6 ? WindowState.Chipped : r < 0.8 ? WindowState.Cracked : WindowState.Broken;
            var mFacade = Mat("PX_Facade_" + name, BakeFacade(name, FacadeTex[k], frame, state), true);   // fades a little when the player is near
            var mRoof = Mat("PX_Roof_" + RoofTex[k], Tex(RoofTex[k]), true);
            var mDoors = Mat("PX_Doors", Tex("doors"), true);

            // fixed draw order for the transparent layers: facade, then door and windows on it, then the roof
            // (URP keeps the queue as Transparent + _QueueOffset, so set both)
            QueueOffset(mFacade, 0); QueueOffset(mDoors, 1); QueueOffset(mRoof, 2);
            var mTop = Mat("PX_WallTop_" + kind, null, false);
            if (mTop.HasProperty("_BaseColor")) mTop.SetColor("_BaseColor", WallTop[k]);
            var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloSurvival/Art/floor.png");
            var mFloor = Mat("PX_HouseFloor", floorTex, false, new Vector2(interior.x * PPU / 32f, interior.y * PPU / 32f));

            // floor
            Quad(root.transform, "Floor", new Vector3(inC.x, 0.03f, inC.z), new Vector2(interior.x, interior.y), mFloor);

            // back and side walls (seen from above only as their tops when the roof fades)
            var walls = new GameObject("Walls").transform; walls.SetParent(root.transform, false);
            Box(walls, "Wall_N", new Vector3(c.x, WallH * 0.5f, north - Wall * 0.5f), new Vector3(Width, WallH, Wall), mTop);
            Box(walls, "Wall_W", new Vector3(c.x - Width * 0.5f + Wall * 0.5f, WallH * 0.5f, (north + eave) * 0.5f), new Vector3(Wall, WallH, RoofDepth), mTop);
            Box(walls, "Wall_E", new Vector3(c.x + Width * 0.5f - Wall * 0.5f, WallH * 0.5f, (north + eave) * 0.5f), new Vector3(Wall, WallH, RoofDepth), mTop);

            // facade: picture on the ground + invisible solid wall with a gap for the door
            var facade = new GameObject("Facade").transform; facade.SetParent(root.transform, false);
            var facadeSprite = Quad(facade, "FacadeSprite", new Vector3(c.x, FacadeY, facadeZ), new Vector2(Width, FacadeDepth), mFacade);
            float dx = c.x + DoorX, gapL = dx - DoorW * 0.5f, gapR = dx + DoorW * 0.5f;
            float left = c.x - Width * 0.5f, right = c.x + Width * 0.5f;
            Box(facade, "FacadeWall_L", new Vector3((left + gapL) * 0.5f, WallH * 0.5f, facadeZ), new Vector3(gapL - left, WallH, FacadeDepth), null);
            Box(facade, "FacadeWall_R", new Vector3((gapR + right) * 0.5f, WallH * 0.5f, facadeZ), new Vector3(right - gapR, WallH, FacadeDepth), null);

            // door
            var doorMat = kind == WallKind.Log ? (rnd.NextDouble() < 0.7 ? DoorMaterial.Wood : DoorMaterial.Painted)
                        : kind == WallKind.Brick ? (rnd.NextDouble() < 0.5 ? DoorMaterial.Wood : DoorMaterial.Metal)
                        : (rnd.NextDouble() < 0.6 ? DoorMaterial.Painted : DoorMaterial.Metal);
            var doorGo = new GameObject("Door");
            doorGo.transform.SetParent(root.transform, false);
            doorGo.transform.position = new Vector3(dx, 0f, facadeZ);
            var dq = Quad(doorGo.transform, "DoorSprite", new Vector3(dx, PartY, bottom + DoorH * 0.5f), new Vector2(DoorW, DoorH), mDoors);
            var dPart = dq.gameObject.AddComponent<HousePart>(); dPart.columns = 2; dPart.rows = 3; dPart.SetCell(0, (int)doorMat);
            var blocker = Box(doorGo.transform, "DoorBlocker", new Vector3(dx, WallH * 0.5f, facadeZ), new Vector3(DoorW, WallH, FacadeDepth), null);
            var door = doorGo.AddComponent<HouseDoor>();
            door.material = doorMat; door.visual = dPart; door.blocker = blocker.GetComponent<Collider>();
            door.doorwayCenter = new Vector3(dx, 0f, facadeZ);
            door.doorwaySize = new Vector2(DoorW, FacadeDepth);
            door.isOpen = false;


            // roof
            var roof = Quad(root.transform, "Roof", new Vector3(c.x, RoofY, (north + eave) * 0.5f), new Vector2(Width, RoofDepth), mRoof);

            // door points for the zombies + house data
            var doors = new GameObject("Doors").transform; doors.SetParent(root.transform, false);
            var dIn = new GameObject("DoorInside").transform; dIn.SetParent(doors, false); dIn.position = new Vector3(dx, 1f, eave + 0.8f);
            var dOut = new GameObject("DoorOutside").transform; dOut.SetParent(doors, false); dOut.position = new Vector3(dx, 1f, bottom - 0.9f);
            var eh = root.AddComponent<EnterableHouse>();
            eh.roof = roof;
            eh.interiorSize = interior;
            eh.doorInside = dIn; eh.doorOutside = dOut;
            eh.doorsInside = new[] { dIn }; eh.doorsOutside = new[] { dOut };
            eh.footprintCenter = new Vector3(c.x, 0f, (north + bottom) * 0.5f);
            eh.footprintSize = new Vector2(Width, RoofDepth + FacadeDepth);
            eh.revealDistance = 2.5f;
            eh.facadeParts = new[] { facadeSprite, dq };
            eh.minFacadeAlpha = 0.3f;
            EditorUtility.SetDirty(eh);
        }

        static Renderer Quad(Transform parent, string name, Vector3 pos, Vector2 size, Material m)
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
            GameObjectUtility.SetStaticEditorFlags(q, (StaticEditorFlags)0);
            return r;
        }

        // Solid wall piece (Obstacle stops bullets). No material = invisible collider only.
        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            GameObject b;
            if (m != null)
            {
                b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var r = b.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                b = new GameObject();
                b.AddComponent<BoxCollider>();
            }
            b.name = name;
            b.transform.SetParent(parent, false);
            b.transform.position = pos;
            b.transform.localScale = size;
            b.AddComponent<Obstacle>();
            return b;
        }

        static void QueueOffset(Material m, int offset)
        {
            if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", offset);
            m.renderQueue = (int)RenderQueue.Transparent + offset;
            EditorUtility.SetDirty(m);
        }

                // Facade texture for one house: wall + window cell from windows.png + transparent hole for the door.
        static Texture2D BakeFacade(string house, string facadeName, WindowFrame frame, WindowState state)
        {
            var wall = Load($"{Art}/{facadeName}.png");
            var wins = Load($"{Art}/windows.png");
            if (wall == null || wins == null) return Tex(facadeName);
            int W = wall.width, H = wall.height;
            var px = wall.GetPixels32();
            // window cell (atlas rows from the top: 0 carved, 1 white; columns: state)
            int cw = 22, ch = 20;
            int cx0 = (int)state * cw, cyTop = (int)frame * ch;
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    var c = wins.GetPixel(cx0 + x, wins.height - 1 - (cyTop + y));
                    if (c.a < 0.5f) continue;
                    int tx = WinPxL + x, ty = H - 1 - (WinPxTop + y);
                    px[ty * W + tx] = c;
                }
            // door hole: 22 x 38 px standing on the bottom edge
            int dh = 38;
            for (int y = H - dh; y < H; y++)
                for (int x = DoorPxL; x < DoorPxL + 22; x++)
                    px[(H - 1 - y) * W + x] = new Color32(0, 0, 0, 0);
            var outTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            outTex.SetPixels32(px);
            outTex.Apply();
            string dir = $"{Art}/Generated";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art, "Generated");
            string path = $"{dir}/{house}_facade.png";
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex); Object.DestroyImmediate(wall); Object.DestroyImmediate(wins);
            AssetDatabase.ImportAsset(path);
            SetupTexturePath(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D Load(string path)
        {
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{n}.png");

        static void SetupTexture(string n) => SetupTexturePath($"{Art}/{n}.png");

        static void SetupTexturePath(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Solo Survival] Missing texture " + path); return; }
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        static Material Mat(string name, Texture2D tex, bool transparent, Vector2? tiling = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh) { name = name };
            }
            Vector2 t = tiling ?? Vector2.one;
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", t); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", t); }
            if (tex != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (transparent)
            {
                // URP Lit, Surface Type = Transparent, alpha blend: the roof fades via _BaseColor alpha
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
