using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloSurvival.EditorTools
{
    // Makes the materials for items lying on the floor (used by ItemPickup from Resources/Env):
    //   PX_Pickup      - unlit, alpha-clipped icon (stays readable in the dark, no square background)
    //   PX_PickupGlow  - unlit transparent soft glow under the item
    // Runs by itself after scripts compile; also in the menu: Solo Survival > Debug > Rebuild Pickup Materials.
    [InitializeOnLoad]
    public static class PickupMaterials
    {
        const string Dir = "Assets/SoloSurvival/Resources/Env";

        static PickupMaterials() { EditorApplication.delayCall += () => Ensure(false); }

        [MenuItem("Solo Survival/Debug/Rebuild Pickup Materials")]
        static void Rebuild() => Ensure(true);

        static void Ensure(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;
            if (force || AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/PX_Pickup.mat") == null)
            {
                var m = new Material(unlit) { name = "PX_Pickup" };
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                Save(m, $"{Dir}/PX_Pickup.mat");
            }
            if (force || AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/PX_PickupGlow.mat") == null)
            {
                var g = new Material(unlit) { name = "PX_PickupGlow" };
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/pickup_glow.png");
                if (tex != null) g.SetTexture("_BaseMap", tex);
                g.SetColor("_BaseColor", new Color(1f, 0.92f, 0.62f, 0.4f));
                g.SetFloat("_Surface", 1f);
                g.SetFloat("_Blend", 0f);
                g.SetOverrideTag("RenderType", "Transparent");
                g.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                g.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (g.HasProperty("_SrcBlendAlpha")) g.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (g.HasProperty("_DstBlendAlpha")) g.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                g.SetFloat("_ZWrite", 0f);
                g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                g.renderQueue = (int)RenderQueue.Transparent;
                Save(g, $"{Dir}/PX_PickupGlow.mat");
            }
        }

        static void Save(Material m, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); }
            else AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
            Debug.Log("[Solo Survival] " + path + " ready");
        }
    }
}
