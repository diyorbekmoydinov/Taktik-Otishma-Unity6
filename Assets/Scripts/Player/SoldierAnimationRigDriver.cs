using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// Unity rasmiy Animation Rigging (TwoBoneIKConstraint + MultiAimConstraint + RigBuilder)
/// asosida Yagona Askar (MainSoldier) ning qurol ushlashi, nishonga olishi va o'qlashini boshqaradi.
/// Barcha IK nuqtalari (WeaponPivot, RightHandTarget, LeftHandTarget, AimTarget) Unity Scene
/// oynasida ochiq turadi — sichqoncha (W/E) bilan qo'lda millimetrigacha tekislash mumkin!
/// </summary>
public class SoldierAnimationRigDriver : MonoBehaviour
{
    [Header("Animation Rigging bog'lanishlari")]
    public Animator animator;
    public RigBuilder rigBuilder;
    public Rig aimRig;
    public Rig weaponHoldRig;
    public TwoBoneIKConstraint rightHandIk;
    public TwoBoneIKConstraint leftHandIk;

    [Header("Scene oynasida qo'lda suriladigan nuqtalar (W/E)")]
    public Transform weaponPivot;
    public Transform aimTarget;
    public Transform rightHandTarget;
    public Transform leftHandTarget;
    public Transform rightElbowHint;
    public Transform leftElbowHint;
    public Transform backHolsterSlot;
    public Transform weaponRoot;

    [Header("Scene oynasida qo'lda sozlash rejimi ([K] tugmasi)")]
    public bool manualPoseEditMode = false;

    [Header("Yelka oldi qurol joyi (Inspector'da jonli sozlang)")]
    public Vector3 shoulderPivotOrigin = new Vector3(0.18f, 1.40f, 0.06f);
    public Vector3 hipPivotLocalPos = new Vector3(0.19f, 1.32f, 0.36f);
    public Vector3 adsPivotLocalPos = new Vector3(0.10f, 1.40f, 0.33f);
    public Vector3 fpsHipPivotLocalPos = new Vector3(0.17f, 1.38f, 0.40f);
    public Vector3 fpsAdsPivotLocalPos = new Vector3(0.01f, 1.44f, 0.39f);
    public Vector3 crouchPivotOffset = new Vector3(0f, -0.40f, 0.04f);
    public Vector3 reloadPivotEuler = new Vector3(12f, -20f, 24f);

    [Header("1-shaxs (FPS) kamera nisbiy qurol joyi (Haqiqiy mo'ljallash)")]
    public Vector3 fpsHipCamOffset = new Vector3(0.15f, -0.21f, 0.35f);
    public Vector3 fpsAdsSightCamOffset = new Vector3(0.0f, -0.005f, 0.23f);

    [Header("Barmoqlar qurolni mahkam ushlashi (Grip Curl)")]
    public bool enableFingerGripPose = true;
    [Range(0f, 1.5f)] public float rightGripCurlStrength = 1.0f;
    [Range(0f, 1.5f)] public float leftGripCurlStrength = 1.0f;

    [Header("O'qlashda magazinni Chap Qo'lga ulash")]
    public Transform leftHandMagSocket;
    public Vector3 leftHandMagLocalPos = new Vector3(0.01f, -0.02f, 0.02f);
    public Vector3 leftHandMagLocalEuler = new Vector3(12f, 0f, -85f);
    [Range(0.05f, 0.50f)] public float magGrabNormTime = 0.22f;
    [Range(0.45f, 0.85f)] public float magInsertNormTime = 0.65f;
    [Range(0.68f, 0.95f)] public float boltRackNormTime = 0.82f;

    public bool IsAiming { get; set; }
    public bool IsCrouching { get; set; }
    public bool IsFirstPerson { get; set; }
    public float AimPitchDeg { get; set; }
    public Vector3 FpsCameraPos { get; set; }
    public Quaternion FpsCameraRot { get; set; } = Quaternion.identity;
    public bool HasFpsCameraFrame { get; set; }
    public bool IsWeaponEquipped { get; set; } = true;
    public Vector3 AimWorldPos { get; set; }
    public float AdsBlend => adsBlendCur;
    public bool IsReloadAnimPlaying => upperReloadActive;
    public System.Action<int> OnReloadBoneEvent; // 0 = MagOut, 1 = MagIn, 2 = BoltRack

