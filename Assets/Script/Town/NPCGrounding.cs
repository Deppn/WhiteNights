using UnityEngine;

/// <summary>Kinematic NPCs follow the floor without competing with cutscene movement.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
[DefaultExecutionOrder(750)]
public sealed class NPCGrounding : MonoBehaviour
{
    public Collider bodyCollider;
    public CutsceneNavigationSettings ground = new CutsceneNavigationSettings
    { groundProbeUp = 1.5f, groundProbeDown = 12f };
    private TownNPC town;
    private StoryNPCActor actor;
    private CharacterController controller;
    private Rigidbody body;

    private void Awake()
    {
        town = GetComponent<TownNPC>();
        actor = GetComponent<StoryNPCActor>();
        controller = GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void LateUpdate()
    {
        if ((town != null && !town.IsPresent) ||
            (actor != null && (!actor.IsVisible || actor.IsBusy)) ||
            StoryCutsceneDirector.IsAnyCutscenePlaying ||
            (controller != null && controller.enabled)) return;
        // Collider-ground projection works without a NavMesh, even for idle NPCs.
        if (!CutsceneNavigation.TryGround(transform, transform.position, ground, out var position)) return;
        if (Mathf.Abs(position.y - transform.position.y) < 0.0001f) return;
        body.position = position;
        transform.position = position;
    }
}
