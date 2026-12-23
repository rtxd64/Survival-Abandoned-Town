using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A friendly, non-physical shop attendant.</summary>
public sealed class ShopRobot : MonoBehaviour
{
    private readonly List<Material> materials = new List<Material>();
    private SurvivalPlayerController player;
    private Transform head;
    private Transform wavingArm;
    private Transform wavingForearm;
    private bool greeted;
    private float greetingUntil;
    private float nextPlayerSearch;
    private bool indoor;
    private GUIStyle speechStyle;

    public static void Create(Transform shop)
    {
        Scene scene = shop.gameObject.scene;
        Renderer[] renderers = shop.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(shop.position, Vector3.one);
        if (renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        }
        Vector3 front = Vector3.ProjectOnPlane(shop.forward, Vector3.up).normalized;
        if (front.sqrMagnitude < 0.1f) front = Vector3.forward;
        SurvivalPlayerController player = FindFirstObjectByType<SurvivalPlayerController>();
        if (player != null && Vector3.Dot(player.transform.position - bounds.center, front) < 0f) front = -front;
        Vector3 right = Vector3.Cross(Vector3.up, front).normalized;
        float frontExtent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z)));
        float sideExtent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z)));
        Vector3 position = bounds.center + front * (frontExtent + 0.9f) + right * Mathf.Max(0.9f, sideExtent * 0.8f);
        CreateAttendant(scene, shop, bounds, position, front, false);
        Vector3 behindCounter = bounds.center - front * (frontExtent + 0.65f);
        CreateAttendant(scene, shop, bounds, behindCounter, front, true);
    }

    private static void CreateAttendant(Scene scene, Transform shop, Bounds bounds, Vector3 position, Vector3 front, bool indoor)
    {
        string robotName = indoor ? "Shop Robot Indoor Attendant" : "Shop Robot Attendant";
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != robotName) continue;
            if (indoor && root.GetComponent<MissionGiver>() == null) root.AddComponent<MissionGiver>();
            return;
        }
        position.y = bounds.min.y;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(position.x, bounds.max.y + 4f, position.z),
                     Vector3.down, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(shop) || hit.collider.GetComponentInParent<CharacterController>() != null ||
                hit.normal.y < 0.7f || hit.distance >= nearest) continue;
            nearest = hit.distance;
            position.y = hit.point.y;
        }

        GameObject robot = new GameObject(robotName);
        SceneManager.MoveGameObjectToScene(robot, scene);
        robot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(front, Vector3.up));
        if (indoor) robot.transform.localScale = Vector3.one * 0.85f;
        ShopRobot attendant = robot.AddComponent<ShopRobot>();
        attendant.indoor = indoor;
        attendant.Build();
        if (indoor) robot.AddComponent<MissionGiver>();
    }

    private void Build()
    {
        Transform torso = Part(transform, PrimitiveType.Capsule, new Vector3(0f, 1.05f, 0f),
            new Vector3(0.62f, 0.40f, 0.42f), null);
        Material source = torso.GetComponent<Renderer>().sharedMaterial;
        Material shell = MakeMaterial(source, new Color(0.66f, 0.73f, 0.70f));
        Material dark = MakeMaterial(source, new Color(0.08f, 0.13f, 0.15f));
        Material accent = MakeMaterial(source, indoor ? new Color(0.72f, 0.43f, 0.13f) : new Color(0.12f, 0.58f, 0.57f));
        Material light = MakeMaterial(source, indoor ? new Color(1f, 0.71f, 0.25f) : new Color(0.26f, 0.95f, 0.82f), true);
        torso.GetComponent<Renderer>().sharedMaterial = shell;
        Part(transform, PrimitiveType.Cube, new Vector3(0f, 1.10f, 0.215f), new Vector3(0.28f, 0.22f, 0.055f), dark);
        Part(transform, PrimitiveType.Cube, new Vector3(0f, 1.10f, 0.248f), new Vector3(0.18f, 0.055f, 0.025f), light);
        Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 1.43f, 0f), new Vector3(0.12f, 0.10f, 0.12f), dark);
        head = Pivot(transform, new Vector3(0f, 1.46f, 0f));
        Part(head, PrimitiveType.Sphere, new Vector3(0f, 0.19f, 0f), new Vector3(0.55f, 0.45f, 0.43f), shell);
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.20f, 0.19f), new Vector3(0.43f, 0.19f, 0.10f), dark);
        foreach (float side in new[] { -1f, 1f })
        {
            Part(head, PrimitiveType.Sphere, new Vector3(side * 0.105f, 0.21f, 0.245f), new Vector3(0.10f, 0.09f, 0.035f), light);
            Transform hip = Pivot(transform, new Vector3(side * 0.16f, 0.79f, 0f));
            Part(hip, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.19f, 0.19f, 0.19f), dark);
            Part(hip, PrimitiveType.Cylinder, new Vector3(0f, -0.31f, 0f), new Vector3(0.14f, 0.29f, 0.14f), shell);
            Part(hip, PrimitiveType.Cube, new Vector3(0f, -0.69f, 0.055f), new Vector3(0.20f, 0.16f, 0.34f), dark);
            Transform arm = Pivot(transform, new Vector3(side * 0.35f, 1.31f, 0f));
            Part(arm, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.20f, 0.20f, 0.20f), accent);
            Part(arm, PrimitiveType.Cylinder, new Vector3(0f, -0.19f, 0f), new Vector3(0.13f, 0.17f, 0.13f), shell);
            Transform elbow = Pivot(arm, new Vector3(0f, -0.36f, 0f));
            Part(elbow, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.15f, 0.15f, 0.15f), dark);
            Part(elbow, PrimitiveType.Cylinder, new Vector3(0f, -0.17f, 0f), new Vector3(0.15f, 0.15f, 0.15f), shell);
            Part(elbow, PrimitiveType.Sphere, new Vector3(0f, -0.34f, 0f), new Vector3(0.15f, 0.17f, 0.15f), accent);
            arm.localRotation = Quaternion.Euler(0f, 0f, side * 8f);
            if (side > 0f) { wavingArm = arm; wavingForearm = elbow; }
        }
        Part(head, PrimitiveType.Cylinder, new Vector3(0.12f, 0.43f, 0f), new Vector3(0.025f, 0.12f, 0.025f), dark);
        Part(head, PrimitiveType.Sphere, new Vector3(0.12f, 0.55f, 0f), new Vector3(0.075f, 0.075f, 0.075f), light);
    }

    private Material MakeMaterial(Material source, Color color, bool emissive = false)
    {
        Material material = new Material(source);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.5f);
        }
        materials.Add(material);
        return material;
    }

    private static Transform Pivot(Transform parent, Vector3 position)
    {
        Transform pivot = new GameObject("Joint").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = position;
        return pivot;
    }

    private static Transform Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
        return part.transform;
    }

    private void Update()
    {
        if (player == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 1f;
            foreach (SurvivalPlayerController candidate in FindObjectsByType<SurvivalPlayerController>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == gameObject.scene) { player = candidate; break; }
        }
        if (player == null || head == null) return;
        Vector3 toPlayer = player.transform.position - transform.position;
        float distance = toPlayer.magnitude;
        if (distance > 6f) greeted = false;
        if (!player.IsDead && distance < 4f && !greeted)
        {
            greeted = true;
            greetingUntil = Time.unscaledTime + 4f;
        }
        Vector3 local = transform.InverseTransformDirection(toPlayer);
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55f, 55f);
        head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(0f, yaw, 0f), 5f * Time.deltaTime);
        bool waving = Time.unscaledTime < greetingUntil;
        float wave = waving ? 115f + Mathf.Sin(Time.unscaledTime * 8f) * 20f : 8f;
        wavingArm.localRotation = Quaternion.Slerp(wavingArm.localRotation, Quaternion.Euler(0f, 0f, wave), 8f * Time.deltaTime);
        wavingForearm.localRotation = Quaternion.Slerp(wavingForearm.localRotation,
            Quaternion.Euler(0f, 0f, waving ? 25f + Mathf.Sin(Time.unscaledTime * 8f) * 20f : 0f), 8f * Time.deltaTime);
    }

    private void OnGUI()
    {
        if (player == null || player.IsDead || player.PlayerCamera == null || head == null || Time.unscaledTime >= greetingUntil) return;
        Vector3 screen = player.PlayerCamera.WorldToScreenPoint(head.position + Vector3.up * 0.65f);
        if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width || screen.y < 0f || screen.y > Screen.height) return;
        if (speechStyle == null)
        {
            speechStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            speechStyle.normal.textColor = Color.white;
        }
        float x = Mathf.Clamp(screen.x - 125f, 0f, Mathf.Max(0f, Screen.width - 250f));
        GUI.Box(new Rect(x, Screen.height - screen.y - 42f, 250f, 38f),
            indoor ? "Welcome to the shop, survivor." : "Welcome, survivor. I can buy your remains.", speechStyle);
    }

    private void OnDestroy()
    {
        foreach (Material material in materials) if (material != null) Destroy(material);
    }
}
