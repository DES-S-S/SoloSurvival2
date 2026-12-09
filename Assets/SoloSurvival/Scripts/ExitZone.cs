using UnityEngine;

namespace SoloSurvival
{
    // Exit area at the south of the village.
    public class ExitZone : MonoBehaviour
    {
        public Vector3 size = new Vector3(14f, 2f, 3.5f);
        public bool Contains(Vector3 p)
        {
            var b = new Bounds(transform.position, size);
            p.y = transform.position.y;
            return b.Contains(p);
        }
        void OnDrawGizmos() { Gizmos.color = new Color(0.2f, 0.8f, 0.3f, 0.5f); Gizmos.DrawWireCube(transform.position, size); }
    }
}
