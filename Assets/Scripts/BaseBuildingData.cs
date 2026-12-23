using System;
using UnityEngine;

[Serializable]
public sealed class BaseBuildingSaveData
{
    public bool hasSpawn;
    public Vector3 spawnPosition;
    public float spawnYaw;
    public bool hasSpawnBedPosition;
    public Vector3 spawnBedPosition;
    public Vector3[] cutTrees;
    public BaseStructureData[] structures;
}

[Serializable]
public sealed class BaseStructureData
{
    // Wall, door, tent, storage, foundation, stairs, roof, window wall, fence, bed.
    public int kind;
    public Vector3 position;
    public float yaw;
    public bool doorOpen;
    public int[] contents;
}
