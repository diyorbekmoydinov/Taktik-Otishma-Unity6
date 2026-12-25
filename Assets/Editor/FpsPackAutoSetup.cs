#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bir xil 4K FPS qo'l (SharedArms) asosidagi ACR Tactical (Silenced + Scoped) va Saiga-12 Tactical
/// viewmodel hamda yerdagi qurol prefablarini avtomatik sozlash (URP PBR + Generic Animator + Kalibrlash).
/// </summary>
[InitializeOnLoad]
public static class FpsPackAutoSetup
{
    private const string SharedArmsTexFolder = "Assets/Models/Weapons/SharedArms/Textures";
    private const string SharedArmsMatPath = "Assets/Models/Weapons/SharedArms/SharedFpsArms_URP.mat";

    private const string AcrFbxPath = "Assets/Models/Weapons/ACR_FPS/Arm3.fbx";
    private const string AcrTexFolder = "Assets/Models/Weapons/ACR_FPS/Textures";
    private const string AcrMatFolder = "Assets/Models/Weapons/ACR_FPS/Materials";
    private const string AcrControllerPath = "Assets/Resources/Weapons/ACR_FPS_Animator.controller";
    private const string AcrFpsPrefabPath = "Assets/Resources/Weapons/ACR_FPS_Hands.prefab";
    private const string AcrWorldPrefabPath = "Assets/Resources/Weapons/ACR_Weapon.prefab";
    private const string AcrWorldMeshPath = "Assets/Models/Weapons/ACR_FPS/ACR_WorldMesh.asset";

    private const string SaigaFbxPath = "Assets/Models/Weapons/Saiga_FPS/Arm_saiga.fbx";
    private const string SaigaTexFolder = "Assets/Models/Weapons/Saiga_FPS/Textures";
    private const string SaigaMatFolder = "Assets/Models/Weapons/Saiga_FPS/Materials";
    private const string SaigaControllerPath = "Assets/Resources/Weapons/Saiga_FPS_Animator.controller";
    private const string SaigaFpsPrefabPath = "Assets/Resources/Weapons/Saiga_FPS_Hands.prefab";
    private const string SaigaWorldPrefabPath = "Assets/Resources/Weapons/Saiga_Weapon.prefab";
    private const string SaigaWorldMeshPath = "Assets/Models/Weapons/Saiga_FPS/Saiga_WorldMesh.asset";

    private const string ResourcesFolder = "Assets/Resources/Weapons";
    private const string SessionKey = "FpsPackAutoSetup_Done_v10";
    private const string VersionKey = "SciFiShooter_FpsPackVersion";
    private const int CurrentVersion = 10;

