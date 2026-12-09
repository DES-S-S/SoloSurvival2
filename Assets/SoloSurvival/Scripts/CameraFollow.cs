using UnityEngine;

namespace SoloSurvival
{
    // Top-down camera that follows the player, stays inside the map and snaps to whole pixels.
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public float pixelsPerUnit = 18f;
        public float smoothing = 8f;
        public Vector2 mapMin = new Vector2(0f, 0f);
        public Vector2 mapMax = new Vector2(64f, 60f);

        Camera cam;
        Vector3 pos;

        void Start()
        {
            cam = GetComponent<Camera>();
            pos = transform.position;
            if (target != null) { pos.x = target.position.x; pos.z = target.position.z; }
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 want = new Vector3(target.position.x, transform.position.y, target.position.z);
            pos = Vector3.Lerp(pos, want, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector3 p = pos;
            p.x = mapMax.x - mapMin.x > 2f * halfW ? Mathf.Clamp(p.x, mapMin.x + halfW, mapMax.x - halfW) : (mapMin.x + mapMax.x) * 0.5f;
            p.z = mapMax.y - mapMin.y > 2f * halfH ? Mathf.Clamp(p.z, mapMin.y + halfH, mapMax.y - halfH) : (mapMin.y + mapMax.y) * 0.5f;
            p.x = Mathf.Round(p.x * pixelsPerUnit) / pixelsPerUnit;
            p.z = Mathf.Round(p.z * pixelsPerUnit) / pixelsPerUnit;
            transform.position = p;
        }
    }
}
