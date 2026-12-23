using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Compact survival status bars for the third-person HUD.</summary>
public sealed class SurvivalHUD : MonoBehaviour
{
    private SurvivalPlayerController player;
    private PlayerMoney money;
    private GUIStyle titleStyle;
    private GUIStyle valueStyle;
    private GUIStyle deathStyle;
    private GUIStyle restartStyle;
    private Texture2D dangerVignette;

    private void Awake()
    {
        player = GetComponent<SurvivalPlayerController>();
        money = GetComponent<PlayerMoney>();
        if (money == null) money = gameObject.AddComponent<PlayerMoney>();
        dangerVignette = CreateDangerVignette();
    }

    private void OnDestroy()
    {
        if (dangerVignette != null) Destroy(dangerVignette);
    }

    private void OnGUI()
    {
        if (player == null) return;
        EnsureStyles();
        DrawScreenFeedback();
        float scale = Mathf.Clamp(Screen.width / 1440f, 0.8f, 1.2f);
        float x = 22f * scale;
        float y = 22f * scale;
        float width = 278f * scale;
        float height = 104f * scale;
        DrawPanel(new Rect(x, y, width, height), new Color(0.035f, 0.05f, 0.055f, 0.82f));
        GUI.Label(new Rect(x + 14 * scale, y + 7 * scale, width - 28 * scale, 24 * scale), "SURVIVOR STATUS", titleStyle);
        DrawBar(x + 14 * scale, y + 37 * scale, width - 28 * scale, 17 * scale,
                "HEALTH", player.CurrentHealth / player.MaxHealth, new Color(0.72f, 0.16f, 0.13f),
                player.CurrentHealth, player.MaxHealth, scale);
        DrawBar(x + 14 * scale, y + 68 * scale, width - 28 * scale, 17 * scale,
                "STAMINA", player.CurrentStamina / player.MaxStamina, new Color(0.78f, 0.65f, 0.24f),
                player.CurrentStamina, player.MaxStamina, scale);
        if (money != null)
        {
            Rect coins = new Rect(x, y + height + 7f * scale, width, 32f * scale);
            DrawPanel(coins, new Color(0.035f, 0.05f, 0.055f, 0.82f));
            GUI.Label(new Rect(coins.x + 14f * scale, coins.y, width - 28f * scale, coins.height),
                "COINS   " + money.currentMoney.ToString("N0"), titleStyle);
        }
        if (!player.IsDead)
        {
            Rect bagHint = new Rect(x, y + height + 46f * scale, width, 26f * scale);
            DrawPanel(bagHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(bagHint.x + 14f * scale, bagHint.y, width - 28f * scale, bagHint.height),
                "B  |  OPEN INVENTORY", titleStyle);
            Rect saveHint = new Rect(x, bagHint.yMax + 4f * scale, width, 26f * scale);
            DrawPanel(saveHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(saveHint.x + 14f * scale, saveHint.y, width - 28f * scale, saveHint.height),
                "F5  |  SAVE     F9  |  LOAD", titleStyle);
            Rect craftHint = new Rect(x, saveHint.yMax + 4f * scale, width, 26f * scale);
            DrawPanel(craftHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(craftHint.x + 14f * scale, craftHint.y, width - 28f * scale, craftHint.height),
                "V  |  CRAFTING", titleStyle);
            Rect audioHint = new Rect(x, craftHint.yMax + 4f * scale, width, 26f * scale);
            DrawPanel(audioHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(audioHint.x + 14f * scale, audioHint.y, width - 28f * scale, audioHint.height),
                CraftingController.Muted ? "P  |  UNMUTE SOUND" : "P  |  MUTE SOUND", titleStyle);
            Rect mapHint = new Rect(x, audioHint.yMax + 4f * scale, width, 26f * scale);
            DrawPanel(mapHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(mapHint.x + 14f * scale, mapHint.y, width - 28f * scale, mapHint.height),
                "M  |  WORLD MAP", titleStyle);
            Rect baseHint = new Rect(x, mapHint.yMax + 4f * scale, width, 26f * scale);
            DrawPanel(baseHint, new Color(0.035f, 0.05f, 0.055f, 0.72f));
            GUI.Label(new Rect(baseHint.x + 14f * scale, baseHint.y, width - 28f * scale, baseHint.height),
                "G  |  BUILD BASE", titleStyle);
        }
        if (!player.IsDead)
        {
            float hintWidth = 226f * scale;
            float hintHeight = 72f * scale;
            Rect hint = new Rect(Screen.width - hintWidth - 22f * scale,
                                 (Screen.height - hintHeight) * 0.5f, hintWidth, hintHeight);
            DrawPanel(hint, new Color(0.035f, 0.05f, 0.055f, 0.82f));
            GUI.Label(new Rect(hint.x + 8f * scale, hint.y + 7f * scale, hint.width - 16f * scale, 25f * scale),
                player.KnifeDrawn ? "HELD ITEM: KNIFE" : "HELD ITEM: NONE", titleStyle);
            GUI.Label(new Rect(hint.x + 8f * scale, hint.y + 34f * scale, hint.width - 16f * scale, 28f * scale),
                player.KnifeDrawn ? "LMB: ATTACK  |  1: HOLSTER" : "1: DRAW KNIFE", valueStyle);
        }
        if (player.IsDead)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.68f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 70 * scale), "YOU HAVE FALLEN", deathStyle);
            GUI.Label(new Rect(0, Screen.height * 0.4f + 55 * scale, Screen.width, 35 * scale), "Restart the scene to try again", valueStyle);
            float buttonWidth = 220f * scale;
            float buttonHeight = 42f * scale;
            Rect restartRect = new Rect((Screen.width - buttonWidth) * 0.5f,
                Screen.height * 0.4f + 100f * scale, buttonWidth, buttonHeight);
            if (GUI.Button(restartRect, "RESTART", restartStyle))
            {
                if (player.TryGetComponent<ZombieInventory>(out var inventory)) inventory.PreserveForRestart();
                if (player.TryGetComponent<PlayerMoney>(out var money)) money.PreserveForRestart();
                if (player.TryGetComponent<NpcMissionProgress>(out var missions)) missions.PreserveForRestart();
                if (player.TryGetComponent<BaseBuildingController>(out var building)) building.PreserveForRestart();
                if (BuildingExploration.Instance != null) BuildingExploration.Instance.PreserveForRestart();
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            var saves = player.GetComponent<GameSaveController>();
            if (saves != null && saves.HasSave &&
                GUI.Button(new Rect(restartRect.x, restartRect.yMax + 10f * scale, buttonWidth, buttonHeight),
                    "LOAD SAVE", restartStyle))
                saves.LoadGame();
        }
    }

    private void DrawScreenFeedback()
    {
        if (player.IsDead) return;
        float hit = player.DamageFlash01;
        float healthRatio = player.CurrentHealth / player.MaxHealth;
        float danger = healthRatio < 0.2f
            ? Mathf.Lerp(0.20f, 0.34f, (Mathf.Sin(Time.unscaledTime * 4f) + 1f) * 0.5f)
            : 0f;
        if (hit > 0f)
        {
            DrawPanel(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.76f, 0.015f, 0.01f, 0.08f * hit));
            danger = Mathf.Max(danger, 0.42f * hit);
        }
        if (danger > 0f && dangerVignette != null)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, danger);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dangerVignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }
    }

    private static Texture2D CreateDangerVignette()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Low Health Red Vignette";
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (size - 1f);
                float v = y / (size - 1f);
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float strength = 1f - Mathf.SmoothStep(0.005f, 0.18f, edge);
                float alpha = Mathf.Pow(strength, 2f) * 0.70f;
                pixels[y * size + x] = new Color(0.72f, 0.012f, 0.008f, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
    private void DrawBar(float x, float y, float width, float height, string label, float ratio,
                         Color fill, float current, float max, float scale)
    {
        GUI.Label(new Rect(x, y - 2 * scale, 75 * scale, height + 4 * scale), label, valueStyle);
        float bx = x + 77 * scale;
        float bw = width - 77 * scale;
        DrawPanel(new Rect(bx, y, bw, height), new Color(0.13f, 0.15f, 0.15f, 1f));
        DrawPanel(new Rect(bx + 2 * scale, y + 2 * scale, Mathf.Max(0f, (bw - 4 * scale) * Mathf.Clamp01(ratio)), height - 4 * scale), fill);
        GUI.Label(new Rect(bx, y - 1 * scale, bw, height + 2 * scale),
                  Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max), valueStyle);
    }

    private static void DrawPanel(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        titleStyle.normal.textColor = new Color(0.9f, 0.9f, 0.83f);
        valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        valueStyle.normal.textColor = Color.white;
        deathStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        deathStyle.normal.textColor = new Color(0.88f, 0.2f, 0.14f);
        restartStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        restartStyle.normal.textColor = Color.white;
    }
}
