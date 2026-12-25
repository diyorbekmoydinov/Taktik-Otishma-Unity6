#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Harbiy personaj (Soldier.fbx), 18 ta Pro Rifle Pack animatsiyasi, URP materiallar,
/// Animator Controller va SoldierVisual prefabini avtomatik sozlovchi Editor yordamchisi.
/// </summary>
[InitializeOnLoad]
public static class SoldierRigAutoSetup
{
    private const string SoldierFbxPath = "Assets/Models/Player/Soldier.fbx";
    private const string TexturesFolder = "Assets/Models/Player/Textures";
    private const string MaterialsFolder = "Assets/Models/Player/Materials";
    private const string AnimFolder = "Assets/Animations/Player";
    private const string ProRifleAvatarFbxPath = "Assets/Animations/Player/ProRifleAvatarSource.fbx";
    private const string ResourcesPlayerFolder = "Assets/Resources/Player";
    private const string ControllerPath = "Assets/Resources/Player/PlayerAnimator.controller";
    private const string UpperBodyMaskPath = "Assets/Resources/Player/SoldierUpperBodyMask.mask";
    private const string PrefabPath = "Assets/Resources/Player/SoldierVisual.prefab";
    private const string SessionKey = "SoldierRigAutoSetup_Done_v12";
    private const string VersionPrefKey = "SciFiShooter_SetupVersion";
    private const int CurrentSetupVersion = 12;

    private readonly struct ClipSpec
    {
        public readonly string FileName;
        public readonly bool IsLooping;
        public readonly bool IsAirLoop;
        public readonly bool UseProRifleAvatar;

        public ClipSpec(string fileName, bool isLooping, bool isAirLoop = false, bool useProRifleAvatar = true)
        {
            FileName = fileName;
            IsLooping = isLooping;
            IsAirLoop = isAirLoop;
            UseProRifleAvatar = useProRifleAvatar;
        }
    }

    private static readonly ClipSpec[] ClipSpecs =
    {
        new ClipSpec("idle_relaxed.fbx", true, false, false),
        new ClipSpec("idle_aiming.fbx", true),
        new ClipSpec("walk_forward.fbx", true, false, false),
        new ClipSpec("walk_backward.fbx", true, false, false),
        new ClipSpec("walk_left.fbx", true, false, false),
        new ClipSpec("walk_right.fbx", true, false, false),
        new ClipSpec("run_forward.fbx", true, false, false),
        new ClipSpec("run_backward.fbx", true, false, false),
        new ClipSpec("run_left.fbx", true, false, false),
        new ClipSpec("run_right.fbx", true, false, false),
        new ClipSpec("run_backward_left.fbx", true, false, false),
        new ClipSpec("sprint_forward.fbx", true, false, false),
        new ClipSpec("crouch_idle_relaxed.fbx", true),
        new ClipSpec("crouch_idle.fbx", true),
        new ClipSpec("crouch_forward.fbx", true),
        new ClipSpec("crouch_backward.fbx", true),
        new ClipSpec("crouch_left.fbx", true),
        new ClipSpec("crouch_right.fbx", true),
        new ClipSpec("jump_up.fbx", false, true),
        new ClipSpec("jump_loop.fbx", true, true),
        new ClipSpec("jump_down.fbx", false, false),
        new ClipSpec("death_front.fbx", false, false),
        new ClipSpec("talking.fbx", true, false, false),
        new ClipSpec("death_back.fbx", false, false, false),
        new ClipSpec("reload_standing.fbx", false, false, false),
        new ClipSpec("fire_standing.fbx", false, false, false),
        new ClipSpec("throw_grenade.fbx", false, false, false),
        new ClipSpec("melee_strike.fbx", false, false, false),
        new ClipSpec("equip_rifle.fbx", false, false, false),
        new ClipSpec("holster_rifle.fbx", false, false, false),
        new ClipSpec("hit_reaction.fbx", false, false, false),
        new ClipSpec("turn_left.fbx", false, false, false),
        new ClipSpec("turn_right.fbx", false, false, false),
        new ClipSpec("entering_car.fbx", false, false, false)
    };

    static SoldierRigAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(SoldierFbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(VersionPrefKey, 0) < CurrentSetupVersion;
        if (File.Exists(PrefabPath) && File.Exists(ControllerPath) && !needsUpgrade) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(needsUpgrade);
    }

