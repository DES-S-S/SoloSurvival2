using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // A door in a house facade. F opens / closes it when the player stands in front of it or in the doorway.
    // A closed door blocks walking and bullets. Zombies that walk into a closed door push it open.
    public class HouseDoor : MonoBehaviour
    {
        public static readonly List<HouseDoor> All = new List<HouseDoor>();
        static HouseDoor prompted;   // the door the hint is shown for

        public DoorMaterial material = DoorMaterial.Wood;
        public bool isOpen;
        public HousePart visual;
        public Collider blocker;
        [Tooltip("Doorway on the ground: world centre and size (x = width, y = depth through the wall)")]
        public Vector3 doorwayCenter;
        public Vector2 doorwaySize = new Vector2(1.2f, 2.5f);
        [Tooltip("How far in front of / behind the doorway the player can use the door")] public float reach = 1.3f;

        static AudioClip openWood, closeWood, openMetal, closeMetal;
        static GUIStyle hintStyle;
        AudioSource src;
        PlayerController player;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); if (prompted == this) prompted = null; }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            if (openWood == null)
            {
                openWood = Resources.Load<AudioClip>("DoorAudio/door_open_wood");
                closeWood = Resources.Load<AudioClip>("DoorAudio/door_close_wood");
                openMetal = Resources.Load<AudioClip>("DoorAudio/door_open_metal");
                closeMetal = Resources.Load<AudioClip>("DoorAudio/door_close_metal");
            }
            Refresh();
        }

        bool InZone(Vector3 p, float extra)
        {
            return Mathf.Abs(p.x - doorwayCenter.x) <= doorwaySize.x * 0.5f + extra * 0.4f
                && Mathf.Abs(p.z - doorwayCenter.z) <= doorwaySize.y * 0.5f + extra;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) { if (prompted == this) prompted = null; return; }

            // which door does the hint belong to: the nearest one the player can reach
            if (player != null)
            {
                Vector3 p = player.transform.position;
                bool near = InZone(p, reach);
                if (near)
                {
                    float d = (Flat(p) - Flat(doorwayCenter)).sqrMagnitude;
                    if (prompted == null || prompted == this || !prompted.InZone(p, prompted.reach)
                        || d < (Flat(p) - Flat(prompted.doorwayCenter)).sqrMagnitude)
                        prompted = this;
                }
                else if (prompted == this) prompted = null;

                if (prompted == this && !InventoryUI.IsOpen && GameInput.InteractPressed())
                {
                    if (isOpen && blockedByBody()) GameManager.I?.LogOnce("door_blocked", "у дверях хтось стоїть");
                    else Toggle(true);
                }
            }

            // zombies push closed doors open
            if (!isOpen)
            {
                foreach (var e in EnemyAI.All)
                {
                    if (e == null || e.State == EnemyState.Gone) continue;
                    if (InZone(e.transform.position, 0.6f)) { Toggle(false); GameManager.I?.Log("зомбі відчинив двері"); break; }
                }
            }
        }

        // don't shut the door on someone standing in the doorway
        bool blockedByBody()
        {
            if (player != null && InZone(player.transform.position, -0.1f) && Mathf.Abs(player.transform.position.z - doorwayCenter.z) < doorwaySize.y * 0.5f) return true;
            foreach (var e in EnemyAI.All)
                if (e != null && e.State != EnemyState.Gone && InZone(e.transform.position, 0f)) return true;
            return false;
        }

        public void Toggle(bool byPlayer)
        {
            isOpen = !isOpen;
            Refresh();
            bool metal = material == DoorMaterial.Metal;
            var clip = isOpen ? (metal ? openMetal : openWood) : (metal ? closeMetal : closeWood);
            if (clip != null && src != null)
            {
                float vol = 0.9f;
                if (!byPlayer && player != null) vol *= Mathf.Clamp01(1f - (Flat(player.transform.position) - Flat(doorwayCenter)).magnitude / 25f);
                src.pitch = Random.Range(0.94f, 1.06f);
                if (vol > 0.01f) src.PlayOneShot(clip, vol);
            }
            if (byPlayer)
            {
                var b = GameManager.Balance;
                NoiseSystem.Emit(doorwayCenter, b != null ? b.W(b.doorNoise) : 3.5f, isOpen ? "скрип дверей" : "грюкіт дверей");
            }
        }

        public void Refresh()
        {
            if (blocker != null) blocker.enabled = !isOpen;
            if (visual != null) visual.SetCell(isOpen ? 1 : 0, (int)material);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void OnGUI()
        {
            if (prompted != this || InventoryUI.IsOpen) return;
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) return;
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                hintStyle.normal.textColor = Color.white;
            }
            float k = Mathf.Clamp(Screen.height / 720f, 0.75f, 2f);
            hintStyle.fontSize = Mathf.RoundToInt(15f * k);
            string text = isOpen ? "Натисніть F, щоб закрити двері" : "Натисніть F, щоб відкрити двері";
            Vector2 size = hintStyle.CalcSize(new GUIContent(text)) + new Vector2(24f, 10f) * k;
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.78f, size.x, size.y), text, hintStyle);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.6f);
            Gizmos.DrawWireCube(doorwayCenter + Vector3.up * 0.1f, new Vector3(doorwaySize.x, 0.1f, doorwaySize.y));
        }
    }
}
