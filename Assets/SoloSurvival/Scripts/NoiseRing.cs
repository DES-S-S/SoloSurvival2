using UnityEngine;

namespace SoloSurvival
{
    // Debug ring that shows how far a noise reaches (only in debug view, Tab).
    public class NoiseRing : MonoBehaviour
    {
        LineRenderer lr;
        float life = 0.6f;

        public static void Spawn(Vector3 pos, float radius)
        {
            var go = new GameObject("NoiseRing");
            var ring = go.AddComponent<NoiseRing>();
            ring.Build(pos, radius);
        }

        void Build(Vector3 pos, float radius)
        {
            lr = gameObject.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.15f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            const int n = 48;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                lr.SetPosition(i, pos + new Vector3(Mathf.Cos(a) * radius, 0.2f, Mathf.Sin(a) * radius));
            }
        }

        void Update()
        {
            life -= Time.deltaTime;
            var c = new Color(1f, 0.86f, 0.35f, Mathf.Clamp01(life / 0.6f));
            lr.startColor = c;
            lr.endColor = c;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
