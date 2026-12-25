using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// Taktik AI harbiy Bot (SoldierVisual + AK-74M):
/// - Silliq yugurish/yurish animatsiyasi (titroqsiz MoveX/MoveZ va IsGrounded filtri)
/// - To'siqlar (quti/ustunlar) orqasiga yashirinish, cho'kkalab xavfsiz o'qlash, chiqib otish va yonlab pozitsiya almashtirish
/// - Suhbatlashuvchi qo'riqchi holati, [F] orqadan yashirin o'ldirish va yaqindan 1-zarbali pichoq hujumi
/// </summary>
public class ArenaBotAgent : MonoBehaviour
{
    private enum BotTacticState
    {
        Patrol,
        MoveToCover,
        InCoverHide,
        CoverPeekFire,
        CloseMeleeRush
    }

    public enum BotCombatClass
    {
        Assault,
        Sniper,
        Heavy
    }

    private readonly struct TacticalCover
    {
        public readonly Vector3 Center;
        public readonly float HalfX;
        public readonly float HalfZ;
        public readonly bool CanShootOver;

        public TacticalCover(float x, float z, float halfX, float halfZ, bool canShootOver)
        {
            Center = new Vector3(x, 0.08f, z);
            HalfX = halfX;
            HalfZ = halfZ;
            CanShootOver = canShootOver;
        }
    }

    private const int MagazineSize = 30;
    private const float ReloadDuration = 2.6f;
    private const float SprintSpeed = 4.8f;
    private const float RunSpeed = 3.4f;
    private const float CombatStrafeSpeed = 2.3f;
    private const float CrouchSpeed = 1.75f;
    private const float MeleeRushRange = 5.8f;
    private const float MeleeTriggerRange = 2.25f;
    private const float MeleeHitRange = 2.55f;
    private const float MeleeWindupTime = 0.26f;
    private const float MeleeCooldownDuration = 1.35f;
    private const float MeleeDamage = 150f;

    public string BotName { get; private set; } = "BOT_Alfa";
    public float MaxHealth { get; private set; } = 100f;
    public float CurrentHealth { get; private set; } = 100f;
    public float CurrentShield { get; private set; } = 25f;
    public bool IsDead { get; private set; }
    public bool IsZoneActive => !zoneStreamingCulled;
    public bool IsCorpseSettled => IsDead && corpseFrozen && !deathKnockActive && (ragdollController == null || !ragdollController.IsRagdollActive || ragdollController.IsSettled);
    public WeaponId AssignedWeapon { get; private set; } = WeaponId.AK74M;
    public bool IsCampaignBot { get; private set; }
    public bool NoRespawn { get; set; }
    public bool IsBoss { get; private set; }
    public BotCombatClass CombatClass { get; private set; } = BotCombatClass.Assault;
    public int CurrentAmmo { get; private set; } = MagazineSize;
    public bool IsReloading { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsTalking { get; private set; }
    public float ReloadProgress { get; private set; }
    public bool HasAmmoLoot { get; private set; }

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalVelHash = Animator.StringToHash("VerticalVel");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int IsBackDeadHash = Animator.StringToHash("IsBackDead");
    private static readonly int ReloadTriggerHash = Animator.StringToHash("Reload");
    private static readonly int FireTriggerHash = Animator.StringToHash("Fire");
    private static readonly int MeleeTriggerHash = Animator.StringToHash("Melee");
    private static readonly int HitReactTriggerHash = Animator.StringToHash("HitReact");
    private static readonly int TurnLeftHash = Animator.StringToHash("TurnLeft");
    private static readonly int TurnRightHash = Animator.StringToHash("TurnRight");

    private static readonly Vector3[] PatrolPoints =
    {
        new Vector3(-36f, 0.08f, -26f),
        new Vector3( 36f, 0.08f, -26f),
        new Vector3(-34f, 0.08f,  26f),
        new Vector3( 34f, 0.08f,  26f),
        new Vector3(-52f, 0.08f,   4f),
        new Vector3( 52f, 0.08f,   4f),
        new Vector3(  0f, 0.08f,  46f),
        new Vector3(  0f, 0.08f, -12f),
        new Vector3(-28f, 0.08f,  52f),
        new Vector3( 28f, 0.08f,  52f)
    };

    private static readonly TacticalCover[] CoverPoints =
    {
        new TacticalCover(-12f, -34f, 2.0f, 1.4f, true),
        new TacticalCover( 12f, -34f, 2.0f, 1.4f, true),
        new TacticalCover(-26f, -20f, 2.2f, 1.4f, true),
        new TacticalCover( 26f, -20f, 2.2f, 1.4f, true),
        new TacticalCover(-10f,  -4f, 2.2f, 1.4f, false),
        new TacticalCover( 10f,  -4f, 2.2f, 1.4f, false),
        new TacticalCover(-12f,  18f, 1.2f, 3.0f, false),
        new TacticalCover( 12f,  18f, 1.2f, 3.0f, false),
        new TacticalCover(-30f,  34f, 2.6f, 1.5f, false),
        new TacticalCover( 30f,  34f, 2.6f, 1.5f, false),
        new TacticalCover(-14f,  48f, 2.8f, 1.6f, false),
        new TacticalCover( 14f,  48f, 2.8f, 1.6f, false)
    };

    private static readonly ArenaBotAgent[] CoverOwners = new ArenaBotAgent[CoverPoints.Length];
    public static readonly List<ArenaBotAgent> ActiveBots = new List<ArenaBotAgent>(64);
    private static readonly RaycastHit[] RayHits = new RaycastHit[12];
    private static readonly float[] SteerProbeAngles = { 42f, 84f, 128f };
    private static readonly ArenaBotAgent[] LodBestBots = new ArenaBotAgent[8];
    private static readonly float[] LodBestDistSq = new float[8];
    private static Material sharedAmmoPouchMat;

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

    private CharacterController controller;
    private Animator animator;
    private Transform visualRoot;
    private Vector3 visualBaseLocalPos = new Vector3(0f, -0.04f, 0f);
    private float deathSettleTimer;
    private WeaponHandMount handMount;
    private Transform playerTarget;
    private PlayerMovement playerMovementRef;
    private CharacterController playerControllerRef;
    private ArenaBotAgent talkingPartner;
    private Transform muzzlePoint;
    private Light muzzleLight;
    private AudioSource spatialAudio;
    private AudioSource voiceAudio;
    private AudioSource reloadAudio;
    private float pendingDeathVoiceTimer = -1f;
    private AudioClip pendingDeathVoiceClip;
    private float pendingBodyFallTimer = -1f;
    private CapsuleCollider bodyCollider;
    private SphereCollider headCollider;
    private Collider[] hitboxes;
    private GameObject ammoPouchObj;
    private Renderer[] cachedRenderers;
    private bool zoneStreamingCulled;

    private BotTacticState tacticState = BotTacticState.Patrol;
    private int claimedCoverIdx = -1;
    private bool hasDynamicCover;
    private TacticalCover dynamicCoverData;
    private readonly Collider[] dynamicCoverScanBuf = new Collider[24];
    private Vector3 coverHidePos;
    private Vector3 coverPeekPos;
    private Vector3 coverThreatSnapshot;
    private float coverTimer;
    private float peekTimer;
    private float coverRepositionTimer;
    private int coverBurstsDone;
    private int hitsTakenDuringPeek;

    private Vector3 patrolTarget;
    private Vector3 lastKnownPlayerPos;
    private Vector3 moveVel;
    private Vector3 actualMoveVel;
    private Vector3 animSmoothVel;
    private Quaternion talkFacingRot;
    private float verticalVel;
    private Vector3 lastSafeGroundPos;
    private bool hasLastSafeGroundPos;
    private float airborneTimer;
    private float strafeDir = 1f;
    private float strafeSwitchTimer;
    private float combatMovePhaseTimer;
    private bool combatHoldingStance;
    private bool combatCrouchStance;
    private float alertTimer;
    private float partnerAlertDelay;
    private float stuckTimer;
    private float burstTimer;
    private float fireTimer;
    private int burstShotsLeft;
    private float muzzleLightTimer;
    private float respawnTimer;
    private float lastHitTime = -99f;

    private float reloadTimer;
    private bool playedMagOut;
    private bool playedMagIn;
    private bool playedBoltRack;

    private float footstepDistance;
    private int footstepVariant;

    private float meleeCooldown;
    private float meleeWindupTimer;
    private bool isWindingUpMelee;
    private float enemyGrenadeCooldown;
    private float flankAngleSign = 1f;
    private float coverNoSightTimer;
    private float patrolHuntRefresh;
    private bool prefersFlankPush;
    private Vector3 campaignGuardCenter;
    private float campaignGuardRadius = 10f;
    private float campaignAggroDist = 34f;
    private bool campaignAggroed;
    private float maxShieldCap = 25f;

    private Vector3 lastHitShotDir;
    private float recentHitImpulse;
    private float recentHitImpulseTime = -99f;
    private float nextVehicleHitTime;

    private bool deathKnockActive;
    private bool deathLanded;
    private bool deathPendingBlood;
    private bool deathWasHeadshot;
    private float deathKnockElapsed;
    private float deadElapsed;
    private float deathFloorY;
    private Vector3 deathKnockVel;
    private Quaternion deathTargetRot;
    private float lastPainVoiceTime = -99f;
    private float losNextCheckTime;
    private bool cachedLosResult;
    private float steerNextCheckTime;
    private Vector3 cachedSteerDir = Vector3.forward;
    private Vector3 lastDesiredSteerDir = Vector3.forward;
    private bool currentCastShadows = true;
    private bool corpseFrozen;
    private float strideRateVariance = 1f;
    private float prevBotYaw;
    private float visualLeanRoll;
    private HumanoidRagdollController ragdollController;
    private Vector3 lastHitWorldPoint;
    private NavMeshPath navPath;
    private float navNextQueryTime;
    private Vector3 cachedNavDir;
    private float talkGesturePhase;
    private float talkChatterTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveBots.Clear();
        for (int i = 0; i < CoverOwners.Length; i++)
        {
            CoverOwners[i] = null;
        }
        for (int i = 0; i < LodBestBots.Length; i++)
        {
            LodBestBots[i] = null;
            LodBestDistSq[i] = float.MaxValue;
        }
        sharedAmmoPouchMat = null;
    }

    void OnEnable()
    {
        if (!ActiveBots.Contains(this)) ActiveBots.Add(this);
    }

    void OnDisable()
    {
        ActiveBots.Remove(this);
    }

    /// <summary>
    /// O'yinchi o'q uzganda yaqin atrofdagi to'siq ortida gaplashib turgan askarlar o'q ovozini eshitib
    /// zudlik bilan jangovar holatga o'tadi (katta AAA o'yinlardagi kabi).
    /// </summary>
    public static void NotifyGunshotHeard(Vector3 shotPos, float audibleRadius = 40f)
    {
        float radSq = audibleRadius * audibleRadius;
        for (int i = 0; i < ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ActiveBots[i];
            if (b == null || b.IsDead || b.zoneStreamingCulled) continue;
            Vector3 d = b.transform.position - shotPos;
            d.y = 0f;
            float dSq = d.sqrMagnitude;
            if (dSq > radSq) continue;

            if (b.IsTalking)
            {
                float delay = Mathf.Clamp(Mathf.Sqrt(dSq) * 0.012f, 0.06f, 0.42f);
                b.ScheduleDelayedAlert(delay);
            }
            else if (b.IsCampaignBot && !b.campaignAggroed && dSq <= (audibleRadius * 0.85f) * (audibleRadius * 0.85f))
            {
                b.campaignAggroed = true;
                b.lastKnownPlayerPos = shotPos;
                b.alertTimer = Mathf.Max(b.alertTimer, 10f);
            }
        }
    }

