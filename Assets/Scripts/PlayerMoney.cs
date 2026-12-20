using UnityEngine;

public sealed class PlayerMoney : MonoBehaviour
{
    [Min(0)] public int currentMoney;
    private static string restartScene;
    private static int restartBalance;

    private void Awake()
    {
        currentMoney = Mathf.Max(0, currentMoney);
        if (restartScene != null && gameObject.scene.path == restartScene)
        {
            currentMoney = restartBalance;
            restartScene = null;
        }
    }

    public bool TryAddMoney(int amount)
    {
        if (amount <= 0 || (long)currentMoney + amount > int.MaxValue) return false;
        currentMoney += amount;
        return true;
    }

    public void AddMoney(int amount) => TryAddMoney(amount);

    public void PreserveForRestart()
    {
        restartScene = gameObject.scene.path;
        restartBalance = currentMoney;
    }
}
