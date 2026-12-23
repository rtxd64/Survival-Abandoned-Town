using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Harvest trees, place wooden structures and manage base storage.</summary>
public sealed class BaseBuildingController : MonoBehaviour
{
    private static readonly string[] Names = { "Wall", "Door", "Tent", "Storage chest", "Foundation", "Stairs", "Roof", "Window wall", "Fence", "Bed" };
    private static readonly int[] Costs = { 6, 8, 10, 12, 8, 10, 8, 7, 5, 10 };
    private static readonly Vector3[] Sizes =
    {
        new Vector3(3f, 2.3f, 0.22f), new Vector3(3f, 2.3f, 0.25f),
        new Vector3(3.1f, 2.1f, 3.1f), new Vector3(1.15f, 0.75f, 0.8f),
        new Vector3(3f, 0.25f, 3f), new Vector3(1.3f, 2.2f, 3f),
        new Vector3(3f, 0.18f, 3f), new Vector3(3f, 2.3f, 0.22f),
        new Vector3(3f, 1.15f, 0.22f), new Vector3(2.1f, 0.65f, 1.1f)
    };
    private sealed class Structure
    {
        public BaseStructureData data;
        public GameObject root;
        public Transform hinge;
    }
    private sealed class Tree
    {
        public Transform trunk;
        public Vector3 id, basePoint;
        public bool cut;
    }

    private readonly List<Structure> structures = new List<Structure>();
    private readonly List<Tree> trees = new List<Tree>();
    private readonly List<Vector3> cutTrees = new List<Vector3>();
    private static string restartScene;
    private static BaseBuildingSaveData restartData;
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private GameObject root, preview;
    private Material wood, lightWood, darkWood, cloth, ghost;
    private bool initialized, menu, placing;
    private int kind;
    private float yaw, chopTime;
    private Tree chopping, nearbyTree;
    private Structure storage, bed, aimed;
    private bool hasSpawn;
    private Vector3 spawnPosition;
    private float spawnYaw;
    private bool hasSpawnBedPosition;
    private Vector3 spawnBedPosition;
    private Structure dismantling;
    private float dismantleTime;
    private bool dismantleLocked;
    private const float DismantleDuration = 1.5f;
    private float aimRefresh;
    private bool valid;
    private Vector3 placement;
    private float placementYaw;
    private string message;
    private float messageUntil;
    private GUIStyle text, heading;

