#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Call of Duty uslubidagi asl arms@knife.fbx (birinchi shaxs qo'llar + pichoq) sozlovchisi (v6):
/// - Generic animatsiyani ("Stab" triggeri bilan AnimatorController) qayta tiklash
/// - Sky Material / kamera / ortiqcha obyektlarni tozalash, URP PBR materiallar va MetallicSmoothness masklari
/// - Pichoq qo'llarini kamera oldida biroz kattaroq/yaqinroq joylashtirib, o'ng yeng uchi ekran tashqarisiga chiqishini ta'minlash
/// </summary>
[InitializeOnLoad]
public static class FpsKnifeAutoSetup
{
    private const string FbxPath = "Assets/Models/Weapons/Knife_FPS/arms@knife.fbx";
    private const string TexturesFolder = "Assets/Models/Weapons/Knife_FPS/Textures";
    private const string MaterialsFolder = "Assets/Models/Weapons/Knife_FPS/Materials";
    private const string WeaponResourcesFolder = "Assets/Resources/Weapons";
    private const string ControllerPath = "Assets/Resources/Weapons/Knife_FPS_Animator.controller";
    private const string PrefabPath = "Assets/Resources/Weapons/Knife_FPS_Hands.prefab";
    private const string SessionKey = "FpsKnifeAutoSetup_Done_v6";
    private const string KnifeVersionKey = "SciFiShooter_FpsKnifeVersion";
    private const int CurrentKnifeVersion = 6;

