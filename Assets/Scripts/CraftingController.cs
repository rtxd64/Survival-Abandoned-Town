using UnityEngine;

/// <summary>Global audio toggle and the player's scrap crafting menu.</summary>
public sealed class CraftingController : MonoBehaviour
{
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private bool open;
    private string message;
    private float messageUntil;
    private GUIStyle textStyle, titleStyle;
    public static bool Muted { get; private set; }
    private static float previousVolume = 1f;

    private void Awake()
    {
        player = GetComponent<SurvivalPlayerController>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.P))
        {
            if (!Muted && AudioListener.volume > 0f) previousVolume = AudioListener.volume;
            Muted = !Muted;
            AudioListener.volume = Muted ? 0f : previousVolume;
        }
        if (inventory == null) inventory = GetComponent<ZombieInventory>();
        if (open)
        {
            if (player.IsDead || Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.Escape)) Close();
            return;
        }
        if (inventory == null || inventory.IsOpen || player.IsDead || player.IsDrivingVehicle ||
            player.IsRidingBicycle || player.IsRidingMotorcycle) return;
        if (Input.GetKeyDown(KeyCode.V))
        {
            open = true;
            inventory.SetShopOpen(true);
        }
    }

    private void Close()
    {
        open = false;
        if (inventory != null) inventory.SetShopOpen(false);
    }

    private void OnDisable()
    {
        if (open) Close();
    }

    private void OnGUI()
    {
        if (!open || inventory == null) return;
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            textStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(textStyle) { fontSize = 21, fontStyle = FontStyle.Bold };
        }
        int depth = GUI.depth;
        GUI.depth = -130;
        float width = Mathf.Min(430f, Screen.width - 20f);
        Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - 340f) / 2f, width, 340f);
        GUI.Box(panel, "");
        GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, width - 36f, 30f),
            "Crafting  |  Scrap: " + inventory.ScrapCount, titleStyle);
        for (int i = 0; i < CraftRecipes.Count; i++)
        {
            float y = panel.y + 55f + i * 53f;
            GUI.Label(new Rect(panel.x + 18f, y, width - 135f, 24f), CraftRecipes.Names[i], textStyle);
            GUI.Label(new Rect(panel.x + 18f, y + 22f, width - 135f, 22f), CraftRecipes.Cost[i] + " scrap", textStyle);
            bool enabled = GUI.enabled;
            GUI.enabled = inventory.ScrapCount >= CraftRecipes.Cost[i];
            if (GUI.Button(new Rect(panel.xMax - 105f, y + 5f, 87f, 32f), "Craft"))
            {
                bool made = inventory.TryCraft(i);
                message = made ? "Crafted " + CraftRecipes.Names[i] : "Not enough space";
                messageUntil = Time.unscaledTime + 2.5f;
            }
            GUI.enabled = enabled;
        }
        GUI.Label(new Rect(panel.x + 18f, panel.y + 273f, width - 36f, 25f),
            Time.unscaledTime < messageUntil ? message : "V / Esc  |  Close", textStyle);
        if (GUI.Button(new Rect(panel.xMax - 100f, panel.yMax - 34f, 82f, 25f), "Close")) Close();
        GUI.depth = depth;
    }
}
