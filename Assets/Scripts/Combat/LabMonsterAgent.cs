using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// Bio-laboratoriya maxluqlari (BookHead / Zombi) uchun hitbox nuqtasi.
/// </summary>
public class LabMonsterHitbox : MonoBehaviour, IDamageable
{
    public LabMonsterAgent monster;
    public bool isHead;

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (monster != null)
        {
            monster.ApplyDamage(amount, isHead, hitPoint, hitNormal);
        }
    }
}

/// <summary>
/// Kislota-Mutant (AcidSpitter) otadigan zaharli yashil bio-kislota o'qi.
/// </summary>
public class AcidSpitProjectile : MonoBehaviour
{
    private Vector3 velocity;
    private float damage;
    private float life;
    private Transform ownerRoot;
    private Transform playerTarget;
    private string attackerLabel;
    private static Material cachedAcidMat;
    private static Material cachedAcidTrailMat;
    private static Material cachedSplashMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedAcidMat = null;
        cachedAcidTrailMat = null;
        cachedSplashMat = null;
    }

    public static void Spawn(Vector3 origin, Vector3 initVel, float dmg, Transform owner, Transform target, string label)
    {
        if (cachedAcidMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedAcidMat = new Material(sh) { color = new Color(0.24f, 0.96f, 0.22f) };
            cachedAcidMat.EnableKeyword("_EMISSION");
            if (cachedAcidMat.HasProperty("_EmissionColor")) cachedAcidMat.SetColor("_EmissionColor", new Color(0.32f, 1.0f, 0.22f) * 5.2f);
            if (cachedAcidMat.HasProperty("_Smoothness")) cachedAcidMat.SetFloat("_Smoothness", 0.92f);
        }

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "AcidSpitOrb";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = origin;
        go.transform.localScale = new Vector3(0.22f, 0.18f, 0.34f);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = cachedAcidMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.22f;
        tr.startWidth = 0.18f;
        tr.endWidth = 0.02f;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        if (cachedAcidTrailMat == null)
        {
            Shader spr = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            cachedAcidTrailMat = new Material(spr) { color = new Color(0.35f, 1.0f, 0.24f, 0.85f) };
        }
        tr.sharedMaterial = cachedAcidTrailMat;

        AcidSpitProjectile proj = go.AddComponent<AcidSpitProjectile>();
        proj.velocity = initVel;
        proj.damage = dmg;
        proj.life = 3.2f;
        proj.ownerRoot = owner;
        proj.playerTarget = target;
        proj.attackerLabel = label;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        life -= dt;
        if (life <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 prev = transform.position;
        velocity.y -= 9.8f * dt;
        Vector3 step = velocity * dt;
        float dist = step.magnitude;

        if (dist > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(step / dist);
            if (Physics.SphereCast(prev, 0.20f, step / dist, out RaycastHit hit, dist + 0.12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ownerRoot == null || !hit.transform.IsChildOf(ownerRoot))
                {
                    Detonate(hit.point, hit.normal);
                    return;
                }
            }
        }

        transform.position = prev + step;
        if (playerTarget != null)
        {
            Vector3 pCenter = playerTarget.position + Vector3.up * 1.15f;
            if ((transform.position - pCenter).sqrMagnitude <= 1.05f * 1.05f)
            {
                Detonate(transform.position, Vector3.up);
            }
        }
    }

    private void Detonate(Vector3 point, Vector3 normal)
    {
        AudioClip splash = TacticalAudioBank.GetAcidSplashClip();
        if (splash != null) AudioSource.PlayClipAtPoint(splash, point, 0.88f);

        if (cachedSplashMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedSplashMat = new Material(sh) { color = new Color(0.28f, 0.96f, 0.20f) };
            cachedSplashMat.EnableKeyword("_EMISSION");
            if (cachedSplashMat.HasProperty("_EmissionColor")) cachedSplashMat.SetColor("_EmissionColor", new Color(0.25f, 1.0f, 0.18f) * 3.8f);
        }

        GameObject splat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        splat.name = "AcidSplashRing";
        Destroy(splat.GetComponent<Collider>());
        splat.transform.position = point + normal * 0.05f;
        splat.transform.localScale = new Vector3(1.55f, 0.04f, 1.55f);
        Renderer sr = splat.GetComponent<Renderer>();
        if (sr != null)
        {
            sr.sharedMaterial = cachedSplashMat;
            sr.shadowCastingMode = ShadowCastingMode.Off;
        }
        Destroy(splat, 1.8f);

        if (playerTarget != null)
        {
            float d = Vector3.Distance(point, playerTarget.position + Vector3.up * 1.0f);
            if (d <= 2.4f)
            {
                float dmgScaled = damage * Mathf.Lerp(1.0f, 0.45f, d / 2.4f);
                EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
                if (drivenCar != null && !drivenCar.IsDestroyed)
                {
                    drivenCar.TakeDamage(dmgScaled * 1.15f, point, Vector3.up);
                }
                else
                {
                    ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(attackerLabel, dmgScaled, false, point);
                }
            }
        }

        Destroy(gameObject);
    }
}

/// <summary>
/// Titan-Juggernaut va Bio-Portlovchi maxluqlarning zarba to'lqini vizual halqasi.
/// </summary>
public class CreatureShockwaveRing : MonoBehaviour
{
    private float age;
    private const float Duration = 0.52f;
    private float maxScale = 9.5f;
    private Material matInstance;

    public static void Spawn(Vector3 pos, Color col, float radius = 9.0f)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "CreatureShockwaveRing";
        Destroy(ring.GetComponent<Collider>());
        ring.transform.position = pos + Vector3.up * 0.10f;
        ring.transform.localScale = new Vector3(0.8f, 0.06f, 0.8f);
        Material m = new Material(sh) { color = col };
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 5.0f);
        Renderer r = ring.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        CreatureShockwaveRing fx = ring.AddComponent<CreatureShockwaveRing>();
        fx.maxScale = radius * 1.45f;
        fx.matInstance = m;
    }

    void Update()
    {
        age += Time.deltaTime;
        float u = Mathf.Clamp01(age / Duration);
        float s = Mathf.Lerp(0.8f, maxScale, 1f - (1f - u) * (1f - u));
        transform.localScale = new Vector3(s, Mathf.Lerp(0.14f, 0.015f, u), s);
        if (age >= Duration)
        {
            if (matInstance != null) Destroy(matInstance);
            Destroy(gameObject);
        }
    }
}

/// <summary>
/// Resident Evil uslubidagi bio-laboratoriya maxluqlari (BookHead / Bio-Zombi):
/// - Stazisda Z_Idle animatsiyasi bilan turadi
/// - Shisha singanda og'ir o'kirish bilan kamera ichidan sekin oyoq bosib chiqadi
/// - Haqiqiy oyoq bosish qadam tezligiga moslangan animatsiya (animator.speed sinxron)
/// - O'q tekkanda qisqa muddatga dovdirash (stagger) va g'azablanish (enrage)
/// </summary>
public class LabMonsterAgent : MonoBehaviour
{
    /// <summary>
    /// 100% haqiqiy suyak-animatsiyali (rigged Mixamo/Humanoid) maxluq turlari:
    /// Hech qanday statik o'yinchoq modellar ishlatilmaydi — barcha turlar to'liq skelet animatsiyasi
    /// va haqiqiy ragdoll fizikasi bilan harakatlanadi!
    /// </summary>
    public enum MutantVariant
    {
        Standard,
        AcidSpitter,
        StalkerSprinter,
        TitanJuggernaut,
        BioExploder
    }

    private enum MonsterState
    {
        Dormant,
        Awakening,
        Active,
        Dead
    }

