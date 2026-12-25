#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Counter-Strike / PUBG uslubidagi yagona 1-shaxs Askar qo'llari (`Soldier_FPS_Arms`) va
/// mustaqil 3D qurollarni (`M16A3_Weapon`, `M4DMR_Weapon`, `TacticalKnife_Weapon`) avtomatik quruvchi Editor tizimi (v1).
/// </summary>
[InitializeOnLoad]
public static class UniversalFpsRigAutoSetup
{
    private const string SoldierFbxPath = "Assets/Models/Player/Soldier.fbx";
    private const string IdleRelaxedAnimPath = "Assets/Animations/Player/idle_relaxed.fbx";
    private const string IdleAimingAnimPath = "Assets/Animations/Player/idle_aiming.fbx";
    private const string HandWithGlovesFbxPath = "Assets/Models/Weapons/M16A3_FPS/HandWithGloves.fbx";
    private const string M16MatsFolder = "Assets/Models/Weapons/M16A3_FPS/Materials";
    private const string M16TexturesFolder = "Assets/Models/Weapons/M16A3_FPS/Textures";
    private const string KnifeFbxPath = "Assets/Models/Weapons/Knife_FPS/arms@knife.fbx";
    private const string KnifeBladeMatPath = "Assets/Models/Weapons/Knife_FPS/Materials/KnifeBlade_URP.mat";

    private const string WeaponResourcesFolder = "Assets/Resources/Weapons";
    private const string MeshesFolder = "Assets/Resources/Weapons/Meshes";
    private const string ArmsControllerPath = "Assets/Resources/Weapons/Soldier_FPS_Arms.controller";
    private const string ArmsPrefabPath = "Assets/Resources/Weapons/Soldier_FPS_Arms.prefab";
    private const string M16WeaponPrefabPath = "Assets/Resources/Weapons/M16A3_Weapon.prefab";
    private const string M4DmrWeaponPrefabPath = "Assets/Resources/Weapons/M4DMR_Weapon.prefab";
    private const string KnifeWeaponPrefabPath = "Assets/Resources/Weapons/TacticalKnife_Weapon.prefab";

    private const string SessionKey = "UniversalFpsRigAutoSetup_Done_v3";
    private const string VersionKey = "SciFiShooter_UniversalFpsVersion";
    private const int CurrentVersion = 3;

    private readonly struct ExtractedPart
    {
        public readonly string Name;
        public readonly Mesh StaticMesh;
        public readonly Material Material;
        public readonly bool IsMagazine;
        public readonly bool IsReticle;
        public readonly Bounds Bounds;

        public ExtractedPart(string name, Mesh staticMesh, Material material, bool isMagazine, bool isReticle, Bounds bounds)
        {
            Name = name;
            StaticMesh = staticMesh;
            Material = material;
            IsMagazine = isMagazine;
            IsReticle = isReticle;
            Bounds = bounds;
        }
    }

    static UniversalFpsRigAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(SoldierFbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion;
        bool allExist = File.Exists(ArmsPrefabPath) &&
                        File.Exists(ArmsControllerPath) &&
                        File.Exists(M16WeaponPrefabPath) &&
                        File.Exists(M4DmrWeaponPrefabPath) &&
                        File.Exists(KnifeWeaponPrefabPath);
        if (allExist && !needsUpgrade) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(needsUpgrade);
    }

    [MenuItem("SciFi Shooter/Setup Universal FPS Arms & Weapons")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        if (!File.Exists(SoldierFbxPath))
        {
            Debug.LogError("[UniversalFpsRigAutoSetup] Soldier.fbx topilmadi: " + SoldierFbxPath);
            return;
        }

        EnsureFolder(WeaponResourcesFolder);
        EnsureFolder(MeshesFolder);

        BuildSoldierFpsArms(forceRebuild);
        BuildM16AndM4DmrWeapons(forceRebuild);
        BuildTacticalKnifeWeapon(forceRebuild);

        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[UniversalFpsRigAutoSetup] Yagona Soldier_FPS_Arms va modular 3D qurollar (M16A3, M4 DMR, Pichoq) tayyor!");
    }

    private static void BuildSoldierFpsArms(bool forceRebuild)
    {
        ModelImporter soldierImporter = AssetImporter.GetAtPath(SoldierFbxPath) as ModelImporter;
        if (soldierImporter != null && !soldierImporter.isReadable)
        {
            soldierImporter.isReadable = true;
            soldierImporter.SaveAndReimport();
        }

        Avatar soldierAvatar = LoadHumanAvatar(SoldierFbxPath);
        if (soldierAvatar == null)
        {
            SoldierRigAutoSetup.RunSetup(false);
            soldierAvatar = LoadHumanAvatar(SoldierFbxPath);
        }

        AnimatorController controller = BuildArmsAnimatorController(forceRebuild);
        if (controller == null) return;

        if (forceRebuild && File.Exists(ArmsPrefabPath))
        {
            AssetDatabase.DeleteAsset(ArmsPrefabPath);
        }

        GameObject soldierAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierFbxPath);
        if (soldierAsset == null) return;

        GameObject instance = PrefabUtility.InstantiatePrefab(soldierAsset) as GameObject;
        if (instance == null) instance = UnityEngine.Object.Instantiate(soldierAsset);
        instance.name = "Soldier_FPS_Arms";

