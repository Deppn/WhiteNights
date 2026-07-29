using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class InventorySaveEntryData
{
    public string itemId = string.Empty;
    public int amount;

    public InventorySaveEntryData(
        string savedItemId,
        int savedAmount
    )
    {
        itemId = savedItemId;
        amount = savedAmount;
    }
}

[Serializable]
public class GameSaveData
{
    public int saveVersion = 2;
    public bool hasStarted;

    public string sceneName = string.Empty;
    public string spawnId = string.Empty;

    public bool hasPlayerTransform;
    public Vector3 playerPosition = Vector3.zero;
    public Quaternion playerRotation = Quaternion.identity;

    public List<InventorySaveEntryData> inventoryItems =
        new List<InventorySaveEntryData>();

    public string savedAtLocal = string.Empty;
}
