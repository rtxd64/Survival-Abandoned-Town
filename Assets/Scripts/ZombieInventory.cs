using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Stores one stack of zombie remains, limited by weight.</summary>
public sealed class ZombieInventory : MonoBehaviour
{
    [SerializeField, Range(1, 48)] private int slotCount = 24;
    [SerializeField, Min(0.5f)] private float collectRange = 2.5f;
    [SerializeField, Min(5f)] private float maxWeight = 100f;
    [SerializeField] private Sprite defaultCorpseIcon;
    private const float RemainsWeight = 5f;

    private SurvivalPlayerController player;
    private ZombieCorpseLoot nearbyCorpse;
    private DroppedZombieRemains nearbyDrop;
    private Sprite remainsIcon;
    private int remainsCount;
    private int dropAmount = 1;
    private bool open;
    private bool dropMenu;
    private float messageUntil;
    private string message;
    private GUIStyle heading, label, itemLabel, hintLabel;
    private static string restartScene;
    private static int restartCount;
    private static Sprite restartIcon;
    private static readonly List<DropSnapshot> restartDrops = new List<DropSnapshot>();

    private struct DropSnapshot
    {
        public Vector3 ground;
        public int count;
        public Sprite icon;
    }

    public bool IsOpen => open;

    public int RemainsCount => remainsCount;

    // ขาย Zombie Remains ทั้งหมด
    public int SellAllRemains()
    {
        int amount = remainsCount;

        if (amount <= 0)
            return 0;

        remainsCount = 0;

        return amount;
    }

