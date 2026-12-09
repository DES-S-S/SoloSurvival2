using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Build Windows EXE.
    // Builds Level 01 (and the test village) into <project>/Builds/Windows/SoloSurvival.exe and opens the folder.
    public static class WindowsBuild
    {
        const string ScenePath = "Assets/SoloSurvival/Scenes/Blockout_Village.unity";

        [MenuItem("Solo Survival/Build Windows EXE")]
        public static void Build()
        {
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            PlayerSettings.productName = "Solo Survival";
            PlayerSettings.companyName = "SoloSurvival";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.Combine(projectRoot, "Builds", "Windows");
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                // the story level first (it starts the game), the test village after it
                scenes = AssetDatabase.LoadAssetAtPath<SceneAsset>(Level01Builder.ScenePath) != null ? new[] { Level01Builder.ScenePath, ScenePath } : new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "SoloSurvival.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Solo Survival] Build OK: {options.locationPathName} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} s)");
                EditorUtility.RevealInFinder(options.locationPathName);
            }
            else
            {
                var errors = report.steps.SelectMany(st => st.messages).Where(m => m.type == LogType.Error).Select(m => m.content).Take(5);
                Debug.LogError($"[Solo Survival] Build {s.result}: {s.totalErrors} errors. " + string.Join(" | ", errors));
            }
        }
    }
}
