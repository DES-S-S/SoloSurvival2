using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Soft round shadow on the ground under the player and every zombie. Created at runtime for each scene.
    // Uses Resources/Env/PX_BlobShadow material (made by Solo Survival > Build Environment).
    public class BlobShadow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0.08f, 0f, -0.62f);   // under the feet, a touch to the right (light from the top left)

        static Material mat;
        Renderer rend;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            Spawn();
        }

        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (Time.frameCount > 1) Spawn();   // the first scene is handled by Init
        }

        static void Spawn()
        {
            if (mat == null) mat = Resources.Load<Material>("Env/PX_BlobShadow");
            if (mat == null) return;
            var targets = new List<Transform>();
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) targets.Add(pc.transform);
            foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(e.transform);
            foreach (var t in targets)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "BlobShadow_" + t.name;
                Destroy(q.GetComponent<Collider>());
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(24f / 18f, 10f / 18f, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var b = q.AddComponent<BlobShadow>();
                b.target = t;
                b.rend = r;
            }
        }

        void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            bool on = target.gameObject.activeInHierarchy;
            if (rend.enabled != on) rend.enabled = on;
            if (!on) return;
            Vector3 p = target.position + offset;
            p.y = 0.06f;
            transform.position = p;
        }
    }
}