    private Transform magVisual;
    private Transform aimSightPoint;
    private Vector3 aimSightLocalPos = new Vector3(0f, 0.16235f, 0.04f);
    private Transform magOrigParent;
    private Vector3 magOrigLocalPos;
    private Quaternion magOrigLocalRot = Quaternion.identity;
    private Vector3 magOrigLocalScale = Vector3.one;
    private bool magInLeftHand;
    private bool firedMagOut;
    private bool firedMagIn;
    private bool firedBoltRack;

    private bool upperReloadActive;
    private bool upperFullRelease;
    private float upperReloadNormTime;
    private float recoilKick;
    private float adsBlendCur;
    private float aimWeightCur = 1f;
    private float rightHandWeightCur = 1f;
    private float leftHandWeightCur = 1f;
    private Vector3 pivotPosCur;
    private bool initialized;
    private int lastTickFrame = -1;

    private Transform[] rightFingerBones;
    private Transform[] leftFingerBones;
    private Transform rightThumb1, rightThumb2, rightThumb3;
    private Transform leftThumb1, leftThumb2, leftThumb3;

    private static readonly int UpperEmptyHash = Animator.StringToHash("Empty");
    private static readonly int UpperReloadHash = Animator.StringToHash("Reload");
    private static readonly int UpperFireHash = Animator.StringToHash("Fire");

    void Start()
    {
        InitializeRuntime();
    }

    public void InitializeRuntime()
    {
        if (initialized) return;
        initialized = true;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (rigBuilder == null) rigBuilder = GetComponentInChildren<RigBuilder>();

        if (leftHandMagSocket == null && animator != null && animator.isHuman)
        {
            Transform lh = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (lh != null)
            {
                Transform existing = lh.Find("LeftHandMagSocket");
                if (existing == null)
                {
                    GameObject go = new GameObject("LeftHandMagSocket");
                    go.transform.SetParent(lh, false);
                    go.transform.localPosition = new Vector3(0.01f, 0.085f, 0.02f);
                    existing = go.transform;
                }
                leftHandMagSocket = existing;
            }
        }

        if (weaponRoot != null)
        {
            CacheMagazineTransform(weaponRoot);
        }

        CacheFingerBones();

        pivotPosCur = hipPivotLocalPos;
        AimWorldPos = transform.position + transform.forward * 24f + Vector3.up * 1.45f;
    }

