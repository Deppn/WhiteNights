using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class DungeonBuilder
{
    private const string FirstNightBarrierName = "Barrier_Malam1_JanganTurun";

    private static StoryStageBarrier SetupFirstNightBarrier(Transform stairs, ScenePortal portal)
    {
        BoxCollider ramp = stairs.Find("StairRamp").GetComponent<BoxCollider>();
        // Derive the upper landing from the actual ramp, including scene transforms.
        Vector3 a = ramp.transform.TransformPoint(ramp.center + new Vector3(-ramp.size.x / 2, ramp.size.y / 2, 0));
        Vector3 b = ramp.transform.TransformPoint(ramp.center + new Vector3(ramp.size.x / 2, ramp.size.y / 2, 0));
        Vector3 top = a.y > b.y ? a : b;
        Vector3 down = Vector3.ProjectOnPlane((a.y > b.y ? b - a : a - b), Vector3.up).normalized;
        float width = ramp.transform.TransformVector(Vector3.forward * ramp.size.z).magnitude;

        Transform gate = stairs.Find(FirstNightBarrierName);
        if (gate == null) gate = Child(stairs, FirstNightBarrierName);
        gate.SetPositionAndRotation(top - down * 0.85f, Quaternion.LookRotation(down));
        Vector3 scale = stairs.lossyScale;
        gate.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
        var trigger = gate.GetComponent<BoxCollider>();
        if (trigger == null) trigger = gate.gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 1.8f, -0.75f);
        trigger.size = new Vector3(width + 0.4f, 4f, 2.2f);
        var body = gate.GetComponent<Rigidbody>();
        if (body == null) body = gate.gameObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        body.constraints = RigidbodyConstraints.FreezeAll;
        Transform wall = gate.Find("SolidCollider");
        if (wall == null) wall = Child(gate, "SolidCollider");
        wall.localPosition = Vector3.zero;
        wall.localRotation = Quaternion.identity;
        wall.localScale = Vector3.one;
        var solid = wall.GetComponent<BoxCollider>();
        if (solid == null) solid = wall.gameObject.AddComponent<BoxCollider>();
        solid.isTrigger = false;
        solid.center = new Vector3(0, 1.8f, 0);
        solid.size = new Vector3(width + 0.4f, 4f, 0.6f);
        var barrier = gate.GetComponent<StoryStageBarrier>();
        if (barrier == null) barrier = gate.gameObject.AddComponent<StoryStageBarrier>();
        barrier.minimumStoryStage = 1;
        barrier.solidCollider = solid;
        portal.minimumStoryStage = 1;
        portal.storyLockedMessage = barrier.blockedMessage;
        EditorUtility.SetDirty(portal);
        EditorUtility.SetDirty(barrier);
        return barrier;
    }

    [MenuItem("Tools/Expedition/Dungeon/Pasang Penghalang Malam Pertama")]
    public static void InstallFirstNightBarrier()
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = OpenOrCreateScene(out bool opened, ScenePath);
        try
        {
            var transforms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform stairs = transforms.Single(t => t.name == "Entrance_DownToDungeon1_2");
            ScenePortal portal = transforms.Single(t => t.name == "Portal_DownToDungeon1_2").GetComponent<ScenePortal>();
            string backup = "Backups/FirstNightBarrier_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath, Path.Combine(backup, "Dungeon 1.1.unity"));
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene,
                Path.Combine(backup, "Dungeon 1.1_unsaved.unity"), true))
                throw new Exception("Gagal mencadangkan perubahan scene yang belum tersimpan.");
            SceneManager.SetActiveScene(scene);
            StoryStageBarrier barrier = SetupFirstNightBarrier(stairs, portal);
            ValidateFirstNightBarrier(barrier, portal);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Gagal menyimpan penghalang Dungeon 1.1.");
            Debug.Log("[Dungeon] Penghalang malam pertama tersimpan: " + ScenePath + "; posisi " + barrier.transform.position);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    // Probe an MC-sized capsule across the centre and both edges without changing the user's save.
    private static void ValidateFirstNightBarrier(StoryStageBarrier barrier, ScenePortal portal)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo apply = typeof(StoryStageBarrier).GetMethod("ApplyStage", flags);
        typeof(StoryStageBarrier).GetField("noticeTrigger", flags).SetValue(barrier, barrier.GetComponent<BoxCollider>());
        var solid = barrier.solidCollider;
        if (Physics.GetIgnoreLayerCollision(7, solid.gameObject.layer))
            throw new Exception("Layer player mengabaikan collider penghalang.");
        try
        {
            foreach (int stage in new[] { 0, 1, 2, 0 })
            {
                apply.Invoke(barrier, new object[] { stage });
                Physics.SyncTransforms();
                bool expectedBlocked = stage == 0;
                foreach (float side in new[] { -1f, 0f, 1f })
                {
                    Vector3 feet = barrier.transform.TransformPoint(new Vector3(side * (solid.size.x / 2 - 0.55f), 0.1f, -2f));
                    bool hit = Physics.CapsuleCastAll(feet + Vector3.up * 0.56f, feet + Vector3.up * 1.44f,
                        0.56f, barrier.transform.forward, 4f, ~0, QueryTriggerInteraction.Ignore).Any(h => h.collider == solid);
                    if (hit != expectedBlocked) throw new Exception("Penghalang gagal: stage " + stage + ", sisi " + side);
                }
                if (barrier.GetComponent<BoxCollider>().enabled != expectedBlocked || portal.minimumStoryStage != 1)
                    throw new Exception("Trigger pesan / syarat portal tidak sesuai.");
            }
            Debug.Log("[Dungeon] PASS: kapsul MC tertahan di tengah/kedua tepi pada malam 1; bebas malam 2/3; terkunci lagi saat reset. Save pemain tidak diubah.");
        }
        finally
        {
            // Save authoring colliders enabled; OnEnable applies the loaded story stage at runtime.
            solid.enabled = true;
            barrier.GetComponent<BoxCollider>().enabled = true;
        }
    }
}
