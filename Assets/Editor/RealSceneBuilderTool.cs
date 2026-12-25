using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Unity Editor ichida 1 tugma bilan haqiqiy Static sahna, GPU instancing,
/// Occlusion Culling va Lightmap (pishirilgan yorug'lik) sozlovchi professional vosita.
/// </summary>
public static class RealSceneBuilderTool
{
    [MenuItem("O'yin/0.1. Personaj Sinov Sahnasini Yaratish va Ochish (Personaj_Sinov)", false, 0)]
    public static void BuildAndOpenCharacterWorkshopScene()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Bu vositani Play rejimidan chiqqandan keyin ishlating.", "OK");
            return;
        }

        // 1. Avval 10 ta yangi Mixamo animatsiyasini Humanoid qilib import qilish va 2 qatlamli Animator + AvatarMask qurish:
        SoldierRigAutoSetup.RunSetup(true);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 2. Toza, yengil Personaj Ustaxonasi sahnasini yaratish:
        UnityEngine.SceneManagement.Scene workshopScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Quyosh nuri va haqiqiy Oltin-Quyosh osmoni (Sunset Skybox + PBR ReflectionProbe):
        GameObject sunObj = new GameObject("Workshop_Sun");
        Light sun = sunObj.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.92f, 0.80f);
        sun.intensity = 2.0f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;
        sunObj.transform.rotation = Quaternion.Euler(32f, -34f, 0f);

        Material sunsetSky = TronEnvironmentBuilder.GetOrCreateSunsetSkyboxMaterial();
        if (sunsetSky != null) RenderSettings.skybox = sunsetSky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.64f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.68f, 0.62f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.32f, 0.35f);
        DynamicGI.UpdateEnvironment();

        GameObject probeHolder = new GameObject("Workshop_Reflection");
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Workshop_SkyProbe", probeHolder.transform, new Vector3(0f, 3.0f, 0f), new Vector3(80f, 30f, 80f));

        // Tekis sinov maydoni (60x60m):
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Workshop_Floor";
        floor.transform.position = new Vector3(0f, -0.25f, 0f);
        floor.transform.localScale = new Vector3(60f, 0.5f, 60f);
        floor.isStatic = true;
        Material floorMat = new Material(lit) { color = new Color(0.56f, 0.58f, 0.61f) };
        Texture2D yardTex = Resources.Load<Texture2D>("CityTextures/arena_concrete_yard") ?? Resources.Load<Texture2D>("CityTextures/concrete_diff");
        if (yardTex != null)
        {
            floorMat.mainTexture = yardTex;
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTexture("_BaseMap", yardTex);
            floorMat.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
        }
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // 3 ta sinov nishoni (6m, 14m, 24m) va 1 ta beton to'siq (Crouch/Cover sinovi uchun):
        Material targetMat = new Material(lit) { color = new Color(0.92f, 0.28f, 0.16f) };
        Material wallMat = new Material(lit) { color = new Color(0.46f, 0.48f, 0.52f) };
        float[] targetDists = { 6f, 14f, 24f };
        for (int i = 0; i < targetDists.Length; i++)
        {
            GameObject t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.name = $"Target_{targetDists[i]:0}m";
            t.transform.position = new Vector3((i - 1) * 3.5f, 1.0f, targetDists[i]);
            t.transform.localScale = new Vector3(0.75f, 1.9f, 0.25f);
            t.GetComponent<Renderer>().sharedMaterial = targetMat;
        }

        GameObject coverWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        coverWall.name = "CoverWall_Test";
        coverWall.transform.position = new Vector3(3.2f, 0.65f, 3.0f);
        coverWall.transform.localScale = new Vector3(3.2f, 1.3f, 0.5f);
        coverWall.GetComponent<Renderer>().sharedMaterial = wallMat;

        // Kamera (URP Post-Processing + SMAA bilan):
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 250f;
        UniversalAdditionalCameraData camData = camObj.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.Medium;
        camObj.AddComponent<AudioListener>();
        camObj.transform.position = new Vector3(0.6f, 1.65f, -2.8f);

        // YAGONA ASOSIY ASKAR (MainSoldier):
        GameObject playerRoot = new GameObject("MainSoldier");
        playerRoot.transform.position = Vector3.zero;
        CharacterController cc = playerRoot.AddComponent<CharacterController>();
        cc.radius = 0.35f;
        cc.height = 1.80f;
        cc.center = new Vector3(0f, 0.90f, 0f);

        GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Player/SoldierVisual.prefab");
        GameObject visual = null;
        if (soldierPrefab != null)
        {
            visual = PrefabUtility.InstantiatePrefab(soldierPrefab) as GameObject;
            if (visual != null)
            {
                visual.name = "SoldierVisual";
                visual.transform.SetParent(playerRoot.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
            }
        }

        UnifiedSoldierController ctrl = playerRoot.AddComponent<UnifiedSoldierController>();
        ctrl.playerCamera = cam;
        ctrl.startInThirdPerson = true;

        if (visual != null)
        {
            AttachAnimationRiggingToSoldier(playerRoot, visual);
        }

        string scenePath = "Assets/Scenes/Personaj_Sinov.unity";
        EditorSceneManager.SaveScene(workshopScene, scenePath);
        Selection.activeGameObject = playerRoot;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 1.15f, 0f), Quaternion.Euler(14f, 152f, 0f), 3.2f);
        }

        EditorUtility.DisplayDialog(
            "Personaj Sinov Sahnasi + Animation Rigging Tayyor!",
            "Unity rasmiy Animation Rigging (TwoBoneIK + MultiAim + BoneRenderer) MainSoldier ga o'rnatildi va 'Assets/Scenes/Personaj_Sinov.unity' ochildi!\n\n" +
            "Qo'l va qurolni qo'lda sichqoncha bilan (W/E) sozlash:\n" +
            "1. Play bosing (yoki [K] tugmasini bosing — kursorni bo'shatib Qo'lda IK rejimiga o'tadi)\n" +
            "2. Scene oynasiga o'tib Hierarchy'dan quyidagilarni tanlab W/E bilan suring:\n" +
            "   • WeaponPivot — butun qurolning yelka oldidagi joyi\n" +
            "   • RightHandTarget — o'ng qo'l (tepkida)\n" +
            "   • LeftHandTarget — chap qo'l (qurol ostida)\n" +
            "   • RightElbowHint / LeftElbowHint — tirsak burchagi\n" +
            "   • AimTarget — bosh va ko'krak qaraydigan nuqta\n\n" +
            "Sinov tugmalari:\n" +
            "• [V] 1-shaxs ↔ 3-shaxs | [R] Suyakli O'qlash | [1] Qurol osish\n" +
            "• [G] Granata | [F] Zarba | [H] O'q tegishi | [T] Mashina | [K] Qo'lda IK rejimi",
            "Zo'r!");
    }

    [MenuItem("O'yin/0.2. MainSoldier ga Vizual Animation Rigging O'rnatish (Qo'l va Qurol IK)", false, 0)]
    public static void SetupVisualAnimationRiggingOnMainSoldier()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Bu vositani Play rejimidan chiqqandan keyin ishlating.", "OK");
            return;
        }

        UnifiedSoldierController ctrl = Object.FindAnyObjectByType<UnifiedSoldierController>();
        if (ctrl == null)
        {
            EditorUtility.DisplayDialog(
                "MainSoldier topilmadi",
                "Joriy sahnada 'MainSoldier' (UnifiedSoldierController) topilmadi.\nAvval 'O'yin -> 0.1. Personaj Sinov Sahnasini Yaratish va Ochish' tugmasini bosing.",
                "Tushunarli");
            return;
        }

        Animator anim = ctrl.GetComponentInChildren<Animator>();
        if (anim == null)
        {
            EditorUtility.DisplayDialog("Xato", "MainSoldier ichida Animator topilmadi.", "OK");
            return;
        }

        AttachAnimationRiggingToSoldier(ctrl.gameObject, anim.gameObject);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = ctrl.gameObject;

        EditorUtility.DisplayDialog(
            "Vizual Animation Rigging O'rnatildi!",
            "MainSoldier ga BoneRenderer, Rig_Aim (MultiAimConstraint) va Rig_WeaponHold (Right/Left TwoBoneIKConstraint) ulandi!\n\n" +
            "Ctrl+S bilan saqlang, Play bosing va [K] tugmasini bosib Scene oynasida WeaponPivot, RightHandTarget va LeftHandTarget ni W/E bilan jonli surib tekislang.",
            "Zo'r!");
    }

    private static void AttachAnimationRiggingToSoldier(GameObject playerRoot, GameObject soldierVisual)
    {
        if (playerRoot == null || soldierVisual == null) return;

        Animator anim = soldierVisual.GetComponent<Animator>();
        if (anim == null || !anim.isHuman)
        {
            Debug.LogWarning("[RealSceneBuilderTool] Animation Rigging uchun Humanoid Animator kerak!");
            return;
        }

        // Eski rig obyektlari bo'lsa tozalash (qayta ishga tushirganda dublikat bo'lmasligi uchun):
        DestroyChildIfExists(soldierVisual.transform, "Rig_Aim");
        DestroyChildIfExists(soldierVisual.transform, "Rig_WeaponHold");
        DestroyChildIfExists(playerRoot.transform, "WeaponPivot");
        DestroyChildIfExists(playerRoot.transform, "AimTarget");
        DestroyChildIfExists(playerRoot.transform, "RightElbowHint");
        DestroyChildIfExists(playerRoot.transform, "LeftElbowHint");

        Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        Transform chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
        Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
        Transform rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        Transform lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);

        if (rUpper == null || rLower == null || rHand == null || lUpper == null || lLower == null || lHand == null)
        {
            Debug.LogWarning("[RealSceneBuilderTool] Qo'l suyaklari to'liq topilmadi!");
            return;
        }

        // 1. BoneRenderer — barcha suyaklarni Scene oynasida moviy piramida shaklida ko'rsatadi:
        BoneRenderer boneRenderer = soldierVisual.GetComponent<BoneRenderer>();
        if (boneRenderer == null) boneRenderer = soldierVisual.AddComponent<BoneRenderer>();
        if (hips != null)
        {
            Transform[] allBoneTransforms = hips.GetComponentsInChildren<Transform>(true);
            List<Transform> cleanBones = new List<Transform>(allBoneTransforms.Length);
            for (int i = 0; i < allBoneTransforms.Length; i++)
            {
                Transform b = allBoneTransforms[i];
                if (b == null) continue;
                string bn = b.name;
                if (bn.Contains("Socket") || bn.Contains("Holster")) continue;
                cleanBones.Add(b);
            }
            boneRenderer.transforms = cleanBones.ToArray();
        }
        boneRenderer.boneShape = BoneRenderer.BoneShape.Pyramid;
        boneRenderer.boneColor = new Color(0.18f, 0.88f, 1.0f, 0.45f);
        boneRenderer.boneSize = 0.85f;
        boneRenderer.drawBones = true;

        // 2. Boshlang'ich WeaponPivot va tirsak nuqtalari:
        Vector3 defaultWeaponWorldPos = playerRoot.transform.TransformPoint(new Vector3(0.19f, 1.32f, 0.36f));
        Quaternion defaultWeaponWorldRot = playerRoot.transform.rotation;
        Vector3 defaultRElbowHintPos = playerRoot.transform.TransformPoint(new Vector3(0.56f, 1.05f, -0.10f));
        Vector3 defaultLElbowHintPos = playerRoot.transform.TransformPoint(new Vector3(-0.46f, 1.04f, 0.08f));

        // 3. AimTarget — bosh va ko'krak nishon oladigan nuqta:
        GameObject aimTargetObj = new GameObject("AimTarget");
        aimTargetObj.transform.SetParent(playerRoot.transform, false);
        aimTargetObj.transform.localPosition = new Vector3(0f, 1.45f, 14f);

        // 4. WeaponPivot + AK74M_Weapon:
        GameObject weaponPivotObj = new GameObject("WeaponPivot");
        weaponPivotObj.transform.SetParent(playerRoot.transform, false);
        weaponPivotObj.transform.position = defaultWeaponWorldPos;
        weaponPivotObj.transform.rotation = defaultWeaponWorldRot;

        Transform weaponRoot = null;
        GameObject akPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Weapons/AK74M_Weapon.prefab");
        if (akPrefab != null)
        {
            GameObject akInst = PrefabUtility.InstantiatePrefab(akPrefab) as GameObject;
            if (akInst != null)
            {
                akInst.name = "AK74M_Weapon";
                akInst.transform.SetParent(weaponPivotObj.transform, false);
                akInst.transform.localPosition = Vector3.zero;
                akInst.transform.localRotation = Quaternion.identity;
                SciFiWeapon sw = akInst.GetComponent<SciFiWeapon>();
                if (sw != null) sw.enabled = false;
                weaponRoot = akInst.transform;
            }
        }
        Transform targetParent = weaponRoot != null ? weaponRoot : weaponPivotObj.transform;

        // 5. RightHandTarget & LeftHandTarget — Soldier.fbx suyak o'qlaridan (+Y=barmoqlar, +Z=kaft) aniq hisoblangan anatomik ushlash!
        //    (Istalgan vaqt Scene oynasida W/E bilan yanada nozik surish mumkin)
        Vector3 rhFingerDir = new Vector3(-0.16f, -0.26f, 0.95f).normalized;
        Vector3 rhPalmDir = new Vector3(-0.96f, 0.14f, -0.22f).normalized;
        Quaternion rhAnatomicalRot = Quaternion.LookRotation(rhPalmDir, rhFingerDir);
        Vector3 rhGripCenter = new Vector3(0.012f, -0.025f, 0.015f);
        Vector3 rhWristLocalPos = rhGripCenter - rhFingerDir * 0.068f - rhPalmDir * 0.020f;

        GameObject rhTargetObj = new GameObject("RightHandTarget");
        rhTargetObj.transform.SetParent(targetParent, false);
        rhTargetObj.transform.localPosition = rhWristLocalPos;
        rhTargetObj.transform.localRotation = rhAnatomicalRot;

        Vector3 lhFingerDir = new Vector3(0.55f, 0.48f, 0.68f).normalized;
        Vector3 lhPalmDir = new Vector3(0.42f, 0.88f, -0.22f).normalized;
        Quaternion lhAnatomicalRot = Quaternion.LookRotation(lhPalmDir, lhFingerDir);
        Transform akLeftGrip = weaponRoot != null ? weaponRoot.Find("LeftHandGrip") : null;
        Vector3 lhGripCenter = akLeftGrip != null
            ? new Vector3(0.0f, akLeftGrip.localPosition.y - 0.008f, akLeftGrip.localPosition.z + 0.015f)
            : new Vector3(0.0f, 0.052f, 0.30f);
        Vector3 lhWristLocalPos = lhGripCenter - lhFingerDir * 0.070f - lhPalmDir * 0.024f;

        GameObject lhTargetObj = new GameObject("LeftHandTarget");
        lhTargetObj.transform.SetParent(targetParent, false);
        lhTargetObj.transform.localPosition = lhWristLocalPos;
        lhTargetObj.transform.localRotation = lhAnatomicalRot;

        // 6. Tirsak yo'naltirgichlari (RightElbowHint & LeftElbowHint):
        GameObject rElbowObj = new GameObject("RightElbowHint");
        rElbowObj.transform.SetParent(playerRoot.transform, false);
        rElbowObj.transform.position = defaultRElbowHintPos;

        GameObject lElbowObj = new GameObject("LeftElbowHint");
        lElbowObj.transform.SetParent(playerRoot.transform, false);
        lElbowObj.transform.position = defaultLElbowHintPos;

        // 7. Orqa yelka osish nuqtasi (BackHolsterSlot):
        Transform backHolster = null;
        if (chest != null)
        {
            backHolster = chest.Find("BackHolsterSocket");
            if (backHolster == null)
            {
                GameObject bh = new GameObject("BackHolsterSocket");
                bh.transform.SetParent(chest, false);
                bh.transform.localPosition = new Vector3(0.05f, 0.08f, -0.17f);
                bh.transform.localRotation = Quaternion.Euler(55f, 90f, 0f);
                backHolster = bh.transform;
            }
        }

        // 8. Rig_Aim (MultiAimConstraint — Ko'krak va Bosh nishonga qaraydi):
        GameObject rigAimObj = new GameObject("Rig_Aim");
        rigAimObj.transform.SetParent(soldierVisual.transform, false);
        Rig aimRig = rigAimObj.AddComponent<Rig>();
        aimRig.weight = 1f;

        if (chest != null)
        {
            CreateMultiAimNode(rigAimObj.transform, "Aim_Chest", chest, aimTargetObj.transform, 0.36f, 52f);
        }
        if (head != null)
        {
            CreateMultiAimNode(rigAimObj.transform, "Aim_Head", head, aimTargetObj.transform, 0.72f, 65f);
        }

        // 9. Rig_WeaponHold (TwoBoneIKConstraint — O'ng va Chap qo'l qurolni qattiq ushlaydi):
        GameObject rigWeaponObj = new GameObject("Rig_WeaponHold");
        rigWeaponObj.transform.SetParent(soldierVisual.transform, false);
        Rig weaponHoldRig = rigWeaponObj.AddComponent<Rig>();
        weaponHoldRig.weight = 1f;

        TwoBoneIKConstraint rightHandIk = CreateTwoBoneIkNode(
            rigWeaponObj.transform, "IK_RightHand",
            rUpper, rLower, rHand,
            rhTargetObj.transform, rElbowObj.transform,
            1.0f, 0.92f, 0.65f);

        TwoBoneIKConstraint leftHandIk = CreateTwoBoneIkNode(
            rigWeaponObj.transform, "IK_LeftHand",
            lUpper, lLower, lHand,
            lhTargetObj.transform, lElbowObj.transform,
            1.0f, 0.90f, 0.65f);

        // 10. RigBuilder ni SoldierVisual ga bog'lash:
        RigBuilder rigBuilder = soldierVisual.GetComponent<RigBuilder>();
        if (rigBuilder == null) rigBuilder = soldierVisual.AddComponent<RigBuilder>();
        rigBuilder.layers = new List<RigLayer>
        {
            new RigLayer(aimRig, true),
            new RigLayer(weaponHoldRig, true)
        };

        // 11. SoldierAnimationRigDriver ni MainSoldier ga ulash:
        SoldierAnimationRigDriver driver = playerRoot.GetComponent<SoldierAnimationRigDriver>();
        if (driver == null) driver = playerRoot.AddComponent<SoldierAnimationRigDriver>();
        driver.animator = anim;
        driver.rigBuilder = rigBuilder;
        driver.aimRig = aimRig;
        driver.weaponHoldRig = weaponHoldRig;
        driver.rightHandIk = rightHandIk;
        driver.leftHandIk = leftHandIk;
        driver.weaponPivot = weaponPivotObj.transform;
        driver.aimTarget = aimTargetObj.transform;
        driver.rightHandTarget = rhTargetObj.transform;
        driver.leftHandTarget = lhTargetObj.transform;
        driver.rightElbowHint = rElbowObj.transform;
        driver.leftElbowHint = lElbowObj.transform;
        driver.backHolsterSlot = backHolster;
        driver.weaponRoot = weaponRoot;
        driver.shoulderPivotOrigin = new Vector3(0.18f, 1.40f, 0.06f);
        driver.hipPivotLocalPos = weaponPivotObj.transform.localPosition;
        driver.adsPivotLocalPos = weaponPivotObj.transform.localPosition + new Vector3(-0.07f, 0.07f, -0.03f);
        driver.fpsHipCamOffset = new Vector3(0.15f, -0.21f, 0.35f);
        driver.fpsAdsSightCamOffset = new Vector3(0.0f, -0.005f, 0.23f);
        driver.enableFingerGripPose = true;

        UnifiedSoldierController usc = playerRoot.GetComponent<UnifiedSoldierController>();
        if (usc != null)
        {
            usc.fpsEyeLocalOffset = new Vector3(0.0f, 0.04f, 0.06f);
        }

        EditorUtility.SetDirty(playerRoot);
        EditorUtility.SetDirty(soldierVisual);
    }

    private static void CreateMultiAimNode(Transform rigParent, string name, Transform bone, Transform aimTarget, float weight, float maxDeg)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rigParent, false);
        MultiAimConstraint mac = go.AddComponent<MultiAimConstraint>();
        mac.Reset();
        mac.weight = weight;
        mac.data.constrainedObject = bone;
        WeightedTransformArray sources = new WeightedTransformArray(0);
        sources.Add(new WeightedTransform(aimTarget, 1f));
        mac.data.sourceObjects = sources;
        mac.data.aimAxis = MultiAimConstraintData.Axis.Z;
        mac.data.upAxis = MultiAimConstraintData.Axis.Y;
        mac.data.worldUpType = MultiAimConstraintData.WorldUpType.SceneUp;
        mac.data.worldUpAxis = MultiAimConstraintData.Axis.Y;
        mac.data.maintainOffset = true;
        mac.data.constrainedXAxis = true;
        mac.data.constrainedYAxis = true;
        mac.data.constrainedZAxis = false;
        mac.data.limits = new Vector2(-maxDeg, maxDeg);
    }

    private static TwoBoneIKConstraint CreateTwoBoneIkNode(
        Transform rigParent,
        string name,
        Transform root,
        Transform mid,
        Transform tip,
        Transform target,
        Transform hint,
        float posWeight,
        float rotWeight,
        float hintWeight)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rigParent, false);
        TwoBoneIKConstraint ik = go.AddComponent<TwoBoneIKConstraint>();
        ik.Reset();
        ik.weight = 1f;
        ik.data.root = root;
        ik.data.mid = mid;
        ik.data.tip = tip;
        ik.data.target = target;
        ik.data.hint = hint;
        ik.data.targetPositionWeight = posWeight;
        ik.data.targetRotationWeight = rotWeight;
        ik.data.hintWeight = hintWeight;
        ik.data.maintainTargetPositionOffset = false;
        ik.data.maintainTargetRotationOffset = false;
        return ik;
    }

    private static AnimationClip LoadAnimationClipAtPath(string assetPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return null;
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", System.StringComparison.Ordinal))
            {
                return clip;
            }
        }
        return null;
    }

    private static void DestroyChildIfExists(Transform parent, string childName)
    {
        if (parent == null) return;
        Transform existing = parent.Find(childName);
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }
    }

    [MenuItem("O'yin/0. Hozirgi Shahar Binolarini Sahnaga Chiqarish (Qo'lda Tahrirlash)", false, 1)]
    public static void ExportCurrentCityBuildingsToScene()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Bu vositani Play rejimidan chiqqandan keyin ishlating.", "OK");
            return;
        }

        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        GameObject existing = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "MyCity_Buildings mavjud",
                "Sahnada allaqachon 'MyCity_Buildings' bor. Eski nusxani o'chirib hozirgi shahar binolarini qayta chiqaraymi?",
                "Ha, qayta chiqar",
                "Bekor qilish");
            if (!replace) return;
            Undo.DestroyObjectImmediate(existing);
        }

        GameObject root = new GameObject(OpenCityMissionController.ManualCityBuildingsRootName);
        Undo.RegisterCreatedObjectUndo(root, "Export City Buildings");
        root.transform.position = Vector3.zero;
        root.AddComponent<CityLayoutReferenceGizmos>();

        int chunkCount = 0;
        OpenCityRealDistrictsPopulator.PopulateAllRealDistricts(root.transform, (chunkObj, centerXZ) =>
        {
            chunkCount++;
        });

        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 12f, -60f), Quaternion.Euler(28f, 12f, 0f), 190f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog(
            "Shahar Binolari Sahnaga Chiqarildi!",
            $"Hierarchy ichida '{OpenCityMissionController.ManualCityBuildingsRootName}' yaratildi ({chunkCount} ta tuman + asosiy binolar).\n\n" +
            "Endi Scene oynasida:\n" +
            "• Istalgan binoni bosib suring (W), buring (E), o'lchamini o'zgartiring (R) yoki o'chiring (Delete)\n" +
            "• Rangli chiziqlar yo'llar, Metro Bekati (moviy), Zavod (sariq) va Helipad (yashil) joylarini ko'rsatadi\n" +
            "• O'zgartirgach Ctrl+S bilan saqlang — Play bosganda aynan SIZ tahrirlagan shahar chiqadi!",
            "Zo'r!");
    }

    [MenuItem("O'yin/0.5. Bo'sh MyCity_Buildings Yaratish (Noldan O'zingiz Qurish)", false, 2)]
    public static void CreateEmptyManualCityRoot()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Play rejimidan chiqib ishlating.", "OK");
            return;
        }

        GameObject existing = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (existing != null)
        {
            if (existing.GetComponent<CityLayoutReferenceGizmos>() == null)
            {
                existing.AddComponent<CityLayoutReferenceGizmos>();
            }
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mavjud", "'MyCity_Buildings' allaqachon Hierarchy'da bor va tanlandi.", "OK");
            return;
        }

        GameObject root = new GameObject(OpenCityMissionController.ManualCityBuildingsRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create MyCity_Buildings");
        root.transform.position = Vector3.zero;
        root.AddComponent<CityLayoutReferenceGizmos>();
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 10f, -80f), Quaternion.Euler(30f, 0f, 0f), 160f);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("O'yin/1. Joriy Sahnani 60 FPS Static + Occlusion ga Tayyorlash", false, 10)]
    public static void MarkActiveSceneStaticAndOptimize()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Bu vositani Play rejimidan chiqqandan keyin ishlating.", "OK");
            return;
        }

        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        int markedStatic = 0;
        int instancedMats = 0;
        int mixedLights = 0;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            GameObject root = roots[r];
            if (root == null) continue;
            if (root.GetComponentInChildren<PlayerMovement>(true) != null ||
                root.GetComponentInChildren<ArenaBotAgent>(true) != null ||
                root.GetComponentInChildren<LabMonsterAgent>(true) != null ||
                root.GetComponentInChildren<FlyableHelicopterController>(true) != null ||
                root.GetComponentInChildren<EscapeCarController>(true) != null)
            {
                continue;
            }

            MeshRenderer[] rends = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                MeshRenderer mr = rends[i];
                if (mr == null) continue;
                GameObject go = mr.gameObject;
                if (go.GetComponentInParent<TacticalDoor>() != null ||
                    go.GetComponentInParent<AutomatedSentryTurret>() != null ||
                    go.GetComponentInParent<WeaponPickup>() != null ||
                    go.GetComponentInParent<AmmoSupplyCrate>() != null)
                {
                    continue;
                }

                StaticEditorFlags flags = StaticEditorFlags.ContributeGI
                    | StaticEditorFlags.BatchingStatic
                    | StaticEditorFlags.OccluderStatic
                    | StaticEditorFlags.OccludeeStatic
                    | StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                markedStatic++;

                Material[] mats = mr.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && !mats[m].enableInstancing)
                    {
                        mats[m].enableInstancing = true;
                        instancedMats++;
                    }
                }
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null) continue;
                if (l.lightmapBakeType == LightmapBakeType.Realtime && l.type != LightType.Directional)
                {
                    l.lightmapBakeType = LightmapBakeType.Mixed;
                    mixedLights++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[RealSceneBuilderTool] Static={markedStatic}, InstancedMats={instancedMats}, MixedLights={mixedLights}");
        EditorUtility.DisplayDialog(
            "60 FPS Static Tayyor",
            $"Static obyektlar: {markedStatic}\nGPU Instancing materiallar: {instancedMats}\nMixed Lightmap chiroqlar: {mixedLights}\n\nEndi '2. Lightmap + Occlusion Pishirish' tugmasini bosishingiz mumkin.",
            "Zo'r");
    }

    [MenuItem("O'yin/2. Lightmap + Occlusion Culling ni 1 Tugma Bilan Pishirish (Bake)", false, 20)]
    public static void BakeOcclusionAndLightmaps()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Diqqat", "Bake qilish uchun Play rejimini to'xtating.", "OK");
            return;
        }

        StaticOcclusionCulling.smallestOccluder = 3.5f;
        StaticOcclusionCulling.smallestHole = 0.35f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        bool occOk = StaticOcclusionCulling.Compute();

        Lightmapping.BakeAsync();
        Debug.Log($"[RealSceneBuilderTool] OcclusionCompute={occOk}, Lightmapping.BakeAsync() started.");
        EditorUtility.DisplayDialog(
            "Bake Boshlandi",
            $"Occlusion Culling: {(occOk ? "TAYYOR" : "Bo'sh sahna")}\nBaked Lightmap (yorug'lik va soyalar) fonda pishirilmoqda — o'ng pastki burchakdagi jarayon tugashini kuting va sahnani Ctrl+S bilan saqlang.",
            "Tushunarli");
    }

    [MenuItem("O'yin/3. Barcha Audio Fayllarni Zero-Lag Preload Rejimiga O'tkazish", false, 30)]
    public static void OptimizeAllAudioImporters()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Audio" });
        int updated = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;

                AudioImporterSampleSettings s = imp.defaultSampleSettings;
                bool isAmbient = path.IndexOf("Ambient", System.StringComparison.OrdinalIgnoreCase) >= 0;
                s.loadType = isAmbient ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.72f;
                s.preloadAudioData = !isAmbient;

                imp.defaultSampleSettings = s;
                imp.forceToMono = !isAmbient;
                imp.loadInBackground = false;
                imp.SaveAndReimport();
                updated++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[RealSceneBuilderTool] Optimized {updated} audio clips for zero-lag playback.");
        EditorUtility.DisplayDialog(
            "Audio Optimallashtirildi",
            $"{updated} ta audio fayl DecompressOnLoad + Preload (0 ms kechikish) rejimiga o'tkazildi!",
            "OK");
    }
}
