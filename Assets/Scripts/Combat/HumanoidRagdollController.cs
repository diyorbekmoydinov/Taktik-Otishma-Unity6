using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Askarlar va zombilar uchun haqiqiy Ragdoll o'lim fizikasi + jonli o'q tegish reaksiyasi (Hit Flinch):
/// - Tirik paytda barcha Rigidbody/Collider o'chiq (0.00ms fizika yuki)
/// - O'q tekkanda ko'krak/bosh suyaklari o'q yo'nalishida tabiiy silkinadi (LateUpdate procedural flinch)
/// - O'lganda haqiqiy suyak-joint Ragdoll ishga tushib, otish kuchi/portlash zarbasidan tabiiy yiqiladi
/// - 2.6 soniyada yerga tinchigach avtomatik muzlab qoladi (60 FPS uchun)
/// </summary>
public class HumanoidRagdollController : MonoBehaviour
{
    private struct RagdollBone
    {
        public Transform Bone;
        public Rigidbody Rb;
        public Collider Col;
        public Vector3 RestLocalPos;
        public Quaternion RestLocalRot;
        public int OrigLayer;
        public bool IsCore;
        public bool IsHead;
    }

    private static readonly List<HumanoidRagdollController> LiveRagdolls = new List<HumanoidRagdollController>(16);
    private const int MaxSimultaneousLiveRagdolls = 14;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        LiveRagdolls.Clear();
    }

    public bool HasRagdoll { get; private set; }
    public bool IsRagdollActive { get; private set; }
    public bool IsSettled { get; private set; }

    private Animator targetAnimator;
    private readonly List<RagdollBone> bones = new List<RagdollBone>(12);
    private Transform hipsBone;
    private Transform spineBone;
    private Transform chestBone;
    private Transform headBone;
    private Rigidbody hipsRb;
    private Rigidbody chestRb;
    private Rigidbody headRb;

    private float ragdollElapsed;
    private float startDeathY;
    private float floorDeathY;
    private float flinchTimer;
    private float flinchDuration = 0.19f;
    private Vector3 flinchLocalAxis = Vector3.right;
    private float flinchAngleDeg;
    private bool flinchWasHeadshot;
    private bool physicsBuilt;
    private float rigMass = 74f;
    private Transform playerRef;

    void OnDisable()
    {
        LiveRagdolls.Remove(this);
    }

    public void Initialize(Animator anim, Transform playerTransform, float totalMass = 74f)
    {
        targetAnimator = anim;
        playerRef = playerTransform;
        rigMass = Mathf.Clamp(totalMass, 45f, 160f);
        if (targetAnimator == null) return;

        ResolveKeyBones();
        HasRagdoll = hipsBone != null && (spineBone != null || chestBone != null) && headBone != null;
    }

    private void ResolveKeyBones()
    {
        hipsBone = FindBone(HumanBodyBones.Hips, "hips", "pelvis");
        spineBone = FindBone(HumanBodyBones.Spine, "spine", "spine1");
        chestBone = FindBone(HumanBodyBones.Chest, "spine2", "chest", "upperchest");
        headBone = FindBone(HumanBodyBones.Head, "head");
    }

    private Transform FindBone(HumanBodyBones humanBone, params string[] fallbackNames)
    {
        if (targetAnimator != null && targetAnimator.isHuman)
        {
            Transform t = targetAnimator.GetBoneTransform(humanBone);
            if (t != null) return t;
        }
        Transform[] all = targetAnimator != null
            ? targetAnimator.GetComponentsInChildren<Transform>(true)
            : GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null) continue;
            string low = t.name.ToLowerInvariant();
            for (int k = 0; k < fallbackNames.Length; k++)
            {
                if (low.EndsWith(fallbackNames[k]) || low.Contains(fallbackNames[k]))
                {
                    return t;
                }
            }
        }
        return null;
    }

    private void EnsurePhysicsBuilt()
    {
        if (physicsBuilt || !HasRagdoll || targetAnimator == null) return;
        physicsBuilt = true;
        bones.Clear();

        Transform lUpArm = FindBone(HumanBodyBones.LeftUpperArm, "leftarm", "leftupperarm", "arm_l");
        Transform lLowArm = FindBone(HumanBodyBones.LeftLowerArm, "leftforearm", "leftlowerarm", "forearm_l");
        Transform rUpArm = FindBone(HumanBodyBones.RightUpperArm, "rightarm", "rightupperarm", "arm_r");
        Transform rLowArm = FindBone(HumanBodyBones.RightLowerArm, "rightforearm", "rightlowerarm", "forearm_r");
        Transform lUpLeg = FindBone(HumanBodyBones.LeftUpperLeg, "leftupleg", "leftthigh", "thigh_l");
        Transform lLowLeg = FindBone(HumanBodyBones.LeftLowerLeg, "leftleg", "leftcalf", "calf_l");
        Transform rUpLeg = FindBone(HumanBodyBones.RightUpperLeg, "rightupleg", "rightthigh", "thigh_r");
        Transform rLowLeg = FindBone(HumanBodyBones.RightLowerLeg, "rightleg", "rightcalf", "calf_r");

        Transform torsoBone = chestBone != null ? chestBone : spineBone;

        hipsRb = AddBonePart(hipsBone, null, rigMass * 0.28f, new Vector3(0.28f, 0.20f, 0.22f), isSphere: false, isBox: true, isCore: true, isHead: false, -45f, 45f, 38f);
        chestRb = AddBonePart(torsoBone, hipsRb, rigMass * 0.30f, new Vector3(0.32f, 0.30f, 0.24f), isSphere: false, isBox: true, isCore: true, isHead: false, -40f, 50f, 40f);
        headRb = AddBonePart(headBone, chestRb != null ? chestRb : hipsRb, rigMass * 0.10f, new Vector3(0.11f, 0.11f, 0.11f), isSphere: true, isBox: false, isCore: false, isHead: true, -40f, 40f, 36f);

        Rigidbody upperAnchor = chestRb != null ? chestRb : hipsRb;
        AddLimbBone(lUpArm, lLowArm, upperAnchor, rigMass * 0.08f, 0.068f, 0.42f, -90f, 90f, 70f);
        AddLimbBone(rUpArm, rLowArm, upperAnchor, rigMass * 0.08f, 0.068f, 0.42f, -90f, 90f, 70f);
        AddLimbBone(lUpLeg, lLowLeg, hipsRb, rigMass * 0.12f, 0.088f, 0.52f, -105f, 75f, 65f);
        AddLimbBone(rUpLeg, rLowLeg, hipsRb, rigMass * 0.12f, 0.088f, 0.52f, -105f, 75f, 65f);

        // O'zaro suyaklar va o'yinchi/eganing CharacterController'i bilan to'qnashuvni o'chiramiz:
        IgnoreSelfAndPlayerCollisions();
    }

    private Rigidbody AddBonePart(
        Transform bone,
        Rigidbody parentRb,
        float mass,
        Vector3 worldSize,
        bool isSphere,
        bool isBox,
        bool isCore,
        bool isHead,
        float lowTwist,
        float highTwist,
        float swingLimit)
    {
        if (bone == null) return null;
        if (HasBoneAlready(bone)) return bone.GetComponent<Rigidbody>();

        float invScale = 1f / Mathf.Max(0.01f, GetAverageLossyScale(bone));

        Collider col;
        if (isSphere)
        {
            SphereCollider sc = bone.gameObject.AddComponent<SphereCollider>();
            sc.radius = worldSize.x * invScale;
            sc.center = new Vector3(0f, worldSize.x * 0.55f * invScale, 0f);
            col = sc;
        }
        else if (isBox)
        {
            BoxCollider bc = bone.gameObject.AddComponent<BoxCollider>();
            bc.size = worldSize * invScale;
            bc.center = Vector3.zero;
            col = bc;
        }
        else
        {
            CapsuleCollider cc = bone.gameObject.AddComponent<CapsuleCollider>();
            cc.radius = worldSize.x * invScale;
            cc.height = worldSize.y * invScale;
            cc.center = Vector3.zero;
            col = cc;
        }

        Rigidbody rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = Mathf.Max(2.0f, mass);
        rb.linearDamping = 0.15f;
        rb.angularDamping = 0.28f;
        rb.maxDepenetrationVelocity = 1.6f;
        rb.solverIterations = 8;
        rb.solverVelocityIterations = 4;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

        if (parentRb != null && parentRb != rb)
        {
            CharacterJoint cj = bone.gameObject.AddComponent<CharacterJoint>();
            cj.connectedBody = parentRb;
            cj.enableCollision = false;
            cj.enableProjection = false;
            cj.enablePreprocessing = false;
            cj.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            cj.highTwistLimit = new SoftJointLimit { limit = highTwist };
            cj.swing1Limit = new SoftJointLimit { limit = swingLimit };
            cj.swing2Limit = new SoftJointLimit { limit = swingLimit * 0.85f };
        }

        bones.Add(new RagdollBone
        {
            Bone = bone,
            Rb = rb,
            Col = col,
            RestLocalPos = bone.localPosition,
            RestLocalRot = bone.localRotation,
            OrigLayer = bone.gameObject.layer,
            IsCore = isCore,
            IsHead = isHead
        });
        return rb;
    }

    private Rigidbody AddLimbBone(
        Transform bone,
        Transform childHint,
        Rigidbody parentRb,
        float mass,
        float worldRadius,
        float fallbackWorldLen,
        float lowTwist,
        float highTwist,
        float swingLimit)
    {
        if (bone == null || parentRb == null) return null;
        if (HasBoneAlready(bone)) return bone.GetComponent<Rigidbody>();

        float invScale = 1f / Mathf.Max(0.01f, GetAverageLossyScale(bone));
        Vector3 localDir = Vector3.up;
        float worldLen = fallbackWorldLen;

        if (childHint != null)
        {
            Vector3 toChildWorld = childHint.position - bone.position;
            float d = toChildWorld.magnitude;
            if (d > 0.06f && d < 0.85f)
            {
                worldLen = d * 0.92f;
                Vector3 localVec = bone.InverseTransformDirection(toChildWorld / d);
                if (localVec.sqrMagnitude > 0.001f) localDir = localVec.normalized;
            }
        }

        int axis = 1;
        float ax = Mathf.Abs(localDir.x);
        float ay = Mathf.Abs(localDir.y);
        float az = Mathf.Abs(localDir.z);
        if (ax >= ay && ax >= az) axis = 0;
        else if (az >= ax && az >= ay) axis = 2;

        CapsuleCollider cc = bone.gameObject.AddComponent<CapsuleCollider>();
        cc.direction = axis;
        cc.radius = worldRadius * invScale;
        cc.height = Mathf.Max(worldRadius * 2.1f, worldLen) * invScale;
        cc.center = localDir * (worldLen * 0.5f * invScale);

        Rigidbody rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = Mathf.Max(1.8f, mass);
        rb.linearDamping = 0.15f;
        rb.angularDamping = 0.30f;
        rb.maxDepenetrationVelocity = 1.6f;
        rb.solverIterations = 8;
        rb.solverVelocityIterations = 4;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

        CharacterJoint cj = bone.gameObject.AddComponent<CharacterJoint>();
        cj.connectedBody = parentRb;
        cj.enableCollision = false;
        cj.enableProjection = false;
        cj.enablePreprocessing = false;
        cj.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
        cj.highTwistLimit = new SoftJointLimit { limit = highTwist };
        cj.swing1Limit = new SoftJointLimit { limit = swingLimit };
        cj.swing2Limit = new SoftJointLimit { limit = swingLimit * 0.85f };

        bones.Add(new RagdollBone
        {
            Bone = bone,
            Rb = rb,
            Col = colOrFallback(cc),
            RestLocalPos = bone.localPosition,
            RestLocalRot = bone.localRotation,
            OrigLayer = bone.gameObject.layer,
            IsCore = false,
            IsHead = false
        });
        return rb;
    }

    private static Collider colOrFallback(Collider c) => c;

    private bool HasBoneAlready(Transform bone)
    {
        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Bone == bone) return true;
        }
        return false;
    }

    private static float GetAverageLossyScale(Transform t)
    {
        Vector3 s = t.lossyScale;
        return (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f;
    }

    private void IgnoreSelfAndPlayerCollisions()
    {
        // Ragdoll suyaklari bir-biri bilan to'qnashmasin:
        for (int i = 0; i < bones.Count; i++)
        {
            Collider ci = bones[i].Col;
            if (ci == null) continue;
            for (int j = i + 1; j < bones.Count; j++)
            {
                Collider cj = bones[j].Col;
                if (cj != null) Physics.IgnoreCollision(ci, cj, true);
            }
        }

        // O'zining CharacterController va Hitbox colliderlari bilan to'qnashmasin:
        Collider[] ownCols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < bones.Count; i++)
        {
            Collider rc = bones[i].Col;
            if (rc == null) continue;
            for (int k = 0; k < ownCols.Length; k++)
            {
                Collider oc = ownCols[k];
                if (oc == null || oc == rc || IsRagdollCollider(oc)) continue;
                Physics.IgnoreCollision(rc, oc, true);
            }
        }

        // O'yinchi ustidan yurganda qoqilib ketmasin:
        if (playerRef != null)
        {
            Collider[] pCols = playerRef.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < bones.Count; i++)
            {
                Collider rc = bones[i].Col;
                if (rc == null) continue;
                for (int k = 0; k < pCols.Length; k++)
                {
                    if (pCols[k] != null) Physics.IgnoreCollision(rc, pCols[k], true);
                }
            }
        }
    }

    private bool IsRagdollCollider(Collider c)
    {
        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Col == c) return true;
        }
        return false;
    }

    public void TriggerHitFlinch(Vector3 worldShotDir, bool isHeadshot)
    {
        if (IsRagdollActive || !HasRagdoll) return;

        Vector3 flatDir = worldShotDir;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.001f) flatDir = -transform.forward;
        else flatDir.Normalize();

        Vector3 localDir = transform.InverseTransformDirection(flatDir);
        // O'q yo'nalishiga perpendikulyar egilish o'qi:
        Vector3 bendAxis = Vector3.Cross(Vector3.up, localDir);
        if (bendAxis.sqrMagnitude < 0.001f) bendAxis = Vector3.right;
        flinchLocalAxis = bendAxis.normalized;

        flinchWasHeadshot = isHeadshot;
        flinchDuration = isHeadshot ? 0.24f : 0.17f;
        flinchTimer = flinchDuration;
        flinchAngleDeg = isHeadshot ? 24f : 13.5f;
    }

    public bool ActivateRagdoll(Vector3 hitWorldPos, Vector3 impulseDir, float impulseStrength, bool isHeadshot)
    {
        if (!HasRagdoll) return false;
        EnsurePhysicsBuilt();
        if (bones.Count < 3) return false;

        // Bir vaqtda juda ko'p jonli ragdoll bo'lmasligi uchun eng eskisini muzlatamiz (60 FPS):
        if (LiveRagdolls.Count >= MaxSimultaneousLiveRagdolls)
        {
            HumanoidRagdollController oldest = LiveRagdolls[0];
            if (oldest != null && oldest != this)
            {
                oldest.FreezeRagdollInPlace();
            }
            else
            {
                LiveRagdolls.RemoveAt(0);
            }
        }

        flinchTimer = 0f;
        IsRagdollActive = true;
        IsSettled = false;
        ragdollElapsed = 0f;
        startDeathY = hipsBone != null ? hipsBone.position.y : (transform.position.y + 0.9f);
        floorDeathY = transform.position.y;
        if (Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit floorHit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            floorDeathY = floorHit.point.y;
        }

        if (!LiveRagdolls.Contains(this)) LiveRagdolls.Add(this);

        if (targetAnimator != null)
        {
            targetAnimator.enabled = false;
        }

        SetRagdollPhysicsState(true);

        // Realistik og'ir tana yiqilishi: yuqoriga uchib ketmasdan, o'q yo'nalishida tabiiy yerga qulaydi:
        Vector3 dir = impulseDir.sqrMagnitude > 0.001f ? impulseDir.normalized : -transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) dir.Normalize();
        else dir = -transform.forward;

        float horizVel = Mathf.Clamp(impulseStrength * 0.45f, 2.2f, 5.4f);
        Vector3 baseVel = dir * horizVel + Vector3.down * 1.4f;

        // Tana tik qotib qolmasdan o'q yo'nalishida tabiiy qulashi uchun yiqilish aylanishi (topple torque):
        Vector3 toppleAxis = Vector3.Cross(Vector3.up, dir);
        if (toppleAxis.sqrMagnitude < 0.001f) toppleAxis = transform.right;
        else toppleAxis.Normalize();

        Rigidbody hitTargetRb = isHeadshot && headRb != null ? headRb : FindClosestBoneRb(hitWorldPos);
        for (int i = 0; i < bones.Count; i++)
        {
            Rigidbody rb = bones[i].Rb;
            if (rb == null) continue;
            float factor = bones[i].IsCore ? 0.95f : 0.45f;
            rb.linearVelocity = baseVel * factor;
            if (bones[i].IsCore)
            {
                rb.angularVelocity = toppleAxis * (isHeadshot ? 6.2f : 5.0f);
            }
        }

        if (hitTargetRb != null)
        {
            hitTargetRb.linearVelocity = baseVel + dir * (isHeadshot ? 2.6f : 1.8f);
            hitTargetRb.angularVelocity = toppleAxis * (isHeadshot ? 7.2f : 5.4f);
        }

        return true;
    }

    public void FreezeRagdollInPlace()
    {
        if (!IsRagdollActive || IsSettled) return;
        IsSettled = true;
        LiveRagdolls.Remove(this);

        for (int i = 0; i < bones.Count; i++)
        {
            RagdollBone b = bones[i];
            if (b.Rb != null)
            {
                if (!b.Rb.isKinematic)
                {
                    b.Rb.linearVelocity = Vector3.zero;
                    b.Rb.angularVelocity = Vector3.zero;
                }
                b.Rb.isKinematic = true;
                b.Rb.detectCollisions = false;
            }
            if (b.Col != null)
            {
                b.Col.enabled = false;
            }
        }
    }

    public void DeactivateAndReset()
    {
        LiveRagdolls.Remove(this);
        IsRagdollActive = false;
        IsSettled = false;
        ragdollElapsed = 0f;
        flinchTimer = 0f;

        if (physicsBuilt)
        {
            SetRagdollPhysicsState(false);
            for (int i = 0; i < bones.Count; i++)
            {
                RagdollBone b = bones[i];
                if (b.Bone != null)
                {
                    b.Bone.localPosition = b.RestLocalPos;
                    b.Bone.localRotation = b.RestLocalRot;
                    b.Bone.gameObject.layer = b.OrigLayer;
                }
            }
        }

        if (targetAnimator != null)
        {
            targetAnimator.enabled = true;
        }
    }

    private void SetRagdollPhysicsState(bool active)
    {
        for (int i = 0; i < bones.Count; i++)
        {
            RagdollBone b = bones[i];
            if (b.Bone != null)
            {
                b.Bone.gameObject.layer = active ? 2 : b.OrigLayer;
            }
            if (b.Rb != null)
            {
                if (!active)
                {
                    if (!b.Rb.isKinematic)
                    {
                        b.Rb.linearVelocity = Vector3.zero;
                        b.Rb.angularVelocity = Vector3.zero;
                    }
                    b.Rb.isKinematic = true;
                    b.Rb.detectCollisions = false;
                    b.Rb.useGravity = false;
                }
                else
                {
                    b.Rb.isKinematic = false;
                    b.Rb.detectCollisions = true;
                    b.Rb.useGravity = true;
                    b.Rb.linearVelocity = Vector3.zero;
                    b.Rb.angularVelocity = Vector3.zero;
                }
            }
            if (b.Col != null)
            {
                b.Col.enabled = active;
            }
        }
    }

    private Rigidbody FindClosestBoneRb(Vector3 worldPos)
    {
        Rigidbody best = chestRb != null ? chestRb : hipsRb;
        float bestSq = float.MaxValue;
        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Bone == null || bones[i].Rb == null) continue;
            float sq = (bones[i].Bone.position - worldPos).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = bones[i].Rb;
            }
        }
        return best;
    }

    public Vector3 GetHipsWorldPos()
    {
        return hipsBone != null ? hipsBone.position : transform.position;
    }

    void FixedUpdate()
    {
        if (!IsRagdollActive || IsSettled) return;

        // Fizika portlashidan (osmonga uchib ketishdan) qat'iy himoya:
        for (int i = 0; i < bones.Count; i++)
        {
            Rigidbody rb = bones[i].Rb;
            if (rb == null || rb.isKinematic) continue;

            Vector3 v = rb.linearVelocity;
            float maxUp = bones[i].Bone != null && bones[i].Bone.position.y > startDeathY + 1.8f ? 0f : 1.6f;
            if (v.y > maxUp) v.y = maxUp;

            Vector2 hz = new Vector2(v.x, v.z);
            float hzMag = hz.magnitude;
            if (hzMag > 7.5f)
            {
                float s = 7.5f / hzMag;
                v.x *= s;
                v.z *= s;
            }
            rb.linearVelocity = v;

            Vector3 av = rb.angularVelocity;
            if (av.sqrMagnitude > 81f)
            {
                rb.angularVelocity = av.normalized * 9f;
            }
        }

        // Oyoqlar ustida tik qotib qolmasligi uchun yerga tushguncha tortishish va yiqilish yordami:
        if (ragdollElapsed < 1.35f && hipsRb != null && !hipsRb.isKinematic && hipsBone != null && hipsBone.position.y > floorDeathY + 0.36f)
        {
            hipsRb.AddForce(Vector3.down * 18f, ForceMode.Acceleration);
        }
    }

    void Update()
    {
        if (!IsRagdollActive || IsSettled) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        ragdollElapsed += dt;

        if (ragdollElapsed >= 3.60f)
        {
            FreezeRagdollInPlace();
            return;
        }

        if (ragdollElapsed >= 1.15f && hipsRb != null && hipsBone != null)
        {
            // Faqat bel yerga haqiqatan ham yaqinlashib (<= floor + 0.36m) tinchigandan keyingina muzlatamiz:
            bool droppedToGround = hipsBone.position.y <= floorDeathY + 0.36f;
            bool hipsSlow = hipsRb.linearVelocity.sqrMagnitude < 0.025f && hipsRb.angularVelocity.sqrMagnitude < 0.08f;
            bool chestSlow = chestRb == null || (chestRb.linearVelocity.sqrMagnitude < 0.03f && chestRb.angularVelocity.sqrMagnitude < 0.09f);
            if (droppedToGround && hipsSlow && chestSlow)
            {
                FreezeRagdollInPlace();
            }
        }
    }

    void LateUpdate()
    {
        if (IsRagdollActive || flinchTimer <= 0f) return;

        flinchTimer = Mathf.Max(0f, flinchTimer - Time.deltaTime);
        float u = flinchTimer / Mathf.Max(0.01f, flinchDuration);
        // Tez orqaga silkinib, silliq joyiga qaytish egri chizig'i:
        float wave = Mathf.Sin(u * Mathf.PI) * Mathf.Sqrt(u);
        float ang = flinchAngleDeg * wave;

        if (chestBone != null)
        {
            chestBone.localRotation *= Quaternion.AngleAxis(ang * (flinchWasHeadshot ? 0.45f : 0.72f), flinchLocalAxis);
        }
        else if (spineBone != null)
        {
            spineBone.localRotation *= Quaternion.AngleAxis(ang * 0.65f, flinchLocalAxis);
        }

        if (headBone != null)
        {
            headBone.localRotation *= Quaternion.AngleAxis(ang * (flinchWasHeadshot ? 1.15f : 0.48f), flinchLocalAxis);
        }
    }
}
