#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Call of Duty uslubidagi HandWithGloves.fbx (M16A3 + qo'lqop/yenglar) uchun:
/// - Generic animatsiyalarni sozlash (Armature|Take/Idle/Shoot/Reload/Watch/Hide)
/// - URP PBR materiallar va MetallicSmoothness masklarini yaratish
/// - Animator Controller va kalibrlangan M16A3_FPS_Hands prefabini yaratish
/// </summary>
[InitializeOnLoad]
public static class FpsHandsAutoSetup
{
    private const string FbxPath = "Assets/Models/Weapons/M16A3_FPS/HandWithGloves.fbx";
    private const string TexturesFolder = "Assets/Models/Weapons/M16A3_FPS/Textures";
    private const string MaterialsFolder = "Assets/Models/Weapons/M16A3_FPS/Materials";
    private const string WeaponResourcesFolder = "Assets/Resources/Weapons";
    private const string ControllerPath = "Assets/Resources/Weapons/M16A3_FPS_Animator.controller";
    private const string PrefabPath = "Assets/Resources/Weapons/M16A3_FPS_Hands.prefab";
    private const string SessionKey = "FpsHandsAutoSetup_Done_v2";
    private const string FpsVersionKey = "SciFiShooter_FpsHandsVersion";
    private const int CurrentFpsVersion = 2;

