using UnityEngine;

/// <summary>
/// Call of Duty uslubidagi anatomik 1-shaxs Askar qo'llari IK boshqaruvchisi (Zero-GC).
/// Birinchi kadrda barmoq-kaft suyaklaridan haqiqiy kaft markazi va o'qlarini kalibrlaydi,
/// so'ng bilakni emas — aniq KAFTSUYAGINI to'pponcha dastasi / foregrip / magazin / zatvor /
/// pichoq dastasi / kelajakdagi mashina ruliga burilishsiz qo'yadi.
/// </summary>
public class UniversalFpsHandsRig : MonoBehaviour
{
    public enum HandsPoseMode
    {
        Rifle,
        Knife,
        EmptyHands,
        External
    }

    [Header("Asosiy bog'lanishlar")]
    public Transform cameraRoot;
    public Transform weaponPivot;

    public Transform LeftHandBone { get; private set; }
    public Transform RightHandBone { get; private set; }

    private Animator animator;
    private HandsPoseMode poseMode = HandsPoseMode.Rifle;

    private Transform rightGripTarget;
    private Transform leftGripTarget;
    private Transform magGripTarget;
    private Transform boltGripTarget;
    private Transform externalLeftTarget;
    private Transform externalRightTarget;

    private Transform rMidBone;
    private Transform rIdxBone;
    private Transform rLitBone;
    private Transform lMidBone;
    private Transform lIdxBone;
    private Transform lLitBone;

    private bool isReloading;
    private float reloadProgress;
    private bool isEmptyReload = true;
    private float doorReachTimer;
    private float knifeSlashTimer;
    private float knifeSlashDuration = 0.40f;
    private bool isStealthSlash;
    private float moveBobPhase;
    private float moveBobStrength;

    private bool frameCalibrated;
    private Quaternion rightFrameToIk = Quaternion.identity;
    private Quaternion leftFrameToIk = Quaternion.identity;
    private Vector3 rightPalmLocalInFrame = new Vector3(-0.022f, 0f, 0.068f);
    private Vector3 leftPalmLocalInFrame = new Vector3(0.022f, 0f, 0.068f);

    private Vector3 currentRightPos;
    private Quaternion currentRightRot = Quaternion.identity;
    private Vector3 currentLeftPos;
    private Quaternion currentLeftRot = Quaternion.identity;
    private bool ikInitialized;

