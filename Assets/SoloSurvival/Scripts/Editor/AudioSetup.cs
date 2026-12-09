using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;

namespace SoloSurvival.EditorTools
{
    // Menu: Solo Survival > Download + Connect Sounds.
    // 1) Downloads two CC0 packs from OpenGameArt (once) and cuts out the parts the game needs:
    //    "Gunshots" by kurt (22 Pistol.wav) -> two single pistol shots,
    //    "Zombies Sound Pack" by artisticdude (zombies.zip) -> bite, growl, hurt sounds.
    // 2) Connects them, plus the Kenney CC0 footsteps already in Audio/Kenney, to the open scene.
    public static class AudioSetup
    {
        const string AudioDir = "Assets/SoloSurvival/Audio";
        const string PistolUrl = "https://opengameart.org/sites/default/files/22%20Pistol.wav";
        const string ZombiesUrl = "https://opengameart.org/sites/default/files/zombies.zip";

        static readonly int[] ZombieFiles = { 1, 2, 5, 9, 13, 16, 17, 24 };

        [MenuItem("Solo Survival/Download + Connect Sounds")]
        public static void Apply()
        {
            try
            {
                Directory.CreateDirectory(AudioDir + "/OpenGameArt");
                DownloadAndCut();
            }
            catch (Exception ex)
            {
                Debug.LogError("[Solo Survival] Sound download failed: " + ex.Message);
            }
            finally { EditorUtility.ClearProgressBar(); }

            AssetDatabase.Refresh();
            Connect();
        }

        // ---------------- download ----------------
        static void DownloadAndCut()
        {
            string oga = AudioDir + "/OpenGameArt";
            if (!File.Exists(oga + "/pistol_shot_1.wav"))
            {
                var wav = Download(PistolUrl, "22 Pistol.wav");
                var pcm = Wav.Read(wav);
                File.WriteAllBytes(oga + "/pistol_shot_1.wav", Wav.Cut(pcm, 0.13f, 0.55f));
                File.WriteAllBytes(oga + "/pistol_shot_2.wav", Wav.Cut(pcm, 0.57f, 0.93f));
            }
            if (!File.Exists(oga + "/zombie-24.wav"))
            {
                var zip = Download(ZombiesUrl, "zombies.zip");
                var entries = Unzip(zip);
                foreach (int n in ZombieFiles)
                    if (entries.TryGetValue($"zombies/zombie-{n}.wav", out var data))
                        File.WriteAllBytes($"{oga}/zombie-{n}.wav", data);
            }
            File.WriteAllText(oga + "/LICENSE.txt",
                "CC0 1.0 (public domain).\n" +
                "pistol_shot_*.wav: cut from '22 Pistol.wav', 'Gunshots' by kurt, https://opengameart.org/content/gunshots\n" +
                "zombie-*.wav: 'Zombies Sound Pack' by artisticdude, https://opengameart.org/content/zombies-sound-pack\n");
        }

        // Minimal ZIP reader (stored + deflate), enough for the CC0 pack.
        static Dictionary<string, byte[]> Unzip(byte[] b)
        {
            var result = new Dictionary<string, byte[]>();
            int eocd = -1;
            for (int i = b.Length - 22; i >= 0; i--) if (BitConverter.ToUInt32(b, i) == 0x06054b50) { eocd = i; break; }
            if (eocd < 0) throw new Exception("zip: no end record");
            int count = BitConverter.ToUInt16(b, eocd + 10);
            int p = (int)BitConverter.ToUInt32(b, eocd + 16);
            for (int k = 0; k < count; k++)
            {
                int method = BitConverter.ToUInt16(b, p + 10);
                int csize = (int)BitConverter.ToUInt32(b, p + 20);
                int usize = (int)BitConverter.ToUInt32(b, p + 24);
                int nl = BitConverter.ToUInt16(b, p + 28), el = BitConverter.ToUInt16(b, p + 30), cl = BitConverter.ToUInt16(b, p + 32);
                int lho = (int)BitConverter.ToUInt32(b, p + 42);
                string name = System.Text.Encoding.UTF8.GetString(b, p + 46, nl);
                p += 46 + nl + el + cl;
                if (name.EndsWith("/") || name.StartsWith("__MACOSX")) continue;
                int start = lho + 30 + BitConverter.ToUInt16(b, lho + 26) + BitConverter.ToUInt16(b, lho + 28);
                if (method == 0) { var d = new byte[csize]; Buffer.BlockCopy(b, start, d, 0, csize); result[name] = d; }
                else if (method == 8)
                {
                    using (var src = new MemoryStream(b, start, csize))
                    using (var inf = new DeflateStream(src, CompressionMode.Decompress))
                    using (var dst = new MemoryStream(usize)) { inf.CopyTo(dst); result[name] = dst.ToArray(); }
                }
            }
            return result;
        }

