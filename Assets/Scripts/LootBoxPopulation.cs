using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class LootBoxSaveData
{
    public Vector3 position;
    public float yaw;
    // 0-2 are medical items, 3 is coins, 4 is a scrap pile.
    public int item;
    public int amount;
    public bool opened;
    public bool hasShelter;
    public bool scrapPile;
}

// One pickup per key press, even when several objects are in range.
public static class PickupInput
{
    private static int usedFrame = -1;
    public static bool TryConsume()
    {
        if (usedFrame == Time.frameCount) return false;
        usedFrame = Time.frameCount;
        return true;
    }
    public static bool UsedThisFrame => usedFrame == Time.frameCount;
}

/// <summary>Places supply crates on the ground and on accessible ground-floor surfaces.</summary>
public sealed class LootBoxPopulation : MonoBehaviour
{
    private static readonly string[] CityGrounds =
    {
        "Town Ground", "Outer District Ground", "East Square Ground", "West Square Ground", "Rear Square Ground"
    };
    private static readonly string[] ForestGrounds =
    {
        "West Meadow", "East Meadow", "North Meadow", "South Meadow",
        "Northern Wilderness Ground", "Far Northern Wilderness Ground", "Southern Wilderness Ground",
        "Far Southern Wilderness Ground", "Eastern Wilderness Ground", "Western Wilderness Ground"
    };

