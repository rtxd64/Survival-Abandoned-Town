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
        if (!inRange || inventory.IsOpen) return;
        if (Input.GetKeyDown(KeyCode.E)) SellRemains();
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
        if (player == null || player.IsDead || inventory == null || inventory.IsOpen) return;
        bool showMessage = Time.unscaledTime < messageUntil;
        if (!inRange && !showMessage) return;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        string text = showMessage ? message : "E  |  Sell remains (" + pricePerRemains + " coins each)";
        GUI.Box(new Rect(Screen.width * 0.5f - 145f, Screen.height - 150f, 290f, 32f), text, promptStyle);
        if (money != null)
            GUI.Label(new Rect(Screen.width * 0.5f - 145f, Screen.height - 180f, 290f, 25f),
                "Coins: " + money.currentMoney, promptStyle);
    }
}
