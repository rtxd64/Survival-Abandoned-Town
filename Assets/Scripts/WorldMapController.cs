using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>World map with terrain, landmarks, zoom and drag navigation.</summary>
public sealed class WorldMapController : MonoBehaviour
{
    private struct MapArea
    {
        public Bounds bounds;
        public Color color;
        public MapArea(Bounds bounds, Color color) { this.bounds = bounds; this.color = color; }
    }
    private sealed class Marker
    {
        public string name;
        public Transform target;
        public Color color;
    }

    private static readonly string[] WildGrounds =
    {
        "West Meadow", "East Meadow", "North Meadow", "South Meadow",
        "Northern Wilderness Ground", "Far Northern Wilderness Ground", "Southern Wilderness Ground",
        "Far Southern Wilderness Ground", "Eastern Wilderness Ground", "Western Wilderness Ground"
    };
    private static readonly string[] TownGrounds =
        { "Town Ground", "Outer District Ground", "East Square Ground", "West Square Ground", "Rear Square Ground" };
    private readonly List<MapArea> terrain = new List<MapArea>();
    private readonly List<MapArea> roads = new List<MapArea>();
    private readonly List<MapArea> buildings = new List<MapArea>();
    private readonly List<Marker> markers = new List<Marker>();
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private Bounds world;
    private bool hasWorld, open, dragging;
    private Vector2 center;
    private float zoom = 1f;
    private Texture2D arrow;
    private GUIStyle title, label, small;
    private string hovered;
    private float mapScale;

    private void Start()
    {
        player = GetComponent<SurvivalPlayerController>();
        BuildMap();
    }

