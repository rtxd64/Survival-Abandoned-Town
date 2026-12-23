using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Buys zombie remains at the Buygun merchant.</summary>
public sealed class MerchantSell : MonoBehaviour
{
    [Header("Sell Settings")]
    [Min(1)] public int pricePerRemains = 100;
    [SerializeField, Min(0.5f)] private float interactionRange = 2.5f;

    private SurvivalPlayerController player;
    private ZombieInventory inventory;
    private PlayerMoney money;
    private Collider[] merchantColliders;
    private Renderer[] merchantRenderers;
    private bool inRange;
    private float nextResolve;
    private float messageUntil;
    private string message;
    private GUIStyle promptStyle;
    private GUIStyle shopLabel;
    private bool shopOpen;
    private bool suppliesShop;
    private const float RestockSeconds = 300f;
    private static readonly float[] nextMedicalStockTime = new float[MedicalItems.Count];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= SetupMerchant;
        SceneManager.sceneLoaded += SetupMerchant;
    }

    private static void SetupMerchant(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "Buygun") continue;
            if (root.GetComponent<MerchantSell>() == null) root.AddComponent<MerchantSell>();
        }
    }

    private void Awake()
    {
        merchantColliders = GetComponentsInChildren<Collider>();
        merchantRenderers = GetComponentsInChildren<Renderer>();
    }

    private void Start()
    {
        ShopRobot.Create(transform);
    }

    private void ResolvePlayer()
    {
        if (Time.unscaledTime < nextResolve) return;
        nextResolve = Time.unscaledTime + 1f;
        foreach (SurvivalPlayerController candidate in FindObjectsByType<SurvivalPlayerController>(FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene != gameObject.scene) continue;
            player = candidate;
            inventory = player.GetComponent<ZombieInventory>();
            money = player.GetComponent<PlayerMoney>();
            if (money == null) money = player.gameObject.AddComponent<PlayerMoney>();
            break;
        }
    }

    private bool IsNearPlayer()
    {
        Vector3 point = player.transform.position + Vector3.up * 0.9f;
        float distance = float.PositiveInfinity;
        foreach (Collider collider in merchantColliders)
            if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy)
                distance = Mathf.Min(distance, Vector3.Distance(point, collider.ClosestPoint(point)));
        if (float.IsPositiveInfinity(distance))
        {
            foreach (Renderer renderer in merchantRenderers)
                if (renderer != null)
                    distance = Mathf.Min(distance, Vector3.Distance(point, renderer.bounds.ClosestPoint(point)));
        }
        if (float.IsPositiveInfinity(distance)) distance = Vector3.Distance(point, transform.position);
        return distance <= interactionRange;
    }

    private void Update()
    {
        if (player == null || inventory == null || money == null) ResolvePlayer();
        inRange = player != null && !player.IsDead && !player.IsDrivingVehicle &&
            !player.IsRidingBicycle && !player.IsRidingMotorcycle && inventory != null && money != null && IsNearPlayer();
        if (shopOpen)
        {
            if (!inRange || Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.Escape)) CloseShop();
            return;
        }
        if (!inRange || inventory.IsOpen) return;
        if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.T))
        {
            suppliesShop = Input.GetKeyDown(KeyCode.T);
            shopOpen = true;
            inventory.SetShopOpen(true);
            return;
        }
        if (Input.GetKeyDown(KeyCode.E)) SellRemains();
    }

    private void CloseShop()
    {
        shopOpen = false;
        suppliesShop = false;
        if (inventory != null) inventory.SetShopOpen(false);
    }

    private void OnDisable()
    {
        if (shopOpen) CloseShop();
    }

    private void BuyMedical(int type)
    {
        if (!shopOpen || !inRange || inventory == null || money == null ||
            Time.realtimeSinceStartup < nextMedicalStockTime[type]) return;
        if (money.currentMoney < MedicalItems.Prices[type]) { Notify("Not enough coins"); return; }
        if (!inventory.AddMedical(type)) { Notify("Inventory full"); return; }
        money.currentMoney -= MedicalItems.Prices[type];
        nextMedicalStockTime[type] = Time.realtimeSinceStartup + RestockSeconds;
        Notify("Purchased " + MedicalItems.Names[type]);
    }

    private void BuySupply(bool armor)
    {
        if (!shopOpen || !suppliesShop || !inRange || inventory == null || money == null) return;
        int price = armor ? 3000 : 1000;
        if (armor ? inventory.HasArmor : inventory.HasExtraBag) { Notify("Already owned"); return; }
        if (money.currentMoney < price) { Notify("Not enough coins"); return; }
        bool purchased = armor ? inventory.BuyArmor() : inventory.BuyExtraBag();
        if (!purchased) return;
        money.currentMoney -= price;
        Notify(armor ? "Armor purchased" : "Extra bag purchased");
    }

    private void BuyBoots()
    {
        if (!shopOpen || !suppliesShop || !inRange || inventory == null || money == null) return;
        if (inventory.HasSpecialBoots) { Notify("Already owned"); return; }
        if (money.currentMoney < 2000) { Notify("Not enough coins"); return; }
        if (!inventory.BuySpecialBoots()) return;
        money.currentMoney -= 2000;
        Notify("Special leather boots purchased");
    }

    private void SellRemains()
    {
        int count = inventory.RemainsCount;
        long total = (long)count * pricePerRemains;
        if (count <= 0) { Notify("No remains to sell"); return; }
        if (total <= 0 || total > int.MaxValue || !money.TryAddMoney((int)total))
        {
            Notify("Sale unavailable");
            return;
        }
        inventory.SellAllRemains();
        Notify("Sold x" + count + "  |  +" + total + " coins");
    }

    private void Notify(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    private void OnGUI()
    {
        if (player == null || player.IsDead || inventory == null) return;
        if (shopOpen)
        {
            if (suppliesShop) DrawSupplies();
            else DrawShop();
            return;
        }
        if (inventory.IsOpen) return;
        bool showMessage = Time.unscaledTime < messageUntil;
        if (!inRange && !showMessage) return;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        string text = showMessage ? message : "E: Sell  |  R: Medicine  |  T: Supplies";
        GUI.Box(new Rect(Screen.width * 0.5f - 160f, Screen.height - 150f, 320f, 32f), text, promptStyle);
    }

    private void DrawShop()
    {
        if (shopLabel == null)
        {
            shopLabel = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            shopLabel.normal.textColor = Color.white;
        }
        float width = Mathf.Min(430f, Screen.width - 20f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - 300f) * 0.5f, width, 300f);
        Color previous = GUI.color;
        GUI.color = new Color(0.04f, 0.06f, 0.07f, 0.98f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(new Rect(panel.x, panel.y + 8f, width, 28f), "MEDICAL SHOP   |   " + money.currentMoney + " coins", shopLabel);
        GUI.Label(new Rect(panel.x, panel.y + 38f, width, 24f), "One of each  |  Restock: 5 min", shopLabel);
        for (int i = 0; i < MedicalItems.Count; i++)
        {
            float remaining = Mathf.Max(0f, nextMedicalStockTime[i] - Time.realtimeSinceStartup);
            float y = panel.y + 70f + i * 58f;
            MedicalItems.DrawIcon(new Rect(panel.x + 12f, y, 44f, 44f), i);
            GUI.Label(new Rect(panel.x + 58f, y, width - 178f, 44f), MedicalItems.Names[i] + "\n" +
                Mathf.RoundToInt(MedicalItems.HealFraction[i] * 100f) + "% HP  |  " + MedicalItems.Weights[i] + " wt", shopLabel);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && remaining <= 0f;
            string button = remaining > 0f ? Mathf.CeilToInt(remaining / 60f) + " min" : MedicalItems.Prices[i] + " coins";
            if (GUI.Button(new Rect(panel.x + width - 110f, y + 5f, 98f, 34f), button)) BuyMedical(i);
            GUI.enabled = enabled;
        }
        string footer = Time.unscaledTime < messageUntil ? message : "R / Esc to close";
        GUI.Label(new Rect(panel.x + 5f, panel.y + 248f, width - 10f, 24f), footer, shopLabel);
        if (GUI.Button(new Rect(panel.center.x - 50f, panel.y + 272f, 100f, 24f), "Close")) CloseShop();
    }

    private void DrawSupplies()
    {
        if (shopLabel == null)
        {
            shopLabel = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            shopLabel.normal.textColor = Color.white;
        }
        float width = Mathf.Min(470f, Screen.width - 20f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - 285f) * 0.5f, width, 285f);
        Color previous = GUI.color;
        GUI.color = new Color(0.04f, 0.06f, 0.07f, 0.98f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(new Rect(panel.x, panel.y + 8f, width, 28f), "SUPPLIES   |   " + money.currentMoney + " coins", shopLabel);
        string[] names = { "Extra bag", "Special leather boots", "Armor" };
        string[] details = { "+20 capacity", "+50 maximum stamina", "+50 maximum health" };
        int[] prices = { 1000, 2000, 3000 };
        bool[] owned = { inventory.HasExtraBag, inventory.HasSpecialBoots, inventory.HasArmor };
        for (int i = 0; i < 3; i++)
        {
            float y = panel.y + 43f + i * 58f;
            SupplyIcons.Draw(new Rect(panel.x + 12f, y + 3f, 48f, 48f), i);
            GUI.Label(new Rect(panel.x + 64f, y, width - 184f, 50f), names[i] + "\n" + details[i], shopLabel);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !owned[i];
            bool clicked = GUI.Button(new Rect(panel.x + width - 115f, y + 8f, 105f, 34f),
                owned[i] ? "Owned" : prices[i] + " coins");
            GUI.enabled = enabled;
            if (clicked)
            {
                if (i == 0) BuySupply(false);
                else if (i == 1) BuyBoots();
                else BuySupply(true);
            }
        }
        GUI.Label(new Rect(panel.x, panel.y + 208f, width, 28f),
            Time.unscaledTime < messageUntil ? message : "T / Esc to close", shopLabel);
        if (GUI.Button(new Rect(panel.center.x - 50f, panel.y + 245f, 100f, 30f), "Close")) CloseShop();
    }
}
