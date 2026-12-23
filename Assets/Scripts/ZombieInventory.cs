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
    private int scrapCount, rationCount, woodCount;
    private static int restartWood;
    public int WoodCount => woodCount;
    private static int restartScrap, restartRations;
    private bool selectedRation;
    public int ScrapCount => scrapCount;
    public int RationCount => rationCount;
    private readonly int[] medicalCounts = new int[MedicalItems.Count];
    private static int[] restartMedical;
    private bool shopOpen;
    private int selectedMedical = -1;
    private bool extraBag;
    private bool armor;
    private bool specialBoots;
    private static bool restartBag, restartArmor, restartBoots;

    public bool HasExtraBag => extraBag;
    public bool HasArmor => armor;
    public bool HasSpecialBoots => specialBoots;

    public bool BuySpecialBoots()
    {
        if (specialBoots || player == null || !player.AddStaminaCapacity(50f)) return false;
        specialBoots = true;
        return true;
    }

    public bool BuyExtraBag()
    {
        if (extraBag) return false;
        extraBag = true;
        maxWeight += 20f;
        return true;
    }

    public bool BuyArmor()
    {
        if (armor || player == null || !player.AddHealthCapacity(50f)) return false;
        armor = true;
        return true;
    }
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

    public bool IsOpen => open || shopOpen;

    public int RemainsCount => remainsCount;

    public bool TryDeliverRemains(int count, int medicalType = -1, int medicalReward = 0)
    {
        if (count <= 0 || remainsCount < count) return false;
        if (medicalReward > 0)
        {
            if (medicalType < 0 || medicalType >= MedicalItems.Count || slotCount <= medicalType + 1) return false;
            float finalWeight = Weight - count * RemainsWeight + medicalReward * MedicalItems.Weights[medicalType];
            if (finalWeight > maxWeight) return false;
            medicalCounts[medicalType] += medicalReward;
        }
        remainsCount -= count;
        return true;
    }

    // ขาย Zombie Remains ทั้งหมด
    public int SellAllRemains()
    {
        int amount = remainsCount;

        if (amount <= 0)
            return 0;

        remainsCount = 0;

        return amount;
    }

    private float Weight
    {
        get
        {
            float weight = remainsCount * RemainsWeight + scrapCount + rationCount * 2f + woodCount * 2f;
            for (int i = 0; i < MedicalItems.Count; i++) weight += medicalCounts[i] * MedicalItems.Weights[i];
            return weight;
        }
    }

    public bool CanAddMedical(int type) => type >= 0 && type < MedicalItems.Count &&
        Weight + MedicalItems.Weights[type] <= maxWeight && slotCount > type + 1;

    public bool AddMedical(int type) => TryAddMedical(type, 1);

    public bool TryAddMedical(int type, int count)
    {
        if (count <= 0 || !CanAddMedical(type)) return false;
        if (Weight + (float)MedicalItems.Weights[type] * count > maxWeight) return false;
        medicalCounts[type] += count;
        return true;
    }

    // Base storage item IDs: wood, scrap, three medicines, ration, remains.
    public static readonly string[] BaseItemNames = { "Wood", "Scrap", "Bandage", "Small medkit", "Large medkit", "Field ration", "Remains" };
    public static readonly float[] BaseItemWeights = { 2f, 1f, 1f, 3f, 5f, 2f, 5f };

    public int BaseItemCount(int type)
    {
        if (type == 0) return woodCount;
        if (type == 1) return scrapCount;
        if (type >= 2 && type <= 4) return medicalCounts[type - 2];
        if (type == 5) return rationCount;
        if (type == 6) return remainsCount;
        return 0;
    }

    public bool TryAddBaseItem(int type, int count)
    {
        if (count <= 0 || type < 0 || type >= BaseItemWeights.Length ||
            Weight + BaseItemWeights[type] * count > maxWeight) return false;
        if (type == 0) { if (slotCount <= 6) return false; woodCount += count; }
        else if (type == 1) { if (slotCount <= 4) return false; scrapCount += count; }
        else if (type <= 4) { if (slotCount <= type - 1) return false; medicalCounts[type - 2] += count; }
        else if (type == 5) { if (slotCount <= 5) return false; rationCount += count; }
        else { remainsCount += count; }
        return true;
    }

    public bool TryRemoveBaseItem(int type, int count)
    {
        if (count <= 0 || BaseItemCount(type) < count) return false;
        if (type == 0) woodCount -= count;
        else if (type == 1) scrapCount -= count;
        else if (type >= 2 && type <= 4) medicalCounts[type - 2] -= count;
        else if (type == 5) rationCount -= count;
        else if (type == 6) remainsCount -= count;
        else return false;
        return true;
    }

    public bool TryAddScrap(int count)
    {
        if (count <= 0 || slotCount <= 4 || Weight + count > maxWeight) return false;
        scrapCount += count;
        return true;
    }

    public bool TryCraft(int recipe)
    {
        if (recipe < 0 || recipe >= CraftRecipes.Count) return false;
        int cost = CraftRecipes.Cost[recipe];
        int outputSlot = recipe < MedicalItems.Count ? recipe + 1 : 5;
        float outputWeight = recipe < MedicalItems.Count ? MedicalItems.Weights[recipe] : 2f;
        if (scrapCount < cost || slotCount <= outputSlot || Weight - cost + outputWeight > maxWeight) return false;
        scrapCount -= cost;
        if (recipe < MedicalItems.Count) medicalCounts[recipe]++;
        else rationCount++;
        return true;
    }

    public void SetShopOpen(bool value)
    {
        shopOpen = value;
        if (player != null) player.SetInventoryCursor(value || open);
    }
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
            if (restartBag) inventory.BuyExtraBag();
            if (restartArmor) inventory.BuyArmor();
            if (restartBoots) inventory.BuySpecialBoots();
            if (restartMedical != null)
                for (int i = 0; i < MedicalItems.Count; i++) inventory.medicalCounts[i] = restartMedical[i];
            inventory.woodCount = Mathf.Clamp(restartWood, 0, Mathf.FloorToInt((inventory.maxWeight - inventory.Weight) / 2f));
            inventory.scrapCount = Mathf.Clamp(restartScrap, 0, Mathf.FloorToInt(inventory.maxWeight - inventory.Weight));
            inventory.rationCount = Mathf.Clamp(restartRations, 0, Mathf.FloorToInt((inventory.maxWeight - inventory.Weight) / 2f));
            inventory.remainsCount = Mathf.Min(restartCount, inventory.FreeCapacity);
            if (restartIcon != null) inventory.remainsIcon = restartIcon;
            foreach (DropSnapshot drop in restartDrops)
                DroppedZombieRemains.Create(drop.ground, drop.count, drop.icon, scene);
        }
        restartScene = null;
        restartIcon = null;
        restartMedical = null;
        restartScrap = restartRations = restartWood = 0;
        restartBag = false;
        restartArmor = false;
        restartBoots = false;
        restartDrops.Clear();
    }

    public InventorySaveData CaptureSave()
    {
        var data = new InventorySaveData
        {
            remains = remainsCount,
            scrap = scrapCount,
            wood = woodCount,
            rations = rationCount,
            medical = (int[])medicalCounts.Clone(),
            extraBag = extraBag,
            armor = armor,
            boots = specialBoots
        };
        var drops = new List<WorldDropSaveData>();
        foreach (DroppedZombieRemains drop in DroppedZombieRemains.Available)
        {
            if (drop == null || drop.gameObject.scene != gameObject.scene) continue;
            drops.Add(new WorldDropSaveData
            {
                position = drop.transform.position - Vector3.up * 0.12f,
                count = drop.Count
            });
        }
        data.drops = drops.ToArray();
        return data;
    }

    // Restore into the new scene's inventory after its Awake has run.
    public void RestoreSave(InventorySaveData data)
    {
        if (data == null) return;
        if (data.extraBag) BuyExtraBag();
        if (data.armor) BuyArmor();
        if (data.boots) BuySpecialBoots();
        if (data.medical != null)
            for (int i = 0; i < Mathf.Min(MedicalItems.Count, data.medical.Length); i++)
                medicalCounts[i] = Mathf.Clamp(data.medical[i], 0, Mathf.FloorToInt((maxWeight - Weight) / MedicalItems.Weights[i]));
        woodCount = Mathf.Clamp(data.wood, 0, Mathf.FloorToInt((maxWeight - Weight) / 2f));
        scrapCount = Mathf.Clamp(data.scrap, 0, Mathf.FloorToInt(maxWeight - Weight));
        rationCount = Mathf.Clamp(data.rations, 0, Mathf.FloorToInt((maxWeight - Weight) / 2f));
        remainsCount = Mathf.Clamp(data.remains, 0, FreeCapacity);
        if (data.drops == null) return;
        foreach (WorldDropSaveData drop in data.drops)
        {
            if (drop == null || drop.count <= 0 || !GameSaveController.IsFinite(drop.position)) continue;
            DroppedZombieRemains.Create(drop.position, drop.count, defaultCorpseIcon, gameObject.scene);
        }
    }

    public void PreserveForRestart()
    {
        restartScene = gameObject.scene.path;
        restartCount = remainsCount;
        restartScrap = scrapCount;
        restartWood = woodCount;
        restartRations = rationCount;
        restartMedical = (int[])medicalCounts.Clone();
        restartBag = extraBag;
        restartArmor = armor;
        restartBoots = specialBoots;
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
        if (shopOpen) return;
        if (Input.GetKeyDown(KeyCode.B) || (open && Input.GetKeyDown(KeyCode.Escape)))
        {
            open = !open;
            dropMenu = false;
            selectedMedical = -1;
            selectedRation = false;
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
        if (!Input.GetKeyDown(KeyCode.F) || (nearbyCorpse == null && nearbyDrop == null) ||
            BuildingExploration.HasSearchFocus(player) || LootBoxPopulation.HasNearbyPickup(player) || !PickupInput.TryConsume()) return;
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

    public bool HasNearbyRemains()
    {
        float range = collectRange * collectRange;
        foreach (var corpse in ZombieCorpseLoot.Available)
            if (corpse != null && !corpse.Collected && corpse.gameObject.scene == gameObject.scene &&
                (corpse.InteractionPosition - transform.position).sqrMagnitude <= range) return true;
        foreach (var drop in DroppedZombieRemains.Available)
            if (drop != null && drop.gameObject.scene == gameObject.scene &&
                (drop.transform.position - transform.position).sqrMagnitude <= range) return true;
        return false;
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
                nearbyCorpse != null ? "F  |  Collect zombie remains" :
                nearbyDrop != null ? "F  |  Collect remains x" + nearbyDrop.Count : null;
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
            else if (i >= 1 && i <= MedicalItems.Count && medicalCounts[i - 1] > 0)
            {
                int type = i - 1;
                MedicalItems.DrawIcon(new Rect(slot.center.x - 19f, slot.y + 5f, 38f, 38f), type);
                GUI.Label(new Rect(slot.x, slot.y + slot.height - 25f, slot.width, 24f),
                    MedicalItems.Names[type] + "\n x" + medicalCounts[type], itemLabel);
                Event click = Event.current;
                if (selectedMedical < 0 && click.type == EventType.MouseDown && click.button == 0 && slot.Contains(click.mousePosition))
                {
                    selectedMedical = type;
                    selectedRation = false;
                    dropMenu = false;
                    click.Use();
                }
            }
            else if ((i == 4 && scrapCount > 0) || (i == 5 && rationCount > 0) || (i == 6 && woodCount > 0))
            {
                bool ration = i == 5;
                GUI.Label(new Rect(slot.x, slot.y + 3f, slot.width, slot.height - 21f),
                    i == 6 ? "WOOD" : ration ? "RATION" : "SCRAP", label);
                GUI.Label(new Rect(slot.x, slot.y + slot.height - 19f, slot.width, 17f),
                    "x" + (i == 6 ? woodCount : ration ? rationCount : scrapCount), itemLabel);
                Event click = Event.current;
                if (ration && click.type == EventType.MouseDown && click.button == 0 && slot.Contains(click.mousePosition))
                {
                    selectedRation = true;
                    selectedMedical = -1;
                    dropMenu = false;
                    click.Use();
                }
            }
            else GUI.Label(slot, "+", label);
        }
        GUI.Label(new Rect(panel.x, panel.y + height - 32f, width, 25f), "RMB: Drop  |  B: Close", label);
        if (selectedMedical >= 0 && medicalCounts[selectedMedical] > 0)
        {
            Rect confirm = new Rect(Screen.width * 0.5f - 140f, Screen.height * 0.5f - 55f, 280f, 110f);
            DrawRect(confirm, new Color(0.06f, 0.085f, 0.09f, 1f));
            GUI.Label(new Rect(confirm.x, confirm.y + 8f, confirm.width, 28f),
                "Use " + MedicalItems.Names[selectedMedical] + "?", label);
            if (GUI.Button(new Rect(confirm.x + 12f, confirm.y + 55f, 120f, 36f), "Use"))
            {
                if (player.TryHeal(MaxHeal(selectedMedical)))
                {
                    medicalCounts[selectedMedical]--;
                    selectedMedical = -1;
                }
                else { Notify("Health is full"); selectedMedical = -1; }
            }
            if (GUI.Button(new Rect(confirm.x + 148f, confirm.y + 55f, 120f, 36f), "Cancel")) selectedMedical = -1;
        }
        if (selectedRation && rationCount > 0)
        {
            Rect confirm = new Rect(Screen.width * 0.5f - 140f, Screen.height * 0.5f - 55f, 280f, 110f);
            DrawRect(confirm, new Color(0.06f, 0.085f, 0.09f, 1f));
            GUI.Label(new Rect(confirm.x, confirm.y + 8f, confirm.width, 28f), "Use field ration?", label);
            if (GUI.Button(new Rect(confirm.x + 12f, confirm.y + 55f, 120f, 36f), "Use"))
            {
                if (player.TryRecoverStamina(35f)) rationCount--;
                else Notify("Stamina is full");
                selectedRation = false;
            }
            if (GUI.Button(new Rect(confirm.x + 148f, confirm.y + 55f, 120f, 36f), "Cancel")) selectedRation = false;
        }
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

    private float MaxHeal(int type) => player.MaxHealth * MedicalItems.HealFraction[type];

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