    static FpsHandsAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(FpsVersionKey, 0) < CurrentFpsVersion;
        if (File.Exists(PrefabPath) && File.Exists(ControllerPath) && !needsUpgrade) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(needsUpgrade);
    }

    [MenuItem("SciFi Shooter/Setup M16A3 FPS Hands")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        if (!File.Exists(FbxPath))
        {
            Debug.LogError("[FpsHandsAutoSetup] HandWithGloves.fbx topilmadi: " + FbxPath);
            return;
        }

        EnsureFolder(TexturesFolder);
        EnsureFolder(MaterialsFolder);
        EnsureFolder(WeaponResourcesFolder);

        ConfigureFbxImport();
        ConfigureTexturesAndMasks(forceRebuild);

        Material[] mats = CreateOrUpdateMaterials();
        AnimationClip[] clips = LoadPreferredClips();
        AnimatorController controller = BuildAnimatorController(clips, forceRebuild);
        if (controller == null)
        {
            Debug.LogError("[FpsHandsAutoSetup] AnimatorController yaratib bo'lmadi.");
            return;
        }

        BuildCalibratedPrefab(mats, clips, controller, forceRebuild);

        EditorPrefs.SetInt(FpsVersionKey, CurrentFpsVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FpsHandsAutoSetup] M16A3 FPS Hands prefabi, URP materiallari va animatsiyalari tayyor!");
    }

    private static void ConfigureFbxImport()
    {
        ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null) return;

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        for (int i = 0; i < clips.Length; i++)
        {
            ModelImporterClipAnimation c = clips[i];
            bool isIdle = c.name.EndsWith("Idle", StringComparison.OrdinalIgnoreCase);
            c.loopTime = isIdle;
            c.loopPose = isIdle;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static void ConfigureTexturesAndMasks(bool forceRebuild)
    {
        string[] normalMaps =
        {
            TexturesFolder + "/m16_M16A3_Normal.png",
            TexturesFolder + "/glove_hardknuckle_Normal_OpenGL.png",
            TexturesFolder + "/sleeve_st6_generalist_Normal_OpenGL.png"
        };

        for (int i = 0; i < normalMaps.Length; i++)
        {
            TextureImporter ti = AssetImporter.GetAtPath(normalMaps[i]) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        EnsurePackedMask(
            TexturesFolder + "/m16_M16A3_Metallic.png",
            TexturesFolder + "/m16_M16A3_Roughness.png",
            TexturesFolder + "/m16_M16A3_MetallicSmoothness.png",
            forceRebuild);

        EnsurePackedMask(
            TexturesFolder + "/glove_hardknuckle_Metallic.png",
            TexturesFolder + "/glove_hardknuckle_Roughness.png",
            TexturesFolder + "/glove_hardknuckle_MetallicSmoothness.png",
            forceRebuild);
    }

    private static void EnsurePackedMask(string metalPath, string roughPath, string outPath, bool forceRebuild)
    {
        if ((forceRebuild || !File.Exists(outPath)) && File.Exists(metalPath) && File.Exists(roughPath))
        {
            Texture2D metalTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D roughTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D packed = null;

            try
            {
                ImageConversion.LoadImage(metalTex, File.ReadAllBytes(metalPath));
                ImageConversion.LoadImage(roughTex, File.ReadAllBytes(roughPath));

                int w = Mathf.Max(metalTex.width, roughTex.width);
                int h = Mathf.Max(metalTex.height, roughTex.height);
                int mw = metalTex.width;
                int mh = metalTex.height;
                int rw = roughTex.width;
                int rh = roughTex.height;

                Color32[] mPix = metalTex.GetPixels32();
                Color32[] rPix = roughTex.GetPixels32();
                Color32[] outPix = new Color32[w * h];

                for (int y = 0; y < h; y++)
                {
                    int my = Mathf.Clamp((y * mh) / h, 0, mh - 1);
                    int ry = Mathf.Clamp((y * rh) / h, 0, rh - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int mx = Mathf.Clamp((x * mw) / w, 0, mw - 1);
                        int rx = Mathf.Clamp((x * rw) / w, 0, rw - 1);
                        byte m = mPix[my * mw + mx].r;
                        byte s = (byte)(255 - rPix[ry * rw + rx].r);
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
                UnityEngine.Object.DestroyImmediate(metalTex);
                UnityEngine.Object.DestroyImmediate(roughTex);
                if (packed != null) UnityEngine.Object.DestroyImmediate(packed);
            }
        }

        TextureImporter maskTi = AssetImporter.GetAtPath(outPath) as TextureImporter;
        if (maskTi != null && maskTi.sRGBTexture)
        {
            maskTi.sRGBTexture = false;
            maskTi.SaveAndReimport();
        }
    }

    private static Material[] CreateOrUpdateMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpUnlit == null) urpUnlit = Shader.Find("Sprites/Default");

        Material m16Mat = CreateUrpLitMat(
            MaterialsFolder + "/M16A3_URP.mat", urpLit,
            TexturesFolder + "/m16_M16A3_BaseColor.png",
            TexturesFolder + "/m16_M16A3_Normal.png",
            TexturesFolder + "/m16_M16A3_MetallicSmoothness.png",
            Color.white, 1.0f, 0.85f);

        Material gloveMat = CreateUrpLitMat(
            MaterialsFolder + "/Glove_URP.mat", urpLit,
            TexturesFolder + "/glove_hardknuckle_Base_color.png",
            TexturesFolder + "/glove_hardknuckle_Normal_OpenGL.png",
            TexturesFolder + "/glove_hardknuckle_MetallicSmoothness.png",
            Color.white, 0.9f, 0.65f);

        Material sleeveMat = CreateUrpLitMat(
            MaterialsFolder + "/Sleeve_URP.mat", urpLit,
            TexturesFolder + "/sleeve_st6_generalist_Base_color.png",
            TexturesFolder + "/sleeve_st6_generalist_Normal_OpenGL.png",
            null,
            Color.white, 0.05f, 0.22f);

        Material skinMat = CreateUrpLitMat(
            MaterialsFolder + "/Skin_URP.mat", urpLit,
            null, null, null,
            new Color(0.76f, 0.56f, 0.44f), 0.0f, 0.25f);

        Material reticleMat = LoadOrCreateMaterial(MaterialsFolder + "/OpticReticle_URP.mat", urpUnlit);
        Color dotColor = new Color(1.0f, 0.12f, 0.08f) * 2.5f;
        if (reticleMat.HasProperty("_BaseColor")) reticleMat.SetColor("_BaseColor", dotColor);
        reticleMat.color = dotColor;
        EditorUtility.SetDirty(reticleMat);

        return new[] { m16Mat, gloveMat, sleeveMat, skinMat, reticleMat };
    }

    private static Material CreateUrpLitMat(
        string matPath,
        Shader shader,
        string albedoPath,
        string normalPath,
        string metalSmoothPath,
        Color baseColor,
        float metallic,
        float smoothness)
    {
        Material mat = LoadOrCreateMaterial(matPath, shader);

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

        if (!string.IsNullOrEmpty(albedoPath))
        {
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
        }

        if (!string.IsNullOrEmpty(normalPath))
        {
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        if (!string.IsNullOrEmpty(metalSmoothPath))
        {
            Texture2D ms = AssetDatabase.LoadAssetAtPath<Texture2D>(metalSmoothPath);
            if (ms != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    // Index order: 0=Take, 1=Idle, 2=Shoot, 3=Reload, 4=Watch, 5=Hide
    private static AnimationClip[] LoadPreferredClips()
    {
        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
        List<AnimationClip> allClips = new List<AnimationClip>();
        for (int i = 0; i < all.Length; i++)
        {
            AnimationClip c = all[i] as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                allClips.Add(c);
            }
        }

        string[] keys = { "Take", "Idle", "Shoot", "Reload", "Watch", "Hide" };
        AnimationClip[] result = new AnimationClip[keys.Length];
        for (int k = 0; k < keys.Length; k++)
        {
            result[k] = FindBestClip(allClips, keys[k]);
        }
        return result;
    }

    private static AnimationClip FindBestClip(List<AnimationClip> clips, string keyword)
    {
        for (int i = 0; i < clips.Count; i++)
        {
            if (string.Equals(clips[i].name, "Armature|" + keyword, StringComparison.OrdinalIgnoreCase))
            {
                return clips[i];
            }
        }
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i].name.IndexOf("Armature", StringComparison.OrdinalIgnoreCase) >= 0 &&
                clips[i].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return clips[i];
            }
        }
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return clips[i];
            }
        }
        return null;
    }

    private static AnimatorController BuildAnimatorController(AnimationClip[] clips, bool forceRebuild)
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
        AddParam(controller, "Shoot", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Reload", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Watch", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Take", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "IsHidden", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState takeState = sm.AddState("Take", new Vector3(240f, 60f, 0f));
        takeState.motion = clips[0];
        sm.defaultState = takeState;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(240f, 180f, 0f));
        idleState.motion = clips[1];

        AnimatorState shootState = sm.AddState("Shoot", new Vector3(520f, 80f, 0f));
        shootState.motion = clips[2];

        AnimatorState reloadState = sm.AddState("Reload", new Vector3(520f, 180f, 0f));
        reloadState.motion = clips[3];
        reloadState.speed = 1.6f;

        AnimatorState watchState = sm.AddState("Watch", new Vector3(520f, 280f, 0f));
        watchState.motion = clips[4];

        AnimatorState hideState = sm.AddState("Hide", new Vector3(240f, 300f, 0f));
        hideState.motion = clips[5];

        AnimatorStateTransition takeToIdle = takeState.AddTransition(idleState);
        takeToIdle.hasExitTime = true;
        takeToIdle.exitTime = 0.90f;
        takeToIdle.duration = 0.10f;

        AnimatorStateTransition anyToShoot = sm.AddAnyStateTransition(shootState);
        anyToShoot.canTransitionToSelf = true;
        anyToShoot.hasExitTime = false;
        anyToShoot.duration = 0.02f;
        anyToShoot.AddCondition(AnimatorConditionMode.If, 0f, "Shoot");

        AnimatorStateTransition shootToIdle = shootState.AddTransition(idleState);
        shootToIdle.hasExitTime = true;
        shootToIdle.exitTime = 0.85f;
        shootToIdle.duration = 0.08f;

        AnimatorStateTransition anyToReload = sm.AddAnyStateTransition(reloadState);
        anyToReload.canTransitionToSelf = false;
        anyToReload.hasExitTime = false;
        anyToReload.duration = 0.08f;
        anyToReload.AddCondition(AnimatorConditionMode.If, 0f, "Reload");

        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.92f;
        reloadToIdle.duration = 0.10f;

        AnimatorStateTransition anyToWatch = sm.AddAnyStateTransition(watchState);
        anyToWatch.canTransitionToSelf = false;
        anyToWatch.hasExitTime = false;
        anyToWatch.duration = 0.10f;
        anyToWatch.AddCondition(AnimatorConditionMode.If, 0f, "Watch");

        AnimatorStateTransition watchToIdle = watchState.AddTransition(idleState);
        watchToIdle.hasExitTime = true;
        watchToIdle.exitTime = 0.92f;
        watchToIdle.duration = 0.10f;

        AnimatorStateTransition anyToHide = sm.AddAnyStateTransition(hideState);
        anyToHide.canTransitionToSelf = false;
        anyToHide.hasExitTime = false;
        anyToHide.duration = 0.08f;
        anyToHide.AddCondition(AnimatorConditionMode.If, 0f, "IsHidden");

        AnimatorStateTransition hideToTake = hideState.AddTransition(takeState);
        hideToTake.hasExitTime = false;
        hideToTake.duration = 0.06f;
        hideToTake.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsHidden");

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void AddParam(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = name,
            type = type
        });
    }

    private static void BuildCalibratedPrefab(Material[] mats, AnimationClip[] clips, AnimatorController controller, bool forceRebuild)
    {
        if (forceRebuild && File.Exists(PrefabPath))
        {
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbxAsset == null) return;

        GameObject root = new GameObject("M16A3_FPS_Hands");
        try
        {
            GameObject modelChild = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (modelChild == null) modelChild = UnityEngine.Object.Instantiate(fbxAsset);
            modelChild.name = "M16A3_Rig";
            modelChild.transform.SetParent(root.transform, false);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            CleanWidgetsAndComponents(modelChild.transform);
            AssignUrpMaterials(modelChild.transform, mats);

            Animator anim = modelChild.GetComponent<Animator>();
            if (anim == null) anim = modelChild.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            AnimationClip idleClip = clips[1];
            Vector3 adsLocalPos = new Vector3(-0.08f, 0.03f, -0.04f);
            Vector3 muzzleLocalPos = new Vector3(0.08f, -0.05f, 0.72f);
            Vector3 ejectLocalPos = new Vector3(0.11f, -0.04f, 0.34f);

            if (idleClip != null)
            {
                try
                {
                    AnimationMode.StartAnimationMode();
                    SampleClip(modelChild, idleClip);

                    AlignModelToCameraBones(modelChild.transform);
                    SampleClip(modelChild, idleClip);

                    NormalizeRifleScale(modelChild.transform);
                    SampleClip(modelChild, idleClip);

                    adsLocalPos = ComputeAdsPosition(modelChild.transform);
                    ComputeMuzzleAndEjectPoints(modelChild.transform, out muzzleLocalPos, out ejectLocalPos);
                }
                finally
                {
                    if (AnimationMode.InAnimationMode())
                    {
                        AnimationMode.StopAnimationMode();
                    }
                }
            }

            Transform baseBone = FindTransformIgnoreCase(modelChild.transform, "Base");
            if (baseBone == null) baseBone = modelChild.transform;

            Vector3 muzzleWorld = root.transform.TransformPoint(muzzleLocalPos);
            Vector3 ejectWorld = root.transform.TransformPoint(ejectLocalPos);

            GameObject muzzleObj = new GameObject("MuzzlePoint");
            muzzleObj.transform.SetParent(baseBone, false);
            muzzleObj.transform.position = muzzleWorld;
            muzzleObj.transform.rotation = root.transform.rotation;

            GameObject ejectObj = new GameObject("EjectionPort");
            ejectObj.transform.SetParent(baseBone, false);
            ejectObj.transform.position = ejectWorld;
            ejectObj.transform.rotation = root.transform.rotation;

            FpsWeaponController weapon = root.AddComponent<FpsWeaponController>();
            weapon.animator = anim;
            weapon.muzzlePoint = muzzleObj.transform;
            weapon.ejectionPort = ejectObj.transform;
            weapon.hipLocalPos = Vector3.zero;
            weapon.adsLocalPos = adsLocalPos;
            weapon.reloadDuration = (clips[3] != null ? clips[3].length : 3.2f) / 1.6f;

            Debug.Log($"[FpsHandsAutoSetup] adsLocalPos={adsLocalPos:F3} muzzleLocal={muzzleLocalPos:F3} ejectLocal={ejectLocalPos:F3}");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void SampleClip(GameObject target, AnimationClip clip)
    {
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(target, clip, 0f);
        AnimationMode.EndSampling();
    }

    private static void AlignModelToCameraBones(Transform modelChild)
    {
        Transform camBone = FindTransformExactIgnoreCase(modelChild, "camera");
        Transform camTarget = FindTransformExactIgnoreCase(modelChild, "camera_target");

        if (camBone != null && camTarget != null)
        {
            Vector3 dir = camTarget.position - camBone.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion currentLook = Quaternion.LookRotation(dir.normalized, Vector3.up);
                Quaternion rotFix = Quaternion.Inverse(currentLook);
                modelChild.rotation = rotFix * modelChild.rotation;
                modelChild.position += -camBone.position;
                return;
            }
        }

        Renderer bodyRend = FindRendererByKeyword(modelChild, "body");
        if (bodyRend != null)
        {
            modelChild.localPosition = new Vector3(0.08f, -0.14f, 0.12f) - bodyRend.bounds.center;
        }
    }

    private static void NormalizeRifleScale(Transform modelChild)
    {
        if (!TryGetRifleBounds(modelChild, out Bounds b)) return;
        float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        Debug.Log($"[FpsHandsAutoSetup] Sampled rifle bounds center={b.center:F3} size={b.size:F3}");

        if (longest < 0.25f || longest > 2.0f)
        {
            float factor = 0.85f / Mathf.Max(0.001f, longest);
            modelChild.localScale *= factor;
            modelChild.localPosition *= factor;
        }
    }

    private static Vector3 ComputeAdsPosition(Transform modelChild)
    {
        if (TryGetRifleBounds(modelChild, out Bounds rifleB))
        {
            Renderer barrel = FindRendererByKeyword(modelChild, "barrel");
            float barrelX = barrel != null ? barrel.bounds.center.x : rifleB.center.x;
            float sightY = Mathf.Lerp(rifleB.center.y, rifleB.max.y, 0.78f);
            return new Vector3(
                Mathf.Clamp(-barrelX, -0.22f, 0.22f),
                Mathf.Clamp(-sightY, -0.18f, 0.18f),
                -0.05f);
        }
        return new Vector3(-0.08f, 0.03f, -0.05f);
    }

    private static void ComputeMuzzleAndEjectPoints(Transform modelChild, out Vector3 muzzle, out Vector3 eject)
    {
        if (TryGetRifleBounds(modelChild, out Bounds rifleB))
        {
            Renderer barrel = FindRendererByKeyword(modelChild, "barrel");
            float barrelY = barrel != null ? barrel.bounds.center.y : Mathf.Lerp(rifleB.center.y, rifleB.max.y, 0.3f);
            float barrelX = barrel != null ? barrel.bounds.center.x : rifleB.center.x;
            muzzle = new Vector3(barrelX, barrelY, rifleB.max.z + 0.02f);
            eject = new Vector3(rifleB.max.x + 0.015f, barrelY, Mathf.Lerp(rifleB.min.z, rifleB.max.z, 0.48f));
            return;
        }

        muzzle = new Vector3(0.08f, -0.05f, 0.72f);
        eject = new Vector3(0.11f, -0.04f, 0.34f);
    }

    private static bool TryGetRifleBounds(Transform modelChild, out Bounds combined)
    {
        combined = default;
        bool hasAny = false;
        Renderer[] renderers = modelChild.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            string lower = renderers[i].name.ToLowerInvariant();
            if (!lower.Contains("barrel") && !lower.Contains("body") && !lower.Contains("mag") && !lower.Contains("trigger"))
            {
                continue;
            }
            if (!hasAny)
            {
                combined = renderers[i].bounds;
                hasAny = true;
            }
            else
            {
                combined.Encapsulate(renderers[i].bounds);
            }
        }
        return hasAny;
    }

    private static void CleanWidgetsAndComponents(Transform root)
    {
        List<GameObject> widgets = new List<GameObject>();
        CollectWidgets(root, widgets);
        for (int i = 0; i < widgets.Count; i++)
        {
            UnityEngine.Object.DestroyImmediate(widgets[i]);
        }

        Camera[] cams = root.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cams.Length; i++) UnityEngine.Object.DestroyImmediate(cams[i]);

        Light[] lights = root.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++) UnityEngine.Object.DestroyImmediate(lights[i]);

        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
    }

    private static void CollectWidgets(Transform t, List<GameObject> list)
    {
        for (int i = 0; i < t.childCount; i++)
        {
            Transform child = t.GetChild(i);
            if (child.name.StartsWith("shape_", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(child.name, "crosshair", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(child.gameObject);
            }
            else
            {
                CollectWidgets(child, list);
            }
        }
    }

    // mats: 0=M16A3, 1=Glove, 2=Sleeve, 3=Skin, 4=OpticReticle
    private static void AssignUrpMaterials(Transform root, Material[] mats)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
            }

            Material[] current = r.sharedMaterials;
            Material[] next = new Material[current.Length];
            for (int m = 0; m < current.Length; m++)
            {
                string matName = current[m] != null ? current[m].name : r.name;
                next[m] = PickMaterialForName(matName, r.name, mats);
            }
            r.sharedMaterials = next;
        }
    }

    private static Material PickMaterialForName(string matName, string rendererName, Material[] mats)
    {
        string combined = (matName + " " + rendererName).ToLowerInvariant();
        if (combined.Contains("crosshair")) return mats[4];
        if (combined.Contains("glove") || combined.Contains("hardknuckle")) return mats[1];
        if (combined.Contains("sleeve")) return mats[2];
        if (combined.Contains("skin") || combined.Contains("v_l_skin")) return mats[3];
        return mats[0];
    }

    private static Renderer FindRendererByKeyword(Transform root, string keyword)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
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

    private static Transform FindTransformIgnoreCase(Transform root, string name)
    {
        if (root.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindTransformIgnoreCase(root.GetChild(i), name);
            if (found != null) return found;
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
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
#endif
