using System;
using UnityEngine;

/// <summary>Player-owned mission state. Each mission can be completed once.</summary>
public sealed class NpcMissionProgress : MonoBehaviour
{
    [Serializable]
    public sealed class Mission
    {
        public string title;
        public int requiredRemains;
        public int coins;
        public int bandages;
        public Mission(string title, int requiredRemains, int coins, int bandages)
        {
            this.title = title;
            this.requiredRemains = requiredRemains;
            this.coins = coins;
            this.bandages = bandages;
        }
    }

    public static readonly Mission[] Missions =
    {
        new Mission("Field research", 3, 450, 0),
        new Mission("Medical samples", 5, 0, 2)
    };

    // 0 = available, 1 = accepted, 2 = completed.
    private readonly int[] states = new int[Missions.Length];
    private static string restartScene;
    private static int[] restartStates;

    private void Awake()
    {
        if (restartStates != null && restartScene == gameObject.scene.path)
        {
            Restore(restartStates);
            restartStates = null;
            restartScene = null;
        }
    }

    public int State(int index) => states[index];
    public int[] Capture() => (int[])states.Clone();

    public void Restore(int[] saved)
    {
        if (saved == null) return;
        for (int i = 0; i < Mathf.Min(states.Length, saved.Length); i++)
            states[i] = Mathf.Clamp(saved[i], 0, 2);
    }

    public void PreserveForRestart()
    {
        restartScene = gameObject.scene.path;
        restartStates = Capture();
    }

    public bool Accept(int index)
    {
        if (index < 0 || index >= states.Length || states[index] != 0) return false;
        states[index] = 1;
        return true;
    }

    public bool Complete(int index, ZombieInventory inventory, PlayerMoney money)
    {
        if (index < 0 || index >= states.Length || states[index] != 1 || inventory == null || money == null) return false;
        Mission mission = Missions[index];
        if (inventory.RemainsCount < mission.requiredRemains) return false;
        if (mission.coins > 0 && (long)money.currentMoney + mission.coins > int.MaxValue) return false;
        if (!inventory.TryDeliverRemains(mission.requiredRemains, 0, mission.bandages)) return false;
        if (mission.coins > 0) money.TryAddMoney(mission.coins);
        states[index] = 2;
        return true;
    }
}
