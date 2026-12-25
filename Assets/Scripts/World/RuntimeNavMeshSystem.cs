using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Runtime Unity NavMesh tizimi (Zero-GC path query + fonda asinxron bake):
/// - Metro (6 zona + yer osti nishab), Ochiq Shahar va Arena xaritalarida o'yin boshlanishi bilan
///   haqiqiy Unity NavMesh quradi (0 frame qotish bilan UpdateNavMeshDataAsync).
/// - Askarlar va zombilar devor, mashina va ustunlarga urilmasdan eshik/burchaklardan aylanib o'tadi.
/// </summary>
public static class RuntimeNavMeshSystem
{
    private static NavMeshData activeData;
    private static NavMeshDataInstance activeInstance;
    private static AsyncOperation pendingBuildOp;
    private static readonly List<NavMeshBuildSource> BuildSources = new List<NavMeshBuildSource>(1024);
    private static readonly List<NavMeshBuildMarkup> EmptyMarkups = new List<NavMeshBuildMarkup>(0);
    private static readonly Vector3[] CornerBuf = new Vector3[16];

    public static bool IsReady => activeData != null && activeInstance.valid && (pendingBuildOp == null || pendingBuildOp.isDone);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
    }

    public static void Clear()
    {
        pendingBuildOp = null;
        if (activeInstance.valid)
        {
            activeInstance.Remove();
        }
        activeInstance = default;
        if (activeData != null)
        {
            Object.Destroy(activeData);
            activeData = null;
        }
        BuildSources.Clear();
    }

    private static readonly List<NavMeshBuildSource> ExtraBuildSources = new List<NavMeshBuildSource>(256);

    public static void RebuildAsyncForRoot(Transform worldRoot, Bounds bounds, float voxelSize = 0.30f, Transform extraRoot = null)
    {
        Clear();
        if (worldRoot == null) return;

        BuildSources.Clear();
        NavMeshBuilder.CollectSources(
            worldRoot,
            Physics.DefaultRaycastLayers,
            NavMeshCollectGeometry.PhysicsColliders,
            0,
            EmptyMarkups,
            BuildSources);

        if (extraRoot != null)
        {
            ExtraBuildSources.Clear();
            NavMeshBuilder.CollectSources(
                extraRoot,
                Physics.DefaultRaycastLayers,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                EmptyMarkups,
                ExtraBuildSources);
            for (int i = 0; i < ExtraBuildSources.Count; i++) BuildSources.Add(ExtraBuildSources[i]);
            ExtraBuildSources.Clear();
        }

        // Eshik barglari, o'q qutilari, lazer darvozalar va dinamik obyektlarni NavMesh to'sig'idan chiqaramiz:
        for (int i = BuildSources.Count - 1; i >= 0; i--)
        {
            Component comp = BuildSources[i].component;
            if (comp == null) continue;
            GameObject go = comp.gameObject;
            if (go.layer == 2)
            {
                BuildSources.RemoveAt(i);
                continue;
            }
            string n = go.name;
            if (n.StartsWith("DoorLeaf_") ||
                n.StartsWith("LaserGate_") ||
                n.StartsWith("Z6_EscapeGate") ||
                n.Contains("LabGlass") ||
                go.GetComponentInParent<TacticalDoor>() != null ||
                go.GetComponentInParent<WeaponPickup>() != null ||
                go.GetComponentInParent<AmmoSupplyCrate>() != null ||
                go.GetComponentInParent<AutomatedSentryTurret>() != null ||
                go.GetComponentInParent<EscapeCarController>() != null ||
                go.GetComponentInParent<FlyableHelicopterController>() != null ||
                go.GetComponentInParent<ArenaBotAgent>() != null ||
                go.GetComponentInParent<LabMonsterAgent>() != null)
            {
                BuildSources.RemoveAt(i);
            }
        }

        if (BuildSources.Count == 0) return;

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.42f;
        settings.agentHeight = 1.90f;
        settings.agentSlope = 38f;
        settings.agentClimb = 0.55f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = Mathf.Clamp(voxelSize, 0.18f, 0.45f);
        settings.overrideTileSize = true;
        settings.tileSize = 64;

        activeData = new NavMeshData(settings.agentTypeID);
        activeInstance = NavMesh.AddNavMeshData(activeData);
        pendingBuildOp = NavMeshBuilder.UpdateNavMeshDataAsync(activeData, settings, BuildSources, bounds);
    }

    public static bool TryGetNextMoveDirection(
        Vector3 currentPos,
        Vector3 targetPos,
        NavMeshPath reusablePath,
        out Vector3 moveDir)
    {
        moveDir = Vector3.zero;
        if (!IsReady || reusablePath == null) return false;

        if (!NavMesh.SamplePosition(currentPos, out NavMeshHit startHit, 3.2f, NavMesh.AllAreas))
        {
            return false;
        }
        if (!NavMesh.SamplePosition(targetPos, out NavMeshHit endHit, 4.5f, NavMesh.AllAreas))
        {
            return false;
        }

        if (!NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, reusablePath))
        {
            return false;
        }
        if (reusablePath.status == NavMeshPathStatus.PathInvalid)
        {
            return false;
        }

        int count = reusablePath.GetCornersNonAlloc(CornerBuf);
        if (count < 2) return false;

        for (int i = 1; i < count; i++)
        {
            Vector3 delta = CornerBuf[i] - currentPos;
            delta.y = 0f;
            float sq = delta.sqrMagnitude;
            if (sq > 0.45f * 0.45f)
            {
                moveDir = delta / Mathf.Sqrt(sq);
                return true;
            }
        }

        return false;
    }
}
