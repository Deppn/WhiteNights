using UnityEngine;
using System.Collections.Generic;

public static class BattleState
{
    public static string returnScene;
    public static Vector3 playerPosition;

    public static HashSet<string> clearedTriggers = new HashSet<string>();

    public static string currentTriggerID;

    public static bool battleStarting = false;
}