using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Record Trailer (Level 01).
    // Opens Level_01_Road, starts Play with the DemoPilot (scripted playthrough through the normal game input)
    // and records the Game view to Recordings/trailer_raw.mp4 (1920x1080, 30 fps, with game sound).
    // Game time is locked to the recording frame rate, so the video is smooth even if the editor is slow.
    // Stops by itself when the pilot reaches the end (chapter marks: Recordings/trailer_marks.txt).
    [InitializeOnLoad]
    public static class TrailerRecorder
    {
        const string Key = "SoloSurvival.Demo";
        const float MaxSeconds = 240f;
        static RecorderController controller;
        static double startedAt;

        static TrailerRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Solo Survival/Record Trailer (Level 01)")]
        static void Record()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Trailer] stop Play first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Level01Builder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Solo Survival/Debug/Play Demo Without Recording")]
        static void PlayDemo()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Level01Builder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            SessionState.SetBool(Key + ".NoRec", true);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                startedAt = EditorApplication.timeSinceStartup;
                if (!SessionState.GetBool(Key + ".NoRec", false)) StartRecording();
                EditorApplication.update += Watch;
            }
            else if (s == PlayModeStateChange.ExitingPlayMode)
            {
                StopRecording();
                EditorApplication.update -= Watch;
                SessionState.SetBool(Key, false);
                SessionState.SetBool(Key + ".NoRec", false);
            }
        }

        static void StartRecording()
        {
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Trailer";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
                Codec = CoreEncoderSettings.OutputCodec.MP4
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.CaptureAudio = true;
            string dir = Path.GetFullPath("Recordings");
            Directory.CreateDirectory(dir);
            movie.OutputFile = Path.Combine(dir, "trailer_raw");
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            controller = new RecorderController(settings);
            controller.PrepareRecording();
            controller.StartRecording();
            Debug.Log("[Trailer] recording to " + movie.OutputFile + ".mp4");
        }

        static void StopRecording()
        {
            if (controller != null && controller.IsRecording())
            {
                controller.StopRecording();
                Debug.Log("[Trailer] saved Recordings/trailer_raw.mp4");
            }
            controller = null;
        }

        static void Watch()
        {
            if (!EditorApplication.isPlaying) return;
            bool timeout = EditorApplication.timeSinceStartup - startedAt > MaxSeconds * 3f || Time.time > MaxSeconds;
            if (DemoPilot.Done || timeout)
            {
                EditorApplication.update -= Watch;
                StopRecording();
                EditorApplication.ExitPlaymode();
            }
        }
    }
}
