using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Personaj qo'liga qurol ulash, [1] tugmasi bilan yelkaga osish va chap qo'l IK boshqaruvi (Zero-GC).
/// </summary>
public class WeaponHandMount : MonoBehaviour
{
    [Header("Qo'l va yelka ulash nuqtalari")]
    public Transform rightHandSocket;
    public Transform backHolsterSocket;
    public Transform equippedWeapon;
    public Vector3 weaponLocalPosition;
    public Vector3 weaponLocalEulerAngles;
    public Vector3 holsterLocalPosition;
    public Vector3 holsterLocalEulerAngles;

    [Header("Qurol holati")]
    public bool startEquipped = true;
    public bool enableToggleKey = true;

    [Header("Chap qo'l tutqichi (IK) va Magazin suyagi")]
    public Transform leftHandGripPoint;
    [Range(0f, 1f)] public float leftHandIKWeight = 1f;
    public Transform leftHandMagSocket;
    public Vector3 leftHandMagLocalPos = new Vector3(0.01f, -0.02f, 0.02f);
    public Vector3 leftHandMagLocalEuler = new Vector3(12f, 0f, -85f);
    [Range(0.05f, 0.50f)] public float magGrabNormTime = 0.22f;
    [Range(0.45f, 0.85f)] public float magInsertNormTime = 0.65f;
    [Range(0.68f, 0.95f)] public float boltRackNormTime = 0.82f;

    [Header("Qurolni tekis ushlash (Two-Hand Align)")]
    public bool stabilizeWeaponOrientation = true;
    public Vector3 reloadRifleEulerOffset = new Vector3(10f, -16f, 22f);

    public bool IsWeaponEquipped { get; private set; }
    public bool EnableIk { get; set; } = true;
    public bool EnableUpperBodyAimLookAt { get; set; }
    public bool IsAimingStance { get; set; }
    public Vector3 AimLookAtWorldPos { get; set; }
    public bool IsUpperBodyReloadActive => upperBodyReloadPlaying;
    public float UpperBodyReloadProgress => upperBodyReloadNormTime;
    public System.Action<int> OnReloadBoneEvent; // 0 = MagOut, 1 = MagIn, 2 = BoltRack

    private Animator animator;
    private SoldierAnimationRigDriver rigDriver;
    private SciFiWeapon weaponScript;
    private Transform chestBone;
    private Transform[] rightFingerBones;
    private Transform[] leftFingerBones;
    private Transform rightThumb1, rightThumb2, rightThumb3;
    private Transform leftThumb1, leftThumb2, leftThumb3;
    private Transform magGripPoint;
    private Transform boltGripPoint;
    private Transform magVisualTransform;
    private Transform magOriginalParent;
    private Vector3 magDefaultLocalPos;
    private Quaternion magDefaultLocalRot = Quaternion.identity;
    private Vector3 magDefaultLocalScale = Vector3.one;
    private Vector3 magPullStepLocal;
    private bool hasMagVisual;
    private bool magAttachedToLeftHand;
    private bool firedMagOutEvent;
    private bool firedMagInEvent;
    private bool firedBoltRackEvent;

    private bool isReloading;
    private float reloadProgress;
    private float reloadBlend;
    private bool isDead;
    private float recoilKick;
    private float meleeStrikeTimer;
    private float ikWeightCurrent = 1f;
    private bool upperBodyActionActive;
    private bool upperBodyReloadPlaying;
    private float upperBodyReloadNormTime;

    private static readonly int UpperEmptyHash = Animator.StringToHash("Empty");
    private static readonly int UpperReloadHash = Animator.StringToHash("Reload");
    private static readonly int UpperFireHash = Animator.StringToHash("Fire");

    void Awake()
    {
        animator = GetComponent<Animator>();
        rigDriver = GetComponentInParent<SoldierAnimationRigDriver>();

        if (rightHandSocket == null && animator != null && animator.isHuman)
        {
            rightHandSocket = EnsureBoneSocket(HumanBodyBones.RightHand, "WeaponHandSocket");
        }

        if (leftHandMagSocket == null && animator != null && animator.isHuman)
        {
            leftHandMagSocket = EnsureBoneSocket(HumanBodyBones.LeftHand, "LeftHandMagSocket");
            if (leftHandMagSocket != null)
            {
                leftHandMagSocket.localPosition = new Vector3(0.01f, 0.085f, 0.02f);
                leftHandMagSocket.localRotation = Quaternion.identity;
            }
        }

        if (backHolsterSocket == null && animator != null && animator.isHuman)
        {
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null)
            {
                backHolsterSocket = EnsureSocketOnTransform(chest, "BackHolsterSocket");
            }
        }

