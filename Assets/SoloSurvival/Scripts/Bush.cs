using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Bush: inside it the player is hard to see if he does not run.
    public class Bush : MonoBehaviour
    {
        public static readonly List<Bush> All = new List<Bush>();
        public float radius = 2.2f;
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        void OnDrawGizmos() { Gizmos.color = new Color(0.3f, 0.7f, 0.3f, 0.6f); Gizmos.DrawWireSphere(transform.position, radius); }
    }
}
