using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class ExplorationSaveData
{
    public int[] openDoors;
    public int[] searched;
}

/// <summary>Turns the town's facade doors into usable entrances and furnishes the rooms.</summary>
public sealed class BuildingExploration : MonoBehaviour
{
    private sealed class Target
    {
        public int id;
        public Transform hinge;
        public Quaternion closedRotation;
        public float swing;
        public bool changed;
        public Collider collider;
        public int reward, amount;
    }

    public static BuildingExploration Instance { get; private set; }
    private static ExplorationSaveData restartData;
    private static string restartScene;
    private readonly Dictionary<Collider, Target> targets = new Dictionary<Collider, Target>();
    private readonly List<Target> doors = new List<Target>();
    private readonly List<Target> containers = new List<Target>();
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private PlayerMoney money;
    private Material furniture, trim;
    private string message;
    private float messageUntil;
    private GUIStyle prompt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "3D screen") return;
        var root = new GameObject("Accessible buildings");
        SceneManager.MoveGameObjectToScene(root, scene);
        var system = root.AddComponent<BuildingExploration>();
        system.Initialize();
        if (restartData != null && restartScene == scene.path)
        {
            system.Restore(restartData);
            restartData = null; restartScene = null;
        }
        else if (GameSaveController.PendingExploration != null)
            system.Restore(GameSaveController.PendingExploration);
    }

    private void Initialize()
    {
        Instance = this;
        furniture = MakeMaterial(new Color(0.26f, 0.19f, 0.12f));
        trim = MakeMaterial(new Color(0.38f, 0.42f, 0.39f));
        var entrances = new List<Transform>();
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.gameObject.scene == gameObject.scene && t.name == "Entry Door" && t.parent != null)
                entrances.Add(t);
        entrances.Sort((a, b) =>
        {
            int x = a.position.x.CompareTo(b.position.x);
            if (x != 0) return x;
            int z = a.position.z.CompareTo(b.position.z);
            return z != 0 ? z : a.position.y.CompareTo(b.position.y);
        });
        foreach (var door in entrances)
        {
            Transform facade = door.parent.Find("Weathered Facade");
            if (facade == null || !facade.TryGetComponent<BoxCollider>(out var wallCollider) ||
                !facade.TryGetComponent<MeshRenderer>(out var wallRenderer) ||
                !door.TryGetComponent<BoxCollider>(out var doorCollider) ||
                !door.TryGetComponent<MeshRenderer>(out var doorRenderer)) continue;
            Vector3 scale = facade.lossyScale;
            if (Mathf.Abs(scale.x) < 4f || Mathf.Abs(scale.z) < 4f || Mathf.Abs(scale.y) < 3f) continue;
            if (!MakeRoom(facade, door, wallRenderer.sharedMaterial)) continue;
            wallCollider.enabled = false;
            wallRenderer.enabled = false;
            MakeDoor(door, facade, doorRenderer.sharedMaterial);
            // Decorative plinths sometimes cross the entrance at ankle height.
            foreach (var sibling in door.parent.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!sibling.name.Contains("Foundation Trim")) continue;
                var entrance = doorCollider.bounds;
                entrance.Expand(0.20f);
                if (sibling.bounds.Intersects(entrance)) sibling.enabled = false;
            }
            doorCollider.enabled = false;
            doorRenderer.enabled = false;
            MakeFurniture(facade, -0.24f, 0.22f);
            MakeFurniture(facade, 0.24f, 0.22f);
        }
        Physics.SyncTransforms();
    }

    private bool MakeRoom(Transform facade, Transform door, Material material)
    {
        Vector3 center = facade.InverseTransformPoint(door.position);
        bool frontZ = Mathf.Abs(center.z) >= Mathf.Abs(center.x);
        float side = (frontZ ? center.z : center.x) >= 0f ? 1f : -1f;
        Vector3 scale = facade.lossyScale;
        float tx = Mathf.Min(0.08f, 0.22f / Mathf.Abs(scale.x));
        float tz = Mathf.Min(0.08f, 0.22f / Mathf.Abs(scale.z));
        float ty = Mathf.Min(0.08f, 0.10f / Mathf.Abs(scale.y));
        float low = float.PositiveInfinity, high = float.NegativeInfinity, top = float.NegativeInfinity;
        foreach (float x in new[] { -0.5f, 0.5f })
        foreach (float y in new[] { -0.5f, 0.5f })
        foreach (float z in new[] { -0.5f, 0.5f })
        {
            Vector3 p = facade.InverseTransformPoint(door.TransformPoint(new Vector3(x, y, z)));
            float u = frontZ ? p.x : p.z;
            low = Mathf.Min(low, u); high = Mathf.Max(high, u); top = Mathf.Max(top, p.y);
        }
        float margin = 0.025f / Mathf.Abs(frontZ ? scale.x : scale.z);
        low = Mathf.Clamp(low - margin, -0.5f, 0.5f);
        high = Mathf.Clamp(high + margin, -0.5f, 0.5f);
        top = Mathf.Clamp(top + 0.04f / Mathf.Abs(scale.y), -0.4f, 0.5f);
        if (high - low < 0.01f || top >= 0.5f) return false;
        // All pieces use the facade's normalized cube coordinates.
        Piece(facade, new Vector3(0f, -0.5f + ty * 0.5f, 0f), new Vector3(1f, ty, 1f), material, true);
        float ceiling = Mathf.Min(0.5f - ty, -0.5f + 2.9f / Mathf.Abs(scale.y));
        Piece(facade, new Vector3(0f, ceiling, 0f), new Vector3(1f, ty, 1f), material, true);
        if (frontZ)
        {
            Piece(facade, new Vector3(0f, 0f, -side * (0.5f - tz * 0.5f)), new Vector3(1f, 1f, tz), material, true);
            foreach (float x in new[] { -1f, 1f })
                Piece(facade, new Vector3(x * (0.5f - tx * 0.5f), 0f, 0f), new Vector3(tx, 1f, 1f), material, true);
        }
        else
        {
            Piece(facade, new Vector3(-side * (0.5f - tx * 0.5f), 0f, 0f), new Vector3(tx, 1f, 1f), material, true);
            foreach (float z in new[] { -1f, 1f })
                Piece(facade, new Vector3(0f, 0f, z * (0.5f - tz * 0.5f)), new Vector3(1f, 1f, tz), material, true);
        }
        float thickness = frontZ ? tz : tx;
        void Front(float a, float b, float bottom, float upper)
        {
            if (b <= a || upper <= bottom) return;
            float u = (a + b) * 0.5f, y = (bottom + upper) * 0.5f;
            float v = side * (0.5f - thickness * 0.5f);
            Piece(facade, frontZ ? new Vector3(u, y, v) : new Vector3(v, y, u),
                frontZ ? new Vector3(b - a, upper - bottom, thickness) :
                new Vector3(thickness, upper - bottom, b - a), material, true);
        }
        Front(-0.5f, low, -0.5f, 0.5f);
        Front(high, 0.5f, -0.5f, 0.5f);
        Front(low, high, top, 0.5f);
        return true;
    }

    private void MakeDoor(Transform door, Transform facade, Material material)
    {
        var pivot = new GameObject("Entrance hinge").transform;
        pivot.SetParent(transform, false);
        pivot.SetPositionAndRotation(door.TransformPoint(new Vector3(-0.5f, 0f, 0f)), door.rotation);
        Vector3 size = door.lossyScale;
        var panel = Piece(pivot, new Vector3(Mathf.Abs(size.x) * 0.5f, 0f, 0f),
            new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), material, true);
        float direction = Vector3.Dot(facade.position - door.position, door.forward);
        var target = new Target { id = doors.Count, hinge = pivot, closedRotation = pivot.localRotation, swing = direction >= 0f ? -95f : 95f, collider = panel };
        doors.Add(target); targets.Add(panel, target);
    }

    private void MakeFurniture(Transform facade, float x, float z)
    {
        // Place storage near the back half of the room, on the floor.
        Vector3 door = facade.InverseTransformPoint(facade.parent.Find("Entry Door").position);
        float px = Mathf.Abs(door.x) > Mathf.Abs(door.z) ? -Mathf.Sign(door.x) * 0.25f : x;
        float pz = Mathf.Abs(door.z) >= Mathf.Abs(door.x) ? -Mathf.Sign(door.z) * 0.25f : x;
        Vector3 pos = facade.TransformPoint(new Vector3(px, -0.5f, pz)) + facade.up * 0.12f;
        var cabinet = new GameObject("Searchable cabinet").transform;
        cabinet.SetParent(transform, false);
        cabinet.SetPositionAndRotation(pos, facade.rotation);
        var col = Piece(cabinet, new Vector3(0f, 0.48f, 0f), new Vector3(0.85f, 0.96f, 0.48f), furniture, true);
        for (int i = 0; i < 3; i++)
        {
            Piece(cabinet, new Vector3(0f, 0.18f + i * 0.31f, -0.25f), new Vector3(0.76f, 0.25f, 0.035f), trim, false);
            Piece(cabinet, new Vector3(0f, 0.18f + i * 0.31f, -0.29f), new Vector3(0.22f, 0.045f, 0.06f), furniture, false);
        }
        int id = containers.Count;
        var rng = new System.Random(unchecked(3419 + id * 7919));
        int reward = rng.Next(5);
        var target = new Target { id = id, collider = col, reward = reward,
            amount = reward == 3 ? rng.Next(40, 121) : reward == 4 ? rng.Next(1, 4) : 1 };
        containers.Add(target); targets.Add(col, target);
    }

    private static Collider Piece(Transform parent, Vector3 position, Vector3 size, Material material, bool solid)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        var c = obj.GetComponent<Collider>();
        if (!solid) { c.enabled = false; Destroy(c); return null; }
        return c;
    }

    private static Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Standard");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Unlit/Color");
        return new Material(shader) { color = color, hideFlags = HideFlags.DontSave };
    }

    private Target Focus(SurvivalPlayerController actor)
    {
        if (actor == null || actor.PlayerCamera == null) return null;
        var ray = actor.PlayerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var hits = Physics.RaycastAll(ray, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(actor.transform)) continue;
            if ((hit.point - actor.transform.position).sqrMagnitude > 4f * 4f) return null;
            return targets.TryGetValue(hit.collider, out var t) ? t : null;
        }
        return null;
    }

    public static bool HasFocus(SurvivalPlayerController actor) =>
        Instance != null && Instance.Focus(actor) != null;

    public static bool HasSearchFocus(SurvivalPlayerController actor)
    {
        Target t = Instance != null ? Instance.Focus(actor) : null;
        return t != null && t.hinge == null && !t.changed;
    }

    private void Update()
    {
        if (player == null) player = FindFirstObjectByType<SurvivalPlayerController>();
        if (player == null) return;
        if (inventory == null) inventory = player.GetComponent<ZombieInventory>();
        if (money == null) money = player.GetComponent<PlayerMoney>();
        foreach (var door in doors)
        {
            Quaternion goal = door.closedRotation * Quaternion.Euler(0f, door.changed ? door.swing : 0f, 0f);
            door.hinge.localRotation = Quaternion.RotateTowards(door.hinge.localRotation, goal, 240f * Time.deltaTime);
        }
        if (!CanInteract()) return;
        Target t = Focus(player);
        if (t == null) return;
        if (t.hinge != null)
        {
            if (Input.GetKeyDown(KeyCode.E)) t.changed = !t.changed;
            return;
        }
        if (t.changed || !Input.GetKeyDown(KeyCode.F) || !PickupInput.TryConsume()) return;
        bool success = t.reward == 3 ? money != null && money.TryAddMoney(t.amount) :
            t.reward == 4 ? inventory.TryAddBaseItem(1, t.amount) : inventory.TryAddMedical(t.reward, t.amount);
        if (!success) { Notify("Inventory full"); return; }
        t.changed = true;
        string label = t.reward == 3 ? "coins" : t.reward == 4 ? "scrap" : MedicalItems.Names[t.reward];
        Notify("+" + t.amount + " " + label);
    }

    private bool CanInteract() => inventory != null && !inventory.IsOpen && !player.IsDead &&
        !player.IsDrivingVehicle && !player.IsRidingBicycle && !player.IsRidingMotorcycle;

    private void Notify(string value) { message = value; messageUntil = Time.unscaledTime + 2.5f; }

    private void OnGUI()
    {
        if (player == null || !CanInteract()) return;
        string label = null;
        if (Time.unscaledTime < messageUntil) label = message;
        else
        {
            Target t = Focus(player);
            if (t != null) label = t.hinge != null ? (t.changed ? "E  |  Close door" : "E  |  Open door") :
                t.changed ? "Searched" : "F  |  Search cabinet";
        }
        if (label == null) return;
        if (prompt == null)
        {
            prompt = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            prompt.normal.textColor = Color.white;
        }
        GUI.Box(new Rect(Screen.width * 0.5f - 120f, Screen.height - 220f, 240f, 30f), label, prompt);
    }

    public ExplorationSaveData Capture()
    {
        var open = new List<int>(); var searched = new List<int>();
        foreach (var t in doors) if (t.changed) open.Add(t.id);
        foreach (var t in containers) if (t.changed) searched.Add(t.id);
        return new ExplorationSaveData { openDoors = open.ToArray(), searched = searched.ToArray() };
    }

    private void Restore(ExplorationSaveData data)
    {
        if (data == null) return;
        if (data.openDoors != null)
            foreach (int id in data.openDoors) if (id >= 0 && id < doors.Count) doors[id].changed = true;
        if (data.searched != null)
            foreach (int id in data.searched) if (id >= 0 && id < containers.Count) containers[id].changed = true;
    }

    public void PreserveForRestart() { restartData = Capture(); restartScene = gameObject.scene.path; }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (furniture != null) Destroy(furniture);
        if (trim != null) Destroy(trim);
    }
}
