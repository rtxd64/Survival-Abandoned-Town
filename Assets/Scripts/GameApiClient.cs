using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public sealed class GameApiPlayer
{
    public int id;
    public string name;
    public int health;
    public int coins;
}

[Serializable]
public sealed class GameApiItem
{
    public int id;
    public string name;
    public int weight;
}

[Serializable]
public sealed class GameApiItemsResponse
{
    public GameApiItem[] items;
}

[Serializable]
public sealed class GameApiInventoryItem
{
    public int item_id;
    public string name;
    public int weight;
    public int quantity;
}

[Serializable]
public sealed class GameApiInventoryResponse
{
    public int player_id;
    public GameApiInventoryItem[] items;
}

[Serializable]
public sealed class GameApiScoreRequest
{
    public int player_id;
    public int score;
}

[Serializable]
public sealed class GameApiScoreResponse
{
    public string message;
    public int id;
    public int player_id;
    public int score;
}

/// <summary>UnityWebRequest client for the local Survival Game Flask API.</summary>
public sealed class GameApiClient : MonoBehaviour
{
    [SerializeField] private string baseUrl = "http://127.0.0.1:5000";
    [SerializeField, Min(1)] private int playerId = 1;
    [SerializeField] private bool loadDataOnStart = true;
    [SerializeField, Min(1)] private int scoreToSubmit = 250;

    public event Action<GameApiPlayer> PlayerLoaded;
    public event Action<GameApiItem[]> ItemsLoaded;
    public event Action<GameApiScoreResponse> ScoreSaved;
    public event Action<GameApiInventoryResponse> InventoryLoaded;
    public event Action<string> RequestFailed;

    public GameApiPlayer CurrentPlayer { get; private set; }
    public GameApiItem[] CurrentItems { get; private set; } = Array.Empty<GameApiItem>();
    public GameApiInventoryResponse CurrentInventory { get; private set; }
    public GameApiScoreResponse LastSavedScore { get; private set; }

    private string BaseUrl => baseUrl.TrimEnd('/');

    private void Start()
    {
        if (!loadDataOnStart) return;
        LoadPlayer();
        LoadItems();
        LoadInventory();
    }

    /// <summary>Loads player name, health and coins from GET /players/{id}.</summary>
    public void LoadPlayer() => LoadPlayer(playerId);

    public void LoadPlayer(int id)
    {
        StartCoroutine(SendRequest(
            UnityWebRequest.Get($"{BaseUrl}/players/{id}"),
            json =>
            {
                CurrentPlayer = JsonUtility.FromJson<GameApiPlayer>(json);
                PlayerLoaded?.Invoke(CurrentPlayer);
            }));
    }

    /// <summary>Loads the item catalog from GET /items.</summary>
    public void LoadItems()
    {
        StartCoroutine(SendRequest(
            UnityWebRequest.Get($"{BaseUrl}/items"),
            json =>
            {
                var response = JsonUtility.FromJson<GameApiItemsResponse>(json);
                CurrentItems = response?.items ?? Array.Empty<GameApiItem>();
                ItemsLoaded?.Invoke(CurrentItems);
            }));
    }

    /// <summary>Saves a score through POST /scores.</summary>
    public void SaveConfiguredScore() => SaveScore(playerId, scoreToSubmit);

    public void SaveScore(int score) => SaveScore(playerId, score);

    public void SaveScore(int id, int score)
    {
        var body = JsonUtility.ToJson(new GameApiScoreRequest { player_id = id, score = score });
        StartCoroutine(SendRequest(
            CreatePostRequest($"{BaseUrl}/scores", body),
            json =>
            {
                LastSavedScore = JsonUtility.FromJson<GameApiScoreResponse>(json);
                ScoreSaved?.Invoke(LastSavedScore);
            }));
    }

    /// <summary>Loads the player's inventory from GET /players/{id}/inventory.</summary>
    public void LoadInventory() => LoadInventory(playerId);

    public void LoadInventory(int id)
    {
        StartCoroutine(SendRequest(
            UnityWebRequest.Get($"{BaseUrl}/players/{id}/inventory"),
            json =>
            {
                CurrentInventory = JsonUtility.FromJson<GameApiInventoryResponse>(json);
                InventoryLoaded?.Invoke(CurrentInventory);
            }));
    }

    private static UnityWebRequest CreatePostRequest(string url, string json)
    {
        var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
            downloadHandler = new DownloadHandlerBuffer()
        };
        request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
        request.SetRequestHeader("Accept", "application/json");
        return request;
    }

    private IEnumerator SendRequest(UnityWebRequest request, Action<string> onSuccess)
    {
        using (request)
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                string detail = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                string message = $"API {request.method} {request.url} failed ({request.responseCode}): {request.error}";
                if (!string.IsNullOrWhiteSpace(detail)) message += $"\n{detail}";
                RequestFailed?.Invoke(message);
                yield break;
            }

            try
            {
                onSuccess?.Invoke(request.downloadHandler.text);
            }
            catch (Exception exception)
            {
                RequestFailed?.Invoke($"Could not read API response: {exception.Message}");
            }
        }
    }
}
