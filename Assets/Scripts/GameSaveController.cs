using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class InventorySaveData
{
    public int remains;
    public int[] medical;
    public bool extraBag;
    public bool armor;
    public bool boots;
    public int scrap;
    public int rations;
    public int wood;
    public WorldDropSaveData[] drops;
}

[Serializable]
public sealed class WorldDropSaveData
{
    public Vector3 position;
    public int count;
}

[Serializable]
public sealed class SurvivalSaveData
{
    public int version = 1;
    public string scenePath;
    public Vector3 position;
    public Quaternion rotation;
    public float health;
    public float stamina;
    public int money;
    public InventorySaveData inventory;
    public int[] missions;
    public bool hasWorldTime;
    public float worldHour;
    public LootBoxSaveData[] lootBoxes;
    public BaseBuildingSaveData building;
    public ExplorationSaveData exploration;
}

/// <summary>One local save slot. Loading reloads the scene before restoring the player.</summary>
[RequireComponent(typeof(SurvivalPlayerController))]
public sealed class GameSaveController : MonoBehaviour
{
    private static SurvivalSaveData pending;
    private static bool loading;
    public static LootBoxSaveData[] PendingLootBoxes => pending?.lootBoxes;
    public static ExplorationSaveData PendingExploration => pending?.exploration;
    private SurvivalPlayerController player;
    private string message;
    private float messageUntil;
    private string SavePath => Path.Combine(Application.persistentDataPath, "survival-save.json");
    public bool HasSave => File.Exists(SavePath);

    private void Awake() => player = GetComponent<SurvivalPlayerController>();

    private void Start()
    {
        if (pending == null || pending.scenePath != gameObject.scene.path) return;
        SurvivalSaveData data = pending;
        pending = null;
        loading = false;
        var inventory = GetComponent<ZombieInventory>();
        if (inventory == null) inventory = gameObject.AddComponent<ZombieInventory>();
        var money = GetComponent<PlayerMoney>();
        if (money == null) money = gameObject.AddComponent<PlayerMoney>();
        inventory.RestoreSave(data.inventory);
        var building = GetComponent<BaseBuildingController>();
        if (building != null) building.Restore(data.building);
        var missions = GetComponent<NpcMissionProgress>();
        if (missions != null) missions.Restore(data.missions);
        var cycle = GetComponent<DayNightCycle>();
        if (cycle != null && data.hasWorldTime) cycle.SetHour(data.worldHour);
        money.currentMoney = Mathf.Max(0, data.money);
        player.RestoreSavedPlayer(data.position, data.rotation, data.health, data.stamina);
        Time.timeScale = 1f;
        Notify("Game loaded");
    }

    private void Update()
    {
        if (loading) return;
        if (Input.GetKeyDown(KeyCode.F5)) SaveGame();
        if (Input.GetKeyDown(KeyCode.F9)) LoadGame();
    }

    public void SaveGame()
    {
        if (loading || player == null) return;
        if (player.IsDead || player.IsRidingBicycle || player.IsRidingMotorcycle || player.IsDrivingVehicle)
        {
            Notify("Save on foot while alive");
            return;
        }
        var inventory = GetComponent<ZombieInventory>();
        if (inventory != null && inventory.IsOpen)
        {
            Notify("Close the inventory or shop first");
            return;
        }
        if (SceneUtility.GetBuildIndexByScenePath(gameObject.scene.path) < 0)
        {
            Notify("Scene is not in Build Settings");
            return;
        }
        var money = GetComponent<PlayerMoney>();
        var cycle = GetComponent<DayNightCycle>();
        var crates = FindFirstObjectByType<LootBoxPopulation>();
        var data = new SurvivalSaveData
        {
            scenePath = gameObject.scene.path,
            position = transform.position,
            rotation = transform.rotation,
            health = player.CurrentHealth,
            stamina = player.CurrentStamina,
            money = money != null ? money.currentMoney : 0,
            missions = GetComponent<NpcMissionProgress>()?.Capture(),
            lootBoxes = crates != null ? crates.Capture() : null,
            building = GetComponent<BaseBuildingController>()?.Capture(),
            exploration = BuildingExploration.Instance != null ? BuildingExploration.Instance.Capture() : null,
            hasWorldTime = cycle != null,
            worldHour = cycle != null ? cycle.Hour : 8f,
            inventory = inventory != null ? inventory.CaptureSave() : new InventorySaveData()
        };
        try
        {
            string temp = SavePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(SavePath)) File.Replace(temp, SavePath, null);
            else File.Move(temp, SavePath);
            Notify("Game saved");
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        {
            Debug.LogWarning("Save failed: " + e.Message);
            Notify("Save failed");
        }
    }

    public void LoadGame()
    {
        if (loading) return;
        if (!HasSave) { Notify("No save found"); return; }
        try
        {
            var data = JsonUtility.FromJson<SurvivalSaveData>(File.ReadAllText(SavePath));
            if (data == null || data.version != 1 || string.IsNullOrEmpty(data.scenePath) ||
                !IsFinite(data.position) || !IsFinite(data.health) || !IsFinite(data.stamina) ||
                data.health <= 0f || !IsFinite(data.rotation.x) || !IsFinite(data.rotation.y) ||
                !IsFinite(data.rotation.z) || !IsFinite(data.rotation.w))
                throw new InvalidDataException("Invalid save data.");
            float rotationLength = data.rotation.x * data.rotation.x + data.rotation.y * data.rotation.y +
                data.rotation.z * data.rotation.z + data.rotation.w * data.rotation.w;
            if (rotationLength < 0.01f || !IsFinite(rotationLength))
                throw new InvalidDataException("Invalid rotation.");
            int index = SceneUtility.GetBuildIndexByScenePath(data.scenePath);
            if (index < 0) { Notify("Saved scene is not in Build Settings"); return; }
            pending = data;
            loading = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(index);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        {
            pending = null;
            loading = false;
            Debug.LogWarning("Load failed: " + e.Message);
            Notify("Load failed");
        }
    }

    public static bool IsFinite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private void Notify(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 3f;
    }

    private void OnGUI()
    {
        if (Time.unscaledTime >= messageUntil || string.IsNullOrEmpty(message)) return;
        int oldDepth = GUI.depth;
        GUI.depth = -200;
        GUI.Box(new Rect(16f, 190f, 265f, 32f), message);
        GUI.depth = oldDepth;
    }
}