        if (animator != null && animator.isHuman)
        {
            chestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                     ?? animator.GetBoneTransform(HumanBodyBones.Chest)
                     ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            CacheFingerBones();
        }

        IsWeaponEquipped = startEquipped;
        if (equippedWeapon != null)
        {
            EquipWeapon(equippedWeapon);
        }
    }

    void Update()
    {
        if (rigDriver != null && rigDriver.enabled) return;
        if (isDead && reloadBlend <= 0.001f && recoilKick <= 0.001f && meleeStrikeTimer <= 0.001f && ikWeightCurrent <= 0.001f)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            SampleUpperBodyAnimationLayer();

            float targetReloadBlend = (isReloading && !upperBodyReloadPlaying && !isDead && IsWeaponEquipped) ? 1f : 0f;
            reloadBlend = Mathf.MoveTowards(reloadBlend, targetReloadBlend, 8f * dt);
            recoilKick = Mathf.MoveTowards(recoilKick, 0f, 9.5f * dt);
            if (meleeStrikeTimer > 0f) meleeStrikeTimer = Mathf.Max(0f, meleeStrikeTimer - dt);

            float targetIk = (EnableIk && IsWeaponEquipped && !isDead && !upperBodyActionActive && meleeStrikeTimer <= 0.05f) ? leftHandIKWeight : 0f;
            ikWeightCurrent = Mathf.MoveTowards(ikWeightCurrent, targetIk, 16f * dt);

            UpdateMagazineVisual();
        }

        if (!enableToggleKey || equippedWeapon == null) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.digit1Key.wasPressedThisFrame)
        {
            SetWeaponEquipped(!IsWeaponEquipped);
        }
    }

    public void EquipWeapon(Transform weapon)
    {
        equippedWeapon = weapon;
        weaponScript = weapon != null ? weapon.GetComponent<SciFiWeapon>() : null;
        if (weapon == null)
        {
            leftHandGripPoint = null;
            magGripPoint = null;
            boltGripPoint = null;
            magVisualTransform = null;
            hasMagVisual = false;
            return;
        }

        leftHandGripPoint = FindChildIgnoreCase(weapon, "LeftHandGrip");
        magGripPoint = FindChildIgnoreCase(weapon, "MagPoint");
        boltGripPoint = FindChildIgnoreCase(weapon, "BoltPoint");

        // ACR_Weapon / Saiga_Weapon kabi tayanch nuqtasi yo'q qurollar uchun mesh o'lchamidan avtomatik tutqich va stvol yaratamiz:
        EnsureFallbackWeaponSockets(weapon);

        magVisualTransform = FindChildIgnoreCase(weapon, "mag_low");
        if (magVisualTransform == null) magVisualTransform = FindChildIgnoreCase(weapon, "mag");
        hasMagVisual = magVisualTransform != null;
        if (hasMagVisual)
        {
            magOriginalParent = magVisualTransform.parent;
            magDefaultLocalPos = magVisualTransform.localPosition;
            magDefaultLocalRot = magVisualTransform.localRotation;
            magDefaultLocalScale = magVisualTransform.localScale;
            magPullStepLocal = magOriginalParent != null
                ? magOriginalParent.InverseTransformVector(weapon.TransformDirection(Vector3.down))
                : Vector3.down;
        }
        magAttachedToLeftHand = false;
        firedMagOutEvent = false;
        firedMagInEvent = false;
        firedBoltRackEvent = false;

        isReloading = false;
        reloadProgress = 0f;
        reloadBlend = 0f;
        recoilKick = 0f;
        RestoreMagazineVisual();

        SetWeaponEquipped(IsWeaponEquipped);
    }

    public void SetReloadState(bool reloading, float progress)
    {
        isReloading = reloading;
        reloadProgress = Mathf.Clamp01(progress);
        if (!reloading)
        {
            RestoreMagazineVisual();
        }
    }

    public void SetDead(bool dead)
    {
        isDead = dead;
        if (dead)
        {
            isReloading = false;
            reloadProgress = 0f;
            reloadBlend = 0f;
            recoilKick = 0f;
            RestoreMagazineVisual();
        }
    }

    public void TriggerShotKick(float amount = 1f)
    {
        recoilKick = Mathf.Clamp(recoilKick + amount * 0.7f, 0f, 1.4f);
    }

    public void TriggerMeleeStrike()
    {
        meleeStrikeTimer = 0.42f;
    }

    public void SetWeaponEquipped(bool equipped)
    {
        IsWeaponEquipped = equipped;
        if (equippedWeapon == null) return;

        if (equipped && rightHandSocket != null)
        {
            equippedWeapon.SetParent(rightHandSocket, false);
            equippedWeapon.localPosition = weaponLocalPosition;
            equippedWeapon.localRotation = Quaternion.Euler(weaponLocalEulerAngles);
        }
        else if (!equipped && backHolsterSocket != null)
        {
            equippedWeapon.SetParent(backHolsterSocket, false);
            equippedWeapon.localPosition = holsterLocalPosition;
            equippedWeapon.localRotation = Quaternion.Euler(holsterLocalEulerAngles);
        }

        if (weaponScript != null)
        {
            weaponScript.enabled = equipped;
        }
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (rigDriver != null && rigDriver.enabled) return;
        if (animator == null || !animator.isHuman) return;

        // Yuqori tana va boshni aniq nishon tomon silliq yo'naltirish (yerga qarab qolmasligi uchun!):
        if (EnableUpperBodyAimLookAt && !isDead && layerIndex == 0)
        {
            float bodyWeight = upperBodyActionActive ? 0.16f : (IsAimingStance ? 0.72f : 0.42f);
            float headWeight = upperBodyActionActive ? 0.55f : 0.88f;
            animator.SetLookAtWeight(0.95f, bodyWeight, headWeight, 0.45f, 0.42f);
            animator.SetLookAtPosition(AimLookAtWorldPos);
        }
        else if (layerIndex == 0)
        {
            animator.SetLookAtWeight(0f);
        }

        // Haqiqiy Mixamo suyakli o'qlash paytida 3 ta aniq teginish nuqtasida (Mag olish, Mag solish, Zatvor) IK ulanadi:
        if (upperBodyReloadPlaying && EnableIk && IsWeaponEquipped && !isDead && equippedWeapon != null)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            if (TryEvaluateUpperBodyReloadIk(upperBodyReloadNormTime, out Vector3 reloadIkPos, out float reloadIkW))
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, reloadIkW);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, reloadIkPos);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, reloadIkW * 0.55f);
                return;
            }
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            return;
        }

        if (!EnableIk || !IsWeaponEquipped || equippedWeapon == null || ikWeightCurrent <= 0.01f || meleeStrikeTimer > 0.05f || upperBodyActionActive)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            return;
        }

        // IKKALA QO'LNI BIR VAQTDA HAQIQIY QUROLGA JOYLASH (O'ng qo'l to'pponcha tutqichida + Chap qo'l oldi tutqichida!):
        Vector3 gripWorldPos;
        Quaternion weaponWorldRot;
        ComputeShoulderAnchoredWeaponPose(out gripWorldPos, out weaponWorldRot);

        Vector3 aimFwd = weaponWorldRot * Vector3.forward;
        Vector3 aimRight = weaponWorldRot * Vector3.right;
        Vector3 aimUp = weaponWorldRot * Vector3.up;
        Vector3 chestCenter = chestBone != null ? chestBone.position : (transform.position + Vector3.up * 1.28f);

        if (rightHandSocket != null && stabilizeWeaponOrientation)
        {
            Quaternion rhTargetRot = weaponWorldRot * Quaternion.Inverse(rightHandSocket.localRotation);
            Vector3 socketPlusWeapon = rightHandSocket.localPosition + rightHandSocket.localRotation * weaponLocalPosition;
            Vector3 rhTargetPos = gripWorldPos - rhTargetRot * socketPlusWeapon;

            float rightIkW = Mathf.Clamp01(ikWeightCurrent * 0.94f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightIkW);
            animator.SetIKPosition(AvatarIKGoal.RightHand, rhTargetPos);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, rightIkW);
            animator.SetIKRotation(AvatarIKGoal.RightHand, rhTargetRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, rightIkW * 0.72f);
            animator.SetIKHintPosition(AvatarIKHint.RightElbow, chestCenter + aimRight * 0.42f - aimUp * 0.28f - aimFwd * 0.05f);
        }

        Vector3 leftLocalPos = leftHandGripPoint != null ? leftHandGripPoint.localPosition : new Vector3(-0.014f, -0.02f, 0.24f);
        Vector3 targetPos = gripWorldPos + weaponWorldRot * leftLocalPos;
        if (reloadBlend > 0.001f)
        {
            Vector3 reloadPos = EvaluateReloadHandWorldPos(reloadProgress);
            targetPos = Vector3.Lerp(targetPos, reloadPos, reloadBlend);
        }

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikWeightCurrent);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, targetPos);
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, ikWeightCurrent * 0.76f);
        animator.SetIKHintPosition(AvatarIKHint.LeftElbow, chestCenter - aimRight * 0.34f - aimUp * 0.32f + aimFwd * 0.08f);

        // Chap kaft (+Z) stvol ostidan yuqoriga va ichkariga, barmoqlar (+Y) o'ng-old tomondan o'rab ushlashi:
        if (reloadBlend <= 0.05f)
        {
            Vector3 palmDir = (aimUp * 0.84f + aimRight * 0.54f).normalized;
            Vector3 fingersDir = (aimRight * 0.82f - aimUp * 0.40f + aimFwd * 0.40f).normalized;
            Quaternion palmGripRot = Quaternion.LookRotation(palmDir, fingersDir);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, ikWeightCurrent * 0.86f);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, palmGripRot);
        }
        else
        {
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
        }
    }

    private bool TryEvaluateUpperBodyReloadIk(float p, out Vector3 worldPos, out float weight)
    {
        worldPos = leftHandGripPoint != null ? leftHandGripPoint.position : equippedWeapon.position;
        weight = 0f;

        Vector3 magPos = magGripPoint != null
            ? magGripPoint.position
            : equippedWeapon.TransformPoint(new Vector3(0f, -0.10f, 0.14f));
        Vector3 boltPos = boltGripPoint != null
            ? boltGripPoint.position
            : equippedWeapon.TransformPoint(new Vector3(0.02f, 0.04f, 0.10f));

        // 1. Magazinni aniq ushlash (0.10 .. 0.30, cho'qqisi magGrabNormTime = 0.22):
        if (p >= 0.10f && p <= 0.30f)
        {
            float bell = p <= magGrabNormTime
                ? Mathf.SmoothStep(0f, 1f, (p - 0.10f) / Mathf.Max(0.02f, magGrabNormTime - 0.10f))
                : Mathf.SmoothStep(1f, 0f, (p - magGrabNormTime) / Mathf.Max(0.02f, 0.30f - magGrabNormTime));
            worldPos = magPos;
            weight = bell * 0.94f;
            return weight > 0.01f;
        }

        // 2. Yangi magazinni aniq magazin uyasiga kiritish (0.55 .. 0.73, cho'qqisi magInsertNormTime = 0.65):
        if (p >= 0.55f && p <= 0.73f)
        {
            float bell = p <= magInsertNormTime
                ? Mathf.SmoothStep(0f, 1f, (p - 0.55f) / Mathf.Max(0.02f, magInsertNormTime - 0.55f))
                : Mathf.SmoothStep(1f, 0f, (p - magInsertNormTime) / Mathf.Max(0.02f, 0.73f - magInsertNormTime));
            worldPos = magPos;
            weight = bell * 0.95f;
            return weight > 0.01f;
        }

        // 3. Zatvorni (charging handle) orqaga tortib qo'yib yuborish (0.75 .. 0.91):
        if (p >= 0.75f && p <= 0.91f)
        {
            float u = (p - 0.75f) / 0.16f;
            float pull = Mathf.Sin(u * Mathf.PI);
            worldPos = boltPos - equippedWeapon.forward * (0.085f * pull);
            weight = Mathf.Sin(u * Mathf.PI) * 0.90f;
            return weight > 0.01f;
        }

        // 4. O'qlash tugagach chap qo'lni qurol tutqichiga silliq qaytarish (0.91 .. 1.00):
        if (p > 0.91f && leftHandGripPoint != null)
        {
            worldPos = leftHandGripPoint.position;
            weight = Mathf.SmoothStep(0f, 1f, (p - 0.91f) / 0.09f) * leftHandIKWeight;
            return weight > 0.01f;
        }

        return false;
    }

    void LateUpdate()
    {
        if (rigDriver != null && rigDriver.enabled) return;
        ApplyWeaponPose();
        ApplyWeaponGripFingers();
    }

    private void ComputeShoulderAnchoredWeaponPose(out Vector3 gripWorldPos, out Quaternion weaponWorldRot)
    {
        Vector3 chestCenter = chestBone != null ? chestBone.position : (transform.position + Vector3.up * 1.28f);

        Vector3 aimDir;
        if (EnableUpperBodyAimLookAt)
        {
            Vector3 approxOrigin = chestCenter + transform.right * 0.16f + transform.forward * 0.25f;
            Vector3 toTarget = AimLookAtWorldPos - approxOrigin;
            if (toTarget.sqrMagnitude > 0.25f) toTarget.Normalize();
            else toTarget = transform.forward;

            if (IsAimingStance)
            {
                aimDir = toTarget;
            }
            else
            {
                Vector3 relaxedFwd = (transform.forward - Vector3.up * 0.08f).normalized;
                aimDir = Vector3.Slerp(relaxedFwd, toTarget, 0.65f).normalized;
            }
        }
        else
        {
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            aimDir = fwd.sqrMagnitude > 0.001f ? (fwd.normalized - Vector3.up * 0.04f).normalized : Vector3.forward;
        }

        Vector3 aimRight = Vector3.Cross(Vector3.up, aimDir);
        if (aimRight.sqrMagnitude < 0.001f) aimRight = transform.right;
        aimRight.Normalize();
        Vector3 aimUp = Vector3.Cross(aimDir, aimRight).normalized;

        Vector3 kickPos = new Vector3(0f, 0.006f, -0.024f) * recoilKick;
        Quaternion kickRot = Quaternion.Euler(-4.5f * recoilKick, 0f, 0f);

        weaponWorldRot = Quaternion.LookRotation(aimDir, Vector3.up) * Quaternion.Euler(weaponLocalEulerAngles) * kickRot;
        if (reloadBlend > 0.01f)
        {
            float tiltEnv = EvaluateReloadTiltEnvelope(reloadProgress) * reloadBlend;
            weaponWorldRot *= Quaternion.Euler(-20f * tiltEnv, -15f * tiltEnv, 34f * tiltEnv);
        }

        if (IsAimingStance)
        {
            gripWorldPos = chestCenter + aimRight * 0.165f + aimDir * 0.305f + aimUp * 0.035f;
        }
        else
        {
            gripWorldPos = chestCenter + aimRight * 0.185f + aimDir * 0.275f - aimUp * 0.055f;
        }
        gripWorldPos += weaponWorldRot * kickPos;
    }

    private void ApplyWeaponPose()
    {
        if (rigDriver != null && rigDriver.enabled) return;
        if (equippedWeapon == null) return;
        if (isDead && reloadBlend <= 0.001f && recoilKick <= 0.001f && meleeStrikeTimer <= 0.001f) return;

        if (rightHandSocket != null && equippedWeapon.parent == rightHandSocket)
        {
            Vector3 kickPos = new Vector3(0f, 0.006f, -0.024f) * recoilKick;
            Quaternion kickRot = Quaternion.Euler(-4.5f * recoilKick, 0f, 0f);

            if (stabilizeWeaponOrientation && !isDead)
            {
                if (upperBodyReloadPlaying)
                {
                    // O'qlash paytida qurol qiyshayib uchib ketmasdan ko'krak oldida barqaror burchakda turadi (chap qo'l magazinga aniq tegadi):
                    Vector3 bodyFwd = transform.forward;
                    bodyFwd.y = 0f;
                    if (bodyFwd.sqrMagnitude < 0.001f) bodyFwd = Vector3.forward;
                    else bodyFwd.Normalize();

                    Quaternion steadyBase = Quaternion.LookRotation(bodyFwd, Vector3.up) * Quaternion.Euler(reloadRifleEulerOffset);
                    equippedWeapon.position = rightHandSocket.TransformPoint(weaponLocalPosition);
                    equippedWeapon.rotation = steadyBase;
                    return;
                }

                if (!upperBodyActionActive)
                {
                    // O'ng qo'l IK joylashtirgan rightHandSocket ichida qurol stvoli 100% nishon tomon turadi (kaft va tepkidan ajralmaydi!):
                    ComputeShoulderAnchoredWeaponPose(out Vector3 _, out Quaternion straightWorldRot);
                    equippedWeapon.position = rightHandSocket.TransformPoint(weaponLocalPosition);
                    equippedWeapon.rotation = straightWorldRot;
                    return;
                }
            }

            float tiltEnvelope = EvaluateReloadTiltEnvelope(reloadProgress) * reloadBlend;
            float boltArch = (reloadBlend > 0.01f && reloadProgress >= 0.72f && reloadProgress <= 0.88f)
                ? Mathf.Sin(((reloadProgress - 0.72f) / 0.16f) * Mathf.PI) * reloadBlend
                : 0f;
            float magSlapArch = (reloadBlend > 0.01f && reloadProgress >= 0.60f && reloadProgress <= 0.70f)
                ? Mathf.Sin(((reloadProgress - 0.60f) / 0.10f) * Mathf.PI) * reloadBlend
                : 0f;

            float meleeArch = meleeStrikeTimer > 0f ? Mathf.Sin((1f - meleeStrikeTimer / 0.42f) * Mathf.PI) : 0f;
            Vector3 tiltPos = new Vector3(-0.045f, 0.045f, 0.025f) * tiltEnvelope
                + new Vector3(0f, 0.022f, -0.010f) * magSlapArch
                + new Vector3(0f, -0.008f, -0.026f) * boltArch;
            Vector3 meleePos = new Vector3(0f, 0.05f, 0.24f) * meleeArch;

            Quaternion baseRot = Quaternion.Euler(weaponLocalEulerAngles);
            Quaternion tiltRot = Quaternion.Euler(
                -24f * tiltEnvelope - 7f * magSlapArch + 5f * boltArch,
                -18f * tiltEnvelope,
                42f * tiltEnvelope + 12f * boltArch);
            Quaternion meleeRot = Quaternion.Euler(18f * meleeArch, -26f * meleeArch, 22f * meleeArch);

            equippedWeapon.localPosition = weaponLocalPosition + tiltPos + kickPos + meleePos;
            equippedWeapon.localRotation = baseRot * tiltRot * kickRot * meleeRot;
        }
        else if (backHolsterSocket != null && equippedWeapon.parent == backHolsterSocket)
        {
            equippedWeapon.localPosition = holsterLocalPosition;
            equippedWeapon.localRotation = Quaternion.Euler(holsterLocalEulerAngles);
        }
    }

    private void SampleUpperBodyAnimationLayer()
    {
        upperBodyActionActive = false;
        upperBodyReloadPlaying = false;
        upperBodyReloadNormTime = 0f;

        if (animator == null || !animator.isActiveAndEnabled || animator.layerCount <= 1) return;

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(1);
        bool inTrans = animator.IsInTransition(1);
        AnimatorStateInfo next = inTrans ? animator.GetNextAnimatorStateInfo(1) : cur;

        bool curIsReload = cur.shortNameHash == UpperReloadHash;
        bool nextIsReload = inTrans && next.shortNameHash == UpperReloadHash;
        if (curIsReload || nextIsReload)
        {
            upperBodyReloadPlaying = true;
            upperBodyActionActive = true;
            upperBodyReloadNormTime = curIsReload ? Mathf.Clamp01(cur.normalizedTime) : 0f;
            return;
        }

        bool curEmptyOrFire = cur.shortNameHash == UpperEmptyHash || cur.shortNameHash == UpperFireHash;
        bool nextEmptyOrFire = !inTrans || next.shortNameHash == UpperEmptyHash || next.shortNameHash == UpperFireHash;
        if (!curEmptyOrFire || !nextEmptyOrFire)
        {
            upperBodyActionActive = true;
        }
    }

    private void UpdateMagazineVisual()
    {
        bool activeReload = (isReloading || upperBodyReloadPlaying) && !isDead;
        if (!activeReload)
        {
            firedMagOutEvent = false;
            firedMagInEvent = false;
            firedBoltRackEvent = false;
            RestoreMagazineVisual();
            return;
        }

        float p = upperBodyReloadPlaying ? upperBodyReloadNormTime : reloadProgress;

        // O'qlash ovozlari uchun aniq suyak hodisalari:
        if (!firedMagOutEvent && p >= magGrabNormTime)
        {
            firedMagOutEvent = true;
            OnReloadBoneEvent?.Invoke(0);
        }
        if (!firedMagInEvent && p >= magInsertNormTime)
        {
            firedMagInEvent = true;
            OnReloadBoneEvent?.Invoke(1);
        }
        if (!firedBoltRackEvent && p >= boltRackNormTime)
        {
            firedBoltRackEvent = true;
            OnReloadBoneEvent?.Invoke(2);
        }

        if (!hasMagVisual || magVisualTransform == null) return;

        // Haqiqiy Mixamo suyakli o'qlash paytida magazinni TO'G'RIDAN-TO'G'RI CHAP QO'L KAFTIGA (LeftHandMagSocket) biriktiramiz!
        if (upperBodyReloadPlaying && leftHandMagSocket != null)
        {
            bool shouldHoldInLeftHand = p >= magGrabNormTime && p < magInsertNormTime;
            if (shouldHoldInLeftHand)
            {
                if (!magAttachedToLeftHand)
                {
                    magVisualTransform.SetParent(leftHandMagSocket, false);
                    magVisualTransform.localPosition = leftHandMagLocalPos;
                    magVisualTransform.localRotation = Quaternion.Euler(leftHandMagLocalEuler);
                    magAttachedToLeftHand = true;
                }
                if (!magVisualTransform.gameObject.activeSelf) magVisualTransform.gameObject.SetActive(true);
            }
            else if (magAttachedToLeftHand)
            {
                RestoreMagazineVisual();
            }
            return;
        }

        // Zaxira (eski IK o'qlash):
        if (p < 0.18f || p >= 0.72f)
        {
            RestoreMagazineVisual();
        }
        else if (p < 0.34f)
        {
            if (!magVisualTransform.gameObject.activeSelf) magVisualTransform.gameObject.SetActive(true);
            float u = Mathf.SmoothStep(0f, 1f, (p - 0.18f) / 0.16f);
            magVisualTransform.localPosition = magDefaultLocalPos + magPullStepLocal * (u * 0.28f);
        }
        else if (p < 0.54f)
        {
            if (magVisualTransform.gameObject.activeSelf) magVisualTransform.gameObject.SetActive(false);
        }
        else
        {
            if (!magVisualTransform.gameObject.activeSelf) magVisualTransform.gameObject.SetActive(true);
            float u = 1f - Mathf.SmoothStep(0f, 1f, (p - 0.54f) / 0.18f);
            magVisualTransform.localPosition = magDefaultLocalPos + magPullStepLocal * (u * 0.26f);
        }
    }

    private void RestoreMagazineVisual()
    {
        if (!hasMagVisual || magVisualTransform == null) return;
        if (magAttachedToLeftHand || (magOriginalParent != null && magVisualTransform.parent != magOriginalParent))
        {
            if (magOriginalParent != null) magVisualTransform.SetParent(magOriginalParent, false);
            magAttachedToLeftHand = false;
        }
        if (!magVisualTransform.gameObject.activeSelf) magVisualTransform.gameObject.SetActive(true);
        magVisualTransform.localPosition = magDefaultLocalPos;
        magVisualTransform.localRotation = magDefaultLocalRot;
        magVisualTransform.localScale = magDefaultLocalScale;
    }

    private Vector3 EvaluateReloadHandWorldPos(float t)
    {
        Vector3 gripPos = leftHandGripPoint.position;
        Vector3 magPos = magGripPoint != null ? magGripPoint.position : gripPos + equippedWeapon.TransformVector(new Vector3(-0.015f, -0.09f, -0.14f));
        Vector3 pouchPos = magPos + transform.TransformVector(new Vector3(-0.10f, -0.32f, -0.08f));
        Vector3 boltPos = boltGripPoint != null ? boltGripPoint.position : gripPos + equippedWeapon.TransformVector(new Vector3(0.02f, 0.05f, -0.18f));
        Vector3 boltBackPos = boltPos - equippedWeapon.forward * 0.11f;

        if (t < 0.18f)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / 0.18f);
            return Vector3.Lerp(gripPos, magPos, u);
        }
        if (t < 0.34f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.16f);
            return Vector3.Lerp(magPos, pouchPos, u);
        }
        if (t < 0.48f)
        {
            return pouchPos;
        }
        if (t < 0.64f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.48f) / 0.16f);
            return Vector3.Lerp(pouchPos, magPos, u);
        }
        if (t < 0.72f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.64f) / 0.08f);
            return Vector3.Lerp(magPos, boltPos, u);
        }
        if (t < 0.80f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.08f);
            return Vector3.Lerp(boltPos, boltBackPos, u);
        }
        if (t < 0.88f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.80f) / 0.08f);
            return Vector3.Lerp(boltBackPos, boltPos, u);
        }

        float ret = Mathf.SmoothStep(0f, 1f, (t - 0.88f) / 0.12f);
        return Vector3.Lerp(boltPos, gripPos, ret);
    }

    private static float EvaluateReloadTiltEnvelope(float t)
    {
        if (t < 0.14f) return Mathf.SmoothStep(0f, 1f, t / 0.14f);
        if (t > 0.88f) return Mathf.SmoothStep(1f, 0f, (t - 0.88f) / 0.12f);
        return 1f;
    }

    private void EnsureFallbackWeaponSockets(Transform weapon)
    {
        if (weapon == null) return;
        if (leftHandGripPoint != null && magGripPoint != null && boltGripPoint != null && FindChildIgnoreCase(weapon, "MuzzlePoint") != null)
        {
            return;
        }

        // Qurol mesh chegarasini weapon lokal koordinatalarida hisoblash:
        Bounds localBounds = default;
        bool hasBounds = false;
        Matrix4x4 invWeapon = weapon.worldToLocalMatrix;
        MeshFilter[] mfs = weapon.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            TronEnvironmentBuilder.EncapsulateTransformedBounds(mf.sharedMesh.bounds, invWeapon * mf.transform.localToWorldMatrix, ref localBounds, ref hasBounds);
        }

        if (leftHandGripPoint == null)
        {
            GameObject lg = new GameObject("LeftHandGrip");
            lg.transform.SetParent(weapon, false);
            lg.transform.localPosition = hasBounds
                ? new Vector3(-0.014f, localBounds.center.y - localBounds.extents.y * 0.14f, Mathf.Clamp(Mathf.Lerp(localBounds.center.z, localBounds.max.z, 0.34f), 0.16f, 0.34f))
                : new Vector3(-0.014f, -0.02f, 0.25f);
            leftHandGripPoint = lg.transform;
        }

        if (FindChildIgnoreCase(weapon, "MuzzlePoint") == null)
        {
            GameObject mp = new GameObject("MuzzlePoint");
            mp.transform.SetParent(weapon, false);
            mp.transform.localPosition = hasBounds
                ? new Vector3(0f, localBounds.center.y + localBounds.extents.y * 0.12f, localBounds.max.z + 0.015f)
                : new Vector3(0f, 0.05f, 0.62f);
        }

        if (magGripPoint == null)
        {
            GameObject mg = new GameObject("MagPoint");
            mg.transform.SetParent(weapon, false);
            mg.transform.localPosition = new Vector3(-0.020f, -0.05f, 0.15f);
            magGripPoint = mg.transform;
        }

        if (boltGripPoint == null)
        {
            GameObject bg = new GameObject("BoltPoint");
            bg.transform.SetParent(weapon, false);
            bg.transform.localPosition = new Vector3(-0.018f, 0.07f, 0.10f);
            boltGripPoint = bg.transform;
        }
    }

    private void CacheFingerBones()
    {
        if (animator == null || !animator.isHuman) return;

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

    private void ApplyWeaponGripFingers()
    {
        if (!IsWeaponEquipped || isDead || upperBodyActionActive || !EnableIk || meleeStrikeTimer > 0.05f) return;

        float rW = Mathf.Clamp01(ikWeightCurrent);
        if (rW > 0.05f && rightFingerBones != null)
        {
            float[] rCurls = { 30f, 44f, 24f, 68f, 78f, 48f, 72f, 80f, 52f, 74f, 82f, 54f };
            for (int i = 0; i < rightFingerBones.Length; i++)
            {
                Transform b = rightFingerBones[i];
                if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.Euler(rCurls[i], 0f, 0f), rW);
            }
            if (rightThumb1 != null) rightThumb1.localRotation = Quaternion.Slerp(rightThumb1.localRotation, Quaternion.Euler(26f, 8f, -18f), rW);
            if (rightThumb2 != null) rightThumb2.localRotation = Quaternion.Slerp(rightThumb2.localRotation, Quaternion.Euler(22f, 0f, -10f), rW);
            if (rightThumb3 != null) rightThumb3.localRotation = Quaternion.Slerp(rightThumb3.localRotation, Quaternion.Euler(14f, 0f, -6f), rW);
        }

        float lW = Mathf.Clamp01(ikWeightCurrent * (1f - reloadBlend));
        if (lW > 0.05f && leftFingerBones != null)
        {
            float[] lCurls = { 48f, 56f, 34f, 54f, 62f, 38f, 58f, 66f, 40f, 62f, 70f, 44f };
            for (int i = 0; i < leftFingerBones.Length; i++)
            {
                Transform b = leftFingerBones[i];
                if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.Euler(lCurls[i], 0f, 0f), lW);
            }
            if (leftThumb1 != null) leftThumb1.localRotation = Quaternion.Slerp(leftThumb1.localRotation, Quaternion.Euler(18f, -6f, 14f), lW);
            if (leftThumb2 != null) leftThumb2.localRotation = Quaternion.Slerp(leftThumb2.localRotation, Quaternion.Euler(16f, 0f, 8f), lW);
            if (leftThumb3 != null) leftThumb3.localRotation = Quaternion.Slerp(leftThumb3.localRotation, Quaternion.Euler(10f, 0f, 4f), lW);
        }
    }

    private Transform EnsureBoneSocket(HumanBodyBones bone, string socketName)
    {
        Transform boneTransform = animator.GetBoneTransform(bone);
        return boneTransform != null ? EnsureSocketOnTransform(boneTransform, socketName) : null;
    }

    private static Transform EnsureSocketOnTransform(Transform parent, string socketName)
    {
        Transform existing = parent.Find(socketName);
        if (existing != null) return existing;

        GameObject socketObj = new GameObject(socketName);
        socketObj.transform.SetParent(parent, false);
        return socketObj.transform;
    }

    private static Transform FindChildIgnoreCase(Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            Transform found = FindChildIgnoreCase(child, targetName);
            if (found != null) return found;
        }
        return null;
    }
}
