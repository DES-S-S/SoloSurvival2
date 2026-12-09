using UnityEngine;

namespace SoloSurvival
{
    // A tree sprite: the crown turns see-through while the player (or the camera's target) stands under it,
    // so nobody gets lost behind the leaves.
    [RequireComponent(typeof(Renderer))]
    public class TreeCanopy : MonoBehaviour
    {
        [Tooltip("Trunk base on the ground (world)")] public Vector3 trunkBase;
        [Tooltip("Crown size on the ground (world units): width, height above the trunk base")] public Vector2 crownSize = new Vector2(3f, 4f);
        [Range(0f, 1f)] public float fadedAlpha = 0.45f;

        static PlayerController player;
        Renderer rend;
        MaterialPropertyBlock mpb;
        float alpha = 1f;

        void Awake() { rend = GetComponent<Renderer>(); }

        void LateUpdate()
        {
            if (player == null) { player = FindAnyObjectByType<PlayerController>(); if (player == null) return; }
            Vector3 p = player.transform.position;
            bool under = Mathf.Abs(p.x - trunkBase.x) < crownSize.x * 0.45f
                      && p.z > trunkBase.z - 0.3f && p.z < trunkBase.z + crownSize.y * 0.95f;
            float want = under ? fadedAlpha : 1f;
            if (Mathf.Approximately(alpha, want)) return;
            alpha = Mathf.MoveTowards(alpha, want, 3f * Time.deltaTime);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            rend.GetPropertyBlock(mpb);
            var c = rend.sharedMaterial.HasProperty("_BaseColor") ? rend.sharedMaterial.GetColor("_BaseColor") : Color.white;
            c.a = alpha;
            mpb.SetColor("_BaseColor", c);
            rend.SetPropertyBlock(mpb);
        }
    }
}
