using System.Collections.Generic;
using UnityEngine;

/// <summary>Town representation of Wren/Corin, reusing existing prefab instances.</summary>
public sealed class PartyTownActor : MonoBehaviour
{
    public StoryCutsceneActorSlot slot = StoryCutsceneActorSlot.FemaleFriend;
    private bool hidden;
    private StoryNPCActor actor;
    private readonly Dictionary<Behaviour, bool> states = new Dictionary<Behaviour, bool>();
    private void Awake() { actor = GetComponent<StoryNPCActor>(); }
    private void LateUpdate()
    {
        bool shouldHide = PartyTravelController.Instance != null && PartyTravelController.Instance.IsMember(slot);
        if (hidden == shouldHide) return;
        hidden = shouldHide;
        if (hidden)
        {
            states.Clear();
            foreach (var b in GetComponents<MonoBehaviour>())
                if (b != this && b != actor && !(b is CameraFacingBillboard)) { states[b] = b.enabled; b.enabled = false; }
            actor?.HideActor();
        }
        else
        {
            actor?.ShowActor();
            foreach (var pair in states) if (pair.Key != null) pair.Key.enabled = pair.Value;
            states.Clear();
        }
    }
}
