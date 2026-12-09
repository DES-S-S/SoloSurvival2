using UnityEngine;

namespace SoloSurvival
{
    // Short red tint on the character sprite when it takes damage.
    public class SpriteFlash : MonoBehaviour
    {
        public Renderer target;
        public Color flashColor = new Color(1f, 0.35f, 0.35f);
        public float duration = 0.12f;

        MaterialPropertyBlock mpb;
        float timer;

        void Awake()
        {
            if (target == null)
            {
                var anim = GetComponent<SpriteSheetAnimator>();
                target = anim != null ? anim.target : GetComponentInChildren<Renderer>();
            }
            mpb = new MaterialPropertyBlock();
        }

        public void Flash() { timer = duration; Apply(flashColor); }

        void Update()
        {
            if (timer <= 0f) return;
            timer -= Time.deltaTime;
            if (timer <= 0f) Apply(Color.white);
        }

        void Apply(Color c)
        {
            if (target == null) return;
            target.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            target.SetPropertyBlock(mpb);
        }
    }
}
