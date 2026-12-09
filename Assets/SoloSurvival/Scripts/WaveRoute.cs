using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Route of one wave group: an ordered list of points.
    public class WaveRoute : MonoBehaviour
    {
        public List<Transform> points = new List<Transform>();
        public Color gizmoColor = new Color(0.85f, 0.15f, 0.25f, 0.8f);

        void OnDrawGizmos()
        {
            Gizmos.color = gizmoColor;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] == null) continue;
                Gizmos.DrawSphere(points[i].position, 0.35f);
                if (i > 0 && points[i - 1] != null) Gizmos.DrawLine(points[i - 1].position, points[i].position);
            }
        }
    }
}