    private void BuildMap()
    {
        Color wild = new Color(0.17f, 0.29f, 0.21f);
        Color town = new Color(0.29f, 0.31f, 0.29f);
        foreach (string n in WildGrounds) AddGround(n, wild);
        foreach (string n in TownGrounds) AddGround(n, town);

        foreach (string group in new[] { "Zombie Outbreak District", "Outer Forest and Clearings",
                     "Natural Wilderness Expansion", "Sides and Rear - Square Town" })
        {
            var obj = GameObject.Find(group);
            if (obj == null) continue;
            foreach (var renderer in obj.GetComponentsInChildren<Renderer>())
            {
                Bounds b = renderer.bounds;
                string n = renderer.name;
                if (b.size.x < 2f || b.size.z < 2f) continue;
                if (b.max.y < 2.2f && (n.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n == "Main Avenue" || n.IndexOf("Avenue", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Street", StringComparison.OrdinalIgnoreCase) >= 0))
                    roads.Add(new MapArea(b, new Color(0.15f, 0.18f, 0.19f)));
                else if (b.size.y > 2.5f && (n == "Weathered Facade" ||
                    n.IndexOf("Building Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Warehouse", StringComparison.OrdinalIgnoreCase) >= 0))
                    buildings.Add(new MapArea(b, new Color(0.47f, 0.45f, 0.39f)));
            }
        }
        RefreshMarkers();
        center = hasWorld ? new Vector2(world.center.x, world.center.z) : Vector2.zero;
        arrow = MakeArrow();
    }

    private void RefreshMarkers()
    {
        markers.Clear();
        AddMarker("Shop", "Buygun", new Color(0.97f, 0.73f, 0.27f));
        AddMarker("Mission NPC", "Shop Robot Indoor Attendant", new Color(0.42f, 0.84f, 0.90f));
        AddMarker("Bicycle", "Abandoned Bicycle", new Color(0.78f, 0.77f, 0.94f));
        AddMarker("Car", "car1", new Color(0.78f, 0.77f, 0.94f));
    }

    private void AddGround(string name, Color color)
    {
        var obj = GameObject.Find(name);
        if (obj == null || !obj.TryGetComponent<Collider>(out var c)) return;
        Bounds b = c.bounds;
        terrain.Add(new MapArea(b, color));
        if (!hasWorld) { world = b; hasWorld = true; }
        else world.Encapsulate(b);
    }

    private void AddMarker(string labelName, string objectName, Color color)
    {
        var obj = GameObject.Find(objectName);
        if (obj != null) markers.Add(new Marker { name = labelName, target = obj.transform, color = color });
    }

    private void Update()
    {
        if (player == null) return;
        if (inventory == null) inventory = GetComponent<ZombieInventory>();
        if (open)
        {
            if (player.IsDead || Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Escape)) Close();
            return;
        }
        if (inventory == null || inventory.IsOpen || player.IsDead || player.IsDrivingVehicle ||
            player.IsRidingBicycle || player.IsRidingMotorcycle) return;
        if (Input.GetKeyDown(KeyCode.M))
        {
            RefreshMarkers();
            open = true;
            inventory.SetShopOpen(true);
        }
    }

    private void Close()
    {
        open = false;
        dragging = false;
        if (inventory != null) inventory.SetShopOpen(false);
    }

    private void OnDisable() { if (open) Close(); }
    private void OnDestroy() { if (arrow != null) Destroy(arrow); }

    private void OnGUI()
    {
        if (!open || !hasWorld || player == null) return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            label = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = 11 };
        }
        int depth = GUI.depth;
        GUI.depth = -150;
        float w = Mathf.Min(1100f, Screen.width - 36f);
        float h = Mathf.Min(760f, Screen.height - 36f);
        Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        Fill(panel, new Color(0.035f, 0.05f, 0.055f, 0.98f));
        GUI.Label(new Rect(panel.x + 16f, panel.y + 8f, 190f, 32f), "WORLD MAP", title);
        if (GUI.Button(new Rect(panel.xMax - 230f, panel.y + 10f, 125f, 27f), "Center player"))
        {
            center = new Vector2(transform.position.x, transform.position.z);
            zoom = Mathf.Max(zoom, 2f);
        }
        if (GUI.Button(new Rect(panel.xMax - 95f, panel.y + 10f, 80f, 27f), "Close")) Close();
        Rect viewport = new Rect(panel.x + 12f, panel.y + 46f, w - 24f, h - 88f);
        mapScale = Mathf.Min(viewport.width / Mathf.Max(1f, world.size.x),
            viewport.height / Mathf.Max(1f, world.size.z)) * zoom;
        GUI.BeginGroup(viewport);
        Rect local = new Rect(0f, 0f, viewport.width, viewport.height);
        Fill(local, new Color(0.095f, 0.15f, 0.12f));
        HandleMapInput(local);
        foreach (var area in terrain) DrawArea(area, local);
        foreach (var area in roads) DrawArea(area, local);
        foreach (var area in buildings) DrawArea(area, local);
        DrawGrid(local);
        hovered = null;
        Vector2 mouse = Event.current.mousePosition;
        float nearest = 15f * 15f;
        foreach (var marker in markers)
        {
            if (marker.target == null) continue;
            Vector2 pt = Project(marker.target.position, local);
            if (!local.Contains(pt)) continue;
            Fill(new Rect(pt.x - 6f, pt.y - 6f, 12f, 12f), Color.black);
            Fill(new Rect(pt.x - 4f, pt.y - 4f, 8f, 8f), marker.color);
            float d = (pt - mouse).sqrMagnitude;
            if (d < nearest) { nearest = d; hovered = marker.name; }
        }
        Vector2 pos = Project(transform.position, local);
        if (local.Contains(pos) && arrow != null)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(transform.eulerAngles.y, pos);
            GUI.DrawTexture(new Rect(pos.x - 9f, pos.y - 11f, 18f, 22f), arrow);
            GUI.matrix = matrix;
            if ((pos - mouse).sqrMagnitude < nearest) hovered = "You";
        }
        GUI.Label(new Rect(local.width - 30f, 5f, 25f, 24f), "N", title);
        if (hovered != null)
        {
            float x = Mathf.Clamp(mouse.x + 12f, 0f, Mathf.Max(0f, local.width - 130f));
            float y = Mathf.Clamp(mouse.y + 12f, 0f, Mathf.Max(0f, local.height - 24f));
            GUI.Box(new Rect(x, y, 125f, 23f), hovered);
        }
        GUI.EndGroup();
        GUI.Label(new Rect(panel.x + 15f, panel.yMax - 35f, w - 30f, 28f),
            "You: arrow  |  Shop: gold  |  NPC: cyan  |  Vehicles: purple     Scroll: zoom  |  Drag: pan  |  M: close", small);
        GUI.depth = depth;
    }

    private Vector2 Project(Vector3 p, Rect r) => new Vector2(
        r.width * 0.5f + (p.x - center.x) * mapScale,
        r.height * 0.5f - (p.z - center.y) * mapScale);

    private void DrawArea(MapArea area, Rect r)
    {
        Bounds b = area.bounds;
        Vector2 top = Project(new Vector3(b.min.x, 0f, b.max.z), r);
        Vector2 bottom = Project(new Vector3(b.max.x, 0f, b.min.z), r);
        Rect clipped = Rect.MinMaxRect(Mathf.Max(0f, top.x), Mathf.Max(0f, top.y),
            Mathf.Min(r.width, bottom.x), Mathf.Min(r.height, bottom.y));
        if (clipped.width > 0f && clipped.height > 0f) Fill(clipped, area.color);
    }

    private void DrawGrid(Rect r)
    {
        float spacing = 100f * mapScale;
        if (spacing < 8f) return;
        Vector2 origin = Project(Vector3.zero, r);
        Color grid = new Color(1f, 1f, 1f, 0.065f);
        for (float x = Mathf.Repeat(origin.x, spacing); x < r.width; x += spacing)
            Fill(new Rect(x, 0f, 1f, r.height), grid);
        for (float y = Mathf.Repeat(origin.y, spacing); y < r.height; y += spacing)
            Fill(new Rect(0f, y, r.width, 1f), grid);
    }

    private void HandleMapInput(Rect r)
    {
        Event e = Event.current;
        if (e.type == EventType.ScrollWheel && r.Contains(e.mousePosition))
        {
            float next = Mathf.Clamp(zoom * Mathf.Pow(1.15f, -e.delta.y), 1f, 8f);
            Vector2 offset = e.mousePosition - r.center;
            float nextScale = mapScale * next / zoom;
            center.x += offset.x / mapScale - offset.x / nextScale;
            center.y -= offset.y / mapScale - offset.y / nextScale;
            zoom = next;
            e.Use();
        }
        if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
        { dragging = true; e.Use(); }
        else if (e.type == EventType.MouseDrag && dragging)
        {
            center.x -= e.delta.x / mapScale;
            center.y += e.delta.y / mapScale;
            e.Use();
        }
        else if (e.type == EventType.MouseUp && e.button == 0) dragging = false;
        center.x = Mathf.Clamp(center.x, world.min.x, world.max.x);
        center.y = Mathf.Clamp(center.y, world.min.z, world.max.z);
    }

    private static void Fill(Rect r, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static Texture2D MakeArrow()
    {
        var t = new Texture2D(20, 24, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color[20 * 24];
        for (int y = 0; y < 24; y++)
        for (int x = 0; x < 20; x++)
        {
            float half = (23 - y) * 0.43f;
            if (y >= 2 && Mathf.Abs(x - 9.5f) <= half)
                pixels[y * 20 + x] = new Color(0.35f, 1f, 0.48f);
        }
        t.SetPixels(pixels);
        t.Apply();
        return t;
    }
}