    static FpsPackAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(AcrFbxPath) && !File.Exists(SaigaFbxPath)) return;

        bool needsUpgrade = EditorPrefs.GetInt(VersionKey, 0) < CurrentVersion;
        bool missingOutputs =
            (File.Exists(AcrFbxPath) && (!File.Exists(AcrFpsPrefabPath) || !File.Exists(AcrWorldPrefabPath) || !File.Exists(AcrControllerPath))) ||
            (File.Exists(SaigaFbxPath) && (!File.Exists(SaigaFpsPrefabPath) || !File.Exists(SaigaWorldPrefabPath) || !File.Exists(SaigaControllerPath)));

        if (!needsUpgrade && !missingOutputs) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(needsUpgrade);
    }

    [MenuItem("SciFi Shooter/Setup ACR & Saiga FPS Pack")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        EnsureFolder(ResourcesFolder);
        EnsureFolder("Assets/Models/Weapons/SharedArms");
        EnsureFolder(AcrMatFolder);
        EnsureFolder(SaigaMatFolder);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material sharedArmsMat = BuildSharedArmsMaterial(urpLit, forceRebuild);

        if (File.Exists(AcrFbxPath))
        {
            SetupAcrPack(urpLit, sharedArmsMat, forceRebuild);
        }

        if (File.Exists(SaigaFbxPath))
        {
            SetupSaigaPack(urpLit, sharedArmsMat, forceRebuild);
        }

        EditorPrefs.SetInt(VersionKey, CurrentVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FpsPackAutoSetup] ACR Tactical va Saiga-12 FPS viewmodel hamda yerdagi qurol prefablari tayyor!");
    }

    private static Material BuildSharedArmsMaterial(Shader urpLit, bool forceRebuild)
    {
        ConfigureTexture(SharedArmsTexFolder + "/armColor.png", false, true, 2048);
        ConfigureTexture(SharedArmsTexFolder + "/armNormal.png", true, false, 2048);
        ConfigureTexture(SharedArmsTexFolder + "/armAO.png", false, false, 1024);

        string maskPath = SharedArmsTexFolder + "/armMetallicSmoothness.png";
        EnsurePackedMask(null, SharedArmsTexFolder + "/armRoughness.png", maskPath, forceRebuild, 1024);

        return CreateOrUpdateUrpLitMat(
            SharedArmsMatPath,
            urpLit,
            SharedArmsTexFolder + "/armColor.png",
            SharedArmsTexFolder + "/armNormal.png",
            maskPath,
            SharedArmsTexFolder + "/armAO.png",
            null,
            Color.white,
            0.0f,
            0.65f,
            Color.black);
    }

    private static void SetupAcrPack(Shader urpLit, Material sharedArmsMat, bool forceRebuild)
    {
        ConfigureFbxImport(AcrFbxPath, new[] { "Idle", "Walk", "Run" });

        ConfigureTexture(AcrTexFolder + "/Rifle_albedo.jpeg", false, true, 2048);
        ConfigureTexture(AcrTexFolder + "/Rifle_normal.jpeg", true, false, 2048);
        ConfigureTexture(AcrTexFolder + "/Rifle_AO.jpeg", false, false, 1024);
        string rifleMask = AcrTexFolder + "/Rifle_MetallicSmoothness.png";
        EnsurePackedMask(AcrTexFolder + "/Rifle_metallic.jpeg", AcrTexFolder + "/Rifle_roughness.jpeg", rifleMask, forceRebuild, 1024);

        ConfigureTexture(AcrTexFolder + "/Silencer_albedo.jpeg", false, true, 1024);
        ConfigureTexture(AcrTexFolder + "/Silencer_normal.jpeg", true, false, 1024);
        string silencerMask = AcrTexFolder + "/Silencer_MetallicSmoothness.png";
        EnsurePackedMask(AcrTexFolder + "/Silencer_metallic.jpeg", AcrTexFolder + "/Silencer_roughness.jpeg", silencerMask, forceRebuild, 1024);

        ConfigureTexture(AcrTexFolder + "/Scope_albedo.jpeg", false, true, 1024);
        ConfigureTexture(AcrTexFolder + "/ACRSketchfab_Scope_Normal.tga.png", true, false, 1024);
        ConfigureTexture(AcrTexFolder + "/Scope_emissive.jpeg", false, true, 1024);
        string scopeAlbedoAlpha = AcrTexFolder + "/Scope_AlbedoAlpha.png";
        EnsureAlbedoWithOpacityMask(
            AcrTexFolder + "/Scope_albedo.jpeg",
            AcrTexFolder + "/ScopeOpacity.png",
            scopeAlbedoAlpha,
            forceRebuild,
            1024);
        string scopeMask = AcrTexFolder + "/Scope_MetallicSmoothness.png";
        EnsurePackedMask(AcrTexFolder + "/Scope_metallic.jpeg", AcrTexFolder + "/Scope_roughness.jpeg", scopeMask, forceRebuild, 1024);

        ConfigureTexture(AcrTexFolder + "/Pmag_albedo.jpeg", false, true, 1024);
        ConfigureTexture(AcrTexFolder + "/Pmag_normal.jpeg", true, false, 1024);
        string pmagMask = AcrTexFolder + "/Pmag_MetallicSmoothness.png";
        EnsurePackedMask(AcrTexFolder + "/Pmag_metallic.jpeg", AcrTexFolder + "/Pmag_roughness.jpeg", pmagMask, forceRebuild, 1024);

        Material rifleMat = CreateOrUpdateUrpLitMat(
            AcrMatFolder + "/ACR_Rifle_URP.mat", urpLit,
            AcrTexFolder + "/Rifle_albedo.jpeg", AcrTexFolder + "/Rifle_normal.jpeg",
            rifleMask, AcrTexFolder + "/Rifle_AO.jpeg", null,
            Color.white, 1.0f, 0.85f, Color.black);

        Material silencerMat = CreateOrUpdateUrpLitMat(
            AcrMatFolder + "/ACR_Silencer_URP.mat", urpLit,
            AcrTexFolder + "/Silencer_albedo.jpeg", AcrTexFolder + "/Silencer_normal.jpeg",
            silencerMask, null, null,
            Color.white, 1.0f, 0.82f, Color.black);

        string scopeMapToUse = File.Exists(scopeAlbedoAlpha) ? scopeAlbedoAlpha : (AcrTexFolder + "/Scope_albedo.jpeg");
        Material scopeMat = CreateOrUpdateUrpLitMat(
            AcrMatFolder + "/ACR_Scope_URP.mat", urpLit,
            scopeMapToUse, AcrTexFolder + "/ACRSketchfab_Scope_Normal.tga.png",
            scopeMask, null, AcrTexFolder + "/Scope_emissive.jpeg",
            Color.white, 1.0f, 0.88f, Color.white * 1.6f);

        if (scopeMat.HasProperty("_AlphaClip")) scopeMat.SetFloat("_AlphaClip", 1.0f);
        if (scopeMat.HasProperty("_Cutoff")) scopeMat.SetFloat("_Cutoff", 0.5f);
        if (scopeMat.HasProperty("_Cull")) scopeMat.SetFloat("_Cull", 0f);
        scopeMat.EnableKeyword("_ALPHATEST_ON");
        scopeMat.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(scopeMat);

        Material holoDotMat = CreateOrUpdateHoloDotMat(AcrMatFolder + "/ACR_HoloDot_URP.mat");

        Material pmagMat = CreateOrUpdateUrpLitMat(
            AcrMatFolder + "/ACR_Pmag_URP.mat", urpLit,
            AcrTexFolder + "/Pmag_albedo.jpeg", AcrTexFolder + "/Pmag_normal.jpeg",
            pmagMask, null, null,
            Color.white, 0.85f, 0.72f, Color.black);

        Dictionary<string, Material> matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", sharedArmsMat },
            { "silencer", silencerMat },
            { "scope", scopeMat },
            { "pmag", pmagMat },
            { "rifle", rifleMat },
            { "foregrip", rifleMat },
            { "acrrifle", rifleMat }
        };

        List<AnimationClip> clips = LoadAllClips(AcrFbxPath);
        AnimationClip drawClip = FindClipByPriority(clips, new[] { "Draw" });
        AnimationClip idleClip = FindClipByPriority(clips, new[] { "Idle" });
        AnimationClip walkClip = FindClipByPriority(clips, new[] { "Walk" });
        AnimationClip runClip = FindClipByPriority(clips, new[] { "Run" });
        AnimationClip shootClip = FindClipByPriority(clips, new[] { "OneShot", "Shoot" });
        AnimationClip reloadClip = FindClipByPriority(clips, new[] { "Reload_Fast", "Reload" });
        AnimationClip inspectClip = FindClipByPriority(clips, new[] { "rifle_inspect", "inspect" });

        AnimatorController controller = BuildFpsAnimatorController(
            AcrControllerPath, forceRebuild,
            drawClip, idleClip, walkClip, runClip, shootClip, reloadClip, reloadClip, inspectClip);

        BuildCalibratedViewmodelPrefab(
            AcrFbxPath,
            AcrFpsPrefabPath,
            "ACR_FPS_Hands",
            controller,
            idleClip,
            reloadClip,
            reloadClip,
            drawClip != null,
            walkClip != null,
            runClip != null,
            inspectClip != null,
            false,
            true,
            0.86f,
            0.80f,
            new Vector3(0.03f, -0.04f, 0.02f),
            new Vector3(8f, -16f, 4f),
            matMap,
            rifleMat,
            holoDotMat,
            "Rif",
            forceRebuild);

        BuildWorldWeaponPrefab(
            AcrFbxPath,
            AcrWorldPrefabPath,
            AcrWorldMeshPath,
            "ACR_Weapon",
            idleClip,
            0.84f,
            matMap,
            rifleMat,
            forceRebuild);
    }

    private static void SetupSaigaPack(Shader urpLit, Material sharedArmsMat, bool forceRebuild)
    {
        ConfigureFbxImport(SaigaFbxPath, new[] { "Saiga_Idle", "Saiga_Walk", "Idle", "Walk" });

        ConfigureTexture(SaigaTexFolder + "/01_-_Default_Base_Color.png", false, true, 2048);
        ConfigureTexture(SaigaTexFolder + "/01_-_Default_Normal_OpenGL.png", true, false, 2048);
        ConfigureTexture(SaigaTexFolder + "/01_-_Default_Mixed_AO.png", false, false, 1024);
        string saigaMask = SaigaTexFolder + "/Saiga_MetallicSmoothness.png";
        EnsurePackedMask(
            SaigaTexFolder + "/01_-_Default_Metallic.png",
            SaigaTexFolder + "/01_-_Default_Roughness.png",
            saigaMask, forceRebuild, 1024);

        Material saigaMat = CreateOrUpdateUrpLitMat(
            SaigaMatFolder + "/Saiga_URP.mat", urpLit,
            SaigaTexFolder + "/01_-_Default_Base_Color.png",
            SaigaTexFolder + "/01_-_Default_Normal_OpenGL.png",
            saigaMask,
            SaigaTexFolder + "/01_-_Default_Mixed_AO.png",
            null,
            Color.white, 1.0f, 0.84f, Color.black);

        Dictionary<string, Material> matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            { "arms", sharedArmsMat },
            { "25", saigaMat },
            { "box001", saigaMat },
            { "saiga", saigaMat }
        };

        List<AnimationClip> clips = LoadAllClips(SaigaFbxPath);
        AnimationClip idleClip = FindClipByPriority(clips, new[] { "Saiga_Idle", "Idle" });
        AnimationClip walkClip = FindClipByPriority(clips, new[] { "Saiga_Walk", "Walk" });
        AnimationClip shootClip = FindClipByPriority(clips, new[] { "Saiga_Fire", "OneShot" });
        AnimationClip reloadFast = FindClipByPriority(clips, new[] { "Saiga_Reload_Fast" });
        AnimationClip reloadFull = FindClipByPriority(clips, new[] { "Saiga_Reload_Full" });

        AnimatorController controller = BuildFpsAnimatorController(
            SaigaControllerPath, forceRebuild,
            null, idleClip, walkClip, null, shootClip, reloadFast, reloadFull, null);

        BuildCalibratedViewmodelPrefab(
            SaigaFbxPath,
            SaigaFpsPrefabPath,
            "Saiga_FPS_Hands",
            controller,
            idleClip,
            reloadFast,
            reloadFull,
            false,
            walkClip != null,
            false,
            false,
            reloadFull != null,
            false,
            0.84f,
            0.94f,
            new Vector3(0.04f, -0.06f, 0.02f),
            new Vector3(12f, -24f, 6f),
            matMap,
            saigaMat,
            null,
            "Saiga",
            forceRebuild);

        BuildWorldWeaponPrefab(
            SaigaFbxPath,
            SaigaWorldPrefabPath,
            SaigaWorldMeshPath,
            "Saiga_Weapon",
            idleClip,
            0.84f,
            matMap,
            saigaMat,
            forceRebuild);
    }

    private static void ConfigureFbxImport(string fbxPath, string[] loopKeywords)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        bool dirty = false;
        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            dirty = true;
        }
        // Generic rig uchun Avatar MAJBURIY: avatarsiz kliplar runtime'da suyaklarga bog'lanmaydi —
        // Animator o'ynaydi, lekin qo'l/qurol JIM qoladi (o'q otish/reload ko'rinmaydi)!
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
            bool shouldLoop = false;
            for (int k = 0; k < loopKeywords.Length; k++)
            {
                if (c.name.EndsWith(loopKeywords[k], StringComparison.OrdinalIgnoreCase))
                {
                    shouldLoop = true;
                    break;
                }
            }

            if (c.loopTime != shouldLoop || c.loopPose != shouldLoop)
            {
                c.loopTime = shouldLoop;
                c.loopPose = shouldLoop;
                dirty = true;
            }
        }

        if (dirty)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static void ConfigureTexture(string path, bool isNormalMap, bool isSrgb, int maxSize, bool alphaIsTransparency = false)
    {
        if (!File.Exists(path)) return;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;

        TextureImporterType wantedType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != wantedType ||
            ti.sRGBTexture != isSrgb ||
            ti.maxTextureSize != maxSize ||
            ti.alphaIsTransparency != alphaIsTransparency)
        {
            ti.textureType = wantedType;
            ti.sRGBTexture = isSrgb;
            ti.maxTextureSize = maxSize;
            ti.alphaIsTransparency = alphaIsTransparency;
            ti.SaveAndReimport();
        }
    }

    private static void EnsureAlbedoWithOpacityMask(
        string albedoPath,
        string opacityPath,
        string outPath,
        bool forceRebuild,
        int maxSize)
    {
        if (!File.Exists(albedoPath) || !File.Exists(opacityPath)) return;

        if (forceRebuild || !File.Exists(outPath))
        {
            Texture2D albedoTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            Texture2D opacityTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D combined = null;

            try
            {
                ImageConversion.LoadImage(albedoTex, File.ReadAllBytes(albedoPath));
                ImageConversion.LoadImage(opacityTex, File.ReadAllBytes(opacityPath));

                int w = Mathf.Min(Mathf.Max(albedoTex.width, opacityTex.width), maxSize);
                int h = Mathf.Min(Mathf.Max(albedoTex.height, opacityTex.height), maxSize);

                int aw = albedoTex.width;
                int ah = albedoTex.height;
                Color32[] aPix = albedoTex.GetPixels32();

                int ow = opacityTex.width;
                int oh = opacityTex.height;
                Color32[] oPix = opacityTex.GetPixels32();

                Color32[] outPix = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    int ay = Mathf.Clamp((y * ah) / h, 0, ah - 1);
                    int oy = Mathf.Clamp((y * oh) / h, 0, oh - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int ax = Mathf.Clamp((x * aw) / w, 0, aw - 1);
                        int ox = Mathf.Clamp((x * ow) / w, 0, ow - 1);
                        Color32 a = aPix[ay * aw + ax];
                        byte op = oPix[oy * ow + ox].r;
                        byte alpha = op < 230 ? (byte)0 : (byte)255;
                        outPix[y * w + x] = new Color32(a.r, a.g, a.b, alpha);
                    }
                }

                combined = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                combined.SetPixels32(outPix);
                combined.Apply(false, false);
                File.WriteAllBytes(outPath, ImageConversion.EncodeToPNG(combined));
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(albedoTex);
                UnityEngine.Object.DestroyImmediate(opacityTex);
                if (combined != null) UnityEngine.Object.DestroyImmediate(combined);
            }
        }

        ConfigureTexture(outPath, false, true, maxSize, true);
    }

    private static Material CreateOrUpdateHoloDotMat(string matPath)
    {
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpUnlit == null) urpUnlit = Shader.Find("Sprites/Default");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(urpUnlit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader != urpUnlit)
        {
            mat.shader = urpUnlit;
        }

        Color dotColor = new Color(2.6f, 0.14f, 0.08f, 1.0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dotColor);
        mat.color = dotColor;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsurePackedMask(string metalPath, string roughPath, string outPath, bool forceRebuild, int maxSize)
    {
        if (!File.Exists(roughPath)) return;

        if (forceRebuild || !File.Exists(outPath))
        {
            Texture2D roughTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D metalTex = !string.IsNullOrEmpty(metalPath) && File.Exists(metalPath)
                ? new Texture2D(2, 2, TextureFormat.RGBA32, false, true)
                : null;
            Texture2D packed = null;

            try
            {
                ImageConversion.LoadImage(roughTex, File.ReadAllBytes(roughPath));
                if (metalTex != null) ImageConversion.LoadImage(metalTex, File.ReadAllBytes(metalPath));

                int w = metalTex != null ? Mathf.Max(metalTex.width, roughTex.width) : roughTex.width;
                int h = metalTex != null ? Mathf.Max(metalTex.height, roughTex.height) : roughTex.height;
                w = Mathf.Min(w, maxSize);
                h = Mathf.Min(h, maxSize);

                int rw = roughTex.width;
                int rh = roughTex.height;
                Color32[] rPix = roughTex.GetPixels32();

                int mw = metalTex != null ? metalTex.width : 1;
                int mh = metalTex != null ? metalTex.height : 1;
                Color32[] mPix = metalTex != null ? metalTex.GetPixels32() : null;

                Color32[] outPix = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    int ry = Mathf.Clamp((y * rh) / h, 0, rh - 1);
                    int my = Mathf.Clamp((y * mh) / h, 0, mh - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int rx = Mathf.Clamp((x * rw) / w, 0, rw - 1);
                        int mx = Mathf.Clamp((x * mw) / w, 0, mw - 1);
                        byte m = mPix != null ? mPix[my * mw + mx].r : (byte)0;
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
                UnityEngine.Object.DestroyImmediate(roughTex);
                if (metalTex != null) UnityEngine.Object.DestroyImmediate(metalTex);
                if (packed != null) UnityEngine.Object.DestroyImmediate(packed);
            }
        }

        ConfigureTexture(outPath, false, false, maxSize);
    }

    private static Material CreateOrUpdateUrpLitMat(
        string matPath,
        Shader shader,
        string albedoPath,
        string normalPath,
        string maskPath,
        string aoPath,
        string emissivePath,
        Color baseColor,
        float metallic,
        float smoothness,
        Color emissionColor)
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
        Texture2D emissive = LoadTex(emissivePath);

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

        if (emissive != null && mat.HasProperty("_EmissionMap"))
        {
            mat.SetTexture("_EmissionMap", emissive);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            mat.EnableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D LoadTex(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static List<AnimationClip> LoadAllClips(string fbxPath)
    {
        List<AnimationClip> result = new List<AnimationClip>();
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(clip);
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

    private static AnimationClip FindClipByPriority(List<AnimationClip> clips, string[] suffixes)
    {
        for (int s = 0; s < suffixes.Length; s++)
        {
            string suffix = suffixes[s];
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i].name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return clips[i];
                }
            }
        }
        return null;
    }

    private static AnimatorController BuildFpsAnimatorController(
        string controllerPath,
        bool forceRebuild,
        AnimationClip drawClip,
        AnimationClip idleClip,
        AnimationClip walkClip,
        AnimationClip runClip,
        AnimationClip shootClip,
        AnimationClip reloadClip,
        AnimationClip reloadEmptyClip,
        AnimationClip inspectClip)
    {
        if (forceRebuild && File.Exists(controllerPath))
        {
            AssetDatabase.DeleteAsset(controllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AddParam(controller, "IsMoving", AnimatorControllerParameterType.Bool);
        AddParam(controller, "IsSprinting", AnimatorControllerParameterType.Bool);
        AddParam(controller, "Shoot", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Reload", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "ReloadEmpty", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Watch", AnimatorControllerParameterType.Trigger);
        AddParam(controller, "Take", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        if (walkClip != null)
        {
            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;

            AddBoolTransition(idleState, walkState, "IsMoving", true, 0.12f);
            AddBoolTransition(walkState, idleState, "IsMoving", false, 0.14f);

            if (runClip != null)
            {
                AnimatorState runState = sm.AddState("Run");
                runState.motion = runClip;

                AddBoolTransition(walkState, runState, "IsSprinting", true, 0.10f);
                AddBoolTransition(runState, walkState, "IsSprinting", false, 0.12f);

                AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
                idleToRun.hasExitTime = false;
                idleToRun.duration = 0.10f;
                idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
                idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");

                AddBoolTransition(runState, idleState, "IsMoving", false, 0.14f);
            }
        }

        if (drawClip != null)
        {
            AnimatorState takeState = sm.AddState("Take");
            takeState.motion = drawClip;
            AddExitToIdle(takeState, idleState, 0.90f, 0.10f);
            AddAnyTrigger(sm, takeState, "Take", 0.04f, false);
        }

        if (shootClip != null)
        {
            AnimatorState shootState = sm.AddState("Shoot");
            shootState.motion = shootClip;
            AddExitToIdle(shootState, idleState, 0.85f, 0.08f);
            AddAnyTrigger(sm, shootState, "Shoot", 0.02f, true);
        }

        if (reloadClip != null)
        {
            AnimatorState reloadState = sm.AddState("Reload");
            reloadState.motion = reloadClip;
            AddExitToIdle(reloadState, idleState, 0.94f, 0.10f);
            AddAnyTrigger(sm, reloadState, "Reload", 0.06f, false);
        }

        if (reloadEmptyClip != null)
        {
            AnimatorState reloadEmptyState = sm.AddState("ReloadEmpty");
            reloadEmptyState.motion = reloadEmptyClip;
            AddExitToIdle(reloadEmptyState, idleState, 0.94f, 0.10f);
            AddAnyTrigger(sm, reloadEmptyState, "ReloadEmpty", 0.06f, false);
        }

        if (inspectClip != null)
        {
            AnimatorState watchState = sm.AddState("Watch");
            watchState.motion = inspectClip;
            AddExitToIdle(watchState, idleState, 0.92f, 0.12f);
            AddAnyTrigger(sm, watchState, "Watch", 0.08f, false);
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void AddParam(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        controller.AddParameter(new AnimatorControllerParameter { name = name, type = type });
    }

    private static void AddBoolTransition(AnimatorState from, AnimatorState to, string param, bool value, float duration)
    {
        AnimatorStateTransition tr = from.AddTransition(to);
        tr.hasExitTime = false;
        tr.duration = duration;
        tr.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
    }

    private static void AddExitToIdle(AnimatorState state, AnimatorState idleState, float exitTime, float duration)
    {
        AnimatorStateTransition tr = state.AddTransition(idleState);
        tr.hasExitTime = true;
        tr.exitTime = exitTime;
        tr.duration = duration;
    }

    private static void AddAnyTrigger(AnimatorStateMachine sm, AnimatorState target, string trigger, float duration, bool canTransitionToSelf)
    {
        AnimatorStateTransition tr = sm.AddAnyStateTransition(target);
        tr.hasExitTime = false;
        tr.duration = duration;
        tr.canTransitionToSelf = canTransitionToSelf;
        tr.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    private static void BuildCalibratedViewmodelPrefab(
        string fbxPath,
        string prefabPath,
        string rootName,
        AnimatorController controller,
        AnimationClip idleClip,
        AnimationClip reloadFastClip,
        AnimationClip reloadEmptyClip,
        bool hasDrawAnim,
        bool hasWalkAnim,
        bool hasRunAnim,
        bool hasInspectAnim,
        bool hasEmptyReload,
        bool isAcr,
        float targetWeaponLength,
        float sightHeightRatio,
        Vector3 sprintLocalPos,
        Vector3 sprintLocalEuler,
        Dictionary<string, Material> matMap,
        Material fallbackWeaponMat,
        Material holoDotMat,
        string weaponBoneKeyword,
        bool forceRebuild)
    {
        if (forceRebuild && File.Exists(prefabPath))
        {
            AssetDatabase.DeleteAsset(prefabPath);
        }

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbxAsset == null) return;

        GameObject root = new GameObject(rootName);
        try
        {
            GameObject modelChild = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (modelChild == null) modelChild = UnityEngine.Object.Instantiate(fbxAsset);
            modelChild.name = rootName + "_Rig";
            modelChild.transform.SetParent(root.transform, false);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            CleanNonEssentialNodes(modelChild.transform);
            AssignRendererMaterials(modelChild.transform, matMap, fallbackWeaponMat, true);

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

            Transform weaponBone = FindTransformExactIgnoreCase(modelChild.transform, weaponBoneKeyword);
            if (weaponBone == null) weaponBone = FindTransformIgnoreCase(modelChild.transform, "Rif");
            if (weaponBone == null) weaponBone = modelChild.transform;

            Vector3 adsLocalPos = new Vector3(-0.08f, 0.03f, -0.05f);
            Vector3 muzzleLocalPos = new Vector3(0.08f, -0.05f, 0.72f);
            Vector3 ejectLocalPos = new Vector3(0.11f, -0.04f, 0.34f);
            bool hasHoloDot = false;
            Vector3 holoDotLocalPos = Vector3.zero;

            GameObject muzzleObj = new GameObject("MuzzlePoint");
            GameObject ejectObj = new GameObject("EjectionPort");

            if (idleClip != null)
            {
                try
                {
                    AnimationMode.StartAnimationMode();
                    SampleClip(modelChild, idleClip);

                    AlignAndCalibrateViewmodel(
                        modelChild,
                        idleClip,
                        isAcr,
                        targetWeaponLength,
                        sightHeightRatio,
                        out adsLocalPos,
                        out muzzleLocalPos,
                        out ejectLocalPos,
                        out hasHoloDot,
                        out holoDotLocalPos);

                    muzzleObj.transform.position = root.transform.TransformPoint(muzzleLocalPos);
                    muzzleObj.transform.rotation = root.transform.rotation;
                    muzzleObj.transform.SetParent(weaponBone, true);

                    ejectObj.transform.position = root.transform.TransformPoint(ejectLocalPos);
                    ejectObj.transform.rotation = root.transform.rotation;
                    ejectObj.transform.SetParent(weaponBone, true);
                }
                finally
                {
                    if (AnimationMode.InAnimationMode())
                    {
                        AnimationMode.StopAnimationMode();
                    }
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
            rig.sprintLocalPos = sprintLocalPos;
            rig.sprintLocalEuler = sprintLocalEuler;
            rig.reloadDuration = reloadFastClip != null ? Mathf.Max(0.8f, reloadFastClip.length) : 2.0f;
            rig.reloadEmptyDuration = reloadEmptyClip != null ? Mathf.Max(0.8f, reloadEmptyClip.length) : rig.reloadDuration;
            rig.hasEmptyReload = hasEmptyReload;
            rig.hasWalkAnim = hasWalkAnim;
            rig.hasRunAnim = hasRunAnim;
            rig.hasInspectAnim = hasInspectAnim;
            rig.hasDrawAnim = hasDrawAnim;

            Debug.Log($"[FpsPackAutoSetup] {rootName}: ads={adsLocalPos:F3} muzzle={muzzleLocalPos:F3} reload={rig.reloadDuration:F2}s empty={rig.reloadEmptyDuration:F2}s");
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void AlignAndCalibrateViewmodel(
        GameObject modelChild,
        AnimationClip idleClip,
        bool isAcr,
        float targetWeaponLength,
        float sightHeightRatio,
        out Vector3 adsLocalPos,
        out Vector3 muzzleLocalPos,
        out Vector3 ejectLocalPos,
        out bool hasHoloDot,
        out Vector3 holoDotLocalPos)
    {
        Transform t = modelChild.transform;
        hasHoloDot = false;
        holoDotLocalPos = Vector3.zero;

        Quaternion alignRot = ComputeAuthorRigAlignment(t);
        t.rotation = alignRot * t.rotation;
        SampleClip(modelChild, idleClip);

        if (TryGetWeaponMeshBounds(t, out Bounds bScaled))
        {
            float longest = Mathf.Max(bScaled.size.x, bScaled.size.y, bScaled.size.z);
            if (longest > 0.001f)
            {
                float factor = targetWeaponLength / longest;
                t.localScale *= factor;
                SampleClip(modelChild, idleClip);
            }
        }

        Transform headCam = FindTransformIgnoreCase(t, "Head_Cam");
        if (headCam != null)
        {
            t.position -= headCam.position;
            SampleClip(modelChild, idleClip);
        }

        // Chap yeng uchi ekran chetidan toza chiqib ketishi uchun orqaga va biroz pastga joylashtirish:
        t.localPosition += new Vector3(0.005f, -0.045f, 0.005f);
        SampleClip(modelChild, idleClip);

        if (TryGetWeaponMeshBounds(t, out Bounds bEye))
        {
            Vector3 c = bEye.center;
            if (c.z < 0.14f || c.z > 0.72f || c.y < -0.36f || c.y > 0.02f || Mathf.Abs(c.x) > 0.30f)
            {
                Vector3 desiredCenter = new Vector3(0.095f, -0.175f, 0.36f);
                t.localPosition += (desiredCenter - c);
                SampleClip(modelChild, idleClip);
            }
        }

        if (TryGetWeaponMeshBounds(t, out Bounds finalB))
        {
            if (isAcr)
            {
                adsLocalPos = new Vector3(-0.0422f, 0.0353f, -0.015f);

                if (TryGetMaterialSubmeshBounds(t, "silencer", out Bounds silB))
                {
                    muzzleLocalPos = new Vector3(silB.center.x, silB.center.y, silB.max.z + 0.015f);
                }
                else
                {
                    float barrelY = Mathf.Lerp(finalB.min.y, finalB.max.y, 0.58f);
                    muzzleLocalPos = new Vector3(finalB.center.x, barrelY, finalB.max.z + 0.015f);
                }

                float ejectY = Mathf.Lerp(finalB.min.y, finalB.max.y, 0.60f);
                ejectLocalPos = new Vector3(finalB.max.x + 0.01f, ejectY, Mathf.Lerp(finalB.min.z, finalB.max.z, 0.36f));
            }
            else
            {
                adsLocalPos = new Vector3(-0.068f, 0.046f, -0.025f);

                float barrelY = Mathf.Lerp(finalB.min.y, finalB.max.y, 0.68f);
                muzzleLocalPos = new Vector3(finalB.center.x, barrelY, finalB.max.z + 0.015f);
                ejectLocalPos = new Vector3(finalB.max.x + 0.01f, barrelY + 0.015f, Mathf.Lerp(finalB.min.z, finalB.max.z, 0.42f));
            }
        }
        else
        {
            adsLocalPos = new Vector3(-0.08f, 0.03f, -0.05f);
            muzzleLocalPos = new Vector3(0.08f, -0.05f, 0.72f);
            ejectLocalPos = new Vector3(0.11f, -0.04f, 0.34f);
        }
    }

    private static bool TryGetMaterialSubmeshBounds(Transform root, string matKeyword, out Bounds subBounds)
    {
        subBounds = default;
        bool hasAny = false;
        SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            if (smrs[i].name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            AccumulateBakedBounds(smrs[i], matKeyword, ref subBounds, ref hasAny);
        }
        return hasAny;
    }

    private static void AccumulateBakedBounds(SkinnedMeshRenderer smr, string matKeywordOrNull, ref Bounds bounds, ref bool hasAny)
    {
        Material[] mats = smr.sharedMaterials;
        Mesh src = smr.sharedMesh;
        if (src == null) return;

        Mesh baked = new Mesh();
        try
        {
            smr.BakeMesh(baked, true);
            Vector3[] verts = baked.vertices;
            Vector3 smrPos = smr.transform.position;
            Quaternion smrRot = smr.transform.rotation;

            if (string.IsNullOrEmpty(matKeywordOrNull))
            {
                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 wp = smrPos + smrRot * verts[v];
                    if (!hasAny) { bounds = new Bounds(wp, Vector3.zero); hasAny = true; }
                    else bounds.Encapsulate(wp);
                }
                return;
            }

            if (mats == null) return;
            for (int s = 0; s < baked.subMeshCount && s < mats.Length; s++)
            {
                if (mats[s] == null || mats[s].name.IndexOf(matKeywordOrNull, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                int[] tris = baked.GetTriangles(s);
                for (int t = 0; t < tris.Length; t++)
                {
                    Vector3 wp = smrPos + smrRot * verts[tris[t]];
                    if (!hasAny) { bounds = new Bounds(wp, Vector3.zero); hasAny = true; }
                    else bounds.Encapsulate(wp);
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(baked);
        }
    }

    private static Quaternion ComputeAuthorRigAlignment(Transform root)
    {
        Transform armL = FindTransformExactIgnoreCase(root, "Arm_L");
        Transform armR = FindTransformExactIgnoreCase(root, "Arm_R");
        Transform handL = FindTransformExactIgnoreCase(root, "Hand_L");
        Transform handR = FindTransformExactIgnoreCase(root, "Hand_R");
        Transform headCam = FindTransformIgnoreCase(root, "Head_Cam");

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

    private static void BuildWorldWeaponPrefab(
        string fbxPath,
        string prefabPath,
        string meshAssetPath,
        string rootName,
        AnimationClip idleClip,
        float targetLength,
        Dictionary<string, Material> matMap,
        Material fallbackWeaponMat,
        bool forceRebuild)
    {
        if (forceRebuild && File.Exists(prefabPath)) AssetDatabase.DeleteAsset(prefabPath);
        if (forceRebuild && File.Exists(meshAssetPath)) AssetDatabase.DeleteAsset(meshAssetPath);

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbxAsset == null) return;

        GameObject tempRoot = new GameObject("TempWorldExtract");
        GameObject finalRoot = new GameObject(rootName);

        try
        {
            GameObject modelChild = UnityEngine.Object.Instantiate(fbxAsset, tempRoot.transform);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            CleanNonEssentialNodes(modelChild.transform);
            AssignRendererMaterials(modelChild.transform, matMap, fallbackWeaponMat, false);

            if (idleClip != null)
            {
                try
                {
                    AnimationMode.StartAnimationMode();
                    SampleClip(modelChild, idleClip);
                    modelChild.transform.rotation = ComputeAuthorRigAlignment(modelChild.transform) * modelChild.transform.rotation;
                    SampleClip(modelChild, idleClip);

                    Renderer weaponRend = FindPrimaryWeaponRenderer(modelChild.transform);
                    if (weaponRend != null)
                    {
                        Bounds wb = weaponRend.bounds;
                        float longest = Mathf.Max(wb.size.x, wb.size.y, wb.size.z);
                        float scaleFactor = longest > 0.001f ? (targetLength / longest) : 1f;

                        if (weaponRend is SkinnedMeshRenderer smr)
                        {
                            Mesh baked = new Mesh { name = rootName + "_Mesh" };
                            smr.BakeMesh(baked, false);
                            baked.RecalculateBounds();
                            AssetDatabase.CreateAsset(baked, meshAssetPath);

                            GameObject meshObj = new GameObject("Model");
                            meshObj.transform.SetParent(finalRoot.transform, false);
                            MeshFilter mf = meshObj.AddComponent<MeshFilter>();
                            mf.sharedMesh = baked;
                            MeshRenderer mr = meshObj.AddComponent<MeshRenderer>();
                            mr.sharedMaterials = smr.sharedMaterials;
                            mr.shadowCastingMode = ShadowCastingMode.On;

                            Quaternion bakedToWorld = smr.transform.rotation;
                            Vector3 worldScale = smr.transform.lossyScale * scaleFactor;
                            meshObj.transform.localRotation = bakedToWorld;
                            meshObj.transform.localScale = worldScale;

                            Bounds centered = mr.bounds;
                            meshObj.transform.position -= centered.center;
                        }
                        else if (weaponRend is MeshRenderer staticMr)
                        {
                            MeshFilter srcMf = staticMr.GetComponent<MeshFilter>();
                            if (srcMf != null && srcMf.sharedMesh != null)
                            {
                                GameObject meshObj = new GameObject("Model");
                                meshObj.transform.SetParent(finalRoot.transform, false);
                                MeshFilter mf = meshObj.AddComponent<MeshFilter>();
                                mf.sharedMesh = srcMf.sharedMesh;
                                MeshRenderer mr = meshObj.AddComponent<MeshRenderer>();
                                mr.sharedMaterials = staticMr.sharedMaterials;
                                mr.shadowCastingMode = ShadowCastingMode.On;

                                meshObj.transform.localRotation = staticMr.transform.rotation;
                                meshObj.transform.localScale = staticMr.transform.lossyScale * scaleFactor;
                                Bounds centered = mr.bounds;
                                meshObj.transform.position -= centered.center;
                            }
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

            PrefabUtility.SaveAsPrefabAsset(finalRoot, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tempRoot);
            UnityEngine.Object.DestroyImmediate(finalRoot);
        }
    }

    private static Renderer FindPrimaryWeaponRenderer(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            return renderers[i];
        }
        return null;
    }

    private static bool TryGetWeaponMeshBounds(Transform root, out Bounds combined)
    {
        combined = default;
        bool hasAny = false;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r.name.IndexOf("arm", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (r is SkinnedMeshRenderer smr)
            {
                AccumulateBakedBounds(smr, null, ref combined, ref hasAny);
            }
            else if (!hasAny)
            {
                combined = r.bounds;
                hasAny = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }
        return hasAny;
    }

    private static void SampleClip(GameObject target, AnimationClip clip)
    {
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(target, clip, 0f);
        AnimationMode.EndSampling();
    }

    private static void CleanNonEssentialNodes(Transform root)
    {
        Camera[] cams = root.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cams.Length; i++) UnityEngine.Object.DestroyImmediate(cams[i]);

        Light[] lights = root.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++) UnityEngine.Object.DestroyImmediate(lights[i]);

        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
    }

    private static void AssignRendererMaterials(
        Transform root,
        Dictionary<string, Material> matMap,
        Material fallbackWeaponMat,
        bool disableShadows)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (disableShadows)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
            }

            Material[] current = r.sharedMaterials;
            Material[] next = new Material[current.Length];
            for (int m = 0; m < current.Length; m++)
            {
                string matName = current[m] != null ? current[m].name : r.name;
                next[m] = ResolveMappedMaterial(matName, r.name, matMap, fallbackWeaponMat);
            }
            r.sharedMaterials = next;
        }
    }

    private static Material ResolveMappedMaterial(
        string matName,
        string rendererName,
        Dictionary<string, Material> matMap,
        Material fallbackWeaponMat)
    {
        string combined = (matName + " " + rendererName).ToLowerInvariant();
        foreach (KeyValuePair<string, Material> kv in matMap)
        {
            if (kv.Value != null && combined.Contains(kv.Key.ToLowerInvariant()))
            {
                return kv.Value;
            }
        }
        return fallbackWeaponMat;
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

    private static Transform FindTransformIgnoreCase(Transform root, string keyword)
    {
        if (root.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindTransformIgnoreCase(root.GetChild(i), keyword);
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