    public static readonly List<LabMonsterAgent> ActiveMonsters = new List<LabMonsterAgent>(8);
    private static readonly RaycastHit[] RayHits = new RaycastHit[12];
    private static readonly float[] SteerAngles = { 42f, 86f, 130f };
    private static readonly HumanBodyBones[] CorpseBones =
    {
        HumanBodyBones.Hips,
        HumanBodyBones.Spine,
        HumanBodyBones.Chest,
        HumanBodyBones.Head,
        HumanBodyBones.LeftUpperLeg,
        HumanBodyBones.RightUpperLeg,
        HumanBodyBones.LeftLowerLeg,
        HumanBodyBones.RightLowerLeg,
        HumanBodyBones.LeftFoot,
        HumanBodyBones.RightFoot,
        HumanBodyBones.LeftHand,
        HumanBodyBones.RightHand
    };
    private static readonly float[] CorpseBoneRadii =
    {
        0.10f, 0.10f, 0.10f, 0.12f,
        0.08f, 0.08f, 0.06f, 0.06f,
        0.05f, 0.05f, 0.05f, 0.05f
    };
    private static float nextGlobalZombieRoarTime;
    private static readonly LabMonsterAgent[] LodBestMonsters = new LabMonsterAgent[8];
    private static readonly float[] LodBestMonsterDistSq = new float[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticTimers()
    {
        ActiveMonsters.Clear();
        nextGlobalZombieRoarTime = 0f;
        for (int i = 0; i < LodBestMonsters.Length; i++)
        {
            LodBestMonsters[i] = null;
            LodBestMonsterDistSq[i] = float.MaxValue;
        }
    }

    public string MonsterName { get; private set; } = "TAJRIBA-01";
    public MutantVariant Variant { get; private set; } = MutantVariant.Standard;
    public bool IsSpecialVariant => Variant != MutantVariant.Standard;
    public float MaxHealth { get; private set; } = 200f;
    public float CurrentHealth { get; private set; } = 200f;
    public bool IsAwake => state == MonsterState.Awakening || state == MonsterState.Active;
    public bool IsDead => state == MonsterState.Dead;
    public bool IsCorpseSettled => IsDead && corpseFrozen && !deathLaunchActive && (ragdollController == null || !ragdollController.IsRagdollActive || ragdollController.IsSettled);

    private CharacterController controller;
    private Animator animator;
    private Transform visualRoot;
    private Transform playerTarget;
    private CharacterController playerControllerRef;
    private AudioSource spatialAudio;
    private CapsuleCollider bodyCollider;
    private SphereCollider headCollider;

    private MonsterState state = MonsterState.Dormant;
    private Vector3 breakoutDir = Vector3.forward;
    private Vector3 moveVel;
    private float verticalVel;
    private float dormantYaw;
    private float dormantTimer;
    private float awakenTimer;

    private string walkStateName = "Z_Walk_InPlace";
    private float walkSpeed = 1.25f;
    private float enragedRunSpeed = 2.35f;
    private float meleeDamage = 28f;
    private float enrageTimer;
    private float staggerTimer;
    private float gaitPhase;
    private float smoothHorizSpeed;
    private float meleeCooldown;
    private float attackAnimTimer;
    private float meleeHitDelayTimer;
    private bool pendingMeleeHit;
    private float roarTimer;
    private float stepDistance;
    private int stepVariant;
    private float sideSign = 1f;
    private string currentAnimState = string.Empty;
    private Renderer[] cachedRenderers;
    private bool zoneStreamingCulled;
    private float nextVehicleHitTime;
    private float vehicleLaunchTimer;
    private bool deathLaunchActive;
    private bool deathLanded;
    private float deathSettleTimer;
    private float deathElapsed;
    private float lastHitVoiceTime = -99f;
    private Vector3 visualBaseLocalPos;
    private float corpseLiftY;
    private Vector3 deathLaunchVel;
    private Quaternion deathTargetRot;
    private float deathFloorY;
    private Vector3 cachedSteerDir = Vector3.forward;
    private float steerRefreshTimer;
    private bool currentCastShadows = true;
    private bool corpseFrozen;
    public float AggroRange = 54f;

    private bool alwaysHuntPlayer;
    private bool isSavageBeast;
    private bool glassCrackedThrash;
    private float savageMorphTimer;
    private Vector3 baseVisualScale = Vector3.one;
    private Light frenzyEyeGlow;
    private Vector3 homeSpawnPos;
    private Vector3 prowlTargetPos;
    private float prowlRetargetTimer;
    private float lungeTimer;
    private float lungeCooldown;
    private Vector3 lungeDir = Vector3.forward;
    private float specialAbilityCooldown;
    private bool pendingAcidSpit;
    private bool pendingGroundSlam;
    private Vector3 pendingSpitDir = Vector3.forward;
    private Light variantGlowLight;
    private float visualHeightMeters = 1.85f;

    private HumanoidRagdollController ragdollController;
    private Vector3 lastHitWorldPos;
    private Vector3 lastHitDir = Vector3.back;
    private bool lastHitWasHeadshot;
    private float lastKillImpulse = 6.2f;
    private NavMeshPath navPath;
    private float navNextQueryTime;
    private Vector3 cachedNavDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveMonsters.Clear();
    }

    void OnEnable()
    {
        if (!ActiveMonsters.Contains(this))
        {
            ActiveMonsters.Add(this);
        }
    }

    void OnDisable()
    {
        ActiveMonsters.Remove(this);
    }

    public void Initialize(
        string name,
        string prefabResourcePath,
        Vector3 spawnPos,
        float yaw,
        Vector3 breakoutStepDir,
        float maxHp,
        float speed,
        float damage,
        Transform target,
        string avatarResourcePath = null,
        string walkAnimState = "Z_Walk_InPlace",
        float walkSpeedVal = 1.25f,
        float runSpeedVal = 2.35f)
    {
        MonsterName = name;
        MaxHealth = Mathf.Max(40f, maxHp);
        CurrentHealth = MaxHealth;
        walkStateName = string.IsNullOrEmpty(walkAnimState) ? "Z_Walk_InPlace" : walkAnimState;
        walkSpeed = Mathf.Clamp(walkSpeedVal > 0.1f ? walkSpeedVal * 1.45f : 1.85f, 1.65f, 2.35f);
        enragedRunSpeed = Mathf.Clamp(runSpeedVal > 0.1f ? runSpeedVal * 1.95f : 4.65f, 4.35f, 5.15f);
        AggroRange = Mathf.Max(AggroRange, 44f);
        meleeDamage = Mathf.Max(8f, damage);
        playerTarget = target;
        playerControllerRef = target != null ? target.GetComponent<CharacterController>() : null;
        dormantYaw = yaw;
        sideSign = Random.value < 0.5f ? -1f : 1f;
        state = MonsterState.Dormant;
        enrageTimer = 0f;
        staggerTimer = 0f;
        gaitPhase = 0f;
        smoothHorizSpeed = 0f;
        steerRefreshTimer = Random.Range(0f, 0.14f);
        corpseFrozen = false;
        currentCastShadows = true;
        homeSpawnPos = spawnPos;
        prowlTargetPos = spawnPos;
        prowlRetargetTimer = Random.Range(0.4f, 1.6f);
        alwaysHuntPlayer = false;
        isSavageBeast = false;
        glassCrackedThrash = false;
        savageMorphTimer = 0f;
        lungeTimer = 0f;
        lungeCooldown = Random.Range(0.8f, 1.8f);

        Vector3 flatStep = new Vector3(breakoutStepDir.x, 0f, breakoutStepDir.z);
        if (flatStep.sqrMagnitude < 0.001f) flatStep = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        breakoutDir = flatStep.normalized;

        gameObject.layer = 2; // Ignore Raycast: o'qlar avval shisha yoki hitboxga tegsin

        transform.position = spawnPos;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        controller = gameObject.AddComponent<CharacterController>();
        controller.radius = 0.42f;
        controller.height = 1.85f;
        controller.center = new Vector3(0f, 0.925f, 0f);
        controller.stepOffset = 0.35f;
        controller.slopeLimit = 45f;
        controller.skinWidth = 0.04f;
        controller.enabled = false;

        float desiredHeight = 1.85f;
        visualHeightMeters = desiredHeight;
        Variant = MutantVariant.Standard;
        specialAbilityCooldown = Random.Range(1.2f, 2.4f);
        pendingAcidSpit = false;
        pendingGroundSlam = false;
        BuildVisual(prefabResourcePath, avatarResourcePath, desiredHeight);
        baseVisualScale = visualRoot != null ? visualRoot.localScale : Vector3.one;
        BuildHitboxes(desiredHeight);
        SetHitboxesActive(false);

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 1.0f;
        spatialAudio.minDistance = 2.8f;
        spatialAudio.maxDistance = 22.0f;
        spatialAudio.rolloffMode = AudioRolloffMode.Linear;
        spatialAudio.dopplerLevel = 0f;

        if (animator != null)
        {
            animator.speed = 0.65f;
            PlayAnimState("Z_Idle", 0.05f);
        }
    }