        static byte[] Download(string url, string label)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    EditorUtility.DisplayProgressBar("Solo Survival", "Downloading " + label, req.downloadProgress);
                    System.Threading.Thread.Sleep(30);
                }
                if (req.result != UnityWebRequest.Result.Success) throw new Exception(label + ": " + req.error);
                return req.downloadHandler.data;
            }
        }

        // ---------------- connect ----------------
        static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        static AudioClip[] Clips(params string[] paths)
        {
            var list = new List<AudioClip>();
            foreach (var p in paths) { var c = Clip(p); if (c != null) list.Add(c); }
            return list.ToArray();
        }
        static string K(string name) => $"{AudioDir}/Kenney/{name}.ogg";
        static string Z(int n) => $"{AudioDir}/OpenGameArt/zombie-{n}.wav";

        static void Connect()
        {
            var grass = Clips(K("footstep_grass_000"), K("footstep_grass_001"), K("footstep_grass_002"), K("footstep_grass_003"), K("footstep_grass_004"));
            var wood = Clips(K("footstep_wood_000"), K("footstep_wood_001"), K("footstep_wood_002"), K("footstep_wood_003"), K("footstep_wood_004"));
            var stone = Clips(K("footstep_concrete_000"), K("footstep_concrete_001"), K("footstep_concrete_002"), K("footstep_concrete_003"), K("footstep_concrete_004"));
            var hurt = Clips(K("impactPunch_heavy_000"), K("impactPunch_heavy_001"), K("impactPunch_heavy_002"));
            var shot = Clip(AudioDir + "/OpenGameArt/pistol_shot_1.wav");
            var empty = Clip(K("metalClick"));
            var pickup = Clip(K("handleSmallLeather"));

            // player
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null)
            {
                var steps = player.GetComponent<SurfaceFootsteps>();
                if (steps == null) steps = Undo.AddComponent<SurfaceFootsteps>(player.gameObject);
                steps.grass = grass; steps.wood = wood; steps.stone = stone; steps.spatial = false;
                steps.walkVolume = 0.35f; steps.runVolume = 0.7f;
                EditorUtility.SetDirty(steps);

                var gun = player.GetComponent<PlayerGun>();
                if (gun != null) { Undo.RecordObject(gun, "Sounds"); gun.shotClip = shot; gun.emptyClip = empty; EditorUtility.SetDirty(gun); }
                var hp = player.GetComponent<PlayerHealth>();
                if (hp != null) { Undo.RecordObject(hp, "Sounds"); hp.hurtClip = hurt.Length > 0 ? hurt[0] : null; EditorUtility.SetDirty(hp); }
                var src = player.GetComponent<AudioSource>();
                if (src != null) { src.spatialBlend = 0f; EditorUtility.SetDirty(src); }

                // hear the world from the player, not from the camera 50 m above
                var cam = Camera.main;
                if (cam != null) { var al = cam.GetComponent<AudioListener>(); if (al != null) Undo.DestroyObjectImmediate(al); }
                if (player.GetComponent<AudioListener>() == null) Undo.AddComponent<AudioListener>(player.gameObject);
            }

            // zombies
            foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var ea = e.GetComponent<EnemyAudio>();
                if (ea != null)
                {
                    Undo.RecordObject(ea, "Sounds");
                    ea.suspicionClips = Clips(Z(1), Z(2));
                    ea.chaseClips = Clips(Z(17), Z(16));
                    ea.searchClip = Clip(Z(9));
                    ea.biteClips = Clips(Z(24), Z(5), Z(13));
                    ea.hurtClips = Clips(Z(13), Z(5));
                    EditorUtility.SetDirty(ea);
                }
                var steps = e.GetComponent<SurfaceFootsteps>();
                if (steps == null) steps = Undo.AddComponent<SurfaceFootsteps>(e.gameObject);
                steps.grass = grass; steps.wood = wood; steps.stone = stone; steps.spatial = true;
                steps.walkVolume = 0.3f; steps.runVolume = 0.5f;
                EditorUtility.SetDirty(steps);
            }

            // pickups (ammo box spawner)
            var sp = UnityEngine.Object.FindAnyObjectByType<WeaponSpawner>(FindObjectsInactive.Include);
            if (sp != null) { Undo.RecordObject(sp, "Sounds"); sp.pickupClip = pickup; EditorUtility.SetDirty(sp); }
            var loot = UnityEngine.Object.FindAnyObjectByType<LootPickup>(FindObjectsInactive.Include);
            if (loot != null) { Undo.RecordObject(loot, "Sounds"); loot.pickupClip = pickup; EditorUtility.SetDirty(loot); }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Solo Survival] Sounds connected. Steps: {grass.Length}/{wood.Length}/{stone.Length}, shot: {(shot != null ? "ok" : "missing")}, zombie sounds: {Clips(Z(24)).Length > 0}");
        }

        // ---------------- tiny WAV reader / cutter ----------------
        static class Wav
        {
            public class Pcm { public float[] mono; public int rate; }

            public static Pcm Read(byte[] b)
            {
                int pos = 12, channels = 1, rate = 44100, bits = 16, dataStart = -1, dataLen = 0;
                while (pos + 8 <= b.Length)
                {
                    string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                    int len = BitConverter.ToInt32(b, pos + 4);
                    if (id == "fmt ") { channels = BitConverter.ToInt16(b, pos + 10); rate = BitConverter.ToInt32(b, pos + 12); bits = BitConverter.ToInt16(b, pos + 22); }
                    else if (id == "data") { dataStart = pos + 8; dataLen = Math.Min(len, b.Length - dataStart); break; }
                    pos += 8 + len + (len & 1);
                }
                if (dataStart < 0) throw new Exception("WAV has no data chunk");
                int bytesPer = bits / 8, frame = bytesPer * channels, frames = dataLen / frame;
                var mono = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                    {
                        int o = dataStart + i * frame + c * bytesPer;
                        float v = bits == 16 ? BitConverter.ToInt16(b, o) / 32768f
                                : bits == 24 ? ((b[o] | (b[o + 1] << 8) | ((sbyte)b[o + 2] << 16)) / 8388608f)
                                : bits == 8 ? (b[o] - 128) / 128f
                                : BitConverter.ToSingle(b, o);
                        sum += v;
                    }
                    mono[i] = sum / channels;
                }
                return new Pcm { mono = mono, rate = rate };
            }

            public static byte[] Cut(Pcm p, float t0, float t1)
            {
                int a = Mathf.Clamp((int)(t0 * p.rate), 0, p.mono.Length), z = Mathf.Clamp((int)(t1 * p.rate), a, p.mono.Length);
                int n = z - a, fadeIn = (int)(p.rate * 0.002f), fadeOut = (int)(p.rate * 0.08f);
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                    w.Write(p.rate); w.Write(p.rate * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
                    for (int i = 0; i < n; i++)
                    {
                        float v = p.mono[a + i] * Mathf.Min(1f, i / (float)Mathf.Max(1, fadeIn)) * Mathf.Min(1f, (n - i) / (float)Mathf.Max(1, fadeOut));
                        w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32767, 32767));
                    }
                    return ms.ToArray();
                }
            }
        }
    }
}
