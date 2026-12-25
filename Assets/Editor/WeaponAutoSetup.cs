#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// AK-74M modelini tozalash (taxta taglikni olib tashlash), URP PBR tekstura va material yaratish,
/// o'lcham/yo'nalishni normallashtirish va askar qo'liga avtomatik moslash Editor vositasi.
/// </summary>
[InitializeOnLoad]
public static class WeaponAutoSetup
{
    private const string AkFbxPath = "Assets/Models/Weapons/AK74M/AK74M.fbx";
    private const string TexturesFolder = "Assets/Models/Weapons/AK74M/Textures";
    private const string MaterialsFolder = "Assets/Models/Weapons/AK74M/Materials";
    private const string MaterialPath = "Assets/Models/Weapons/AK74M/Materials/AK74M_URP.mat";
    private const string WeaponResourcesFolder = "Assets/Resources/Weapons";
    private const string WeaponPrefabPath = "Assets/Resources/Weapons/AK74M_Weapon.prefab";
    private const string SoldierPrefabPath = "Assets/Resources/Player/SoldierVisual.prefab";
    private const string IdleAimingAnimPath = "Assets/Animations/Player/idle_aiming.fbx";
    private const string SessionKey = "WeaponAutoSetup_Done_v6";
    private const string VersionPrefKey = "SciFiShooter_SetupVersion";
    private const string WeaponVersionPrefKey = "SciFiShooter_WeaponSetupVersion";
    private const int CurrentWeaponSetupVersion = 6;

    private readonly struct WeaponGripPoints
    {
        public readonly Vector3 LeftHandPalm;
        public readonly Vector3 MagPalm;
        public readonly Vector3 BoltPalm;

        public WeaponGripPoints(Vector3 leftHandPalm, Vector3 magPalm, Vector3 boltPalm)
        {
            LeftHandPalm = leftHandPalm;
            MagPalm = magPalm;
            BoltPalm = boltPalm;
        }
    }