    private void BuildVisual(string prefabResourcePath, string avatarResourcePath, float desiredHeight)
    {
        GameObject prefab = Resources.Load<GameObject>(prefabResourcePath);
        if (prefab != null)
        {
            GameObject visual = Instantiate(prefab, transform);
            visual.name = "MonsterVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visualRoot = visual.transform;

            Collider[] cols = visual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

            Renderer[] rends = visual.GetComponentsInChildren<Renderer>(true);
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasBounds)
                {
                    combined = rends[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(rends[i].bounds);
                }
            }

            if (hasBounds && combined.size.y > 0.1f)
            {
                float scale = Mathf.Clamp(desiredHeight / combined.size.y, 0.25f, 4.0f);
                visual.transform.localScale = Vector3.one * scale;

                Bounds scaled = new Bounds(Vector3.zero, Vector3.zero);
                bool hasScaled = false;
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] == null) continue;
                    if (!hasScaled) { scaled = rends[i].bounds; hasScaled = true; }
                    else scaled.Encapsulate(rends[i].bounds);
                }

                if (hasScaled)
                {
                    Vector3 offset = new Vector3(
                        transform.position.x - scaled.center.x,
                        transform.position.y - scaled.min.y,
                        transform.position.z - scaled.center.z);
                    visual.transform.position += offset;
                }
            }

            animator = visual.GetComponentInChildren<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();

            if (animator.avatar == null && !string.IsNullOrEmpty(avatarResourcePath))
            {
                Avatar av = Resources.Load<Avatar>(avatarResourcePath);
                if (av == null)
                {
                    Avatar[] allAvatars = Resources.LoadAll<Avatar>(avatarResourcePath);
                    for (int i = 0; i < allAvatars.Length; i++)
                    {
                        if (allAvatars[i] != null && allAvatars[i].isValid)
                        {
                            av = allAvatars[i];
                            break;
                        }
                    }
                }
                if (av != null)
                {
                    animator.avatar = av;
                }
            }

            RuntimeAnimatorController zombieCtrl = Resources.Load<RuntimeAnimatorController>("Monsters/Zombie/Animations/Zombie");
            if (zombieCtrl != null)
            {
                animator.runtimeAnimatorController = zombieCtrl;
            }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.Rebind();
            animator.Update(0f);
        }
        else
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "MonsterFallbackBody";
            fallback.transform.SetParent(transform, false);
            fallback.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            Destroy(fallback.GetComponent<Collider>());
            visualRoot = fallback.transform;
        }
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null) continue;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.quality = SkinQuality.Auto;
                    smr.skinnedMotionVectors = false;
                }
            }
        }
        if (visualRoot != null) visualBaseLocalPos = visualRoot.localPosition;
        corpseLiftY = 0f;
        if (animator != null)
        {
            ragdollController = gameObject.AddComponent<HumanoidRagdollController>();
            ragdollController.Initialize(animator, playerTarget, MaxHealth >= 350f ? 115f : 72f);
        }
    }

    public void SetShadowLod(bool castShadows)
    {
        bool want = castShadows && state != MonsterState.Dead;
        if (want == currentCastShadows) return;
        currentCastShadows = want;

        if (cachedRenderers == null) return;
        ShadowCastingMode mode = want ? ShadowCastingMode.On : ShadowCastingMode.Off;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null) cachedRenderers[i].shadowCastingMode = mode;
        }
    }

    public static void ApplyCrowdShadowLod(
        List<LabMonsterAgent> listA,
        List<LabMonsterAgent> listB,
        Vector3 refPos,
        float shadowDist,
        float bossShadowDist,
        int maxShadows)
    {
        int cap = Mathf.Clamp(maxShadows, 1, LodBestMonsters.Length);
        float shadowSq = shadowDist * shadowDist;
        float bossSq = bossShadowDist * bossShadowDist;
        int found = 0;

        CollectClosestShadowMonsters(listA, refPos, shadowSq, bossSq, cap, ref found);
        CollectClosestShadowMonsters(listB, refPos, shadowSq, bossSq, cap, ref found);

        ApplyShadowSelection(listA, found);
        ApplyShadowSelection(listB, found);

        for (int i = 0; i < found; i++)
        {
            LodBestMonsters[i] = null;
        }
    }

    private static void CollectClosestShadowMonsters(
        List<LabMonsterAgent> list,
        Vector3 refPos,
        float shadowSq,
        float bossSq,
        int cap,
        ref int found)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            LabMonsterAgent m = list[i];
            if (m == null || m.zoneStreamingCulled || m.IsDead) continue;

            Vector3 p = m.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            float dSq = dx * dx + dz * dz;
            float maxSq = m.MaxHealth >= 300f ? bossSq : shadowSq;
            if (dSq > maxSq) continue;

            if (found >= cap && dSq >= LodBestMonsterDistSq[cap - 1]) continue;

            int pos = found < cap ? found++ : cap - 1;
            while (pos > 0 && LodBestMonsterDistSq[pos - 1] > dSq)
            {
                LodBestMonsterDistSq[pos] = LodBestMonsterDistSq[pos - 1];
                LodBestMonsters[pos] = LodBestMonsters[pos - 1];
                pos--;
            }
            LodBestMonsterDistSq[pos] = dSq;
            LodBestMonsters[pos] = m;
        }
    }

    private static void ApplyShadowSelection(List<LabMonsterAgent> list, int found)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            LabMonsterAgent m = list[i];
            if (m == null) continue;
            bool selected = false;
            if (!m.zoneStreamingCulled && !m.IsDead)
            {
                for (int r = 0; r < found; r++)
                {
                    if (LodBestMonsters[r] == m)
                    {
                        selected = true;
                        break;
                    }
                }
            }
            m.SetShadowLod(selected);
        }
    }

    public void SetZoneStreamingActive(bool active)
    {
        bool shouldCull = !active;
        if (zoneStreamingCulled == shouldCull) return;
        zoneStreamingCulled = shouldCull;

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = active;
            }
        }
        if (animator != null) animator.enabled = active && !corpseFrozen && (ragdollController == null || !ragdollController.IsRagdollActive);
        if (!active && IsDead && IsCorpseSettled && ragdollController != null && ragdollController.IsRagdollActive)
        {
            ragdollController.FreezeRagdollInPlace();
        }
        bool activeLive = active && (state == MonsterState.Awakening || state == MonsterState.Active);
        if (controller != null)
        {
            controller.enabled = activeLive;
        }
        SetHitboxesActive(activeLive);
        if (activeLive)
        {
            IgnoreOwnHitboxCollisions();
        }
    }

    private void BuildHitboxes(float height)
    {
        GameObject bodyObj = new GameObject("MonsterBodyHitbox");
        bodyObj.layer = 0;
        bodyObj.transform.SetParent(transform, false);
        bodyCollider = bodyObj.AddComponent<CapsuleCollider>();
        bodyCollider.radius = 0.40f;
        bodyCollider.height = Mathf.Max(1.2f, height - 0.35f);
        bodyCollider.center = new Vector3(0f, bodyCollider.height * 0.5f, 0f);
        LabMonsterHitbox bodyHit = bodyObj.AddComponent<LabMonsterHitbox>();
        bodyHit.monster = this;
        bodyHit.isHead = false;

        GameObject headObj = new GameObject("MonsterHeadHitbox");
        headObj.layer = 0;
        headObj.transform.SetParent(transform, false);
        headCollider = headObj.AddComponent<SphereCollider>();
        headCollider.radius = 0.25f;
        headCollider.center = new Vector3(0f, height - 0.22f, 0f);
        LabMonsterHitbox headHit = headObj.AddComponent<LabMonsterHitbox>();
        headHit.monster = this;
        headHit.isHead = true;

        IgnoreOwnHitboxCollisions();
    }

    private void IgnoreOwnHitboxCollisions()
    {
        bool bodyReady = bodyCollider != null && bodyCollider.enabled;
        bool headReady = headCollider != null && headCollider.enabled;

        if (controller != null && controller.enabled)
        {
            if (bodyReady) Physics.IgnoreCollision(controller, bodyCollider, true);
            if (headReady) Physics.IgnoreCollision(controller, headCollider, true);
        }

        if (playerControllerRef != null && playerControllerRef.enabled)
        {
            if (bodyReady) Physics.IgnoreCollision(playerControllerRef, bodyCollider, true);
            if (headReady) Physics.IgnoreCollision(playerControllerRef, headCollider, true);
        }
    }

    private void SetHitboxesActive(bool active)
    {
        if (bodyCollider != null) bodyCollider.enabled = active;
        if (headCollider != null) headCollider.enabled = active;
    }

    public void StartRoamActive()
    {
        if (state == MonsterState.Dead) return;
        state = MonsterState.Active;
        roarTimer = Random.Range(0.8f, 3.5f);
        verticalVel = -1f;
        if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        SetHitboxesActive(true);
        if (controller != null)
        {
            controller.enabled = true;
            IgnoreOwnHitboxCollisions();
        }
    }

    /// <summary>
    /// Haqiqiy skeletli maxluqni maxsus jangovar mutant turiga o'tkazadi
    /// (AcidSpitter, StalkerSprinter, TitanJuggernaut, BioExploder) — 100% real suyak animatsiyasi saqlanadi!
    /// </summary>
    public void ConfigureMutantVariant(MutantVariant variant)
    {
        Variant = variant;
        if (variant == MutantVariant.Standard) return;

        Color tintColor = Color.white;
        Color emissiveColor = Color.black;
        Color lightColor = Color.clear;
        float lightRange = 0f;
        float scaleMul = 1.0f;

        switch (variant)
        {
            case MutantVariant.AcidSpitter:
                tintColor = new Color(0.56f, 0.88f, 0.52f);
                emissiveColor = new Color(0.14f, 0.72f, 0.14f) * 0.55f;
                lightColor = new Color(0.28f, 1.0f, 0.24f);
                lightRange = 4.2f;
                scaleMul = 1.04f;
                walkSpeed = 2.0f;
                enragedRunSpeed = 4.6f;
                meleeDamage = Mathf.Max(meleeDamage, 20f);
                specialAbilityCooldown = Random.Range(1.4f, 2.5f);
                break;

            case MutantVariant.StalkerSprinter:
                tintColor = new Color(0.34f, 0.30f, 0.36f);
                emissiveColor = new Color(0.55f, 0.08f, 0.08f) * 0.40f;
                lightColor = new Color(1.0f, 0.18f, 0.14f);
                lightRange = 3.2f;
                scaleMul = 0.98f;
                walkSpeed = 2.35f;
                enragedRunSpeed = 5.65f;
                meleeDamage = Mathf.Max(meleeDamage, 24f);
                lungeCooldown = 0.8f;
                break;

            case MutantVariant.TitanJuggernaut:
                // Katta gigant zombilar olib tashlangan — faqat normal odam bo'yidagi elita mutant:
                tintColor = new Color(0.76f, 0.42f, 0.38f);
                emissiveColor = new Color(0.65f, 0.14f, 0.06f) * 0.35f;
                lightColor = new Color(1.0f, 0.32f, 0.12f);
                lightRange = 4.2f;
                scaleMul = 1.0f;
                walkSpeed = 2.0f;
                enragedRunSpeed = 4.45f;
                meleeDamage = Mathf.Max(meleeDamage, 30f);
                specialAbilityCooldown = Random.Range(2.2f, 3.4f);
                break;

            case MutantVariant.BioExploder:
                tintColor = new Color(0.95f, 0.52f, 0.26f);
                emissiveColor = new Color(1.0f, 0.34f, 0.06f) * 0.72f;
                lightColor = new Color(1.0f, 0.42f, 0.10f);
                lightRange = 5.0f;
                scaleMul = 1.08f;
                walkSpeed = 2.15f;
                enragedRunSpeed = 5.05f;
                meleeDamage = Mathf.Max(meleeDamage, 26f);
                break;
        }

        if (visualRoot != null && !Mathf.Approximately(scaleMul, 1.0f))
        {
            visualRoot.localScale *= scaleMul;
            baseVisualScale = visualRoot.localScale;
            visualHeightMeters *= scaleMul;
            if (controller != null)
            {
                controller.radius = Mathf.Clamp(0.42f * scaleMul, 0.40f, 0.62f);
                controller.height = Mathf.Clamp(1.85f * scaleMul, 1.80f, 2.55f);
                controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
            }
            if (bodyCollider != null)
            {
                bodyCollider.radius = 0.40f * scaleMul;
                bodyCollider.height = Mathf.Max(1.2f, visualHeightMeters - 0.38f);
                bodyCollider.center = new Vector3(0f, bodyCollider.height * 0.5f, 0f);
            }
            if (headCollider != null)
            {
                headCollider.radius = 0.25f * scaleMul;
                headCollider.center = new Vector3(0f, visualHeightMeters - 0.24f, 0f);
            }
        }

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null) continue;
                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color cur = mat.GetColor("_BaseColor");
                        mat.SetColor("_BaseColor", new Color(cur.r * tintColor.r, cur.g * tintColor.g, cur.b * tintColor.b, cur.a));
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        Color cur = mat.color;
                        mat.color = new Color(cur.r * tintColor.r, cur.g * tintColor.g, cur.b * tintColor.b, cur.a);
                    }
                    if (emissiveColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", emissiveColor);
                    }
                }
            }
        }

        if (lightRange > 0.1f)
        {
            GameObject lgObj = new GameObject("VariantGlow");
            lgObj.transform.SetParent(transform, false);
            lgObj.transform.localPosition = new Vector3(0f, visualHeightMeters * 0.78f, 0.22f);
            variantGlowLight = lgObj.AddComponent<Light>();
            variantGlowLight.type = LightType.Point;
            variantGlowLight.color = lightColor;
            variantGlowLight.range = lightRange;
            variantGlowLight.intensity = variant == MutantVariant.TitanJuggernaut ? 6.2f : 4.2f;
            variantGlowLight.shadows = LightShadows.None;
        }
    }

    public void NotifyGlassCracked()
    {
        if (state != MonsterState.Dormant) return;
        glassCrackedThrash = true;
        if (animator != null)
        {
            animator.speed = 1.45f;
        }
        if (spatialAudio != null && CanPlayerHearMonster(38f, 10f, false))
        {
            spatialAudio.pitch = Random.Range(0.84f, 0.98f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterHitClip(), 0.72f);
        }
    }

    public void AwakenFromChamber()
    {
        if (state != MonsterState.Dormant) return;

        if (zoneStreamingCulled)
        {
            SetZoneStreamingActive(true);
        }

        glassCrackedThrash = false;
        alwaysHuntPlayer = true;
        isSavageBeast = true;
        savageMorphTimer = 0f;
        enrageTimer = 999f;
        AggroRange = Mathf.Max(AggroRange, 160f);
        enragedRunSpeed = Mathf.Clamp(enragedRunSpeed * 1.14f, 5.0f, 5.75f);
        meleeDamage *= 1.15f;

        state = MonsterState.Awakening;
        awakenTimer = 0f;
        roarTimer = Random.Range(2.4f, 4.2f);
        verticalVel = -1f;
        lungeCooldown = 0.65f;

        if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        SetHitboxesActive(true);
        if (controller != null)
        {
            controller.enabled = true;
            IgnoreOwnHitboxCollisions();
        }

        EnsureSavageAuraLight();

        if (animator != null)
        {
            animator.speed = 1.45f;
            PlayAnimState("Z_Run_InPlace", 0.05f);
        }

        if (spatialAudio != null && CanPlayerHearMonster(46f, 12f, false))
        {
            nextGlobalZombieRoarTime = Time.time + 0.9f;
            spatialAudio.pitch = Random.Range(0.82f, 0.96f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterRoarClip(), 0.78f);
        }

        AlertNearbyPack(26f, 14f);
    }

    private void EnsureSavageAuraLight()
    {
        if (frenzyEyeGlow == null)
        {
            GameObject glowObj = new GameObject("SavageFrenzyGlow");
            glowObj.transform.SetParent(transform, false);
            glowObj.transform.localPosition = new Vector3(0f, 1.55f, 0.25f);
            frenzyEyeGlow = glowObj.AddComponent<Light>();
            frenzyEyeGlow.type = LightType.Point;
            frenzyEyeGlow.color = new Color(1.0f, 0.14f, 0.08f);
            frenzyEyeGlow.range = 3.4f;
            frenzyEyeGlow.intensity = 5.5f;
            frenzyEyeGlow.shadows = LightShadows.None;
        }
        frenzyEyeGlow.enabled = true;
    }

    private void AlertNearbyPack(float radius, float duration)
    {
        float radSq = radius * radius;
        Vector3 pos = transform.position;
        for (int i = 0; i < ActiveMonsters.Count; i++)
        {
            LabMonsterAgent other = ActiveMonsters[i];
            if (other == null || other == this || other.state != MonsterState.Active) continue;
            Vector3 d = other.transform.position - pos;
            if (d.sqrMagnitude <= radSq)
            {
                other.enrageTimer = Mathf.Max(other.enrageTimer, duration);
            }
        }
    }

    public void ApplyVehicleImpact(Vector3 carPos, Vector3 carVelocity, bool isHeavyTruck)
    {
        if (state == MonsterState.Dead || Time.time < nextVehicleHitTime) return;
        float spd = new Vector3(carVelocity.x, 0f, carVelocity.z).magnitude;
        if (spd < 1.6f) return;

        nextVehicleHitTime = Time.time + 0.28f;
        if (state == MonsterState.Dormant) AwakenFromChamber();

        Vector3 pushOut = transform.position - carPos;
        pushOut.y = 0f;
        pushOut = pushOut.sqrMagnitude > 0.01f ? pushOut.normalized : Vector3.forward;
        Vector3 velDir = new Vector3(carVelocity.x, 0f, carVelocity.z).normalized;
        Vector3 launchDir = (velDir * 0.72f + pushOut * 0.52f).normalized;

        float massMul = isHeavyTruck ? 1.65f : 1.0f;
        float dmg = Mathf.Clamp((spd - 1.2f) * 15f * massMul, 18f, 360f);

        float horizLaunch = Mathf.Clamp(spd * (isHeavyTruck ? 1.15f : 1.02f), 6.5f, 22f);
        float upLaunch = Mathf.Clamp(spd * (isHeavyTruck ? 0.42f : 0.48f), 2.8f, 6.8f);

        enrageTimer = 4.0f;
        staggerTimer = 0.85f;
        vehicleLaunchTimer = 0.85f;
        moveVel = launchDir * horizLaunch;
        verticalVel = upLaunch;

        Vector3 hitPt = transform.position + Vector3.up * 1.1f;
        lastKillImpulse = Mathf.Clamp(horizLaunch, 8.5f, 16.5f);
        lastHitDir = launchDir;
        ApplyDamage(dmg, dmg >= 140f, hitPt, -launchDir);

        if (state == MonsterState.Dead && (ragdollController == null || !ragdollController.IsRagdollActive))
        {
            deathLaunchActive = true;
            deathLanded = false;
            deathElapsed = 0f;
            deathSettleTimer = 3.0f;
            deathLaunchVel = launchDir * horizLaunch + Vector3.up * upLaunch;
            deathFloorY = SampleDeathGroundY(transform.position);
            deathTargetRot = Quaternion.LookRotation(-launchDir, Vector3.up);
        }
    }

    public void ApplyDamage(float amount, bool isHeadshot, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (state == MonsterState.Dead || amount <= 0f) return;

        lastHitWorldPos = hitPoint.sqrMagnitude > 0.001f ? hitPoint : (transform.position + Vector3.up * 1.1f);
        Vector3 impactDir = hitNormal.sqrMagnitude > 0.001f ? -hitNormal : (playerTarget != null ? (transform.position - playerTarget.position) : -transform.forward);
        impactDir.y = 0f;
        lastHitDir = impactDir.sqrMagnitude > 0.001f ? impactDir.normalized : -transform.forward;
        lastHitWasHeadshot = isHeadshot;
        if (vehicleLaunchTimer <= 0f)
        {
            lastKillImpulse = Mathf.Clamp(4.8f + amount * 0.055f + (isHeadshot ? 2.2f : 0f), 5.0f, 13.5f);
        }

        if (state == MonsterState.Dormant)
        {
            AwakenFromChamber();
        }

        enrageTimer = Mathf.Max(enrageTimer, 10.0f);
        staggerTimer = isHeadshot ? 0.22f : 0.12f;
        AlertNearbyPack(22f, 12f);

        float finalDmg = isHeadshot ? amount * 1.8f : amount;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDmg);
        bool killed = CurrentHealth <= 0f;

        BallisticPool.GetOrCreate().SpawnBloodImpact(hitPoint, hitNormal, isHeadshot || killed, true);
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(isHeadshot, killed);

        if (killed)
        {
            Die();
            return;
        }

        ragdollController?.TriggerHitFlinch(lastHitDir, isHeadshot);

        if (Time.time - lastHitVoiceTime >= 0.18f)
        {
            bool inHeli = FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying;
            if (CanPlayerHearMonster(inHeli ? 48f : 24f, inHeli ? 35f : 4.2f, false))
            {
                lastHitVoiceTime = Time.time;
                spatialAudio.pitch = Random.Range(0.90f, 1.08f);
                spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterHitClip(), 0.56f);
            }
        }
    }

    private void Die()
    {
        state = MonsterState.Dead;
        corpseFrozen = false;
        SetShadowLod(false);
        if (frenzyEyeGlow != null) frenzyEyeGlow.enabled = false;
        if (variantGlowLight != null) variantGlowLight.enabled = false;
        pendingMeleeHit = false;
        pendingAcidSpit = false;
        pendingGroundSlam = false;
        moveVel = Vector3.zero;
        deathSettleTimer = 3.0f;
        deathElapsed = 0f;
        corpseLiftY = 0f;
        deathFloorY = SampleDeathGroundY(transform.position);
        SetHitboxesActive(false);
        if (controller != null) controller.enabled = false;

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
        }

        bool ragdollActivated = ragdollController != null &&
            ragdollController.ActivateRagdoll(lastHitWorldPos, lastHitDir, lastKillImpulse, lastHitWasHeadshot);

        if (!ragdollActivated && animator != null)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;
            animator.speed = 1.0f;
            PlayAnimState("Z_FallingBack", 0.08f);
        }

        bool inHeliDeath = FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying;
        if (CanPlayerHearMonster(inHeliDeath ? 48f : 32f, inHeliDeath ? 35f : 6.0f, false))
        {
            spatialAudio.pitch = Variant == MutantVariant.TitanJuggernaut ? Random.Range(0.72f, 0.84f) : Random.Range(0.90f, 1.02f);
            AudioClip deathClip = Variant == MutantVariant.TitanJuggernaut
                ? (TacticalAudioBank.GetTitanRoarClip() ?? TacticalAudioBank.GetMonsterDeathClip())
                : TacticalAudioBank.GetMonsterDeathClip();
            if (deathClip != null) spatialAudio.PlayOneShot(deathClip, 0.78f);
        }

        if (Variant == MutantVariant.BioExploder)
        {
            Vector3 blastPos = transform.position + Vector3.up * 1.15f;
            TacticalVfxBank.SpawnDroneExplosion(blastPos, 1.85f);
            CreatureShockwaveRing.Spawn(transform.position, new Color(1.0f, 0.42f, 0.10f), 6.5f);
            AudioClip expClip = TacticalAudioBank.GetRocketExplodeClip();
            if (expClip != null) AudioSource.PlayClipAtPoint(expClip, blastPos, 0.92f);
            if (playerTarget != null)
            {
                float d = Vector3.Distance(blastPos, playerTarget.position + Vector3.up * 1.0f);
                if (d <= 6.2f)
                {
                    PlayerCameraRig.AddCameraShake(Mathf.Lerp(0.85f, 0.25f, d / 6.2f));
                    float dmg = Mathf.Lerp(42f, 14f, d / 6.2f);
                    EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
                    if (drivenCar != null && !drivenCar.IsDestroyed)
                    {
                        drivenCar.TakeDamage(dmg * 1.4f, blastPos, Vector3.up);
                    }
                    else
                    {
                        ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(MonsterName, dmg, false, blastPos);
                    }
                }
            }
        }

        BallisticPool.GetOrCreate().SpawnFloorBloodPool(
            new Vector3(transform.position.x, deathFloorY + 0.045f, transform.position.z),
            Variant == MutantVariant.TitanJuggernaut ? 1.45f : 0.95f);
    }

    void Update()
    {
        if (zoneStreamingCulled) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (state == MonsterState.Dead)
        {
            deathElapsed += dt;
            if (ragdollController != null && ragdollController.IsRagdollActive)
            {
                if (ragdollController.IsSettled) corpseFrozen = true;
                return;
            }
            if (!corpseFrozen) UpdateDeadState(dt);
            return;
        }

        if (ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsPaused) return;

        if (state == MonsterState.Dormant)
        {
            dormantTimer += dt;
            float swayYaw = glassCrackedThrash
                ? dormantYaw + Mathf.Sin(dormantTimer * 18f) * 22f
                : dormantYaw + Mathf.Sin(dormantTimer * 1.15f) * 5.0f;
            transform.rotation = Quaternion.Euler(0f, swayYaw, 0f);
            return;
        }

        if (state == MonsterState.Awakening)
        {
            UpdateAwakeningStepOut(dt);
            return;
        }

        UpdateActiveChaseAndAttack(dt);
    }

    private void UpdateAwakeningStepOut(float dt)
    {
        awakenTimer += dt;
        UpdateSavageMorphVisual(dt);

        Quaternion targetRot = Quaternion.LookRotation(breakoutDir);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 12f);

        gaitPhase += dt * 9.0f;
        Vector3 desiredVel = breakoutDir * (enragedRunSpeed * 1.12f);
        PlayAnimState("Z_Run_InPlace", 0.06f);

        float actualSpeed = MoveWithController(desiredVel, dt);
        smoothHorizSpeed = Mathf.Lerp(smoothHorizSpeed, actualSpeed, Mathf.Min(1f, dt * 12f));
        UpdateFootsteps(actualSpeed * dt);

        if (animator != null)
        {
            animator.speed = 1.45f;
        }

        if (awakenTimer >= 0.42f)
        {
            state = MonsterState.Active;
        }
    }

    private void UpdateSavageMorphVisual(float dt)
    {
        if (!isSavageBeast || visualRoot == null) return;
        if (savageMorphTimer < 0.35f)
        {
            savageMorphTimer = Mathf.Min(0.35f, savageMorphTimer + dt);
            float t = savageMorphTimer / 0.35f;
            visualRoot.localScale = Vector3.Lerp(baseVisualScale, baseVisualScale * 1.10f, t);
        }
        if (frenzyEyeGlow != null && frenzyEyeGlow.enabled)
        {
            frenzyEyeGlow.intensity = 4.2f + 2.2f * Mathf.Abs(Mathf.Sin(Time.time * 7.5f));
        }
    }

    private void UpdateActiveChaseAndAttack(float dt)
    {
        UpdateSavageMorphVisual(dt);
        if (meleeCooldown > 0f) meleeCooldown -= dt;
        if (attackAnimTimer > 0f) attackAnimTimer -= dt;
        if (enrageTimer > 0f) enrageTimer -= dt;
        if (staggerTimer > 0f) staggerTimer -= dt;
        if (lungeTimer > 0f) lungeTimer -= dt;
        if (lungeCooldown > 0f) lungeCooldown -= dt;
        if (specialAbilityCooldown > 0f) specialAbilityCooldown -= dt;

        if (variantGlowLight != null && variantGlowLight.enabled && Variant == MutantVariant.BioExploder)
        {
            variantGlowLight.intensity = 3.5f + 2.8f * Mathf.Abs(Mathf.Sin(Time.time * 6.5f));
        }

        if (pendingMeleeHit)
        {
            meleeHitDelayTimer -= dt;
            if (meleeHitDelayTimer <= 0f)
            {
                pendingMeleeHit = false;
                if (pendingAcidSpit)
                {
                    pendingAcidSpit = false;
                    ExecuteAcidSpitShot();
                }
                else if (pendingGroundSlam)
                {
                    pendingGroundSlam = false;
                    ExecuteTitanGroundSlam();
                }
                else
                {
                    ExecuteMeleeDamage();
                }
            }
        }

        bool playerAlive = playerTarget != null && (ArenaMatchManager.Instance == null || !ArenaMatchManager.Instance.IsLocalDead);
        Vector3 desiredVel = Vector3.zero;
        bool inAttackAnim = attackAnimTimer > 0f;
        bool isEnraged = false;

        if (playerAlive)
        {
            Vector3 toPlayer = playerTarget.position - transform.position;
            float vertDist = Mathf.Abs(toPlayer.y);
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dirToPlayer = dist > 0.05f ? (toPlayer / dist) : transform.forward;
            bool inAirborneCraft = FlyableHelicopterController.ActiveFlyingInstance != null &&
                                   FlyableHelicopterController.ActiveFlyingInstance.IsFlying &&
                                   vertDist > 2.25f;

            bool shouldChase = alwaysHuntPlayer || dist <= AggroRange || enrageTimer > 0f;

            if (shouldChase)
            {
                roarTimer -= dt;
                if (roarTimer <= 0f)
                {
                    roarTimer = isSavageBeast ? Random.Range(3.2f, 5.2f) : Random.Range(4.4f, 7.2f);
                    if (CanPlayerHearMonster(22f, 5.0f, !alwaysHuntPlayer) && Time.time >= nextGlobalZombieRoarTime)
                    {
                        nextGlobalZombieRoarTime = Time.time + 1.8f;
                        spatialAudio.pitch = Random.Range(0.84f, 1.04f);
                        spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterRoarClip(), isSavageBeast ? 0.62f : 0.50f);
                    }
                }
            }

            if (!shouldChase && !inAttackAnim)
            {
                // Uzoqda bo'lsa ham o'z hududida och maxluqdek tinmay aylanib ov qidiradi (Z_Idle da qotib turmaydi):
                prowlRetargetTimer -= dt;
                Vector3 toProwl = prowlTargetPos - transform.position;
                toProwl.y = 0f;
                if (prowlRetargetTimer <= 0f || toProwl.sqrMagnitude < 1.8f * 1.8f)
                {
                    Vector2 rnd = Random.insideUnitCircle * 7.5f;
                    prowlTargetPos = homeSpawnPos + new Vector3(rnd.x, 0f, rnd.y);
                    prowlRetargetTimer = Random.Range(2.6f, 4.8f);
                    toProwl = prowlTargetPos - transform.position;
                    toProwl.y = 0f;
                }
                if (toProwl.sqrMagnitude > 0.25f)
                {
                    Vector3 rawProwlDir = toProwl.normalized;
                    Vector3 prowlDir = rawProwlDir;
                    if (dist <= 36f)
                    {
                        steerRefreshTimer -= dt;
                        if (steerRefreshTimer <= 0f || cachedSteerDir.sqrMagnitude < 0.01f)
                        {
                            cachedSteerDir = SteerAroundObstacles(rawProwlDir);
                            steerRefreshTimer = 0.48f;
                        }
                        prowlDir = cachedSteerDir;
                    }
                    desiredVel = prowlDir * (walkSpeed * 0.65f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(prowlDir), dt * 5.0f);
                }
            }
            else if (!inAirborneCraft && Variant == MutantVariant.TitanJuggernaut &&
                     vertDist <= 3.0f && dist <= 5.8f && specialAbilityCooldown <= 0f && !inAttackAnim && staggerTimer <= 0f)
            {
                lungeTimer = 0f;
                StartTitanGroundSlam(dirToPlayer);
                inAttackAnim = true;
            }
            else if (!inAirborneCraft && Variant == MutantVariant.AcidSpitter &&
                     vertDist <= 6.5f && dist >= 7.2f && dist <= 25.0f && specialAbilityCooldown <= 0f && !inAttackAnim && staggerTimer <= 0f)
            {
                lungeTimer = 0f;
                StartAcidSpitAttack(dirToPlayer);
                inAttackAnim = true;
            }
            else if (!inAirborneCraft && vertDist <= 2.35f && dist <= (Variant == MutantVariant.TitanJuggernaut ? 2.95f : 2.40f) && meleeCooldown <= 0f && !inAttackAnim && staggerTimer <= 0f)
            {
                lungeTimer = 0f;
                StartMeleeAttack(dirToPlayer);
                inAttackAnim = true;
            }
            else if (lungeTimer > 0f && !inAttackAnim)
            {
                isEnraged = true;
                desiredVel = lungeDir * (enragedRunSpeed * 1.18f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lungeDir), dt * 11f);
            }
            else if (!inAttackAnim && dist > 1.25f)
            {
                // Yaqinlashganda yerga bosib oldinga keskin tashlanish (Grounded Predator Surge — havoga sakrab sirpanmaydi):
                if (!inAirborneCraft && vertDist <= 2.2f && dist >= 2.9f && dist <= 5.6f &&
                    lungeCooldown <= 0f && staggerTimer <= 0f && controller != null && controller.isGrounded)
                {
                    lungeTimer = 0.34f;
                    lungeCooldown = isSavageBeast ? 2.6f : 3.8f;
                    lungeDir = dirToPlayer;
                    isEnraged = true;
                    desiredVel = lungeDir * (enragedRunSpeed * 1.18f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lungeDir), dt * 12f);
                    if (spatialAudio != null && CanPlayerHearMonster(18f, 5.0f, false))
                    {
                        spatialAudio.pitch = Random.Range(0.86f, 1.04f);
                        spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterHitClip(), 0.58f);
                    }
                }
                else
                {
                    steerRefreshTimer -= dt;
                    if (steerRefreshTimer <= 0f || cachedSteerDir.sqrMagnitude < 0.01f)
                    {
                        Vector3 navBaseDir = dirToPlayer;
                        if (dist > 3.2f && RuntimeNavMeshSystem.IsReady && playerTarget != null)
                        {
                            if (navPath == null) navPath = new NavMeshPath();
                            if (Time.time >= navNextQueryTime || cachedNavDir.sqrMagnitude < 0.01f)
                            {
                                navNextQueryTime = Time.time + (dist < 14f ? 0.24f : 0.36f) + Random.Range(0f, 0.08f);
                                if (RuntimeNavMeshSystem.TryGetNextMoveDirection(transform.position, playerTarget.position, navPath, out Vector3 nd))
                                {
                                    cachedNavDir = nd;
                                }
                                else
                                {
                                    cachedNavDir = Vector3.zero;
                                }
                            }
                            if (cachedNavDir.sqrMagnitude > 0.01f) navBaseDir = cachedNavDir;
                        }
                        cachedSteerDir = SteerAroundObstacles(navBaseDir);
                        steerRefreshTimer = dist < 14f ? 0.14f : 0.22f;
                    }
                    Vector3 steered = cachedSteerDir;
                    isEnraged = isSavageBeast || alwaysHuntPlayer || dist <= AggroRange || enrageTimer > 0f;
                    float targetSpeed = isEnraged ? enragedRunSpeed : walkSpeed;

                    // Tabiiy qadam ritmi va yengil tana tebranishi (robotik zigzag va oyoq sirpanishsiz):
                    gaitPhase += dt * (isEnraged ? 7.2f : 4.2f);
                    float stridePulse = isEnraged
                        ? (0.94f + 0.10f * Mathf.Abs(Mathf.Sin(gaitPhase)))
                        : (0.88f + 0.18f * Mathf.Abs(Mathf.Sin(gaitPhase)));
                    targetSpeed *= stridePulse;

                    if (isEnraged && dist > 3.2f && dist < 16f)
                    {
                        Vector3 sideVec = new Vector3(-steered.z, 0f, steered.x);
                        steered = (steered + sideVec * (Mathf.Sin(gaitPhase * 0.45f) * 0.12f * sideSign)).normalized;
                    }

                    if (staggerTimer > 0f)
                    {
                        targetSpeed *= 0.42f;
                    }

                    desiredVel = steered * targetSpeed;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(steered), dt * 8.5f);
                }
            }
            else if (inAttackAnim && dist > 1.0f)
            {
                // Hujum boshida qisqa qadam tashlab, zarba paytida oyoqni yerga mahkam qo'yadi:
                float attackStepSpeed = attackAnimTimer > 0.30f ? 1.50f : 0.25f;
                desiredVel = dirToPlayer * attackStepSpeed;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dirToPlayer), dt * 10f);
            }
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dirToPlayer), dt * 9f);
            }
        }

        float actualSpeed = MoveWithController(desiredVel, dt);
        smoothHorizSpeed = Mathf.Lerp(smoothHorizSpeed, actualSpeed, Mathf.Min(1f, dt * 10.0f));
        UpdateFootsteps(actualSpeed * dt);

        if (inAttackAnim)
        {
            PlayAnimState("Z_Attack", 0.08f);
            if (animator != null) animator.speed = 1.28f;
        }
        else if (desiredVel.sqrMagnitude > 0.08f)
        {
            bool runAnim = isEnraged && (lungeTimer > 0f || smoothHorizSpeed >= (walkSpeed * 0.92f));
            if (runAnim)
            {
                PlayAnimState("Z_Run_InPlace", 0.12f);
                if (animator != null)
                {
                    animator.speed = Mathf.Clamp(smoothHorizSpeed / 3.05f, 0.85f, 1.65f);
                }
            }
            else
            {
                PlayAnimState(walkStateName, 0.14f);
                if (animator != null)
                {
                    animator.speed = Mathf.Clamp(smoothHorizSpeed / 1.45f, 0.72f, 1.35f);
                }
            }
        }
        else
        {
            PlayAnimState("Z_Idle", 0.16f);
            if (animator != null) animator.speed = 0.90f;
        }
    }

    private float MoveWithController(Vector3 desiredVel, float dt)
    {
        if (controller == null || !controller.enabled) return 0f;

        if (controller.isGrounded && verticalVel < 0f) verticalVel = -1.0f;
        verticalVel -= 20f * dt;

        if (vehicleLaunchTimer > 0f)
        {
            vehicleLaunchTimer -= dt;
            moveVel = Vector3.MoveTowards(moveVel, Vector3.zero, 2.2f * dt);
        }
        else
        {
            moveVel = Vector3.MoveTowards(moveVel, desiredVel, 11.5f * dt);
        }
        Vector3 step = moveVel;
        step.y = verticalVel;
        Vector3 before = transform.position;
        controller.Move(step * dt);
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        return dt > 0.0001f ? moved.magnitude / dt : 0f;
    }

    private void StartMeleeAttack(Vector3 dirToPlayer)
    {
        meleeCooldown = isSavageBeast ? 0.72f : (Variant == MutantVariant.StalkerSprinter ? 0.65f : 0.88f);
        attackAnimTimer = 0.54f;
        meleeHitDelayTimer = 0.20f;
        pendingMeleeHit = true;
        pendingAcidSpit = false;
        pendingGroundSlam = false;

        if (dirToPlayer.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(dirToPlayer);
        }
        if (CanPlayerHearMonster(16f, 4.5f, false))
        {
            spatialAudio.pitch = Variant == MutantVariant.TitanJuggernaut ? Random.Range(0.72f, 0.84f) : Random.Range(0.88f, 1.08f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetMonsterHitClip(), 0.58f);
        }
    }

    private void StartAcidSpitAttack(Vector3 dirToPlayer)
    {
        specialAbilityCooldown = Random.Range(2.8f, 4.2f);
        meleeCooldown = 1.0f;
        attackAnimTimer = 0.58f;
        meleeHitDelayTimer = 0.24f;
        pendingMeleeHit = true;
        pendingAcidSpit = true;
        pendingGroundSlam = false;
        pendingSpitDir = dirToPlayer;

        if (dirToPlayer.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(dirToPlayer);
        }
        if (spatialAudio != null && CanPlayerHearMonster(30f, 8f, false))
        {
            AudioClip spitSfx = TacticalAudioBank.GetAcidSpitClip();
            if (spitSfx != null)
            {
                spatialAudio.pitch = Random.Range(0.92f, 1.08f);
                spatialAudio.PlayOneShot(spitSfx, 0.85f);
            }
        }
    }

    private void ExecuteAcidSpitShot()
    {
        if (playerTarget == null || state != MonsterState.Active) return;
        Vector3 origin = transform.position + Vector3.up * (visualHeightMeters * 0.78f) + transform.forward * 0.55f;
        Vector3 targetPos = playerTarget.position + Vector3.up * 1.15f;
        Vector3 delta = targetPos - origin;
        float horizDist = new Vector3(delta.x, 0f, delta.z).magnitude;
        float speed = 22.5f;
        float flightTime = Mathf.Clamp(horizDist / speed, 0.18f, 1.6f);
        Vector3 launchVel = new Vector3(delta.x / flightTime, (delta.y + 0.5f * 9.8f * flightTime * flightTime) / flightTime, delta.z / flightTime);
        AcidSpitProjectile.Spawn(origin, launchVel, 18f, transform, playerTarget, MonsterName);
    }

    private void StartTitanGroundSlam(Vector3 dirToPlayer)
    {
        specialAbilityCooldown = Random.Range(4.4f, 6.2f);
        meleeCooldown = 1.35f;
        attackAnimTimer = 0.68f;
        meleeHitDelayTimer = 0.26f;
        pendingMeleeHit = true;
        pendingAcidSpit = false;
        pendingGroundSlam = true;

        if (dirToPlayer.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(dirToPlayer);
        }
        if (spatialAudio != null && CanPlayerHearMonster(36f, 8f, false))
        {
            AudioClip roar = TacticalAudioBank.GetTitanRoarClip() ?? TacticalAudioBank.GetMonsterRoarClip();
            if (roar != null)
            {
                spatialAudio.pitch = Random.Range(0.76f, 0.88f);
                spatialAudio.PlayOneShot(roar, 0.92f);
            }
        }
    }

    private void ExecuteTitanGroundSlam()
    {
        if (state != MonsterState.Active) return;
        Vector3 slamPos = transform.position + transform.forward * 1.15f;
        CreatureShockwaveRing.Spawn(slamPos, new Color(1.0f, 0.34f, 0.10f), 7.2f);
        AudioClip slamSfx = TacticalAudioBank.GetGroundSlamClip();
        if (slamSfx != null) AudioSource.PlayClipAtPoint(slamSfx, slamPos, 0.95f);

        if (playerTarget != null)
        {
            Vector3 d = playerTarget.position - slamPos;
            float dist = d.magnitude;
            if (dist <= 18f)
            {
                PlayerCameraRig.AddCameraShake(Mathf.Lerp(0.95f, 0.18f, dist / 18f));
            }
            if (dist <= 6.8f && Mathf.Abs(d.y) <= 2.6f)
            {
                float dmg = Mathf.Lerp(34f, 14f, dist / 6.8f);
                EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
                if (drivenCar != null && !drivenCar.IsDestroyed)
                {
                    drivenCar.TakeDamage(dmg * 1.6f, slamPos, Vector3.up);
                }
                else
                {
                    ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(MonsterName, dmg, true, slamPos);
                }
            }
        }
    }

    private bool CanPlayerHearMonster(float maxHorizDist, float maxVertDist, bool requireSightOrClose)
    {
        if (spatialAudio == null || zoneStreamingCulled || playerTarget == null) return false;

        Vector3 delta = playerTarget.position - transform.position;
        if (Mathf.Abs(delta.y) > maxVertDist) return false;

        float horizSq = delta.x * delta.x + delta.z * delta.z;
        if (horizSq > maxHorizDist * maxHorizDist) return false;

        if (requireSightOrClose && horizSq > 9.0f * 9.0f)
        {
            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Vector3 target = playerTarget.position + Vector3.up * 1.35f;
            Vector3 toTarget = target - origin;
            float len = toTarget.magnitude;
            if (len > 0.25f)
            {
                int count = Physics.RaycastNonAlloc(origin, toTarget / len, RayHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                Collider bestCol = null;
                for (int i = 0; i < count; i++)
                {
                    Collider col = RayHits[i].collider;
                    if (col == null || col.gameObject.layer == 2) continue;
                    if (col.transform.IsChildOf(transform)) continue;
                    if (col.TryGetComponent<BotHitbox>(out _) || col.TryGetComponent<LabMonsterHitbox>(out _)) continue;
                    if (RayHits[i].distance < bestDist)
                    {
                        bestDist = RayHits[i].distance;
                        bestCol = col;
                    }
                }
                if (bestCol != null && !bestCol.transform.IsChildOf(playerTarget))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void ExecuteMeleeDamage()
    {
        if (playerTarget == null || state != MonsterState.Active) return;
        Vector3 delta = playerTarget.position - transform.position;
        if (Mathf.Abs(delta.y) > 2.35f) return;
        delta.y = 0f;
        if (delta.sqrMagnitude > 2.85f * 2.85f) return;

        EscapeCarController activeCar = EscapeCarController.ActiveDrivingInstance;
        if (activeCar != null && !activeCar.IsDestroyed)
        {
            activeCar.TakeDamage(meleeDamage * 1.1f, activeCar.transform.position + Vector3.up * 0.9f, -transform.forward);
            return;
        }
        BallisticPool.GetOrCreate().SpawnBloodImpact(
            playerTarget.position + Vector3.up * 1.30f,
            -transform.forward,
            true,
            false);
        ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(MonsterName, meleeDamage, true, transform.position);
    }

    private void UpdateFootsteps(float movedDist)
    {
        if (movedDist < 0.001f || spatialAudio == null) return;
        if (playerTarget != null && (playerTarget.position - transform.position).sqrMagnitude > 24f * 24f) return;
        stepDistance += movedDist;
        if (stepDistance >= 1.05f)
        {
            stepDistance -= 1.05f;
            AudioClip clip = TacticalAudioBank.GetFootstepClip(stepVariant++);
            if (clip != null)
            {
                spatialAudio.pitch = Random.Range(0.72f, 0.86f);
                spatialAudio.PlayOneShot(clip, 0.52f);
            }
        }
    }

    private Vector3 SteerAroundObstacles(Vector3 desiredDir)
    {
        if (!TryCapsuleSweep(desiredDir, 1.85f, out RaycastHit frontHit))
        {
            return desiredDir;
        }

        TacticalDoor door = frontHit.collider.GetComponentInParent<TacticalDoor>();
        if (door != null)
        {
            door.OpenFromBot(transform.position);
            return desiredDir;
        }

        for (int i = 0; i < SteerAngles.Length; i++)
        {
            float angle = SteerAngles[i];
            float dist = angle <= 68f ? 1.95f : 1.35f;

            Vector3 pDir = (Quaternion.Euler(0f, sideSign * angle, 0f) * desiredDir).normalized;
            if (!TryCapsuleSweep(pDir, dist, out _)) return pDir;

            Vector3 sDir = (Quaternion.Euler(0f, -sideSign * angle, 0f) * desiredDir).normalized;
            if (!TryCapsuleSweep(sDir, dist, out _)) return sDir;
        }

        Vector3 slide = Vector3.ProjectOnPlane(desiredDir, frontHit.normal);
        slide.y = 0f;
        if (slide.sqrMagnitude > 0.01f) return slide.normalized;
        return -desiredDir;
    }

    private bool TryCapsuleSweep(Vector3 dir, float maxDist, out RaycastHit closest)
    {
        closest = default;
        Vector3 p1 = transform.position + Vector3.up * 0.48f;
        Vector3 p2 = transform.position + Vector3.up * 1.55f;
        int count = Physics.CapsuleCastNonAlloc(p1, p2, 0.40f, dir, RayHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = RayHits[i];
            Collider col = h.collider;
            if (col == null || col.gameObject.layer == 2) continue;
            if (col.TryGetComponent<LabMonsterHitbox>(out _) || col.TryGetComponent<BotHitbox>(out _)) continue;
            Transform tr = col.transform;
            if (tr.IsChildOf(transform)) continue;
            if (playerTarget != null && tr.IsChildOf(playerTarget)) continue;

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                closest = h;
                found = true;
            }
        }
        return found;
    }

    private void UpdateDeadState(float dt)
    {
        deathElapsed += dt;

        if (deathLaunchActive)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, deathTargetRot, Mathf.Clamp01(dt * 12f));

            Vector3 pos = transform.position;
            Vector3 horizVel = new Vector3(deathLaunchVel.x, 0f, deathLaunchVel.z);
            float horizSpeed = horizVel.magnitude;

            if (horizSpeed > 0.05f)
            {
                Vector3 horizDir = horizVel / horizSpeed;
                float stepDist = horizSpeed * dt;
                int hitCount = Physics.SphereCastNonAlloc(
                    pos + Vector3.up * 0.85f,
                    0.38f,
                    horizDir,
                    RayHits,
                    stepDist + 0.16f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                float bestDist = float.MaxValue;
                Vector3 bestNormal = Vector3.zero;
                for (int i = 0; i < hitCount; i++)
                {
                    Collider col = RayHits[i].collider;
                    if (col == null || col.gameObject.layer == 2) continue;
                    Transform tr = col.transform;
                    if (tr.IsChildOf(transform)) continue;
                    if (playerTarget != null && tr.IsChildOf(playerTarget)) continue;
                    if (RayHits[i].distance < bestDist)
                    {
                        bestDist = RayHits[i].distance;
                        bestNormal = RayHits[i].normal;
                    }
                }

                if (bestDist < float.MaxValue)
                {
                    pos += horizDir * Mathf.Max(0f, bestDist - 0.14f);
                    Vector3 slide = Vector3.ProjectOnPlane(horizVel, bestNormal);
                    slide.y = 0f;
                    slide *= 0.25f;
                    deathLaunchVel.x = slide.x;
                    deathLaunchVel.z = slide.z;
                }
                else
                {
                    pos += horizDir * stepDist;
                }
            }

            float groundY = SampleDeathGroundY(pos);
            deathFloorY = groundY;
            deathLaunchVel.y -= 20f * dt;
            pos.y += deathLaunchVel.y * dt;

            if (pos.y <= groundY)
            {
                pos.y = groundY;
                deathLaunchVel.y = 0f;
                if (!deathLanded && spatialAudio != null)
                {
                    spatialAudio.pitch = Random.Range(0.86f, 1.04f);
                    spatialAudio.PlayOneShot(TacticalAudioBank.GetBodyFallClip(), 0.90f);
                }
                deathLanded = true;
                float groundDrag = Mathf.Exp(-7.5f * dt);
                deathLaunchVel.x *= groundDrag;
                deathLaunchVel.z *= groundDrag;
            }
            else
            {
                float airDrag = Mathf.Exp(-1.4f * dt);
                deathLaunchVel.x *= airDrag;
                deathLaunchVel.z *= airDrag;
            }

            transform.position = pos;

            float remSq = deathLaunchVel.x * deathLaunchVel.x + deathLaunchVel.z * deathLaunchVel.z;
            if ((deathLanded && (remSq < 0.04f || deathElapsed >= 2.4f)) || deathElapsed >= 4.2f)
            {
                deathLaunchActive = false;
                deathLaunchVel = Vector3.zero;
                transform.rotation = deathTargetRot;
                transform.position = new Vector3(pos.x, groundY, pos.z);
                BallisticPool.GetOrCreate().SpawnFloorBloodPool(new Vector3(pos.x, groundY + 0.045f, pos.z), 1.05f);
            }
        }
    }

    void LateUpdate()
    {
        if (zoneStreamingCulled || state != MonsterState.Dead || corpseFrozen || visualRoot == null) return;
        float dt = Time.deltaTime;
        bool deathClipFinished = true;
        if (animator != null && animator.isActiveAndEnabled)
        {
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
            bool inFallState = !animator.IsInTransition(0) && st.IsName("Z_FallingBack");
            deathClipFinished = (inFallState && st.normalizedTime >= 0.98f) || deathElapsed >= 5.5f;
        }
        if (deathLaunchActive || !deathClipFinished || deathSettleTimer > 0f)
        {
            if (deathSettleTimer > 0f) deathSettleTimer -= dt;
            ClampCorpseAboveFloor(deathFloorY + 0.035f);
            return;
        }

        if (animator != null) animator.Update(0f);
        ClampCorpseAboveFloor(deathFloorY + 0.035f);
        corpseFrozen = true;
        if (animator != null) animator.enabled = false;
        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                if (cachedRenderers[i] != null) cachedRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        currentCastShadows = false;
    }

    private float SampleDeathGroundY(Vector3 pos)
    {
        int hitCount = Physics.RaycastNonAlloc(
            pos + Vector3.up * 2.2f,
            Vector3.down,
            RayHits,
            12.0f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        float bestY = 0f;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = RayHits[i].collider;
            if (col == null || col.isTrigger || col is CharacterController || col.gameObject.layer == 2) continue;
            Transform tr = col.transform;
            if (tr.IsChildOf(transform)) continue;
            if (playerTarget != null && tr.IsChildOf(playerTarget)) continue;
            if (col.GetComponentInParent<EscapeCarController>() != null) continue;
            if (col.GetComponentInParent<FlyableHelicopterController>() != null) continue;
            if (col.GetComponentInParent<LabMonsterAgent>() != null || col.GetComponentInParent<LabMonsterHitbox>() != null) continue;
            if (col.GetComponentInParent<ArenaBotAgent>() != null || col.GetComponentInParent<BotHitbox>() != null) continue;

            // Tor qutilar, konuslar yoki kichik to'siqlar ustida havoda qolib ketmasligi uchun faqat keng pol yuzalarini olamiz:
            Vector3 sz = col.bounds.size;
            if (sz.x < 2.2f || sz.z < 2.2f) continue;

            if (RayHits[i].distance < bestDist)
            {
                bestDist = RayHits[i].distance;
                bestY = RayHits[i].point.y;
                found = true;
            }
        }
        return found ? bestY : 0f;
    }

    private void ClampCorpseAboveFloor(float surfaceY)
    {
        if (visualRoot == null) return;

        // Har kadrda Animator suyaklarini joylagandan keyin faqat haqiqiy suyaklar bo'yicha pol sathini tekshiramiz:
        visualRoot.localPosition = visualBaseLocalPos;

        float minY = float.MaxValue;
        bool checkedBones = false;
        if (animator != null && animator.isHuman)
        {
            for (int i = 0; i < CorpseBones.Length; i++)
            {
                Transform bone = animator.GetBoneTransform(CorpseBones[i]);
                if (bone == null) continue;
                checkedBones = true;
                float by = bone.position.y - CorpseBoneRadii[i];
                if (by < minY) minY = by;
            }
        }

        // SkinnedMeshRenderer AABB aylanishda sun'iy cho'zilib jasadni havoga ko'tarib yubormasligi uchun faqat suyak bo'lmagandagina renderer ishlatiladi:
        if (!checkedBones && cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null || !r.enabled) continue;
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
            }
        }

        float lift = 0f;
        if (minY < float.MaxValue && minY < surfaceY)
        {
            lift = Mathf.Min(0.45f, surfaceY - minY);
        }
        corpseLiftY = lift;
        visualRoot.localPosition = visualBaseLocalPos + new Vector3(0f, corpseLiftY, 0f);
    }

    private void PlayAnimState(string stateName, float fadeTime)
    {
        if (animator == null || currentAnimState == stateName) return;
        currentAnimState = stateName;
        animator.CrossFadeInFixedTime(stateName, fadeTime);
    }
}