    private float Weight => remainsCount * RemainsWeight;
    private int FreeCapacity => Mathf.Max(0, Mathf.FloorToInt((maxWeight - Weight) / RemainsWeight));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= AttachInventory;
        SceneManager.sceneLoaded += AttachInventory;
    }

    private static void AttachInventory(Scene scene, LoadSceneMode mode)
    {
        ZombieInventory inventory = null;
        foreach (SurvivalPlayerController player in FindObjectsByType<SurvivalPlayerController>(FindObjectsSortMode.None))
        {
            if (player.gameObject.scene != scene) continue;
            inventory = player.GetComponent<ZombieInventory>();
            if (inventory == null) inventory = player.gameObject.AddComponent<ZombieInventory>();
            break;
        }
        if (restartScene == null) return;
        if (scene.path == restartScene && inventory != null)
        {
            inventory.remainsCount = Mathf.Min(restartCount, Mathf.FloorToInt(inventory.maxWeight / RemainsWeight));
            if (restartIcon != null) inventory.remainsIcon = restartIcon;
            foreach (DropSnapshot drop in restartDrops)
                DroppedZombieRemains.Create(drop.ground, drop.count, drop.icon, scene);
        }
        restartScene = null;
        restartIcon = null;
        restartDrops.Clear();
    }

    public void PreserveForRestart()
    {
        restartScene = gameObject.scene.path;
        restartCount = remainsCount;
        restartIcon = remainsIcon;
        restartDrops.Clear();
        foreach (DroppedZombieRemains drop in DroppedZombieRemains.Available)
        {
            if (drop == null || drop.gameObject.scene != gameObject.scene) continue;
            restartDrops.Add(new DropSnapshot
            {
                ground = drop.transform.position - Vector3.up * 0.12f,
                count = drop.Count,
                icon = drop.Icon
            });
        }
    }

    private void Awake()
    {
        player = GetComponent<SurvivalPlayerController>();
        if (defaultCorpseIcon == null) defaultCorpseIcon = Resources.Load<Sprite>("Inventory/ZombieRemains");
        remainsIcon = defaultCorpseIcon;
    }

    private void Update()
    {
        nearbyCorpse = null;
        nearbyDrop = null;
        if (player == null || player.IsDead)
        {
            open = false;
            dropMenu = false;
            return;
        }
        if (Input.GetKeyDown(KeyCode.B) || (open && Input.GetKeyDown(KeyCode.Escape)))
        {
            open = !open;
            dropMenu = false;
            player.SetInventoryCursor(open);
        }
        if (open) return;

        float closest = collectRange * collectRange;
        foreach (ZombieCorpseLoot corpse in ZombieCorpseLoot.Available)
        {
            if (corpse == null || corpse.Collected || corpse.gameObject.scene != gameObject.scene) continue;
            float distance = (corpse.InteractionPosition - transform.position).sqrMagnitude;
            if (distance <= closest)
            {
                closest = distance;
                nearbyCorpse = corpse;
            }
        }
        foreach (DroppedZombieRemains drop in DroppedZombieRemains.Available)
        {
            if (drop == null || drop.gameObject.scene != gameObject.scene) continue;
            float distance = (drop.transform.position - transform.position).sqrMagnitude;
            if (distance <= closest)
            {
                closest = distance;
                nearbyDrop = drop;
                nearbyCorpse = null;
            }
        }
        if (!Input.GetKeyDown(KeyCode.Q) || (nearbyCorpse == null && nearbyDrop == null)) return;
        if (FreeCapacity == 0)
        {
            Notify("Inventory weight full");
            return;
        }
        if (nearbyCorpse != null)
        {
            if (remainsCount == 0 && nearbyCorpse.Icon != null) remainsIcon = nearbyCorpse.Icon;
            remainsCount++;
            nearbyCorpse.MarkCollected();
        }
        else
        {
            int amount = Mathf.Min(FreeCapacity, nearbyDrop.Count);
            if (remainsCount == 0 && nearbyDrop.Icon != null) remainsIcon = nearbyDrop.Icon;
            remainsCount += amount;
            nearbyDrop.Take(amount);
        }
    }

    private void Notify(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2f;
    }

    private void DropRemains()
    {
        int amount = Mathf.Clamp(dropAmount, 1, remainsCount);
        Vector3 point = transform.position + transform.forward * 1.5f;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 8f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.normal.y < 0.7f || hit.distance >= nearest) continue;
            nearest = hit.distance;
            point.y = hit.point.y;
        }
        DroppedZombieRemains.Create(point, amount, remainsIcon, gameObject.scene);
        remainsCount -= amount;
        dropMenu = false;
    }

    private void OnGUI()
    {
        if (player == null || player.IsDead) return;
        EnsureStyles();
        if (!open)
        {
            string hint = Time.unscaledTime < messageUntil ? message :
                nearbyCorpse != null ? "Q  |  Collect zombie remains" :
                nearbyDrop != null ? "Q  |  Collect remains x" + nearbyDrop.Count : null;
            if (hint != null)
                GUI.Box(new Rect(Screen.width * 0.5f - 110f, Screen.height - 105f, 220f, 28f), hint, hintLabel);
            return;
        }

        int previousDepth = GUI.depth;
        GUI.depth = -100;
        int columns = Mathf.Min(6, slotCount);
        int rows = Mathf.CeilToInt(slotCount / (float)columns);
        float cell = Mathf.Max(20f, Mathf.Min(70f, (Screen.width - 60f) / columns, (Screen.height - 130f) / rows));
        float width = columns * cell + 32f;
        float height = rows * cell + 94f;
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        DrawRect(panel, new Color(0.035f, 0.05f, 0.055f, 0.98f));
        GUI.Label(new Rect(panel.x + 16f, panel.y + 5f, width - 32f, 26f), "INVENTORY", heading);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 29f, width - 32f, 20f),
            "WEIGHT  " + Weight.ToString("0") + " / " + maxWeight.ToString("0"), label);
        for (int i = 0; i < slotCount; i++)
        {
            Rect slot = new Rect(panel.x + 18f + (i % columns) * cell,
                panel.y + 52f + (i / columns) * cell, cell - 4f, cell - 4f);
            DrawRect(slot, new Color(0.13f, 0.17f, 0.18f, 1f));
            if (i == 0 && remainsCount > 0)
            {
                if (remainsIcon != null)
                {
                    Vector4 outer = UnityEngine.Sprites.DataUtility.GetOuterUV(remainsIcon);
                    float size = Mathf.Max(0f, Mathf.Min(slot.width - 10f, slot.height - 20f));
                    GUI.DrawTextureWithTexCoords(new Rect(slot.center.x - size * 0.5f, slot.y + 3f, size, size),
                        remainsIcon.texture, Rect.MinMaxRect(outer.x, outer.y, outer.z, outer.w));
                }
                GUI.Label(new Rect(slot.x, slot.y + slot.height - 15f, slot.width, 14f), "Remains x" + remainsCount, itemLabel);
                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 1 && slot.Contains(e.mousePosition))
                {
                    dropAmount = 1;
                    dropMenu = true;
                    e.Use();
                }
            }
            else GUI.Label(slot, "+", label);
        }
        GUI.Label(new Rect(panel.x, panel.y + height - 32f, width, 25f), "RMB: Drop  |  B: Close", label);
        if (dropMenu && remainsCount > 0)
        {
            Rect menu = new Rect(Screen.width * 0.5f - 130f, Screen.height * 0.5f - 65f, 260f, 130f);
            DrawRect(menu, new Color(0.06f, 0.085f, 0.09f, 1f));
            GUI.Label(new Rect(menu.x, menu.y + 5f, menu.width, 23f), "Drop remains x" + dropAmount, label);
            if (remainsCount > 1)
                dropAmount = Mathf.Clamp(Mathf.RoundToInt(GUI.HorizontalSlider(
                    new Rect(menu.x + 20f, menu.y + 40f, menu.width - 40f, 20f), dropAmount, 1, remainsCount)), 1, remainsCount);
            else dropAmount = 1;
            if (GUI.Button(new Rect(menu.x + 15f, menu.y + 80f, 105f, 32f), "Drop")) DropRemains();
            if (GUI.Button(new Rect(menu.x + 140f, menu.y + 80f, 105f, 32f), "Cancel")) dropMenu = false;
        }
        GUI.depth = previousDepth;
    }

    private void EnsureStyles()
    {
        if (heading != null) return;
        heading = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
        heading.normal.textColor = Color.white;
        label = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        label.normal.textColor = Color.white;
        itemLabel = new GUIStyle(label) { fontSize = 9, clipping = TextClipping.Clip };
        hintLabel = new GUIStyle(label) { fontSize = 11 };
    }

    private static void DrawRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}