    static WeaponAutoSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(AkFbxPath)) return;
        if (EditorPrefs.GetInt(VersionPrefKey, 0) < 3 && File.Exists("Assets/Models/Player/Soldier.fbx")) return;
        if (File.Exists(WeaponPrefabPath) && EditorPrefs.GetInt(WeaponVersionPrefKey, 0) >= CurrentWeaponSetupVersion) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        SessionState.SetBool(SessionKey, true);
        RunSetup(true);
    }

    [MenuItem("SciFi Shooter/Setup AK-74M Weapon")]
    public static void SetupMenu()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool forceRebuild)
    {
        if (!File.Exists(AkFbxPath))
        {
            Debug.LogError("[WeaponAutoSetup] AK74M.fbx topilmadi: " + AkFbxPath);
            return;
        }

        EnsureFolder(TexturesFolder);
        EnsureFolder(MaterialsFolder);
        EnsureFolder(WeaponResourcesFolder);

        ConfigureWeaponFbxImport();
        ConfigureTextureImportsAndPackMask(forceRebuild);

        Material akMaterial = CreateOrUpdateUrpMaterial();
        WeaponGripPoints gripPoints = BuildNormalizedWeaponPrefab(akMaterial, forceRebuild);

        CalibrateToSoldierIdlePose(gripPoints);

        EditorPrefs.SetInt(WeaponVersionPrefKey, CurrentWeaponSetupVersion);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[WeaponAutoSetup] AK-74M v4 tayyor: URP PBR material, o'lcham, MuzzlePoint, MagPoint, BoltPoint va qo'l/yelka nuqtalari sozlandi!");
    }

    private static void ConfigureWeaponFbxImport()
    {
        ModelImporter importer = AssetImporter.GetAtPath(AkFbxPath) as ModelImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            changed = true;
        }
        if (importer.importAnimation)
        {
            importer.importAnimation = false;
            changed = true;
        }
        if (importer.importCameras)
        {
            importer.importCameras = false;
            changed = true;
        }
        if (importer.importLights)
        {
            importer.importLights = false;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static void ConfigureTextureImportsAndPackMask(bool forceRebuild)
    {
        string normalPath = TexturesFolder + "/ak74m_Normal.png";
        TextureImporter normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        string maskPath = TexturesFolder + "/ak74m_MetallicSmoothness.png";
        string metalPath = TexturesFolder + "/ak74m_Metallic.png";
        string roughPath = TexturesFolder + "/ak74m_Roughness.png";

        if ((forceRebuild || !File.Exists(maskPath)) && File.Exists(metalPath) && File.Exists(roughPath))
        {
            PackMetallicSmoothnessTexture(metalPath, roughPath, maskPath);
            AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceUpdate);
        }

        TextureImporter maskImporter = AssetImporter.GetAtPath(maskPath) as TextureImporter;
        if (maskImporter != null && maskImporter.sRGBTexture)
        {
            maskImporter.sRGBTexture = false;
            maskImporter.SaveAndReimport();
        }
    }

    private static void PackMetallicSmoothnessTexture(string metalPath, string roughPath, string outPath)
    {
        Texture2D metalTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        Texture2D roughTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        Texture2D packedTex = null;

        try
        {
            ImageConversion.LoadImage(metalTex, File.ReadAllBytes(metalPath));
            ImageConversion.LoadImage(roughTex, File.ReadAllBytes(roughPath));

            int w = metalTex.width;
            int h = metalTex.height;
            int rw = roughTex.width;
            int rh = roughTex.height;

            Color32[] metalPixels = metalTex.GetPixels32();
            Color32[] roughPixels = roughTex.GetPixels32();
            Color32[] outPixels = new Color32[w * h];

            bool sameSize = (w == rw && h == rh);
            for (int y = 0; y < h; y++)
            {
                int ry = sameSize ? y : Mathf.Clamp((y * rh) / h, 0, rh - 1);
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int rIdx = sameSize ? idx : (ry * rw + Mathf.Clamp((x * rw) / w, 0, rw - 1));
                    byte metallic = metalPixels[idx].r;
                    byte smoothness = (byte)(255 - roughPixels[rIdx].r);
                    outPixels[idx] = new Color32(metallic, metallic, metallic, smoothness);
                }
            }

            packedTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            packedTex.SetPixels32(outPixels);
            packedTex.Apply(false, false);

            byte[] png = ImageConversion.EncodeToPNG(packedTex);
            File.WriteAllBytes(outPath, png);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(metalTex);
            UnityEngine.Object.DestroyImmediate(roughTex);
            if (packedTex != null) UnityEngine.Object.DestroyImmediate(packedTex);
        }
    }

    private static Material CreateOrUpdateUrpMaterial()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        else if (mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/ak74m_Albedo.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/ak74m_Normal.png");
        Texture2D metalSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/ak74m_MetallicSmoothness.png");
        Texture2D ao = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/ak74m_AO.png");

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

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

        if (metalSmooth != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", metalSmooth);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);

        if (ao != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", ao);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 1.0f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static WeaponGripPoints BuildNormalizedWeaponPrefab(Material akMaterial, bool forceRebuild)
    {
        if (forceRebuild && File.Exists(WeaponPrefabPath))
        {
            AssetDatabase.DeleteAsset(WeaponPrefabPath);
        }

        Vector3 leftGripPos = new Vector3(-0.006f, 0.04f, 0.30f);
        Vector3 magPalmPos = new Vector3(-0.022f, -0.04f, 0.16f);
        Vector3 boltPalmPos = new Vector3(-0.018f, 0.10f, 0.11f);

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(AkFbxPath);
        if (fbxAsset == null)
        {
            Debug.LogError("[WeaponAutoSetup] AK74M modeli yuklanmadi.");
            return new WeaponGripPoints(leftGripPos, magPalmPos, boltPalmPos);
        }

        GameObject root = new GameObject("AK74M_Weapon");

        try
        {
            GameObject modelChild = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (modelChild == null) modelChild = UnityEngine.Object.Instantiate(fbxAsset);
            modelChild.name = "AK74M_Model";
            modelChild.transform.SetParent(root.transform, false);
            modelChild.transform.localPosition = Vector3.zero;
            modelChild.transform.localRotation = Quaternion.identity;
            modelChild.transform.localScale = Vector3.one;

            RemovePlanksAndColliders(modelChild.transform);

            MeshRenderer[] renderers = modelChild.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = akMaterial;
            }

            if (TryComputeCombinedBounds(renderers, out Bounds rawBounds))
            {
                LogPartBounds(renderers);

                float longest = Mathf.Max(rawBounds.size.x, rawBounds.size.y, rawBounds.size.z);
                float scale = 0.94f / Mathf.Max(0.0001f, longest);

                Vector3 forwardAxis = DetermineForwardAxis(rawBounds, renderers);
                Vector3 upAxis = DetermineUpAxis(rawBounds, renderers, forwardAxis);
                Quaternion alignRot = Quaternion.Inverse(Quaternion.LookRotation(forwardAxis, upAxis));

                modelChild.transform.localRotation = alignRot;
                modelChild.transform.localScale = Vector3.one * scale;

                MeshRenderer handleRenderer = FindRendererByKeyword(renderers, "handle_low");
                if (handleRenderer == null) handleRenderer = FindRendererByKeyword(renderers, "handle");
                MeshRenderer triggerRenderer = FindRendererByKeyword(renderers, "trigger_low");
                if (triggerRenderer == null) triggerRenderer = FindRendererByKeyword(renderers, "trigger");

                if (handleRenderer != null && triggerRenderer != null &&
                    handleRenderer.bounds.center.y < triggerRenderer.bounds.center.y)
                {
                    Bounds hb = handleRenderer.bounds;
                    Vector3 gripAnchor = new Vector3(
                        hb.center.x,
                        Mathf.Lerp(hb.min.y, hb.max.y, 0.72f),
                        hb.center.z);
                    modelChild.transform.localPosition -= gripAnchor;
                }
                else if (triggerRenderer != null)
                {
                    Bounds tb = triggerRenderer.bounds;
                    Vector3 gripAnchor = new Vector3(
                        tb.center.x,
                        tb.center.y - 0.016f,
                        tb.center.z - 0.032f);
                    modelChild.transform.localPosition -= gripAnchor;
                }
                else if (TryComputeCombinedBounds(renderers, out Bounds alignedBounds))
                {
                    modelChild.transform.localPosition -= alignedBounds.center;
                }
            }

            Vector3 muzzlePos = new Vector3(0f, 0.06f, 0.65f);
            Vector3 ejectPos = new Vector3(0.032f, 0.06f, 0.14f);
            Vector3 sightPos = new Vector3(0f, 0.115f, 0.04f);
            Vector3 fpsLeftPalmPos = new Vector3(0f, 0.018f, 0.30f);
            Vector3 fpsMagPalmPos = new Vector3(-0.016f, -0.045f, 0.16f);
            Vector3 fpsBoltPalmPos = new Vector3(-0.020f, 0.105f, 0.11f);

            if (TryComputeCombinedBounds(renderers, out Bounds finalBounds))
            {
                MeshRenderer rearSightFinal = FindRendererByKeyword(renderers, "rearsight");
                MeshRenderer magFinal = FindRendererByKeyword(renderers, "mag_low");
                if (magFinal == null) magFinal = FindRendererByKeyword(renderers, "mag");

                float barrelY = rearSightFinal != null
                    ? rearSightFinal.bounds.center.y - 0.024f
                    : Mathf.Lerp(finalBounds.center.y, finalBounds.max.y, 0.35f);

                muzzlePos = new Vector3(0f, barrelY, finalBounds.max.z + 0.01f);
                ejectPos = new Vector3(0.032f, barrelY, magFinal != null ? magFinal.bounds.center.z + 0.01f : 0.14f);
                sightPos = new Vector3(
                    0f,
                    rearSightFinal != null ? rearSightFinal.bounds.max.y + 0.012f : barrelY + 0.055f,
                    0.04f);

                float handguardZ = magFinal != null
                    ? Mathf.Clamp(magFinal.bounds.max.z + 0.075f, 0.24f, 0.34f)
                    : 0.30f;
                float handguardY = barrelY - 0.048f;
                leftGripPos = new Vector3(-0.006f, handguardY, handguardZ);
                fpsLeftPalmPos = new Vector3(0f, barrelY - 0.042f, handguardZ);

                if (magFinal != null)
                {
                    Bounds mb = magFinal.bounds;
                    magPalmPos = new Vector3(-0.022f, mb.center.y - 0.025f, mb.center.z + 0.01f);
                    boltPalmPos = new Vector3(-0.018f, barrelY - 0.005f, mb.center.z - 0.045f);
                    fpsMagPalmPos = new Vector3(-0.016f, mb.center.y - 0.015f, mb.center.z + 0.005f);
                    fpsBoltPalmPos = new Vector3(-0.020f, barrelY + 0.005f, mb.center.z - 0.045f);
                }
            }

            CreateSocket(root.transform, "RightHandGrip", Vector3.zero);
            CreateSocket(root.transform, "MuzzlePoint", muzzlePos);
            CreateSocket(root.transform, "EjectionPort", ejectPos);
            CreateSocket(root.transform, "AimSightPoint", sightPos);
            CreateSocket(root.transform, "LeftHandGrip", leftGripPos);
            CreateSocket(root.transform, "MagPoint", magPalmPos);
            CreateSocket(root.transform, "BoltPoint", boltPalmPos);
            CreateSocket(root.transform, "FpsLeftHandPalm", fpsLeftPalmPos);
            CreateSocket(root.transform, "FpsMagPalm", fpsMagPalmPos);
            CreateSocket(root.transform, "FpsBoltPalm", fpsBoltPalmPos);

            PrefabUtility.SaveAsPrefabAsset(root, WeaponPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        return new WeaponGripPoints(leftGripPos, magPalmPos, boltPalmPos);
    }

    private static void LogPartBounds(MeshRenderer[] renderers)
    {
        string[] keys = { "stock_low", "mag_low", "trigger_low", "handle_low", "rearsight_low" };
        for (int i = 0; i < keys.Length; i++)
        {
            MeshRenderer r = FindRendererByKeyword(renderers, keys[i]);
            if (r != null)
            {
                Debug.Log($"[WeaponAutoSetup] Part {r.name} bounds center={r.bounds.center:F3} size={r.bounds.size:F3}");
            }
        }
    }

    private static void RemovePlanksAndColliders(Transform root)
    {
        List<GameObject> toDestroy = new List<GameObject>();
        CollectPlanksRecursive(root, toDestroy);
        for (int i = 0; i < toDestroy.Count; i++)
        {
            UnityEngine.Object.DestroyImmediate(toDestroy[i]);
        }

        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            UnityEngine.Object.DestroyImmediate(colliders[i]);
        }
    }

    private static void CollectPlanksRecursive(Transform t, List<GameObject> toDestroy)
    {
        for (int i = 0; i < t.childCount; i++)
        {
            Transform child = t.GetChild(i);
            string lower = child.name.ToLowerInvariant();
            if (lower.Contains("plank") || lower.Contains("platform") ||
                lower.EndsWith(".001", StringComparison.Ordinal))
            {
                toDestroy.Add(child.gameObject);
            }
            else
            {
                CollectPlanksRecursive(child, toDestroy);
            }
        }
    }

    private static Vector3 DetermineForwardAxis(Bounds rawBounds, MeshRenderer[] renderers)
    {
        Vector3 forwardAxis;
        if (rawBounds.size.x >= rawBounds.size.y && rawBounds.size.x >= rawBounds.size.z)
        {
            forwardAxis = Vector3.right;
        }
        else if (rawBounds.size.y >= rawBounds.size.x && rawBounds.size.y >= rawBounds.size.z)
        {
            forwardAxis = Vector3.up;
        }
        else
        {
            forwardAxis = Vector3.forward;
        }

        MeshRenderer stock = FindRendererByKeyword(renderers, "stock_low");
        if (stock == null) stock = FindRendererByKeyword(renderers, "stock");
        MeshRenderer mag = FindRendererByKeyword(renderers, "mag_low");
        if (mag == null) mag = FindRendererByKeyword(renderers, "mag");

        if (stock != null && mag != null)
        {
            if (Vector3.Dot(mag.bounds.center - stock.bounds.center, forwardAxis) < 0f)
            {
                forwardAxis = -forwardAxis;
            }
        }
        else if (stock != null && Vector3.Dot(stock.bounds.center - rawBounds.center, forwardAxis) > 0f)
        {
            forwardAxis = -forwardAxis;
        }

        return forwardAxis;
    }

    private static Vector3 DetermineUpAxis(Bounds rawBounds, MeshRenderer[] renderers, Vector3 forwardAxis)
    {
        MeshRenderer mag = FindRendererByKeyword(renderers, "mag_low");
        if (mag == null) mag = FindRendererByKeyword(renderers, "mag");
        MeshRenderer trigger = FindRendererByKeyword(renderers, "trigger_low");
        if (trigger == null) trigger = FindRendererByKeyword(renderers, "trigger");
        MeshRenderer rearSight = FindRendererByKeyword(renderers, "rearsight");

        Vector3 rawUp = Vector3.up;
        if (rearSight != null && mag != null)
        {
            rawUp = rearSight.bounds.center - mag.bounds.center;
        }
        else if (rearSight != null && trigger != null)
        {
            rawUp = rearSight.bounds.center - trigger.bounds.center;
        }
        else if (mag != null)
        {
            rawUp = rawBounds.center - mag.bounds.center;
        }

        Vector3 projected = Vector3.ProjectOnPlane(rawUp, forwardAxis);
        if (projected.sqrMagnitude < 0.0001f)
        {
            projected = Vector3.ProjectOnPlane(Vector3.up, forwardAxis);
            if (projected.sqrMagnitude < 0.0001f) projected = Vector3.forward;
        }

        Vector3[] cardinals =
        {
            Vector3.up, Vector3.down,
            Vector3.right, Vector3.left,
            Vector3.forward, Vector3.back
        };

        Vector3 bestUp = Vector3.up;
        float bestDot = -2f;
        Vector3 projNorm = projected.normalized;

        for (int i = 0; i < cardinals.Length; i++)
        {
            if (Mathf.Abs(Vector3.Dot(cardinals[i], forwardAxis)) > 0.5f) continue;
            float d = Vector3.Dot(cardinals[i], projNorm);
            if (d > bestDot)
            {
                bestDot = d;
                bestUp = cardinals[i];
            }
        }

        return bestUp;
    }

    private static void CalibrateToSoldierIdlePose(WeaponGripPoints gripPoints)
    {
        if (!File.Exists(SoldierPrefabPath) || !File.Exists(IdleAimingAnimPath) || !File.Exists(WeaponPrefabPath))
        {
            return;
        }

        GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefabPath);
        AnimationClip idleClip = LoadFirstClip(IdleAimingAnimPath);
        if (soldierPrefab == null || idleClip == null) return;

        GameObject tempSoldier = UnityEngine.Object.Instantiate(soldierPrefab);
        Vector3 socketLocalPos;
        Quaternion socketLocalRot;
        Vector3 leftWristOffsetInWeapon = Vector3.zero;

        try
        {
            tempSoldier.transform.position = Vector3.zero;
            tempSoldier.transform.rotation = Quaternion.identity;

            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(tempSoldier, idleClip, 0f);
            AnimationMode.EndSampling();

            Animator anim = tempSoldier.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) return;

            Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Transform leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (rightHand == null || leftHand == null) return;

            Transform rightMid = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Transform leftMid = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);

            Vector3 rightPalm = rightMid != null ? Vector3.Lerp(rightHand.position, rightMid.position, 0.55f) : rightHand.position;
            Vector3 leftPalm = leftMid != null ? Vector3.Lerp(leftHand.position, leftMid.position, 0.55f) : leftHand.position;

            float handDist = Vector3.Distance(rightPalm, leftPalm);
            Debug.Log($"[WeaponAutoSetup] Sampled idle_aiming handDist={handDist:F3}m rightPalm={rightPalm:F3} leftPalm={leftPalm:F3}");

            Vector3 handLine = leftPalm - rightPalm;
            Vector3 handFlat = new Vector3(handLine.x, 0f, handLine.z);
            if (handFlat.sqrMagnitude < 0.0001f) handFlat = Vector3.forward;
            handFlat.Normalize();

            Vector3 aimDir = Vector3.Slerp(Vector3.forward, handFlat, 0.25f).normalized;
            Quaternion exactWeaponWorldRot = Quaternion.LookRotation(aimDir, Vector3.up);
            Vector3 adjustedRightPalm = rightPalm + new Vector3(-0.014f, -0.010f, 0.014f);

            socketLocalPos = rightHand.InverseTransformPoint(adjustedRightPalm);
            socketLocalRot = Quaternion.Inverse(rightHand.rotation) * exactWeaponWorldRot;
            leftWristOffsetInWeapon = Quaternion.Inverse(exactWeaponWorldRot) * (leftHand.position - leftPalm);
        }
        finally
        {
            if (AnimationMode.InAnimationMode())
            {
                AnimationMode.StopAnimationMode();
            }
            UnityEngine.Object.DestroyImmediate(tempSoldier);
        }

        GameObject weaponRoot = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
        try
        {
            Transform leftGrip = weaponRoot.transform.Find("LeftHandGrip");
            if (leftGrip != null)
            {
                leftGrip.localPosition = gripPoints.LeftHandPalm + leftWristOffsetInWeapon;
                leftGrip.localRotation = Quaternion.identity;
            }

            Transform magPoint = weaponRoot.transform.Find("MagPoint");
            if (magPoint != null)
            {
                magPoint.localPosition = gripPoints.MagPalm + leftWristOffsetInWeapon;
                magPoint.localRotation = Quaternion.identity;
            }

            Transform boltPoint = weaponRoot.transform.Find("BoltPoint");
            if (boltPoint != null)
            {
                boltPoint.localPosition = gripPoints.BoltPalm + leftWristOffsetInWeapon;
                boltPoint.localRotation = Quaternion.identity;
            }

            Debug.Log($"[WeaponAutoSetup] Calibrated LeftHandGrip={gripPoints.LeftHandPalm + leftWristOffsetInWeapon:F3}, wristOffset={leftWristOffsetInWeapon:F3}");
            PrefabUtility.SaveAsPrefabAsset(weaponRoot, WeaponPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(weaponRoot);
        }

        GameObject soldierRoot = PrefabUtility.LoadPrefabContents(SoldierPrefabPath);
        try
        {
            Animator anim = soldierRoot.GetComponentInChildren<Animator>();
            WeaponHandMount mount = soldierRoot.GetComponentInChildren<WeaponHandMount>();
            if (anim != null && anim.isHuman && mount != null)
            {
                Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (rightHand != null)
                {
                    Transform socket = rightHand.Find("WeaponHandSocket");
                    if (socket == null)
                    {
                        GameObject socketObj = new GameObject("WeaponHandSocket");
                        socketObj.transform.SetParent(rightHand, false);
                        socket = socketObj.transform;
                    }
                    socket.localPosition = socketLocalPos;
                    socket.localRotation = socketLocalRot;
                    mount.rightHandSocket = socket;
                }

                Transform chest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (chest != null)
                {
                    Transform holster = chest.Find("BackHolsterSocket");
                    if (holster == null)
                    {
                        GameObject holsterObj = new GameObject("BackHolsterSocket");
                        holsterObj.transform.SetParent(chest, false);
                        holster = holsterObj.transform;
                    }
                    holster.localPosition = new Vector3(0.05f, 0.08f, -0.17f);
                    holster.localRotation = Quaternion.Euler(55f, 90f, 0f);
                    mount.backHolsterSocket = holster;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(soldierRoot, SoldierPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(soldierRoot);
        }
    }

    private static AnimationClip LoadFirstClip(string fbxPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                return clip;
            }
        }
        return null;
    }

    private static MeshRenderer FindRendererByKeyword(MeshRenderer[] renderers, string keyword)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return renderers[i];
            }
        }
        return null;
    }

    private static bool TryComputeCombinedBounds(MeshRenderer[] renderers, out Bounds combined)
    {
        combined = default;
        bool hasAny = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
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

    private static void CreateSocket(Transform parent, string socketName, Vector3 localPos)
    {
        GameObject obj = new GameObject(socketName);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.identity;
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