    private void CacheFingerBones()
    {
        if (animator == null || !animator.isHuman) return;

        // 12 ta barmoq bo'g'ini: Index(0..2), Middle(3..5), Ring(6..8), Little(9..11)
        rightFingerBones = new Transform[]
        {
            animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightIndexDistal),
            animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal),
            animator.GetBoneTransform(HumanBodyBones.RightRingProximal),
            animator.GetBoneTransform(HumanBodyBones.RightRingIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightRingDistal),
            animator.GetBoneTransform(HumanBodyBones.RightLittleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightLittleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightLittleDistal)
        };
        rightThumb1 = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        rightThumb2 = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
        rightThumb3 = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);

        leftFingerBones = new Transform[]
        {
            animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal),
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleDistal),
            animator.GetBoneTransform(HumanBodyBones.LeftRingProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftRingIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftRingDistal),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleDistal)
        };
        leftThumb1 = animator.GetBoneTransform(HumanBodyBones.LeftThumbProximal);
        leftThumb2 = animator.GetBoneTransform(HumanBodyBones.LeftThumbIntermediate);
        leftThumb3 = animator.GetBoneTransform(HumanBodyBones.LeftThumbDistal);
    }

    public void CacheMagazineTransform(Transform weapon)
    {
        weaponRoot = weapon;
        aimSightPoint = FindChildRecursive(weapon, "AimSightPoint");
        if (aimSightPoint != null && weapon != null)
        {
            aimSightLocalPos = weapon.InverseTransformPoint(aimSightPoint.position);
        }
        magVisual = FindChildRecursive(weapon, "mag_low") ?? FindChildRecursive(weapon, "mag");
        if (magVisual != null)
        {
            magOrigParent = magVisual.parent;
            magOrigLocalPos = magVisual.localPosition;
            magOrigLocalRot = magVisual.localRotation;
            magOrigLocalScale = magVisual.localScale;
        }
        magInLeftHand = false;
    }

    public void TriggerRecoilKick(float amount = 1f)
    {
        recoilKick = Mathf.Clamp(recoilKick + amount * 0.85f, 0f, 1.5f);
    }

    public void SetEquippedState(bool equipped)
    {
        IsWeaponEquipped = equipped;
        if (weaponRoot == null) return;
        if (equipped && weaponPivot != null)
        {
            weaponRoot.SetParent(weaponPivot, false);
            weaponRoot.localPosition = Vector3.zero;
            weaponRoot.localRotation = Quaternion.identity;
        }
        else if (!equipped && backHolsterSlot != null)
        {
            RestoreMagazine();
            weaponRoot.SetParent(backHolsterSlot, false);
            weaponRoot.localPosition = Vector3.zero;
            weaponRoot.localRotation = Quaternion.identity;
        }
    }

    void Update()
    {
        TickRigNow(Time.deltaTime);
    }

    /// <summary>
    /// UnifiedSoldierController har kadrda kamerani hisoblagach darhol chaqiradi (0-kadr kechikishsiz ADS!).
    /// </summary>
    public void TickRigNow(float dt)
    {
        if (Time.frameCount == lastTickFrame) return;
        lastTickFrame = Time.frameCount;

        if (!initialized) InitializeRuntime();
        if (dt <= 0f) return;

        recoilKick = Mathf.MoveTowards(recoilKick, 0f, 10f * dt);
        float targetAds = (IsAiming && IsWeaponEquipped && !upperReloadActive && !upperFullRelease) ? 1f : 0f;
        adsBlendCur = Mathf.MoveTowards(adsBlendCur, targetAds, 9.5f * dt);

        SampleUpperBodyState();
        UpdateAimAndWeaponPivot(dt);
        UpdateRigWeights(dt);
        UpdateMagazineBoneAttachment();
    }

    void LateUpdate()
    {
        if (!initialized || !enableFingerGripPose || !IsWeaponEquipped) return;
        ApplyWeaponGripFingers();
    }

    /// <summary>
    /// Mixamo ochiq barmoqlarini AK-74M tepkisi, tutqichi va stvol osti tutqichi atrofida haqiqiy qilib bukadi.
    /// (Soldier.fbx suyak o'qlaridan tekshirilgan: +X burilish barmoqlarni kaft ichiga +Z tomon bukadi!)
    /// </summary>
    private void ApplyWeaponGripFingers()
    {
        float rW = rightHandWeightCur * rightGripCurlStrength;
        if (rW > 0.02f && rightFingerBones != null)
        {
            // O'ng qo'l: Ko'rsatkich barmoq tepkida (yengil bukilgan), o'rta/nomsiz/jimjiloq tutqichni mahkam qisgan:
            float[] rCurls =
            {
                30f, 44f, 24f, // Index (tepkida)
                68f, 78f, 48f, // Middle
                72f, 80f, 52f, // Ring
                74f, 82f, 54f  // Little
            };
            for (int i = 0; i < rightFingerBones.Length; i++)
            {
                Transform b = rightFingerBones[i];
                if (b == null) continue;
                b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.Euler(rCurls[i], 0f, 0f), Mathf.Clamp01(rW));
            }
            if (rightThumb1 != null)
                rightThumb1.localRotation = Quaternion.Slerp(rightThumb1.localRotation, Quaternion.Euler(26f, 8f, -18f), Mathf.Clamp01(rW));
            if (rightThumb2 != null)
                rightThumb2.localRotation = Quaternion.Slerp(rightThumb2.localRotation, Quaternion.Euler(22f, 0f, -10f), Mathf.Clamp01(rW));
            if (rightThumb3 != null)
                rightThumb3.localRotation = Quaternion.Slerp(rightThumb3.localRotation, Quaternion.Euler(14f, 0f, -6f), Mathf.Clamp01(rW));
        }

        float lW = leftHandWeightCur * leftGripCurlStrength;
        if (lW > 0.02f && leftFingerBones != null)
        {
            // Chap qo'l: AK-74M oldi tutqichi (handguard) atrofida 4 barmoq mahkam o'ralgan, bosh barmoq yonida yotgan:
            float[] lCurls =
            {
                48f, 56f, 34f, // Index
                54f, 62f, 38f, // Middle
                58f, 66f, 40f, // Ring
                62f, 70f, 44f  // Little
            };
            for (int i = 0; i < leftFingerBones.Length; i++)
            {
                Transform b = leftFingerBones[i];
                if (b == null) continue;
                b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.Euler(lCurls[i], 0f, 0f), Mathf.Clamp01(lW));
            }
            if (leftThumb1 != null)
                leftThumb1.localRotation = Quaternion.Slerp(leftThumb1.localRotation, Quaternion.Euler(18f, -6f, 14f), Mathf.Clamp01(lW));
            if (leftThumb2 != null)
                leftThumb2.localRotation = Quaternion.Slerp(leftThumb2.localRotation, Quaternion.Euler(16f, 0f, 8f), Mathf.Clamp01(lW));
            if (leftThumb3 != null)
                leftThumb3.localRotation = Quaternion.Slerp(leftThumb3.localRotation, Quaternion.Euler(10f, 0f, 4f), Mathf.Clamp01(lW));
        }
    }

    private void SampleUpperBodyState()
    {
        upperReloadActive = false;
        upperFullRelease = false;
        upperReloadNormTime = 0f;

        if (animator == null || !animator.isActiveAndEnabled || animator.layerCount <= 1) return;

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(1);
        bool inTrans = animator.IsInTransition(1);
        AnimatorStateInfo next = inTrans ? animator.GetNextAnimatorStateInfo(1) : cur;

        bool curReload = cur.shortNameHash == UpperReloadHash;
        bool nextReload = inTrans && next.shortNameHash == UpperReloadHash;
        if (curReload || nextReload)
        {
            upperReloadActive = true;
            upperReloadNormTime = curReload ? Mathf.Clamp01(cur.normalizedTime) : 0f;
            return;
        }

        bool curFree = cur.shortNameHash == UpperEmptyHash || cur.shortNameHash == UpperFireHash;
        bool nextFree = !inTrans || next.shortNameHash == UpperEmptyHash || next.shortNameHash == UpperFireHash;
        if (!curFree || !nextFree)
        {
            upperFullRelease = true;
        }
    }

    [ContextMenu("Hozirgi WeaponPivot joyini Hip holatga saqlash")]
    public void SaveCurrentPivotAsHip()
    {
        if (weaponPivot != null) hipPivotLocalPos = weaponPivot.localPosition;
    }

    [ContextMenu("Hozirgi WeaponPivot joyini ADS holatga saqlash")]
    public void SaveCurrentPivotAsAds()
    {
        if (weaponPivot != null) adsPivotLocalPos = weaponPivot.localPosition;
    }

    private void UpdateAimAndWeaponPivot(float dt)
    {
        if (manualPoseEditMode) return;

        if (aimTarget != null)
        {
            aimTarget.position = Vector3.Lerp(aimTarget.position, AimWorldPos, Mathf.Clamp01(dt * 24f));
        }

        if (weaponPivot == null || !IsWeaponEquipped) return;

        if (upperReloadActive)
        {
            Vector3 crouchAddReload = IsCrouching ? crouchPivotOffset : Vector3.zero;
            Vector3 reloadLocalPos = (IsFirstPerson ? fpsHipPivotLocalPos : hipPivotLocalPos) + crouchAddReload;
            pivotPosCur = Vector3.Lerp(pivotPosCur, reloadLocalPos, Mathf.Clamp01(dt * 12f));
            weaponPivot.localPosition = pivotPosCur;
            Quaternion reloadWorldRot = transform.rotation * Quaternion.Euler(reloadPivotEuler);
            weaponPivot.rotation = Quaternion.Slerp(weaponPivot.rotation, reloadWorldRot, Mathf.Clamp01(dt * 12f));
            return;
        }

        // 1-SHAXS (FPS) rejimi: qurol to'g'ridan-to'g'ri ko'z kamerasiga bog'lanadi, ADS'da AimSightPoint pritsel markaziga 0.1mm aniqlikda tushadi!
        if (IsFirstPerson && HasFpsCameraFrame)
        {
            Quaternion recoilRot = Quaternion.Euler(-2.8f * recoilKick, 0f, 0f);
            Vector3 recoilPos = new Vector3(0f, 0.005f, -0.026f) * recoilKick;

            // Hip holati (o'ng pastki taktik ushlash):
            Vector3 hipWorldPos = FpsCameraPos + FpsCameraRot * (fpsHipCamOffset + recoilPos);
            Vector3 hipToAim = (aimTarget != null ? aimTarget.position : AimWorldPos) - hipWorldPos;
            Quaternion hipWorldRot = (hipToAim.sqrMagnitude > 0.25f
                ? Quaternion.LookRotation(hipToAim.normalized, FpsCameraRot * Vector3.up)
                : FpsCameraRot) * recoilRot;

            // ADS holati (AK-74M temir nishon AimSightPoint aynan ekran markaziga tushadi!):
            Quaternion adsWorldRot = FpsCameraRot * recoilRot;
            Vector3 desiredSightWorld = FpsCameraPos + FpsCameraRot * (fpsAdsSightCamOffset + recoilPos * 0.55f);
            Vector3 adsWorldPos = desiredSightWorld - adsWorldRot * aimSightLocalPos;

            float blend = Mathf.SmoothStep(0f, 1f, adsBlendCur);
            weaponPivot.position = Vector3.Lerp(hipWorldPos, adsWorldPos, blend);
            weaponPivot.rotation = Quaternion.Slerp(hipWorldRot, adsWorldRot, blend);
            pivotPosCur = weaponPivot.localPosition;
            return;
        }

        // 3-SHAXS (TPS) rejimi: yelka markazi atrofida vertikal nishon aylanishi:
        Vector3 basePivot = IsAiming ? adsPivotLocalPos : hipPivotLocalPos;
        Vector3 crouchAdd = IsCrouching ? crouchPivotOffset : Vector3.zero;
        float clampedPitch = Mathf.Clamp(AimPitchDeg, -42f, 48f);
        Vector3 shoulder = shoulderPivotOrigin + crouchAdd;
        Vector3 armRel = (basePivot + crouchAdd) - shoulder;
        Vector3 pitchedLocalPos = shoulder + Quaternion.Euler(clampedPitch, 0f, 0f) * armRel;

        pivotPosCur = Vector3.Lerp(pivotPosCur, pitchedLocalPos, Mathf.Clamp01(dt * 16f));
        weaponPivot.localPosition = pivotPosCur + new Vector3(0f, 0.008f, -0.032f) * recoilKick;

        Vector3 toAim = (aimTarget != null ? aimTarget.position : AimWorldPos) - weaponPivot.position;
        if (toAim.sqrMagnitude < 0.25f) toAim = transform.forward;
        else toAim.Normalize();

        Quaternion aimRot = Quaternion.LookRotation(toAim, Vector3.up) * Quaternion.Euler(-4.5f * recoilKick, 0f, 0f);
        weaponPivot.rotation = Quaternion.Slerp(weaponPivot.rotation, aimRot, Mathf.Clamp01(dt * 22f));
    }

    private void UpdateRigWeights(float dt)
    {
        float targetAimW = manualPoseEditMode ? 1.0f : (upperFullRelease ? 0.25f : 1.0f);
        float targetRightW = (!IsWeaponEquipped || (!manualPoseEditMode && upperFullRelease)) ? 0f : 1.0f;
        float targetLeftW = (!IsWeaponEquipped || (!manualPoseEditMode && (upperFullRelease || upperReloadActive))) ? 0f : 1.0f;

        // O'qlash tugashiga yaqin (0.88..1.00) chap qo'l yana qurol tutqichiga silliq qaytadi:
        if (upperReloadActive && IsWeaponEquipped && upperReloadNormTime >= 0.88f)
        {
            targetLeftW = Mathf.SmoothStep(0f, 1f, (upperReloadNormTime - 0.88f) / 0.12f);
        }

        aimWeightCur = Mathf.MoveTowards(aimWeightCur, targetAimW, dt * 8f);
        rightHandWeightCur = Mathf.MoveTowards(rightHandWeightCur, targetRightW, dt * 10f);
        leftHandWeightCur = Mathf.MoveTowards(leftHandWeightCur, targetLeftW, dt * 10f);

        if (aimRig != null) aimRig.weight = aimWeightCur;
        if (weaponHoldRig != null) weaponHoldRig.weight = Mathf.Max(rightHandWeightCur, leftHandWeightCur);
        if (rightHandIk != null) rightHandIk.weight = rightHandWeightCur;
        if (leftHandIk != null) leftHandIk.weight = leftHandWeightCur;
    }

    private void UpdateMagazineBoneAttachment()
    {
        if (!upperReloadActive || !IsWeaponEquipped)
        {
            firedMagOut = false;
            firedMagIn = false;
            firedBoltRack = false;
            RestoreMagazine();
            return;
        }

        float p = upperReloadNormTime;
        if (!firedMagOut && p >= magGrabNormTime)
        {
            firedMagOut = true;
            OnReloadBoneEvent?.Invoke(0);
        }
        if (!firedMagIn && p >= magInsertNormTime)
        {
            firedMagIn = true;
            OnReloadBoneEvent?.Invoke(1);
        }
        if (!firedBoltRack && p >= boltRackNormTime)
        {
            firedBoltRack = true;
            OnReloadBoneEvent?.Invoke(2);
        }

        if (magVisual == null || leftHandMagSocket == null) return;

        bool holdMagInLeftHand = p >= magGrabNormTime && p < magInsertNormTime;
        if (holdMagInLeftHand)
        {
            if (!magInLeftHand)
            {
                magVisual.SetParent(leftHandMagSocket, false);
                magVisual.localPosition = leftHandMagLocalPos;
                magVisual.localRotation = Quaternion.Euler(leftHandMagLocalEuler);
                magInLeftHand = true;
            }
        }
        else if (magInLeftHand)
        {
            RestoreMagazine();
        }
    }

    private void RestoreMagazine()
    {
        if (magVisual == null) return;
        if (magInLeftHand || (magOrigParent != null && magVisual.parent != magOrigParent))
        {
            if (magOrigParent != null) magVisual.SetParent(magOrigParent, false);
            magInLeftHand = false;
        }
        magVisual.localPosition = magOrigLocalPos;
        magVisual.localRotation = magOrigLocalRot;
        magVisual.localScale = magOrigLocalScale;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform ch = root.GetChild(i);
            if (string.Equals(ch.name, targetName, System.StringComparison.OrdinalIgnoreCase)) return ch;
            Transform nested = FindChildRecursive(ch, targetName);
            if (nested != null) return nested;
        }
        return null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (rightHandTarget != null)
        {
            Gizmos.color = new Color(0.15f, 0.90f, 1.0f, 0.9f);
            Gizmos.DrawWireSphere(rightHandTarget.position, 0.045f);
        }
        if (leftHandTarget != null)
        {
            Gizmos.color = new Color(0.25f, 1.0f, 0.45f, 0.9f);
            Gizmos.DrawWireSphere(leftHandTarget.position, 0.045f);
        }
        if (rightElbowHint != null)
        {
            Gizmos.color = new Color(1.0f, 0.62f, 0.14f, 0.7f);
            Gizmos.DrawWireCube(rightElbowHint.position, Vector3.one * 0.07f);
        }
        if (leftElbowHint != null)
        {
            Gizmos.color = new Color(1.0f, 0.62f, 0.14f, 0.7f);
            Gizmos.DrawWireCube(leftElbowHint.position, Vector3.one * 0.07f);
        }
        if (aimTarget != null)
        {
            Gizmos.color = new Color(1.0f, 0.90f, 0.18f, 0.85f);
            Gizmos.DrawWireSphere(aimTarget.position, 0.18f);
        }
    }
#endif
}