    private readonly List<LootBoxSaveData> boxes = new List<LootBoxSaveData>();
    private readonly List<GameObject> lids = new List<GameObject>();
    private readonly List<GameObject> scrapObjects = new List<GameObject>();
    private System.Random random;
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private PlayerMoney money;
    private Material wood, band, lidMaterial;
    private int nearby = -1;
    private string message;
    private float messageUntil;
    private GUIStyle promptStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "3D screen") return;
        var root = new GameObject("Supply Crates");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<LootBoxPopulation>().Initialize(GameSaveController.PendingLootBoxes);
    }

    private void Initialize(LootBoxSaveData[] saved)
    {
        random = new System.Random(unchecked(Environment.TickCount ^ Guid.NewGuid().GetHashCode()));
        wood = MakeMaterial(new Color(0.34f, 0.21f, 0.10f));
        band = MakeMaterial(new Color(0.20f, 0.27f, 0.25f));
        lidMaterial = MakeMaterial(new Color(0.47f, 0.32f, 0.16f));
        if (saved != null)
        {
            foreach (var box in saved)
                if (box != null && GameSaveController.IsFinite(box.position) &&
                    !float.IsNaN(box.yaw) && !float.IsInfinity(box.yaw) &&
                    box.item >= 0 && box.item <= 4 && box.amount > 0 && box.amount <= 1000)
                {
                    if (box.hasShelter) BuildShelter(box.position, box.yaw);
                    AddBox(box);
                }
            // Older saves predate salvage piles. Add them once when loading.
            bool hasScrap = false;
            foreach (var box in boxes) if (box.item == 4) { hasScrap = true; break; }
            if (!hasScrap) PlaceScrap();
            return;
        }

        Physics.SyncTransforms();
        PlaceOnGround(FindGrounds(CityGrounds), 6, 22f, false);
        PlaceOnGround(FindGrounds(ForestGrounds), 4, 65f, false);

        var floors = new List<Collider>();
        var doors = new List<Collider>();
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.gameObject.scene != gameObject.scene || c.isTrigger || !c.enabled) continue;
            string n = c.name;
            if (n == "Entry Door") doors.Add(c);
            if ((n.IndexOf("Exposed Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("interior floor", StringComparison.OrdinalIgnoreCase) >= 0) &&
                c.bounds.max.y < 3f) floors.Add(c);
        }
        floors.Sort((a, b) => string.CompareOrdinal(HierarchyPath(a.transform), HierarchyPath(b.transform)));
        PlaceOnGround(floors, 2, 6f, true);
        PlaceShelters(doors, 2);
        PlaceScrap();
    }

    private void PlaceScrap()
    {
        Physics.SyncTransforms();
        PlaceOnGround(FindGrounds(CityGrounds), 7, 18f, false, true);
        PlaceOnGround(FindGrounds(ForestGrounds), 6, 45f, false, true);
    }

    private static string HierarchyPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }

    private static List<Collider> FindGrounds(string[] names)
    {
        var result = new List<Collider>();
        foreach (string n in names)
        {
            GameObject obj = GameObject.Find(n);
            if (obj != null && obj.TryGetComponent<Collider>(out var c) && c.enabled) result.Add(c);
        }
        return result;
    }

    private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

    private void PlaceOnGround(List<Collider> grounds, int target, float spacing, bool indoors, bool scrap = false)
    {
        if (grounds.Count == 0) return;
        int placed = 0;
        for (int attempt = 0; attempt < target * 100 && placed < target; attempt++)
        {
            Collider ground = grounds[attempt % grounds.Count];
            Bounds b = ground.bounds;
            if (b.size.x < 1.5f || b.size.z < 1.5f) continue;
            Vector3 origin = new Vector3(Range(b.min.x + 0.65f, b.max.x - 0.65f),
                b.max.y + 1f, Range(b.min.z + 0.65f, b.max.z - 0.65f));
            if (!ground.Raycast(new Ray(origin, Vector3.down), out RaycastHit hit, b.size.y + 2f) ||
                hit.normal.y < 0.85f) continue;
            Vector3 p = hit.point;
            bool close = false;
            foreach (var box in boxes)
                if ((box.position - p).sqrMagnitude < spacing * spacing) { close = true; break; }
            if (close || Blocked(p, ground)) continue;
            if (!indoors && Physics.Raycast(p + Vector3.up * 0.9f, Vector3.up, 80f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

            var data = RollBox(p, Range(0f, 360f), false);
            if (scrap) { data.scrapPile = true; data.item = 4; data.amount = random.Next(2, 6); }
            AddBox(data);
            placed++;
        }
    }

    private LootBoxSaveData RollBox(Vector3 p, float yaw, bool shelter)
    {
        int roll = random.Next(100);
        int item = roll < 40 ? 0 : roll < 65 ? 1 : roll < 77 ? 2 : 3;
        return new LootBoxSaveData
        {
            position = p, yaw = yaw, item = item, hasShelter = shelter,
            amount = item == 3 ? random.Next(80, 251) : item == 0 ? random.Next(1, 4) : 1
        };
    }

    // Most town facades are solid. Add small open-front storage rooms near
    // clear entrances so the indoor crates remain reachable.
    private void PlaceShelters(List<Collider> doors, int target)
    {
        for (int i = doors.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            Collider temp = doors[i]; doors[i] = doors[j]; doors[j] = temp;
        }
        int placed = 0;
        foreach (Collider door in doors)
        {
            if (placed >= target) break;
            if (door == null || door.transform.parent == null) continue;
            Vector3 outward = Vector3.ProjectOnPlane(door.bounds.center - door.transform.parent.position, Vector3.up);
            if (outward.sqrMagnitude < 0.1f) continue;
            Vector3 forward = Vector3.ProjectOnPlane(door.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.1f) continue;
            if (Vector3.Dot(forward, outward) < 0f) forward = -forward;
            Vector3 center = door.bounds.center + forward * 4.2f;
            float startY = door.bounds.min.y + 0.6f;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(center.x, startY, center.z), Vector3.down,
                3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            bool found = false;
            foreach (var hit in hits)
            {
                if (hit.normal.y < 0.85f || hit.distance >= distance ||
                    hit.collider.GetComponentInParent<CharacterController>() != null) continue;
                distance = hit.distance; center.y = hit.point.y + 0.025f; found = true;
            }
            if (!found) continue;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            bool blocked = false;
            foreach (Collider c in Physics.OverlapBox(center + Vector3.up * 1.25f,
                new Vector3(1.7f, 1.22f, 1.5f), rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c.bounds.max.y <= center.y + 0.04f || c.GetComponentInParent<CharacterController>() != null) continue;
                blocked = true; break;
            }
            if (blocked) continue;
            foreach (var box in boxes)
                if ((box.position - center).sqrMagnitude < 36f) { blocked = true; break; }
            if (blocked) continue;
            float yaw = rotation.eulerAngles.y;
            BuildShelter(center, yaw);
            AddBox(RollBox(center, yaw, true));
            placed++;
        }
    }

    private void BuildShelter(Vector3 center, float yaw)
    {
        var room = new GameObject("Open supply store");
        room.transform.SetParent(transform, false);
        room.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        Solid(room.transform, new Vector3(-1.6f, 1.2f, 0f), new Vector3(0.16f, 2.4f, 3f), wood);
        Solid(room.transform, new Vector3(1.6f, 1.2f, 0f), new Vector3(0.16f, 2.4f, 3f), wood);
        Solid(room.transform, new Vector3(0f, 1.2f, -1.42f), new Vector3(3.2f, 2.4f, 0.16f), wood);
        Solid(room.transform, new Vector3(0f, 2.45f, 0f), new Vector3(3.5f, 0.18f, 3.2f), band);
    }

    private static void Solid(Transform parent, Vector3 position, Vector3 size, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static bool Blocked(Vector3 p, Collider ground)
    {
        foreach (Collider c in Physics.OverlapBox(p + Vector3.up * 0.38f,
                     new Vector3(0.52f, 0.34f, 0.46f), Quaternion.identity,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (c == ground || c.GetComponentInParent<CharacterController>() != null ||
                c.GetComponentInParent<ZombieChaser>() != null) continue;
            return true;
        }
        return false;
    }

    private Material MakeMaterial(Color color)
    {
        // Use the built-in standard shader, or the active pipeline's default material.
        Shader shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Standard");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Unlit/Color");
        Material mat = new Material(shader);
        mat.color = color;
        mat.hideFlags = HideFlags.DontSave;
        return mat;
    }

    private void AddBox(LootBoxSaveData data)
    {
        int index = boxes.Count;
        boxes.Add(data);
        var root = new GameObject("Supply crate " + (index + 1));
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.yaw, 0f));
        if (data.scrapPile || data.item == 4)
        {
            root.name = "Salvage scrap " + (index + 1);
            var scrapCollider = root.AddComponent<BoxCollider>();
            scrapCollider.center = new Vector3(0f, 0.16f, 0f);
            scrapCollider.size = new Vector3(0.85f, 0.32f, 0.72f);
            Part(root.transform, new Vector3(-0.18f, 0.10f, 0f), new Vector3(0.54f, 0.15f, 0.53f), band);
            Part(root.transform, new Vector3(0.16f, 0.20f, 0.04f), new Vector3(0.42f, 0.17f, 0.43f), lidMaterial);
            Part(root.transform, new Vector3(-0.04f, 0.29f, -0.12f), new Vector3(0.57f, 0.08f, 0.18f), band);
            lids.Add(null);
            scrapObjects.Add(root);
            if (data.opened) root.SetActive(false);
            return;
        }
        scrapObjects.Add(null);
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.32f, 0f);
        collider.size = new Vector3(0.9f, 0.64f, 0.75f);
        Part(root.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.88f, 0.54f, 0.72f), wood);
        Transform lid = new GameObject("Lid").transform;
        lid.SetParent(root.transform, false);
        Part(lid, new Vector3(0f, 0.59f, 0f), new Vector3(0.93f, 0.12f, 0.77f), lidMaterial);
        foreach (float x in new[] { -0.28f, 0.28f })
        {
            Part(root.transform, new Vector3(x, 0.28f, 0f), new Vector3(0.085f, 0.54f, 0.735f), band);
            Part(lid, new Vector3(x, 0.66f, 0f), new Vector3(0.09f, 0.035f, 0.78f), band);
        }
        lids.Add(lid.gameObject);
        if (data.opened) ShowOpen(index);
    }

    private static void Part(Transform parent, Vector3 position, Vector3 size, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        Collider c = part.GetComponent<Collider>();
        c.enabled = false;
        Destroy(c);
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    private void ShowOpen(int index)
    {
        if (index < 0 || index >= lids.Count) return;
        if (lids[index] == null)
        {
            if (scrapObjects[index] != null) scrapObjects[index].SetActive(false);
            return;
        }
        lids[index].transform.localPosition = new Vector3(0f, 0.24f, -0.20f);
        lids[index].transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
    }

    public LootBoxSaveData[] Capture() => boxes.ToArray();

    public static bool HasNearbyPickup(SurvivalPlayerController actor)
    {
        var system = FindFirstObjectByType<LootBoxPopulation>();
        if (system == null || actor == null) return false;
        foreach (var box in system.boxes)
            if (!box.opened && (box.position + Vector3.up * 0.3f - actor.transform.position - Vector3.up * 0.8f).sqrMagnitude <= 2.6f * 2.6f)
                return true;
        return false;
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<SurvivalPlayerController>();
            if (player == null) return;
        }
        if (inventory == null) inventory = player.GetComponent<ZombieInventory>();
        if (money == null) money = player.GetComponent<PlayerMoney>();
        nearby = -1;
        if (inventory == null || money == null || inventory.IsOpen || player.IsDead ||
            player.IsDrivingVehicle || player.IsRidingBicycle || player.IsRidingMotorcycle) return;

        float closest = 2.6f * 2.6f;
        for (int i = 0; i < boxes.Count; i++)
        {
            if (boxes[i].opened) continue;
            float distance = (boxes[i].position + Vector3.up * 0.3f - player.transform.position - Vector3.up * 0.8f).sqrMagnitude;
            if (distance <= closest) { closest = distance; nearby = i; }
        }
        if (nearby < 0 || !Input.GetKeyDown(KeyCode.F) || BuildingExploration.HasSearchFocus(player) ||
            !PickupInput.TryConsume()) return;
        var box = boxes[nearby];
        bool success = box.item == 4 ? inventory.TryAddScrap(box.amount) :
            box.item == 3 ? money.TryAddMoney(box.amount) : inventory.TryAddMedical(box.item, box.amount);
        if (!success) { Notify("Inventory full"); return; }
        box.opened = true;
        ShowOpen(nearby);
        Notify(box.item == 4 ? "+" + box.amount + " scrap" :
            box.item == 3 ? "+" + box.amount + " coins" : "+" + box.amount + " " + MedicalItems.Names[box.item]);
        nearby = -1;
    }

    private void Notify(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    private void OnGUI()
    {
        if (player == null || player.IsDead) return;
        string text = Time.unscaledTime < messageUntil ? message : nearby >= 0 ?
            (boxes[nearby].scrapPile || boxes[nearby].item == 4 ? "F  |  Collect scrap" : "F  |  Open supply crate") : null;
        if (text == null) return;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        GUI.Box(new Rect(Screen.width * 0.5f - 120f, Screen.height - 190f, 240f, 30f), text, promptStyle);
    }

    private void OnDestroy()
    {
        if (wood != null) Destroy(wood);
        if (band != null) Destroy(band);
        if (lidMaterial != null) Destroy(lidMaterial);
    }
}
