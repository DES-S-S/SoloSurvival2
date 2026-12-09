using UnityEngine;

namespace SoloSurvival
{
    // Item thrown by the player: flies in an arc and makes a loud noise where it lands.
    public class ThrowableItem : MonoBehaviour
    {
        Vector3 start, target;
        float noiseRadius, t;
        const float FlightTime = 0.5f;
        AudioClip impactClip;

        public static void Launch(Vector3 from, Vector3 to, float noiseRadius, AudioClip impactClip)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ThrownItem";
            go.transform.localScale = Vector3.one * 0.5f;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = new Color(0.95f, 0.78f, 0.27f);
            var item = go.AddComponent<ThrowableItem>();
            item.start = from;
            item.target = to + Vector3.up * 0.25f;
            item.noiseRadius = noiseRadius;
            item.impactClip = impactClip;
            go.transform.position = from;
        }

        void Update()
        {
            t += Time.deltaTime / FlightTime;
            float k = Mathf.Clamp01(t);
            Vector3 pos = Vector3.Lerp(start, target, k);
            pos.y += Mathf.Sin(k * Mathf.PI) * 3f;
            transform.position = pos;
            transform.Rotate(400f * Time.deltaTime, 250f * Time.deltaTime, 0f);
            if (k >= 1f)
            {
                NoiseSystem.Emit(target, noiseRadius, "кинуту річ");
                if (impactClip != null) AudioSource.PlayClipAtPoint(impactClip, target);
                Destroy(gameObject, 1.5f);
                enabled = false;
            }
        }
    }
}
