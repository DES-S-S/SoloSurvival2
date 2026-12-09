using UnityEngine;

namespace SoloSurvival
{
    // Short bright line for the shot.
    public class Tracer : MonoBehaviour
    {
        float life = 0.06f;
        public static void Spawn(Vector3 a, Vector3 b)
        {
            var go = new GameObject("ShotTracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, a + Vector3.up * 0.6f);
            lr.SetPosition(1, b + Vector3.up * 0.6f);
            lr.widthMultiplier = 0.12f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = new Color(1f, 0.95f, 0.6f, 1f);
            lr.endColor = new Color(1f, 0.8f, 0.4f, 0.6f);
            go.AddComponent<Tracer>();
        }
        void Update() { life -= Time.deltaTime; if (life <= 0f) Destroy(gameObject); }
    }
}