        try
        {
            WeaponHandMount oldMount = instance.GetComponent<WeaponHandMount>();
            if (oldMount != null) UnityEngine.Object.DestroyImmediate(oldMount);

            Collider[] cols = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);

            SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SkinnedMeshRenderer smr = renderers[i];
                if (smr == null || smr.sharedMesh == null) continue;

                Mesh armMesh = ExtractArmOnlyMesh(smr);
                string assetPath = MeshesFolder + "/SoldierArmsMesh_" + i + ".asset";
                SaveOrReplaceMeshAsset(armMesh, assetPath);

                smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.Off;
            }

            Animator anim = instance.GetComponent<Animator>();
            if (anim == null) anim = instance.AddComponent<Animator>();
            if (soldierAvatar != null) anim.avatar = soldierAvatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            UniversalFpsHandsRig handsRig = instance.GetComponent<UniversalFpsHandsRig>();
            if (handsRig == null) handsRig = instance.AddComponent<UniversalFpsHandsRig>();

            PrefabUtility.SaveAsPrefabAsset(instance, ArmsPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static AnimatorController BuildArmsAnimatorController(bool forceRebuild)
    {
        if (forceRebuild && File.Exists(ArmsControllerPath))
        {
            AssetDatabase.DeleteAsset(ArmsControllerPath);
        }
        else if (!forceRebuild && File.Exists(ArmsControllerPath))
        {
            AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ArmsControllerPath);
            if (existing != null) return existing;
        }

        AnimationClip baseClip = LoadFirstClip(IdleRelaxedAnimPath);
        if (baseClip == null) baseClip = LoadFirstClip(IdleAimingAnimPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ArmsControllerPath);
        AnimatorControllerLayer[] layers = controller.layers;
        if (layers != null && layers.Length > 0)
        {
            layers[0].iKPass = true;
            controller.layers = layers;
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState state = sm.AddState("IdleArms", new Vector3(240f, 90f, 0f));
        state.motion = baseClip;
        state.iKOnFeet = false;
        sm.defaultState = state;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static Mesh ExtractArmOnlyMesh(SkinnedMeshRenderer smr)
    {
        Mesh src = smr.sharedMesh;
        Transform[] bones = smr.bones;
        bool[] isArmBone = new bool[bones.Length];
        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] == null) continue;
            string n = bones[b].name;
            bool excluded =
                n.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Spine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Neck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Hips", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Toe", StringComparison.OrdinalIgnoreCase) >= 0;

            bool included =
                n.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("ForeArm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0;

            isArmBone[b] = included && !excluded;
        }

        Vector3[] srcVerts = src.vertices;
        BoneWeight[] weights = src.boneWeights;
        float unitScale = src.bounds.size.y > 10f ? (src.bounds.size.y / 1.75f) : 1f;
        float minX = 0.165f * unitScale;
        float maxY = 1.54f * unitScale;

        bool[] vertIsArm = new bool[src.vertexCount];
        for (int v = 0; v < weights.Length && v < vertIsArm.Length; v++)
        {
            BoneWeight bw = weights[v];
            float armSum = 0f;
            if (bw.boneIndex0 >= 0 && bw.boneIndex0 < isArmBone.Length && isArmBone[bw.boneIndex0]) armSum += bw.weight0;
            if (bw.boneIndex1 >= 0 && bw.boneIndex1 < isArmBone.Length && isArmBone[bw.boneIndex1]) armSum += bw.weight1;
            if (bw.boneIndex2 >= 0 && bw.boneIndex2 < isArmBone.Length && isArmBone[bw.boneIndex2]) armSum += bw.weight2;
            if (bw.boneIndex3 >= 0 && bw.boneIndex3 < isArmBone.Length && isArmBone[bw.boneIndex3]) armSum += bw.weight3;

            Vector3 sv = srcVerts[v];
            vertIsArm[v] = armSum >= 0.75f && Mathf.Abs(sv.x) >= minX && sv.y <= maxY;
        }

        int subCount = src.subMeshCount;
        List<int>[] keptPerSub = new List<int>[subCount];
        int totalKept = 0;

        for (int s = 0; s < subCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            List<int> subList = new List<int>(tris.Length / 4);
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                int hits = (vertIsArm[i0] ? 1 : 0) + (vertIsArm[i1] ? 1 : 0) + (vertIsArm[i2] ? 1 : 0);
                if (hits == 3)
                {
                    subList.Add(i0);
                    subList.Add(i1);
                    subList.Add(i2);
                }
            }
            keptPerSub[s] = subList;
            totalKept += subList.Count / 3;
        }

        if (totalKept == 0)
        {
            Debug.LogWarning("[UniversalFpsRigAutoSetup] Arm-only filter kept 0 triangles; fallback to full mesh.");
            for (int s = 0; s < subCount; s++)
            {
                keptPerSub[s] = new List<int>(src.GetTriangles(s));
            }
        }

        Vector3[] srcNorms = src.normals;
        Vector4[] srcTangs = src.tangents;
        Vector2[] srcUv = src.uv;
        Vector2[] srcUv2 = src.uv2;
        Color32[] srcCols = src.colors32;
        bool hasNorms = srcNorms != null && srcNorms.Length == src.vertexCount;
        bool hasTangs = srcTangs != null && srcTangs.Length == src.vertexCount;
        bool hasUv = srcUv != null && srcUv.Length == src.vertexCount;
        bool hasUv2 = srcUv2 != null && srcUv2.Length == src.vertexCount;
        bool hasCols = srcCols != null && srcCols.Length == src.vertexCount;
        bool hasWeights = weights != null && weights.Length == src.vertexCount;

        int[] remap = new int[src.vertexCount];
        for (int i = 0; i < remap.Length; i++) remap[i] = -1;

        List<Vector3> outVerts = new List<Vector3>(6000);
        List<Vector3> outNorms = hasNorms ? new List<Vector3>(6000) : null;
        List<Vector4> outTangs = hasTangs ? new List<Vector4>(6000) : null;
        List<Vector2> outUv = hasUv ? new List<Vector2>(6000) : null;
        List<Vector2> outUv2 = hasUv2 ? new List<Vector2>(6000) : null;
        List<Color32> outCols = hasCols ? new List<Color32>(6000) : null;
        List<BoneWeight> outWeights = hasWeights ? new List<BoneWeight>(6000) : null;

        for (int s = 0; s < subCount; s++)
        {
            List<int> subList = keptPerSub[s];
            for (int k = 0; k < subList.Count; k++)
            {
                int oldIdx = subList[k];
                int newIdx = remap[oldIdx];
                if (newIdx < 0)
                {
                    newIdx = outVerts.Count;
                    remap[oldIdx] = newIdx;
                    outVerts.Add(srcVerts[oldIdx]);
                    if (hasNorms) outNorms.Add(srcNorms[oldIdx]);
                    if (hasTangs) outTangs.Add(srcTangs[oldIdx]);
                    if (hasUv) outUv.Add(srcUv[oldIdx]);
                    if (hasUv2) outUv2.Add(srcUv2[oldIdx]);
                    if (hasCols) outCols.Add(srcCols[oldIdx]);
                    if (hasWeights) outWeights.Add(weights[oldIdx]);
                }
                subList[k] = newIdx;
            }
        }

        Mesh dst = new Mesh();
        dst.name = src.name + "_ArmsOnly";
        if (outVerts.Count > 65535) dst.indexFormat = IndexFormat.UInt32;

        dst.SetVertices(outVerts);
        if (hasNorms) dst.SetNormals(outNorms);
        if (hasTangs) dst.SetTangents(outTangs);
        if (hasUv) dst.SetUVs(0, outUv);
        if (hasUv2) dst.SetUVs(1, outUv2);
        if (hasCols) dst.SetColors(outCols);
        if (hasWeights) dst.boneWeights = outWeights.ToArray();
        dst.bindposes = src.bindposes;

        dst.subMeshCount = subCount;
        for (int s = 0; s < subCount; s++)
        {
            dst.SetTriangles(keptPerSub[s], s);
        }

        dst.RecalculateBounds();
        return dst;
    }

    private static void BuildM16AndM4DmrWeapons(bool forceRebuild)
    {
        if (!File.Exists(HandWithGlovesFbxPath))
        {
            Debug.LogWarning("[UniversalFpsRigAutoSetup] HandWithGloves.fbx topilmadi: " + HandWithGlovesFbxPath);
            return;
        }

        ModelImporter handsImporter = AssetImporter.GetAtPath(HandWithGlovesFbxPath) as ModelImporter;
        if (handsImporter != null && !handsImporter.isReadable)
        {
            handsImporter.isReadable = true;
            handsImporter.SaveAndReimport();
        }

        Material m16Mat = AssetDatabase.LoadAssetAtPath<Material>(M16MatsFolder + "/M16A3_URP.mat");
        Material reticleMat = AssetDatabase.LoadAssetAtPath<Material>(M16MatsFolder + "/OpticReticle_URP.mat");
        if (m16Mat == null || reticleMat == null)
        {
            FpsHandsAutoSetup.RunSetup(false);
            m16Mat = AssetDatabase.LoadAssetAtPath<Material>(M16MatsFolder + "/M16A3_URP.mat");
            reticleMat = AssetDatabase.LoadAssetAtPath<Material>(M16MatsFolder + "/OpticReticle_URP.mat");
        }

        Material m4DmrMat = CreateOrUpdateM4DmrMaterial(m16Mat);

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(HandWithGlovesFbxPath);
        if (fbx == null) return;

        AnimationClip idleClip = LoadNamedClip(HandWithGlovesFbxPath, "Armature|Idle");
        if (idleClip == null) idleClip = LoadFirstClip(HandWithGlovesFbxPath);

        GameObject tempRoot = PrefabUtility.InstantiatePrefab(fbx) as GameObject;
        if (tempRoot == null) tempRoot = UnityEngine.Object.Instantiate(fbx);

        List<ExtractedPart> parts = new List<ExtractedPart>(16);
        Vector3 rightGripWorld = Vector3.zero;
        Vector3 leftGripWorld = new Vector3(-0.02f, -0.02f, 0.30f);
        Vector3 magPointWorld = new Vector3(-0.01f, -0.10f, 0.14f);
        Vector3 boltPointWorld = new Vector3(-0.02f, 0.04f, 0.08f);
        Vector3 muzzleWorld = new Vector3(0f, 0.05f, 0.68f);
        Vector3 ejectWorld = new Vector3(0.03f, 0.05f, 0.14f);
        Vector3 aimSightWorld = new Vector3(0f, 0.10f, 0.08f);

        try
        {
            if (idleClip != null)
            {
                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(tempRoot, idleClip, 0f);
                AnimationMode.EndSampling();
            }

            AlignFpsHandsToCamera(tempRoot.transform);
            if (idleClip != null)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(tempRoot, idleClip, 0f);
                AnimationMode.EndSampling();
            }

            Renderer[] allRenderers = tempRoot.GetComponentsInChildren<Renderer>(true);
            Bounds gunRawBounds = default;
            bool hasGunBounds = false;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer r = allRenderers[i];
                if (!IsGunRenderer(r)) continue;
                if (r.name.IndexOf("crosshair", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!hasGunBounds)
                {
                    gunRawBounds = r.bounds;
                    hasGunBounds = true;
                }
                else
                {
                    gunRawBounds.Encapsulate(r.bounds);
                }
            }

            float scale = 1f;
            if (hasGunBounds)
            {
                float longest = Mathf.Max(gunRawBounds.size.x, gunRawBounds.size.y, gunRawBounds.size.z);
                if (longest > 0.001f)
                {
                    scale = 0.86f / longest;
                    tempRoot.transform.localScale *= scale;
                    tempRoot.transform.localPosition *= scale;
                    if (idleClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(tempRoot, idleClip, 0f);
                        AnimationMode.EndSampling();
                    }
                }
            }

            Transform rightHandBone = FindTransformExactIgnoreCase(tempRoot.transform, "hand_L.R");
            Renderer triggerRend = FindKeywordRenderer(allRenderers, "trigger");
            Renderer barrelRend = FindKeywordRenderer(allRenderers, "barrel");

            Vector3 anchorWorld = rightHandBone != null
                ? rightHandBone.position
                : (triggerRend != null ? triggerRend.bounds.center : Vector3.zero);
            if (barrelRend != null)
            {
                anchorWorld.x = barrelRend.bounds.center.x;
            }

            Bounds gunFinalBounds = default;
            Bounds magBounds = default;
            Bounds boltBounds = default;
            bool hasFinal = false;
            bool hasMagBounds = false;
            bool hasBoltBounds = false;

            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer r = allRenderers[i];
                if (!IsGunRenderer(r)) continue;
                if (r.name.IndexOf("crosshair", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                Mesh baked = BakeRendererToStaticMesh(r, anchorWorld);
                if (baked == null) continue;

                string cleanName = SanitizeName(r.name);
                SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                if (!hasMagBounds && smr != null && TrySplitMagazineSubMesh(smr, baked, out Mesh bodyMesh, out Mesh magMesh))
                {
                    string bodyPath = MeshesFolder + "/M16A3_" + i + "_" + cleanName + ".asset";
                    SaveOrReplaceMeshAsset(bodyMesh, bodyPath);
                    Mesh savedBody = AssetDatabase.LoadAssetAtPath<Mesh>(bodyPath);
                    parts.Add(new ExtractedPart(cleanName, savedBody, m16Mat, false, false, savedBody.bounds));
                    EncapsulateBounds(ref gunFinalBounds, ref hasFinal, savedBody.bounds);

                    string magPath = MeshesFolder + "/M16A3_mag_low.asset";
                    SaveOrReplaceMeshAsset(magMesh, magPath);
                    Mesh savedMag = AssetDatabase.LoadAssetAtPath<Mesh>(magPath);
                    parts.Add(new ExtractedPart("mag_low", savedMag, m16Mat, true, false, savedMag.bounds));
                    magBounds = savedMag.bounds;
                    hasMagBounds = true;
                    EncapsulateBounds(ref gunFinalBounds, ref hasFinal, savedMag.bounds);
                    UnityEngine.Object.DestroyImmediate(baked);
                }
                else
                {
                    string meshAssetPath = MeshesFolder + "/M16A3_" + i + "_" + cleanName + ".asset";
                    SaveOrReplaceMeshAsset(baked, meshAssetPath);
                    Mesh savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);

                    bool isMag = string.Equals(r.name, "BARREL.001", StringComparison.OrdinalIgnoreCase) ||
                                 r.name.IndexOf("mag", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isBolt = string.Equals(r.name, "BARREL.002", StringComparison.OrdinalIgnoreCase) ||
                                  r.name.IndexOf("bolt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  r.name.IndexOf("charging", StringComparison.OrdinalIgnoreCase) >= 0;

                    string partName = isMag ? "mag_low" : (isBolt ? "bolt_low" : cleanName);
                    Bounds localPartBounds = savedMesh.bounds;
                    parts.Add(new ExtractedPart(partName, savedMesh, m16Mat, isMag, false, localPartBounds));

                    if (isMag)
                    {
                        magBounds = localPartBounds;
                        hasMagBounds = true;
                    }
                    else if (isBolt)
                    {
                        boltBounds = localPartBounds;
                        hasBoltBounds = true;
                    }
                    EncapsulateBounds(ref gunFinalBounds, ref hasFinal, localPartBounds);
                }
            }

            if (hasFinal)
            {
                Vector3 barrelCenter = barrelRend != null ? (barrelRend.bounds.center - anchorWorld) : gunFinalBounds.center;
                muzzleWorld = new Vector3(0f, barrelCenter.y, gunFinalBounds.max.z + 0.015f);
                ejectWorld = new Vector3(gunFinalBounds.max.x + 0.015f, barrelCenter.y, Mathf.Lerp(gunFinalBounds.min.z, gunFinalBounds.max.z, 0.45f));

                if (hasMagBounds)
                {
                    magPointWorld = magBounds.center + new Vector3(-0.016f, -0.012f, 0f);
                    leftGripWorld = new Vector3(
                        0f,
                        barrelCenter.y - 0.044f,
                        Mathf.Clamp(magBounds.max.z + 0.095f, 0.25f, 0.33f));
                    boltPointWorld = hasBoltBounds
                        ? boltBounds.center + new Vector3(-0.018f, 0f, 0f)
                        : new Vector3(-0.020f, barrelCenter.y + 0.02f, magBounds.center.z - 0.05f);
                }
                else
                {
                    leftGripWorld = new Vector3(0f, barrelCenter.y - 0.044f, 0.27f);
                    magPointWorld = new Vector3(-0.016f, gunFinalBounds.min.y + 0.05f, 0.14f);
                    boltPointWorld = new Vector3(-0.020f, barrelCenter.y + 0.02f, 0.08f);
                }

                aimSightWorld = new Vector3(0f, Mathf.Lerp(gunFinalBounds.center.y, gunFinalBounds.max.y, 0.76f), 0.05f);
            }
        }
        finally
        {
            if (AnimationMode.InAnimationMode())
            {
                AnimationMode.StopAnimationMode();
            }
            UnityEngine.Object.DestroyImmediate(tempRoot);
        }

        if (parts.Count == 0)
        {
            Debug.LogWarning("[UniversalFpsRigAutoSetup] HandWithGloves.fbx dan M16A3 qurol mesh qismlari ajratilmadi.");
            return;
        }

        SaveModularRiflePrefab(
            M16WeaponPrefabPath, "M16A3_Weapon", parts, null, reticleMat, forceRebuild,
            rightGripWorld, leftGripWorld, magPointWorld, boltPointWorld, muzzleWorld, ejectWorld, aimSightWorld, false);

        SaveModularRiflePrefab(
            M4DmrWeaponPrefabPath, "M4DMR_Weapon", parts, m4DmrMat, reticleMat, forceRebuild,
            rightGripWorld, leftGripWorld, magPointWorld, boltPointWorld, muzzleWorld + Vector3.forward * 0.16f, ejectWorld, aimSightWorld + Vector3.up * 0.012f, true);
    }

    private static void SaveModularRiflePrefab(
        string prefabPath,
        string rootName,
        List<ExtractedPart> parts,
        Material overrideMainMat,
        Material reticleMat,
        bool forceRebuild,
        Vector3 rightGrip,
        Vector3 leftGrip,
        Vector3 magPoint,
        Vector3 boltPoint,
        Vector3 muzzlePoint,
        Vector3 ejectPoint,
        Vector3 aimSightPoint,
        bool addDmrAttachments)
    {
        if (forceRebuild && File.Exists(prefabPath))
        {
            AssetDatabase.DeleteAsset(prefabPath);
        }

        GameObject root = new GameObject(rootName);
        try
        {
            for (int i = 0; i < parts.Count; i++)
            {
                ExtractedPart part = parts[i];
                GameObject child = new GameObject(part.Name);
                child.transform.SetParent(root.transform, false);
                MeshFilter mf = child.AddComponent<MeshFilter>();
                mf.sharedMesh = part.StaticMesh;
                MeshRenderer mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = part.IsReticle
                    ? (reticleMat != null ? reticleMat : part.Material)
                    : (overrideMainMat != null ? overrideMainMat : part.Material);
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (addDmrAttachments)
            {
                Material attachMat = overrideMainMat;
                GameObject suppressor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                suppressor.name = "DMR_Suppressor";
                Collider sCol = suppressor.GetComponent<Collider>();
                if (sCol != null) UnityEngine.Object.DestroyImmediate(sCol);
                suppressor.transform.SetParent(root.transform, false);
                suppressor.transform.localPosition = muzzlePoint - Vector3.forward * 0.085f;
                suppressor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                suppressor.transform.localScale = new Vector3(0.036f, 0.085f, 0.036f);
                Renderer sr = suppressor.GetComponent<Renderer>();
                if (sr != null)
                {
                    if (attachMat != null) sr.sharedMaterial = attachMat;
                    sr.shadowCastingMode = ShadowCastingMode.Off;
                }

                GameObject scopeTube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                scopeTube.name = "DMR_ScopeTube";
                Collider scCol = scopeTube.GetComponent<Collider>();
                if (scCol != null) UnityEngine.Object.DestroyImmediate(scCol);
                scopeTube.transform.SetParent(root.transform, false);
                scopeTube.transform.localPosition = aimSightPoint + new Vector3(0f, 0.004f, -0.01f);
                scopeTube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                scopeTube.transform.localScale = new Vector3(0.040f, 0.095f, 0.040f);
                Renderer scr = scopeTube.GetComponent<Renderer>();
                if (scr != null)
                {
                    if (attachMat != null) scr.sharedMaterial = attachMat;
                    scr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            CreateSocket(root.transform, "RightHandGrip", rightGrip);
            CreateSocket(root.transform, "LeftHandGrip", leftGrip);
            CreateSocket(root.transform, "MagPoint", magPoint);
            CreateSocket(root.transform, "BoltPoint", boltPoint);
            CreateSocket(root.transform, "FpsLeftHandPalm", leftGrip);
            CreateSocket(root.transform, "FpsMagPalm", magPoint);
            CreateSocket(root.transform, "FpsBoltPalm", boltPoint);
            CreateSocket(root.transform, "MuzzlePoint", muzzlePoint);
            CreateSocket(root.transform, "EjectionPort", ejectPoint);
            CreateSocket(root.transform, "AimSightPoint", aimSightPoint);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void BuildTacticalKnifeWeapon(bool forceRebuild)
    {
        if (!File.Exists(KnifeFbxPath)) return;

        ModelImporter knifeImporter = AssetImporter.GetAtPath(KnifeFbxPath) as ModelImporter;
        if (knifeImporter != null && !knifeImporter.isReadable)
        {
            knifeImporter.isReadable = true;
            knifeImporter.SaveAndReimport();
        }

        Material bladeMat = AssetDatabase.LoadAssetAtPath<Material>(KnifeBladeMatPath);
        if (bladeMat == null)
        {
            FpsKnifeAutoSetup.RunSetup(false);
            bladeMat = AssetDatabase.LoadAssetAtPath<Material>(KnifeBladeMatPath);
        }

        Mesh knifeMesh = LoadKnifeMeshAsset();
        if (knifeMesh == null) return;

        if (forceRebuild && File.Exists(KnifeWeaponPrefabPath))
        {
            AssetDatabase.DeleteAsset(KnifeWeaponPrefabPath);
        }

        AnalyzeKnifeMeshAxis(knifeMesh, out int longestAxis, out float tipSign, out Bounds b);
        Vector3 localTipDir = Vector3.zero;
        localTipDir[longestAxis] = tipSign;

        float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float scale = longest > 0.0001f ? (0.34f / longest) : 1f;

        Quaternion rot = Quaternion.FromToRotation(localTipDir, Vector3.forward);
        Vector3 gripLocal = b.center;
        float minAxis = b.min[longestAxis];
        float maxAxis = b.max[longestAxis];
        gripLocal[longestAxis] = tipSign > 0f
            ? Mathf.Lerp(minAxis, maxAxis, 0.24f)
            : Mathf.Lerp(maxAxis, minAxis, 0.24f);

        GameObject root = new GameObject("TacticalKnife_Weapon");
        try
        {
            GameObject meshObj = new GameObject("KnifeBladeMesh");
            meshObj.transform.SetParent(root.transform, false);
            meshObj.transform.localRotation = rot;
            meshObj.transform.localScale = Vector3.one * scale;
            meshObj.transform.localPosition = -(rot * (gripLocal * scale));

            MeshFilter mf = meshObj.AddComponent<MeshFilter>();
            mf.sharedMesh = knifeMesh;
            MeshRenderer mr = meshObj.AddComponent<MeshRenderer>();
            if (bladeMat != null) mr.sharedMaterial = bladeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            CreateSocket(root.transform, "RightHandGrip", Vector3.zero);
            CreateSocket(root.transform, "MuzzlePoint", new Vector3(0f, 0f, 0.26f));

            PrefabUtility.SaveAsPrefabAsset(root, KnifeWeaponPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static Material CreateOrUpdateM4DmrMaterial(Material baseMat)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        string matPath = M16MatsFolder + "/M4DMR_URP.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        Color dmrTint = new Color(0.76f, 0.72f, 0.62f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dmrTint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", dmrTint);

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(M16TexturesFolder + "/m16_M16A3_BaseColor.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(M16TexturesFolder + "/m16_M16A3_Normal.png");
        Texture2D ms = AssetDatabase.LoadAssetAtPath<Texture2D>(M16TexturesFolder + "/m16_M16A3_MetallicSmoothness.png");
        if (albedo == null && baseMat != null && baseMat.HasProperty("_BaseMap")) albedo = baseMat.GetTexture("_BaseMap") as Texture2D;

        if (albedo != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
        }
        if (normal != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (ms != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.85f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.78f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh BakeRendererToStaticMesh(Renderer r, Vector3 anchorWorld)
    {
        Mesh temp = new Mesh();
        Matrix4x4 worldToRoot;

        if (r is SkinnedMeshRenderer smr)
        {
            if (smr.sharedMesh == null) return null;
            smr.BakeMesh(temp);
            worldToRoot = Matrix4x4.TRS(r.transform.position - anchorWorld, r.transform.rotation, Vector3.one);
        }
        else
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return null;
            Mesh src = mf.sharedMesh;
            temp.name = src.name;
            temp.vertices = src.vertices;
            temp.normals = src.normals;
            temp.tangents = src.tangents;
            temp.uv = src.uv;
            temp.triangles = src.triangles;
            Matrix4x4 lw = r.transform.localToWorldMatrix;
            lw.m03 -= anchorWorld.x;
            lw.m13 -= anchorWorld.y;
            lw.m23 -= anchorWorld.z;
            worldToRoot = lw;
        }

        Vector3[] verts = temp.vertices;
        Vector3[] norms = temp.normals;
        Vector4[] tangs = temp.tangents;

        for (int i = 0; i < verts.Length; i++)
        {
            verts[i] = worldToRoot.MultiplyPoint3x4(verts[i]);
        }
        if (norms != null && norms.Length == verts.Length)
        {
            for (int i = 0; i < norms.Length; i++)
            {
                norms[i] = worldToRoot.MultiplyVector(norms[i]).normalized;
            }
        }
        if (tangs != null && tangs.Length == verts.Length)
        {
            for (int i = 0; i < tangs.Length; i++)
            {
                Vector3 tv = new Vector3(tangs[i].x, tangs[i].y, tangs[i].z);
                tv = worldToRoot.MultiplyVector(tv).normalized;
                tangs[i] = new Vector4(tv.x, tv.y, tv.z, tangs[i].w);
            }
        }

        temp.vertices = verts;
        if (norms != null && norms.Length == verts.Length) temp.normals = norms;
        if (tangs != null && tangs.Length == verts.Length) temp.tangents = tangs;
        temp.RecalculateBounds();
        return temp;
    }

    private static void EncapsulateBounds(ref Bounds combined, ref bool hasAny, in Bounds add)
    {
        if (!hasAny)
        {
            combined = add;
            hasAny = true;
        }
        else
        {
            combined.Encapsulate(add);
        }
    }

    private static bool TrySplitMagazineSubMesh(
        SkinnedMeshRenderer smr,
        Mesh bakedStatic,
        out Mesh bodyMesh,
        out Mesh magMesh)
    {
        bodyMesh = null;
        magMesh = null;

        Mesh src = smr.sharedMesh;
        Transform[] bones = smr.bones;
        if (src == null || bones == null || bones.Length == 0 || !src.isReadable) return false;
        if (bakedStatic.vertexCount != src.vertexCount) return false;

        bool[] isMagBone = new bool[bones.Length];
        bool hasAnyMagBone = false;
        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] != null && bones[b].name.IndexOf("mag", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isMagBone[b] = true;
                hasAnyMagBone = true;
            }
        }
        if (!hasAnyMagBone) return false;

        BoneWeight[] weights = src.boneWeights;
        if (weights == null || weights.Length != src.vertexCount) return false;

        bool[] vertIsMag = new bool[src.vertexCount];
        for (int v = 0; v < weights.Length; v++)
        {
            BoneWeight bw = weights[v];
            float magSum = 0f;
            if (bw.boneIndex0 >= 0 && bw.boneIndex0 < isMagBone.Length && isMagBone[bw.boneIndex0]) magSum += bw.weight0;
            if (bw.boneIndex1 >= 0 && bw.boneIndex1 < isMagBone.Length && isMagBone[bw.boneIndex1]) magSum += bw.weight1;
            if (bw.boneIndex2 >= 0 && bw.boneIndex2 < isMagBone.Length && isMagBone[bw.boneIndex2]) magSum += bw.weight2;
            if (bw.boneIndex3 >= 0 && bw.boneIndex3 < isMagBone.Length && isMagBone[bw.boneIndex3]) magSum += bw.weight3;
            vertIsMag[v] = magSum >= 0.50f;
        }

        int[] allTris = bakedStatic.triangles;
        List<int> bodyTris = new List<int>(allTris.Length);
        List<int> magTris = new List<int>(allTris.Length / 6);

        for (int t = 0; t + 2 < allTris.Length; t += 3)
        {
            int i0 = allTris[t];
            int i1 = allTris[t + 1];
            int i2 = allTris[t + 2];
            int magHits = (vertIsMag[i0] ? 1 : 0) + (vertIsMag[i1] ? 1 : 0) + (vertIsMag[i2] ? 1 : 0);
            if (magHits >= 2)
            {
                magTris.Add(i0);
                magTris.Add(i1);
                magTris.Add(i2);
            }
            else
            {
                bodyTris.Add(i0);
                bodyTris.Add(i1);
                bodyTris.Add(i2);
            }
        }

        if (magTris.Count == 0 || bodyTris.Count == 0) return false;

        bodyMesh = CreateCompactSubMesh(bakedStatic, bodyTris, bakedStatic.name + "_Body");
        magMesh = CreateCompactSubMesh(bakedStatic, magTris, "M16A3_mag_low");
        return true;
    }

    private static Mesh CreateCompactSubMesh(Mesh source, List<int> triangles, string meshName)
    {
        Vector3[] sVerts = source.vertices;
        Vector3[] sNorms = source.normals;
        Vector4[] sTangs = source.tangents;
        Vector2[] sUv = source.uv;
        bool hasNorm = sNorms != null && sNorms.Length == sVerts.Length;
        bool hasTang = sTangs != null && sTangs.Length == sVerts.Length;
        bool hasUv = sUv != null && sUv.Length == sVerts.Length;

        int[] remap = new int[sVerts.Length];
        for (int i = 0; i < remap.Length; i++) remap[i] = -1;

        List<Vector3> verts = new List<Vector3>(triangles.Count / 2);
        List<Vector3> norms = hasNorm ? new List<Vector3>(triangles.Count / 2) : null;
        List<Vector4> tangs = hasTang ? new List<Vector4>(triangles.Count / 2) : null;
        List<Vector2> uvs = hasUv ? new List<Vector2>(triangles.Count / 2) : null;
        List<int> outTris = new List<int>(triangles.Count);

        for (int i = 0; i < triangles.Count; i++)
        {
            int oldIdx = triangles[i];
            int newIdx = remap[oldIdx];
            if (newIdx < 0)
            {
                newIdx = verts.Count;
                remap[oldIdx] = newIdx;
                verts.Add(sVerts[oldIdx]);
                if (hasNorm) norms.Add(sNorms[oldIdx]);
                if (hasTang) tangs.Add(sTangs[oldIdx]);
                if (hasUv) uvs.Add(sUv[oldIdx]);
            }
            outTris.Add(newIdx);
        }

        Mesh result = new Mesh();
        result.name = meshName;
        if (verts.Count > 65535) result.indexFormat = IndexFormat.UInt32;
        result.SetVertices(verts);
        if (hasNorm) result.SetNormals(norms);
        if (hasTang) result.SetTangents(tangs);
        if (hasUv) result.SetUVs(0, uvs);
        result.SetTriangles(outTris, 0);
        result.RecalculateBounds();
        return result;
    }

    private static void SaveOrReplaceMeshAsset(Mesh mesh, string assetPath)
    {
        if (File.Exists(assetPath))
        {
            AssetDatabase.DeleteAsset(assetPath);
        }
        AssetDatabase.CreateAsset(mesh, assetPath);
    }

    private static bool IsGunRenderer(Renderer r)
    {
        if (r == null) return false;
        string lower = r.name.ToLowerInvariant();
        if (lower.Contains("glove") || lower.Contains("hardknuckle") || lower.Contains("sleeve") ||
            lower.Contains("skin") || lower.Contains("v_l_skin") || lower.StartsWith("shape_", StringComparison.Ordinal) ||
            lower.Contains("camera") || lower.Contains("light"))
        {
            return false;
        }

        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            string ml = mats[i].name.ToLowerInvariant();
            if (ml.Contains("glove") || ml.Contains("hardknuckle") || ml.Contains("sleeve") || ml.Contains("skin"))
            {
                return false;
            }
        }
        return true;
    }

    private static void AlignFpsHandsToCamera(Transform modelChild)
    {
        Transform camBone = FindTransformExactIgnoreCase(modelChild, "camera");
        Transform camTarget = FindTransformExactIgnoreCase(modelChild, "camera_target");

        if (camBone != null && camTarget != null)
        {
            Vector3 dir = camTarget.position - camBone.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion currentLook = Quaternion.LookRotation(dir.normalized, Vector3.up);
                modelChild.rotation = Quaternion.Inverse(currentLook) * modelChild.rotation;
                modelChild.position += -camBone.position;
            }
        }
    }

    private static Mesh LoadKnifeMeshAsset()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(KnifeFbxPath);
        Mesh fallback = null;
        for (int i = 0; i < assets.Length; i++)
        {
            Mesh m = assets[i] as Mesh;
            if (m == null) continue;
            if (m.name.IndexOf("knife", StringComparison.OrdinalIgnoreCase) >= 0) return m;
            if (m.name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) < 0 &&
                m.name.IndexOf("sky", StringComparison.OrdinalIgnoreCase) < 0)
            {
                fallback = m;
            }
        }
        return fallback;
    }

    private static void AnalyzeKnifeMeshAxis(Mesh mesh, out int longestAxis, out float tipSign, out Bounds b)
    {
        b = mesh.bounds;
        longestAxis = 0;
        if (b.size.y >= b.size.x && b.size.y >= b.size.z) longestAxis = 1;
        else if (b.size.z >= b.size.x && b.size.z >= b.size.y) longestAxis = 2;

        tipSign = 1f;
        if (!mesh.isReadable) return;

        Vector3[] verts = mesh.vertices;
        if (verts == null || verts.Length == 0) return;

        float minV = b.min[longestAxis];
        float maxV = b.max[longestAxis];
        float span = Mathf.Max(0.0001f, maxV - minV);
        Vector3 center = b.center;

        float lowRadiusSum = 0f;
        int lowCount = 0;
        float highRadiusSum = 0f;
        int highCount = 0;

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = verts[i];
            float u = (v[longestAxis] - minV) / span;
            float d2 = 0f;
            for (int a = 0; a < 3; a++)
            {
                if (a == longestAxis) continue;
                float diff = v[a] - center[a];
                d2 += diff * diff;
            }
            float rad = Mathf.Sqrt(d2);
            if (u <= 0.22f)
            {
                lowRadiusSum += rad;
                lowCount++;
            }
            else if (u >= 0.78f)
            {
                highRadiusSum += rad;
                highCount++;
            }
        }

        if (lowCount > 0 && highCount > 0)
        {
            tipSign = (highRadiusSum / highCount) <= (lowRadiusSum / lowCount) ? 1f : -1f;
        }
    }

    private static Avatar LoadHumanAvatar(string path)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            Avatar av = assets[i] as Avatar;
            if (av != null && av.isValid && av.isHuman) return av;
        }
        return null;
    }

    private static AnimationClip LoadFirstClip(string path)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip c = assets[i] as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) return c;
        }
        return null;
    }

    private static AnimationClip LoadNamedClip(string path, string exactName)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip c = assets[i] as AnimationClip;
            if (c != null && string.Equals(c.name, exactName, StringComparison.OrdinalIgnoreCase)) return c;
        }
        return null;
    }

    private static Renderer FindKeywordRenderer(Renderer[] renderers, string keyword)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return renderers[i];
            }
        }
        return null;
    }

    private static Transform FindTransformExactIgnoreCase(Transform root, string exactName)
    {
        if (string.Equals(root.name, exactName, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindTransformExactIgnoreCase(root.GetChild(i), exactName);
            if (found != null) return found;
        }
        return null;
    }

    private static void CreateSocket(Transform parent, string socketName, Vector3 localPos)
    {
        GameObject obj = new GameObject(socketName);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.identity;
    }

    private static string SanitizeName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Part";
        char[] invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < invalid.Length; i++) raw = raw.Replace(invalid[i], '_');
        return raw.Replace('.', '_').Trim();
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
#endif
