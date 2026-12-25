#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Yangi yuklangan 3 ta qurol (AK-74M, Bolt Sniper, Tactical Pistol) uchun:
/// - FBX import sozlamalari (Generic animatsiya, loop, kamera/quyoshni o'chirish)
/// - URP Lit PBR materiallar + Normal/AO/MetallicSmoothness maskalari
/// - AnimatorController + kalibrlangan *_FPS_Hands.prefab (1-shaxs qo'l+qurol)
/// - Alohida qo'lsiz *_Weapon.prefab (askarlarga va yerdan [E] bilan olishga + HUD rasmchasiga)
/// </summary>
[InitializeOnLoad]
public static class NewWeaponsAutoSetup
{
    private const string SharedArmsMatPath = "Assets/Models/Weapons/SharedArms/SharedFpsArms_URP.mat";
    private const string WeaponsRes = "Assets/Resources/Weapons";
    private const string MeshesRes = "Assets/Resources/Weapons/Meshes";

    private const string AkFbxPath = "Assets/Resources/Weapons/AK74M_New/source/FpsAnims.fbx";
    private const string AkTexDir = "Assets/Resources/Weapons/AK74M_New/textures";
    private const string AkMatDir = "Assets/Resources/Weapons/AK74M_New/Materials";
    private const string AkControllerPath = WeaponsRes + "/AK74M_New_Animator.controller";
    private const string AkFpsPrefabPath = WeaponsRes + "/AK74M_New_FPS_Hands.prefab";
    private const string AkWorldPrefabPath = WeaponsRes + "/AK74M_New_Weapon.prefab";
    private const string AkWorldMeshAsset = MeshesRes + "/AK74M_New_WorldMesh";

    private const string SniperFbxPath = "Assets/Resources/Weapons/Sniper_New/source/BoltActionRifle.fbx";
    private const string SniperTexDir = "Assets/Resources/Weapons/Sniper_New/textures";
    private const string SniperMatDir = "Assets/Resources/Weapons/Sniper_New/Materials";
    private const string SniperControllerPath = WeaponsRes + "/Sniper_New_Animator.controller";
    private const string SniperFpsPrefabPath = WeaponsRes + "/Sniper_FPS_Hands.prefab";
    private const string SniperWorldPrefabPath = WeaponsRes + "/Sniper_Weapon.prefab";
    private const string SniperWorldMeshAsset = MeshesRes + "/Sniper_WorldMesh";

    private const string PistolFbxPath = "Assets/Resources/Weapons/Pistol_New/source/Armpist.fbx";
    private const string PistolTexDir = "Assets/Resources/Weapons/Pistol_New/textures";
    private const string PistolMatDir = "Assets/Resources/Weapons/Pistol_New/Materials";
    private const string PistolControllerPath = WeaponsRes + "/Pistol_New_Animator.controller";
    private const string PistolFpsPrefabPath = WeaponsRes + "/Pistol_FPS_Hands.prefab";
    private const string PistolWorldPrefabPath = WeaponsRes + "/Pistol_Weapon.prefab";
    private const string PistolWorldMeshAsset = MeshesRes + "/Pistol_WorldMesh";

    private const string SmgFbxPath = "Assets/Resources/Weapons/SMG_New/source/SmgFpsAnims.fbx";
    private const string SmgTexDir = "Assets/Resources/Weapons/SMG_New/textures";
    private const string SmgMatDir = "Assets/Resources/Weapons/SMG_New/Materials";
    private const string SmgControllerPath = WeaponsRes + "/SMG_New_Animator.controller";
    private const string SmgFpsPrefabPath = WeaponsRes + "/SMG_New_FPS_Hands.prefab";
    private const string SmgWorldPrefabPath = WeaponsRes + "/SMG_New_Weapon.prefab";
    private const string SmgWorldMeshAsset = MeshesRes + "/SMG_New_WorldMesh";

    private const string SessionKey = "NewWeaponsAutoSetup_Done_v8";
    private const string VersionKey = "SciFiShooter_NewWeaponsVersion";
    private const int CurrentVersion = 8;

    static NewWeaponsAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(AkFbxPath) && !File.Exists(SniperFbxPath) && !File.Exists(PistolFbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion;
        bool missing =
            (File.Exists(AkFbxPath) && (!File.Exists(AkFpsPrefabPath) || !File.Exists(AkWorldPrefabPath) || !File.Exists(AkControllerPath))) ||
            (File.Exists(SniperFbxPath) && (!File.Exists(SniperFpsPrefabPath) || !File.Exists(SniperWorldPrefabPath) || !File.Exists(SniperControllerPath))) ||
            (File.Exists(PistolFbxPath) && (!File.Exists(PistolFpsPrefabPath) || !File.Exists(PistolWorldPrefabPath) || !File.Exists(PistolControllerPath))) ||
            (File.Exists(SmgFbxPath) && (!File.Exists(SmgFpsPrefabPath) || !File.Exists(SmgWorldPrefabPath) || !File.Exists(SmgControllerPath)));

        if (!needsUpgrade && !missing) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        if (!missing && needsUpgrade && File.Exists(AkFbxPath))
        {
            UpgradeAk74MAdsOnly();
            return;
        }
        RunSetup(needsUpgrade);
    }

    private static void UpgradeAk74MAdsOnly()
    {
        EnsureFolder(WeaponsRes);
        EnsureFolder(MeshesRes);
        EnsureFolder(AkMatDir);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        SetupAk74M(urpLit, false, rebuildViewmodelOnly: true);
        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NewWeaponsAutoSetup] AK-74M ADS viewmodel (yelka kesimi + tekis mo'ljal) yangilandi!");
    }

