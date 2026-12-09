using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloSurvival
{
    // Inventory window: I opens/closes it (Esc also closes). Top-left corner, a third of the screen wide.
    // 5x5 grid, 4 quick slots ("Речі") and two weapon slots: melee and ranged.
    // Drag an item with the left mouse button; drop it on a weapon slot to take that weapon in hand.
    // Adds itself to every scene automatically, nothing to attach by hand.
    public class InventoryUI : MonoBehaviour
    {
        public const int GridColumns = 5, GridRows = 5;

        public static InventoryUI I { get; private set; }
        public static bool IsOpen => I != null && I.open;

        bool open;
        Texture2D white;
        GUIStyle title, caption, slotText, countText, nameText, hintText;
        PlayerInventory inv;
        PlayerGun gun;

        bool dragging;
        SlotRef dragFrom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (I != null) return;
            var go = new GameObject("InventoryUI");
            DontDestroyOnLoad(go);
            go.AddComponent<InventoryUI>();
        }

        void Awake()
        {
            I = this;
            white = Texture2D.whiteTexture;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (I == this) I = null;
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m) { open = false; dragging = false; inv = null; gun = null; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.IsOver) { open = false; dragging = false; return; }
            if (GameInput.InventoryPressed()) { open = !open; dragging = false; }
            else if (open && GameInput.CancelPressed()) { open = false; dragging = false; }
        }

        void OnGUI()
        {
            if (!open) return;
            GUI.depth = -10; // above the HUD
            if (inv == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) { inv = pc.GetComponent<PlayerInventory>(); gun = pc.GetComponent<PlayerGun>(); }
                if (inv == null) return;
            }
            Styles();

            const float margin = 10f, pad = 12f, gap = 4f, titleH = 30f, captionH = 24f, sectionGap = 10f;
            float sw = Screen.width, sh = Screen.height;

            // 7 rows of cells: 5 grid rows, the quick row and the weapon row
            float panelW = sw / 3f;
            float cell = (panelW - 2f * pad - (GridColumns - 1) * gap) / GridColumns;
            float fixedH = 2f * pad + titleH + (GridRows - 1) * gap + 2f * (sectionGap + captionH);
            float maxCell = (sh - 2f * margin - fixedH) / (GridRows + 2);
            if (cell > maxCell)
            {
                cell = maxCell;
                panelW = GridColumns * cell + (GridColumns - 1) * gap + 2f * pad;
            }
            float panelH = fixedH + (GridRows + 2) * cell;

            var panel = new Rect(margin, margin, panelW, panelH);
            Fill(panel, new Color(0.08f, 0.08f, 0.1f, 0.92f));
            Outline(panel, new Color(1f, 1f, 1f, 0.25f));

            float x0 = panel.x + pad, y = panel.y + pad;
            GUI.Label(new Rect(x0, y, panelW - 2f * pad, titleH), "Інвентар (I)", title);
            y += titleH;

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            SlotRef? hovered = null;
            Rect hoveredRect = default;

            void Slot(Rect r, SlotRef s, string emptyLabel)
            {
                var it = inv.Get(s);
                bool hover = r.Contains(mouse);
                if (hover) { hovered = s; hoveredRect = r; }
                bool isSource = dragging && dragFrom.Same(s);
                bool canDrop = dragging && hover && inv.CanPut(s.area, inv.Get(dragFrom));
                bool locked = s.area == SlotArea.Grid && !inv.hasBackpack;
                bool weaponSlot = s.area == SlotArea.Melee || s.area == SlotArea.Ranged;

                Color bg = weaponSlot ? new Color(0.22f, 0.2f, 0.16f, 0.95f) : new Color(0.2f, 0.2f, 0.23f, 0.95f);
                if (hover) bg = dragging ? (canDrop ? new Color(0.2f, 0.38f, 0.22f, 0.95f) : new Color(0.42f, 0.18f, 0.18f, 0.95f)) : new Color(0.32f, 0.32f, 0.36f, 0.95f);
                if (locked) bg = new Color(0.12f, 0.12f, 0.13f, 0.95f);
                Fill(r, bg);
                Outline(r, weaponSlot ? new Color(0.95f, 0.8f, 0.4f, hover ? 0.9f : 0.55f) : new Color(1f, 1f, 1f, hover ? 0.6f : 0.3f));

                if (!it.IsEmpty && !isSource) DrawItem(r, it);
                else if (it.IsEmpty && !string.IsNullOrEmpty(emptyLabel)) GUI.Label(r, emptyLabel, hintText);
                if (isSource && !it.IsEmpty) { var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.3f); DrawItem(r, it); GUI.color = old; }
            }

            for (int r = 0; r < GridRows; r++)
                for (int c = 0; c < GridColumns; c++)
                    Slot(new Rect(x0 + c * (cell + gap), y + r * (cell + gap), cell, cell), new SlotRef(SlotArea.Grid, r * GridColumns + c), null);
            if (!inv.hasBackpack)
                GUI.Label(new Rect(x0, y, GridColumns * cell + (GridColumns - 1) * gap, GridRows * cell + (GridRows - 1) * gap),
                    "Потрібен рюкзак\n(поки що є тільки кишені нижче)", hintText);
            y += GridRows * cell + (GridRows - 1) * gap + sectionGap;

            GUI.Label(new Rect(x0, y, panelW - 2f * pad, captionH), inv.hasBackpack ? "Речі" : "Кишені", caption);
            y += captionH;
            for (int c = 0; c < PlayerInventory.QuickSize; c++)
                Slot(new Rect(x0 + c * (cell + gap), y, cell, cell), new SlotRef(SlotArea.Quick, c), null);
            y += cell + sectionGap;

            GUI.Label(new Rect(x0, y, panelW - 2f * pad, captionH), "Зброя в руках", caption);
            y += captionH;
            Slot(new Rect(x0, y, cell, cell), new SlotRef(SlotArea.Melee, 0), "Ближній\nбій");
            Slot(new Rect(x0 + cell + gap, y, cell, cell), new SlotRef(SlotArea.Ranged, 0), "Дальній\nбій");
            GUI.Label(new Rect(x0 + 2f * (cell + gap), y, panelW - 2f * pad - 2f * (cell + gap), cell),
                "Перетягніть зброю\nв слот, щоб взяти\nїї в руки", hintText);

            // drag and drop
            if (e.type == EventType.MouseDown && e.button == 0 && hovered.HasValue && !inv.Get(hovered.Value).IsEmpty)
            {
                dragging = true; dragFrom = hovered.Value; e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && dragging)
            {
                if (hovered.HasValue) inv.TryMove(dragFrom, hovered.Value);
                dragging = false; e.Use();
            }

            if (dragging)
            {
                var it = inv.Get(dragFrom);
                if (it.IsEmpty) dragging = false;
                else DrawItem(new Rect(mouse.x - cell * 0.4f, mouse.y - cell * 0.4f, cell * 0.8f, cell * 0.8f), it);
            }
            else if (hovered.HasValue)
            {
                var it = inv.Get(hovered.Value);
                if (!it.IsEmpty) GUI.Label(new Rect(hoveredRect.x + 3f, hoveredRect.y + 2f, hoveredRect.width, 18f), ItemDB.Name(it.type), nameText);
            }
        }

        void DrawItem(Rect r, InvItem it)
        {
            var icon = ItemDB.Icon(it.type);
            float pad = r.width * 0.12f;
            if (icon != null) GUI.DrawTexture(new Rect(r.x + pad, r.y + pad, r.width - 2f * pad, r.height - 2f * pad), icon, ScaleMode.ScaleToFit);
            else GUI.Label(r, ItemDB.Name(it.type), slotText);

            string count = null;
            if (ItemDB.Stackable(it.type)) count = it.count.ToString();
            else if (it.type == ItemType.Pistol && gun != null) count = $"{gun.inMag}/{gun.magazineSize}";
            if (count != null) GUI.Label(new Rect(r.x, r.y, r.width - 4f, r.height - 2f), count, countText);
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = Color.white;
            caption = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            slotText = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            slotText.normal.textColor = Color.white;
            countText = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
            countText.normal.textColor = Color.white;
            nameText = new GUIStyle(slotText) { alignment = TextAnchor.UpperLeft, fontSize = 11 };
            hintText = new GUIStyle(slotText) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            hintText.normal.textColor = new Color(1f, 1f, 1f, 0.45f);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Outline(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 1f), c);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            Fill(new Rect(r.x, r.y, 1f, r.height), c);
            Fill(new Rect(r.x + r.width - 1f, r.y, 1f, r.height), c);
        }
    }
}