    private Transform[] rightGripFingers;
    private Transform[] leftGripFingers;
    private Vector3[] rightFingerLocalAxes;
    private Vector3[] leftFingerLocalAxes;
    private bool fingerAxesCalibrated;

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.isHuman)
            {
                LeftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                RightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
                rMidBone = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                rIdxBone = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                rLitBone = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                lMidBone = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                lIdxBone = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
                lLitBone = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            }
        }
        CacheFingerBones();
    }

    public void SetPoseMode(HandsPoseMode mode)
    {
        poseMode = mode;
    }

    public void SnapIkNextFrame()
    {
        ikInitialized = false;
    }

    public void SetWeaponGripTargets(Transform rightGrip, Transform leftGrip, Transform magPoint, Transform boltPoint)
    {
        rightGripTarget = rightGrip;
        leftGripTarget = leftGrip;
        magGripTarget = magPoint;
        boltGripTarget = boltPoint;
    }

    public void SetReloadState(bool reloading, float progress, bool emptyReload = true)
    {
        isReloading = reloading;
        reloadProgress = Mathf.Clamp01(progress);
        isEmptyReload = emptyReload;
    }

    public void TriggerDoorReach()
    {
        doorReachTimer = 0.38f;
    }

    public void TriggerKnifeSlash(bool stealthStab)
    {
        isStealthSlash = stealthStab;
        knifeSlashDuration = stealthStab ? 0.56f : 0.40f;
        knifeSlashTimer = knifeSlashDuration;
    }

    public void SetMoveBob(float speedNormalized, bool sprinting, float dt)
    {
        float targetStrength = Mathf.Clamp01(speedNormalized);
        moveBobStrength = Mathf.MoveTowards(moveBobStrength, targetStrength, dt * 8f);
        if (moveBobStrength > 0.01f)
        {
            float freq = sprinting ? 12.0f : 7.8f;
            moveBobPhase += dt * freq;
        }
    }

    public void SetExternalHandTargets(Transform leftTarget, Transform rightTarget)
    {
        externalLeftTarget = leftTarget;
        externalRightTarget = rightTarget;
        poseMode = (leftTarget != null || rightTarget != null) ? HandsPoseMode.External : HandsPoseMode.EmptyHands;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (doorReachTimer > 0f) doorReachTimer = Mathf.Max(0f, doorReachTimer - dt);
        if (knifeSlashTimer > 0f) knifeSlashTimer = Mathf.Max(0f, knifeSlashTimer - dt);
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || !animator.isHuman || cameraRoot == null) return;

        CalibrateHandFramesIfNeeded();

        ComputeDesiredPalmTargets(
            out Vector3 targetRightPalmPos,
            out Quaternion desiredRightFrame,
            out Vector3 targetLeftPalmPos,
            out Quaternion desiredLeftFrame);

        SolveHandIk(
            targetRightPalmPos,
            desiredRightFrame,
            rightPalmLocalInFrame,
            rightFrameToIk,
            out Vector3 targetRightWristPos,
            out Quaternion targetRightWristRot);

        SolveHandIk(
            targetLeftPalmPos,
            desiredLeftFrame,
            leftPalmLocalInFrame,
            leftFrameToIk,
            out Vector3 targetLeftWristPos,
            out Quaternion targetLeftWristRot);

        if (!ikInitialized)
        {
            currentRightPos = targetRightWristPos;
            currentRightRot = targetRightWristRot;
            currentLeftPos = targetLeftWristPos;
            currentLeftRot = targetLeftWristRot;
            ikInitialized = true;
        }
        else
        {
            float t = Mathf.Clamp01(Time.deltaTime * 26f);
            currentRightPos = Vector3.Lerp(currentRightPos, targetRightWristPos, t);
            currentRightRot = Quaternion.Slerp(currentRightRot, targetRightWristRot, t);
            currentLeftPos = Vector3.Lerp(currentLeftPos, targetLeftWristPos, t);
            currentLeftRot = Quaternion.Slerp(currentLeftRot, targetLeftWristRot, t);
        }

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, currentRightPos);
        animator.SetIKRotation(AvatarIKGoal.RightHand, currentRightRot);

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, currentLeftPos);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, currentLeftRot);

        Vector3 rightElbowHint = cameraRoot.TransformPoint(new Vector3(0.38f, -0.48f, -0.02f));
        Vector3 leftElbowHint = cameraRoot.TransformPoint(new Vector3(-0.36f, -0.48f, -0.02f));
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 1f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, rightElbowHint);
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 1f);
        animator.SetIKHintPosition(AvatarIKHint.LeftElbow, leftElbowHint);
    }

    void LateUpdate()
    {
        if (!fingerAxesCalibrated)
        {
            CalibrateFingerCurlAxes();
        }
        ApplyFingerCurls();
    }

    private void CalibrateHandFramesIfNeeded()
    {
        if (frameCalibrated) return;

        Quaternion ikR = animator.GetIKRotation(AvatarIKGoal.RightHand);
        Quaternion ikL = animator.GetIKRotation(AvatarIKGoal.LeftHand);

        if (TryBuildHandFrame(RightHandBone, rMidBone, rIdxBone, rLitBone, out Quaternion rFrame))
        {
            rightFrameToIk = Quaternion.Inverse(rFrame) * ikR;
            Vector3 rPalmWorld = Vector3.Lerp(RightHandBone.position, rMidBone.position, 0.58f)
                - (rFrame * Vector3.right) * 0.024f;
            rightPalmLocalInFrame = Quaternion.Inverse(rFrame) * (rPalmWorld - RightHandBone.position);
        }
        else
        {
            rightFrameToIk = Quaternion.Inverse(transform.rotation) * ikR;
            rightPalmLocalInFrame = new Vector3(-0.022f, 0f, 0.068f);
        }

        if (TryBuildHandFrame(LeftHandBone, lMidBone, lIdxBone, lLitBone, out Quaternion lFrame))
        {
            leftFrameToIk = Quaternion.Inverse(lFrame) * ikL;
            Vector3 lPalmWorld = Vector3.Lerp(LeftHandBone.position, lMidBone.position, 0.58f)
                + (lFrame * Vector3.right) * 0.024f;
            leftPalmLocalInFrame = Quaternion.Inverse(lFrame) * (lPalmWorld - LeftHandBone.position);
        }
        else
        {
            leftFrameToIk = Quaternion.Inverse(transform.rotation) * ikL;
            leftPalmLocalInFrame = new Vector3(0.022f, 0f, 0.068f);
        }

        frameCalibrated = true;
    }

    private static bool TryBuildHandFrame(Transform hand, Transform mid, Transform idx, Transform lit, out Quaternion frame)
    {
        frame = Quaternion.identity;
        if (hand == null || mid == null || idx == null || lit == null) return false;

        Vector3 fwd = mid.position - hand.position;
        Vector3 up = idx.position - lit.position;
        if (fwd.sqrMagnitude < 0.00001f || up.sqrMagnitude < 0.00001f) return false;

        fwd.Normalize();
        up.Normalize();
        if (Mathf.Abs(Vector3.Dot(fwd, up)) > 0.96f) return false;

        frame = Quaternion.LookRotation(fwd, up);
        return true;
    }

    private static void SolveHandIk(
        Vector3 palmWorldPos,
        Quaternion desiredAnatomicalFrame,
        Vector3 palmLocalInFrame,
        Quaternion frameToIk,
        out Vector3 ikWristPos,
        out Quaternion ikWristRot)
    {
        ikWristRot = desiredAnatomicalFrame * frameToIk;
        ikWristPos = palmWorldPos - (desiredAnatomicalFrame * palmLocalInFrame);
    }

    private void ComputeDesiredPalmTargets(
        out Vector3 rightPalmPos,
        out Quaternion desiredRFrame,
        out Vector3 leftPalmPos,
        out Quaternion desiredLFrame)
    {
        Quaternion wRot = weaponPivot != null ? weaponPivot.rotation : cameraRoot.rotation;
        float doorArch = doorReachTimer > 0f ? Mathf.Sin((1f - doorReachTimer / 0.38f) * Mathf.PI) : 0f;

        if (poseMode == HandsPoseMode.External)
        {
            rightPalmPos = externalRightTarget != null
                ? externalRightTarget.position
                : cameraRoot.TransformPoint(new Vector3(0.20f, -0.22f, 0.34f));
            desiredRFrame = externalRightTarget != null
                ? externalRightTarget.rotation
                : cameraRoot.rotation * Quaternion.Euler(0f, -10f, -15f);

            leftPalmPos = externalLeftTarget != null
                ? externalLeftTarget.position
                : cameraRoot.TransformPoint(new Vector3(-0.20f, -0.22f, 0.34f));
            desiredLFrame = externalLeftTarget != null
                ? externalLeftTarget.rotation
                : cameraRoot.rotation * Quaternion.Euler(0f, 10f, 15f);
            return;
        }

        if (poseMode == HandsPoseMode.EmptyHands)
        {
            float swing = Mathf.Sin(moveBobPhase) * 0.045f * moveBobStrength;
            float liftR = Mathf.Abs(Mathf.Cos(moveBobPhase)) * 0.022f * moveBobStrength;
            float liftL = Mathf.Abs(Mathf.Sin(moveBobPhase)) * 0.022f * moveBobStrength;

            rightPalmPos = cameraRoot.TransformPoint(new Vector3(0.21f, -0.23f + liftR, 0.32f + swing));
            desiredRFrame = cameraRoot.rotation * Quaternion.Euler(14f, -22f, -26f);

            Vector3 guardLeft = cameraRoot.TransformPoint(new Vector3(-0.21f, -0.23f + liftL, 0.32f - swing));
            Vector3 doorTargetLeft = cameraRoot.TransformPoint(new Vector3(-0.08f, -0.08f, 0.52f));
            leftPalmPos = Vector3.Lerp(guardLeft, doorTargetLeft, doorArch);
            desiredLFrame = Quaternion.Slerp(
                cameraRoot.rotation * Quaternion.Euler(14f, 22f, 26f),
                cameraRoot.rotation * Quaternion.Euler(-12f, 10f, 45f),
                doorArch);
            return;
        }

        if (poseMode == HandsPoseMode.Knife)
        {
            rightPalmPos = rightGripTarget != null
                ? rightGripTarget.position
                : (weaponPivot != null ? weaponPivot.position : cameraRoot.TransformPoint(new Vector3(0.16f, -0.19f, 0.34f)));

            float slashArch = knifeSlashTimer > 0f
                ? Mathf.Sin((1f - knifeSlashTimer / Mathf.Max(0.05f, knifeSlashDuration)) * Mathf.PI)
                : 0f;
            float stabAngleBoost = isStealthSlash ? 1.35f : 1.0f;

            desiredRFrame = wRot * Quaternion.Euler(8f + 18f * slashArch * stabAngleBoost, -12f * slashArch, -8f - 10f * slashArch);

            Vector3 leftKnifeGuard = cameraRoot.TransformPoint(new Vector3(-0.20f, -0.22f + 0.02f * slashArch, 0.34f - 0.05f * slashArch));
            Vector3 leftDoorTarget = cameraRoot.TransformPoint(new Vector3(-0.08f, -0.08f, 0.52f));
            leftPalmPos = Vector3.Lerp(leftKnifeGuard, leftDoorTarget, doorArch);
            desiredLFrame = Quaternion.Slerp(
                cameraRoot.rotation * Quaternion.Euler(12f, 22f, 28f),
                cameraRoot.rotation * Quaternion.Euler(-12f, 10f, 45f),
                doorArch);
            return;
        }

        // HandsPoseMode.Rifle:
        rightPalmPos = rightGripTarget != null
            ? rightGripTarget.position
            : (weaponPivot != null ? weaponPivot.position : cameraRoot.TransformPoint(new Vector3(0.11f, -0.175f, 0.23f)));
        desiredRFrame = wRot * Quaternion.Euler(18f, 0f, 0f);

        Vector3 normalLeft = leftGripTarget != null
            ? leftGripTarget.position
            : cameraRoot.TransformPoint(new Vector3(0.04f, -0.14f, 0.44f));
        Quaternion cradleFrame = wRot * Quaternion.Euler(10f, 18f, 60f);

        if (isReloading)
        {
            EvaluateReloadLeftTarget(normalLeft, cradleFrame, wRot, out leftPalmPos, out desiredLFrame);
        }
        else if (doorArch > 0.001f)
        {
            Vector3 reachPos = cameraRoot.TransformPoint(new Vector3(-0.08f, -0.08f, 0.52f));
            leftPalmPos = Vector3.Lerp(normalLeft, reachPos, doorArch);
            desiredLFrame = Quaternion.Slerp(cradleFrame, cameraRoot.rotation * Quaternion.Euler(-12f, 10f, 45f), doorArch);
        }
        else
        {
            leftPalmPos = normalLeft;
            desiredLFrame = cradleFrame;
        }
    }

    private void EvaluateReloadLeftTarget(
        Vector3 gripPos,
        Quaternion cradleFrame,
        Quaternion wRot,
        out Vector3 pos,
        out Quaternion frame)
    {
        Transform basis = weaponPivot != null ? weaponPivot : cameraRoot;
        Vector3 wDown = -basis.up;
        Vector3 wFwd = basis.forward;

        Vector3 magPos = magGripTarget != null
            ? magGripTarget.position
            : gripPos + wDown * 0.08f - wFwd * 0.13f;
        Vector3 magPullOutPos = magPos + wDown * 0.16f - wFwd * 0.04f;
        Vector3 pouchPos = cameraRoot.TransformPoint(new Vector3(-0.14f, -0.36f, 0.22f));
        Vector3 boltPos = boltGripTarget != null
            ? boltGripTarget.position
            : gripPos - wDown * 0.05f - wFwd * 0.17f;
        Vector3 boltBackPos = boltPos - wFwd * 0.095f;

        Quaternion magGrabFrame = wRot * Quaternion.Euler(4f, 28f, 12f);
        Quaternion boltRackFrame = wRot * Quaternion.Euler(12f, 34f, 70f);

        float t = reloadProgress;
        if (!isEmptyReload)
        {
            if (t < 0.18f)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 0.18f);
                pos = Vector3.Lerp(gripPos, magPos, u);
                frame = Quaternion.Slerp(cradleFrame, magGrabFrame, u);
                return;
            }
            if (t < 0.30f)
            {
                pos = Vector3.Lerp(magPos, magPullOutPos, Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.12f));
                frame = magGrabFrame;
                return;
            }
            if (t < 0.42f)
            {
                pos = Vector3.Lerp(magPullOutPos, pouchPos, Mathf.SmoothStep(0f, 1f, (t - 0.30f) / 0.12f));
                frame = magGrabFrame;
                return;
            }
            if (t < 0.56f)
            {
                pos = pouchPos;
                frame = magGrabFrame;
                return;
            }
            if (t < 0.68f)
            {
                pos = Vector3.Lerp(pouchPos, magPullOutPos, Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.12f));
                frame = magGrabFrame;
                return;
            }
            if (t < 0.78f)
            {
                pos = Vector3.Lerp(magPullOutPos, magPos, Mathf.SmoothStep(0f, 1f, (t - 0.68f) / 0.10f));
                frame = magGrabFrame;
                return;
            }
            float tacRet = Mathf.SmoothStep(0f, 1f, (t - 0.78f) / 0.22f);
            pos = Vector3.Lerp(magPos, gripPos, tacRet);
            frame = Quaternion.Slerp(magGrabFrame, cradleFrame, tacRet);
            return;
        }

        if (t < 0.16f)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / 0.16f);
            pos = Vector3.Lerp(gripPos, magPos, u);
            frame = Quaternion.Slerp(cradleFrame, magGrabFrame, u);
            return;
        }
        if (t < 0.26f)
        {
            pos = Vector3.Lerp(magPos, magPullOutPos, Mathf.SmoothStep(0f, 1f, (t - 0.16f) / 0.10f));
            frame = magGrabFrame;
            return;
        }
        if (t < 0.36f)
        {
            pos = Vector3.Lerp(magPullOutPos, pouchPos, Mathf.SmoothStep(0f, 1f, (t - 0.26f) / 0.10f));
            frame = magGrabFrame;
            return;
        }
        if (t < 0.48f)
        {
            pos = pouchPos;
            frame = magGrabFrame;
            return;
        }
        if (t < 0.58f)
        {
            pos = Vector3.Lerp(pouchPos, magPullOutPos, Mathf.SmoothStep(0f, 1f, (t - 0.48f) / 0.10f));
            frame = magGrabFrame;
            return;
        }
        if (t < 0.66f)
        {
            pos = Vector3.Lerp(magPullOutPos, magPos, Mathf.SmoothStep(0f, 1f, (t - 0.58f) / 0.08f));
            frame = magGrabFrame;
            return;
        }
        if (t < 0.74f)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.66f) / 0.08f);
            pos = Vector3.Lerp(magPos, boltPos, u);
            frame = Quaternion.Slerp(magGrabFrame, boltRackFrame, u);
            return;
        }
        if (t < 0.86f)
        {
            float rack = Mathf.Sin(((t - 0.74f) / 0.12f) * Mathf.PI);
            pos = Vector3.Lerp(boltPos, boltBackPos, rack);
            frame = boltRackFrame;
            return;
        }

        float ret = Mathf.SmoothStep(0f, 1f, (t - 0.86f) / 0.14f);
        pos = Vector3.Lerp(boltPos, gripPos, ret);
        frame = Quaternion.Slerp(boltRackFrame, cradleFrame, ret);
    }

    private void CacheFingerBones()
    {
        if (animator == null || !animator.isHuman) return;

        rightGripFingers = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightRingProximal),
            animator.GetBoneTransform(HumanBodyBones.RightRingIntermediate),
            animator.GetBoneTransform(HumanBodyBones.RightLittleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightLittleIntermediate)
        };

        leftGripFingers = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftRingProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftRingIntermediate),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleIntermediate)
        };

        rightFingerLocalAxes = new Vector3[rightGripFingers.Length];
        leftFingerLocalAxes = new Vector3[leftGripFingers.Length];
    }

    private void CalibrateFingerCurlAxes()
    {
        if (rightGripFingers == null || leftGripFingers == null) return;

        Vector3 rCurlWorld = Vector3.right;
        if (TryBuildHandFrame(RightHandBone, rMidBone, rIdxBone, rLitBone, out Quaternion rFrame))
        {
            Vector3 rFwd = rFrame * Vector3.forward;
            Vector3 rPalm = -(rFrame * Vector3.right);
            rCurlWorld = Vector3.Cross(rFwd, rPalm).normalized;
        }

        Vector3 lCurlWorld = Vector3.left;
        if (TryBuildHandFrame(LeftHandBone, lMidBone, lIdxBone, lLitBone, out Quaternion lFrame))
        {
            Vector3 lFwd = lFrame * Vector3.forward;
            Vector3 lPalm = lFrame * Vector3.right;
            lCurlWorld = Vector3.Cross(lFwd, lPalm).normalized;
        }

        for (int i = 0; i < rightGripFingers.Length; i++)
        {
            Transform f = rightGripFingers[i];
            rightFingerLocalAxes[i] = f != null ? f.InverseTransformDirection(rCurlWorld).normalized : Vector3.forward;
        }

        for (int i = 0; i < leftGripFingers.Length; i++)
        {
            Transform f = leftGripFingers[i];
            leftFingerLocalAxes[i] = f != null ? f.InverseTransformDirection(lCurlWorld).normalized : Vector3.forward;
        }

        fingerAxesCalibrated = true;
    }

    private void ApplyFingerCurls()
    {
        if (!fingerAxesCalibrated) return;

        float rightDeg;
        float leftDeg;
        if (poseMode == HandsPoseMode.Knife)
        {
            rightDeg = 52f;
            leftDeg = 22f;
        }
        else if (poseMode == HandsPoseMode.EmptyHands)
        {
            rightDeg = 14f;
            leftDeg = 14f;
        }
        else if (poseMode == HandsPoseMode.External)
        {
            rightDeg = 38f;
            leftDeg = 38f;
        }
        else
        {
            rightDeg = 44f;
            float magHoldEnd = isEmptyReload ? 0.66f : 0.78f;
            float magHoldStart = isEmptyReload ? 0.16f : 0.18f;
            leftDeg = (isReloading && reloadProgress >= magHoldStart && reloadProgress <= magHoldEnd) ? 38f : 24f;
        }

        if (rightGripFingers != null)
        {
            for (int i = 0; i < rightGripFingers.Length; i++)
            {
                Transform f = rightGripFingers[i];
                if (f != null)
                {
                    f.localRotation *= Quaternion.AngleAxis(rightDeg, rightFingerLocalAxes[i]);
                }
            }
        }

        if (leftGripFingers != null)
        {
            for (int i = 0; i < leftGripFingers.Length; i++)
            {
                Transform f = leftGripFingers[i];
                if (f != null)
                {
                    f.localRotation *= Quaternion.AngleAxis(leftDeg, leftFingerLocalAxes[i]);
                }
            }
        }
    }
}
