using System.Collections;
using UnityEngine;

/// <summary>Rak jalan pintas yang hanya dapat didorong dari sisi dalam.</summary>
public sealed class DungeonShelfShortcut : ExpeditionInteractable
{
    public Transform shelf;
    public Vector3 slideOffset = new Vector3(0, 0, 4);
    public Vector3 openingSide = Vector3.right;
    public string shortcutId = "Dungeon2_EastShelf";
    [Min(0.1f)] public float slideDuration = 1.2f;
    public bool saveOpenedState = true;
    private bool opened, moving;
    private Vector3 closedPosition;
    private string SaveKey => "UnlockedDoor_" + shortcutId;

    protected override string CurrentPrompt => opened || moving ? "" :
        CanOpenFrom(PlayerBody() != null ? PlayerBody().position : transform.position)
            ? "[F] Push the shelf to open a shortcut" : "The shelf can only be pushed from the other side.";
    protected override bool CanUse => !opened && !moving && shelf != null && PlayerBody() != null &&
        CanOpenFrom(PlayerBody().position);

    public bool CanOpenFrom(Vector3 position) =>
        Vector3.Dot(position - transform.position, openingSide.normalized) > 0.2f;

    private void Start()
    {
        if (shelf == null) { enabled = false; return; }
        closedPosition = shelf.position;
        opened = saveOpenedState && PlayerPrefs.GetInt(SaveKey, 0) == 1;
        if (opened) shelf.position = closedPosition + slideOffset;
    }

    protected override void Use()
    {
        if (CanUse) StartCoroutine(Slide());
    }

    private IEnumerator Slide()
    {
        moving = true;
        // Keep the collider attached while the rack slides out of the passage.
        for (float elapsed = 0; elapsed < slideDuration; elapsed += Time.deltaTime)
        {
            shelf.position = Vector3.Lerp(closedPosition, closedPosition + slideOffset,
                Mathf.SmoothStep(0, 1, elapsed / slideDuration));
            yield return null;
        }
        shelf.position = closedPosition + slideOffset;
        opened = true;
        moving = false;
        if (saveOpenedState) { PlayerPrefs.SetInt(SaveKey, 1); PlayerPrefs.Save(); }
        Notify("Shortcut to the Middle Hall opened.");
    }
}