    static FpsKnifeAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(KnifeVersionKey, 0) < CurrentKnifeVersion;
        if (File.Exists(PrefabPath) && File.Exists(ControllerPath) && !needsUpgrade) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(needsUpgrade);
    }

    [MenuItem("SciFi Shooter/Setup FPS Knife Hands")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        if (!File.Exists(FbxPath))
        {
            Debug.LogError("[FpsKnifeAutoSetup] arms@knife.fbx topilmadi: " + FbxPath);
            return;
        }

        EnsureFolder(TexturesFolder);
        EnsureFolder(MaterialsFolder);
        EnsureFolder(WeaponResourcesFolder);

        ConfigureFbxImport();
        ConfigureTexturesAndMasks(forceRebuild);

        CreateOrUpdateMaterials(out Material bladeMat, out Material armMat);
        AnimationClip stabClip = LoadPrimaryClip();
        AnimatorController controller = BuildAnimatorController(stabClip, forceRebuild);
        if (controller == null)
        {
            Debug.LogError("[FpsKnifeAutoSetup] Knife AnimatorController yaratib bo'lmadi.");
            return;
        }

        BuildKnifePrefab(bladeMat, armMat, stabClip, controller, forceRebuild);

        EditorPrefs.SetInt(KnifeVersionKey, CurrentKnifeVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FpsKnifeAutoSetup] Asl arms@knife.fbx qo'llari, URP PBR materiallar va Stab animatsiyasi (v6) tayyor!");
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
            clips[i].loopTime = false;
            clips[i].loopPose = false;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static void ConfigureTexturesAndMasks(bool forceRebuild)
    {
        string[] normalMaps =
        {
            TexturesFolder + "/knifeNormal.png",
            TexturesFolder + "/armNormal3.png"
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

        PackMetallicSmoothness(
            TexturesFolder + "/knifeMetallic.png",
            TexturesFolder + "/knifeRoughness.png",
            TexturesFolder + "/knife_MetallicSmoothness.png",
            forceRebuild);

        PackConstantMetallicSmoothness(
            12,
            TexturesFolder + "/armroughness3.png",
            TexturesFolder + "/arm_MetallicSmoothness.png",
            forceRebuild);
    }

    private static void PackMetallicSmoothness(string metalPath, string roughPath, string outPath, bool forceRebuild)
    {
        if (!File.Exists(metalPath) || !File.Exists(roughPath)) return;

        if (forceRebuild || !File.Exists(outPath))
        {
            Texture2D metalTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D roughTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D packed = null;

            try
            {
                ImageConversion.LoadImage(metalTex, File.ReadAllBytes(metalPath));
                ImageConversion.LoadImage(roughTex, File.ReadAllBytes(roughPath));

                int w = metalTex.width;
                int h = metalTex.height;
                int rw = roughTex.width;
                int rh = roughTex.height;

                Color32[] mPix = metalTex.GetPixels32();
                Color32[] rPix = roughTex.GetPixels32();
                Color32[] outPix = new Color32[w * h];

                for (int y = 0; y < h; y++)
                {
                    int ry = Mathf.Clamp((y * rh) / h, 0, rh - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int rx = Mathf.Clamp((x * rw) / w, 0, rw - 1);
                        byte m = mPix[y * w + x].r;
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

    private static void PackConstantMetallicSmoothness(byte metallic, string roughPath, string outPath, bool forceRebuild)
    {
        if (!File.Exists(roughPath)) return;

        if (forceRebuild || !File.Exists(outPath))
        {
            Texture2D roughTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D packed = null;

            try
            {
                ImageConversion.LoadImage(roughTex, File.ReadAllBytes(roughPath));
                int w = roughTex.width;
                int h = roughTex.height;
                Color32[] rPix = roughTex.GetPixels32();
                Color32[] outPix = new Color32[w * h];

                for (int i = 0; i < outPix.Length; i++)
                {
                    byte s = (byte)(255 - rPix[i].r);
                    outPix[i] = new Color32(metallic, metallic, metallic, s);
                }

                packed = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(outPix);
                packed.Apply(false, false);
                File.WriteAllBytes(outPath, ImageConversion.EncodeToPNG(packed));
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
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

    private static void CreateOrUpdateMaterials(out Material bladeMat, out Material armMat)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        bladeMat = CreateUrpLitMat(
            MaterialsFolder + "/KnifeBlade_URP.mat", urpLit,
            TexturesFolder + "/knifeColor.png",
            TexturesFolder + "/knifeNormal.png",
            TexturesFolder + "/knife_MetallicSmoothness.png",
            null,
            Color.white, 1.0f, 0.88f);

        armMat = CreateUrpLitMat(
            MaterialsFolder + "/KnifeArms_URP.mat", urpLit,
            TexturesFolder + "/armcolor3.png",
            TexturesFolder + "/armNormal3.png",
            TexturesFolder + "/arm_MetallicSmoothness.png",
            TexturesFolder + "/armAO3.png",
            Color.white, 0.05f, 0.38f);
    }

    private static Material CreateUrpLitMat(
        string matPath,
        Shader shader,
        string albedoPath,
        string normalPath,
        string metalSmoothPath,
        string aoPath,
        Color tint,
        float metallic,
        float smoothness)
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

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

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

        if (!string.IsNullOrEmpty(aoPath))
        {
            Texture2D ao = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);
            if (ao != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", ao);
                if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 1.0f);
            }
        }

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static AnimationClip LoadPrimaryClip()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
        AnimationClip best = null;
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
            if (best == null || clip.length > best.length)
            {
                best = clip;
            }
        }
        return best;
    }

    private static AnimatorController BuildAnimatorController(AnimationClip stabClip, bool forceRebuild)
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
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "Stab",
            type = AnimatorControllerParameterType.Trigger
        });

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(240f, 80f, 0f));
        idleState.motion = stabClip;
        idleState.speed = 0f;
        sm.defaultState = idleState;

        AnimatorState stabState = sm.AddState("Stab", new Vector3(240f, 200f, 0f));
        stabState.motion = stabClip;
        stabState.speed = 1.45f;

        AnimatorStateTransition idleToStab = idleState.AddTransition(stabState);
        idleToStab.hasExitTime = false;
        idleToStab.duration = 0.04f;
        idleToStab.AddCondition(AnimatorConditionMode.If, 0f, "Stab");

        AnimatorStateTransition stabToIdle = stabState.AddTransition(idleState);
        stabToIdle.hasExitTime = true;
        stabToIdle.exitTime = 0.96f;
        stabToIdle.duration = 0.08f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void BuildKnifePrefab(
        Material bladeMat,
        Material armMat,
        AnimationClip stabClip,
        AnimatorController controller,
        bool forceRebuild)
    {
        if (forceRebuild && File.Exists(PrefabPath))
        {
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbxAsset == null) return;

        GameObject root = new GameObject("Knife_FPS_Hands");
        try
        {
            GameObject modelChild = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (modelChild == null) modelChild = UnityEngine.Object.Instantiate(fbxAsset);
            modelChild.name = "Knife_Rig";
            modelChild.transform.SetParent(root.transform, false);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            StripUnwantedObjects(modelChild.transform);
            AssignUrpMaterials(modelChild.transform, bladeMat, armMat);

            Animator anim = modelChild.GetComponent<Animator>();
            if (anim == null) anim = modelChild.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            NormalizeAndAlignKnifeRig(modelChild, stabClip);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void StripUnwantedObjects(Transform root)
    {
        Camera[] cams = root.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cams.Length; i++) UnityEngine.Object.DestroyImmediate(cams[i]);

        Light[] lights = root.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++) UnityEngine.Object.DestroyImmediate(lights[i]);

        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);

        List<GameObject> toRemove = new List<GameObject>();
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            string rLower = r.name.ToLowerInvariant();
            bool hasSkyMat = false;
            Material[] shared = r.sharedMaterials;
            for (int m = 0; m < shared.Length; m++)
            {
                if (shared[m] != null && shared[m].name.IndexOf("sky", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasSkyMat = true;
                    break;
                }
            }

            if (hasSkyMat || rLower.Contains("sky") || rLower.Contains("dome") ||
                rLower.Contains("sphere") || rLower.Contains("camera") || rLower.Contains("light"))
            {
                toRemove.Add(r.gameObject);
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            if (toRemove[i] != null && toRemove[i] != root.gameObject)
            {
                UnityEngine.Object.DestroyImmediate(toRemove[i]);
            }
        }
    }

    private static void AssignUrpMaterials(Transform root, Material bladeMat, Material armMat)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;

            Material[] current = r.sharedMaterials;
            Material[] next = new Material[current.Length];
            for (int m = 0; m < current.Length; m++)
            {
                string matName = current[m] != null ? current[m].name : string.Empty;
                string combined = (matName + " " + r.name).ToLowerInvariant();
                next[m] = (combined.Contains("knife") || combined.Contains("blade")) ? bladeMat : armMat;
            }
            r.sharedMaterials = next;
        }
    }

    private static void NormalizeAndAlignKnifeRig(GameObject modelChild, AnimationClip stabClip)
    {
        bool animated = false;
        try
        {
            if (stabClip != null)
            {
                AnimationMode.StartAnimationMode();
                animated = true;
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(modelChild, stabClip, stabClip.length * 0.45f);
                AnimationMode.EndSampling();
            }

            if (!TryComputeReasonableBounds(modelChild.transform, out Bounds b))
            {
                modelChild.transform.localPosition = new Vector3(0.02f, -0.22f, 0.22f);
                return;
            }

            Vector3 flatAxis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
            Quaternion yawFix = Quaternion.FromToRotation(flatAxis, Vector3.forward);
            modelChild.transform.localRotation = yawFix;

            if (animated && stabClip != null)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(modelChild, stabClip, stabClip.length * 0.45f);
                AnimationMode.EndSampling();
            }

            if (TryComputeReasonableBounds(modelChild.transform, out Bounds aligned))
            {
                float longest = Mathf.Max(aligned.size.x, aligned.size.y, aligned.size.z);
                float scale = longest > 0.0001f ? (0.74f / longest) : 1f;
                modelChild.transform.localScale = Vector3.one * scale;

                if (animated && stabClip != null)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(modelChild, stabClip, stabClip.length * 0.45f);
                    AnimationMode.EndSampling();
                }

                if (TryComputeReasonableBounds(modelChild.transform, out Bounds scaled))
                {
                    Vector3 centerOffset = new Vector3(0.02f, -0.22f, 0.22f) - scaled.center;
                    modelChild.transform.localPosition += centerOffset;
                    Debug.Log($"[FpsKnifeAutoSetup] Asl Knife rig bounds={scaled.size:F3}, offset={modelChild.transform.localPosition:F3}");
                }
            }
        }
        finally
        {
            if (AnimationMode.InAnimationMode())
            {
                AnimationMode.StopAnimationMode();
            }
        }
    }

    private static bool TryComputeReasonableBounds(Transform root, out Bounds combined)
    {
        combined = default;
        bool hasAny = false;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Bounds rb = r.bounds;
            float maxExtent = Mathf.Max(rb.size.x, rb.size.y, rb.size.z);
            if (maxExtent <= 0.0001f || maxExtent > 50f) continue;

            if (!hasAny)
            {
                combined = rb;
                hasAny = true;
            }
            else
            {
                combined.Encapsulate(rb);
            }
        }
        return hasAny;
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