    private void Start() => EnsureInitialized();

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        player = GetComponent<SurvivalPlayerController>();
        inventory = GetComponent<ZombieInventory>();
        root = new GameObject("Player Base");
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        wood = MaterialFor(new Color(0.39f, 0.24f, 0.12f));
        lightWood = MaterialFor(new Color(0.57f, 0.37f, 0.19f));
        darkWood = MaterialFor(new Color(0.22f, 0.14f, 0.08f));
        cloth = MaterialFor(new Color(0.33f, 0.39f, 0.24f));
        ghost = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.gameObject.scene != gameObject.scene || !c.enabled ||
                c.name.IndexOf("trunk", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Bounds b = c.bounds;
            trees.Add(new Tree { trunk = c.transform, id = c.transform.position,
                basePoint = new Vector3(b.center.x, b.min.y, b.center.z) });
        }
        if (restartData != null && restartScene == gameObject.scene.path)
        {
            var saved = restartData;
            restartData = null; restartScene = null;
            Restore(saved);
            if (hasSpawn && SpawnClear(spawnPosition))
                player.RestoreSavedPlayer(spawnPosition, Quaternion.Euler(0f, spawnYaw, 0f), player.MaxHealth, player.MaxStamina);
        }
    }

    private static Material MaterialFor(Color color)
    {
        Shader shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Standard");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Unlit/Color");
        var mat = new Material(shader) { hideFlags = HideFlags.DontSave };
        mat.color = color;
        return mat;
    }

    private void Update()
    {
        EnsureInitialized();
        if (!Input.GetKey(KeyCode.X)) { dismantleLocked = false; ResetDismantle(); }
        if (inventory == null) inventory = GetComponent<ZombieInventory>();
        if (inventory == null || player == null) return;
        if (player.IsDead)
        {
            ResetDismantle(); CloseMenus(); StopChop(); return;
        }
        if (menu || storage != null || bed != null)
        {
            ResetDismantle();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.G) && menu) CloseMenus();
            return;
        }
        if (inventory.IsOpen || player.IsDrivingVehicle || player.IsRidingBicycle || player.IsRidingMotorcycle)
        { ResetDismantle(); if (placing) EndPlacement(); StopChop(); return; }
        if (placing)
        {
            ResetDismantle();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) { EndPlacement(); return; }
            if (Input.GetKeyDown(KeyCode.R)) yaw = Mathf.Repeat(yaw + 90f, 360f);
            UpdatePreview();
            if (valid && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                if (CanAfford(kind) && inventory.TryRemoveBaseItem(0, Costs[kind]))
                {
                    if (kind == 9) inventory.TryRemoveBaseItem(2, 2);
                    CreateStructure(new BaseStructureData { kind = kind, position = placement, yaw = placementYaw });
                    Notify("Built " + Names[kind]);
                    EndPlacement();
                }
                else { Notify("Not enough materials"); EndPlacement(); }
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.G))
        {
            ResetDismantle(); menu = true;
            inventory.SetShopOpen(true);
            StopChop();
            return;
        }
        aimRefresh -= Time.deltaTime;
        if (aimRefresh <= 0f) { aimed = FindAimedStructure(); aimRefresh = 0.1f; }
        if (Input.GetKey(KeyCode.X))
        {
            UpdateDismantle();
            StopChop();
            return;
        }
        if (Input.GetKeyDown(KeyCode.E) && TryInteract()) { StopChop(); return; }
        UpdateChop();
    }

    private void UpdateChop()
    {
        nearbyTree = null;
        float best = 2.7f * 2.7f;
        Vector3 p = transform.position;
        foreach (Tree t in trees)
        {
            if (t.cut || t.trunk == null || Mathf.Abs(t.basePoint.y - p.y) > 2f) continue;
            float d = (new Vector2(t.basePoint.x - p.x, t.basePoint.z - p.z)).sqrMagnitude;
            if (d < best) { best = d; nearbyTree = t; }
        }
        if (nearbyTree == null || !Input.GetKey(KeyCode.F)) { chopping = null; chopTime = 0f; return; }
        if (Input.GetKeyDown(KeyCode.F) && !PickupInput.UsedThisFrame && !BuildingExploration.HasSearchFocus(player) &&
            !LootBoxPopulation.HasNearbyPickup(player) && !inventory.HasNearbyRemains())
        { chopping = nearbyTree; chopTime = 0f; }
        if (chopping != nearbyTree) { chopping = null; chopTime = 0f; return; }
        chopTime += Time.deltaTime;
        if (chopTime < 2f) return;
        if (inventory.TryAddBaseItem(0, 8))
        {
            CutTree(chopping);
            Notify("+8 wood");
        }
        else Notify("Inventory full");
        StopChop();
    }

    private void StopChop() { chopping = null; nearbyTree = null; chopTime = 0f; }

    private void CutTree(Tree tree)
    {
        if (tree == null || tree.cut || tree.trunk == null) return;
        tree.cut = true;
        cutTrees.Add(tree.id);
        Transform parent = tree.trunk.parent;
        if (parent != null)
        {
            foreach (Transform part in parent)
            {
                string n = part.name.ToLowerInvariant();
                if ((!n.Contains("tree") && !n.Contains("pine") && !n.Contains("canopy") && !n.Contains("crown")) ||
                    (n.Contains("trunk") && part != tree.trunk)) continue;
                Vector3 delta = part.position - tree.id;
                if (delta.x * delta.x + delta.z * delta.z < 1.2f) part.gameObject.SetActive(false);
            }
        }
        tree.trunk.gameObject.SetActive(false);
        var stump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stump.name = "Tree stump";
        stump.transform.SetParent(root.transform, false);
        stump.transform.position = tree.basePoint + Vector3.up * 0.20f;
        stump.transform.localScale = new Vector3(0.75f, 0.20f, 0.75f);
        stump.GetComponent<Renderer>().sharedMaterial = wood;
    }

    private void BeginPlacement(int selected)
    {
        CloseMenus();
        kind = selected;
        yaw = Mathf.Round(transform.eulerAngles.y / 90f) * 90f;
        placing = true;
        preview = GameObject.CreatePrimitive(PrimitiveType.Cube);
        preview.name = "Placement preview";
        Collider c = preview.GetComponent<Collider>();
        c.enabled = false; Destroy(c);
        preview.GetComponent<Renderer>().sharedMaterial = ghost;
        UpdatePreview();
    }

    private void EndPlacement()
    {
        placing = false; valid = false;
        if (preview != null) Destroy(preview);
        preview = null;
    }

    private void UpdatePreview()
    {
        valid = false;
        Camera cam = player.PlayerCamera;
        if (cam == null || preview == null) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        RaycastHit ground = default;
        bool found = false;
        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform) || hit.transform == preview.transform) continue;
            ground = hit; found = true; break;
        }
        if (!found) { preview.SetActive(false); return; }
        preview.SetActive(true);
        placement = ground.point;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        bool wallPiece = kind == 0 || kind == 1 || kind == 7 || kind == 8;
        bool snappedToPlatform = wallPiece && SnapWallToPlatform(ground, ref placement, ref rotation);
        if (wallPiece && !snappedToPlatform) SnapWall(ref placement, rotation);
        bool snappedRoof = kind == 6 && SnapRoof(ground, ref placement, ref rotation);
        if (kind == 4) SnapFloor(ref placement, rotation);
        placementYaw = rotation.eulerAngles.y;
        float maxHeight = ground.transform.IsChildOf(root.transform) ? 4.5f : 1.8f;
        valid = (snappedToPlatform || snappedRoof || ground.normal.y > 0.85f) &&
            Mathf.Abs(placement.y - transform.position.y) < maxHeight &&
            Vector3.Distance(placement, transform.position) < 8f;
        if (valid)
        {
            Vector3 size = Sizes[kind];
            Vector3 half = new Vector3(Mathf.Max(0.05f, size.x * 0.5f - 0.05f),
                size.y * 0.5f - 0.06f, Mathf.Max(0.04f, size.z * 0.5f - 0.04f));
            foreach (Collider c in Physics.OverlapBox(placement + Vector3.up * (size.y * 0.5f + 0.06f),
                half, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c == ground.collider || c.transform == preview.transform) continue;
                if (c.bounds.max.y <= placement.y + 0.08f) continue;
                if (wallPiece && IsWallJoint(c, rotation)) continue;
                valid = false; break;
            }
        }
        preview.transform.SetPositionAndRotation(placement + Vector3.up * (Sizes[kind].y * 0.5f), rotation);
        preview.transform.localScale = Sizes[kind];
        ghost.color = valid ? new Color(0.25f, 1f, 0.40f, 0.35f) : new Color(1f, 0.22f, 0.15f, 0.35f);
    }

    private bool IsWallJoint(Collider collider, Quaternion rotation)
    {
        Vector3 axis = rotation * Vector3.right;
        foreach (var s in structures)
        {
            if ((s.data.kind != 0 && s.data.kind != 1 && s.data.kind != 7 && s.data.kind != 8) ||
                !collider.transform.IsChildOf(s.root.transform) ||
                Mathf.Abs(s.data.position.y - placement.y) > 0.16f) continue;
            Vector3 otherAxis = Quaternion.Euler(0f, s.data.yaw, 0f) * Vector3.right;
            float half = Sizes[kind].x * 0.5f, otherHalf = Sizes[s.data.kind].x * 0.5f;
            float alignment = Mathf.Abs(Vector3.Dot(axis, otherAxis));
            Vector3 separation = Vector3.ProjectOnPlane(placement - s.data.position, Vector3.up);
            if (alignment > 0.99f && separation.magnitude < half + otherHalf - 0.4f) return false;
            for (int a = -1; a <= 1; a += 2)
            for (int b = -1; b <= 1; b += 2)
            {
                Vector3 delta = separation + axis * (a * half) - otherAxis * (b * otherHalf);
                if (delta.sqrMagnitude < 0.4f * 0.4f) return true;
            }
        }
        return false;
    }

    // Accept either the top or a side of a platform and align the wall to its nearest edge.
    private bool SnapWallToPlatform(RaycastHit hit, ref Vector3 point, ref Quaternion rotation)
    {
        Structure platform = null;
        foreach (var s in structures)
        {
            if ((s.data.kind == 4 || s.data.kind == 6) && hit.transform.IsChildOf(s.root.transform))
            { platform = s; break; }
        }
        if (platform == null) return false;
        Quaternion q = Quaternion.Euler(0f, platform.data.yaw, 0f);
        Vector3 local = Quaternion.Inverse(q) * (hit.point - platform.data.position);
        bool edgeZ = Mathf.Abs(local.z) >= Mathf.Abs(local.x);
        float sign = Mathf.Sign(edgeZ ? local.z : local.x);
        float inset = Sizes[kind].z * 0.5f + 0.015f;
        float edge = 1.5f - inset;
        Vector3 edgePoint = edgeZ ? new Vector3(0f, 0f, sign * edge) : new Vector3(sign * edge, 0f, 0f);
        float height = platform.data.kind == 4 ? 0.25f : 0.18f;
        point = platform.data.position + q * edgePoint + Vector3.up * height;
        rotation = q * Quaternion.Euler(0f, edgeZ ? 0f : 90f, 0f);
        return true;
    }

    private void SnapWall(ref Vector3 point, Quaternion rotation)
    {
        float best = 0.85f;
        Vector3 offset = Vector3.zero;
        foreach (var s in structures)
        {
            if (s.data.kind != 0 && s.data.kind != 1 && s.data.kind != 7 && s.data.kind != 8) continue;
            Vector3 axis = Quaternion.Euler(0f, s.data.yaw, 0f) * Vector3.right;
            foreach (float sign in new[] { -1f, 1f })
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 a = s.data.position + axis * (Sizes[s.data.kind].x * 0.5f * sign);
                Vector3 b = point + rotation * Vector3.right * (Sizes[kind].x * 0.5f * end);
                float d = Vector3.Distance(a, b);
                if (d < best) { best = d; offset = a - b; }
            }
        }
        point += offset;
    }

    private bool CanAfford(int index) =>
        inventory.WoodCount >= Costs[index] && (index != 9 || inventory.BaseItemCount(2) >= 2);

    private bool SnapRoof(RaycastHit hit, ref Vector3 point, ref Quaternion rotation)
    {
        foreach (var s in structures)
        {
            if (!hit.transform.IsChildOf(s.root.transform)) continue;
            Quaternion q = Quaternion.Euler(0f, s.data.yaw, 0f);
            if (s.data.kind == 6)
            {
                Vector3 local = Quaternion.Inverse(q) * (hit.point - s.data.position);
                bool alongX = Mathf.Abs(local.x) > Mathf.Abs(local.z);
                Vector3 direction = alongX ? Vector3.right * Mathf.Sign(local.x) : Vector3.forward * Mathf.Sign(local.z);
                point = s.data.position + q * direction * 3f;
                rotation = q;
                return true;
            }
            if (s.data.kind == 0 || s.data.kind == 1 || s.data.kind == 7)
            {
                float top = s.data.position.y + Sizes[s.data.kind].y;
                if (hit.point.y < top - 0.5f) return false;
                Vector3 forward = q * Vector3.forward;
                float side = Mathf.Sign(Vector3.Dot(transform.position - s.data.position, forward));
                point = s.data.position + forward * (1.5f * side);
                point.y = top;
                rotation = q;
                return true;
            }
            return false;
        }
        return false;
    }

    private void SnapFloor(ref Vector3 point, Quaternion rotation)
    {
        float best = 0.65f;
        Vector3 result = point;
        foreach (var s in structures)
        {
            if (s.data.kind != 4) continue;
            Quaternion q = Quaternion.Euler(0f, s.data.yaw, 0f);
            if (Mathf.Abs(Mathf.DeltaAngle(s.data.yaw, rotation.eulerAngles.y)) > 1f &&
                Mathf.Abs(Mathf.DeltaAngle(s.data.yaw + 90f, rotation.eulerAngles.y)) > 1f &&
                Mathf.Abs(Mathf.DeltaAngle(s.data.yaw + 180f, rotation.eulerAngles.y)) > 1f &&
                Mathf.Abs(Mathf.DeltaAngle(s.data.yaw + 270f, rotation.eulerAngles.y)) > 1f) continue;
            foreach (Vector3 dir in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 candidate = s.data.position + q * dir * 3f;
                float distance = Vector3.Distance(point, candidate);
                if (distance < best) { best = distance; result = candidate; }
            }
        }
        point = result;
    }

    private void CreateStructure(BaseStructureData data)
    {
        if (data == null || data.kind < 0 || data.kind >= Names.Length ||
            !GameSaveController.IsFinite(data.position) || float.IsNaN(data.yaw) || float.IsInfinity(data.yaw)) return;
        var s = new Structure { data = data, root = new GameObject(Names[data.kind]) };
        s.root.transform.SetParent(root.transform, false);
        s.root.transform.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.yaw, 0f));
        Transform t = s.root.transform;
        if (data.kind == 0)
        {
            Solid(t, Vector3.up * 1.15f, Sizes[0], wood, true);
            for (int i = 0; i < 10; i++)
                Solid(t, new Vector3(-1.35f + i * 0.30f, 1.15f, -0.12f), new Vector3(0.27f, 2.22f, 0.045f), i % 3 == 0 ? lightWood : wood, false);
            Solid(t, new Vector3(0f, 0.32f, -0.16f), new Vector3(3f, 0.12f, 0.06f), darkWood, false);
        }
        else if (data.kind == 1)
        {
            Solid(t, new Vector3(-1.38f, 1.15f, 0f), new Vector3(0.24f, 2.3f, 0.25f), wood, true);
            Solid(t, new Vector3(1.38f, 1.15f, 0f), new Vector3(0.24f, 2.3f, 0.25f), wood, true);
            Solid(t, new Vector3(0f, 2.18f, 0f), new Vector3(3f, 0.24f, 0.25f), darkWood, true);
            s.hinge = new GameObject("Door hinge").transform;
            s.hinge.SetParent(t, false);
            s.hinge.localPosition = new Vector3(-1.25f, 0f, 0f);
            Solid(s.hinge, new Vector3(1.25f, 1.04f, 0f), new Vector3(2.5f, 2.08f, 0.13f), wood, true);
            Solid(s.hinge, new Vector3(2.25f, 1.05f, -0.10f), new Vector3(0.13f, 0.13f, 0.13f), darkWood, false);
            s.hinge.localRotation = Quaternion.Euler(0f, data.doorOpen ? -95f : 0f, 0f);
        }
        else if (data.kind == 2)
        {
            Solid(t, new Vector3(-0.78f, 1.02f, 0f), new Vector3(2.35f, 0.10f, 3.1f), cloth, true, Quaternion.Euler(0f, 0f, 60f));
            Solid(t, new Vector3(0.78f, 1.02f, 0f), new Vector3(2.35f, 0.10f, 3.1f), cloth, true, Quaternion.Euler(0f, 0f, -60f));
            Solid(t, new Vector3(0f, 2.04f, 0f), new Vector3(0.10f, 0.10f, 3.2f), darkWood, false);
        }
        else if (data.kind == 3)
        {
            if (data.contents == null || data.contents.Length != ZombieInventory.BaseItemNames.Length)
                data.contents = new int[ZombieInventory.BaseItemNames.Length];
            Solid(t, new Vector3(0f, 0.34f, 0f), new Vector3(1.15f, 0.68f, 0.8f), wood, true);
            Solid(t, new Vector3(0f, 0.70f, 0f), new Vector3(1.2f, 0.12f, 0.84f), lightWood, false);
            Solid(t, new Vector3(0f, 0.48f, -0.42f), new Vector3(0.16f, 0.20f, 0.07f), darkWood, false);
        }
        else if (data.kind == 4 || data.kind == 6)
        {
            float height = data.kind == 4 ? 0.25f : 0.18f;
            Solid(t, Vector3.up * (height * 0.46f), new Vector3(3f, height * 0.92f, 3f), darkWood, true);
            for (int i = 0; i < 10; i++)
                Solid(t, new Vector3(-1.35f + i * 0.30f, height * 0.85f, 0f),
                    new Vector3(0.29f, height * 0.3f, 3f), i % 3 == 0 ? lightWood : wood, false);
        }
        else if (data.kind == 5)
        {
            for (int i = 0; i < 10; i++)
            {
                float h = (i + 1) * 0.22f;
                Solid(t, new Vector3(0f, h * 0.5f, -1.35f + i * 0.30f),
                    new Vector3(1.3f, h, 0.30f), i % 3 == 0 ? lightWood : wood, true);
            }
        }
        else if (data.kind == 7)
        {
            Solid(t, new Vector3(0f, 0.48f, 0f), new Vector3(3f, 0.96f, 0.22f), wood, true);
            Solid(t, new Vector3(0f, 2.12f, 0f), new Vector3(3f, 0.36f, 0.22f), wood, true);
            foreach (float x in new[] { -1.13f, 1.13f })
                Solid(t, new Vector3(x, 1.45f, 0f), new Vector3(0.74f, 0.98f, 0.22f), wood, true);
            foreach (float y in new[] { 0.98f, 1.94f })
                Solid(t, new Vector3(0f, y, 0f), new Vector3(1.6f, 0.09f, 0.28f), lightWood, true);
        }
        else if (data.kind == 8)
        {
            foreach (float x in new[] { -1.4f, 0f, 1.4f })
                Solid(t, new Vector3(x, 0.575f, 0f), new Vector3(0.15f, 1.15f, 0.20f), wood, true);
            foreach (float y in new[] { 0.42f, 0.92f })
                Solid(t, new Vector3(0f, y, 0f), new Vector3(3f, 0.15f, 0.13f), lightWood, true);
        }
        else if (data.kind == 9)
        {
            Solid(t, new Vector3(0f, 0.22f, 0f), new Vector3(2.1f, 0.18f, 1.1f), wood, true);
            foreach (float x in new[] { -0.88f, 0.88f })
            foreach (float z in new[] { -0.42f, 0.42f })
                Solid(t, new Vector3(x, 0.10f, z), new Vector3(0.14f, 0.20f, 0.14f), darkWood, true);
            Solid(t, new Vector3(0f, 0.41f, 0f), new Vector3(1.94f, 0.20f, 0.98f), cloth, true);
            Solid(t, new Vector3(-0.69f, 0.57f, 0f), new Vector3(0.46f, 0.16f, 0.84f), lightWood, false);
        }
        structures.Add(s);
    }

    private static void Solid(Transform parent, Vector3 pos, Vector3 size, Material mat, bool collision, Quaternion? rotation = null)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localRotation = rotation ?? Quaternion.identity;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collision)
        {
            Collider c = part.GetComponent<Collider>();
            c.enabled = false; Destroy(c);
        }
    }

    private Structure FindAimedStructure()
    {
        Camera cam = player != null ? player.PlayerCamera : null;
        if (cam == null) return null;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (Vector3.Distance(hit.point, transform.position) > 3.5f) return null;
            foreach (var s in structures)
                if (hit.transform.IsChildOf(s.root.transform)) return s;
            return null;
        }
        return null;
    }

    private void ResetDismantle()
    {
        dismantling = null;
        dismantleTime = 0f;
    }

    private void UpdateDismantle()
    {
        if (dismantleLocked) return;
        Structure target = FindAimedStructure();
        if (target == null) { ResetDismantle(); return; }
        if (dismantling != target) { dismantling = target; dismantleTime = 0f; }
        dismantleTime += Time.deltaTime;
        if (dismantleTime < DismantleDuration) return;
        dismantleLocked = true;
        ResetDismantle();
        if (target.data.kind == 3 && target.data.contents != null)
        {
            foreach (int count in target.data.contents)
                if (count > 0) { Notify("Empty the storage chest first"); return; }
        }
        int refund = Mathf.FloorToInt(Costs[target.data.kind] * 0.5f);
        if (!inventory.TryAddBaseItem(0, refund)) { Notify("Free inventory space for wood"); return; }
        if (target.data.kind == 9 && hasSpawn &&
            (hasSpawnBedPosition ? (target.data.position - spawnBedPosition).sqrMagnitude < 0.01f :
                (target.data.position - spawnPosition).sqrMagnitude < 6.25f))
        {
            hasSpawn = false; hasSpawnBedPosition = false;
        }
        structures.Remove(target);
        target.root.SetActive(false);
        Destroy(target.root);
        aimed = null;
        Notify("Dismantled " + Names[target.data.kind] + "  |  +" + refund + " wood");
    }

    private bool TryInteract()
    {
        Structure s = FindAimedStructure();
        if (s == null) return false;
        if (s.data.kind == 1)
        {
            s.data.doorOpen = !s.data.doorOpen;
            s.hinge.localRotation = Quaternion.Euler(0f, s.data.doorOpen ? -95f : 0f, 0f);
            return true;
        }
        if (s.data.kind == 3)
        {
            storage = s; inventory.SetShopOpen(true); return true;
        }
        if (s.data.kind == 9)
        {
            bed = s; inventory.SetShopOpen(true); return true;
        }
        return false;
    }

    private bool SpawnClear(Vector3 position)
    {
        if (!GameSaveController.IsFinite(position)) return false;
        var hits = Physics.RaycastAll(position + Vector3.up * 0.5f, Vector3.down, 1.2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Collider floor = null;
        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.normal.y < 0.8f) return false;
            floor = hit.collider;
            break;
        }
        if (floor == null) return false;
        foreach (var c in Physics.OverlapCapsule(position + Vector3.up * 0.38f,
            position + Vector3.up * 1.55f, 0.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c != floor && !c.transform.IsChildOf(transform)) return false;
        return true;
    }

    private bool TrySetBedSpawn()
    {
        if (bed == null) return false;
        Quaternion q = Quaternion.Euler(0f, bed.data.yaw, 0f);
        foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
        {
            Vector3 candidate = bed.data.position + q * side * (side.x != 0f ? 1.55f : 1.10f);
            var hits = Physics.RaycastAll(candidate + Vector3.up * 0.5f, Vector3.down, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (hit.normal.y > 0.8f)
                {
                    candidate = hit.point + Vector3.up * 0.06f;
                    if (SpawnClear(candidate))
                    {
                        hasSpawn = true; spawnPosition = candidate; spawnYaw = bed.data.yaw;
                        hasSpawnBedPosition = true; spawnBedPosition = bed.data.position;
                        return true;
                    }
                }
                break;
            }
        }
        return false;
    }

    private void CloseMenus()
    {
        if ((menu || storage != null || bed != null) && inventory != null) inventory.SetShopOpen(false);
        menu = false; storage = null; bed = null;
    }

    private void Notify(string msg) { message = msg; messageUntil = Time.unscaledTime + 2.5f; }

    public BaseBuildingSaveData Capture()
    {
        EnsureInitialized();
        var data = new BaseBuildingSaveData { hasSpawn = hasSpawn, spawnPosition = spawnPosition, spawnYaw = spawnYaw,
            hasSpawnBedPosition = hasSpawnBedPosition, spawnBedPosition = spawnBedPosition, cutTrees = cutTrees.ToArray(),
            structures = new BaseStructureData[structures.Count] };
        for (int i = 0; i < structures.Count; i++)
        {
            var d = structures[i].data;
            data.structures[i] = new BaseStructureData { kind = d.kind, position = d.position, yaw = d.yaw,
                doorOpen = d.doorOpen, contents = d.contents == null ? null : (int[])d.contents.Clone() };
        }
        return data;
    }

    public void Restore(BaseBuildingSaveData data)
    {
        EnsureInitialized();
        if (data == null) return;
        hasSpawn = data.hasSpawn && GameSaveController.IsFinite(data.spawnPosition) &&
            !float.IsNaN(data.spawnYaw) && !float.IsInfinity(data.spawnYaw);
        spawnPosition = data.spawnPosition; spawnYaw = data.spawnYaw;
        hasSpawnBedPosition = data.hasSpawnBedPosition && GameSaveController.IsFinite(data.spawnBedPosition);
        spawnBedPosition = data.spawnBedPosition;
        if (data.cutTrees != null)
            foreach (Vector3 id in data.cutTrees)
            {
                if (!GameSaveController.IsFinite(id)) continue;
                foreach (Tree tree in trees)
                    if (!tree.cut && (tree.id - id).sqrMagnitude < 0.01f) { CutTree(tree); break; }
            }
        if (data.structures != null)
            foreach (var s in data.structures) CreateStructure(s);
    }

    public void PreserveForRestart()
    {
        restartScene = gameObject.scene.path;
        restartData = Capture();
    }

    private void OnGUI()
    {
        if (!initialized || player == null || player.IsDead) return;
        if (text == null)
        {
            text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            text.normal.textColor = Color.white;
            heading = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold };
        }
        if (menu)
        {
            int depth = GUI.depth; GUI.depth = -140;
            Rect p = new Rect(Screen.width * 0.5f - 260f, Screen.height * 0.5f - 205f, 520f, 410f);
            GUI.Box(p, "");
            GUI.Label(new Rect(p.x + 16f, p.y + 10f, 480f, 32f),
                "Base building  |  Wood: " + inventory.WoodCount + "  Bandages: " + inventory.BaseItemCount(2), heading);
            for (int i = 0; i < Names.Length; i++)
            {
                float x = p.x + 16f + (i % 2) * 248f;
                float y = p.y + 53f + (i / 2) * 62f;
                GUI.Label(new Rect(x, y, 168f, 21f), Names[i], text);
                GUI.Label(new Rect(x, y + 21f, 168f, 30f),
                    Costs[i] + " wood" + (i == 9 ? " + 2 bandages" : ""), text);
                bool was = GUI.enabled; GUI.enabled = CanAfford(i);
                if (GUI.Button(new Rect(x + 164f, y + 6f, 66f, 29f), "Place")) BeginPlacement(i);
                GUI.enabled = was;
            }
            GUI.Label(new Rect(p.x + 16f, p.yMax - 38f, 220f, 26f), "G / Esc: close", text);
            if (GUI.Button(new Rect(p.xMax - 90f, p.yMax - 37f, 74f, 26f), "Close")) CloseMenus();
            GUI.depth = depth;
            return;
        }
        if (bed != null)
        {
            int depth = GUI.depth; GUI.depth = -140;
            Rect p = new Rect(Screen.width * 0.5f - 165f, Screen.height * 0.5f - 100f, 330f, 200f);
            GUI.Box(p, "");
            GUI.Label(new Rect(p.x + 14f, p.y + 8f, 300f, 30f), "Bed", heading);
            GUI.Label(new Rect(p.x + 14f, p.y + 40f, 300f, 24f), "Sleep heals 25% of maximum health.", text);
            if (GUI.Button(new Rect(p.x + 14f, p.y + 68f, 145f, 30f), "Set respawn"))
                Notify(TrySetBedSpawn() ? "Respawn point saved" : "No clear space beside bed");
            if (GUI.Button(new Rect(p.x + 169f, p.y + 68f, 145f, 30f), "Sleep until morning"))
            {
                var cycle = GetComponent<DayNightCycle>();
                if (cycle == null || (cycle.Hour >= 6f && cycle.Hour < 18f)) Notify("Sleep is available at night");
                else if (!TrySetBedSpawn()) Notify("No clear space beside bed");
                else
                {
                    cycle.SetHour(6f);
                    player.TryHeal(player.MaxHealth * 0.25f);
                    player.TryRecoverStamina(player.MaxStamina * 0.5f);
                    CloseMenus(); Notify("Slept until morning");
                }
            }
            GUI.Label(new Rect(p.x + 14f, p.y + 107f, 300f, 43f),
                Time.unscaledTime < messageUntil ? message : (hasSpawn ? "Respawn point set" : "Respawn point not set"), text);
            if (GUI.Button(new Rect(p.xMax - 85f, p.yMax - 35f, 70f, 25f), "Close")) CloseMenus();
            GUI.depth = depth;
            return;
        }
        if (storage != null)
        {
            int depth = GUI.depth; GUI.depth = -140;
            Rect p = new Rect(Screen.width * 0.5f - 225f, Screen.height * 0.5f - 190f, 450f, 380f);
            GUI.Box(p, "");
            GUI.Label(new Rect(p.x + 14f, p.y + 8f, 400f, 32f), "Storage chest", heading);
            for (int i = 0; i < ZombieInventory.BaseItemNames.Length; i++)
            {
                float y = p.y + 43f + 42f * i;
                GUI.Label(new Rect(p.x + 14f, y, 200f, 22f),
                    ZombieInventory.BaseItemNames[i] + "  " + storage.data.contents[i] + " / " + inventory.BaseItemCount(i), text);
                if (GUI.Button(new Rect(p.xMax - 190f, y, 84f, 27f), "Deposit"))
                {
                    if (StorageWeight() + ZombieInventory.BaseItemWeights[i] <= 200f && inventory.TryRemoveBaseItem(i, 1))
                        storage.data.contents[i]++;
                }
                if (GUI.Button(new Rect(p.xMax - 100f, y, 84f, 27f), "Withdraw") &&
                    storage.data.contents[i] > 0 && inventory.TryAddBaseItem(i, 1)) storage.data.contents[i]--;
            }
            GUI.Label(new Rect(p.x + 14f, p.yMax - 34f, 260f, 25f), "Stored weight: " + StorageWeight().ToString("0") + " / 200", text);
            if (GUI.Button(new Rect(p.xMax - 85f, p.yMax - 34f, 70f, 25f), "Close")) CloseMenus();
            GUI.depth = depth;
            return;
        }
        string hint = Time.unscaledTime < messageUntil ? message :
            placing ? (valid ? "Enter: place" : "Invalid position") + "  |  R: rotate  |  Esc: cancel" :
            aimed != null && aimed.data.kind == 1 ? (aimed.data.doorOpen ? "E  |  Close door" : "E  |  Open door") :
            aimed != null && aimed.data.kind == 3 ? "E  |  Open storage" :
            aimed != null && aimed.data.kind == 9 ? "E  |  Use bed" :
            nearbyTree != null ? (chopping != null ? "Cutting " + Mathf.FloorToInt(chopTime * 50f) + "%" : "Hold F  |  Cut tree") : null;
        if (hint != null) GUI.Box(new Rect(Screen.width * 0.5f - 160f, Screen.height - 235f, 320f, 30f), hint);
        if (!placing && aimed != null)
        {
            string dismantleHint = dismantling != null ?
                "Dismantling  |  " + Mathf.Clamp(Mathf.FloorToInt(dismantleTime / DismantleDuration * 100f), 0, 100) + "%" :
                "Hold X  |  Dismantle " + Names[aimed.data.kind];
            GUI.Box(new Rect(18f, Screen.height - 48f, 245f, 30f), dismantleHint);
        }
    }

    private float StorageWeight()
    {
        float weight = 0f;
        if (storage?.data.contents == null) return weight;
        for (int i = 0; i < ZombieInventory.BaseItemWeights.Length; i++)
            weight += Mathf.Max(0, storage.data.contents[i]) * ZombieInventory.BaseItemWeights[i];
        return weight;
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
        if (preview != null) Destroy(preview);
        if (wood != null) Destroy(wood);
        if (lightWood != null) Destroy(lightWood);
        if (darkWood != null) Destroy(darkWood);
        if (cloth != null) Destroy(cloth);
        if (ghost != null) Destroy(ghost);
    }
}
