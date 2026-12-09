using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SoloSurvival
{
    // Trailer autopilot: plays Level 01 from the forest to the car through the normal game input (DemoInput),
    // so everything on screen is the real game: walking, running, sneaking, looting, doors, pistol with the
    // crosshair, melee with the range ring, zombies reacting to noise, the story goals and the ending.
    // Started by the editor menu "Solo Survival/Record Trailer" (or set DemoPilot.Requested before Play).
    // Writes chapter marks (seconds since the start) to Recordings/trailer_marks.txt for editing the trailer.
    [DefaultExecutionOrder(-500)]
    public class DemoPilot : MonoBehaviour
    {
        public static bool Requested;
        public static bool Done { get; private set; }
        public static readonly List<string> Marks = new List<string>();
        public static float StartTime { get; private set; }
        public const int Seed = 20261209;

        PlayerController pc;
        PlayerGun gun;
        PlayerMelee melee;
        PlayerInventory inv;
        PlayerStamina stamina;
        Camera cam;
        bool fighting;
        bool runHyst;
        bool meleeKillShown;
        int meleeSwings;
        readonly Dictionary<EnemyAI, float> ignoreUntil = new Dictionary<EnemyAI, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            Requested = UnityEditor.SessionState.GetBool("SoloSurvival.Demo", false);
#endif
            if (!Requested) return;
            Random.InitState(Seed);   // same zombies and loot on every take
            DemoInput.Reset();
            DemoInput.Active = true;
            Done = false;
            Marks.Clear();
            var go = new GameObject("DemoPilot");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoPilot>();
        }

        IEnumerator Start()
        {
            yield return null;
            pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) { Debug.LogError("[Demo] no player"); Finish(); yield break; }
            gun = pc.GetComponent<PlayerGun>();
            melee = pc.GetComponent<PlayerMelee>();
            inv = pc.GetComponent<PlayerInventory>();
            stamina = pc.GetComponent<PlayerStamina>();
            cam = Camera.main;
            StartTime = Time.time;
            Mark("start");
            StartCoroutine(WatchDeath());
            yield return Script();
            Mark("end");
            Finish();
        }

        // the hero can die for real: then the take is over
        IEnumerator WatchDeath()
        {
            while (!Done)
            {
                var gm = GameManager.I;
                if (gm != null && gm.IsOver && !gm.StoryEnded) { Mark("died"); yield return new WaitForSeconds(2f); Finish(); StopAllCoroutines(); yield break; }
                yield return null;
            }
        }

        void Finish()
        {
            Done = true;
            DemoInput.Reset();
            try
            {
                System.IO.Directory.CreateDirectory("Recordings");
                System.IO.File.WriteAllLines("Recordings/trailer_marks.txt", Marks);
            }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
            Debug.Log("[Demo] finished:\n" + string.Join("\n", Marks));
        }

        void Mark(string name) { Marks.Add($"{Time.time:0.00} {name}"); Debug.Log($"[Demo] {Time.time:0.00} {name}"); }

        // ------------------------------------------------------------------ the route
        IEnumerator Script()
        {
            var sd = StoryDirector.I;
            yield return Wait(1.2f);   // look around

            // 1. forest trail to the first house
            yield return Go(false, false, P(17, 19), P(22, 25), P(26.5f, 29.5f));
            Mark("house");
            if (sd != null && sd.startHouse != null) yield return Loot(sd.startHouse);
            Mark("pistol");

            // 2. the backpack by the house
            yield return Go(false, false, P(34f, 30.5f), P(36.5f, 29f));
            Mark("backpack");
            yield return Wait(0.6f);

            // 3. trail to the road, running
            yield return Go(true, false, P(38, 33), P(44, 38), P(48.5f, 45), P(51.5f, 51.5f), P(53.5f, 54.5f), P(62, 56));
            Mark("road");
            Press(ref DemoInput.slot2Frame);   // pistol in hand for the village
            yield return Wait(0.5f);

            // 4. the village: along the road, fights as they come, one house with a melee weapon
            Mark("village");
            var lootHouses = PickLootHouses(sd);
            var road = new List<Vector3>();
            for (float x = 72; x <= 162; x += 6) road.Add(P(x, 55.5f));
            foreach (var p in road)
            {
                while (lootHouses.Count > 0 && p.x >= Door(lootHouses[0]).x - 3f)
                {
                    Mark("loot_house");
                    bool hadMelee = inv.MeleeWeapon != ItemType.None;
                    yield return Loot(lootHouses[0]);
                    lootHouses.RemoveAt(0);
                    if (!hadMelee && inv.MeleeWeapon != ItemType.None) Mark("melee_found");
                }
                yield return Go(false, false, p);
            }

            // 5. the petrol station: the jerrycan in the shop
            Press(ref DemoInput.slot2Frame);
            yield return Go(true, false, P(170, 56), P(182, 57.5f));
            Mark("station");
            if (sd != null && sd.shopHouse != null) yield return Loot(sd.shopHouse);
            Mark("jerrycan");

            // 6. the bridge is down: the forest trail, sneaking first
            yield return Go(false, false, P(186, 54.5f), P(186, 52.8f));
            Mark("sneak");
            yield return Go(false, true, P(189, 47), P(195, 40), P(199, 36));
            Mark("forest");
            yield return Go(true, false, P(202, 33), P(207, 26), P(211, 19), P(213.5f, 14.2f));

            // 7. the car
            Mark("car");
            DemoInput.mouse = ScreenOf(sd != null && sd.car != null ? sd.car.position : P(214, 10.5f));
            yield return Wait(0.5f);
            Press(ref DemoInput.interactFrame);
            Mark("refuel");
            yield return new WaitForSeconds(11.5f);
        }

        // ------------------------------------------------------------------ actions
        static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

        IEnumerator Wait(float s)
        {
            float t = 0f;
            DemoInput.move = Vector2.zero;
            while (t < s)
            {
                if (Threat() != null) yield return Fight();
                t += Time.deltaTime;
                yield return null;
            }
        }

        // Walks through the points; fights whatever attacks on the way. run: with Shift while stamina lasts.
        IEnumerator Go(bool run, bool crouch, params Vector3[] pts)
        {
            foreach (var target in pts)
            {
                float stuck = 0f, lastD = float.MaxValue, side = 0f;
                while (true)
                {
                    if (!fighting && Threat() != null) { yield return Fight(); lastD = float.MaxValue; }
                    Vector3 d = target - pc.transform.position; d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < 0.45f) break;
                    Vector3 dir = d / dist;
                    // stuck on a corner: sidestep for a moment
                    if (dist > lastD - 0.02f) stuck += Time.deltaTime; else stuck = 0f;
                    lastD = Mathf.Min(lastD, dist);
                    if (stuck > 0.5f) { side = 0.6f; stuck = 0f; lastD = float.MaxValue; }
                    if (side > 0f) { side -= Time.deltaTime; dir = (dir + Vector3.Cross(Vector3.up, dir) * 1.2f).normalized; }
                    if (stamina != null) runHyst = runHyst ? stamina.Current > 15f : stamina.Current > 55f;
                    DemoInput.run = run && runHyst && dist > 2f;
                    DemoInput.crouch = crouch;
                    DemoInput.move = new Vector2(dir.x, dir.z);
                    DemoInput.mouse = ScreenOf(pc.transform.position + dir * 4f);
                    yield return null;
                }
            }
            DemoInput.move = Vector2.zero;
            DemoInput.run = false;
            DemoInput.crouch = false;
        }

        // Door of a house (all doors face south): the point in front of it.
        static Vector3 Door(EnterableHouse h)
        {
            HouseDoor best = null; float bd = float.MaxValue;
            Vector3 c = h.footprintSize.sqrMagnitude > 0f ? h.footprintCenter : h.transform.position;
            foreach (var d in HouseDoor.All)
            {
                float dd = (d.doorwayCenter - c).sqrMagnitude;
                if (dd < bd) { bd = dd; best = d; }
            }
            return best != null ? new Vector3(best.doorwayCenter.x, 0f, best.doorwayCenter.z - 1.4f) : c - new Vector3(1.389f, 0f, h.footprintSize.y * 0.5f + 0.6f);
        }

        static HouseDoor DoorOf(EnterableHouse h)
        {
            HouseDoor best = null; float bd = float.MaxValue;
            Vector3 c = h.footprintSize.sqrMagnitude > 0f ? h.footprintCenter : h.transform.position;
            foreach (var d in HouseDoor.All)
            {
                float dd = (d.doorwayCenter - c).sqrMagnitude;
                if (dd < bd) { bd = dd; best = d; }
            }
            return best;
        }

        static bool Inside(EnterableHouse h, Vector3 p)
        {
            Vector3 c = h.footprintSize.sqrMagnitude > 0f ? h.footprintCenter : h.transform.position;
            Vector2 half = (h.footprintSize.sqrMagnitude > 0f ? h.footprintSize : new Vector2(8f, 7.5f)) * 0.5f;
            return Mathf.Abs(p.x - c.x) < half.x && Mathf.Abs(p.z - c.z) < half.y;
        }

        // Opens the door, picks up everything inside, comes back out.
        IEnumerator Loot(EnterableHouse h)
        {
            Vector3 outside = Door(h);
            var door = DoorOf(h);
            yield return Go(false, false, outside);
            if (door != null && !door.isOpen)
            {
                DemoInput.mouse = ScreenOf(door.doorwayCenter);
                yield return Wait(0.25f);
                Press(ref DemoInput.interactFrame);
                yield return Wait(0.5f);
            }
            Vector3 inside = outside + new Vector3(0f, 0f, 2.6f);
            yield return Go(false, false, inside);
            for (int guard = 0; guard < 6; guard++)
            {
                ItemPickup next = null; float nd = float.MaxValue;
                foreach (var it in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
                {
                    if (it == null || !Inside(h, it.transform.position)) continue;
                    if (it.type == ItemType.Jerrycan && !inv.hasBackpack) continue;
                    float d = (it.transform.position - pc.transform.position).sqrMagnitude;
                    if (d < nd) { nd = d; next = it; }
                }
                if (next == null) break;
                Vector3 p = next.transform.position; p.y = 0f;
                yield return Go(false, false, p);
                yield return Wait(0.35f);
            }
            yield return Go(false, false, inside, outside);
        }

        // Houses of the north row (door to the road) worth a visit: the first one with a melee weapon and the
        // first one with ammo (at most two), in the order they come along the road.
        static List<EnterableHouse> PickLootHouses(StoryDirector sd)
        {
            var res = new List<EnterableHouse>();
            if (sd == null || sd.villageHouses == null) return res;
            var houses = new List<EnterableHouse>();
            foreach (var h in sd.villageHouses)
            {
                if (h == null) continue;
                Vector3 c = h.footprintSize.sqrMagnitude > 0f ? h.footprintCenter : h.transform.position;
                if (c.z > 56f && c.x > 76f && c.x < 150f) houses.Add(h);
            }
            houses.Sort((a, b) => Door(a).x.CompareTo(Door(b).x));
            var items = FindObjectsByType<ItemPickup>(FindObjectsSortMode.None);
            bool melee = false, ammo = false;
            foreach (var h in houses)
            {
                bool hm = false, ha = false;
                foreach (var it in items)
                    if (it != null && Inside(h, it.transform.position)) { if (ItemDB.IsMelee(it.type)) hm = true; if (it.type == ItemType.Ammo) ha = true; }
                if ((hm && !melee) || (ha && !ammo)) { res.Add(h); melee |= hm; ammo |= ha; }
                if (res.Count >= 2 || (melee && ammo)) break;
            }
            return res;
        }

        // ------------------------------------------------------------------ fighting
        EnemyAI Threat()
        {
            EnemyAI best = null; float bd = float.MaxValue;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || !e.isActiveAndEnabled || e.State == EnemyState.Gone || e.HP <= 0f) continue;
                if (ignoreUntil.TryGetValue(e, out float until) && Time.time < until) continue;
                float d = Vector3.Distance(Flat(e.transform.position), Flat(pc.transform.position));
                bool hunting = e.State == EnemyState.Chase || e.State == EnemyState.Suspicion;
                bool close = d < 3.2f;
                if (!close && !((hunting && d < 15f) || d < 6f)) continue;
                if (!close && !Clear(e)) continue;   // behind a wall: don't waste bullets, keep going
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // Nothing solid (houses, fences, map borders) between the hero and the zombie.
        bool Clear(EnemyAI e)
        {
            Vector3 a = pc.transform.position; a.y = 1f;
            Vector3 b = e.transform.position; b.y = 1f;
            Vector3 d = b - a; float len = d.magnitude;
            if (len < 0.01f) return true;
            foreach (var h in Physics.RaycastAll(a, d / len, len, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<Obstacle>() != null) return false;
            return true;
        }

        bool Alone(EnemyAI target)
        {
            foreach (var e in EnemyAI.All)
                if (e != null && e != target && e.isActiveAndEnabled && e.State != EnemyState.Gone && e.HP > 0f
                    && Vector3.Distance(e.transform.position, pc.transform.position) < 9f) return false;
            return true;
        }

        IEnumerator Fight()
        {
            fighting = true;
            DemoInput.run = false;
            DemoInput.crouch = false;
            float timeout = 0f;
            EnemyAI e;
            EnemyAI current = null;
            while ((e = Threat()) != null)
            {
                if (e != current) { current = e; timeout = 0f; }
                if (timeout > 7f) { ignoreUntil[e] = Time.time + 8f; continue; }   // can't reach it (behind a wall): move on
                timeout += Time.deltaTime;
                Vector3 to = Flat(e.transform.position) - Flat(pc.transform.position);
                float dist = to.magnitude;
                DemoInput.mouse = ScreenOf(e.transform.position);
                bool hasMelee = inv.MeleeWeapon != ItemType.None;
                bool pistolOk = inv.PistolEquipped && (gun.inMag > 0 || gun.ammo > 0);
                var hp = pc.GetComponent<PlayerHealth>();
                bool healthy = hp == null || hp.HP >= hp.MaxHP * 0.9f;
                bool useMelee = !pistolOk || (hasMelee && Alone(e) && meleeSwings < 3 && healthy);

                // the right hand
                if (useMelee && inv.hand != PlayerInventory.Hand.Melee) { DemoInput.aim = false; Press(ref DemoInput.slot1Frame); yield return null; continue; }
                if (!useMelee && inv.hand != PlayerInventory.Hand.Ranged) { DemoInput.aim = false; Press(ref DemoInput.slot2Frame); yield return null; continue; }

                if (!useMelee)
                {
                    // too close for comfort: step back while aiming
                    if (dist < 2.2f) { Vector3 away = -to / Mathf.Max(0.01f, dist); DemoInput.move = new Vector2(away.x, away.z); }
                    else DemoInput.move = Vector2.zero;
                    if (gun.inMag == 0 && !gun.IsReloading) { DemoInput.aim = false; Press(ref DemoInput.reloadFrame); }
                    else if (!gun.IsReloading)
                    {
                        DemoInput.aim = true;
                        if (gun.AimReady && gun.CanShoot) { Press(ref DemoInput.fireFrame); yield return new WaitForSeconds(0.32f); }
                    }
                }
                else
                {
                    DemoInput.aim = true;   // range ring
                    float reach = melee.Reach(inv.MeleeWeapon);
                    if (dist > reach * 0.8f) { Vector3 dir = to / Mathf.Max(0.01f, dist); DemoInput.move = new Vector2(dir.x, dir.z); }
                    else
                    {
                        DemoInput.move = Vector2.zero;
                        if (!melee.IsAttacking) { Press(ref DemoInput.fireFrame); meleeSwings++; yield return new WaitForSeconds(0.15f); }
                    }
                    if (e.HP <= 0f || e.State == EnemyState.Gone) { meleeKillShown = true; Mark("melee_kill"); }
                }
                yield return null;
            }
            if (inv.MeleeWeapon != ItemType.None && meleeKillShown && inv.PistolEquipped && inv.hand == PlayerInventory.Hand.Melee) Press(ref DemoInput.slot2Frame);
            DemoInput.aim = false;
            DemoInput.move = Vector2.zero;
            yield return new WaitForSeconds(0.25f);
            fighting = false;
        }

        // coroutines resume after this frame's Updates, so the "key press" lands in the next frame
        static void Press(ref int frame) { frame = Time.frameCount + 1; }

        Vector2 ScreenOf(Vector3 world)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return Vector2.zero;
            Vector3 vp = cam.WorldToViewportPoint(world);
            return new Vector2(vp.x * Screen.width, vp.y * Screen.height);
        }

        void OnDestroy() { DemoInput.Active = false; DemoInput.Reset(); }
    }
}
