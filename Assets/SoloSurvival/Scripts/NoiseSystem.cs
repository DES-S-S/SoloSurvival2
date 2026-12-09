using System;
using UnityEngine;

namespace SoloSurvival
{
    // Every sound the player makes goes through here. Enemies listen to the event.
    public static class NoiseSystem
    {
        public static event Action<Vector3, float, string> Noise;

        public static void Emit(Vector3 position, float radius, string kind)
        {
            Noise?.Invoke(position, radius, kind);
            if (GameManager.I != null && GameManager.I.DebugView)
                NoiseRing.Spawn(position, radius);
        }
    }
}
