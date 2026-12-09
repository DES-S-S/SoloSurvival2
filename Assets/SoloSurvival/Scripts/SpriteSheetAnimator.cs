using UnityEngine;

namespace SoloSurvival
{
    // Plays frames from a horizontal sprite sheet on a flat quad, picked by movement direction.
    // Works for the player and for enemies: direction comes from how the object actually moved.
    public class SpriteSheetAnimator : MonoBehaviour
    {
        public Renderer target;
        [Tooltip("How many frames are in the sheet, left to right")] public int columns = 6;

        [Header("Frames for each direction (index in the sheet, from 0)")]
        public int[] down = { 0, 1 };
        [Tooltip("Placeholder: same as down until the 'walk up' frames are drawn")]
        public int[] up = { 0, 1 };
        public int[] right = { 2, 3 };
        public int[] left = { 4, 5 };

        [Header("Playback")]
        public float framesPerSecond = 6f;
        [Tooltip("Speed (m/s) at which the animation plays at normal rate")] public float referenceSpeed = 5f;
        public float moveThreshold = 0.1f;
        [Tooltip("Moving diagonally the sprite switches sides only this often (s)")] public float diagonalFlipDelay = 1f;
        float diagTimer;

        MaterialPropertyBlock mpb;
        Vector3 lastPos;
        int[] current;
        float t;
        int lastFrame = -1;

        void Awake()
        {
            if (target == null) target = GetComponentInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            current = down;
            lastPos = transform.position;
            SetFrame(down[0]);
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 v = transform.position - lastPos; v.y = 0f;
            lastPos = transform.position;
            float speed = v.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            bool moving = speed > moveThreshold;

            if (moving)
            {
                // diagonal movement: switch between the two fitting sides at most once per second (no flicker)
                float ax = Mathf.Abs(v.x), az = Mathf.Abs(v.z);
                int[] h = v.x > 0f ? right : left, vt = v.z > 0f ? up : down;
                bool diagonal = ax > az * 0.5f && az > ax * 0.5f;
                if (!diagonal) { current = ax > az ? h : vt; diagTimer = 0f; }
                else if (current != h && current != vt) { current = ax > az ? h : vt; diagTimer = 0f; }
                else
                {
                    diagTimer += Time.deltaTime;
                    if (diagTimer >= diagonalFlipDelay) { diagTimer = 0f; current = current == h ? vt : h; }
                }
                t += Time.deltaTime * framesPerSecond * Mathf.Clamp(speed / referenceSpeed, 0.6f, 2.2f);
            }
            else t = 0f;

            int frame = moving ? current[(int)t % current.Length] : current[0];
            target.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // always lie flat facing the top-down camera
            if (frame != lastFrame) SetFrame(frame);
        }

        void SetFrame(int i)
        {
            if (target == null) return;
            lastFrame = i;
            target.GetPropertyBlock(mpb);
            var st = new Vector4(1f / columns, 1f, (float)i / columns, 0f);
            mpb.SetVector("_BaseMap_ST", st);
            mpb.SetVector("_MainTex_ST", st);
            target.SetPropertyBlock(mpb);
        }
    }
}