    [MenuItem("SciFi Shooter/Setup Soldier & Animations")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        if (!File.Exists(SoldierFbxPath))
        {
            Debug.LogError("[SoldierRigAutoSetup] Soldier.fbx topilmadi: " + SoldierFbxPath);
            return;
        }

        EnsureFolder(TexturesFolder);
        EnsureFolder(MaterialsFolder);
        EnsureFolder(ResourcesPlayerFolder);

        Avatar soldierAvatar = ConfigureSoldierModel();
        if (soldierAvatar == null)
        {
            Debug.LogError("[SoldierRigAutoSetup] Humanoid Avatar yaratib bo'lmadi: " + SoldierFbxPath);
            return;
        }

        Avatar proRifleAvatar = ConfigureProRifleAvatarSource(soldierAvatar);
        ConfigureAnimationClips(proRifleAvatar, forceRebuild);

        AnimatorController controller = BuildAnimatorController(forceRebuild);
        if (controller == null)
        {
            Debug.LogError("[SoldierRigAutoSetup] AnimatorController yaratib bo'lmadi.");
            return;
        }

        BuildSoldierVisualPrefab(soldierAvatar, controller);
        ConfigureRealAudioImports();

        EditorPrefs.SetInt(VersionPrefKey, CurrentSetupVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SoldierRigAutoSetup] Harbiy personaj, URP materiallar, 21 animatsiya (o'lish bilan) va haqiqiy audio tayyor!");

        if (File.Exists("Assets/Models/Weapons/AK74M/AK74M.fbx"))
        {
            WeaponAutoSetup.RunSetup(true);
        }
    }

    private static Avatar ConfigureSoldierModel()
    {
        ModelImporter importer = AssetImporter.GetAtPath(SoldierFbxPath) as ModelImporter;
        if (importer == null) return null;

        if (importer.animationType == ModelImporterAnimationType.Human &&
            importer.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel &&
            Directory.Exists(MaterialsFolder) &&
            Directory.GetFiles(MaterialsFolder, "*.mat").Length > 0)
        {
            UnityEngine.Object[] cachedAssets = AssetDatabase.LoadAllAssetsAtPath(SoldierFbxPath);
            for (int i = 0; i < cachedAssets.Length; i++)
            {
                Avatar cachedAvatar = cachedAssets[i] as Avatar;
                if (cachedAvatar != null) return cachedAvatar;
            }
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        try
        {
            importer.ExtractTextures(TexturesFolder);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SoldierRigAutoSetup] Tekstura chiqarishda ogohlantirish: " + ex.Message);
        }

        importer.SaveAndReimport();

        Dictionary<string, Texture2D> extractedTextures = LoadTexturesInFolder(TexturesFolder);
        EnsureNormalMapImports(extractedTextures);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(SoldierFbxPath);
        bool anyRemap = false;

        for (int i = 0; i < subAssets.Length; i++)
        {
            Material embeddedMat = subAssets[i] as Material;
            if (embeddedMat == null) continue;

            string safeName = SanitizeAssetName(embeddedMat.name);
            string matPath = MaterialsFolder + "/" + safeName + ".mat";
            Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (urpMat == null)
            {
                urpMat = new Material(urpLit);
                AssetDatabase.CreateAsset(urpMat, matPath);
            }
            else if (urpMat.shader != urpLit)
            {
                urpMat.shader = urpLit;
            }

            CopyMaterialPropertiesToUrp(embeddedMat, urpMat, extractedTextures);
            EditorUtility.SetDirty(urpMat);

            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embeddedMat), urpMat);
            anyRemap = true;
        }

        if (anyRemap)
        {
            importer.SaveAndReimport();
        }

        UnityEngine.Object[] updatedAssets = AssetDatabase.LoadAllAssetsAtPath(SoldierFbxPath);
        for (int i = 0; i < updatedAssets.Length; i++)
        {
            Avatar av = updatedAssets[i] as Avatar;
            if (av != null) return av;
        }

