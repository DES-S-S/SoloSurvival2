using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloSurvival
{
    // Timer, goal (backpack, then exit), win/lose, test log and a simple HUD.
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public BalanceConfig balance;
        public static BalanceConfig Balance => I != null ? I.balance : null;

        public PlayerController player;
        public LootPickup loot;
        public ExitZone exitZone;
        public bool startWithDebugView;

        public bool IsOver { get; private set; }
        /// <summary>The story ended with a cutscene: the director draws the ending, no result box.</summary>
        public bool StoryEnded { get; private set; }
        public bool DebugView { get; private set; }
        public bool HasLoot { get; private set; }
        public float TimeSinceStart { get; private set; }
        public int Spotted { get; private set; }
        public int Kills { get; private set; }

        readonly List<string> log = new List<string>();
        readonly HashSet<string> once = new HashSet<string>();
        string resultTitle, resultText;
        float hintTimer;
        string hintText;
        GUIStyle box, label, big, small;

        void Awake()
        {
            I = this;
            DebugView = startWithDebugView;
            if (StoryDirector.I == null) Log("хвиля заходить у село з півночі двома групами");
        }

        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            // R reloads the pistol during play, so it restarts only on the end screen; F5 restarts any time
            if ((IsOver && GameInput.RestartPressed()) || GameInput.QuickRestartPressed()) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            if (GameInput.DebugPressed()) DebugView = !DebugView;
            if (IsOver) return;

            TimeSinceStart += Time.deltaTime;
            hintTimer = Mathf.Max(0f, hintTimer - Time.deltaTime);

            if (player == null) return;
            Vector3 pp = player.transform.position;
            if (!HasLoot && loot != null)
            {
                Vector3 d = loot.transform.position - pp; d.y = 0f;
                if (d.magnitude < loot.radius)
                {
                    HasLoot = true;
                    if (loot.pickupClip != null) AudioSource.PlayClipAtPoint(loot.pickupClip, pp);
                    loot.gameObject.SetActive(false);
                    Log("гравець забрав рюкзак");
                    var inv = player.GetComponent<PlayerInventory>();
                    if (inv != null) inv.GiveBackpack();
                    ShowHint("Рюкзак: тепер є місце для речей (I)", 2.5f);
                }
            }
            if (exitZone != null && exitZone.Contains(pp))
            {
                if (HasLoot) Win();
                else ShowHint("Спершу заберіть рюкзак", 1.5f);
            }
        }

        public void Log(string s) { log.Insert(0, $"{TimeSinceStart:0.0} с: {s}"); if (log.Count > 40) log.RemoveAt(log.Count - 1); Debug.Log("[Хвиля] " + log[0]); }
        public void LogOnce(string key, string s) { if (once.Add(key)) Log(s); }
        public void RegisterSpotted() { Spotted++; }
        GUIStyle demoStyle;
        public void ShowHint(string text, float seconds) { hintText = text; hintTimer = seconds; }

        // Story finale: freeze the world (zombies and the player stop), the director plays the cutscene.
        public void EndStory()
        {
            if (IsOver) return;
            IsOver = true;
            StoryEnded = true;
            Log("гравець заправив машину і поїхав");
        }
        public void RegisterKill() { Kills++; }

        public void Lose()
        {
            if (IsOver) return;
            Log("ворог впіймав гравця");
            Finish("Вас впіймали");
        }

        public void Win()
        {
            if (IsOver) return;
            Log("гравець дійшов до виходу");
            Finish("Ви вибралися з села");
        }

        void Finish(string title)
        {
            IsOver = true;
            resultTitle = title;
                        resultText = $"Час: {TimeSinceStart:0.0} с.  Вас помітили {Spotted} раз.  Вбито зомбі: {Kills}.\nR: почати заново";
        }

        void OnGUI()
        {
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, padding = new RectOffset(10, 10, 8, 8), wordWrap = true };
                label = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
                label.normal.textColor = Color.white;
                big = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                big.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, padding = new RectOffset(8, 8, 6, 6) };
            }

            if (StoryEnded) return;   // the cutscene owns the screen
            string goal = StoryDirector.I != null ? StoryDirector.I.Goal : HasLoot ? "Дійдіть до виходу внизу справа" : "Заберіть рюкзак внизу зліва";
            var gun = player != null ? player.GetComponent<PlayerGun>() : null;
            var hp = player != null ? player.GetComponent<PlayerHealth>() : null;
            string hpLine = hp != null ? $"ХП: {hp.HP:0} / {hp.MaxHP:0}" : "ХП: -";
            var pinv = player != null ? player.GetComponent<PlayerInventory>() : null;
            var pc = player != null ? player.GetComponent<PlayerController>() : null;
            string gunLine;
            if (gun != null && gun.hasPistol) gunLine = gun.IsReloading ? "В руках: пістолет (перезарядка...)" : $"В руках: пістолет {gun.inMag}/{gun.magazineSize}, запас {gun.ammo}";
            else gunLine = "В руках: " + (pinv == null || pinv.MeleeWeapon == ItemType.None ? "кулаки" : ItemDB.Name(pinv.MeleeWeapon).ToLower());
            if (pc != null && pc.IsCrouching) gunLine += "  [присід]";
            string dn = DayNightCycle.I != null ? (DayNightCycle.IsNight ? "Ніч" : "День") + $", зміна через {DayNightCycle.I.SecondsToChange():0} с" : "";
            if (DemoInput.Active)   // trailer recording: only the goal and what is in hand, no test panels
            {
                float k = Mathf.Clamp(Screen.height / 720f, 0.75f, 2.5f);
                if (demoStyle == null) { demoStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true }; demoStyle.normal.textColor = Color.white; }
                demoStyle.fontSize = Mathf.RoundToInt(15 * k);
                demoStyle.padding = new RectOffset(Mathf.RoundToInt(10 * k), Mathf.RoundToInt(10 * k), Mathf.RoundToInt(6 * k), Mathf.RoundToInt(6 * k));
                GUI.Box(new Rect(12 * k, 12 * k, 420 * k, 56 * k), $"Мета: {goal}\n{gunLine}", demoStyle);
            }
            else if (!InventoryUI.IsOpen) // the inventory takes the top-left corner while open
            {
            GUI.Box(new Rect(10, 10, 300, 168),
                $"Час: {TimeSinceStart:0.0} с\n{hpLine}\n{gunLine}\n{dn}\nВбито зомбі: {Kills}\nВас помітили: {Spotted} раз\nМета: {goal}", box);
            GUI.Box(new Rect(10, 184, 300, 78),
                "WASD: ходити, Shift: бігти, C / Ctrl: присід (без звуку), I: інвентар\n1: ближній бій, 2: пістолет. ПКМ: прицілитись, ЛКМ: удар / постріл\nR: перезарядка, Tab: налагодження, F5: заново", small);
            }

            if (!DemoInput.Active) GUI.Box(new Rect(Screen.width - 330, 10, 320, 260), "Що сталося (для тесту)\n" + string.Join("\n", log.GetRange(0, Mathf.Min(14, log.Count))), small);

            if (hintTimer > 0f && !string.IsNullOrEmpty(hintText))
            {
                var c = GUI.color; GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(hintTimer * 2f));
                if (DemoInput.Active) big.fontSize = Mathf.RoundToInt(28 * Mathf.Clamp(Screen.height / 720f, 0.75f, 2.5f));
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, Screen.height * 0.08f), hintText, big);
                GUI.color = c;
            }

            if (DebugView && Camera.main != null)
            {
                foreach (var e in EnemyAI.All)
                {
                    Vector3 vp = Camera.main.WorldToViewportPoint(e.transform.position + Vector3.up * 2f);
                    Vector3 sp = new Vector3(vp.x * Screen.width, vp.y * Screen.height, vp.z);
                    if (sp.z < 0) continue;
                    string s = (e.State == EnemyState.Patrol ? "патруль" : e.State == EnemyState.Suspicion ? "підозра" : e.State == EnemyState.Chase ? "погоня" : "пошук") + $" {e.HP:0}хп";
                    GUI.Label(new Rect(sp.x - 80, Screen.height - sp.y - 10, 160, 20), s, label);
                }
                GUI.Label(new Rect(0, Screen.height - 30, Screen.width, 24), "режим налагодження (Tab)", label);
            }

            if (IsOver)
            {
                GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");
                GUI.Label(new Rect(0, Screen.height / 2 - 60, Screen.width, 50), resultTitle, big);
                var s = new GUIStyle(label) { fontSize = 16 };
                GUI.Label(new Rect(0, Screen.height / 2, Screen.width, 60), resultText, s);
            }
        }
    }
}
