using UnityEngine;

/// <summary>Temporary-friendly demonstration listener for GameApiClient.</summary>
[RequireComponent(typeof(GameApiClient))]
public sealed class GameApiDemoLogger : MonoBehaviour
{
    [SerializeField, Min(0)] private int demoScore = 250;
    private GameApiClient api;

    private void Awake()
    {
        api = GetComponent<GameApiClient>();
        api.PlayerLoaded += OnPlayerLoaded;
        api.ItemsLoaded += OnItemsLoaded;
        api.InventoryLoaded += OnInventoryLoaded;
        api.ScoreSaved += OnScoreSaved;
        api.RequestFailed += OnRequestFailed;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8))
            api.SaveScore(demoScore);
    }

    private void OnDestroy()
    {
        if (api == null) return;
        api.PlayerLoaded -= OnPlayerLoaded;
        api.ItemsLoaded -= OnItemsLoaded;
        api.InventoryLoaded -= OnInventoryLoaded;
        api.ScoreSaved -= OnScoreSaved;
        api.RequestFailed -= OnRequestFailed;
    }

    private static void OnPlayerLoaded(GameApiPlayer player)
    {
        Debug.Log($"[Game API] Player loaded: {player.name}, health {player.health}, coins {player.coins}");
    }

    private static void OnItemsLoaded(GameApiItem[] items)
    {
        Debug.Log($"[Game API] Items loaded: {items.Length}");
    }

    private static void OnInventoryLoaded(GameApiInventoryResponse inventory)
    {
        Debug.Log($"[Game API] Inventory loaded for player {inventory.player_id}: {inventory.items.Length} item rows");
    }

    private static void OnScoreSaved(GameApiScoreResponse result)
    {
        Debug.Log($"[Game API] {result.message}: {result.score} points for player {result.player_id}");
    }

    private static void OnRequestFailed(string message)
    {
        Debug.LogError($"[Game API] {message}");
    }
}
