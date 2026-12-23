using UnityEngine;

/// <summary>Interaction menu for the robot behind the shop counter.</summary>
public sealed class MissionGiver : MonoBehaviour
{
    [SerializeField, Min(1f)] private float interactionRange = 3.5f;
    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private PlayerMoney money;
    private NpcMissionProgress progress;
    private bool open;
    private float nextSearch;
    private float messageUntil;
    private string message;
    private GUIStyle panelStyle, textStyle, titleStyle;

    private void Update()
    {
        if (player == null && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1f;
            foreach (var candidate in FindObjectsByType<SurvivalPlayerController>(FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                player = candidate;
                inventory = player.GetComponent<ZombieInventory>();
                money = player.GetComponent<PlayerMoney>();
                progress = player.GetComponent<NpcMissionProgress>();
                break;
            }
        }
        if (player == null) return;
        if (inventory == null) inventory = player.GetComponent<ZombieInventory>();
        if (money == null) money = player.GetComponent<PlayerMoney>();
        if (progress == null) progress = player.GetComponent<NpcMissionProgress>();
        bool near = IsNear();
        if (open)
        {
            if (!near || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.N)) Close();
            return;
        }
        if (near && inventory != null && !inventory.IsOpen && progress != null && money != null &&
            Input.GetKeyDown(KeyCode.N))
        {
            open = true;
            inventory.SetShopOpen(true);
        }
    }

    private bool IsNear() => player != null && !player.IsDead && !player.IsDrivingVehicle &&
        !player.IsRidingBicycle && !player.IsRidingMotorcycle &&
        Vector3.Distance(player.transform.position, transform.position) <= interactionRange;

    private void Close()
    {
        open = false;
        if (inventory != null) inventory.SetShopOpen(false);
    }

    private void OnDisable()
    {
        if (open) Close();
    }

    private void Notify(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    private void OnGUI()
    {
        if (player == null || player.IsDead || progress == null) return;
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            textStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(textStyle) { fontSize = 20, fontStyle = FontStyle.Bold };
            panelStyle = new GUIStyle(GUI.skin.box);
        }
        if (!open)
        {
            if (IsNear() && inventory != null && !inventory.IsOpen)
                GUI.Box(new Rect(Screen.width * 0.5f - 110f, Screen.height - 188f, 220f, 30f),
                    "N  |  NPC missions");
            return;
        }
        int depth = GUI.depth;
        GUI.depth = -120;
        float width = Mathf.Min(440f, Screen.width - 24f);
        float height = 324f;
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.Box(panel, "", panelStyle);
        GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, width - 36f, 30f), "Robot missions", titleStyle);
        GUI.Label(new Rect(panel.x + 18f, panel.y + 43f, width - 36f, 24f), "Deliver zombie remains to claim rewards.", textStyle);
        for (int i = 0; i < NpcMissionProgress.Missions.Length; i++)
        {
            var mission = NpcMissionProgress.Missions[i];
            int state = progress.State(i);
            float y = panel.y + 76f + i * 94f;
            GUI.Label(new Rect(panel.x + 18f, y, width - 36f, 24f), mission.title, textStyle);
            string reward = mission.coins > 0 ? mission.coins + " coins" : mission.bandages + " bandages";
            GUI.Label(new Rect(panel.x + 18f, y + 25f, width - 145f, 44f),
                "Remains: " + (state == 0 ? mission.requiredRemains.ToString() :
                    Mathf.Min(inventory.RemainsCount, mission.requiredRemains) + "/" + mission.requiredRemains) +
                "\nReward: " + reward, textStyle);
            Rect button = new Rect(panel.xMax - 120f, y + 25f, 102f, 32f);
            if (state == 2) GUI.Label(button, "Completed", textStyle);
            else if (GUI.Button(button, state == 0 ? "Accept" : "Deliver"))
            {
                if (state == 0) { progress.Accept(i); Notify("Mission accepted"); }
                else Notify(progress.Complete(i, inventory, money) ? "Reward received" :
                    "Need more remains or inventory space");
            }
        }
        GUI.Label(new Rect(panel.x + 18f, panel.y + 267f, width - 36f, 24f),
            Time.unscaledTime < messageUntil ? message : "N / Esc to close", textStyle);
        if (GUI.Button(new Rect(panel.xMax - 100f, panel.yMax - 34f, 82f, 25f), "Close")) Close();
        GUI.depth = depth;
    }
}