        return null;
    }

    private static void CopyMaterialPropertiesToUrp(
        Material src,
        Material dst,
        Dictionary<string, Texture2D> textures)
    {
        Color baseColor = Color.white;
        if (src.HasProperty("_BaseColor")) baseColor = src.GetColor("_BaseColor");
        else if (src.HasProperty("_Color")) baseColor = src.GetColor("_Color");

        if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", baseColor);
        if (dst.HasProperty("_Color")) dst.SetColor("_Color", baseColor);

        Texture baseMap = null;
        if (src.HasProperty("_BaseMap")) baseMap = src.GetTexture("_BaseMap");
        if (baseMap == null && src.HasProperty("_MainTex")) baseMap = src.GetTexture("_MainTex");
        if (baseMap == null) baseMap = FindMatchingTexture(textures, src.name, false);

        if (baseMap != null)
        {
            if (dst.HasProperty("_BaseMap")) dst.SetTexture("_BaseMap", baseMap);
            if (dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", baseMap);
        }

        Texture bumpMap = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
        if (bumpMap == null) bumpMap = FindMatchingTexture(textures, src.name, true);
        if (bumpMap != null && dst.HasProperty("_BumpMap"))
        {
            dst.SetTexture("_BumpMap", bumpMap);
            dst.EnableKeyword("_NORMALMAP");
        }

        if (dst.HasProperty("_Smoothness")) dst.SetFloat("_Smoothness", 0.25f);
        if (dst.HasProperty("_Metallic")) dst.SetFloat("_Metallic", 0.10f);
    }

    private static Dictionary<string, Texture2D> LoadTexturesInFolder(string folderPath)
    {
        Dictionary<string, Texture2D> dict = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null && !dict.ContainsKey(tex.name))
            {
                dict[tex.name] = tex;
            }
        }
        return dict;
    }

    private static void EnsureNormalMapImports(Dictionary<string, Texture2D> textures)
    {
        foreach (KeyValuePair<string, Texture2D> kv in textures)
        {
            string lower = kv.Key.ToLowerInvariant();
            if (!lower.Contains("normal") && !lower.Contains("nrm") && !lower.Contains("bump"))
            {
                continue;
            }

            string path = AssetDatabase.GetAssetPath(kv.Value);
            TextureImporter texImporter = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texImporter != null && texImporter.textureType != TextureImporterType.NormalMap)
            {
                texImporter.textureType = TextureImporterType.NormalMap;
                texImporter.SaveAndReimport();
            }
        }
    }

    private static Texture2D FindMatchingTexture(
        Dictionary<string, Texture2D> textures,
        string matName,
        bool wantNormal)
    {
        string cleanMat = matName.ToLowerInvariant().Replace("mat", "").Replace("_", "").Trim();
        Texture2D fallback = null;

        foreach (KeyValuePair<string, Texture2D> kv in textures)
        {
            string lower = kv.Key.ToLowerInvariant();
            bool isNormal = lower.Contains("normal") || lower.Contains("nrm") || lower.Contains("bump");
            if (isNormal != wantNormal) continue;

            if (fallback == null) fallback = kv.Value;
            if (!string.IsNullOrEmpty(cleanMat) && lower.Replace("_", "").Contains(cleanMat))
            {
                return kv.Value;
            }
        }

        return fallback;
    }

    private static Avatar ConfigureProRifleAvatarSource(Avatar fallbackAvatar)
    {
        if (!File.Exists(ProRifleAvatarFbxPath))
        {
            Debug.LogWarning("[SoldierRigAutoSetup] ProRifleAvatarSource.fbx topilmadi, Soldier avatari ishlatiladi.");
            return fallbackAvatar;
        }

        ModelImporter importer = AssetImporter.GetAtPath(ProRifleAvatarFbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning("[SoldierRigAutoSetup] ProRifleAvatarSource ModelImporter topilmadi.");
            return fallbackAvatar;
        }

        bool needsReimport =
            importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
            importer.materialImportMode != ModelImporterMaterialImportMode.None ||
            importer.importAnimation ||
            importer.importBlendShapes ||
            importer.importVisibility ||
            importer.importCameras ||
            importer.importLights;

        if (needsReimport)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
        }

        Avatar loadedAvatar = LoadValidHumanAvatar(ProRifleAvatarFbxPath);
        if (loadedAvatar == null && !needsReimport)
        {
            importer.SaveAndReimport();
            loadedAvatar = LoadValidHumanAvatar(ProRifleAvatarFbxPath);
        }

        if (loadedAvatar != null)
        {
            return loadedAvatar;
        }

        Debug.LogWarning("[SoldierRigAutoSetup] ProRifleAvatarSource avatari yaroqsiz, Soldier avatari ishlatiladi.");
        return fallbackAvatar;
    }

    private static Avatar LoadValidHumanAvatar(string assetPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            Avatar av = assets[i] as Avatar;
            if (av != null && av.isValid && av.isHuman)
            {
                return av;
            }
        }
        return null;
    }

    private static void ConfigureAnimationClips(Avatar proRifleAvatar, bool forceRebuild)
    {
        for (int i = 0; i < ClipSpecs.Length; i++)
        {
            ClipSpec spec = ClipSpecs[i];
            string path = AnimFolder + "/" + spec.FileName;
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[SoldierRigAutoSetup] Animatsiya fayli topilmadi: " + path);
                continue;
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            bool copyFromProRifle = spec.UseProRifleAvatar && proRifleAvatar != null;
            ModelImporterAvatarSetup desiredSetup = copyFromProRifle
                ? ModelImporterAvatarSetup.CopyFromOther
                : ModelImporterAvatarSetup.CreateFromThisModel;
            Avatar desiredSource = copyFromProRifle ? proRifleAvatar : null;

            string clipName = Path.GetFileNameWithoutExtension(spec.FileName);
            if (!forceRebuild &&
                importer.animationType == ModelImporterAnimationType.Human &&
                importer.avatarSetup == desiredSetup &&
                (!copyFromProRifle || importer.sourceAvatar == desiredSource) &&
                importer.materialImportMode == ModelImporterMaterialImportMode.None &&
                clips != null && clips.Length > 0 &&
                string.Equals(clips[0].name, clipName, StringComparison.Ordinal) &&
                clips[0].loopTime == spec.IsLooping &&
                !clips[0].lockRootPositionXZ)
            {
                continue;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = desiredSetup;
            importer.sourceAvatar = desiredSource;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;

            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            for (int c = 0; c < clips.Length; c++)
            {
                ModelImporterClipAnimation clip = clips[c];
                if (c == 0) clip.name = clipName;
                clip.loopTime = spec.IsLooping;
                clip.loopPose = spec.IsLooping;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = spec.IsAirLoop;
                clip.heightFromFeet = !spec.IsAirLoop;
                // MUHIM: lockRootPositionXZ = false bo'lsa Unity barcha XZ siljishni RootMotion'ga chiqaradi,
                // applyRootMotion = false bo'lgani uchun esa askar 100% o'z joyida (In-Place) qoladi va aqa-baqa siljimaydi!
                clip.lockRootPositionXZ = false;
                clip.keepOriginalPositionXZ = false;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static AnimatorController BuildAnimatorController(bool forceRebuild)
    {
        if (forceRebuild && File.Exists(ControllerPath))
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }
        else if (!forceRebuild && File.Exists(ControllerPath))
        {
            AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null) return existing;
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorControllerLayer[] layers = controller.layers;
        if (layers != null && layers.Length > 0)
        {
            layers[0].iKPass = true;
            controller.layers = layers;
        }

        AddParameter(controller, "MoveX", AnimatorControllerParameterType.Float, 0f, false);
        AddParameter(controller, "MoveZ", AnimatorControllerParameterType.Float, 0f, false);
        AddParameter(controller, "Speed", AnimatorControllerParameterType.Float, 0f, false);
        AddParameter(controller, "VerticalVel", AnimatorControllerParameterType.Float, 0f, false);
        AddParameter(controller, "IsGrounded", AnimatorControllerParameterType.Bool, 0f, true);
        AddParameter(controller, "IsCrouching", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "IsAiming", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "IsTalking", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "IsDead", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "IsBackDead", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "IsEnteringCar", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "TurnLeft", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "TurnRight", AnimatorControllerParameterType.Bool, 0f, false);
        AddParameter(controller, "Jump", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "Reload", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "Fire", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "ThrowGrenade", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "Melee", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "Equip", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "Holster", AnimatorControllerParameterType.Trigger, 0f, false);
        AddParameter(controller, "HitReact", AnimatorControllerParameterType.Trigger, 0f, false);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        BlendTree freeTree = Create2DBlendTree(controller, "LocomotionFreeBlend");
        if (LoadClip("idle_relaxed.fbx") != null)
            AddMotion(freeTree, "idle_relaxed.fbx", 0f, 0f);
        else
            AddMotion(freeTree, "idle_aiming.fbx", 0f, 0f);
        AddMotion(freeTree, "walk_forward.fbx", 0f, 0.5f);
        AddMotion(freeTree, "walk_backward.fbx", 0f, -0.5f);
        AddMotion(freeTree, "walk_left.fbx", -0.5f, 0f);
        AddMotion(freeTree, "walk_right.fbx", 0.5f, 0f);
        AddMotion(freeTree, "run_forward.fbx", 0f, 1.0f);
        AddMotion(freeTree, "run_backward.fbx", 0f, -1.0f);
        AddMotion(freeTree, "run_left.fbx", -1.0f, 0f);
        AddMotion(freeTree, "run_right.fbx", 1.0f, 0f);
        AddMotion(freeTree, "run_backward_left.fbx", -0.75f, -0.75f);
        AddMotion(freeTree, "sprint_forward.fbx", 0f, 1.75f);

        AnimatorState locomotionFree = sm.AddState("LocomotionFree", new Vector3(240f, 80f, 0f));
        locomotionFree.motion = freeTree;
        locomotionFree.iKOnFeet = true;
        sm.defaultState = locomotionFree;

        BlendTree aimTree = Create2DBlendTree(controller, "LocomotionAimBlend");
        AddMotion(aimTree, "idle_aiming.fbx", 0f, 0f);
        AddMotion(aimTree, "walk_forward.fbx", 0f, 0.5f);
        AddMotion(aimTree, "walk_backward.fbx", 0f, -0.5f);
        AddMotion(aimTree, "walk_left.fbx", -0.5f, 0f);
        AddMotion(aimTree, "walk_right.fbx", 0.5f, 0f);
        AddMotion(aimTree, "run_forward.fbx", 0f, 1.0f);
        AddMotion(aimTree, "run_backward.fbx", 0f, -1.0f);
        AddMotion(aimTree, "run_left.fbx", -1.0f, 0f);
        AddMotion(aimTree, "run_right.fbx", 1.0f, 0f);
        AddMotion(aimTree, "run_backward_left.fbx", -0.75f, -0.75f);

        AnimatorState locomotionAim = sm.AddState("LocomotionAim", new Vector3(240f, 200f, 0f));
        locomotionAim.motion = aimTree;
        locomotionAim.iKOnFeet = true;

        BlendTree crouchTree = Create2DBlendTree(controller, "CrouchBlend");
        AddMotion(crouchTree, "crouch_idle_relaxed.fbx", 0f, 0f);
        AddMotion(crouchTree, "crouch_forward.fbx", 0f, 1.0f);
        AddMotion(crouchTree, "crouch_backward.fbx", 0f, -1.0f);
        AddMotion(crouchTree, "crouch_left.fbx", -1.0f, 0f);
        AddMotion(crouchTree, "crouch_right.fbx", 1.0f, 0f);

        AnimatorState crouch = sm.AddState("Crouch", new Vector3(240f, 320f, 0f));
        crouch.motion = crouchTree;
        crouch.iKOnFeet = true;

        AnimatorState jumpUp = sm.AddState("JumpUp", new Vector3(560f, 40f, 0f));
        jumpUp.motion = LoadClip("jump_up.fbx");

        AnimatorState jumpLoop = sm.AddState("JumpLoop", new Vector3(560f, 160f, 0f));
        jumpLoop.motion = LoadClip("jump_loop.fbx");

        AnimatorState jumpLand = sm.AddState("JumpLand", new Vector3(560f, 280f, 0f));
        jumpLand.motion = LoadClip("jump_down.fbx");

        // LocomotionFree <-> LocomotionAim
        AnimatorStateTransition freeToAim = locomotionFree.AddTransition(locomotionAim);
        freeToAim.hasExitTime = false;
        freeToAim.duration = 0.12f;
        freeToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

        AnimatorStateTransition aimToFree = locomotionAim.AddTransition(locomotionFree);
        aimToFree.hasExitTime = false;
        aimToFree.duration = 0.14f;
        aimToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

        // LocomotionFree / LocomotionAim <-> Crouch
        AnimatorStateTransition freeToCrouch = locomotionFree.AddTransition(crouch);
        freeToCrouch.hasExitTime = false;
        freeToCrouch.duration = 0.14f;
        freeToCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

        AnimatorStateTransition aimToCrouch = locomotionAim.AddTransition(crouch);
        aimToCrouch.hasExitTime = false;
        aimToCrouch.duration = 0.14f;
        aimToCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

        AnimatorStateTransition crouchToAim = crouch.AddTransition(locomotionAim);
        crouchToAim.hasExitTime = false;
        crouchToAim.duration = 0.14f;
        crouchToAim.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");
        crouchToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

        AnimatorStateTransition crouchToFree = crouch.AddTransition(locomotionFree);
        crouchToFree.hasExitTime = false;
        crouchToFree.duration = 0.14f;
        crouchToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");
        crouchToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

        // AnyState -> JumpUp
        AnimatorStateTransition anyToJump = sm.AddAnyStateTransition(jumpUp);
        anyToJump.canTransitionToSelf = false;
        anyToJump.hasExitTime = false;
        anyToJump.duration = 0.06f;
        anyToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

        // Falling from ledge without Jump trigger
        AnimatorStateTransition freeToFall = locomotionFree.AddTransition(jumpLoop);
        freeToFall.hasExitTime = false;
        freeToFall.duration = 0.12f;
        freeToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
        freeToFall.AddCondition(AnimatorConditionMode.Less, -2.5f, "VerticalVel");

        AnimatorStateTransition aimToFall = locomotionAim.AddTransition(jumpLoop);
        aimToFall.hasExitTime = false;
        aimToFall.duration = 0.12f;
        aimToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
        aimToFall.AddCondition(AnimatorConditionMode.Less, -2.5f, "VerticalVel");

        AnimatorStateTransition crouchToFall = crouch.AddTransition(jumpLoop);
        crouchToFall.hasExitTime = false;
        crouchToFall.duration = 0.12f;
        crouchToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
        crouchToFall.AddCondition(AnimatorConditionMode.Less, -2.5f, "VerticalVel");

        // JumpUp -> JumpLoop / JumpLand
        AnimatorStateTransition jumpUpToLoop = jumpUp.AddTransition(jumpLoop);
        jumpUpToLoop.hasExitTime = true;
        jumpUpToLoop.exitTime = 0.72f;
        jumpUpToLoop.duration = 0.12f;

        AnimatorStateTransition jumpUpToLand = jumpUp.AddTransition(jumpLand);
        jumpUpToLand.hasExitTime = false;
        jumpUpToLand.duration = 0.08f;
        jumpUpToLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
        jumpUpToLand.AddCondition(AnimatorConditionMode.Less, 0.11f, "VerticalVel");

        // JumpLoop -> JumpLand
        AnimatorStateTransition jumpLoopToLand = jumpLoop.AddTransition(jumpLand);
        jumpLoopToLand.hasExitTime = false;
        jumpLoopToLand.duration = 0.08f;
        jumpLoopToLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

        // JumpLand -> Crouch / LocomotionAim / LocomotionFree
        AnimatorStateTransition landToCrouch = jumpLand.AddTransition(crouch);
        landToCrouch.hasExitTime = false;
        landToCrouch.duration = 0.10f;
        landToCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

        AnimatorStateTransition landToAim = jumpLand.AddTransition(locomotionAim);
        landToAim.hasExitTime = false;
        landToAim.duration = 0.12f;
        landToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

        AnimatorStateTransition landToFreeMove = jumpLand.AddTransition(locomotionFree);
        landToFreeMove.hasExitTime = true;
        landToFreeMove.exitTime = 0.25f;
        landToFreeMove.duration = 0.12f;
        landToFreeMove.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");

        AnimatorStateTransition landToFreeIdle = jumpLand.AddTransition(locomotionFree);
        landToFreeIdle.hasExitTime = true;
        landToFreeIdle.exitTime = 0.70f;
        landToFreeIdle.duration = 0.15f;

        AnimatorState deathState = sm.AddState("Death", new Vector3(560f, 390f, 0f));
        deathState.motion = LoadClip("death_front.fbx");

        AnimatorStateTransition anyToDeath = sm.AddAnyStateTransition(deathState);
        anyToDeath.canTransitionToSelf = false;
        anyToDeath.hasExitTime = false;
        anyToDeath.duration = 0.08f;
        anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
        anyToDeath.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBackDead");

        AnimatorStateTransition deathToFree = deathState.AddTransition(locomotionFree);
        deathToFree.hasExitTime = false;
        deathToFree.duration = 0.10f;
        deathToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

        AnimatorState deathBackState = sm.AddState("DeathBack", new Vector3(560f, 490f, 0f));
        deathBackState.motion = LoadClip("death_back.fbx");

        AnimatorStateTransition anyToDeathBack = sm.AddAnyStateTransition(deathBackState);
        anyToDeathBack.canTransitionToSelf = false;
        anyToDeathBack.hasExitTime = false;
        anyToDeathBack.duration = 0.06f;
        anyToDeathBack.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
        anyToDeathBack.AddCondition(AnimatorConditionMode.If, 0f, "IsBackDead");

        AnimatorStateTransition deathBackToFree = deathBackState.AddTransition(locomotionFree);
        deathBackToFree.hasExitTime = false;
        deathBackToFree.duration = 0.10f;
        deathBackToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

        AnimatorState talkingState = sm.AddState("Talking", new Vector3(-20f, 80f, 0f));
        talkingState.motion = LoadClip("talking.fbx");
        talkingState.iKOnFeet = true;

        AnimatorStateTransition freeToTalking = locomotionFree.AddTransition(talkingState);
        freeToTalking.hasExitTime = false;
        freeToTalking.duration = 0.15f;
        freeToTalking.AddCondition(AnimatorConditionMode.If, 0f, "IsTalking");

        AnimatorStateTransition talkingToAim = talkingState.AddTransition(locomotionAim);
        talkingToAim.hasExitTime = false;
        talkingToAim.duration = 0.12f;
        talkingToAim.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTalking");
        talkingToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

        AnimatorStateTransition talkingToFree = talkingState.AddTransition(locomotionFree);
        talkingToFree.hasExitTime = false;
        talkingToFree.duration = 0.12f;
        talkingToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTalking");

        // Joyida chapga/o'ngga burilish va mashinaga chiqish holatlari (Base Layer):
        AnimationClip turnLClip = LoadClip("turn_left.fbx");
        if (turnLClip != null)
        {
            AnimatorState turnL = sm.AddState("TurnLeft", new Vector3(-20f, 180f, 0f));
            turnL.motion = turnLClip;
            turnL.iKOnFeet = true;
            AnimatorStateTransition toTurnL = locomotionFree.AddTransition(turnL);
            toTurnL.hasExitTime = false;
            toTurnL.duration = 0.10f;
            toTurnL.AddCondition(AnimatorConditionMode.If, 0f, "TurnLeft");
            AnimatorStateTransition fromTurnL = turnL.AddTransition(locomotionFree);
            fromTurnL.hasExitTime = false;
            fromTurnL.duration = 0.12f;
            fromTurnL.AddCondition(AnimatorConditionMode.IfNot, 0f, "TurnLeft");
        }

        AnimationClip turnRClip = LoadClip("turn_right.fbx");
        if (turnRClip != null)
        {
            AnimatorState turnR = sm.AddState("TurnRight", new Vector3(-20f, 260f, 0f));
            turnR.motion = turnRClip;
            turnR.iKOnFeet = true;
            AnimatorStateTransition toTurnR = locomotionFree.AddTransition(turnR);
            toTurnR.hasExitTime = false;
            toTurnR.duration = 0.10f;
            toTurnR.AddCondition(AnimatorConditionMode.If, 0f, "TurnRight");
            AnimatorStateTransition fromTurnR = turnR.AddTransition(locomotionFree);
            fromTurnR.hasExitTime = false;
            fromTurnR.duration = 0.12f;
            fromTurnR.AddCondition(AnimatorConditionMode.IfNot, 0f, "TurnRight");
        }

        AnimationClip enterCarClip = LoadClip("entering_car.fbx");
        if (enterCarClip != null)
        {
            AnimatorState enterCar = sm.AddState("EnteringCar", new Vector3(-20f, 340f, 0f));
            enterCar.motion = enterCarClip;
            AnimatorStateTransition anyToCar = sm.AddAnyStateTransition(enterCar);
            anyToCar.canTransitionToSelf = false;
            anyToCar.hasExitTime = false;
            anyToCar.duration = 0.12f;
            anyToCar.AddCondition(AnimatorConditionMode.If, 0f, "IsEnteringCar");
            anyToCar.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
            AnimatorStateTransition carToFree = enterCar.AddTransition(locomotionFree);
            carToFree.hasExitTime = false;
            carToFree.duration = 0.15f;
            carToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsEnteringCar");
        }

        // LAYER 1: UpperBody (Bel va qo'llar AvatarMask bilan — yurib ketayotib haqiqiy suyakda o'qlash, otish, granata va zarba!):
        BuildUpperBodyCombatLayer(controller);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AvatarMask GetOrCreateUpperBodyMask()
    {
        AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
        }

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);

        EditorUtility.SetDirty(mask);
        return mask;
    }

    private static void BuildUpperBodyCombatLayer(AnimatorController controller)
    {
        AvatarMask upperMask = GetOrCreateUpperBodyMask();
        AnimatorStateMachine upperSm = new AnimatorStateMachine
        {
            name = "UpperBody",
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(upperSm, controller);

        AnimatorControllerLayer upperLayer = new AnimatorControllerLayer
        {
            name = "UpperBody",
            avatarMask = upperMask,
            defaultWeight = 1.0f,
            blendingMode = AnimatorLayerBlendingMode.Override,
            iKPass = false,
            stateMachine = upperSm
        };
        controller.AddLayer(upperLayer);

        AnimatorState empty = upperSm.AddState("Empty", new Vector3(220f, 160f, 0f));
        empty.motion = null;
        upperSm.defaultState = empty;

        AnimatorStateTransition anyDeadToEmpty = upperSm.AddAnyStateTransition(empty);
        anyDeadToEmpty.canTransitionToSelf = false;
        anyDeadToEmpty.hasExitTime = false;
        anyDeadToEmpty.duration = 0.05f;
        anyDeadToEmpty.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

        AddUpperBodyActionState(upperSm, empty, "Reload", "reload_standing.fbx", "Reload", new Vector3(520f, 20f, 0f), 1.20f, 0.96f, 0.10f, 0.12f);
        AddUpperBodyActionState(upperSm, empty, "Fire", "fire_standing.fbx", "Fire", new Vector3(520f, 90f, 0f), 1.15f, 0.74f, 0.02f, 0.08f);
        AddUpperBodyActionState(upperSm, empty, "ThrowGrenade", "throw_grenade.fbx", "ThrowGrenade", new Vector3(520f, 160f, 0f), 1.22f, 0.92f, 0.08f, 0.14f);
        AddUpperBodyActionState(upperSm, empty, "Melee", "melee_strike.fbx", "Melee", new Vector3(520f, 230f, 0f), 1.22f, 0.90f, 0.06f, 0.12f);
        AddUpperBodyActionState(upperSm, empty, "Equip", "equip_rifle.fbx", "Equip", new Vector3(520f, 300f, 0f), 1.22f, 0.92f, 0.08f, 0.12f);
        AddUpperBodyActionState(upperSm, empty, "Holster", "holster_rifle.fbx", "Holster", new Vector3(520f, 370f, 0f), 1.22f, 0.92f, 0.08f, 0.12f);
        AddUpperBodyActionState(upperSm, empty, "HitReact", "hit_reaction.fbx", "HitReact", new Vector3(520f, 440f, 0f), 1.25f, 0.88f, 0.05f, 0.12f);
    }

    private static void AddUpperBodyActionState(
        AnimatorStateMachine sm,
        AnimatorState emptyState,
        string stateName,
        string clipFile,
        string triggerParam,
        Vector3 nodePos,
        float speed,
        float exitTime,
        float enterDur,
        float exitDur)
    {
        AnimationClip clip = LoadClip(clipFile);
        if (clip == null) return;

        AnimatorState st = sm.AddState(stateName, nodePos);
        st.motion = clip;
        st.speed = speed;

        AnimatorStateTransition enter = sm.AddAnyStateTransition(st);
        enter.canTransitionToSelf = stateName == "Fire" || stateName == "HitReact";
        enter.hasExitTime = false;
        enter.duration = enterDur;
        enter.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
        enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

        AnimatorStateTransition exit = st.AddTransition(emptyState);
        exit.hasExitTime = true;
        exit.exitTime = exitTime;
        exit.duration = exitDur;
    }

    private static void ConfigureRealAudioImports()
    {
        string[] audioPaths =
        {
            "Assets/Resources/Audio/M4_Fire.mp3",
            "Assets/Resources/Audio/M4_Reload.mp3",
            "Assets/Resources/Audio/Footstep.mp3",
            "Assets/Resources/Audio/Knife_Stab.mp3"
        };

        for (int i = 0; i < audioPaths.Length; i++)
        {
            AudioImporter ai = AssetImporter.GetAtPath(audioPaths[i]) as AudioImporter;
            if (ai == null) continue;

            AudioImporterSampleSettings settings = ai.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                ai.defaultSampleSettings = settings;
                ai.SaveAndReimport();
            }
        }
    }

    private static void AddParameter(
        AnimatorController controller,
        string name,
        AnimatorControllerParameterType type,
        float defaultFloat,
        bool defaultBool)
    {
        AnimatorControllerParameter p = new AnimatorControllerParameter
        {
            name = name,
            type = type,
            defaultFloat = defaultFloat,
            defaultBool = defaultBool
        };
        controller.AddParameter(p);
    }

    private static BlendTree Create2DBlendTree(AnimatorController controller, string name)
    {
        BlendTree tree = new BlendTree
        {
            name = name,
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveZ",
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        return tree;
    }

    private static void AddMotion(BlendTree tree, string fileName, float posX, float posY)
    {
        AnimationClip clip = LoadClip(fileName);
        if (clip != null)
        {
            tree.AddChild(clip, new Vector2(posX, posY));
        }
    }

    private static AnimationClip LoadClip(string fileName)
    {
        string path = AnimFolder + "/" + fileName;
        if (!File.Exists(path)) return null;
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                return clip;
            }
        }
        Debug.LogWarning("[SoldierRigAutoSetup] AnimationClip topilmadi: " + path);
        return null;
    }

    private static void BuildSoldierVisualPrefab(Avatar soldierAvatar, AnimatorController controller)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierFbxPath);
        if (modelAsset == null)
        {
            Debug.LogError("[SoldierRigAutoSetup] Soldier model asset yuklanmadi: " + SoldierFbxPath);
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
        if (instance == null) return;

        try
        {
            instance.name = "SoldierVisual";

            Animator anim = instance.GetComponent<Animator>();
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.avatar = soldierAvatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            WeaponHandMount weaponMount = instance.GetComponent<WeaponHandMount>();
            if (weaponMount == null) weaponMount = instance.AddComponent<WeaponHandMount>();

            Transform rightHand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (rightHand != null)
            {
                Transform socket = rightHand.Find("WeaponHandSocket");
                if (socket == null)
                {
                    GameObject socketObj = new GameObject("WeaponHandSocket");
                    socketObj.transform.SetParent(rightHand, false);
                    socket = socketObj.transform;
                }
                weaponMount.rightHandSocket = socket;
            }

            Transform chest = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : null;
            if (chest == null && anim.isHuman) chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null)
            {
                Transform holster = chest.Find("BackHolsterSocket");
                if (holster == null)
                {
                    GameObject holsterObj = new GameObject("BackHolsterSocket");
                    holsterObj.transform.SetParent(chest, false);
                    holsterObj.transform.localPosition = new Vector3(0.05f, 0.08f, -0.17f);
                    holsterObj.transform.localRotation = Quaternion.Euler(55f, 90f, 0f);
                    holster = holsterObj.transform;
                }
                weaponMount.backHolsterSocket = holster;
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static string SanitizeAssetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "SoldierMat";
        char[] invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < invalid.Length; i++)
        {
            name = name.Replace(invalid[i], '_');
        }
        return name.Trim();
    }
}
#endif
