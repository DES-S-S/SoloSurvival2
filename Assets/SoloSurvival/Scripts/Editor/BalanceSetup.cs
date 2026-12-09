using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Apply Balance System.
    // Creates Assets/SoloSurvival/Balance.asset (all numbers in one place) and connects it to the open scene:
    // player HP, pistol instead of throwing, zombie HP/speed/sight, day-night cycle.
    public static class BalanceSetup
    {
        const string AssetPath = "Assets/SoloSurvival/Balance.asset";

        [MenuItem("Solo Survival/Apply Balance System")]
        public static void Apply()
        {
            var balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(AssetPath);
            if (balance == null)
            {
                balance = ScriptableObject.CreateInstance<BalanceConfig>();
                AssetDatabase.CreateAsset(balance, AssetPath);
            }

            var gm = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
            if (gm != null) { Undo.RecordObject(gm, "Balance"); gm.balance = balance; EditorUtility.SetDirty(gm); }

            var player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null)
            {
                Ensure<PlayerHealth>(player.gameObject);
                Ensure<SpriteFlash>(player.gameObject);
                Ensure<PlayerGun>(player.gameObject);
            }

            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Ensure<SpriteFlash>(e.gameObject);

            var sp = Object.FindAnyObjectByType<WeaponSpawner>(FindObjectsInactive.Include);
            if (sp != null) { Undo.RecordObject(sp, "Spawner"); sp.spawnPistol = false; EditorUtility.SetDirty(sp); }

            // day / night on the moonlight
            var moon = GameObject.Find("Moonlight");
            if (moon != null)
            {
                var dn = Ensure<DayNightCycle>(moon);
                dn.sun = moon.GetComponent<Light>();
                if (player != null)
                {
                    var pl = player.transform.Find("PlayerLight");
                    if (pl != null) dn.playerLight = pl.GetComponent<Light>();
                }
                EditorUtility.SetDirty(dn);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Selection.activeObject = balance;
            Debug.Log("[Solo Survival] Balance system applied. Edit numbers in " + AssetPath);
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = Undo.AddComponent<T>(go);
            return c;
        }
    }
}