    public void Initialize(string botName, Vector3 spawnPos, float yaw, Transform target)
    {
        BotName = botName;
        playerTarget = target;
        playerMovementRef = target != null ? target.GetComponent<PlayerMovement>() : null;
        playerControllerRef = target != null ? target.GetComponent<CharacterController>() : null;
        MaxHealth = 100f;
        CurrentHealth = 100f;
        CurrentShield = 25f;
        CurrentAmmo = MagazineSize;
        IsDead = false;
        IsReloading = false;
        IsCrouching = false;
        IsTalking = false;
        talkingPartner = null;
        partnerAlertDelay = 0f;
        ReloadProgress = 0f;
        tacticState = BotTacticState.Patrol;
        claimedCoverIdx = -1;
        hasDynamicCover = false;
        lastHitShotDir = Vector3.zero;
        recentHitImpulse = 0f;
        recentHitImpulseTime = -99f;
        deathKnockActive = false;
        deathLanded = false;
        deathPendingBlood = false;
        deathWasHeadshot = false;
        deathKnockElapsed = 0f;
        deadElapsed = 0f;
        deathKnockVel = Vector3.zero;
        deathSettleTimer = 0f;
        lastSafeGroundPos = spawnPos;
        hasLastSafeGroundPos = true;
        lastPainVoiceTime = -99f;
        losNextCheckTime = Time.time + Random.Range(0f, 0.14f);
        cachedLosResult = false;
        steerNextCheckTime = Time.time + Random.Range(0f, 0.18f);
        cachedSteerDir = Vector3.forward;
        lastDesiredSteerDir = Vector3.forward;
        enemyGrenadeCooldown = Random.Range(9f, 16f);
        corpseFrozen = false;
        currentCastShadows = true;
        if (visualRoot != null) visualRoot.localPosition = visualBaseLocalPos;

        gameObject.layer = 2; // Ignore Raycast: root CharacterController hitbox nurini to'smasin

        controller = gameObject.AddComponent<CharacterController>();
        controller.radius = 0.38f;
        controller.height = 1.8f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.stepOffset = 0.35f;
        controller.slopeLimit = 45f;
        controller.skinWidth = 0.04f;

        TeleportBot(spawnPos, yaw, true);

        GameObject soldierPrefab = Resources.Load<GameObject>("Player/SoldierVisual");
        if (soldierPrefab != null)
        {
            GameObject visual = Instantiate(soldierPrefab, transform);
            visual.name = "BotSoldierVisual";
            visual.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visualRoot = visual.transform;
            visualBaseLocalPos = visualRoot.localPosition;

            animator = visual.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            handMount = visual.GetComponent<WeaponHandMount>();
            if (handMount != null)
            {
                handMount.enableToggleKey = false;
                handMount.startEquipped = true;

                GameObject akPrefab = Resources.Load<GameObject>("Weapons/AK74M_Weapon");
                if (akPrefab != null)
                {
                    GameObject akObj = Instantiate(akPrefab);
                    akObj.name = "Bot_AK74M";
                    equippedWeaponObj = akObj;
                    SciFiWeapon sw = akObj.GetComponent<SciFiWeapon>();
                    if (sw != null) sw.enabled = false;
                    Renderer[] akRends = akObj.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < akRends.Length; i++)
                    {
                        if (akRends[i] != null) akRends[i].shadowCastingMode = ShadowCastingMode.Off;
                    }
                    handMount.EquipWeapon(akObj.transform);

                    muzzlePoint = akObj.transform.Find("MuzzlePoint");
                    if (muzzlePoint != null)
                    {
                        GameObject fl = new GameObject("BotMuzzleLight");
                        fl.transform.SetParent(muzzlePoint, false);
                        muzzleLight = fl.AddComponent<Light>();
                        muzzleLight.type = LightType.Point;
                        muzzleLight.color = new Color(1.0f, 0.72f, 0.28f, 1f);
                        muzzleLight.range = 5.0f;
                        muzzleLight.intensity = 4.0f;
                        muzzleLight.enabled = false;
                    }
                }
            }
        }
        else
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.transform.SetParent(transform, false);
            fallback.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Destroy(fallback.GetComponent<Collider>());
        }

        BuildHitboxes();
        BuildAmmoPouchVisual();
        if (animator != null)
        {
            ragdollController = gameObject.AddComponent<HumanoidRagdollController>();
            ragdollController.Initialize(animator, playerTarget, IsBoss ? 96f : 76f);
        }
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        OptimizeRendererPerformance(cachedRenderers);

        spatialAudio = CreateSpatialAudioSource(58f);
        voiceAudio = CreateVoiceAudioSource(115f);
        reloadAudio = CreateSpatialAudioSource(24f);

        PickNextPatrolPoint();
        burstTimer = Random.Range(0.4f, 0.9f);
        strafeDir = Random.value < 0.5f ? -1f : 1f;
        combatMovePhaseTimer = Random.Range(0.9f, 1.9f);
        combatHoldingStance = Random.value < 0.45f;
        combatCrouchStance = Random.value < 0.40f;
        flankAngleSign = Random.value < 0.5f ? -1f : 1f;
        prefersFlankPush = Random.value < 0.5f;
        coverNoSightTimer = 0f;
        patrolHuntRefresh = 0f;
    }

    private GameObject equippedWeaponObj;

    public void SetAssignedWeapon(WeaponId id)
    {
        if (id == WeaponId.None) return;
        AssignedWeapon = id;
        EquipAssignedVisualWeapon(id);
    }

    private void EquipAssignedVisualWeapon(WeaponId id)
    {
        if (handMount == null) return;
        WeaponSpec spec = WeaponCatalog.Get(id);
        string path = !string.IsNullOrEmpty(spec.PrefabResourcePath) ? spec.PrefabResourcePath : "Weapons/AK74M_Weapon";
        GameObject prefab = Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("Weapons/AK74M_Weapon");
        if (prefab == null) return;

        if (equippedWeaponObj != null)
        {
            if (muzzleLight != null && muzzleLight.transform.IsChildOf(equippedWeaponObj.transform))
            {
                muzzleLight.transform.SetParent(transform, false);
                muzzleLight.enabled = false;
            }
            Destroy(equippedWeaponObj);
        }

        GameObject weaponObj = Instantiate(prefab);
        weaponObj.name = "Bot_" + spec.ShortName;
        equippedWeaponObj = weaponObj;
        SciFiWeapon sw = weaponObj.GetComponent<SciFiWeapon>();
        if (sw != null) sw.enabled = false;
        foreach (Camera c in weaponObj.GetComponentsInChildren<Camera>(true)) if (c != null) Destroy(c);
        foreach (Light l in weaponObj.GetComponentsInChildren<Light>(true)) if (l != null) Destroy(l);
        foreach (AudioListener a in weaponObj.GetComponentsInChildren<AudioListener>(true)) if (a != null) Destroy(a);
        Renderer[] rends = weaponObj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (rends[i].name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                rends[i].enabled = false;
                continue;
            }
            rends[i].shadowCastingMode = ShadowCastingMode.Off;
        }

        handMount.EquipWeapon(weaponObj.transform);
        muzzlePoint = weaponObj.transform.Find("MuzzlePoint");
        if (muzzlePoint != null)
        {
            if (muzzleLight == null)
            {
                GameObject fl = new GameObject("BotMuzzleLight");
                fl.transform.SetParent(muzzlePoint, false);
                muzzleLight = fl.AddComponent<Light>();
                muzzleLight.type = LightType.Point;
                muzzleLight.color = new Color(1.0f, 0.72f, 0.28f, 1f);
                muzzleLight.range = 5.0f;
                muzzleLight.intensity = 4.0f;
                muzzleLight.enabled = false;
            }
            else
            {
                muzzleLight.transform.SetParent(muzzlePoint, false);
                muzzleLight.transform.localPosition = Vector3.zero;
            }
        }
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        OptimizeRendererPerformance(cachedRenderers);
    }

    private static void OptimizeRendererPerformance(Renderer[] rends)
    {
        if (rends == null) return;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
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

    public void ConfigureCampaignBot(
        Vector3 guardCenter,
        float guardRadius,
        float aggroDist,
        float customMaxHealth,
        float customMaxShield,
        bool isBoss)
    {
        IsCampaignBot = true;
        IsBoss = isBoss;
        campaignGuardCenter = guardCenter;
        campaignGuardRadius = Mathf.Max(2f, guardRadius);
        campaignAggroDist = Mathf.Max(8f, aggroDist);
        MaxHealth = Mathf.Max(20f, customMaxHealth);
        CurrentHealth = MaxHealth;
        maxShieldCap = Mathf.Max(0f, customMaxShield);
        CurrentShield = maxShieldCap;
        campaignAggroed = false;
        PickNextPatrolPoint();

        if (isBoss)
        {
            transform.localScale = Vector3.one * 1.14f;
        }
    }

    public void ConfigureCombatClass(BotCombatClass combatClass)
    {
        CombatClass = combatClass;
        switch (combatClass)
        {
            case BotCombatClass.Sniper:
                SetAssignedWeapon(WeaponId.SniperRifle);
                MaxHealth = 85f;
                CurrentHealth = 85f;
                maxShieldCap = 15f;
                CurrentShield = 15f;
                break;
            case BotCombatClass.Heavy:
                SetAssignedWeapon(WeaponId.Saiga);
                MaxHealth = 185f;
                CurrentHealth = 185f;
                maxShieldCap = 70f;
                CurrentShield = 70f;
                transform.localScale = Vector3.one * 1.12f;
                break;
            default:
                MaxHealth = 100f;
                CurrentHealth = 100f;
                maxShieldCap = 25f;
                CurrentShield = 25f;
                break;
        }
    }

    void OnDestroy()
    {
        ReleaseClaimedCover();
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
        if (handMount != null) handMount.enabled = active && !corpseFrozen && !IsDead;
        if (!active && IsDead && IsCorpseSettled && ragdollController != null && ragdollController.IsRagdollActive)
        {
            ragdollController.FreezeRagdollInPlace();
        }
        if (controller != null) controller.enabled = active && !IsDead;
        SetHitboxesActive(active && !IsDead);
        if (active && !IsDead) IgnoreOwnHitboxCollisions();
        if (!active && muzzleLight != null) muzzleLight.enabled = false;
    }

    public void SetDetailLod(bool castShadows, bool enableIk)
    {
        if (handMount != null) handMount.EnableIk = enableIk && !IsDead;

        bool wantShadow = castShadows && !IsDead;
        if (wantShadow == currentCastShadows) return;
        currentCastShadows = wantShadow;

        if (cachedRenderers == null) return;
        ShadowCastingMode mode = wantShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null) continue;
            if ((equippedWeaponObj != null && r.transform.IsChildOf(equippedWeaponObj.transform)) ||
                (ammoPouchObj != null && r.transform.IsChildOf(ammoPouchObj.transform)))
            {
                continue;
            }
            r.shadowCastingMode = mode;
        }
    }

    public static void ApplyCrowdDetailLod(
        List<ArenaBotAgent> bots,
        Vector3 refPos,
        float shadowDist,
        int maxShadows,
        float ikDist,
        int maxIk)
    {
        if (bots == null || bots.Count == 0) return;

        int cap = Mathf.Clamp(Mathf.Max(maxShadows, maxIk), 1, LodBestBots.Length);
        float shadowSq = shadowDist * shadowDist;
        float ikSq = ikDist * ikDist;
        float rangeSq = Mathf.Max(shadowSq, ikSq);
        int found = 0;

        for (int i = 0; i < bots.Count; i++)
        {
            ArenaBotAgent b = bots[i];
            if (b == null || !b.IsZoneActive || b.IsDead) continue;

            Vector3 p = b.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            float dSq = dx * dx + dz * dz;
            if (dSq > rangeSq) continue;

            int insertAt = found < cap ? found : (dSq < LodBestDistSq[cap - 1] ? cap - 1 : -1);
            if (insertAt < 0) continue;

            int limit = found < cap ? found++ : cap - 1;
            int pos = limit;
            while (pos > 0 && LodBestDistSq[pos - 1] > dSq)
            {
                LodBestDistSq[pos] = LodBestDistSq[pos - 1];
                LodBestBots[pos] = LodBestBots[pos - 1];
                pos--;
            }
            LodBestDistSq[pos] = dSq;
            LodBestBots[pos] = b;
        }

        for (int i = 0; i < bots.Count; i++)
        {
            ArenaBotAgent b = bots[i];
            if (b == null) continue;
            if (!b.IsZoneActive || b.IsDead)
            {
                b.SetDetailLod(false, false);
                continue;
            }

            int rank = -1;
            for (int r = 0; r < found; r++)
            {
                if (LodBestBots[r] == b)
                {
                    rank = r;
                    break;
                }
            }

            bool wantShadow = rank >= 0 && rank < maxShadows && LodBestDistSq[rank] <= shadowSq;
            bool wantIk = rank >= 0 && rank < maxIk && LodBestDistSq[rank] <= ikSq;
            b.SetDetailLod(wantShadow, wantIk);
        }

        for (int i = 0; i < found; i++)
        {
            LodBestBots[i] = null;
        }
    }

    private void BuildAmmoPouchVisual()
    {
        GameObject ammoPrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/PH/ammo_box/ammo_box_1k",
            "CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        if (ammoPrefab != null)
        {
            ammoPouchObj = RealisticPropHelper.SpawnFittedByMaxDim(
                transform,
                "BotAmmoPouch",
                ammoPrefab,
                0.36f,
                new Vector3(0.58f, 0.02f, 0.18f),
                24f,
                worldSpace: false,
                groundBottom: true,
                alignLongestHorizontalToZ: true,
                addBoxCollider: false);
            RealisticPropHelper.SetShadowCasting(ammoPouchObj, ShadowCastingMode.Off);
            ammoPouchObj.SetActive(false);
            return;
        }

        if (sharedAmmoPouchMat == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            sharedAmmoPouchMat = new Material(lit);
            sharedAmmoPouchMat.enableInstancing = true;
            Color olive = new Color(0.24f, 0.28f, 0.18f);
            if (sharedAmmoPouchMat.HasProperty("_BaseColor")) sharedAmmoPouchMat.SetColor("_BaseColor", olive);
            if (sharedAmmoPouchMat.HasProperty("_Color")) sharedAmmoPouchMat.SetColor("_Color", olive);
            if (sharedAmmoPouchMat.HasProperty("_Metallic")) sharedAmmoPouchMat.SetFloat("_Metallic", 0.20f);
            if (sharedAmmoPouchMat.HasProperty("_Smoothness")) sharedAmmoPouchMat.SetFloat("_Smoothness", 0.28f);
        }

        ammoPouchObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ammoPouchObj.name = "BotAmmoPouch";
        ammoPouchObj.transform.SetParent(transform, false);
        ammoPouchObj.transform.localPosition = new Vector3(0.58f, 0.06f, 0.18f);
        ammoPouchObj.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
        ammoPouchObj.transform.localScale = new Vector3(0.24f, 0.12f, 0.16f);
        Collider col = ammoPouchObj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer r = ammoPouchObj.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = sharedAmmoPouchMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        ammoPouchObj.SetActive(false);
    }

    public bool CanPreviewLoot(out int rifleRounds, out int shotgunShells)
    {
        if (!IsDead || !HasAmmoLoot)
        {
            rifleRounds = 0;
            shotgunShells = 0;
            return false;
        }
        rifleRounds = 28;
        shotgunShells = 5;
        return true;
    }

    public bool TryLootAmmo(out int rifleRounds, out int shotgunShells)
    {
        if (!IsDead || !HasAmmoLoot)
        {
            rifleRounds = 0;
            shotgunShells = 0;
            return false;
        }

        HasAmmoLoot = false;
        if (ammoPouchObj != null) ammoPouchObj.SetActive(false);
        rifleRounds = Random.Range(22, 33);
        shotgunShells = Random.Range(4, 7);
        return true;
    }

    private AudioSource CreateSpatialAudioSource(float maxDistance)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0.80f;
        src.minDistance = 8.0f;
        src.maxDistance = maxDistance;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.dopplerLevel = 0f;
        return src;
    }

    /// <summary>
    /// Askar faqat o'lgan lahzadagi o'lim nidosi uchun alohida yuqori ustuvorlikli AudioSource:
    /// tirik paytida begona ovoz chiqarmaydi, o'lganda esa o'q ovozidan keyin aniq va baland eshitiladi.
    /// </summary>
    private AudioSource CreateVoiceAudioSource(float maxDistance)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.priority = 20;
        src.spatialBlend = 0.72f;
        src.minDistance = 12.0f;
        src.maxDistance = Mathf.Min(maxDistance, 85f);
        src.rolloffMode = AudioRolloffMode.Linear;
        src.dopplerLevel = 0f;
        src.volume = 1.0f;
        return src;
    }

    private void BuildHitboxes()
    {
        GameObject bodyObj = new GameObject("BotBodyHitbox");
        bodyObj.layer = 0;
        bodyObj.transform.SetParent(transform, false);
        bodyCollider = bodyObj.AddComponent<CapsuleCollider>();
        bodyCollider.radius = 0.35f;
        bodyCollider.height = 1.42f;
        bodyCollider.center = new Vector3(0f, 0.71f, 0f);
        BotHitbox bodyHit = bodyObj.AddComponent<BotHitbox>();
        bodyHit.bot = this;
        bodyHit.isHead = false;

        GameObject headObj = new GameObject("BotHeadHitbox");
        headObj.layer = 0;
        headObj.transform.SetParent(transform, false);
        headCollider = headObj.AddComponent<SphereCollider>();
        headCollider.radius = 0.22f;
        headCollider.center = new Vector3(0f, 1.62f, 0f);
        BotHitbox headHit = headObj.AddComponent<BotHitbox>();
        headHit.bot = this;
        headHit.isHead = true;

        hitboxes = new Collider[] { bodyCollider, headCollider };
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

    public void ApplyVehicleImpact(Vector3 carPos, Vector3 carVelocity, bool isHeavyTruck)
    {
        if (IsDead || Time.time < nextVehicleHitTime) return;
        float spd = new Vector3(carVelocity.x, 0f, carVelocity.z).magnitude;
        if (spd < 1.8f) return;

        nextVehicleHitTime = Time.time + 0.30f;
        Vector3 pushOut = transform.position - carPos;
        pushOut.y = 0f;
        Vector3 velDir = new Vector3(carVelocity.x, 0f, carVelocity.z).normalized;
        Vector3 launchDir = (velDir * 0.72f + (pushOut.sqrMagnitude > 0.01f ? pushOut.normalized : velDir) * 0.45f).normalized;

        float massMul = isHeavyTruck ? 1.65f : 1.0f;
        float dmg = Mathf.Clamp((spd - 1.5f) * 16f * massMul, 24f, 380f);
        float impulse = Mathf.Clamp(spd * 1.45f, 8f, 24f);
        lastPainVoiceTime = -99f;
        ApplyDamage(dmg, dmg >= 140f, transform.position + Vector3.up * 1.0f, -launchDir, launchDir, impulse);
    }

    public void ApplyDamage(
        float amount,
        bool isHeadshot,
        Vector3 hitPoint,
        Vector3 hitNormal = default,
        Vector3 shotDirection = default,
        float knockbackImpulse = 0f)
    {
        if (IsDead || amount <= 0f) return;
        if (IsTalking) BreakConversation(true);
        lastHitWorldPoint = hitPoint.sqrMagnitude > 0.001f ? hitPoint : (transform.position + Vector3.up * 1.18f);

        Vector3 flatDir = new Vector3(shotDirection.x, 0f, shotDirection.z);
        if (flatDir.sqrMagnitude < 0.001f)
        {
            Vector3 fromPlayer = playerTarget != null ? (transform.position - playerTarget.position) : Vector3.zero;
            fromPlayer.y = 0f;
            Vector3 inwardNormal = new Vector3(-hitNormal.x, 0f, -hitNormal.z);

            if (fromPlayer.sqrMagnitude > 0.001f)
            {
                fromPlayer.Normalize();
                if (inwardNormal.sqrMagnitude > 0.01f)
                {
                    flatDir = fromPlayer * 0.75f + inwardNormal.normalized * 0.25f;
                }
                else
                {
                    flatDir = fromPlayer;
                }
            }
            else if (inwardNormal.sqrMagnitude > 0.001f)
            {
                flatDir = inwardNormal;
            }
            else
            {
                flatDir = -transform.forward;
                flatDir.y = 0f;
            }
        }

        if (flatDir.sqrMagnitude > 0.0001f)
        {
            lastHitShotDir = flatDir.normalized;
        }
        else
        {
            lastHitShotDir = -transform.forward;
            lastHitShotDir.y = 0f;
            if (lastHitShotDir.sqrMagnitude > 0.0001f) lastHitShotDir.Normalize();
            else lastHitShotDir = Vector3.back;
        }

        float baseImp = knockbackImpulse > 0.01f
            ? knockbackImpulse
            : Mathf.Clamp(4.6f + amount * 0.045f, 4.8f, 9.5f);
        if (Time.time - recentHitImpulseTime <= 0.14f)
        {
            recentHitImpulse = Mathf.Min(12.2f, Mathf.Max(recentHitImpulse, baseImp) + 0.75f);
        }
        else
        {
            recentHitImpulse = baseImp;
        }
        recentHitImpulseTime = Time.time;

        lastHitTime = Time.time;
        if (combatHoldingStance)
        {
            combatHoldingStance = false;
            combatCrouchStance = false;
            combatMovePhaseTimer = Random.Range(1.1f, 1.8f);
            strafeDir = -strafeDir;
        }
        campaignAggroed = true;
        float rem = amount;
        if (CurrentShield > 0f)
        {
            float absorbed = Mathf.Min(CurrentShield, rem);
            CurrentShield -= absorbed;
            rem -= absorbed;
        }
        if (rem > 0f)
        {
            CurrentHealth = Mathf.Max(0f, CurrentHealth - rem);
        }

        bool killed = CurrentHealth <= 0f;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null)
        {
            mgr.TriggerLocalHitFeedback(isHeadshot, killed);
        }

        if (killed)
        {
            DieInternal(isHeadshot, false);
            return;
        }

        // O'q tekkanda jonli ko'krak/bosh silkinishi (Hit-Reaction Flinch — ovoz faqat o'lganda chiqadi!):
        ragdollController?.TriggerHitFlinch(lastHitShotDir, isHeadshot);
        if (animator != null && animator.isActiveAndEnabled && animator.layerCount > 1) animator.SetTrigger(HitReactTriggerHash);

        if (IsTalking)
        {
            BreakConversation(true);
        }

        if (playerTarget != null)
        {
            lastKnownPlayerPos = playerTarget.position;
            alertTimer = 5.0f;
        }

        if (tacticState == BotTacticState.CoverPeekFire)
        {
            hitsTakenDuringPeek++;
            if (hitsTakenDuringPeek >= 2)
            {
                hitsTakenDuringPeek = 0;
                burstShotsLeft = 0;
                coverBurstsDone++;
                if (coverBurstsDone >= 2)
                {
                    AcquireBestCover(true);
                }
                else
                {
                    tacticState = BotTacticState.InCoverHide;
                    coverTimer = Random.Range(0.75f, 1.35f);
                }
            }
        }
        else if (tacticState == BotTacticState.Patrol && !isWindingUpMelee)
        {
            AcquireBestCover(true);
        }
    }

    public void SetTalkingPartner(ArenaBotAgent partner)
    {
        talkingPartner = partner;
        if (partner != null)
        {
            Vector3 toPartner = partner.transform.position - transform.position;
            toPartner.y = 0f;
            if (toPartner.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.LookRotation(toPartner.normalized);
            }
        }
        talkFacingRot = transform.rotation;
        talkGesturePhase = Random.Range(0f, 6.28f);
        talkChatterTimer = Random.Range(2.4f, 6.8f);
        IsTalking = true;
        partnerAlertDelay = 0f;
        tacticState = BotTacticState.Patrol;
        ReleaseClaimedCover();
        moveVel = Vector3.zero;
        actualMoveVel = Vector3.zero;
        animSmoothVel = Vector3.zero;
        handMount?.SetWeaponEquipped(false);
        if (animator != null)
        {
            animator.SetBool(IsTalkingHash, true);
        }
    }

    public void ScheduleDelayedAlert(float delay)
    {
        partnerAlertDelay = Mathf.Max(0.05f, delay);
    }

    public void BreakConversation(bool notifyPartner)
    {
        if (!IsTalking && handMount != null && handMount.IsWeaponEquipped) return;

        IsTalking = false;
        partnerAlertDelay = 0f;
        campaignAggroed = true;
        handMount?.SetWeaponEquipped(true);
        if (animator != null) animator.SetBool(IsTalkingHash, false);

        if (playerTarget != null)
        {
            lastKnownPlayerPos = playerTarget.position;
            alertTimer = 10.0f;
            AcquireBestCover(false);
        }

        if (notifyPartner)
        {
            if (talkingPartner != null && !talkingPartner.IsDead && talkingPartner.IsTalking)
            {
                talkingPartner.BreakConversation(false);
            }
            // Shu postdagi boshqa yaqin (18m ichidagi) suhbatdosh askarlar ham birgalikda ogohlantiriladi:
            const float squadAlertRadSq = 18f * 18f;
            for (int i = 0; i < ActiveBots.Count; i++)
            {
                ArenaBotAgent other = ActiveBots[i];
                if (other == null || other == this || other == talkingPartner || other.IsDead || !other.IsTalking) continue;
                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= squadAlertRadSq)
                {
                    other.ScheduleDelayedAlert(Random.Range(0.16f, 0.42f));
                }
            }
        }
    }

    public bool CanBeStealthKilledFrom(Vector3 attackerPos, out Vector3 behindSpot)
    {
        behindSpot = transform.position;
        if (IsDead) return false;

        Vector3 delta = attackerPos - transform.position;
        delta.y = 0f;
        float dist = delta.magnitude;
        if (dist > 2.65f || dist < 0.25f) return false;

        Vector3 toAttacker = delta / dist;
        if (!IsTalking && Vector3.Dot(transform.forward, toAttacker) >= 0.35f)
        {
            return false;
        }

        behindSpot = transform.position - transform.forward * 0.88f;
        return true;
    }

    public void ExecuteStealthBackKill(Vector3 bloodOrigin)
    {
        if (IsDead) return;

        ArenaBotAgent partner = talkingPartner;
        CurrentHealth = 0f;
        CurrentShield = 0f;
        IsTalking = false;
        talkingPartner = null;
        partnerAlertDelay = 0f;

        if (animator != null)
        {
            animator.SetBool(IsTalkingHash, false);
            animator.SetBool(IsBackDeadHash, true);
        }

        DieInternal(true, true);

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBloodImpact(bloodOrigin, -transform.forward + Vector3.up * 0.25f, true, true);
        pool.SpawnFloorBloodPool(transform.position, 0.95f);

        if (partner != null && !partner.IsDead && partner.IsTalking)
        {
            partner.ScheduleDelayedAlert(1.45f);
        }
    }

    public void RespawnNow()
    {
        Vector3 pos;
        float yaw;
        if (ArenaMatchManager.Instance != null)
        {
            pos = ArenaMatchManager.Instance.PickFarSpawnPoint(out yaw);
        }
        else
        {
            pos = PatrolPoints[Random.Range(0, PatrolPoints.Length)];
            yaw = Random.Range(0f, 360f);
        }

        IsDead = false;
        HasAmmoLoot = false;
        if (ammoPouchObj != null) ammoPouchObj.SetActive(false);
        CurrentHealth = MaxHealth;
        CurrentShield = 25f;
        CurrentAmmo = MagazineSize;
        IsReloading = false;
        IsCrouching = false;
        IsTalking = false;
        talkingPartner = null;
        partnerAlertDelay = 0f;
        ReloadProgress = 0f;
        reloadTimer = 0f;
        alertTimer = 0f;
        stuckTimer = 0f;
        airborneTimer = 0f;
        lastHitTime = -99f;
        respawnTimer = 0f;
        burstShotsLeft = 0;
        burstTimer = Random.Range(0.6f, 1.2f);
        footstepDistance = 0f;
        meleeCooldown = 0f;
        meleeWindupTimer = 0f;
        isWindingUpMelee = false;
        tacticState = BotTacticState.Patrol;
        ReleaseClaimedCover();

        lastHitShotDir = Vector3.zero;
        recentHitImpulse = 0f;
        recentHitImpulseTime = -99f;
        deathKnockActive = false;
        deathLanded = false;
        deathPendingBlood = false;
        deathWasHeadshot = false;
        deathKnockElapsed = 0f;
        deadElapsed = 0f;
        deathKnockVel = Vector3.zero;
        deathSettleTimer = 0f;
        lastSafeGroundPos = pos;
        hasLastSafeGroundPos = true;
        lastPainVoiceTime = -99f;
        pendingDeathVoiceTimer = -1f;
        pendingDeathVoiceClip = null;
        pendingBodyFallTimer = -1f;
        corpseFrozen = false;
        losNextCheckTime = 0f;
        cachedLosResult = false;
        steerNextCheckTime = 0f;
        if (visualRoot != null) visualRoot.localPosition = visualBaseLocalPos;

        if (reloadAudio != null && reloadAudio.isPlaying) reloadAudio.Stop();
        ragdollController?.DeactivateAndReset();
        if (handMount != null)
        {
            handMount.enabled = true;
            handMount.EnableIk = true;
            handMount.SetDead(false);
            handMount.SetReloadState(false, 0f);
            handMount.SetWeaponEquipped(true);
        }
        UpdateHitboxPose(false);

        if (equippedWeaponObj != null) equippedWeaponObj.SetActive(true);
        TeleportBot(pos, yaw, true);
        SetHitboxesActive(true);
        IgnoreOwnHitboxCollisions();
        if (animator != null)
        {
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.SetBool(IsTalkingHash, false);
            animator.SetBool(IsBackDeadHash, false);
            animator.SetBool(IsDeadHash, false);
        }
        SetDetailLod(true, true);
        PickNextPatrolPoint();
    }

    private void DieInternal(bool isHeadshot, bool isStealthBackKill)
    {
        IsDead = true;
        corpseFrozen = false;
        deadElapsed = 0f;
        SetDetailLod(false, false);
        deathSettleTimer = 2.8f;
        deathFloorY = SampleDeathGroundY(transform.position);
        HasAmmoLoot = true;
        if (ammoPouchObj != null)
        {
            ammoPouchObj.transform.localPosition = new Vector3(0.58f, 0.02f, 0.18f);
            ammoPouchObj.SetActive(true);
        }
        if (AssignedWeapon != WeaponId.None && AssignedWeapon != WeaponId.TacticalKnife)
        {
            WeaponSpec dropSpec = WeaponCatalog.Get(AssignedWeapon);
            Vector3 handDropPos = transform.position + Vector3.up * 0.90f + transform.right * 0.42f;
            if (equippedWeaponObj != null)
            {
                Vector3 handPos = equippedWeaponObj.transform.position;
                if ((handPos - transform.position).sqrMagnitude <= 1.8f * 1.8f)
                {
                    handDropPos = new Vector3(
                        handPos.x,
                        Mathf.Clamp(handPos.y, deathFloorY + 0.35f, deathFloorY + 1.45f),
                        handPos.z);
                }
            }
            WeaponPickup.SpawnDrop(
                AssignedWeapon,
                Mathf.Max(1, dropSpec.MagSize),
                handDropPos,
                transform.right * 0.95f + transform.forward * 0.40f + Vector3.up * 0.55f,
                false);
        }
        if (equippedWeaponObj != null) equippedWeaponObj.SetActive(false);
        if (muzzleLight != null) muzzleLight.enabled = false;
        IsReloading = false;
        IsCrouching = false;
        IsTalking = false;
        partnerAlertDelay = 0f;
        ReloadProgress = 0f;
        respawnTimer = 3.0f;
        moveVel = Vector3.zero;
        actualMoveVel = Vector3.zero;
        animSmoothVel = Vector3.zero;
        isWindingUpMelee = false;
        meleeWindupTimer = 0f;
        tacticState = BotTacticState.Patrol;
        ReleaseClaimedCover();
        SetHitboxesActive(false);

        if (reloadAudio != null && reloadAudio.isPlaying) reloadAudio.Stop();
        handMount?.SetReloadState(false, 0f);
        handMount?.SetDead(true);

        bool useBackDeathClip = isStealthBackKill;
        Vector3 flatKnockDir = Vector3.zero;
        float horizSpeed = 0f;

        if (!isStealthBackKill)
        {
            flatKnockDir = new Vector3(lastHitShotDir.x, 0f, lastHitShotDir.z);
            if (flatKnockDir.sqrMagnitude < 0.001f)
            {
                Vector3 fallback = playerTarget != null ? (transform.position - playerTarget.position) : -transform.forward;
                fallback.y = 0f;
                flatKnockDir = fallback.sqrMagnitude > 0.001f ? fallback.normalized : Vector3.back;
            }
            else
            {
                flatKnockDir.Normalize();
            }

            Vector3 botForwardFlat = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (botForwardFlat.sqrMagnitude > 0.001f) botForwardFlat.Normalize();
            else botForwardFlat = Vector3.forward;

            bool hitFromBehind = Vector3.Dot(botForwardFlat, flatKnockDir) >= 0.35f;
            if (hitFromBehind)
            {
                deathTargetRot = Quaternion.LookRotation(flatKnockDir, Vector3.up);
                useBackDeathClip = true;
            }
            else
            {
                deathTargetRot = Quaternion.LookRotation(-flatKnockDir, Vector3.up);
                useBackDeathClip = false;
            }

            float impulse = (Time.time - recentHitImpulseTime <= 0.25f && recentHitImpulse > 0.1f)
                ? recentHitImpulse
                : 5.6f;
            if (isHeadshot) impulse = Mathf.Min(12.6f, impulse + 1.15f);
            if (IsBoss) impulse *= 0.80f;

            horizSpeed = Mathf.Clamp(impulse, 4.6f, 12.2f);
            float upSpeed = Mathf.Lerp(1.55f, 3.05f, Mathf.InverseLerp(4.6f, 11.8f, horizSpeed));

            deathKnockVel = flatKnockDir * horizSpeed + Vector3.up * upSpeed;
            deathKnockActive = true;
            deathLanded = false;
            deathPendingBlood = true;
            deathWasHeadshot = isHeadshot;
            deathKnockElapsed = 0f;
            deathFloorY = SampleDeathGroundY(transform.position);
        }
        else
        {
            deathKnockActive = false;
            deathPendingBlood = false;
        }

        // Askar o'lgandan keyin o'q portlashi tinishi bilan (65 ms) uning o'lim ovozi alohida kanalda baland va aniq eshitiladi:
        AudioClip deathClip = TacticalAudioBank.GetSoldierDeathClip(Random.Range(0, 3));
        if (deathClip != null)
        {
            pendingDeathVoiceClip = deathClip;
            pendingDeathVoiceTimer = isStealthBackKill ? 0.01f : 0.065f;
        }
        else
        {
            pendingDeathVoiceClip = null;
            pendingDeathVoiceTimer = -1f;
        }

        if (controller != null) controller.enabled = false;

        // Haqiqiy Ragdoll fizikasini ishga tushirish (yo'q bo'lsa oddiy o'lim animatsiyasiga tushadi):
        float ragdollImpulse = isStealthBackKill
            ? 3.8f
            : Mathf.Clamp(horizSpeed > 0.1f ? horizSpeed : 6.2f, 4.5f, 14.5f);
        Vector3 ragdollDir = isStealthBackKill
            ? transform.forward
            : (flatKnockDir.sqrMagnitude > 0.001f ? flatKnockDir : -transform.forward);

        bool ragdollActivated = ragdollController != null &&
            ragdollController.ActivateRagdoll(lastHitWorldPoint, ragdollDir, ragdollImpulse, isHeadshot);

        if (ragdollActivated)
        {
            deathKnockActive = false;
            deathPendingBlood = false;
            pendingBodyFallTimer = 0.46f;
            if (handMount != null) handMount.enabled = false;
            BallisticPool.GetOrCreate().SpawnFloorBloodPool(
                new Vector3(transform.position.x, deathFloorY + 0.045f, transform.position.z),
                isHeadshot ? 1.02f : 0.78f);
        }
        else if (animator != null)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;
            animator.SetBool(IsTalkingHash, false);
            animator.SetBool(IsBackDeadHash, useBackDeathClip);
            animator.SetBool(IsDeadHash, true);
        }

        ArenaMatchManager.Instance?.NotifyBotKilled(BotName, isHeadshot, isStealthBackKill);
    }

    void Update()
    {
        if (zoneStreamingCulled) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (muzzleLightTimer > 0f)
        {
            muzzleLightTimer -= dt;
            if (muzzleLightTimer <= 0f && muzzleLight != null)
            {
                muzzleLight.enabled = false;
            }
        }

        if (IsDead)
        {
            if (pendingDeathVoiceTimer >= 0f)
            {
                pendingDeathVoiceTimer -= dt;
                if (pendingDeathVoiceTimer <= 0f)
                {
                    pendingDeathVoiceTimer = -1f;
                    AudioSource vSrc = voiceAudio != null ? voiceAudio : spatialAudio;
                    if (vSrc != null && pendingDeathVoiceClip != null)
                    {
                        vSrc.Stop();
                        vSrc.pitch = Random.Range(0.92f, 1.06f);
                        vSrc.PlayOneShot(pendingDeathVoiceClip, 1.0f);
                    }
                    pendingDeathVoiceClip = null;
                }
            }
            if (pendingBodyFallTimer >= 0f)
            {
                pendingBodyFallTimer -= dt;
                if (pendingBodyFallTimer <= 0f)
                {
                    pendingBodyFallTimer = -1f;
                    if (spatialAudio != null)
                    {
                        AudioClip fallClip = TacticalAudioBank.GetBodyFallClip();
                        if (fallClip != null)
                        {
                            spatialAudio.pitch = Random.Range(0.90f, 1.05f);
                            spatialAudio.PlayOneShot(fallClip, 0.80f);
                        }
                    }
                }
            }

            if (ragdollController != null && ragdollController.IsRagdollActive)
            {
                deadElapsed += dt;
                if (ragdollController.IsSettled) corpseFrozen = true;
            }
            else if (deathKnockActive)
            {
                UpdateDeathKnockback(dt);
            }

            if (!IsCampaignBot && !NoRespawn)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0f)
                {
                    RespawnNow();
                }
            }
            return;
        }

        if (CurrentShield < maxShieldCap && Time.time - lastHitTime > 4.5f)
        {
            CurrentShield = Mathf.Min(maxShieldCap, CurrentShield + 8f * dt);
        }

        if (alertTimer > 0f) alertTimer = Mathf.Max(0f, alertTimer - dt);
        if (coverRepositionTimer > 0f) coverRepositionTimer = Mathf.Max(0f, coverRepositionTimer - dt);
        if (meleeCooldown > 0f) meleeCooldown = Mathf.Max(0f, meleeCooldown - dt);
        if (enemyGrenadeCooldown > 0f) enemyGrenadeCooldown = Mathf.Max(0f, enemyGrenadeCooldown - dt);

        if (partnerAlertDelay > 0f)
        {
            partnerAlertDelay -= dt;
            if (partnerAlertDelay <= 0f && IsTalking)
            {
                BreakConversation(false);
            }
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool canCombat = mgr != null && mgr.Mode != MatchMode.Lobby && !mgr.IsPaused && !mgr.IsLocalDead && !mgr.IsMatchOver;

        if (IsTalking)
        {
            UpdateTalkingGuardState(canCombat, dt);
            return;
        }

        UpdateReload(dt);

        float distToPlayer = 999f;
        Vector3 toPlayerFlat = transform.forward;
        bool seesPlayer = canCombat && CanSeePlayer(out distToPlayer, out toPlayerFlat);
        if (IsCampaignBot && seesPlayer && !campaignAggroed && distToPlayer > campaignAggroDist)
        {
            seesPlayer = false;
        }

        if (!IsReloading && !seesPlayer && CurrentAmmo <= 10 && alertTimer <= 0f)
        {
            StartReload();
        }

        Vector3 desiredVel = Vector3.zero;
        bool aiming = false;
        bool nextCrouching = IsReloading;

        if (!canCombat)
        {
            tacticState = BotTacticState.Patrol;
            desiredVel = ComputePatrolOrHuntMovement(dt, false);
        }
        else
        {
            if (seesPlayer)
            {
                campaignAggroed = true;
                lastKnownPlayerPos = playerTarget.position;
                alertTimer = 14.0f;
                coverNoSightTimer = 0f;
            }
            else if (playerTarget != null)
            {
                if (CombatClass != BotCombatClass.Sniper &&
                    enemyGrenadeCooldown <= 0f &&
                    alertTimer > 1.5f &&
                    !IsReloading &&
                    EnemyFragGrenade.ActiveCount == 0)
                {
                    Vector3 toKnown = lastKnownPlayerPos - transform.position;
                    toKnown.y = 0f;
                    float knownSq = toKnown.sqrMagnitude;
                    if (knownSq >= 8.5f * 8.5f && knownSq <= 24f * 24f)
                    {
                        Vector3 origin = transform.position + Vector3.up * 1.55f + transform.forward * 0.45f;
                        Vector3 diff = (lastKnownPlayerPos + Vector3.up * 0.45f) - origin;
                        const float flightTime = 1.25f;
                        Vector3 throwVel = new Vector3(
                            diff.x / flightTime,
                            diff.y / flightTime + 0.5f * 17.5f * flightTime,
                            diff.z / flightTime);
                        EnemyFragGrenade.Spawn(origin, throwVel, BotName);
                        enemyGrenadeCooldown = Random.Range(10.5f, 16.5f);
                    }
                }
                if (IsCampaignBot && !campaignAggroed)
                {
                    float wakeDist = campaignGuardRadius + 5.0f;
                    if ((playerTarget.position - transform.position).sqrMagnitude <= wakeDist * wakeDist)
                    {
                        campaignAggroed = true;
                        lastKnownPlayerPos = playerTarget.position;
                        alertTimer = 10.0f;
                    }
                }
                if (!IsCampaignBot || campaignAggroed)
                {
                    patrolHuntRefresh -= dt;
                    if (patrolHuntRefresh <= 0f)
                    {
                        patrolHuntRefresh = 1.6f;
                        lastKnownPlayerPos = playerTarget.position;
                        alertTimer = Mathf.Max(alertTimer, 6.0f);
                    }
                }
            }

            if (tacticState == BotTacticState.CloseMeleeRush)
            {
                tacticState = BotTacticState.Patrol;
            }

            if (seesPlayer && distToPlayer <= 11.5f && !IsReloading && tacticState != BotTacticState.Patrol)
            {
                ReleaseClaimedCover();
                tacticState = BotTacticState.Patrol;
            }

            if (seesPlayer && tacticState == BotTacticState.Patrol && !prefersFlankPush && distToPlayer > 13f)
            {
                AcquireBestCover(false);
            }

            if (tacticState == BotTacticState.MoveToCover ||
                tacticState == BotTacticState.InCoverHide ||
                tacticState == BotTacticState.CoverPeekFire)
            {
                desiredVel = UpdateTacticalCoverBehavior(seesPlayer, distToPlayer, toPlayerFlat, dt, out aiming, out nextCrouching);
            }
            else if (seesPlayer)
            {
                desiredVel = ComputeOpenStrafeCombat(distToPlayer, toPlayerFlat, dt, out aiming, out nextCrouching);
            }
            else
            {
                aiming = alertTimer > 0f && !IsReloading;
                nextCrouching = IsReloading;
                desiredVel = ComputePatrolOrHuntMovement(dt, alertTimer > 0f);
            }

            // O'yinchi mashina bilan tez bostirib kelayotgan bo'lsa askar chetga sakrab qochadi:
            EscapeCarController oncomingCar = EscapeCarController.ActiveDrivingInstance;
            if (oncomingCar != null && !oncomingCar.IsDestroyed && oncomingCar.CurrentVelocity.sqrMagnitude > 22f)
            {
                Vector3 toBot = transform.position - oncomingCar.transform.position;
                toBot.y = 0f;
                float carDistSq = toBot.sqrMagnitude;
                if (carDistSq < 16.5f * 16.5f && carDistSq > 0.25f)
                {
                    Vector3 carDir = oncomingCar.CurrentVelocity;
                    carDir.y = 0f;
                    float carSpd = carDir.magnitude;
                    if (carSpd > 4.5f)
                    {
                        carDir /= carSpd;
                        float align = Vector3.Dot(carDir, toBot / Mathf.Sqrt(carDistSq));
                        if (align > 0.62f)
                        {
                            Vector3 rightSide = new Vector3(carDir.z, 0f, -carDir.x);
                            float sideSign = Vector3.Dot(toBot, rightSide) >= 0f ? 1f : -1f;
                            Vector3 dodgeDir = SteerAroundObstacles((rightSide * sideSign + carDir * 0.25f).normalized);
                            ReleaseClaimedCover();
                            tacticState = BotTacticState.Patrol;
                            nextCrouching = false;
                            aiming = false;
                            desiredVel = dodgeDir * (SprintSpeed * 1.15f);
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dodgeDir), dt * 14f);
                        }
                    }
                }
            }
        }

        if (nextCrouching != IsCrouching)
        {
            IsCrouching = nextCrouching;
            UpdateHitboxPose(IsCrouching);
        }

        ApplyCharacterMove(desiredVel, dt);
        UpdateFootsteps(dt);
        UpdateAnimator(aiming && !IsReloading, dt);
    }

    private void UpdateTalkingGuardState(bool canCombat, float dt)
    {
        // Tabiiy jonli suhbat holati: sherigiga qarab yengil tana/bosh harakati bilan turadi (ovoz faqat o'lganda chiqadi):
        talkGesturePhase += dt * 1.45f;
        Quaternion aliveTalkRot = talkFacingRot * Quaternion.Euler(0f, Mathf.Sin(talkGesturePhase) * 6.5f, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, aliveTalkRot, dt * 5f);

        bool spotted = false;
        if (canCombat && playerTarget != null)
        {
            bool playerCrouching = playerMovementRef != null && playerMovementRef.IsCrouching;
            if (playerCrouching)
            {
                if (CanSeePlayer(out float talkSeeDist, out Vector3 talkSeeDir) &&
                    talkSeeDist < 7.5f &&
                    Vector3.Dot(transform.forward, talkSeeDir) > 0.62f)
                {
                    spotted = true;
                }
            }
            else
            {
                float distSq = (playerTarget.position - transform.position).sqrMagnitude;
                bool sprintingClose = playerMovementRef != null && playerMovementRef.IsSprinting && distSq <= 9.5f * 9.5f;
                if (sprintingClose && (distSq <= 4.5f * 4.5f || CanSeePlayer(out _, out _)))
                {
                    spotted = true;
                }
                else if (CanSeePlayer(out float talkSeeDist, out Vector3 talkSeeDir))
                {
                    // To'siqlarni kesib o'tib ochiq ko'rinishga chiqqanda yoki 11m ichida yaqinlashganda darhol payqaydi:
                    if (talkSeeDist < 11.5f || (talkSeeDist < 24f && Vector3.Dot(transform.forward, talkSeeDir) > 0.36f))
                    {
                        spotted = true;
                    }
                }
            }
        }

        if (spotted)
        {
            BreakConversation(true);
            return;
        }

        moveVel = Vector3.zero;
        actualMoveVel = Vector3.zero;
        animSmoothVel = Vector3.zero;
        if (IsCrouching)
        {
            IsCrouching = false;
            UpdateHitboxPose(false);
        }
        ApplyCharacterMove(Vector3.zero, dt);
        UpdateAnimator(false, dt);
    }

    private void UpdateMeleeWindupHit(bool canCombat, float dt)
    {
        meleeWindupTimer -= dt;
        if (meleeWindupTimer > 0f) return;

        isWindingUpMelee = false;
        meleeCooldown = MeleeCooldownDuration;
        if (canCombat && playerTarget != null)
        {
            Vector3 flatToPlayer = playerTarget.position - transform.position;
            flatToPlayer.y = 0f;
            if (flatToPlayer.sqrMagnitude <= MeleeHitRange * MeleeHitRange)
            {
                if (spatialAudio != null)
                {
                    spatialAudio.pitch = Random.Range(0.94f, 1.06f);
                    spatialAudio.PlayOneShot(TacticalAudioBank.GetKnifeStabClip(), 0.90f);
                }
                BallisticPool.GetOrCreate().SpawnBloodImpact(
                    playerTarget.position + Vector3.up * 1.32f,
                    -transform.forward,
                    true,
                    false);
                ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(BotName, MeleeDamage, true, transform.position);
            }
        }
    }

    private Vector3 ComputeCloseMeleeMovement(
        float distToPlayer,
        Vector3 toPlayerFlat,
        float dt,
        out bool aiming,
        out bool crouching)
    {
        if (isWindingUpMelee)
        {
            Quaternion windLook = Quaternion.LookRotation(toPlayerFlat);
            transform.rotation = Quaternion.Slerp(transform.rotation, windLook, dt * 16f);
            aiming = false;
            crouching = false;
            return toPlayerFlat * 2.5f;
        }

        if (meleeCooldown <= 0f && distToPlayer <= MeleeTriggerRange)
        {
            isWindingUpMelee = true;
            meleeWindupTimer = MeleeWindupTime;
            burstShotsLeft = 0;
            if (IsReloading)
            {
                IsReloading = false;
                ReloadProgress = 0f;
                if (reloadAudio != null && reloadAudio.isPlaying) reloadAudio.Stop();
                handMount?.SetReloadState(false, 0f);
            }
            handMount?.TriggerMeleeStrike();
            if (animator != null && animator.isActiveAndEnabled && animator.layerCount > 1) animator.SetTrigger(MeleeTriggerHash);
            aiming = false;
            crouching = false;
            return toPlayerFlat * 2.5f;
        }

        Vector3 rushDir = SteerAroundObstacles(toPlayerFlat);
        Quaternion rushLook = Quaternion.LookRotation(rushDir);
        transform.rotation = Quaternion.Slerp(transform.rotation, rushLook, dt * 12f);
        aiming = true;
        crouching = false;
        return rushDir * RunSpeed;
    }

    private Vector3 UpdateTacticalCoverBehavior(
        bool seesPlayer,
        float distToPlayer,
        Vector3 toPlayerFlat,
        float dt,
        out bool aiming,
        out bool crouching)
    {
        bool validStaticCover = claimedCoverIdx >= 0 && claimedCoverIdx < CoverPoints.Length;
        if (!validStaticCover && !hasDynamicCover)
        {
            tacticState = BotTacticState.Patrol;
            aiming = seesPlayer && !IsReloading;
            crouching = IsReloading;
            return seesPlayer ? ComputeOpenStrafeCombat(distToPlayer, toPlayerFlat, dt, out aiming, out crouching) : Vector3.zero;
        }

        if (!IsReloading && seesPlayer && distToPlayer < 9.5f)
        {
            ReleaseClaimedCover();
            tacticState = BotTacticState.Patrol;
            return ComputeOpenStrafeCombat(distToPlayer, toPlayerFlat, dt, out aiming, out crouching);
        }

        Vector3 threatPos = playerTarget != null ? playerTarget.position : lastKnownPlayerPos;
        if ((threatPos - coverThreatSnapshot).sqrMagnitude > 14f)
        {
            TacticalCover activeCover = hasDynamicCover ? dynamicCoverData : CoverPoints[claimedCoverIdx];
            ComputeCoverSpots(activeCover, threatPos, transform.position, out coverHidePos, out coverPeekPos);
            coverThreatSnapshot = threatPos;
        }

        if (tacticState == BotTacticState.MoveToCover)
        {
            Vector3 toHide = coverHidePos - transform.position;
            toHide.y = 0f;
            float dist = toHide.magnitude;

            if (dist < 0.85f)
            {
                stuckTimer = 0f;
                tacticState = BotTacticState.InCoverHide;
                coverTimer = Random.Range(0.45f, 0.85f);
                coverBurstsDone = 0;
                hitsTakenDuringPeek = 0;
                coverNoSightTimer = 0f;
                aiming = false;
                crouching = true;
                return Vector3.zero;
            }

            Vector3 dir = toHide / dist;
            Vector3 steered = ComputeNavOrSteerDirection(coverHidePos, dir, 0.34f);
            Quaternion sprintLook = Quaternion.LookRotation(steered);
            transform.rotation = Quaternion.Slerp(transform.rotation, sprintLook, dt * 10f);

            float horizSq = actualMoveVel.x * actualMoveVel.x + actualMoveVel.z * actualMoveVel.z;
            if (horizSq < 0.36f)
            {
                stuckTimer += dt;
                if (stuckTimer > 0.85f)
                {
                    stuckTimer = 0f;
                    ReleaseClaimedCover();
                    tacticState = BotTacticState.Patrol;
                    aiming = seesPlayer && !IsReloading;
                    crouching = IsReloading;
                    return Vector3.zero;
                }
            }
            else
            {
                stuckTimer = Mathf.Max(0f, stuckTimer - dt * 2f);
            }

            if (seesPlayer && CurrentAmmo > 0 && !IsReloading)
            {
                UpdateCombatFiring(dt);
                aiming = true;
            }
            else
            {
                aiming = false;
            }

            crouching = false;
            return steered * SprintSpeed;
        }

        // InCoverHide yoki CoverPeekFire da tahdidga qarab turish:
        Vector3 lookFlat = threatPos - transform.position;
        lookFlat.y = 0f;
        if (lookFlat.sqrMagnitude > 0.04f)
        {
            Quaternion threatRot = Quaternion.LookRotation(lookFlat.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, threatRot, dt * 11f);
        }

        if (tacticState == BotTacticState.InCoverHide)
        {
            stuckTimer = 0f;
            crouching = true;
            aiming = false;

            if (!IsReloading && CurrentAmmo <= 12)
            {
                StartReload();
            }

            if (!IsReloading && !seesPlayer)
            {
                coverNoSightTimer += dt;
                if (coverNoSightTimer > 1.35f)
                {
                    ReleaseClaimedCover();
                    tacticState = BotTacticState.Patrol;
                    crouching = false;
                    return Vector3.zero;
                }
            }

            Vector3 toHide = coverHidePos - transform.position;
            toHide.y = 0f;
            Vector3 vel = toHide.sqrMagnitude > 0.16f ? toHide.normalized * CrouchSpeed : Vector3.zero;

            if (IsReloading)
            {
                return vel;
            }

            coverTimer -= dt;
            if (coverTimer <= 0f)
            {
                tacticState = BotTacticState.CoverPeekFire;
                peekTimer = Random.Range(1.5f, 2.4f);
                hitsTakenDuringPeek = 0;
            }
            return vel;
        }

        // CoverPeekFire:
        Vector3 toPeek = coverPeekPos - transform.position;
        toPeek.y = 0f;
        float peekDist = toPeek.magnitude;
        Vector3 peekVel = peekDist > 0.35f ? SteerAroundObstacles(toPeek / peekDist) * CombatStrafeSpeed : Vector3.zero;

        crouching = IsReloading;
        aiming = !IsReloading;

        if (!IsReloading && seesPlayer)
        {
            coverNoSightTimer = 0f;
            if (peekDist < 1.8f)
            {
                UpdateCombatFiring(dt);
            }
        }
        else if (!IsReloading)
        {
            coverNoSightTimer += dt;
            if (coverNoSightTimer > 1.35f)
            {
                ReleaseClaimedCover();
                tacticState = BotTacticState.Patrol;
                return Vector3.zero;
            }
        }

        peekTimer -= dt;
        if (IsReloading || peekTimer <= 0f || CurrentAmmo <= 0)
        {
            if (CurrentAmmo <= 0 && !IsReloading) StartReload();
            burstShotsLeft = 0;
            coverBurstsDone++;

            if (!IsReloading && coverBurstsDone >= 2)
            {
                ReleaseClaimedCover();
                tacticState = BotTacticState.Patrol;
                return Vector3.zero;
            }

            tacticState = BotTacticState.InCoverHide;
            coverTimer = Random.Range(0.45f, 0.85f);
        }

        return peekVel;
    }

    private Vector3 ComputeOpenStrafeCombat(
        float distToPlayer,
        Vector3 toPlayerFlat,
        float dt,
        out bool aiming,
        out bool crouching)
    {
        if (CurrentAmmo <= 0 && !IsReloading) StartReload();

        if (IsReloading && coverRepositionTimer <= 0f && distToPlayer > 7f)
        {
            if (AcquireBestCover(false))
            {
                aiming = false;
                crouching = false;
                return Vector3.zero;
            }
        }

        Quaternion lookRot = Quaternion.LookRotation(toPlayerFlat);
        transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, dt * 9.0f);

        combatMovePhaseTimer -= dt;
        if (combatMovePhaseTimer <= 0f)
        {
            if (distToPlayer > 17f)
            {
                combatHoldingStance = Random.value < 0.35f;
                combatMovePhaseTimer = Random.Range(1.4f, 2.4f);
            }
            else
            {
                combatHoldingStance = !combatHoldingStance;
                combatMovePhaseTimer = combatHoldingStance ? Random.Range(1.2f, 2.2f) : Random.Range(1.2f, 2.0f);
            }
            combatCrouchStance = combatHoldingStance && distToPlayer > 6.5f && Random.value < 0.42f;
            strafeDir = Random.value < 0.5f ? -1f : 1f;
            if (Random.value < 0.35f) flankAngleSign = -flankAngleSign;
        }

        Vector3 right = transform.right;
        Vector3 moveDir;
        float speed;
        bool crouchNow;

        if (IsReloading)
        {
            moveDir = right * (strafeDir * 0.85f);
            if (distToPlayer < 5.5f) moveDir -= toPlayerFlat * 0.55f;
            speed = CrouchSpeed;
            crouchNow = true;
        }
        else if (combatHoldingStance && distToPlayer <= 26f)
        {
            // Haqiqiy harbiy otish pozitsiyasi: oyoqni mahkam qo'yib (yoki tizzalab cho'kkalab) aniq nishon olib otadi:
            crouchNow = combatCrouchStance;
            if (crouchNow || distToPlayer > 7.5f)
            {
                moveDir = Vector3.zero;
                speed = 0f;
            }
            else
            {
                moveDir = right * (strafeDir * 0.70f) - toPlayerFlat * 0.35f;
                speed = 0.85f;
            }
        }
        else if (distToPlayer > 16f)
        {
            // Taktik yaqinlashish va qanotdan o'tish:
            crouchNow = false;
            moveDir = toPlayerFlat * 0.85f + right * (flankAngleSign * 0.42f);
            speed = RunSpeed;
        }
        else if (distToPlayer > 5.5f)
        {
            crouchNow = false;
            moveDir = toPlayerFlat * 0.35f + right * (strafeDir * 0.88f);
            speed = CombatStrafeSpeed;
        }
        else
        {
            crouchNow = false;
            moveDir = right * (strafeDir * 0.90f) - toPlayerFlat * 0.35f;
            speed = CombatStrafeSpeed * 0.85f;
        }

        if (moveDir.sqrMagnitude > 0.01f)
        {
            moveDir = SteerAroundObstacles(moveDir.normalized);
        }

        if (!IsReloading && distToPlayer <= 38f)
        {
            UpdateCombatFiring(dt);
        }

        crouching = crouchNow;
        aiming = !IsReloading;
        return moveDir * speed;
    }

    private Vector3 ComputePatrolOrHuntMovement(float dt, bool hunting)
    {
        Vector3 destination = hunting ? lastKnownPlayerPos : patrolTarget;
        Vector3 toDest = destination - transform.position;
        toDest.y = 0f;

        if (!hunting && toDest.sqrMagnitude < 6.25f)
        {
            PickNextPatrolPoint();
            toDest = patrolTarget - transform.position;
            toDest.y = 0f;
        }

        if (toDest.sqrMagnitude < 0.25f)
        {
            stuckTimer = 0f;
            if (hunting && playerTarget != null)
            {
                lastKnownPlayerPos = playerTarget.position;
                return Vector3.zero;
            }
            if (hunting) alertTimer = 0f;
            return Vector3.zero;
        }

        float dist = toDest.magnitude;
        Vector3 desiredDir = toDest / dist;
        Vector3 steeredDir;
        if (dist > 3.2f && RuntimeNavMeshSystem.IsReady)
        {
            steeredDir = ComputeNavOrSteerDirection(destination, desiredDir, 0.36f);
        }
        else
        {
            if (hunting && dist > 10f)
            {
                desiredDir = (Quaternion.Euler(0f, flankAngleSign * 26f, 0f) * desiredDir).normalized;
            }
            steeredDir = SteerAroundObstacles(desiredDir);
        }

        float horizSpeedSq = actualMoveVel.x * actualMoveVel.x + actualMoveVel.z * actualMoveVel.z;
        if (horizSpeedSq < 0.36f)
        {
            stuckTimer += dt;
            if (stuckTimer > 0.75f)
            {
                stuckTimer = 0f;
                flankAngleSign = -flankAngleSign;
                if (!hunting) PickNextPatrolPoint();
            }
        }
        else
        {
            stuckTimer = Mathf.Max(0f, stuckTimer - dt * 2f);
        }

        Quaternion lookRot = Quaternion.LookRotation(steeredDir);
        transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, dt * 9f);

        float speed;
        if (IsReloading)
        {
            speed = CrouchSpeed;
        }
        else if (hunting)
        {
            speed = dist > 10f ? SprintSpeed : RunSpeed;
        }
        else
        {
            speed = dist > 13f ? SprintSpeed : RunSpeed;
        }

        return steeredDir * speed;
    }

    private bool AcquireBestCover(bool avoidCurrent)
    {
        if (IsCampaignBot)
        {
            return AcquireDynamicWorldCover(avoidCurrent);
        }

        Vector3 threatPos = playerTarget != null ? playerTarget.position : lastKnownPlayerPos;
        float currentDistToThreat = Vector3.Distance(transform.position, threatPos);
        int bestIdx = -1;
        float bestScore = float.MinValue;
        Vector3 bestHide = transform.position;
        Vector3 bestPeek = transform.position;

        for (int i = 0; i < CoverPoints.Length; i++)
        {
            if (avoidCurrent && i == claimedCoverIdx) continue;
            if (CoverOwners[i] != null && CoverOwners[i] != this && !CoverOwners[i].IsDead) continue;

            TacticalCover cover = CoverPoints[i];
            if (IsCampaignBot && (cover.Center - campaignGuardCenter).sqrMagnitude > 18f * 18f) continue;
            float distBot = Vector3.Distance(transform.position, cover.Center);
            if (distBot > 28f) continue;

            float distThreat = Vector3.Distance(threatPos, cover.Center);
            if (distThreat < 6.0f) continue;
            if (!IsReloading && distThreat > currentDistToThreat + 3.0f) continue;

            ComputeCoverSpots(cover, threatPos, transform.position, out Vector3 hPos, out Vector3 pPos);
            float score = 28f - distBot;
            if (distThreat >= 7f && distThreat <= 18f) score += 14f;
            if (cover.CanShootOver) score += 2f;

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
                bestHide = hPos;
                bestPeek = pPos;
            }
        }

        if (bestIdx < 0)
        {
            return false;
        }

        ReleaseClaimedCover();
        claimedCoverIdx = bestIdx;
        CoverOwners[bestIdx] = this;
        coverHidePos = bestHide;
        coverPeekPos = bestPeek;
        coverThreatSnapshot = threatPos;
        coverRepositionTimer = 3.2f;
        coverBurstsDone = 0;
        hitsTakenDuringPeek = 0;
        stuckTimer = 0f;
        tacticState = BotTacticState.MoveToCover;
        return true;
    }

    private bool AcquireDynamicWorldCover(bool avoidCurrent)
    {
        Vector3 threatPos = playerTarget != null ? playerTarget.position : lastKnownPlayerPos;
        float currentDistToThreat = Vector3.Distance(transform.position, threatPos);
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.9f, 15.5f, dynamicCoverScanBuf, ~0, QueryTriggerInteraction.Ignore);
        if (hitCount <= 0) return false;

        bool found = false;
        float bestScore = float.MinValue;
        TacticalCover bestCover = default;
        Vector3 bestHide = transform.position;
        Vector3 bestPeek = transform.position;

        for (int i = 0; i < hitCount; i++)
        {
            Collider c = dynamicCoverScanBuf[i];
            if (c == null || c.isTrigger || c.gameObject.layer == 2) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (playerTarget != null && (c.transform == playerTarget || c.transform.IsChildOf(playerTarget))) continue;
            if (c.GetComponentInParent<ArenaBotAgent>() != null ||
                c.GetComponentInParent<LabMonsterAgent>() != null ||
                c.GetComponentInParent<AlliedSquadMember>() != null ||
                c.GetComponentInParent<FlyingCombatDrone>() != null) continue;
            EscapeCarController drivenCheck = c.GetComponentInParent<EscapeCarController>();
            if (drivenCheck != null && drivenCheck.IsDriving) continue;

            Bounds b = c.bounds;
            if (b.size.y < 0.85f || b.size.y > 11f) continue;
            if (b.min.y > transform.position.y + 0.65f || b.max.y < transform.position.y + 0.80f) continue;
            if (b.size.x < 0.75f && b.size.z < 0.75f) continue;
            if (b.size.x > 14f || b.size.z > 14f) continue; // Pol yoki ulkan bino devorini emas, haqiqiy taktik to'siqni tanlaymiz

            Vector3 center = new Vector3(b.center.x, transform.position.y, b.center.z);
            if (avoidCurrent && hasDynamicCover && (center - dynamicCoverData.Center).sqrMagnitude < 4.5f) continue;
            if ((center - campaignGuardCenter).sqrMagnitude > (campaignGuardRadius + 14f) * (campaignGuardRadius + 14f)) continue;

            float distBot = Vector3.Distance(transform.position, center);
            if (distBot < 1.2f || distBot > 16f) continue;

            float distThreat = Vector3.Distance(threatPos, center);
            if (distThreat < 5.5f) continue;
            if (!IsReloading && distThreat > currentDistToThreat + 5.5f) continue;

            TacticalCover cand = new TacticalCover(
                b.center.x,
                b.center.z,
                Mathf.Clamp(b.extents.x, 0.45f, 3.8f),
                Mathf.Clamp(b.extents.z, 0.45f, 3.8f),
                b.size.y <= 1.55f);
            ComputeCoverSpots(cand, threatPos, transform.position, out Vector3 hPos, out Vector3 pPos);
            hPos.y = transform.position.y;
            pPos.y = transform.position.y;

            // Yashirinish nuqtasi ichida boshqa qattiq devor yo'qligini tekshiramiz:
            if (Physics.CheckSphere(hPos + Vector3.up * 0.95f, 0.34f, ~0, QueryTriggerInteraction.Ignore)) continue;

            float score = 20f - distBot;
            if (distThreat >= 7.5f && distThreat <= 24f) score += 12f;
            if (cand.CanShootOver) score += 3f;
            if (score > bestScore)
            {
                bestScore = score;
                bestCover = cand;
                bestHide = hPos;
                bestPeek = pPos;
                found = true;
            }
        }

        if (!found) return false;

        ReleaseClaimedCover();
        hasDynamicCover = true;
        dynamicCoverData = bestCover;
        coverHidePos = bestHide;
        coverPeekPos = bestPeek;
        coverThreatSnapshot = threatPos;
        coverRepositionTimer = 3.6f;
        coverBurstsDone = 0;
        hitsTakenDuringPeek = 0;
        stuckTimer = 0f;
        tacticState = BotTacticState.MoveToCover;
        return true;
    }

    private void ReleaseClaimedCover()
    {
        if (claimedCoverIdx >= 0 && claimedCoverIdx < CoverOwners.Length)
        {
            if (CoverOwners[claimedCoverIdx] == this)
            {
                CoverOwners[claimedCoverIdx] = null;
            }
        }
        claimedCoverIdx = -1;
        hasDynamicCover = false;
    }

    private static void ComputeCoverSpots(
        in TacticalCover cover,
        Vector3 threatPos,
        Vector3 botPos,
        out Vector3 hidePos,
        out Vector3 peekPos)
    {
        Vector3 toThreat = threatPos - cover.Center;
        toThreat.y = 0f;

        float normX = Mathf.Abs(toThreat.x) / Mathf.Max(0.4f, cover.HalfX);
        float normZ = Mathf.Abs(toThreat.z) / Mathf.Max(0.4f, cover.HalfZ);

        if (normZ >= normX)
        {
            float hideZSign = toThreat.z >= 0f ? -1f : 1f;
            hidePos = new Vector3(
                cover.Center.x,
                0.08f,
                cover.Center.z + hideZSign * (cover.HalfZ + 0.85f));

            if (cover.CanShootOver)
            {
                peekPos = hidePos;
                return;
            }

            float sideSign = (botPos.x >= cover.Center.x) ? 1f : -1f;
            peekPos = new Vector3(
                cover.Center.x + sideSign * (cover.HalfX + 0.82f),
                0.08f,
                cover.Center.z + hideZSign * (cover.HalfZ * 0.55f));
        }
        else
        {
            float hideXSign = toThreat.x >= 0f ? -1f : 1f;
            hidePos = new Vector3(
                cover.Center.x + hideXSign * (cover.HalfX + 0.85f),
                0.08f,
                cover.Center.z);

            if (cover.CanShootOver)
            {
                peekPos = hidePos;
                return;
            }

            float sideSign = (botPos.z >= cover.Center.z) ? 1f : -1f;
            peekPos = new Vector3(
                cover.Center.x + hideXSign * (cover.HalfX * 0.55f),
                0.08f,
                cover.Center.z + sideSign * (cover.HalfZ + 0.82f));
        }
    }

    private bool TryCapsuleSweep(Vector3 dir, float maxDist, out RaycastHit closest)
    {
        closest = default;
        Vector3 p1 = transform.position + Vector3.up * 0.48f;
        Vector3 p2 = transform.position + Vector3.up * (IsCrouching ? 1.00f : 1.52f);
        int count = Physics.CapsuleCastNonAlloc(p1, p2, 0.36f, dir, RayHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = RayHits[i];
            Collider col = h.collider;
            if (col == null || col.gameObject.layer == 2) continue;
            if (col.TryGetComponent<BotHitbox>(out _) || col.TryGetComponent<LabMonsterHitbox>(out _)) continue;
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

    private Vector3 ComputeNavOrSteerDirection(Vector3 targetWorldPos, Vector3 fallbackDir, float refreshInterval)
    {
        if (RuntimeNavMeshSystem.IsReady)
        {
            if (navPath == null) navPath = new NavMeshPath();
            if (Time.time >= navNextQueryTime || cachedNavDir.sqrMagnitude < 0.01f)
            {
                navNextQueryTime = Time.time + refreshInterval + Random.Range(0f, 0.08f);
                if (RuntimeNavMeshSystem.TryGetNextMoveDirection(transform.position, targetWorldPos, navPath, out Vector3 navDir))
                {
                    cachedNavDir = navDir;
                }
                else
                {
                    cachedNavDir = Vector3.zero;
                }
            }
            if (cachedNavDir.sqrMagnitude > 0.01f)
            {
                return SteerAroundObstacles(cachedNavDir);
            }
        }
        return SteerAroundObstacles(fallbackDir);
    }

    private Vector3 SteerAroundObstacles(Vector3 desiredDir)
    {
        if (Time.time < steerNextCheckTime && cachedSteerDir.sqrMagnitude > 0.01f && Vector3.Dot(desiredDir, lastDesiredSteerDir) >= 0.72f)
        {
            return cachedSteerDir;
        }

        Vector3 result = ComputeSteeredDirection(desiredDir);
        lastDesiredSteerDir = desiredDir;
        cachedSteerDir = result;
        steerNextCheckTime = Time.time + 0.18f;
        return result;
    }

    private Vector3 ComputeSteeredDirection(Vector3 desiredDir)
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

        for (int i = 0; i < SteerProbeAngles.Length; i++)
        {
            float angle = SteerProbeAngles[i];
            float probeDist = angle <= 65f ? 2.0f : 1.4f;

            Vector3 primaryDir = (Quaternion.Euler(0f, strafeDir * angle, 0f) * desiredDir).normalized;
            if (!TryCapsuleSweep(primaryDir, probeDist, out _))
            {
                return primaryDir;
            }

            Vector3 secondaryDir = (Quaternion.Euler(0f, -strafeDir * angle, 0f) * desiredDir).normalized;
            if (!TryCapsuleSweep(secondaryDir, probeDist, out _))
            {
                return secondaryDir;
            }
        }

        Vector3 slide = Vector3.ProjectOnPlane(desiredDir, frontHit.normal);
        slide.y = 0f;
        if (slide.sqrMagnitude > 0.01f)
        {
            return slide.normalized;
        }

        return -desiredDir;
    }

    private void ApplyCharacterMove(Vector3 desiredVel, float dt)
    {
        if (controller != null && controller.enabled)
        {
            if (controller.isGrounded && verticalVel < 0f) verticalVel = -1.0f;
            verticalVel -= 20f * dt;

            moveVel = Vector3.MoveTowards(moveVel, desiredVel, 10.0f * dt);
            Vector3 step = moveVel;
            step.y = verticalVel;
            Vector3 posBefore = transform.position;
            controller.Move(step * dt);
            Vector3 delta = transform.position - posBefore;
            delta.y = 0f;
            actualMoveVel = delta / dt;

            if (controller.isGrounded)
            {
                airborneTimer = 0f;
                lastSafeGroundPos = transform.position;
                hasLastSafeGroundPos = true;
            }
            else
            {
                airborneTimer += dt;
                // Metro chiqish/rampada yoki pol o'chganda askar bo'shliqqa tushib ketishini butunlay to'xtatamiz:
                if ((airborneTimer > 1.0f && verticalVel < -9.5f) || transform.position.y < -13.5f)
                {
                    if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 7.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        Vector3 rescuePos = hasLastSafeGroundPos ? lastSafeGroundPos : campaignGuardCenter;
                        if (Physics.Raycast(rescuePos + Vector3.up * 3.0f, Vector3.down, out RaycastHit gHit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            rescuePos.y = gHit.point.y + 0.08f;
                        }
                        controller.enabled = false;
                        transform.position = rescuePos;
                        controller.enabled = true;
                        verticalVel = -1.0f;
                        airborneTimer = 0f;
                    }
                }
            }
        }
        else
        {
            actualMoveVel = Vector3.zero;
            airborneTimer = 0f;
        }

        animSmoothVel = Vector3.Lerp(animSmoothVel, actualMoveVel, Mathf.Min(1f, dt * 11f));
    }

    private void StartReload()
    {
        if (IsReloading || IsDead || CurrentAmmo >= MagazineSize) return;

        IsReloading = true;
        reloadTimer = 0f;
        ReloadProgress = 0f;
        burstShotsLeft = 0;
        playedMagOut = false;
        playedMagIn = false;
        playedBoltRack = false;
        handMount?.SetReloadState(true, 0f);
        if (animator != null && animator.isActiveAndEnabled && animator.layerCount > 1) animator.SetTrigger(ReloadTriggerHash);
    }

    private void UpdateReload(float dt)
    {
        if (!IsReloading) return;

        reloadTimer += dt;
        ReloadProgress = Mathf.Clamp01(reloadTimer / ReloadDuration);
        handMount?.SetReloadState(true, ReloadProgress);

        if (reloadAudio != null)
        {
            if (!playedMagOut && ReloadProgress >= 0.18f)
            {
                playedMagOut = true;
                reloadAudio.pitch = Random.Range(0.95f, 1.05f);
                reloadAudio.PlayOneShot(TacticalAudioBank.GetReloadMagOutClip(WeaponId.M16A3), 0.72f);
            }
            if (!playedMagIn && ReloadProgress >= 0.54f)
            {
                playedMagIn = true;
                reloadAudio.pitch = Random.Range(0.95f, 1.05f);
                reloadAudio.PlayOneShot(TacticalAudioBank.GetReloadMagInClip(WeaponId.M16A3), 0.76f);
            }
            if (!playedBoltRack && ReloadProgress >= 0.76f)
            {
                playedBoltRack = true;
                reloadAudio.pitch = Random.Range(0.96f, 1.04f);
                reloadAudio.PlayOneShot(TacticalAudioBank.GetReloadBoltRackClip(WeaponId.M16A3), 0.78f);
            }
        }

        if (reloadTimer >= ReloadDuration)
        {
            CurrentAmmo = MagazineSize;
            IsReloading = false;
            ReloadProgress = 0f;
            handMount?.SetReloadState(false, 0f);
        }
    }

    private void UpdateCombatFiring(float dt)
    {
        if (CurrentAmmo <= 0)
        {
            StartReload();
            return;
        }

        if (burstShotsLeft > 0)
        {
            fireTimer -= dt;
            if (fireTimer <= 0f)
            {
                fireTimer = 0.115f;
                burstShotsLeft--;
                FireAtPlayer();
            }
            return;
        }

        burstTimer -= dt;
        if (burstTimer <= 0f)
        {
            burstShotsLeft = Mathf.Min(CurrentAmmo, Random.Range(4, 7));
            fireTimer = 0f;
            burstTimer = Random.Range(0.45f, 0.85f);
        }
    }

    private void FireAtPlayer()
    {
        if (playerTarget == null || CurrentAmmo <= 0) return;
        // Flashbang ko'r qilgan bot o'q uza olmaydi:
        if (Time.time < blindUntilTime) return;

        CurrentAmmo--;
        handMount?.TriggerShotKick(1f);
        if (animator != null && animator.isActiveAndEnabled && animator.layerCount > 1) animator.SetTrigger(FireTriggerHash);

        Vector3 muzzle = muzzlePoint != null
            ? muzzlePoint.position
            : transform.position + Vector3.up * (IsCrouching ? 1.02f : 1.42f) + transform.forward * 0.55f;

        // Haqiqiy ikki tomonlama jang: yaqin ittifoqchi askar bo'lsa, dushman ba'zan unga qarshi o't ochadi!
        AlliedSquadMember targetAlly = null;
        if (AlliedSquadMember.ActiveAllies.Count > 0 && Random.value < 0.36f)
        {
            AlliedSquadMember nearAlly = AlliedSquadMember.FindClosestTargetableAlly(transform.position, 34f);
            if (nearAlly != null)
            {
                float dAllySq = (nearAlly.transform.position - transform.position).sqrMagnitude;
                float dPlayerSq = (playerTarget.position - transform.position).sqrMagnitude;
                if (dAllySq <= dPlayerSq * 1.45f)
                {
                    targetAlly = nearAlly;
                }
            }
        }

        Vector3 aimTarget = targetAlly != null
            ? (targetAlly.transform.position + Vector3.up * 1.24f)
            : (playerTarget.position + Vector3.up * 1.32f);
        Vector3 toAim = aimTarget - muzzle;
        float distSq = toAim.sqrMagnitude;
        Vector3 dir = distSq > 0.0001f ? (toAim / Mathf.Sqrt(distSq)) : transform.forward;
        float spreadDeg = IsCrouching
            ? Random.Range(1.7f, 2.9f)
            : (distSq < 100f ? Random.Range(2.0f, 3.4f) : Random.Range(2.5f, 4.1f));
        if (CombatClass == BotCombatClass.Sniper) spreadDeg *= 0.65f;
        Quaternion spreadRot = Quaternion.Euler(
            Random.Range(-spreadDeg, spreadDeg),
            Random.Range(-spreadDeg, spreadDeg),
            0f);
        dir = (spreadRot * dir).normalized;

        Vector3 endPoint = muzzle + dir * 120f;
        Vector3 hitNormal = -dir;
        bool hasHit = false;

        if (targetAlly != null)
        {
            float allyDist = Mathf.Sqrt(distSq);
            bool wallBlocked = TryClosestRaycast(muzzle, dir, Mathf.Max(0.5f, allyDist - 0.35f), out RaycastHit wallHit);
            if (wallBlocked)
            {
                endPoint = wallHit.point;
                hitNormal = wallHit.normal;
                hasHit = true;
            }
            else
            {
                endPoint = aimTarget + Random.insideUnitSphere * 0.25f;
                hitNormal = -dir;
                hasHit = true;
                if (Random.value <= 0.56f)
                {
                    float allyDmg = CombatClass == BotCombatClass.Sniper ? 26f : 15f;
                    targetAlly.ApplyEnemyDamage(allyDmg, endPoint);
                }
            }
        }
        else if (TryClosestRaycast(muzzle, dir, 120f, out RaycastHit bestHit))
        {
            endPoint = bestHit.point;
            hitNormal = bestHit.normal;
            hasHit = true;

            float shotDmg = CombatClass == BotCombatClass.Sniper ? 22f : 13f;
            EscapeCarController hitCar = bestHit.collider.GetComponentInParent<EscapeCarController>();
            if (hitCar != null && !hitCar.IsDestroyed)
            {
                hitCar.TakeDamage(shotDmg, bestHit.point, bestHit.normal);
            }
            else if (bestHit.transform.IsChildOf(playerTarget))
            {
                EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
                if (drivenCar != null && !drivenCar.IsDestroyed)
                {
                    drivenCar.TakeDamage(shotDmg, bestHit.point, bestHit.normal);
                }
                else
                {
                    ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(BotName, shotDmg, false, transform.position);
                }
            }
            else if (playerTarget != null && Random.value < 0.38f)
            {
                // O'q o'yinchi boshi yonidan uchib o'tsa Call of Duty uslubidagi "vizz-shiq!" tovushi:
                Vector3 toP = (playerTarget.position + Vector3.up * 1.48f) - muzzle;
                float proj = Vector3.Dot(toP, dir);
                if (proj > 3f && proj < bestHit.distance + 2f)
                {
                    float perpSq = (toP - dir * proj).sqrMagnitude;
                    if (perpSq <= 2.35f * 2.35f)
                    {
                        AudioClip whiz = TacticalAudioBank.GetBulletWhizClip();
                        if (whiz != null) AudioSource.PlayClipAtPoint(whiz, playerTarget.position + Vector3.up * 1.5f, 0.48f);
                    }
                }
            }
        }

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzle, endPoint, hitNormal, hasHit);
        handMount?.TriggerShotKick(1.0f);
        if (distSq <= 18f * 18f)
        {
            pool.EjectCasing(muzzle - transform.forward * 0.24f, transform.rotation);
        }

        bool suppressOpenCityMuzzleLight = ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.Mode == MatchMode.OpenCity;
        if (muzzleLight != null && !suppressOpenCityMuzzleLight && distSq <= 20f * 20f)
        {
            muzzleLight.enabled = true;
            muzzleLightTimer = 0.045f;
        }

        if (spatialAudio != null)
        {
            spatialAudio.pitch = Random.Range(0.92f, 1.05f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetRifleShotClip(), 0.72f);
        }

        if (CurrentAmmo <= 0)
        {
            StartReload();
        }
    }

    private void UpdateFootsteps(float dt)
    {
        if (spatialAudio == null) return;
        if (playerTarget != null && (playerTarget.position - transform.position).sqrMagnitude > 26f * 26f)
        {
            footstepDistance = 0f;
            return;
        }
        if (airborneTimer > 0.15f)
        {
            footstepDistance = 0f;
            return;
        }

        float horizSpeed = Mathf.Sqrt(animSmoothVel.x * animSmoothVel.x + animSmoothVel.z * animSmoothVel.z);
        if (horizSpeed < 0.6f)
        {
            footstepDistance = 0f;
            return;
        }

        footstepDistance += horizSpeed * dt;
        float strideDist;
        float volume;
        if (horizSpeed >= 4.4f)
        {
            strideDist = 2.05f;
            volume = 0.50f;
        }
        else if (horizSpeed >= 2.9f)
        {
            strideDist = 1.65f;
            volume = 0.34f;
        }
        else
        {
            strideDist = 1.30f;
            volume = 0.20f;
        }

        if (footstepDistance >= strideDist)
        {
            footstepDistance -= strideDist;
            AudioClip clip = TacticalAudioBank.GetFootstepClip(footstepVariant++);
            if (clip != null)
            {
                spatialAudio.pitch = Random.Range(0.90f, 1.10f);
                spatialAudio.PlayOneShot(clip, volume);
            }
        }
    }

    private float blindUntilTime;

    /// <summary>Flashbang portlashi botni vaqtincha ko'r qiladi (o'q uzish to'xtaydi).</summary>
    public void BlindFor(float seconds)
    {
        if (seconds <= 0f || IsDead) return;
        blindUntilTime = Mathf.Max(blindUntilTime, Time.time + seconds);
    }

    private bool CanSeePlayer(out float dist, out Vector3 flatDir)
    {
        dist = 999f;
        flatDir = transform.forward;
        if (playerTarget == null) return false;

        Vector3 delta = playerTarget.position - transform.position;
        if (Mathf.Abs(delta.y) > 18f) return false;
        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        dist = flat.magnitude;
        if (dist > 45f || dist < 0.12f)
        {
            cachedLosResult = false;
            return false;
        }

        flatDir = flat / dist;
        if (Time.time < losNextCheckTime)
        {
            return cachedLosResult;
        }
        losNextCheckTime = Time.time + 0.15f;

        Vector3 eyeOrigin = transform.position + Vector3.up * (IsCrouching ? 1.08f : 1.48f);
        Vector3 targetChest = playerTarget.position + Vector3.up * 1.35f;
        Vector3 rayDir = targetChest - eyeOrigin;
        float rayLen = rayDir.magnitude;
        if (rayLen < 0.2f)
        {
            cachedLosResult = true;
            return true;
        }

        // Tutun parda ichini bot KO'RMAYDI (smoke granata):
        if (TacticalSmokeClouds.IsLineBlocked(eyeOrigin, targetChest))
        {
            cachedLosResult = false;
            return false;
        }

        if (TryClosestRaycast(eyeOrigin, rayDir / rayLen, rayLen, out RaycastHit hit))
        {
            EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
            cachedLosResult = hit.transform.IsChildOf(playerTarget) ||
                              (drivenCar != null && hit.transform.IsChildOf(drivenCar.transform));
            return cachedLosResult;
        }

        cachedLosResult = true;
        return true;
    }

    private bool TryClosestRaycast(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit closest)
    {
        closest = default;
        int count = Physics.RaycastNonAlloc(origin, dir, RayHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = RayHits[i];
            if (h.collider == null || h.transform.IsChildOf(transform)) continue;
            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                closest = h;
                found = true;
            }
        }
        return found;
    }

    private void UpdateAnimator(bool aiming, float dt)
    {
        if (animator == null) return;
        if (strideRateVariance <= 0.01f) strideRateVariance = Random.Range(0.93f, 1.07f);

        Vector3 localVel = transform.InverseTransformDirection(animSmoothVel);
        float speed = Mathf.Sqrt(animSmoothVel.x * animSmoothVel.x + animSmoothVel.z * animSmoothVel.z);
        bool grounded = airborneTimer < 0.22f;

        // 3 pog'onali qadamga 1:1 moslangan tezlik xaritasi (oyoq sirpanmaydi va Walk -> Run -> Sprint tabiiy o'tadi!):
        const float walkRef = 2.05f;
        const float runRef = 3.60f;
        const float sprintRef = 4.90f;
        float moveX;
        float moveZ;
        if (IsCrouching)
        {
            moveX = Mathf.Clamp(localVel.x / Mathf.Max(0.4f, CrouchSpeed), -1f, 1f);
            moveZ = Mathf.Clamp(localVel.z / Mathf.Max(0.4f, CrouchSpeed), -1f, 1f);
        }
        else if (speed <= walkRef)
        {
            float s = 0.50f / walkRef;
            moveX = localVel.x * s;
            moveZ = localVel.z * s;
        }
        else if (speed <= runRef || aiming)
        {
            float t = Mathf.InverseLerp(walkRef, runRef, speed);
            float mag = Mathf.Lerp(0.50f, 1.0f, t);
            Vector2 dir = new Vector2(localVel.x, localVel.z).normalized;
            moveX = dir.x * mag;
            moveZ = dir.y * mag;
        }
        else
        {
            float t = Mathf.InverseLerp(runRef, sprintRef, speed);
            float mag = Mathf.Lerp(1.0f, 1.75f, t);
            Vector2 dir = new Vector2(localVel.x, localVel.z).normalized;
            moveX = dir.x * mag;
            moveZ = dir.y * mag;
        }

        float curYaw = transform.eulerAngles.y;
        float yawVel = Mathf.DeltaAngle(prevBotYaw, curYaw) / Mathf.Max(0.005f, dt);
        prevBotYaw = curYaw;
        bool spinInPlace = grounded && !IsDead && !IsTalking && !IsCrouching && speed < 0.20f;

        animator.SetFloat(MoveXHash, moveX, 0.14f, dt);
        animator.SetFloat(MoveZHash, moveZ, 0.14f, dt);
        animator.SetFloat(SpeedHash, speed, 0.10f, dt);
        animator.SetFloat(VerticalVelHash, grounded ? 0f : verticalVel);
        animator.SetBool(IsGroundedHash, grounded);
        animator.SetBool(IsCrouchingHash, IsCrouching);
        animator.SetBool(IsAimingHash, aiming);
        animator.SetBool(TurnLeftHash, spinInPlace && yawVel < -105f);
        animator.SetBool(TurnRightHash, spinInPlace && yawVel > 105f);

        // Askarlar yerga qarab qolmasligi uchun yuqori tana, bosh va qurol stvolini to'g'ri nishonga yo'naltiramiz:
        if (handMount != null && !IsDead && !IsTalking)
        {
            handMount.EnableUpperBodyAimLookAt = true;
            handMount.IsAimingStance = aiming;
            if (aiming && playerTarget != null)
            {
                handMount.AimLookAtWorldPos = playerTarget.position + Vector3.up * 1.32f;
            }
            else if (alertTimer > 0f && lastKnownPlayerPos.sqrMagnitude > 0.1f)
            {
                handMount.AimLookAtWorldPos = lastKnownPlayerPos + Vector3.up * 1.35f;
            }
            else
            {
                Vector3 fwdFlat = transform.forward;
                fwdFlat.y = 0f;
                if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = Vector3.forward;
                handMount.AimLookAtWorldPos = transform.position + Vector3.up * 1.48f + fwdFlat.normalized * 16f;
            }
        }

        // Yugurish va burilishda jonli tana og'ishi (robotdek tik qotib qolmasligi uchun):
        if (visualRoot != null && !IsDead && (ragdollController == null || !ragdollController.IsRagdollActive))
        {
            float targetLean = (grounded && speed > 1.2f)
                ? Mathf.Clamp(-localVel.x * 1.45f - yawVel * 0.018f, -5.5f, 5.5f)
                : 0f;
            visualLeanRoll = Mathf.Lerp(visualLeanRoll, targetLean, Mathf.Clamp01(dt * 8f));
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, visualLeanRoll);
        }

        if (!IsDead && !IsTalking && grounded && speed > 0.25f)
        {
            float baseRate = speed > runRef ? Mathf.Clamp(speed / sprintRef, 0.94f, 1.12f) : 1.0f;
            animator.speed = baseRate * strideRateVariance;
        }
        else
        {
            animator.speed = 1.0f;
        }
    }

    private void UpdateHitboxPose(bool crouching)
    {
        if (bodyCollider != null)
        {
            bodyCollider.height = crouching ? 1.02f : 1.42f;
            bodyCollider.center = new Vector3(0f, crouching ? 0.51f : 0.71f, 0f);
        }
        if (headCollider != null)
        {
            headCollider.center = new Vector3(0f, crouching ? 1.15f : 1.62f, 0f);
        }
    }

    private void PickNextPatrolPoint()
    {
        if (IsCampaignBot)
        {
            float minRad = Mathf.Min(1.2f, campaignGuardRadius * 0.5f);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float rad = Random.Range(minRad, campaignGuardRadius);
                Vector3 cand = new Vector3(
                    campaignGuardCenter.x + Mathf.Cos(angle) * rad,
                    campaignGuardCenter.y,
                    campaignGuardCenter.z + Mathf.Sin(angle) * rad);

                if (!Physics.CheckCapsule(
                        cand + Vector3.up * 0.48f,
                        cand + Vector3.up * 1.55f,
                        0.45f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                {
                    patrolTarget = cand;
                    return;
                }
            }

            patrolTarget = campaignGuardCenter;
            return;
        }

        int idx = Random.Range(0, PatrolPoints.Length);
        Vector3 pt = PatrolPoints[idx];
        if ((pt - transform.position).sqrMagnitude < 9f)
        {
            idx = (idx + 1) % PatrolPoints.Length;
            pt = PatrolPoints[idx];
        }
        patrolTarget = pt;
    }

    private void TeleportBot(Vector3 pos, float yaw, bool enableControllerAfter)
    {
        if (controller != null) controller.enabled = false;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        moveVel = Vector3.zero;
        actualMoveVel = Vector3.zero;
        animSmoothVel = Vector3.zero;
        verticalVel = 0f;
        airborneTimer = 0f;
        if (controller != null) controller.enabled = enableControllerAfter;
    }

    private void UpdateDeathKnockback(float dt)
    {
        deathKnockElapsed += dt;

        if (deathKnockElapsed < 0.25f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, deathTargetRot, Mathf.Clamp01(dt * 16f));
        }

        Vector3 pos = transform.position;
        Vector3 horizVel = new Vector3(deathKnockVel.x, 0f, deathKnockVel.z);
        float horizSpeed = horizVel.magnitude;

        if (horizSpeed > 0.02f)
        {
            Vector3 horizDir = horizVel / horizSpeed;
            float stepDist = horizSpeed * dt;

            int hitCount = Physics.SphereCastNonAlloc(
                pos + Vector3.up * 0.85f,
                0.36f,
                horizDir,
                RayHits,
                stepDist + 0.14f,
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
                pos += horizDir * Mathf.Max(0f, bestDist - 0.12f);
                Vector3 slide = Vector3.ProjectOnPlane(horizVel, bestNormal);
                slide.y = 0f;
                slide *= 0.28f;
                deathKnockVel.x = slide.x;
                deathKnockVel.z = slide.z;
            }
            else
            {
                pos += horizDir * stepDist;
            }
        }

        float groundY = SampleDeathGroundY(pos);
        deathFloorY = groundY;
        deathKnockVel.y -= 17.5f * dt;
        pos.y += deathKnockVel.y * dt;

        if (pos.y <= groundY)
        {
            pos.y = groundY;
            deathKnockVel.y = 0f;
            if (!deathLanded && spatialAudio != null)
            {
                spatialAudio.pitch = Random.Range(0.90f, 1.06f);
                spatialAudio.PlayOneShot(TacticalAudioBank.GetBodyFallClip(), 0.72f);
            }
            deathLanded = true;

            float groundDrag = Mathf.Exp(-7.8f * dt);
            deathKnockVel.x *= groundDrag;
            deathKnockVel.z *= groundDrag;

            float remHorizSq = deathKnockVel.x * deathKnockVel.x + deathKnockVel.z * deathKnockVel.z;
            if (deathPendingBlood && (remHorizSq < 3.2f || deathKnockElapsed > 0.45f))
            {
                deathPendingBlood = false;
                BallisticPool.GetOrCreate().SpawnFloorBloodPool(
                    new Vector3(pos.x, groundY + 0.02f, pos.z),
                    deathWasHeadshot ? 0.85f : 0.68f);
            }
        }
        else
        {
            float airDrag = Mathf.Exp(-1.5f * dt);
            deathKnockVel.x *= airDrag;
            deathKnockVel.z *= airDrag;
        }

        transform.position = pos;

        float finalHorizSq = deathKnockVel.x * deathKnockVel.x + deathKnockVel.z * deathKnockVel.z;
        if ((deathLanded && (finalHorizSq < 0.015f || deathKnockElapsed >= 2.4f)) || deathKnockElapsed >= 4.2f)
        {
            pos.y = groundY;
            transform.position = pos;
            if (deathPendingBlood)
            {
                deathPendingBlood = false;
                BallisticPool.GetOrCreate().SpawnFloorBloodPool(
                    new Vector3(pos.x, groundY + 0.045f, pos.z),
                    deathWasHeadshot ? 0.85f : 0.68f);
            }
            deathKnockActive = false;
            deathKnockVel = Vector3.zero;
        }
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

    void LateUpdate()
    {
        if (zoneStreamingCulled || !IsDead || corpseFrozen || visualRoot == null) return;
        // Ragdoll faol bo'lganda Animator.Update(0) va ClampSoldierCorpseAboveFloor chaqirilmaydi (aks holda askar tik qotib qoladi!):
        if (ragdollController != null && ragdollController.IsRagdollActive) return;
        float dt = Time.deltaTime;
        deadElapsed += dt;
        bool deathClipFinished = true;
        if (animator != null && animator.isActiveAndEnabled)
        {
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
            bool inDeathState = !animator.IsInTransition(0) && (st.IsName("Death") || st.IsName("DeathBack"));
            deathClipFinished = (inDeathState && st.normalizedTime >= 0.98f) || deadElapsed >= 6.5f;
        }
        if (deathKnockActive || !deathClipFinished || deathSettleTimer > 0f)
        {
            if (deathSettleTimer > 0f) deathSettleTimer -= dt;
            ClampSoldierCorpseAboveFloor(deathFloorY + 0.035f);
            return;
        }

        if (animator != null) animator.Update(0f);
        ClampSoldierCorpseAboveFloor(deathFloorY + 0.035f);
        corpseFrozen = true;
        if (animator != null) animator.enabled = false;
        if (handMount != null) handMount.enabled = false;
    }

    private void ClampSoldierCorpseAboveFloor(float surfaceY)
    {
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
        if (!checkedBones && cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null || !r.enabled) continue;
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
            }
        }
        if (minY < float.MaxValue && minY < surfaceY)
        {
            float lift = Mathf.Min(0.45f, surfaceY - minY);
            visualRoot.localPosition = visualBaseLocalPos + new Vector3(0f, lift, 0f);
        }
    }

    private void SetHitboxesActive(bool active)
    {
        if (hitboxes == null) return;
        for (int i = 0; i < hitboxes.Length; i++)
        {
            if (hitboxes[i] != null) hitboxes[i].enabled = active;
        }
    }
}