    [MenuItem("SciFi Shooter/Setup AK74M, Sniper & Pistol FPS Pack")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        EnsureFolder(WeaponsRes);
        EnsureFolder(MeshesRes);
        EnsureFolder(AkMatDir);
        EnsureFolder(SniperMatDir);
        EnsureFolder(PistolMatDir);
        EnsureFolder(SmgMatDir);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (File.Exists(AkFbxPath)) SetupAk74M(urpLit, forceRebuild);
        if (File.Exists(SniperFbxPath)) SetupSniper(urpLit, forceRebuild);
        if (File.Exists(PistolFbxPath)) SetupPistol(urpLit, forceRebuild);
        if (File.Exists(SmgFbxPath)) SetupSmg(urpLit, forceRebuild);

        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NewWeaponsAutoSetup] AK-74M, Bolt Sniper va Tactical Pistol viewmodel hamda yerdagi qurol prefablari tayyor!");
    }

    private static Material ResolveArmsMaterial(Shader urpLit, string localTexDir, string localMatPath, bool forceRebuild)
    {
        Material shared = AssetDatabase.LoadAssetAtPath<Material>(SharedArmsMatPath);
        if (shared != null) return shared;

        ConfigureTexture(localTexDir + "/armColor.png", false, true, 2048);
        ConfigureTexture(localTexDir + "/armNormal.png", true, false, 2048);
        ConfigureTexture(localTexDir + "/armAO.png", false, false, 1024);
        string armMask = localTexDir + "/armMetallicSmoothness.png";
        EnsurePackedRoughnessMask(null, localTexDir + "/armRoughness.png", armMask, forceRebuild, 1024);

        return CreateOrUpdateUrpLitMat(
            localMatPath, urpLit,
            localTexDir + "/armColor.png",
            localTexDir + "/armNormal.png",
            armMask,
            localTexDir + "/armAO.png",
            Color.white, 0.05f, 0.62f);
    }

    private static void SetupAk74M(Shader urpLit, bool forceRebuild, bool rebuildViewmodelOnly = false)
    {
        ConfigureFbxImport(AkFbxPath, new[] { "AK_Idle", "AK_Walk", "AK_Run" }, enableReadable: true);

        ConfigureTexture(AkTexDir + "/ak74m_AlbedoTransparency.png", false, true, 2048);
        ConfigureTexture(AkTexDir + "/ak74m_Normal.png", true, false, 2048);
        ConfigureTexture(AkTexDir + "/ak74m_AO.png", false, false, 1024);
        string maskPath = AkTexDir + "/ak74m_MetallicSmoothness.png";
        EnsurePackedRoughnessMask(AkTexDir + "/ak74m_Metallic.png", AkTexDir + "/ak74m_Roughness.png", maskPath, forceRebuild, 1024);

        Material akMat = CreateOrUpdateUrpLitMat(
            AkMatDir + "/AK74M_URP.mat", urpLit,
            AkTexDir + "/ak74m_AlbedoTransparency.png",
            AkTexDir + "/ak74m_Normal.png",
            maskPath,
            AkTexDir + "/ak74m_AO.png",
            Color.white, 1.0f, 0.84f);

        Material armsMat = ResolveArmsMaterial(urpLit, AkTexDir, AkMatDir + "/AK74M_Arms_URP.mat", forceRebuild);

        var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", armsMat },
            { "ak74m", akMat },
            { "ak", akMat },
            { "mag", akMat }
        };

        List<AnimationClip> clips = LoadAllClips(AkFbxPath);
        AnimationClip drawClip = FindClip(clips, new[] { "AK_Draw", "Draw" });
        AnimationClip idleClip = FindClip(clips, new[] { "AK_Idle", "Idle" });
        AnimationClip walkClip = FindClip(clips, new[] { "AK_Walk", "Walk" });
        AnimationClip runClip = FindClip(clips, new[] { "AK_Run", "Run" });
        AnimationClip shootClip = FindClip(clips, new[] { "AK_Shot", "Shot", "Shoot" });
        AnimationClip reloadClip = FindClip(clips, new[] { "AK_Reload_var2", "AK_Reload" });
        AnimationClip reloadEmptyClip = FindClip(clips, new[] { "AK_Reload_full", "AK_Reload" });

        AnimatorController controller = BuildFpsAnimatorController(
            AkControllerPath, forceRebuild,
            drawClip, idleClip, walkClip, runClip, shootClip, reloadClip, reloadEmptyClip, null);

        Material tritiumMat = GetOrCreateTritiumSightMaterial(AkMatDir + "/AK74M_TritiumSight_URP.mat");

        BuildCalibratedViewmodelPrefab(
            AkFbxPath, AkFpsPrefabPath, "AK74M_New_FPS_Hands",
            controller, idleClip, reloadClip, reloadEmptyClip,
            drawClip != null, walkClip != null, runClip != null, false, reloadEmptyClip != null && reloadEmptyClip != reloadClip,
            0.84f, 0.014f, 0.64f, -0.028f,
            new Vector3(0.03f, -0.05f, 0.02f), new Vector3(10f, -18f, 5f),
            matMap, akMat, "PBody", forceRebuild || rebuildViewmodelOnly,
            calibrateAkSights: true,
            trimArmCuffsMeshPath: MeshesRes + "/AK74M_New_FpsArms_Clean.asset",
            tritiumSightMat: tritiumMat, adsYOffset: -0.015f);

        if (!rebuildViewmodelOnly)
        {
            BuildWorldWeaponPrefab(
                AkFbxPath, AkWorldPrefabPath, AkWorldMeshAsset, "AK74M_New_Weapon",
                idleClip, 0.84f, matMap, akMat, forceRebuild);
        }
    }

    private static void SetupSniper(Shader urpLit, bool forceRebuild)
    {
        ConfigureFbxImport(SniperFbxPath, new[] { "SRifle_Idle", "SRifle_Walk" });

        ConfigureTexture(SniperTexDir + "/Rifle_albedo.jpg", false, true, 2048);
        ConfigureTexture(SniperTexDir + "/Rifle_normal.png", true, false, 2048);
        ConfigureTexture(SniperTexDir + "/Rifle_AO.jpg", false, false, 1024);
        string rifleMask = SniperTexDir + "/Rifle_MetallicSmoothness.png";
        EnsurePackedRoughnessMask(SniperTexDir + "/Rifle_metallic.jpg", SniperTexDir + "/Rifle_roughness.jpg", rifleMask, forceRebuild, 1024);

        ConfigureTexture(SniperTexDir + "/Other_albedo.jpg", false, true, 1024);
        ConfigureTexture(SniperTexDir + "/Other_normal.png", true, false, 1024);
        string otherMask = SniperTexDir + "/Other_MetallicSmoothness.png";
        EnsurePackedRoughnessMask(SniperTexDir + "/Other_metallic.jpg", SniperTexDir + "/Other_roughness.jpg", otherMask, forceRebuild, 1024);

        Material rifleMat = CreateOrUpdateUrpLitMat(
            SniperMatDir + "/Sniper_Rifle_URP.mat", urpLit,
            SniperTexDir + "/Rifle_albedo.jpg",
            SniperTexDir + "/Rifle_normal.png",
            rifleMask,
            SniperTexDir + "/Rifle_AO.jpg",
            Color.white, 1.0f, 0.82f);

        Material otherMat = CreateOrUpdateUrpLitMat(
            SniperMatDir + "/Sniper_Other_URP.mat", urpLit,
            SniperTexDir + "/Other_albedo.jpg",
            SniperTexDir + "/Other_normal.png",
            otherMask,
            null,
            Color.white, 1.0f, 0.84f);

        Material armsMat = ResolveArmsMaterial(urpLit, SniperTexDir, SniperMatDir + "/Sniper_Arms_URP.mat", forceRebuild);

        var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", armsMat },
            { "other", otherMat },
            { "rifle", rifleMat }
        };

        List<AnimationClip> clips = LoadAllClips(SniperFbxPath);
        AnimationClip idleClip = FindClip(clips, new[] { "SRifle_Idle" });
        AnimationClip walkClip = FindClip(clips, new[] { "SRifle_Walk" });
        AnimationClip shootClip = FindClip(clips, new[] { "SRifle_Shot_nosight", "SRifle_Shot_sight" });
        AnimationClip reloadClip = FindClip(clips, new[] { "SRifle_Reload" });
        AnimationClip reloadEmptyClip = FindClip(clips, new[] { "SRifle_Reload_Full" });

        AnimatorController controller = BuildFpsAnimatorController(
            SniperControllerPath, forceRebuild,
            null, idleClip, walkClip, null, shootClip, reloadClip, reloadEmptyClip, null);

        BuildCalibratedViewmodelPrefab(
            SniperFbxPath, SniperFpsPrefabPath, "Sniper_FPS_Hands",
            controller, idleClip, reloadClip, reloadEmptyClip,
            false, walkClip != null, false, false, reloadEmptyClip != null,
            0.96f, 0.028f, 0.76f, 0.02f,
            new Vector3(0.04f, -0.06f, 0.02f), new Vector3(12f, -22f, 6f),
            matMap, rifleMat, "Body", forceRebuild);

        BuildWorldWeaponPrefab(
            SniperFbxPath, SniperWorldPrefabPath, SniperWorldMeshAsset, "Sniper_Weapon",
            idleClip, 1.02f, matMap, rifleMat, forceRebuild);
    }

    private static void SetupPistol(Shader urpLit, bool forceRebuild)
    {
        ConfigureFbxImport(PistolFbxPath, new[] { "FPS_Pistol_Idle", "FPS_Pistol_Walk" });

        ConfigureTexture(PistolTexDir + "/for_texturing_None.001_Diffuse.png", false, true, 2048);
        ConfigureTexture(PistolTexDir + "/for_texturing_None.001_Normal.png", true, false, 2048);
        string pistolMask = PistolTexDir + "/Pistol_MetallicSmoothness.png";
        EnsurePackedGlossMask(
            PistolTexDir + "/for_texturing_None.001_Specular.png",
            PistolTexDir + "/for_texturing_None.001_Glossiness.png",
            pistolMask, forceRebuild, 1024);

        Material pistolMat = CreateOrUpdateUrpLitMat(
            PistolMatDir + "/Pistol_URP.mat", urpLit,
            PistolTexDir + "/for_texturing_None.001_Diffuse.png",
            PistolTexDir + "/for_texturing_None.001_Normal.png",
            pistolMask,
            null,
            Color.white, 0.85f, 0.80f);

        Material armsMat = ResolveArmsMaterial(urpLit, PistolTexDir, PistolMatDir + "/Pistol_Arms_URP.mat", forceRebuild);

        var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", armsMat },
            { "xd_frame", pistolMat },
            { "material", pistolMat }
        };

        List<AnimationClip> clips = LoadAllClips(PistolFbxPath);
        AnimationClip idleClip = FindClip(clips, new[] { "FPS_Pistol_Idle", "Arms_FPS_Anim_Idle" });
        AnimationClip walkClip = FindClip(clips, new[] { "FPS_Pistol_Walk", "Arms_FPS_Anim_Walk" });
        AnimationClip shootClip = FindClip(clips, new[] { "FPS_Pistol_Fire", "Arms_FPS_Anim_OneShot" });
        AnimationClip reloadClip = FindClip(clips, new[] { "FPS_Pistol_Reload_easy", "FPS_Pistol_Reload_full" });
        AnimationClip reloadEmptyClip = FindClip(clips, new[] { "FPS_Pistol_Reload_full", "FPS_Pistol_Reload_easy" });

        AnimatorController controller = BuildFpsAnimatorController(
            PistolControllerPath, forceRebuild,
            null, idleClip, walkClip, null, shootClip, reloadClip, reloadEmptyClip, null);

        BuildCalibratedViewmodelPrefab(
            PistolFbxPath, PistolFpsPrefabPath, "Pistol_FPS_Hands",
            controller, idleClip, reloadClip, reloadEmptyClip,
            false, walkClip != null, false, false, reloadEmptyClip != null && reloadEmptyClip != reloadClip,
            0.22f, 0.008f, 0.70f, 0.020f,
            new Vector3(0.03f, -0.05f, 0.02f), new Vector3(14f, -12f, 4f),
            matMap, pistolMat, "PBody", forceRebuild);

        BuildWorldWeaponPrefab(
            PistolFbxPath, PistolWorldPrefabPath, PistolWorldMeshAsset, "Pistol_Weapon",
            idleClip, 0.25f, matMap, pistolMat, forceRebuild);
    }

    private static void SetupSmg(Shader urpLit, bool forceRebuild)
    {
        ConfigureFbxImport(SmgFbxPath, new[] { "KDW_DPose_Idle", "KDW_Walk", "KDW_Run" });

        ConfigureTexture(SmgTexDir + "/SST30_Worn_ODGreen_Base.png", false, true, 2048);
        ConfigureTexture(SmgTexDir + "/SST30_Worn_ODGreen_Normal.png", true, false, 2048);
        string bodyMask = SmgTexDir + "/SST30_Worn_ODGreen_MetallicSmoothness.png";
        EnsurePackedRoughnessMask(SmgTexDir + "/SST30_Worn_ODGreen_Metallic.png", SmgTexDir + "/SST30_Worn_ODGreen_Roughness.png", bodyMask, forceRebuild, 1024);

        ConfigureTexture(SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Base.png", false, true, 2048);
        ConfigureTexture(SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Normal.png", true, false, 2048);
        string hgMask = SmgTexDir + "/SST30_Handguard_Worn_ODGreen_MetallicSmoothness.png";
        EnsurePackedRoughnessMask(SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Metallic.png", SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Roughness.png", hgMask, forceRebuild, 1024);

        Material bodyMat = CreateOrUpdateUrpLitMat(
            SmgMatDir + "/SST30_Body_URP.mat", urpLit,
            SmgTexDir + "/SST30_Worn_ODGreen_Base.png",
            SmgTexDir + "/SST30_Worn_ODGreen_Normal.png",
            bodyMask, null,
            Color.white, 1.0f, 0.80f);

        Material hgMat = CreateOrUpdateUrpLitMat(
            SmgMatDir + "/SST30_Handguard_URP.mat", urpLit,
            SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Base.png",
            SmgTexDir + "/SST30_Handguard_Worn_ODGreen_Normal.png",
            hgMask, null,
            Color.white, 1.0f, 0.80f);

        Material armsMat = ResolveArmsMaterial(urpLit, SmgTexDir, SmgMatDir + "/SMG_Arms_URP.mat", forceRebuild);

        var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", armsMat },
            { "sst30_handguard", hgMat },
            { "handguard", hgMat },
            { "sst30", bodyMat }
        };

        List<AnimationClip> clips = LoadAllClips(SmgFbxPath);
        AnimationClip drawClip = FindClip(clips, new[] { "KDW_Draw", "Draw" });
        AnimationClip idleClip = FindClip(clips, new[] { "KDW_DPose_Idle", "KDW_DPose", "Idle" });
        AnimationClip walkClip = FindClip(clips, new[] { "KDW_Walk", "Walk" });
        AnimationClip runClip = FindClip(clips, new[] { "KDW_Run", "Run" });
        AnimationClip shootClip = FindClip(clips, new[] { "KDW_Shot", "Shot", "Fire" });
        AnimationClip reloadClip = FindClip(clips, new[] { "KDW_Reload_fast", "KDW_Reload", "Reload_fast" });
        AnimationClip reloadEmptyClip = FindClip(clips, new[] { "KDW_Reload_full", "Reload_full" });
        AnimationClip inspectClip = FindClip(clips, new[] { "KDW_Ispect", "Inspect" });

        Debug.Log($"[NewWeaponsAutoSetup] SMG kliplari: draw={ClipName(drawClip)} idle={ClipName(idleClip)} walk={ClipName(walkClip)} run={ClipName(runClip)} shoot={ClipName(shootClip)} reload={ClipName(reloadClip)} reloadEmpty={ClipName(reloadEmptyClip)} inspect={ClipName(inspectClip)}");

        AnimatorController controller = BuildFpsAnimatorController(
            SmgControllerPath, forceRebuild,
            drawClip, idleClip, walkClip, runClip, shootClip, reloadClip, reloadEmptyClip, inspectClip);

        BuildCalibratedViewmodelPrefab(
            SmgFbxPath, SmgFpsPrefabPath, "SMG_New_FPS_Hands",
            controller, idleClip, reloadClip, reloadEmptyClip,
            drawClip != null, walkClip != null, runClip != null, inspectClip != null, reloadEmptyClip != null && reloadEmptyClip != reloadClip,
            0.52f, 0.012f, 0.70f, 0.045f,
            new Vector3(0.03f, -0.05f, 0.02f), new Vector3(10f, -16f, 5f),
            matMap, bodyMat, "PBody", forceRebuild);

        BuildWorldWeaponPrefab(
            SmgFbxPath, SmgWorldPrefabPath, SmgWorldMeshAsset, "SMG_New_Weapon",
            idleClip, 0.55f, matMap, bodyMat, forceRebuild);
    }

    private static string ClipName(AnimationClip c)
    {
        return c != null ? c.name : "-";
    }

    private static void ConfigureFbxImport(string fbxPath, string[] loopSuffixes, bool enableReadable = false)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        bool dirty = false;
        if (enableReadable && !importer.isReadable)
        {
            importer.isReadable = true;
            dirty = true;
        }
        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            dirty = true;
        }
        // Generic rig uchun Avatar MAJBURIY: avatarsiz import qilingan kliplar runtime'da
        // suyaklarga bog'lanmaydi — Animator o'ynaydi, lekin qo'l/qurol JIM qoladi
        // (editor'dagi AnimationMode.SampleAnimationClip yo'l orqali bog'langani uchun kalibrlash ishlayveradi!).
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            dirty = true;
        }
        if (importer.importCameras) { importer.importCameras = false; dirty = true; }
        if (importer.importLights) { importer.importLights = false; dirty = true; }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
            dirty = true;
        }

        for (int i = 0; i < clips.Length; i++)
        {
            ModelImporterClipAnimation c = clips[i];
            bool loop = false;
            for (int k = 0; k < loopSuffixes.Length; k++)
            {
                if (c.name.EndsWith(loopSuffixes[k], StringComparison.OrdinalIgnoreCase))
                {
                    loop = true;
                    break;
                }
            }
            if (c.loopTime != loop || c.loopPose != loop)
            {
                c.loopTime = loop;
                c.loopPose = loop;
                dirty = true;
            }
        }

        if (dirty)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static void ConfigureTexture(string path, bool isNormalMap, bool isSrgb, int maxSize)
    {
        if (!File.Exists(path)) return;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;

        TextureImporterType wanted = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != wanted || ti.sRGBTexture != isSrgb || ti.maxTextureSize != maxSize)
        {
            ti.textureType = wanted;
            ti.sRGBTexture = isSrgb;
            ti.maxTextureSize = maxSize;
            ti.SaveAndReimport();
        }
    }

    private static void EnsurePackedRoughnessMask(string metalPath, string roughPath, string outPath, bool forceRebuild, int maxSize)
    {
        if (!File.Exists(roughPath)) return;
        PackMask(metalPath, roughPath, outPath, forceRebuild, maxSize, invertAlphaInput: true);
    }

    private static void EnsurePackedGlossMask(string metalOrSpecPath, string glossPath, string outPath, bool forceRebuild, int maxSize)
    {
        if (!File.Exists(glossPath)) return;
        PackMask(metalOrSpecPath, glossPath, outPath, forceRebuild, maxSize, invertAlphaInput: false);
    }

    private static void PackMask(string rPath, string aPath, string outPath, bool forceRebuild, int maxSize, bool invertAlphaInput)
    {
        if (forceRebuild || !File.Exists(outPath))
        {
            Texture2D aTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D rTex = !string.IsNullOrEmpty(rPath) && File.Exists(rPath) ? new Texture2D(2, 2, TextureFormat.RGBA32, false, true) : null;
            Texture2D packed = null;
            try
            {
                ImageConversion.LoadImage(aTex, File.ReadAllBytes(aPath));
                if (rTex != null) ImageConversion.LoadImage(rTex, File.ReadAllBytes(rPath));

                int w = Mathf.Min(rTex != null ? Mathf.Max(rTex.width, aTex.width) : aTex.width, maxSize);
                int h = Mathf.Min(rTex != null ? Mathf.Max(rTex.height, aTex.height) : aTex.height, maxSize);
                int aw = aTex.width, ah = aTex.height;
                int rw = rTex != null ? rTex.width : 1, rh = rTex != null ? rTex.height : 1;
                Color32[] aPix = aTex.GetPixels32();
                Color32[] rPix = rTex != null ? rTex.GetPixels32() : null;
                Color32[] outPix = new Color32[w * h];

                for (int y = 0; y < h; y++)
                {
                    int ay = Mathf.Clamp((y * ah) / h, 0, ah - 1);
                    int ry = Mathf.Clamp((y * rh) / h, 0, rh - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int ax = Mathf.Clamp((x * aw) / w, 0, aw - 1);
                        int rx = Mathf.Clamp((x * rw) / w, 0, rw - 1);
                        byte m = rPix != null ? rPix[ry * rw + rx].r : (byte)0;
                        byte rawA = aPix[ay * aw + ax].r;
                        byte s = invertAlphaInput ? (byte)(255 - rawA) : rawA;
                        outPix[y * w + x] = new Color32(m, m, m, s);
                    }
                }

                packed = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(outPix);
                packed.Apply(false, false);
                File.WriteAllBytes(outPath, ImageConversion.EncodeToPNG(packed));
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(aTex);
                if (rTex != null) UnityEngine.Object.DestroyImmediate(rTex);
                if (packed != null) UnityEngine.Object.DestroyImmediate(packed);
            }
        }
        ConfigureTexture(outPath, false, false, maxSize);
    }

    private static Material CreateOrUpdateUrpLitMat(
        string matPath, Shader shader,
        string albedoPath, string normalPath, string maskPath, string aoPath,
        Color baseColor, float metallic, float smoothness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        Texture2D albedo = LoadTex(albedoPath);
        Texture2D normal = LoadTex(normalPath);
        Texture2D mask = LoadTex(maskPath);
        Texture2D ao = LoadTex(aoPath);

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        mat.mainTexture = albedo;

        if (mat.HasProperty("_BumpMap") && normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
        }

        if (mat.HasProperty("_MetallicGlossMap") && mask != null)
        {
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (mat.HasProperty("_OcclusionMap") && ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.85f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D LoadTex(string path)
    {
        return !string.IsNullOrEmpty(path) && File.Exists(path) ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null;
    }

    private static List<AnimationClip> LoadAllClips(string fbxPath)
    {
        var result = new List<AnimationClip>();
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(c);
            }
        }
        return result;
    }

    private static Avatar LoadFbxAvatar(string fbxPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar a) return a;
        }
        return null;
    }

    private static AnimationClip FindClip(List<AnimationClip> clips, string[] suffixes)
    {
        for (int s = 0; s < suffixes.Length; s++)
        {
            string key = suffixes[s];
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i].name.EndsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    return clips[i];
                }
            }
        }
        for (int s = 0; s < suffixes.Length; s++)
        {
            string key = suffixes[s];
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i].name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return clips[i];
                }
            }
        }
        return null;
    }

    private static AnimatorController BuildFpsAnimatorController(
        string controllerPath, bool forceRebuild,
        AnimationClip drawClip, AnimationClip idleClip, AnimationClip walkClip, AnimationClip runClip,
        AnimationClip shootClip, AnimationClip reloadClip, AnimationClip reloadEmptyClip, AnimationClip inspectClip)
    {
        if (forceRebuild && File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("ReloadEmpty", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Watch", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Take", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        if (walkClip != null)
        {
            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;
            AddBoolTr(idleState, walkState, "IsMoving", true, 0.12f);
            AddBoolTr(walkState, idleState, "IsMoving", false, 0.14f);

            if (runClip != null)
            {
                AnimatorState runState = sm.AddState("Run");
                runState.motion = runClip;
                AddBoolTr(walkState, runState, "IsSprinting", true, 0.10f);
                AddBoolTr(runState, walkState, "IsSprinting", false, 0.12f);

                AnimatorStateTransition i2r = idleState.AddTransition(runState);
                i2r.hasExitTime = false;
                i2r.duration = 0.10f;
                i2r.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
                i2r.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");

                AddBoolTr(runState, idleState, "IsMoving", false, 0.14f);
            }
        }

        if (drawClip != null) { var s = sm.AddState("Take"); s.motion = drawClip; AddExitIdle(s, idleState, 0.90f, 0.10f); AddAnyTrig(sm, s, "Take", 0.04f, false); }
        if (shootClip != null) { var s = sm.AddState("Shoot"); s.motion = shootClip; AddExitIdle(s, idleState, 0.85f, 0.08f); AddAnyTrig(sm, s, "Shoot", 0.02f, true); }
        if (reloadClip != null) { var s = sm.AddState("Reload"); s.motion = reloadClip; AddExitIdle(s, idleState, 0.94f, 0.10f); AddAnyTrig(sm, s, "Reload", 0.06f, false); }
        if (reloadEmptyClip != null) { var s = sm.AddState("ReloadEmpty"); s.motion = reloadEmptyClip; AddExitIdle(s, idleState, 0.94f, 0.10f); AddAnyTrig(sm, s, "ReloadEmpty", 0.06f, false); }
        if (inspectClip != null) { var s = sm.AddState("Watch"); s.motion = inspectClip; AddExitIdle(s, idleState, 0.92f, 0.12f); AddAnyTrig(sm, s, "Watch", 0.08f, false); }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void AddBoolTr(AnimatorState from, AnimatorState to, string p, bool val, float dur)
    {
        var tr = from.AddTransition(to);
        tr.hasExitTime = false;
        tr.duration = dur;
        tr.AddCondition(val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, p);
    }

    private static void AddExitIdle(AnimatorState from, AnimatorState idle, float exit, float dur)
    {
        var tr = from.AddTransition(idle);
        tr.hasExitTime = true;
        tr.exitTime = exit;
        tr.duration = dur;
    }

    private static void AddAnyTrig(AnimatorStateMachine sm, AnimatorState dst, string trig, float dur, bool self)
    {
        var tr = sm.AddAnyStateTransition(dst);
        tr.hasExitTime = false;
        tr.duration = dur;
        tr.canTransitionToSelf = self;
        tr.AddCondition(AnimatorConditionMode.If, 0f, trig);
    }

    private static void BuildCalibratedViewmodelPrefab(
        string fbxPath, string prefabPath, string rootName,
        AnimatorController controller, AnimationClip idleClip, AnimationClip reloadFastClip, AnimationClip reloadEmptyClip,
        bool hasDraw, bool hasWalk, bool hasRun, bool hasInspect, bool hasEmptyReload,
        float targetWeaponLength, float sightTopDrop, float maxRigScale, float adsForwardZ,
        Vector3 sprintLocalPos, Vector3 sprintLocalEuler,
        Dictionary<string, Material> matMap, Material fallbackMat, string weaponBoneKey, bool forceRebuild,
        bool calibrateAkSights = false, string trimArmCuffsMeshPath = null, Material tritiumSightMat = null, float adsYOffset = 0f)
    {
        if (forceRebuild && File.Exists(prefabPath)) AssetDatabase.DeleteAsset(prefabPath);

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null) return;

        GameObject root = new GameObject(rootName);
        try
        {
            GameObject modelChild = PrefabUtility.InstantiatePrefab(fbx) as GameObject ?? UnityEngine.Object.Instantiate(fbx);
            modelChild.name = rootName + "_Rig";
            modelChild.transform.SetParent(root.transform, false);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            Transform eyeNode = FindTransformIgnoreCase(modelChild.transform, "Head_Cam")
                ?? FindTransformIgnoreCase(modelChild.transform, "Camera");

            CleanNonEssentialComponents(modelChild.transform);
            AssignRendererMaterials(modelChild.transform, matMap, fallbackMat, true);

            if (!string.IsNullOrEmpty(trimArmCuffsMeshPath))
            {
                BakeCleanUpperArmCuffMesh(modelChild.transform, trimArmCuffsMeshPath);
            }

            Animator anim = modelChild.GetComponent<Animator>();
            if (anim == null) anim = modelChild.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Avatar'ni aniq bog'laymiz — aks holda Shoot/Reload kliplari runtime'da suyaklarni harakatlantirmaydi:
            Avatar fbxAvatar = LoadFbxAvatar(fbxPath);
            if (fbxAvatar != null && anim.avatar != fbxAvatar)
            {
                anim.avatar = fbxAvatar;
            }

            Transform weaponBone = FindTransformExactIgnoreCase(modelChild.transform, weaponBoneKey)
                ?? FindTransformIgnoreCase(modelChild.transform, "Body")
                ?? FindTransformIgnoreCase(modelChild.transform, "Rif")
                ?? modelChild.transform;

            Vector3 adsLocalPos = new Vector3(-0.06f, 0.04f, -0.02f);
            Vector3 adsLocalEuler = Vector3.zero;
            Vector3 muzzleLocalPos = new Vector3(0.06f, -0.05f, 0.65f);
            Vector3 ejectLocalPos = new Vector3(0.09f, -0.04f, 0.30f);

            GameObject muzzleObj = new GameObject("MuzzlePoint");
            GameObject ejectObj = new GameObject("EjectionPort");

            if (idleClip != null)
            {
                try
                {
                    AnimationMode.StartAnimationMode();
                    SampleClip(modelChild, idleClip);

                    Transform t = modelChild.transform;
                    t.rotation = ComputeAuthorRigAlignment(t) * t.rotation;
                    SampleClip(modelChild, idleClip);

                    // Jonli SkinnedMesh vertexlaridan aniq o'lcham olamiz (r.bounds kechikmasligi uchun):
                    if (TryGetSampledWeaponVertexBounds(t, root.transform, out Bounds bScaled, out _, out _))
                    {
                        float longest = Mathf.Max(bScaled.size.x, bScaled.size.y, bScaled.size.z);
                        if (longest > 0.01f)
                        {
                            float factor = Mathf.Clamp(targetWeaponLength / longest, 0.45f, maxRigScale);
                            t.localScale *= factor;
                            SampleClip(modelChild, idleClip);
                        }
                    }

                    if (eyeNode != null)
                    {
                        t.position -= eyeNode.position;
                        SampleClip(modelChild, idleClip);
                        t.localPosition += new Vector3(0.005f, -0.045f, -0.015f);
                        SampleClip(modelChild, idleClip);
                    }
                    else
                    {
                        t.localPosition += new Vector3(0.005f, -0.045f, 0.005f);
                        SampleClip(modelChild, idleClip);
                    }

                    // Call of Duty hipfire tekshiruvi: qurol ekran ostiga tushib ketmasin va ko'zga tiqilmasin!
                    if (TryGetSampledWeaponVertexBounds(t, root.transform, out Bounds bEye, out _, out _))
                    {
                        Vector3 shift = Vector3.zero;
                        if (bEye.max.y > -0.020f) shift.y = (-0.042f) - bEye.max.y;
                        else if (bEye.max.y < -0.145f) shift.y = (-0.052f) - bEye.max.y;

                        if (bEye.center.z < 0.22f) shift.z = 0.28f - bEye.center.z;
                        else if (bEye.center.z > 0.75f) shift.z = 0.50f - bEye.center.z;

                        if (bEye.center.x < 0.01f || bEye.center.x > 0.24f) shift.x = 0.065f - bEye.center.x;

                        if (shift.sqrMagnitude > 0.00001f)
                        {
                            t.localPosition += shift;
                            SampleClip(modelChild, idleClip);
                        }
                    }

                    if (calibrateAkSights)
                    {
                        SampleClipAt(modelChild, idleClip, idleClip.length * 0.4f);
                    }

                    if (TryGetSampledWeaponVertexBounds(t, root.transform, out Bounds finalB, out float topRailX, out List<Vector3> sampledVerts))
                    {
                        if (calibrateAkSights && TryCalibrateAkIronSights(
                                sampledVerts, finalB, adsForwardZ,
                                out Vector3 akAdsPos, out Vector3 akAdsEuler, out Vector3 frontPipRootPos))
                        {
                            adsLocalPos = akAdsPos;
                            adsLocalEuler = akAdsEuler;
                            CreateAkFrontSightPip(weaponBone, root.transform, frontPipRootPos, tritiumSightMat);
                        }
                        else
                        {
                            float sightY = finalB.max.y - sightTopDrop;
                            float adsX = Mathf.Clamp(-topRailX, -0.14f, -0.012f);
                            float adsY = Mathf.Clamp(-sightY, 0.015f, 0.135f) + adsYOffset;
                            adsLocalPos = new Vector3(adsX, adsY, adsForwardZ);
                        }

                        float barrelY = Mathf.Lerp(finalB.min.y, finalB.max.y, 0.76f);
                        muzzleLocalPos = new Vector3(topRailX, barrelY, finalB.max.z + 0.012f);
                        ejectLocalPos = new Vector3(finalB.max.x + 0.01f, barrelY + 0.01f, Mathf.Lerp(finalB.min.z, finalB.max.z, 0.44f));
                        Debug.Log($"[NewWeaponsAutoSetup] {rootName}: scale={t.localScale.x:F3} rigPos={t.localPosition:F3} finalB={finalB} ads={adsLocalPos:F3} adsEuler={adsLocalEuler:F2} muzzle={muzzleLocalPos:F3}");
                    }

                    muzzleObj.transform.position = root.transform.TransformPoint(muzzleLocalPos);
                    muzzleObj.transform.rotation = root.transform.rotation;
                    muzzleObj.transform.SetParent(weaponBone, true);

                    ejectObj.transform.position = root.transform.TransformPoint(ejectLocalPos);
                    ejectObj.transform.rotation = root.transform.rotation;
                    ejectObj.transform.SetParent(weaponBone, true);
                }
                finally
                {
                    if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                }
            }
            else
            {
                muzzleObj.transform.SetParent(weaponBone, false);
                muzzleObj.transform.localPosition = muzzleLocalPos;
                ejectObj.transform.SetParent(weaponBone, false);
                ejectObj.transform.localPosition = ejectLocalPos;
            }

            FpsViewmodelRig rig = root.AddComponent<FpsViewmodelRig>();
            rig.animator = anim;
            rig.muzzlePoint = muzzleObj.transform;
            rig.ejectionPort = ejectObj.transform;
            rig.hipLocalPos = Vector3.zero;
            rig.adsLocalPos = adsLocalPos;
            rig.adsLocalEuler = adsLocalEuler;
            rig.sprintLocalPos = sprintLocalPos;
            rig.sprintLocalEuler = sprintLocalEuler;
            rig.reloadDuration = reloadFastClip != null ? Mathf.Max(0.8f, reloadFastClip.length) : 2.0f;
            rig.reloadEmptyDuration = reloadEmptyClip != null ? Mathf.Max(0.8f, reloadEmptyClip.length) : rig.reloadDuration;
            rig.hasEmptyReload = hasEmptyReload;
            rig.hasWalkAnim = hasWalk;
            rig.hasRunAnim = hasRun;
            rig.hasInspectAnim = hasInspect;
            rig.hasDrawAnim = hasDraw;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void BuildWorldWeaponPrefab(
        string fbxPath, string prefabPath, string meshAssetPrefix, string rootName,
        AnimationClip idleClip, float targetLength,
        Dictionary<string, Material> matMap, Material fallbackMat, bool forceRebuild)
    {
        if (forceRebuild && File.Exists(prefabPath)) AssetDatabase.DeleteAsset(prefabPath);

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null) return;

        GameObject tempRoot = new GameObject("TempWorldExtract");
        GameObject finalRoot = new GameObject(rootName);

        try
        {
            GameObject modelChild = UnityEngine.Object.Instantiate(fbx, tempRoot.transform);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            CleanNonEssentialComponents(modelChild.transform);
            AssignRendererMaterials(modelChild.transform, matMap, fallbackMat, false);

            try
            {
                if (idleClip != null)
                {
                    AnimationMode.StartAnimationMode();
                    SampleClip(modelChild, idleClip);
                }
                modelChild.transform.rotation = ComputeAuthorRigAlignment(modelChild.transform) * modelChild.transform.rotation;
                if (idleClip != null) SampleClip(modelChild, idleClip);

                Renderer[] allRends = modelChild.GetComponentsInChildren<Renderer>(true);
                var gunRends = new List<Renderer>();
                Bounds totalBounds = default;
                bool hasB = false;

                for (int i = 0; i < allRends.Length; i++)
                {
                    Renderer r = allRends[i];
                    if (r == null) continue;
                    if (IsExcludedWeaponMesh(r.name)) continue;
                    gunRends.Add(r);
                    Bounds rb = r.bounds;
                    if (!hasB) { totalBounds = rb; hasB = true; }
                    else totalBounds.Encapsulate(rb);
                }

                if (hasB && gunRends.Count > 0)
                {
                    GameObject holder = new GameObject("Model");
                    holder.transform.SetParent(finalRoot.transform, false);
                    holder.transform.localPosition = Vector3.zero;
                    holder.transform.localRotation = Quaternion.identity;
                    holder.transform.localScale = Vector3.one;

                    for (int i = 0; i < gunRends.Count; i++)
                    {
                        Renderer r = gunRends[i];
                        string assetPath = $"{meshAssetPrefix}_{i}.asset";
                        if (forceRebuild && File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);

                        GameObject partObj = new GameObject("Part_" + i);
                        partObj.transform.SetParent(holder.transform, false);

                        MeshFilter mf = partObj.AddComponent<MeshFilter>();
                        MeshRenderer mr = partObj.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = r.sharedMaterials;
                        mr.shadowCastingMode = ShadowCastingMode.On;

                        if (r is SkinnedMeshRenderer smr)
                        {
                            // BakeMesh(baked, false) allaqachon metr o'lchamda chiqaradi, shuning uchun localScale = 1 qo'yamiz (100 emas!):
                            Mesh baked = new Mesh { name = $"{rootName}_Part{i}" };
                            smr.BakeMesh(baked, false);
                            baked.RecalculateBounds();
                            AssetDatabase.CreateAsset(baked, assetPath);
                            mf.sharedMesh = baked;

                            partObj.transform.localPosition = smr.transform.position;
                            partObj.transform.localRotation = smr.transform.rotation;
                            partObj.transform.localScale = Vector3.one;
                        }
                        else if (r is MeshRenderer staticMr)
                        {
                            MeshFilter srcMf = staticMr.GetComponent<MeshFilter>();
                            if (srcMf != null && srcMf.sharedMesh != null)
                            {
                                mf.sharedMesh = srcMf.sharedMesh;
                                partObj.transform.localPosition = staticMr.transform.position;
                                partObj.transform.localRotation = staticMr.transform.rotation;
                                partObj.transform.localScale = Vector3.one;
                            }
                        }
                    }

                    // Haqiqiy yaratilgan MeshRenderer bounds bo'yicha markazlash va targetLength ga aniq keltirish:
                    if (TryGetWeaponRendererBounds(holder.transform, out Bounds rawB))
                    {
                        for (int c = 0; c < holder.transform.childCount; c++)
                        {
                            holder.transform.GetChild(c).localPosition -= rawB.center;
                        }
                        if (rawB.size.x > rawB.size.z * 1.15f)
                        {
                            holder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        }
                        if (TryGetWeaponRendererBounds(holder.transform, out Bounds rotB))
                        {
                            float longest = Mathf.Max(rotB.size.x, rotB.size.y, rotB.size.z);
                            if (longest > 0.001f)
                            {
                                holder.transform.localScale = Vector3.one * (targetLength / longest);
                            }
                        }
                    }

                    TryGetWeaponRendererBounds(finalRoot.transform, out Bounds finalB);
                    GameObject muz = new GameObject("MuzzlePoint");
                    muz.transform.SetParent(finalRoot.transform, false);
                    muz.transform.localPosition = new Vector3(0f, finalB.extents.y * 0.35f, Mathf.Max(0.10f, finalB.extents.z));

                    GameObject leftGrip = new GameObject("LeftHandGrip");
                    leftGrip.transform.SetParent(finalRoot.transform, false);
                    leftGrip.transform.localPosition = new Vector3(-0.04f, -0.02f, targetLength * 0.22f);
                }
            }
            finally
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            }

            PrefabUtility.SaveAsPrefabAsset(finalRoot, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tempRoot);
            UnityEngine.Object.DestroyImmediate(finalRoot);
        }
    }

    private static Quaternion ComputeAuthorRigAlignment(Transform root)
    {
        Transform armL = FindTransformExactIgnoreCase(root, "Arm_L");
        Transform armR = FindTransformExactIgnoreCase(root, "Arm_R");
        Transform handL = FindTransformExactIgnoreCase(root, "Hand_L");
        Transform handR = FindTransformExactIgnoreCase(root, "Hand_R");
        Transform headCam = FindTransformIgnoreCase(root, "Head_Cam") ?? FindTransformIgnoreCase(root, "Camera");

        if (armL != null && armR != null && handL != null && handR != null)
        {
            Vector3 rightDir = (armR.position - armL.position).normalized;
            Vector3 shoulderMid = 0.5f * (armL.position + armR.position);
            Vector3 handsMid = 0.5f * (handL.position + handR.position);
            Vector3 roughFwd = (handsMid - shoulderMid).normalized;

            Vector3 upDir = Vector3.Cross(roughFwd, rightDir);
            if (upDir.sqrMagnitude > 0.0001f)
            {
                upDir.Normalize();
                if (headCam != null && Vector3.Dot(upDir, headCam.position - shoulderMid) < 0f)
                {
                    upDir = -upDir;
                }
                Vector3 fwdDir = Vector3.Cross(rightDir, upDir).normalized;
                if (fwdDir.sqrMagnitude > 0.0001f)
                {
                    return Quaternion.Inverse(Quaternion.LookRotation(fwdDir, upDir));
                }
            }
        }
        return Quaternion.identity;
    }

    private static bool IsExcludedWeaponMesh(string name)
    {
        if (string.IsNullOrEmpty(name)) return true;
        return name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("mag_2", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("mag2", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Material GetOrCreateTritiumSightMaterial(string matPath)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (unlit == null) return null;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(unlit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader != unlit)
        {
            mat.shader = unlit;
        }

        Color glow = new Color(0.55f, 1.0f, 0.46f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glow);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", glow);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void BakeCleanUpperArmCuffMesh(Transform modelRoot, string assetPath)
    {
        SkinnedMeshRenderer[] smrs = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            if (smr == null || smr.sharedMesh == null) continue;
            bool isArm = smr.name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isArm && smr.sharedMaterial != null)
            {
                isArm = smr.sharedMaterial.name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (!isArm) continue;

            if (FpsViewmodelRig.TryTrimUpperArmShoulderTriangles(smr.sharedMesh, smr.bones, out Mesh cleanMesh))
            {
                if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
                AssetDatabase.CreateAsset(cleanMesh, assetPath);
                smr.sharedMesh = cleanMesh;
            }
        }
    }

    private static bool TryCalibrateAkIronSights(
        List<Vector3> verts, Bounds bounds, float adsForwardZ,
        out Vector3 adsPos, out Vector3 adsEuler, out Vector3 frontPipRootPos)
    {
        adsPos = Vector3.zero;
        adsEuler = Vector3.zero;
        frontPipRootPos = Vector3.zero;
        if (verts == null || verts.Count < 32) return false;

        float minZ = bounds.min.z;
        float lenZ = Mathf.Max(0.1f, bounds.size.z);

        if (!TrySampleTopRidgeSlice(verts, minZ + 0.46f * lenZ, minZ + 0.56f * lenZ, 0.0045f,
                out float rearX, out float rearMaxY, out float rearZ)) return false;
        if (!TrySampleTopRidgeSlice(verts, minZ + 0.79f * lenZ, minZ + 0.89f * lenZ, 0.0055f,
                out float frontX, out float frontMaxY, out float frontZ)) return false;

        float dz = Mathf.Max(0.05f, frontZ - rearZ);
        float yawDeg = Mathf.Clamp(-Mathf.Atan2(frontX - rearX, dz) * Mathf.Rad2Deg, -3.5f, 3.5f);
        adsEuler = new Vector3(0f, yawDeg, 0f);

        float aimY = rearMaxY - 0.0020f;
        Vector3 rotAim = Quaternion.Euler(adsEuler) * new Vector3(rearX, aimY, rearZ);
        adsPos = new Vector3(
            Mathf.Clamp(-rotAim.x, -0.14f, -0.008f),
            Mathf.Clamp(-rotAim.y, 0.015f, 0.135f),
            adsForwardZ);

        float pipY = Mathf.Min(frontMaxY - 0.0008f, rearMaxY - 0.0012f);
        frontPipRootPos = new Vector3(frontX, pipY, frontZ);
        return true;
    }

    private static bool TrySampleTopRidgeSlice(
        List<Vector3> verts, float zMin, float zMax, float crestWindow,
        out float avgX, out float maxY, out float avgZ)
    {
        avgX = 0f;
        avgZ = 0f;
        maxY = float.MinValue;
        for (int i = 0; i < verts.Count; i++)
        {
            Vector3 v = verts[i];
            if (v.z >= zMin && v.z <= zMax && v.y > maxY)
            {
                maxY = v.y;
            }
        }
        if (maxY == float.MinValue) return false;

        double sx = 0, sz = 0;
        int cnt = 0;
        float thresh = maxY - crestWindow;
        for (int i = 0; i < verts.Count; i++)
        {
            Vector3 v = verts[i];
            if (v.z >= zMin && v.z <= zMax && v.y >= thresh)
            {
                sx += v.x;
                sz += v.z;
                cnt++;
            }
        }
        if (cnt == 0) return false;
        avgX = (float)(sx / cnt);
        avgZ = (float)(sz / cnt);
        return true;
    }

    private static void CreateAkFrontSightPip(Transform weaponBone, Transform spaceRoot, Vector3 rootLocalPos, Material mat)
    {
        if (weaponBone == null || spaceRoot == null) return;
        GameObject pip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pip.name = "TritiumFrontSightPip";
        Collider col = pip.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        MeshRenderer mr = pip.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mat != null) mr.sharedMaterial = mat;
        }

        pip.transform.position = spaceRoot.TransformPoint(rootLocalPos);
        pip.transform.rotation = spaceRoot.rotation;
        pip.transform.localScale = Vector3.one * 0.0014f;
        pip.transform.SetParent(weaponBone, true);
    }

    private static bool TryGetSampledWeaponVertexBounds(Transform modelRoot, Transform spaceRoot, out Bounds combined, out float topRailCenterX, out List<Vector3> topPoints)
    {
        combined = default;
        bool hasAny = false;
        topPoints = new List<Vector3>(128);
        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || IsExcludedWeaponMesh(r.name)) continue;

            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
            {
                Mesh baked = new Mesh();
                try
                {
                    smr.BakeMesh(baked, false);
                    Vector3[] verts = baked.vertices;
                    Vector3 smrPos = smr.transform.localPosition * modelRoot.localScale.x;
                    Quaternion smrRot = smr.transform.localRotation;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        // BakeMesh(false) allaqachon modelRoot.localScale ni qo'llab beradi — ikki marta ko'paytirmaymiz!
                        Vector3 inModel = smrPos + smrRot * verts[v];
                        Vector3 worldP = modelRoot.localPosition + modelRoot.localRotation * inModel;
                        if (!hasAny) { combined = new Bounds(worldP, Vector3.zero); hasAny = true; }
                        else combined.Encapsulate(worldP);
                        topPoints.Add(worldP);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(baked);
                }
            }
            else if (!hasAny) { combined = r.bounds; hasAny = true; }
            else combined.Encapsulate(r.bounds);
        }

        topRailCenterX = combined.center.x;
        if (hasAny && topPoints.Count > 0)
        {
            float yThresh = combined.max.y - 0.012f;
            double sumX = 0;
            int cnt = 0;
            for (int i = 0; i < topPoints.Count; i++)
            {
                if (topPoints[i].y >= yThresh)
                {
                    sumX += topPoints[i].x;
                    cnt++;
                }
            }
            if (cnt > 0) topRailCenterX = (float)(sumX / cnt);
        }
        return hasAny;
    }

    private static void SampleClipAt(GameObject target, AnimationClip clip, float time)
    {
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(target, clip, time);
        AnimationMode.EndSampling();
    }

    private static bool TryGetWeaponRendererBounds(Transform root, out Bounds combined)
    {
        combined = default;
        bool hasAny = false;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || IsExcludedWeaponMesh(r.name)) continue;

            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
            }
            Bounds rb = r.bounds;
            if (rb.size.sqrMagnitude <= 0.000001f) continue;

            if (!hasAny) { combined = rb; hasAny = true; }
            else combined.Encapsulate(rb);
        }
        return hasAny;
    }

    private static void SampleClip(GameObject target, AnimationClip clip)
    {
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(target, clip, 0f);
        AnimationMode.EndSampling();
    }

    private static void CleanNonEssentialComponents(Transform root)
    {
        foreach (Camera c in root.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (Light l in root.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l);
        foreach (AudioListener a in root.GetComponentsInChildren<AudioListener>(true)) UnityEngine.Object.DestroyImmediate(a);
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
    }

    private static void AssignRendererMaterials(Transform root, Dictionary<string, Material> matMap, Material fallbackMat, bool disableShadows)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (disableShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;

            Material[] cur = r.sharedMaterials;
            Material[] nxt = new Material[cur.Length];
            for (int m = 0; m < cur.Length; m++)
            {
                string matName = cur[m] != null ? cur[m].name.ToLowerInvariant() : string.Empty;
                string rendName = r.name.ToLowerInvariant();
                Material matched = fallbackMat;
                bool found = false;
                if (!string.IsNullOrEmpty(matName))
                {
                    foreach (var kv in matMap)
                    {
                        if (kv.Value != null && matName.Contains(kv.Key.ToLowerInvariant()))
                        {
                            matched = kv.Value;
                            found = true;
                            break;
                        }
                    }
                }
                if (!found)
                {
                    foreach (var kv in matMap)
                    {
                        if (kv.Value != null && rendName.Contains(kv.Key.ToLowerInvariant()))
                        {
                            matched = kv.Value;
                            break;
                        }
                    }
                }
                nxt[m] = matched;
            }
            r.sharedMaterials = nxt;
        }
    }

    private static Transform FindTransformExactIgnoreCase(Transform root, string exact)
    {
        if (string.Equals(root.name, exact, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindTransformExactIgnoreCase(root.GetChild(i), exact);
            if (f != null) return f;
        }
        return null;
    }

    private static Transform FindTransformIgnoreCase(Transform root, string key)
    {
        if (root.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindTransformIgnoreCase(root.GetChild(i), key);
            if (f != null) return f;
        }
        return null;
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
