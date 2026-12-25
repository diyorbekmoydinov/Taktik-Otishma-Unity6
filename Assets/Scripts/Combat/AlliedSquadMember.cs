using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Haqiqiy Call of Duty / Black Hawk Down darajasidagi Ittifoqchi Harbiy Askarlar Otryadi:
/// - Qurol stvoli, bosh va ko'krak WeaponHandMount AimLookAt orqali DOIMO to'g'ri nishonga qaratiladi (yerga qarab otmaydi!)
/// - O'yinchining yonida yopishib yugurmaydi: oldinga taktik sakrash (Bounding Overwatch), real panaga o'tish (Cover),
///   cho'kkalab o'qlash, chiqib nishonga olish va dushmanni qanotdan aylanib o'tish (Flank Assault) bilan jang qiladi!
/// - O'yinchi vertolyotga o'tirganda avtomatik chap va o'ng kabina eshiklariga (Door Gunner) chiqib o'tiradi:
///   siz vertolyotni boshqarasiz, ular eshikdan yerdagi va havodagi dushmanlarga qizg'in o't ochib turishadi!
/// </summary>
public class AlliedSquadMember : MonoBehaviour
{
    public enum SquadOrderType
    {
        Advance,
        HoldPosition,
        FlankAssault
    }

    private enum AllyTacticState
    {
        BoundingOverwatch,
        HoldOverwatchScan,
        MoveToCover,
        CoverPeekFire,
        FlankAssault,
        HeliDoorGunner,
        CarPassenger
    }

    public static readonly List<AlliedSquadMember> ActiveAllies = new List<AlliedSquadMember>(8);
    public static SquadOrderType CurrentSquadOrder { get; private set; } = SquadOrderType.Advance;
    public static Vector3 HoldOrderAnchor { get; private set; }
    public static bool HasHoldOrderAnchor { get; private set; }

    private static GameObject holdWaypointRingObj;
    private static Material cachedAllyDownedMat;
    private static Material cachedOrderRingMat;
    private static Texture2D hudSolidTex;
    private static GUIStyle hudOrderStyle;
    private static GUIStyle hudReviveStyle;
    private static string orderBannerText = string.Empty;
    private static float orderBannerTimer;

    private static readonly string[] Callsigns = { "ALFA-1 (BO'RI)", "ALFA-2 (LOCHIN)", "ALFA-3 (BURGUT)", "ALFA-4 (SHUNQOR)" };
    // Vertolyot chap va o'ng ochiq eshiklari ichidagi o't ochish o'rinlari (visualPivot lokal koordinatalari):
    private static readonly Vector3[] HeliDoorLocalPos =
    {
        new Vector3(-1.42f, 0.94f,  2.05f), // Chap old eshik o'qchisi (Black Hawk door gunner)
        new Vector3( 1.42f, 0.94f,  2.05f), // O'ng old eshik o'qchisi
        new Vector3(-1.38f, 0.94f,  0.65f), // Chap orqa eshik o'qchisi
        new Vector3( 1.38f, 0.94f,  0.65f)  // O'ng orqa eshik o'qchisi
    };
    private static readonly float[] HeliDoorBaseYaw = { -70f, 70f, -98f, 98f };
    private static readonly RaycastHit[] RayBuf = new RaycastHit[16];
    private static Material cachedAllyBeaconMat;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int FireTriggerHash = Animator.StringToHash("Fire");
    private static readonly int ReloadTriggerHash = Animator.StringToHash("Reload");

    public string Callsign { get; private set; } = "ALFA-1";
    public bool IsAlive { get; private set; } = true;
    public bool IsDowned { get; private set; }
    public float MaxHealth { get; private set; } = 140f;
    public float CurrentHealth { get; private set; } = 140f;
    public float Health01 => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, MaxHealth));
    public bool IsMountedInHelicopter => tacticState == AllyTacticState.HeliDoorGunner && mountedHeli != null;
    public bool IsMountedInCar => tacticState == AllyTacticState.CarPassenger && mountedCar != null;
    public bool IsMountedInAnyVehicle => IsMountedInHelicopter || IsMountedInCar;

    private int slotIndex;
    private Transform playerTarget;
    private Transform visualRoot;
    private Renderer iffBeaconRenderer;
    private float regenDelayTimer;
    private float downedRecoverTimer;
    private CharacterController controller;
    private Animator animator;
    private WeaponHandMount handMount;
    private Transform muzzlePoint;
    private Light muzzleLight;
    private AudioSource spatialAudio;
    private NavMeshPath navPath;
    private float navRefreshTimer;
    private Vector3 cachedNavDir;

    private AllyTacticState tacticState = AllyTacticState.BoundingOverwatch;
    private Vector3 tacticalMoveGoal;
    private Vector3 coverGoalPos;
    private float stateTimer;
    private float peekCycleTimer;
    private bool isPeekingOut = true;
    private float scanPhase;
    private float visualLeanRoll;
    private float prevYaw;

    private Vector3 moveVel;
    private float verticalVel;
    private Vector3 smoothAimWorldPos;
    private float muzzleFlashTimer;
    private float targetScanTimer;
    private float burstTimer;
    private int burstShotsLeft;
    private int ammoInMag = 30;
    private bool isReloading;
    private float reloadTimer;
    private float footstepAccum;
    private int stepIdx;
    private float flankSideSign = 1f;
    private Vector3 lastProgressPos;
    private float stuckCheckTimer = 0.65f;
    private float missileInterruptTimer;
    private Vector3 cachedOpenLookDir = Vector3.forward;
    private float openLookRefreshTimer;

    // Vertolyot eshik o'qchisi va Mashina yo'lovchisi bog'lanishlari:
    private FlyableHelicopterController mountedHeli;
    private Transform mountedHeliPivot;
    private EscapeCarController mountedCar;
    private Transform mountedCarPivot;
    private float carSeatBaseYaw;
    private float doorCurrentYawOffset;

    // Nishon turlari:
    private Transform currentEnemyTransform;
    private HomingSamMissile currentEnemyMissile;
    private HostileAirRocket currentEnemyAirRocket;
    private ArenaBotAgent currentEnemyBot;
    private LabMonsterAgent currentEnemyMonster;
    private FlyingCombatDrone currentEnemyDrone;
    private AutomatedSentryTurret currentEnemyTurret;
    private IDamageable currentEnemyDamageable;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveAllies.Clear();
        CurrentSquadOrder = SquadOrderType.Advance;
        HasHoldOrderAnchor = false;
        holdWaypointRingObj = null;
        cachedAllyBeaconMat = null;
        cachedAllyDownedMat = null;
        cachedOrderRingMat = null;
        hudSolidTex = null;
        hudOrderStyle = null;
        hudReviveStyle = null;
        orderBannerText = string.Empty;
        orderBannerTimer = 0f;
    }

    void OnEnable()
    {
        if (!ActiveAllies.Contains(this)) ActiveAllies.Add(this);
    }

    void OnDisable()
    {
        ActiveAllies.Remove(this);
    }

    public static void ClearAllAllies()
    {
        for (int i = ActiveAllies.Count - 1; i >= 0; i--)
        {
            if (ActiveAllies[i] != null) Destroy(ActiveAllies[i].gameObject);
        }
        ActiveAllies.Clear();
        CurrentSquadOrder = SquadOrderType.Advance;
        HasHoldOrderAnchor = false;
        orderBannerTimer = 0f;
        if (holdWaypointRingObj != null)
        {
            Destroy(holdWaypointRingObj);
            holdWaypointRingObj = null;
        }
    }

    public static AlliedSquadMember FindClosestTargetableAlly(Vector3 fromPos, float maxDist)
    {
        AlliedSquadMember best = null;
        float bestSq = maxDist * maxDist;
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember a = ActiveAllies[i];
            if (a == null || !a.IsAlive || a.IsDowned || a.IsMountedInAnyVehicle) continue;
            float dSq = (a.transform.position - fromPos).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = a;
            }
        }
        return best;
    }

    public static void IssueSquadOrder(SquadOrderType order, Vector3 anchorPos = default)
    {
        CurrentSquadOrder = order;
        if (order == SquadOrderType.HoldPosition)
        {
            HoldOrderAnchor = anchorPos;
            HasHoldOrderAnchor = true;
            UpdateHoldWaypointMarker(anchorPos, true);
            orderBannerText = "OTRYAD [F2]: POZITSIYANI USHLANG";
        }
        else if (order == SquadOrderType.FlankAssault)
        {
            HasHoldOrderAnchor = false;
            UpdateHoldWaypointMarker(Vector3.zero, false);
            orderBannerText = "OTRYAD [F3]: QANOTDAN HUJUM";
        }
        else
        {
            HasHoldOrderAnchor = false;
            UpdateHoldWaypointMarker(Vector3.zero, false);
            orderBannerText = "OTRYAD [F1]: OLDINGA HARAKAT";
        }
        orderBannerTimer = 3.2f;

        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember ally = ActiveAllies[i];
            if (ally != null && ally.IsAlive && !ally.IsDowned && !ally.IsMountedInAnyVehicle)
            {
                ally.OnSquadOrderChanged(order);
            }
        }
    }

    private static void UpdateHoldWaypointMarker(Vector3 worldPos, bool show)
    {
        if (!show)
        {
            if (holdWaypointRingObj != null) holdWaypointRingObj.SetActive(false);
            return;
        }
        if (cachedOrderRingMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedOrderRingMat = new Material(sh) { color = new Color(0.16f, 0.90f, 1.0f) };
            cachedOrderRingMat.EnableKeyword("_EMISSION");
            if (cachedOrderRingMat.HasProperty("_EmissionColor"))
            {
                cachedOrderRingMat.SetColor("_EmissionColor", new Color(0.14f, 0.88f, 1.0f) * 4.2f);
            }
        }
        if (holdWaypointRingObj == null)
        {
            holdWaypointRingObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            holdWaypointRingObj.name = "SquadHoldWaypointRing";
            Destroy(holdWaypointRingObj.GetComponent<Collider>());
            holdWaypointRingObj.transform.localScale = new Vector3(1.85f, 0.03f, 1.85f);
            Renderer r = holdWaypointRingObj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = cachedOrderRingMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        holdWaypointRingObj.transform.position = worldPos + Vector3.up * 0.05f;
        holdWaypointRingObj.SetActive(true);
    }

    private void OnSquadOrderChanged(SquadOrderType order)
    {
        if (order == SquadOrderType.HoldPosition && HasHoldOrderAnchor)
        {
            float side = (slotIndex % 2 == 0) ? -1f : 1f;
            Vector3 spread = new Vector3(side * (2.2f + (slotIndex / 2) * 1.4f), 0f, (slotIndex % 2 == 0) ? 0.9f : -0.9f);
            tacticalMoveGoal = ClampWaypointInsideRoom(HoldOrderAnchor, HoldOrderAnchor + spread, 1.5f);
            tacticState = AllyTacticState.BoundingOverwatch;
            stateTimer = 4.5f;
        }
        else if (order == SquadOrderType.FlankAssault)
        {
            flankSideSign = (slotIndex % 2 == 0) ? -1f : 1f;
            if (IsCurrentTargetValid() && currentEnemyTransform != null)
            {
                Vector3 toE = currentEnemyTransform.position - transform.position;
                toE.y = 0f;
                tacticalMoveGoal = PickFlankPoint(currentEnemyTransform.position, toE.sqrMagnitude > 0.01f ? toE.normalized : transform.forward);
                tacticState = AllyTacticState.FlankAssault;
                stateTimer = 4.2f;
            }
            else
            {
                PickNextBoundingOverwatchPoint();
            }
        }
        else
        {
            PickNextBoundingOverwatchPoint();
        }
    }

    public void ApplyEnemyDamage(float amount, Vector3 hitPoint)
    {
        if (!IsAlive || IsDowned || amount <= 0f) return;
        if (IsMountedInAnyVehicle)
        {
            // Vertolyot yoki mashina zirhi zarbaning asosiy qismini yutadi:
            CurrentHealth = Mathf.Max(MaxHealth * 0.35f, CurrentHealth - amount * 0.25f);
            regenDelayTimer = 5.0f;
            return;
        }

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        regenDelayTimer = 6.5f;
        TacticalVfxBank.SpawnBulletImpact(hitPoint.sqrMagnitude > 0.01f ? hitPoint : (transform.position + Vector3.up * 1.25f), Vector3.up, isMetal: true, scale: 0.65f);

        if (CurrentHealth <= 0f)
        {
            EnterDownedState();
        }
    }

    private void EnterDownedState()
    {
        IsDowned = true;
        downedRecoverTimer = 22f;
        burstShotsLeft = 0;
        isReloading = false;
        moveVel = Vector3.zero;
        if (iffBeaconRenderer != null && cachedAllyDownedMat != null)
        {
            iffBeaconRenderer.sharedMaterial = cachedAllyDownedMat;
        }
    }

    public void ReviveAlly(bool byPlayer)
    {
        IsDowned = false;
        CurrentHealth = MaxHealth;
        regenDelayTimer = 0f;
        downedRecoverTimer = 0f;
        if (iffBeaconRenderer != null && cachedAllyBeaconMat != null)
        {
            iffBeaconRenderer.sharedMaterial = cachedAllyBeaconMat;
        }
        if (byPlayer && spatialAudio != null)
        {
            AudioClip clip = TacticalAudioBank.GetReloadBoltRackClip(WeaponId.ACR);
            if (clip != null) spatialAudio.PlayOneShot(clip, 0.85f);
        }
        PickNextBoundingOverwatchPoint();
    }

    private static Vector3 FindVerifiedFloorNear(Vector3 anchorPos, Vector3 right, Vector3 forward, float sideSign, float sideDist, float fwdDist)
    {
        Vector3[] offsets =
        {
            right * (sideSign * sideDist) + forward * fwdDist,
            right * (sideSign * Mathf.Min(sideDist, 1.8f)) + forward * Mathf.Clamp(fwdDist, -1.8f, 1.8f),
            right * (-sideSign * 1.6f) - forward * 1.4f,
            -forward * 2.0f,
            forward * 1.8f,
            Vector3.zero
        };

        Vector3 anchorEye = anchorPos + Vector3.up * 1.1f;
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 cand = anchorPos + offsets[i];
            Vector3 seg = (cand + Vector3.up * 1.1f) - anchorEye;
            float segLen = seg.magnitude;
            if (segLen > 0.25f)
            {
                if (Physics.Raycast(anchorEye, seg / segLen, segLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
            }

            if (Physics.Raycast(cand + Vector3.up * 2.2f, Vector3.down, out RaycastHit gHit, 7.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(gHit.point.y - anchorPos.y) <= 4.5f)
                {
                    return new Vector3(cand.x, gHit.point.y + 0.08f, cand.z);
                }
            }
        }

        if (Physics.Raycast(anchorPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit fallbackHit, 9.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return new Vector3(anchorPos.x, fallbackHit.point.y + 0.08f, anchorPos.z);
        }
        return new Vector3(anchorPos.x, anchorPos.y + 0.08f, anchorPos.z);
    }

    public void SnapToSafeGroundNearPlayer()
    {
        if (playerTarget == null || IsMountedInAnyVehicle) return;
        Vector3 safePos = FindVerifiedFloorNear(
            playerTarget.position,
            playerTarget.right,
            playerTarget.forward,
            flankSideSign,
            2.2f,
            -2.0f);
        if (controller != null) controller.enabled = false;
        transform.position = safePos;
        if (controller != null) controller.enabled = true;
        lastProgressPos = safePos;
        moveVel = Vector3.zero;
        verticalVel = -1f;
        PickNextBoundingOverwatchPoint();
    }

    public static void SpawnSquadForPlayer(Transform playerTr, int count = 2)
    {
        ClearAllAllies();
        if (playerTr == null || count <= 0) return;

        int clamped = Mathf.Clamp(count, 1, 4);
        for (int i = 0; i < clamped; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float distSide = 2.6f + (i / 2) * 1.6f;
            float distFwd = 2.2f - (i / 2) * 3.4f;
            Vector3 spawnPos = FindVerifiedFloorNear(playerTr.position, playerTr.right, playerTr.forward, side, distSide, distFwd);

            GameObject go = new GameObject("AlliedSoldier_" + (i + 1));
            AlliedSquadMember ally = go.AddComponent<AlliedSquadMember>();
            ally.Initialize(Callsigns[i % Callsigns.Length], i, spawnPos, playerTr.eulerAngles.y, playerTr);
        }
    }

    /// <summary>
    /// O'yinchi vertolyotga chiqqanda barcha ittifoqchi askarlar vertolyotning chap va o'ng eshiklariga o'tirib o't ochishga tayyorlanadi!
    /// </summary>
    public static void BoardHelicopterSquad(FlyableHelicopterController heli, Transform heliVisualPivot)
    {
        if (heli == null) return;
        if (ActiveAllies.Count == 0)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) SpawnSquadForPlayer(pm.transform, 2);
        }
        Transform mountParent = heliVisualPivot != null ? heliVisualPivot : heli.transform;
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember ally = ActiveAllies[i];
            if (ally != null && ally.IsAlive)
            {
                ally.BoardHelicopter(heli, mountParent, i);
            }
        }
    }

    /// <summary>
    /// O'yinchi vertolyotdan tushganda otryad ham yerga tushib taktik mudofaa egallaydi.
    /// </summary>
    public static void DismountHelicopterSquad(Vector3 heliWorldPos, Vector3 heliForward)
    {
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember ally = ActiveAllies[i];
            if (ally != null && ally.IsMountedInHelicopter)
            {
                ally.DismountHelicopter(heliWorldPos, heliForward, i);
            }
        }
    }

    /// <summary>
    /// O'yinchi qanday mashinaga yoki yuk mashinasiga chiqsa, ittifoqchi askarlar ham o'sha mashinaga o'tiradi va yo'lda otishib ketadi!
    /// </summary>
    public static void BoardCarSquad(EscapeCarController car)
    {
        if (car == null) return;
        if (ActiveAllies.Count == 0)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) SpawnSquadForPlayer(pm.transform, 2);
        }
        Transform mountParent = car.VisualChassisPivot != null ? car.VisualChassisPivot : car.transform;
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember ally = ActiveAllies[i];
            if (ally != null && ally.IsAlive)
            {
                ally.BoardCar(car, mountParent, i);
            }
        }
    }

    /// <summary>
    /// O'yinchi mashinadan tushganda otryad ham mashina yoniga tushadi.
    /// </summary>
    public static void DismountCarSquad(Vector3 carWorldPos, Vector3 carForward)
    {
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember ally = ActiveAllies[i];
            if (ally != null && ally.IsMountedInCar)
            {
                ally.DismountCar(carWorldPos, carForward, i);
            }
        }
    }

    public void Initialize(string callsign, int slot, Vector3 spawnPos, float yawDeg, Transform playerTr)
    {
        Callsign = callsign;
        slotIndex = slot;
        playerTarget = playerTr;
        flankSideSign = (slot % 2 == 0) ? -1f : 1f;
        scanPhase = slot * 2.1f;
        navPath = new NavMeshPath();

        gameObject.layer = 2; // Ignore Raycast: o'yinchi o'qlari do'stona askarga tegmaydi
        Vector3 safeSpawn = PushAwayFromNearbyWalls(spawnPos, 1.05f);
        transform.position = safeSpawn;
        lastProgressPos = safeSpawn;
        transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        prevYaw = yawDeg;
        cachedOpenLookDir = transform.forward;
        smoothAimWorldPos = safeSpawn + Vector3.up * 1.48f + transform.forward * 16f;

        controller = gameObject.AddComponent<CharacterController>();
        controller.radius = 0.36f;
        controller.height = 1.80f;
        controller.center = new Vector3(0f, 0.90f, 0f);
        controller.stepOffset = 0.42f;
        controller.slopeLimit = 48f;
        controller.skinWidth = 0.04f;

        if (playerTr != null)
        {
            CharacterController pcc = playerTr.GetComponent<CharacterController>();
            if (pcc != null) Physics.IgnoreCollision(controller, pcc, true);
        }

        BuildVisual();

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 0.90f;
        spatialAudio.minDistance = 6.0f;
        spatialAudio.maxDistance = 56.0f;
        spatialAudio.rolloffMode = AudioRolloffMode.Linear;
        spatialAudio.dopplerLevel = 0f;

        PickNextBoundingOverwatchPoint();
    }

    public void BoardHelicopter(FlyableHelicopterController heli, Transform heliVisualPivot, int seatIdx)
    {
        mountedHeli = heli;
        mountedHeliPivot = heliVisualPivot;
        if (IsDowned) ReviveAlly(false);
        tacticState = AllyTacticState.HeliDoorGunner;
        doorCurrentYawOffset = 0f;
        moveVel = Vector3.zero;
        verticalVel = 0f;
        isReloading = false;
        ammoInMag = 80;
        burstShotsLeft = 0;
        burstTimer = 0.16f;
        if (spatialAudio != null) spatialAudio.spatialBlend = 0.50f;

        if (controller != null) controller.enabled = false;
        transform.SetParent(mountedHeliPivot, false);

        int idx = Mathf.Abs(seatIdx) % HeliDoorLocalPos.Length;
        transform.localPosition = HeliDoorLocalPos[idx];
        transform.localRotation = Quaternion.Euler(0f, HeliDoorBaseYaw[idx], 0f);
        if (visualRoot != null) visualRoot.localRotation = Quaternion.identity;

        // Vertolyot ichida o'tirgan askarning renderlari doimo yoqiq bo'lsin:
        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].enabled = true;
    }

    public void DismountHelicopter(Vector3 heliWorldPos, Vector3 heliForward, int seatIdx)
    {
        mountedHeli = null;
        mountedHeliPivot = null;
        transform.SetParent(null, true);

        Vector3 flatFwd = new Vector3(heliForward.x, 0f, heliForward.z);
        if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
        flatFwd.Normalize();
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);

        float side = (seatIdx % 2 == 0) ? -1f : 1f;
        Vector3 dropPos = heliWorldPos + flatRight * (side * (4.6f + (seatIdx / 2) * 1.8f)) + flatFwd * (seatIdx % 2 == 0 ? 1.5f : -1.5f);
        if (Physics.Raycast(dropPos + Vector3.up * 8f, Vector3.down, out RaycastHit gHit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            dropPos.y = gHit.point.y + 0.12f;
        }
        else
        {
            dropPos.y = Mathf.Max(0.12f, heliWorldPos.y);
        }

        transform.position = dropPos;
        transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
        if (controller != null) controller.enabled = true;
        if (spatialAudio != null) spatialAudio.spatialBlend = 0.90f;
        tacticState = AllyTacticState.BoundingOverwatch;
        PickNextBoundingOverwatchPoint();
    }

    public void BoardCar(EscapeCarController car, Transform chassisPivot, int seatIdx)
    {
        if (car == null) return;
        mountedHeli = null;
        mountedHeliPivot = null;
        mountedCar = car;
        mountedCarPivot = chassisPivot != null ? chassisPivot : car.transform;
        if (IsDowned) ReviveAlly(false);
        tacticState = AllyTacticState.CarPassenger;
        doorCurrentYawOffset = 0f;
        moveVel = Vector3.zero;
        verticalVel = 0f;
        isReloading = false;
        ammoInMag = 45;
        burstShotsLeft = 0;
        burstTimer = 0.18f;
        if (spatialAudio != null) spatialAudio.spatialBlend = 0.65f;

        if (controller != null) controller.enabled = false;
        transform.SetParent(mountedCarPivot, false);

        Bounds b = car.VehicleLocalBounds;
        int idx = Mathf.Abs(seatIdx) % 4;
        float side = (idx % 2 == 0) ? 1f : -1f; // 0: o'ng old yo'lovchi/kuzov, 1: chap kuzov/orqa, 2: o'ng orqa, 3: chap old
        Vector3 localSeat;
        if (car.IsHeavyTruck)
        {
            float rowZ = (idx < 2) ? Mathf.Clamp(b.center.z - b.extents.z * 0.18f, -1.6f, -0.45f)
                                   : Mathf.Clamp(b.center.z - b.extents.z * 0.56f, -2.9f, -1.55f);
            float seatX = side * Mathf.Clamp(b.extents.x * 0.66f, 0.58f, 0.92f);
            float seatY = Mathf.Clamp(b.min.y + b.size.y * 0.36f, 0.85f, 1.32f);
            localSeat = new Vector3(seatX, seatY, rowZ);
            carSeatBaseYaw = (idx % 2 == 0) ? 84f : -84f;
        }
        else
        {
            // Yengil sport/shahar mashinalarida o'ng yo'lovchi o'rni + orqa chap/o'ng o'rinlar (tashqariga biroz egilib o't ochadi!):
            float rowZ = (idx == 0) ? Mathf.Clamp(b.center.z + 0.10f, -0.25f, 0.55f)
                                    : Mathf.Clamp(b.center.z - 0.72f, -1.15f, -0.35f);
            float seatX = (idx == 0)
                ? Mathf.Clamp(b.extents.x * 0.52f, 0.42f, 0.68f)
                : side * Mathf.Clamp(b.extents.x * 0.54f, 0.44f, 0.70f);
            float seatY = Mathf.Clamp(b.min.y + b.size.y * 0.20f, 0.18f, 0.42f);
            localSeat = new Vector3(seatX, seatY, rowZ);
            carSeatBaseYaw = (idx == 0 || idx % 2 == 0) ? 72f : -72f;
        }

        transform.localPosition = localSeat;
        transform.localRotation = Quaternion.Euler(0f, carSeatBaseYaw, 0f);
        if (visualRoot != null) visualRoot.localRotation = Quaternion.identity;

        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].enabled = true;
    }

    public void DismountCar(Vector3 carWorldPos, Vector3 carForward, int seatIdx)
    {
        mountedCar = null;
        mountedCarPivot = null;
        transform.SetParent(null, true);

        Vector3 flatFwd = new Vector3(carForward.x, 0f, carForward.z);
        if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
        flatFwd.Normalize();
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);

        float side = (seatIdx % 2 == 0) ? 1f : -1f;
        Vector3 dropPos = FindVerifiedFloorNear(carWorldPos, flatRight, flatFwd, side, 2.4f + (seatIdx / 2) * 1.0f, seatIdx < 2 ? 0.6f : -1.8f);

        dropPos = PushAwayFromNearbyWalls(dropPos, 0.9f);
        transform.position = dropPos;
        lastProgressPos = dropPos;
        verticalVel = -1f;
        transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
        if (controller != null) controller.enabled = true;
        if (spatialAudio != null) spatialAudio.spatialBlend = 0.90f;
        tacticState = AllyTacticState.BoundingOverwatch;
        PickNextBoundingOverwatchPoint();
    }

    private void BuildVisual()
    {
        if (cachedAllyBeaconMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedAllyBeaconMat = new Material(sh) { color = new Color(0.18f, 0.90f, 1.0f) };
            cachedAllyBeaconMat.EnableKeyword("_EMISSION");
            if (cachedAllyBeaconMat.HasProperty("_EmissionColor"))
            {
                cachedAllyBeaconMat.SetColor("_EmissionColor", new Color(0.16f, 0.88f, 1.0f) * 3.8f);
            }
        }
        if (cachedAllyDownedMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedAllyDownedMat = new Material(sh) { color = new Color(1.0f, 0.36f, 0.08f) };
            cachedAllyDownedMat.EnableKeyword("_EMISSION");
            if (cachedAllyDownedMat.HasProperty("_EmissionColor"))
            {
                cachedAllyDownedMat.SetColor("_EmissionColor", new Color(1.0f, 0.34f, 0.06f) * 5.2f);
            }
        }

        GameObject soldierPrefab = Resources.Load<GameObject>("Player/SoldierVisual");
        if (soldierPrefab != null)
        {
            GameObject visual = Instantiate(soldierPrefab, transform);
            visual.name = "AllySoldierVisual";
            visual.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visualRoot = visual.transform;

            Collider[] cols = visual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

            Renderer[] rends = visual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = ShadowCastingMode.Off;
                rends[i].lightProbeUsage = LightProbeUsage.Off;
                rends[i].reflectionProbeUsage = ReflectionProbeUsage.Simple;
                Material[] mats = rends[i].materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    if (mats[m].HasProperty("_BaseColor"))
                    {
                        Color cur = mats[m].GetColor("_BaseColor");
                        mats[m].SetColor("_BaseColor", new Color(cur.r * 0.84f, cur.g * 0.95f, Mathf.Min(1f, cur.b * 1.14f), cur.a));
                    }
                }
            }

            animator = visual.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            handMount = visual.GetComponent<WeaponHandMount>();
            string weaponPath = (slotIndex % 2 == 0) ? "Weapons/ACR_Weapon" : "Weapons/M16A3_Weapon";
            GameObject wPrefab = Resources.Load<GameObject>(weaponPath) ?? Resources.Load<GameObject>("Weapons/AK74M_Weapon");
            if (wPrefab != null)
            {
                GameObject wObj = Instantiate(wPrefab);
                wObj.name = "AllyWeapon";
                Collider[] wCols = wObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < wCols.Length; i++) Destroy(wCols[i]);
                SciFiWeapon sw = wObj.GetComponent<SciFiWeapon>();
                if (sw != null) sw.enabled = false;
                Renderer[] wRends = wObj.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < wRends.Length; i++) if (wRends[i] != null) wRends[i].shadowCastingMode = ShadowCastingMode.Off;

                if (handMount != null)
                {
                    handMount.enableToggleKey = false;
                    handMount.EnableIk = true;
                    handMount.EnableUpperBodyAimLookAt = true;
                    handMount.IsAimingStance = true;
                    handMount.EquipWeapon(wObj.transform);
                }
                else
                {
                    wObj.transform.SetParent(visual.transform, false);
                    wObj.transform.localPosition = new Vector3(0.22f, 1.25f, 0.35f);
                }

                muzzlePoint = wObj.transform.Find("MuzzlePoint");
                if (muzzlePoint == null)
                {
                    GameObject mp = new GameObject("MuzzlePoint");
                    mp.transform.SetParent(wObj.transform, false);
                    mp.transform.localPosition = new Vector3(0f, 0.05f, 0.58f);
                    muzzlePoint = mp.transform;
                }

                GameObject mlObj = new GameObject("AllyMuzzleLight");
                mlObj.transform.SetParent(muzzlePoint, false);
                muzzleLight = mlObj.AddComponent<Light>();
                muzzleLight.type = LightType.Point;
                muzzleLight.color = new Color(1.0f, 0.78f, 0.35f);
                muzzleLight.range = 8.5f;
                muzzleLight.intensity = 7f;
                muzzleLight.shadows = LightShadows.None;
                muzzleLight.enabled = false;
            }
        }

        // Bosh ustida nozik havorang IFF do'stlik belgisi:
        GameObject iff = GameObject.CreatePrimitive(PrimitiveType.Cube);
        iff.name = "AllyIffDiamond";
        Destroy(iff.GetComponent<Collider>());
        iff.transform.SetParent(transform, false);
        iff.transform.localPosition = new Vector3(0f, 2.08f, 0f);
        iff.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
        iff.transform.localScale = new Vector3(0.10f, 0.10f, 0.10f);
        Renderer ir = iff.GetComponent<Renderer>();
        if (ir != null)
        {
            ir.sharedMaterial = cachedAllyBeaconMat;
            ir.shadowCastingMode = ShadowCastingMode.Off;
            iffBeaconRenderer = ir;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsOverlayOpen)) return;

        // Faqat 0-slottagi otryad sardori [F1/F2/F3] taktik buyruq tugmalarini o'qiydi:
        if (slotIndex == 0)
        {
            if (orderBannerTimer > 0f) orderBannerTimer = Mathf.Max(0f, orderBannerTimer - dt);
            PollSquadOrderInput(mgr);
        }

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
        }

        if (playerTarget == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) playerTarget = pm.transform;
            else return;
        }

        // Jarohat olgandan 6.5 s o'tgach sog'lik asta-sekin tiklanadi:
        if (!IsDowned && CurrentHealth < MaxHealth)
        {
            regenDelayTimer -= dt;
            if (regenDelayTimer <= 0f)
            {
                CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + 18f * dt);
            }
        }

        // Yaralangan (Downed) holatda cho'kkalab yordam kutadi: [E] bilan o'yinchi tez ko'taradi yoki 22 s da o'zi tiklanadi:
        if (IsDowned)
        {
            UpdateDownedState(dt);
            return;
        }

        // O'qlash taymeri:
        if (isReloading)
        {
            reloadTimer -= dt;
            if (reloadTimer <= 0f)
            {
                isReloading = false;
                ammoInMag = IsMountedInHelicopter ? 80 : (IsMountedInCar ? 45 : 30);
                handMount?.SetReloadState(false, 0f);
            }
            else
            {
                handMount?.SetReloadState(true, 1f - reloadTimer / 2.1f);
            }
        }

        // 1. VERTOLYOT ESHIK O'QCHISI REJIMI (Door Gunner):
        if (tacticState == AllyTacticState.HeliDoorGunner)
        {
            if (mountedHeli == null || !mountedHeli.IsFlying)
            {
                Vector3 fallbackPos = playerTarget != null ? playerTarget.position : transform.position;
                DismountHelicopter(fallbackPos, Vector3.forward, slotIndex);
                return;
            }
            UpdateHeliDoorGunner(dt);
            return;
        }

        // 1.5. MASHINA / YUK MASHINASI YO'LOVCHISI REJIMI (Drive-By Shooter):
        if (tacticState == AllyTacticState.CarPassenger)
        {
            if (mountedCar == null || !mountedCar.IsDriving)
            {
                Vector3 fallbackPos = playerTarget != null ? playerTarget.position : transform.position;
                DismountCar(fallbackPos, Vector3.forward, slotIndex);
                return;
            }
            UpdateCarPassenger(dt);
            return;
        }

        // 2. YERDAGI HAQIQIY TAKTIK ASKAR AI:
        UpdateGroundTacticalSoldier(dt);
    }

    private void PollSquadOrderInput(ArenaMatchManager mgr)
    {
        if (mgr != null && mgr.IsLocalDead) return;
        if (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying) return;
        if (IsMountedInAnyVehicle) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f1Key.wasPressedThisFrame)
        {
            PlayOrderAckBeep();
            IssueSquadOrder(SquadOrderType.Advance);
        }
        else if (kb.f2Key.wasPressedThisFrame)
        {
            Vector3 anchor = playerTarget != null ? playerTarget.position : transform.position;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (Physics.Raycast(r, out RaycastHit hit, 42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    anchor = hit.point;
                }
                else
                {
                    anchor = (playerTarget != null ? playerTarget.position : transform.position) + cam.transform.forward * 10f;
                }
            }
            anchor = ClampWaypointInsideRoom(playerTarget != null ? playerTarget.position : transform.position, anchor, 1.8f);
            PlayOrderAckBeep();
            IssueSquadOrder(SquadOrderType.HoldPosition, anchor);
        }
        else if (kb.f3Key.wasPressedThisFrame)
        {
            PlayOrderAckBeep();
            IssueSquadOrder(SquadOrderType.FlankAssault);
        }
    }

    private void PlayOrderAckBeep()
    {
        AudioClip click = TacticalAudioBank.GetReloadMagInClip(WeaponId.ACR);
        if (click != null && playerTarget != null)
        {
            AudioSource.PlayClipAtPoint(click, playerTarget.position + Vector3.up * 1.4f, 0.65f);
        }
    }

    private void UpdateDownedState(float dt)
    {
        downedRecoverTimer -= dt;
        if (iffBeaconRenderer != null)
        {
            float pulse = 0.09f + 0.05f * Mathf.Abs(Mathf.Sin(Time.time * 7.5f));
            iffBeaconRenderer.transform.localScale = Vector3.one * pulse;
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat(MoveXHash, 0f, 0.1f, dt);
            animator.SetFloat(MoveZHash, 0f, 0.1f, dt);
            animator.SetFloat(SpeedHash, 0f, 0.1f, dt);
            animator.SetBool(IsGroundedHash, true);
            animator.SetBool(IsCrouchingHash, true);
            animator.SetBool(IsAimingHash, false);
        }
        if (handMount != null)
        {
            handMount.IsAimingStance = false;
        }

        if (playerTarget != null)
        {
            float distSq = (playerTarget.position - transform.position).sqrMagnitude;
            if (distSq <= 3.5f * 3.5f && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (iffBeaconRenderer != null) iffBeaconRenderer.transform.localScale = Vector3.one * 0.10f;
                ReviveAlly(byPlayer: true);
                return;
            }
        }

        if (downedRecoverTimer <= 0f)
        {
            if (iffBeaconRenderer != null) iffBeaconRenderer.transform.localScale = Vector3.one * 0.10f;
            ReviveAlly(byPlayer: false);
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || slotIndex != 0) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen)) return;

        if (hudSolidTex == null)
        {
            hudSolidTex = new Texture2D(1, 1);
            hudSolidTex.SetPixel(0, 0, Color.white);
            hudSolidTex.Apply();
        }
        if (hudOrderStyle == null)
        {
            hudOrderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            hudOrderStyle.normal.textColor = new Color(0.24f, 0.94f, 1.0f);
        }
        if (hudReviveStyle == null)
        {
            hudReviveStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            hudReviveStyle.normal.textColor = new Color(1.0f, 0.72f, 0.22f);
        }

        // Taktik buyruq qisqa tasdiq chizig'i (faqat 3 soniya):
        if (orderBannerTimer > 0f && !string.IsNullOrEmpty(orderBannerText))
        {
            float alpha = Mathf.Clamp01(orderBannerTimer * 1.4f);
            const float w = 260f;
            const float h = 26f;
            float x = 22f;
            float y = 196f;
            GUI.color = new Color(0.04f, 0.08f, 0.12f, 0.82f * alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), hudSolidTex);
            GUI.color = new Color(0.18f, 0.90f, 1.0f, 0.85f * alpha);
            GUI.DrawTexture(new Rect(x, y, 3f, h), hudSolidTex);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(x + 6f, y, w - 10f, h), orderBannerText, hudOrderStyle);
            GUI.color = Color.white;
        }

        // Yaqin atrofda yaralangan sherik bo'lsa — [E] YORDAM belgisi:
        if (playerTarget != null)
        {
            for (int i = 0; i < ActiveAllies.Count; i++)
            {
                AlliedSquadMember a = ActiveAllies[i];
                if (a == null || !a.IsDowned) continue;
                if ((a.transform.position - playerTarget.position).sqrMagnitude <= 3.6f * 3.6f)
                {
                    const float rw = 240f;
                    const float rh = 30f;
                    float rx = (Screen.width - rw) * 0.5f;
                    float ry = Screen.height * 0.5f + 64f;
                    GUI.color = new Color(0.08f, 0.05f, 0.03f, 0.86f);
                    GUI.DrawTexture(new Rect(rx, ry, rw, rh), hudSolidTex);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(rx, ry, rw, rh), $"[E] {a.Callsign} YORDAM", hudReviveStyle);
                    break;
                }
            }
        }
    }

    private void UpdateHeliDoorGunner(float dt)
    {
        int seatIdx = slotIndex % HeliDoorBaseYaw.Length;
        float baseYaw = HeliDoorBaseYaw[seatIdx];

        // Vertolyotda faqat o'yinchi o'q uzadi — ittifoqchi askarlar eshikda hushyor kuzatib o'tiradi va avtomatik otmaydi:
        ClearTarget();
        burstShotsLeft = 0;
        if (muzzleLight != null && muzzleLight.enabled) muzzleLight.enabled = false;

        scanPhase += dt * 0.95f;
        float desiredLocalYawOffset = Mathf.Sin(scanPhase) * 24f;
        Vector3 worldAimPoint = transform.position + transform.forward * 28f - Vector3.up * 6.5f;

        doorCurrentYawOffset = Mathf.Lerp(doorCurrentYawOffset, desiredLocalYawOffset, dt * 6.5f);
        transform.localRotation = Quaternion.Euler(0f, baseYaw + doorCurrentYawOffset, 0f);

        smoothAimWorldPos = Vector3.Lerp(smoothAimWorldPos, worldAimPoint, Mathf.Clamp01(dt * 10f));
        if (handMount != null)
        {
            handMount.EnableUpperBodyAimLookAt = true;
            handMount.IsAimingStance = false;
            handMount.AimLookAtWorldPos = smoothAimWorldPos;
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat(MoveXHash, 0f, 0.1f, dt);
            animator.SetFloat(MoveZHash, 0f, 0.1f, dt);
            animator.SetFloat(SpeedHash, 0f, 0.1f, dt);
            animator.SetBool(IsGroundedHash, true);
            animator.SetBool(IsCrouchingHash, true);
            animator.SetBool(IsAimingHash, false);
            animator.speed = 1.0f;
        }
    }

    private void UpdateCarPassenger(float dt)
    {
        // Mashinada ham faqat o'yinchi o'q uzadi — ittifoqchi askarlar yo'lovchi sifatida o'tiradi va avtomatik otmaydi:
        ClearTarget();
        burstShotsLeft = 0;
        if (muzzleLight != null && muzzleLight.enabled) muzzleLight.enabled = false;

        scanPhase += dt * 1.05f;
        float desiredLocalYawOffset = Mathf.Sin(scanPhase) * 20f;
        Vector3 worldAimPoint = transform.position + transform.forward * 24f + Vector3.up * 1.2f;

        doorCurrentYawOffset = Mathf.Lerp(doorCurrentYawOffset, desiredLocalYawOffset, dt * 7.5f);
        transform.localRotation = Quaternion.Euler(0f, carSeatBaseYaw + doorCurrentYawOffset, 0f);

        smoothAimWorldPos = Vector3.Lerp(smoothAimWorldPos, worldAimPoint, Mathf.Clamp01(dt * 10f));
        if (handMount != null)
        {
            handMount.EnableUpperBodyAimLookAt = true;
            handMount.IsAimingStance = false;
            handMount.AimLookAtWorldPos = smoothAimWorldPos;
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat(MoveXHash, 0f, 0.1f, dt);
            animator.SetFloat(MoveZHash, 0f, 0.1f, dt);
            animator.SetFloat(SpeedHash, 0f, 0.1f, dt);
            animator.SetBool(IsGroundedHash, true);
            animator.SetBool(IsCrouchingHash, true);
            animator.SetBool(IsAimingHash, false);
            animator.speed = 1.0f;
        }
    }

    private void AcquireVehicleDriveByTarget(bool preferRightSide)
    {
        ClearTarget();
        if (mountedCar == null) return;

        Vector3 origin = transform.position + Vector3.up * 1.35f;
        Vector3 sideNormal = preferRightSide ? mountedCar.transform.right : -mountedCar.transform.right;
        float bestScore = float.MaxValue;
        const float maxRangeSq = 88f * 88f;

        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.gameObject.activeInHierarchy) continue;
            Vector3 d = (b.transform.position + Vector3.up * 1.25f) - origin;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.25f ? 0.72f : 1.55f;
            float score = dSq * sideBias;
            if (score < bestScore && HasClearSight(origin, b.transform.position + Vector3.up * 1.25f, b.transform))
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = b.transform;
                currentEnemyBot = b;
            }
        }

        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            Vector3 d = (m.transform.position + Vector3.up * 1.25f) - origin;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.25f ? 0.76f : 1.65f;
            float score = dSq * sideBias;
            if (score < bestScore && HasClearSight(origin, m.transform.position + Vector3.up * 1.25f, m.transform))
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = m.transform;
                currentEnemyMonster = m;
            }
        }

        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone dr = FlyingCombatDrone.ActiveDrones[i];
            if (dr == null || dr.IsDestroyed) continue;
            Vector3 d = dr.transform.position - origin;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            if (dSq * 0.8f < bestScore && HasClearSight(origin, dr.transform.position, dr.transform))
            {
                bestScore = dSq * 0.8f;
                ClearTarget();
                currentEnemyTransform = dr.transform;
                currentEnemyDrone = dr;
            }
        }
    }

    private void UpdateGroundTacticalSoldier(float dt)
    {
        // O'yinchi mashinada juda uzoqqa ketsa, boshqa qavatga o'tsa yoki askar ostidan pol yo'qolib pastga tushib ketsa — darhol xavfsiz polga qaytaramiz:
        Vector3 toPlayer = playerTarget.position - transform.position;
        float distToPlayerSq = toPlayer.x * toPlayer.x + toPlayer.z * toPlayer.z;
        bool fallingIntoVoid = controller != null && !controller.isGrounded &&
            (transform.position.y < playerTarget.position.y - 3.2f || verticalVel < -11.5f) &&
            !Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 6.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (fallingIntoVoid || distToPlayerSq > 54f * 54f || Mathf.Abs(toPlayer.y) > 5.0f || transform.position.y < -12.5f)
        {
            SnapToSafeGroundNearPlayer();
        }

        // Har 0.25 s da eng xavfli dushmanni aniqlash:
        targetScanTimer -= dt;
        if (targetScanTimer <= 0f || !IsCurrentTargetValid())
        {
            targetScanTimer = 0.25f + slotIndex * 0.05f;
            AcquireGroundEnemy();
        }

        bool hasEnemy = IsCurrentTargetValid();
        Vector3 desiredVel = Vector3.zero;
        Vector3 faceDir = transform.forward;
        bool wantCrouch = false;
        bool wantAimStance = false;

        if (hasEnemy && currentEnemyTransform != null)
        {
            Vector3 enemyPos = currentEnemyTransform.position;
            Vector3 toEnemy = enemyPos - transform.position;
            toEnemy.y = 0f;
            float enemyDist = toEnemy.magnitude;
            Vector3 dirToEnemy = enemyDist > 0.1f ? (toEnemy / enemyDist) : transform.forward;

            // Jang holatiga o'tish: avval haqiqiy pana qidiradi yoki qanotdan yorib kiradi!
            if (tacticState == AllyTacticState.BoundingOverwatch || tacticState == AllyTacticState.HoldOverwatchScan)
            {
                if (TryFindTacticalCover(enemyPos, out Vector3 foundCover))
                {
                    coverGoalPos = foundCover;
                    tacticState = AllyTacticState.MoveToCover;
                    stateTimer = 4.5f;
                }
                else
                {
                    tacticState = AllyTacticState.FlankAssault;
                    tacticalMoveGoal = PickFlankPoint(enemyPos, dirToEnemy);
                    stateTimer = 3.8f;
                }
            }

            stateTimer -= dt;

            if (tacticState == AllyTacticState.MoveToCover)
            {
                Vector3 toCov = coverGoalPos - transform.position;
                toCov.y = 0f;
                if (toCov.sqrMagnitude <= 1.25f * 1.25f || stateTimer <= 0f)
                {
                    tacticState = AllyTacticState.CoverPeekFire;
                    stateTimer = Random.Range(4.0f, 6.8f);
                    peekCycleTimer = Random.Range(1.8f, 2.8f);
                    isPeekingOut = true;
                }
                else
                {
                    Vector3 stepDir = ComputeNavMoveDir(coverGoalPos, dt);
                    desiredVel = stepDir * 6.4f;
                    faceDir = enemyDist < 16f ? dirToEnemy : stepDir;
                    wantAimStance = enemyDist < 22f;
                }
            }
            else if (tacticState == AllyTacticState.CoverPeekFire)
            {
                // Pana ortida o'qlayotganda cho'kkalab yashirinadi, tayyor bo'lganda turib/chiqib aniq nishonga oladi:
                peekCycleTimer -= dt;
                if (peekCycleTimer <= 0f)
                {
                    isPeekingOut = !isPeekingOut;
                    peekCycleTimer = isPeekingOut ? Random.Range(2.2f, 3.6f) : Random.Range(0.85f, 1.45f);
                }

                wantCrouch = isReloading || !isPeekingOut;
                wantAimStance = !isReloading && isPeekingOut;
                faceDir = dirToEnemy;

                if (wantAimStance)
                {
                    UpdateBurstFire(dt, isAerialDoorGunner: false);
                }

                // Pozitsiyani muntazam o'zgartirish (qotib turmaslik uchun qanotga o'tish):
                if (stateTimer <= 0f || enemyDist > 38f)
                {
                    flankSideSign = -flankSideSign;
                    tacticState = AllyTacticState.FlankAssault;
                    tacticalMoveGoal = PickFlankPoint(enemyPos, dirToEnemy);
                    stateTimer = Random.Range(3.2f, 4.8f);
                }
            }
            else // FlankAssault
            {
                Vector3 toFlank = tacticalMoveGoal - transform.position;
                toFlank.y = 0f;
                if (toFlank.sqrMagnitude <= 1.8f * 1.8f || stateTimer <= 0f)
                {
                    if (TryFindTacticalCover(enemyPos, out Vector3 nextCover))
                    {
                        coverGoalPos = nextCover;
                        tacticState = AllyTacticState.MoveToCover;
                        stateTimer = 4.0f;
                    }
                    else
                    {
                        tacticalMoveGoal = PickFlankPoint(enemyPos, dirToEnemy);
                        stateTimer = Random.Range(2.8f, 4.4f);
                    }
                }
                else
                {
                    Vector3 stepDir = ComputeNavMoveDir(tacticalMoveGoal, dt);
                    float spd = enemyDist < 14f ? 4.2f : 5.6f;
                    desiredVel = stepDir * spd;
                    faceDir = dirToEnemy;
                    wantAimStance = !isReloading;
                    if (wantAimStance && HasClearSight(transform.position + Vector3.up * 1.5f, GetTargetAimPoint(), currentEnemyTransform))
                    {
                        UpdateBurstFire(dt, isAerialDoorGunner: false);
                    }
                }
            }

            // Nishon nuqtasini silliq kuzatish (TO'G'RI KO'KRAK/BOSH/DRON TOMON — YERGA EMAS!):
            Vector3 desiredAim = GetTargetAimPoint();
            smoothAimWorldPos = Vector3.Lerp(smoothAimWorldPos, desiredAim, Mathf.Clamp01(dt * 15f));
        }
        else
        {
            // Dushman ko'rinmaganda: o'yinchiga yopishmasdan 10-18 m oldinda/qanotlarda mustaqil razvedka va sektor kuzatuvi!
            burstShotsLeft = 0;
            if (tacticState != AllyTacticState.BoundingOverwatch && tacticState != AllyTacticState.HoldOverwatchScan)
            {
                PickNextBoundingOverwatchPoint();
            }

            stateTimer -= dt;
            if (tacticState == AllyTacticState.BoundingOverwatch)
            {
                Vector3 toGoal = tacticalMoveGoal - transform.position;
                toGoal.y = 0f;
                if (toGoal.sqrMagnitude <= 1.7f * 1.7f || stateTimer <= 0f)
                {
                    tacticState = AllyTacticState.HoldOverwatchScan;
                    stateTimer = Random.Range(2.4f, 4.2f);
                    wantCrouch = Random.value < 0.45f;
                }
                else
                {
                    Vector3 stepDir = ComputeNavMoveDir(tacticalMoveGoal, dt);
                    float goalDist = toGoal.magnitude;
                    float spd = goalDist > 11f ? 6.2f : 4.2f;
                    desiredVel = stepDir * spd;
                    faceDir = stepDir;
                    wantAimStance = false;
                }
            }
            else // HoldOverwatchScan
            {
                wantAimStance = true;
                wantCrouch = (slotIndex % 2 == 1) && stateTimer > 1.2f;
                scanPhase += dt * 1.35f;

                // Devorga qarab o'tirib qolmaslik uchun eng uzoq ochiq yo'lak/eshik tomonni topib kuzatadi:
                openLookRefreshTimer -= dt;
                if (openLookRefreshTimer <= 0f)
                {
                    openLookRefreshTimer = 0.65f;
                    Vector3 prefDir = playerTarget != null ? playerTarget.forward : transform.forward;
                    cachedOpenLookDir = FindOpenOverwatchDirection(prefDir);
                }

                faceDir = Quaternion.Euler(0f, Mathf.Sin(scanPhase) * 28f, 0f) * cachedOpenLookDir;

                // Pozitsiyani ushlab turish ([F2]) buyrug'ida nuqtadan uzoqlashmaydi; aks holda oldinga sakrab o'tadi:
                if (CurrentSquadOrder == SquadOrderType.HoldPosition && HasHoldOrderAnchor)
                {
                    if (stateTimer <= 0f)
                    {
                        stateTimer = Random.Range(3.2f, 5.0f);
                        float dHoldSq = (HoldOrderAnchor - transform.position).sqrMagnitude;
                        if (dHoldSq > 7.5f * 7.5f)
                        {
                            OnSquadOrderChanged(SquadOrderType.HoldPosition);
                        }
                    }
                }
                else if (stateTimer <= 0f || distToPlayerSq > 26f * 26f)
                {
                    PickNextBoundingOverwatchPoint();
                }
            }

            Vector3 fwdHorizon = faceDir.sqrMagnitude > 0.01f ? faceDir.normalized : transform.forward;
            fwdHorizon.y = 0f;
            Vector3 patrolLook = transform.position + Vector3.up * (wantCrouch ? 1.12f : 1.50f) + fwdHorizon.normalized * 18f;
            smoothAimWorldPos = Vector3.Lerp(smoothAimWorldPos, patrolLook, Mathf.Clamp01(dt * 10f));
        }

        if (faceDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(new Vector3(faceDir.x, 0f, faceDir.z).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 10.5f);
        }

        if (handMount != null)
        {
            handMount.EnableUpperBodyAimLookAt = true;
            handMount.IsAimingStance = wantAimStance;
            handMount.AimLookAtWorldPos = smoothAimWorldPos;
        }

        if (controller != null && controller.enabled)
        {
            // To'siq va devorlarga urilib qotib qolmaslik + sheriklarga yopishib qolmaslik (whisker + wall-repel + ally separation):
            Vector3 allySep = ComputeAllySeparationVector(2.85f);
            if (desiredVel.sqrMagnitude > 0.25f)
            {
                float spdMag = desiredVel.magnitude;
                Vector3 steeredDir = ApplyObstacleAvoidance(desiredVel / spdMag);
                if (allySep.sqrMagnitude > 0.01f)
                {
                    steeredDir = (steeredDir + allySep * 0.65f).normalized;
                }
                desiredVel = steeredDir * spdMag;
            }
            else
            {
                Vector3 repel = ComputeWallRepelVector(0.90f) + allySep * 0.75f;
                if (repel.sqrMagnitude > 0.01f)
                {
                    desiredVel = Vector3.ClampMagnitude(repel, 1f) * 2.4f;
                }
            }

            if (controller.isGrounded && verticalVel < 0f) verticalVel = -1.5f;
            verticalVel -= 22f * dt;
            moveVel = Vector3.MoveTowards(moveVel, desiredVel, 24f * dt);
            Vector3 step = moveVel;
            step.y = verticalVel;
            controller.Move(step * dt);

            // Qotib qolishni avtomatik aniqlash (devor/burchakda tiqilib qolsa darhol ochiq nuqtaga chiqadi):
            if (desiredVel.sqrMagnitude > 1.2f)
            {
                stuckCheckTimer -= dt;
                if (stuckCheckTimer <= 0f)
                {
                    stuckCheckTimer = 0.60f;
                    Vector3 moved = transform.position - lastProgressPos;
                    moved.y = 0f;
                    lastProgressPos = transform.position;
                    if (moved.sqrMagnitude < 0.38f * 0.38f)
                    {
                        flankSideSign = -flankSideSign;
                        if (hasEnemy && currentEnemyTransform != null)
                        {
                            tacticState = AllyTacticState.FlankAssault;
                            Vector3 toE = currentEnemyTransform.position - transform.position;
                            toE.y = 0f;
                            tacticalMoveGoal = PickFlankPoint(currentEnemyTransform.position, toE.sqrMagnitude > 0.01f ? toE.normalized : transform.forward);
                            stateTimer = 2.8f;
                        }
                        else
                        {
                            PickNextBoundingOverwatchPoint();
                        }
                    }
                }
            }
            else
            {
                stuckCheckTimer = 0.60f;
                lastProgressPos = transform.position;
            }

            float hSpeed = new Vector3(moveVel.x, 0f, moveVel.z).magnitude;
            UpdateAnimatorAndSteps(hSpeed, wantCrouch, wantAimStance, dt);
        }
    }

    private void PickNextBoundingOverwatchPoint()
    {
        tacticState = AllyTacticState.BoundingOverwatch;
        stateTimer = Random.Range(3.4f, 5.2f);
        if (playerTarget == null)
        {
            tacticalMoveGoal = ClampWaypointInsideRoom(transform.position, transform.position + transform.forward * 8f, 2.0f);
            return;
        }

        Vector3 pFwd = playerTarget.forward;
        pFwd.y = 0f;
        if (pFwd.sqrMagnitude < 0.01f) pFwd = Vector3.forward;
        pFwd.Normalize();
        Vector3 pRight = Vector3.Cross(Vector3.up, pFwd);

        // Xona ichida yoki ochiq maydonda ekanligini tekshirib, devor ichiga kirmaydigan toza taktik nuqta tanlash:
        Vector3 bestGoal = playerTarget.position;
        float bestClearScore = -999f;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            float sign = (attempt % 2 == 0) ? flankSideSign : -flankSideSign;
            float sideDist = sign * Random.Range(4.5f, 12.5f);
            float fwdDist = (slotIndex < 2) ? Random.Range(5.5f, 15.0f) : Random.Range(-2.5f, 7.5f);
            Vector3 rawCandidate = playerTarget.position + pRight * sideDist + pFwd * fwdDist;
            rawCandidate.y = playerTarget.position.y;

            Vector3 clamped = ClampWaypointInsideRoom(playerTarget.position, rawCandidate, 2.15f);
            float distFromPlayer = Vector3.Distance(new Vector3(clamped.x, 0f, clamped.z), new Vector3(playerTarget.position.x, 0f, playerTarget.position.z));
            float distFromMe = Vector3.Distance(new Vector3(clamped.x, 0f, clamped.z), new Vector3(transform.position.x, 0f, transform.position.z));
            int wallHits = CountCloseWalls(clamped, 1.35f);

            float score = distFromPlayer * 0.8f + Mathf.Min(distFromMe, 12f) * 0.5f - wallHits * 8.5f;
            if (distFromPlayer < 3.0f) score -= 12f;
            if (score > bestClearScore)
            {
                bestClearScore = score;
                bestGoal = clamped;
            }
            if (wallHits == 0 && distFromPlayer >= 4.2f) break;
        }

        tacticalMoveGoal = bestGoal;
    }

    private Vector3 PickFlankPoint(Vector3 enemyPos, Vector3 dirToEnemy)
    {
        Vector3 right = Vector3.Cross(Vector3.up, dirToEnemy);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            float sign = (attempt % 2 == 0) ? flankSideSign : -flankSideSign;
            float idealRange = Random.Range(9.5f, 16.5f);
            Vector3 raw = enemyPos - dirToEnemy * idealRange + right * (sign * Random.Range(5.5f, 12.5f));
            raw.y = transform.position.y;
            Vector3 clamped = ClampWaypointInsideRoom(transform.position, raw, 2.0f);
            if (CountCloseWalls(clamped, 1.20f) <= 1)
            {
                return clamped;
            }
        }
        Vector3 fallback = playerTarget != null ? playerTarget.position : transform.position;
        return ClampWaypointInsideRoom(transform.position, fallback + right * (flankSideSign * 4.5f), 2.0f);
    }

    private Vector3 ClampWaypointInsideRoom(Vector3 anchorPos, Vector3 desiredPos, float wallMargin)
    {
        Vector3 start = new Vector3(anchorPos.x, anchorPos.y + 1.0f, anchorPos.z);
        Vector3 end = new Vector3(desiredPos.x, anchorPos.y + 1.0f, desiredPos.z);
        Vector3 delta = end - start;
        float dist = delta.magnitude;
        Vector3 result = desiredPos;

        if (dist > 0.35f)
        {
            Vector3 dir = delta / dist;
            int hits = Physics.SphereCastNonAlloc(start, 0.42f, dir, RayBuf, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closestHit = float.MaxValue;
            RaycastHit bestHit = default;
            for (int i = 0; i < hits; i++)
            {
                Collider c = RayBuf[i].collider;
                if (IsIgnoredObstacleCollider(c)) continue;
                if (RayBuf[i].distance < closestHit)
                {
                    closestHit = RayBuf[i].distance;
                    bestHit = RayBuf[i];
                }
            }
            if (closestHit < float.MaxValue)
            {
                float safeDist = Mathf.Max(0.4f, closestHit - wallMargin);
                result = anchorPos + dir * safeDist;
                Vector3 flatNormal = new Vector3(bestHit.normal.x, 0f, bestHit.normal.z);
                if (flatNormal.sqrMagnitude > 0.01f) result += flatNormal.normalized * 0.55f;
            }
        }

        result.y = anchorPos.y;
        result = PushAwayFromNearbyWalls(result, 1.15f);

        if (NavMesh.SamplePosition(result, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
        {
            Vector3 navPt = navHit.position;
            if (HasClearObstacleSegment(anchorPos, navPt))
            {
                result = PushAwayFromNearbyWalls(navPt, 1.05f);
            }
        }
        return result;
    }

    private Vector3 PushAwayFromNearbyWalls(Vector3 pos, float minWallClearance)
    {
        Vector3 origin = new Vector3(pos.x, pos.y + 0.95f, pos.z);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (RaycastSolidWall(origin, d, minWallClearance, out RaycastHit hit))
            {
                float overlap = minWallClearance - hit.distance;
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude > 0.01f) push += n.normalized * (overlap + 0.18f);
                else push -= d * (overlap + 0.18f);
            }
        }
        return pos + new Vector3(push.x, 0f, push.z);
    }

    private int CountCloseWalls(Vector3 pos, float checkRadius)
    {
        Vector3 origin = new Vector3(pos.x, pos.y + 0.95f, pos.z);
        int count = 0;
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (RaycastSolidWall(origin, d, checkRadius, out _)) count++;
        }
        return count;
    }

    private Vector3 ComputeWallRepelVector(float checkDist)
    {
        Vector3 origin = transform.position + Vector3.up * 0.95f;
        Vector3 repel = Vector3.zero;
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (RaycastSolidWall(origin, d, checkDist, out RaycastHit hit))
            {
                float strength = Mathf.Clamp01(1f - hit.distance / checkDist);
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                repel += (n.sqrMagnitude > 0.01f ? n.normalized : -d) * strength;
            }
        }
        return repel.sqrMagnitude > 1f ? repel.normalized : repel;
    }

    private Vector3 ComputeAllySeparationVector(float minSpacing)
    {
        Vector3 sep = Vector3.zero;
        float minSq = minSpacing * minSpacing;
        for (int i = 0; i < ActiveAllies.Count; i++)
        {
            AlliedSquadMember other = ActiveAllies[i];
            if (other == null || other == this || !other.IsAlive || other.IsMountedInAnyVehicle) continue;
            Vector3 diff = transform.position - other.transform.position;
            diff.y = 0f;
            float dSq = diff.sqrMagnitude;
            if (dSq > 0.001f && dSq < minSq)
            {
                float d = Mathf.Sqrt(dSq);
                sep += (diff / d) * (1f - d / minSpacing);
            }
        }
        return sep.sqrMagnitude > 1f ? sep.normalized : sep;
    }

    private Vector3 ApplyObstacleAvoidance(Vector3 rawDir)
    {
        Vector3 dir = new Vector3(rawDir.x, 0f, rawDir.z);
        if (dir.sqrMagnitude < 0.001f) return transform.forward;
        dir.Normalize();

        Vector3 origin = transform.position + Vector3.up * 0.95f;
        Vector3 leftDir = Quaternion.Euler(0f, -34f, 0f) * dir;
        Vector3 rightDir = Quaternion.Euler(0f, 34f, 0f) * dir;

        bool centerHit = RaycastSolidWall(origin, dir, 1.55f, out RaycastHit cHit);
        bool leftHit = RaycastSolidWall(origin, leftDir, 1.35f, out RaycastHit lHit);
        bool rightHit = RaycastSolidWall(origin, rightDir, 1.35f, out RaycastHit rHit);

        Vector3 steer = dir;
        if (centerHit)
        {
            Vector3 n = new Vector3(cHit.normal.x, 0f, cHit.normal.z);
            if (n.sqrMagnitude < 0.01f) n = -dir;
            n.Normalize();
            Vector3 tangentR = Vector3.Cross(Vector3.up, n).normalized;
            Vector3 tangentL = -tangentR;

            float leftSpace = leftHit ? lHit.distance : 2.5f;
            float rightSpace = rightHit ? rHit.distance : 2.5f;
            Vector3 chosenTangent = (rightSpace >= leftSpace) ? tangentR : tangentL;
            if (Vector3.Dot(chosenTangent, dir) < -0.25f && Mathf.Abs(leftSpace - rightSpace) < 0.4f)
            {
                chosenTangent = -chosenTangent;
            }
            steer = (chosenTangent * 0.85f + n * 0.55f).normalized;
        }
        else if (leftHit && !rightHit)
        {
            steer = (dir + rightDir * 0.72f).normalized;
        }
        else if (rightHit && !leftHit)
        {
            steer = (dir + leftDir * 0.72f).normalized;
        }

        Vector3 wallRepel = ComputeWallRepelVector(0.92f);
        if (wallRepel.sqrMagnitude > 0.01f)
        {
            steer = (steer + wallRepel * 0.85f).normalized;
        }
        steer.y = 0f;
        return steer.sqrMagnitude > 0.001f ? steer.normalized : dir;
    }

    private Vector3 FindOpenOverwatchDirection(Vector3 preferredDir)
    {
        Vector3 pref = new Vector3(preferredDir.x, 0f, preferredDir.z);
        if (pref.sqrMagnitude < 0.01f) pref = transform.forward;
        pref.Normalize();

        Vector3 eye = transform.position + Vector3.up * 1.35f;
        if (!RaycastSolidWall(eye, pref, 4.2f, out _))
        {
            return pref;
        }

        Vector3 bestDir = pref;
        float bestDist = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 cand = Quaternion.Euler(0f, i * 45f, 0f) * pref;
            float openDist = RaycastSolidWall(eye, cand, 22f, out RaycastHit hit) ? hit.distance : 22f;
            float alignBonus = Vector3.Dot(cand, pref) * 1.5f;
            if (openDist + alignBonus > bestDist)
            {
                bestDist = openDist + alignBonus;
                bestDir = cand;
            }
        }
        return bestDir;
    }

    private bool HasClearObstacleSegment(Vector3 a, Vector3 b)
    {
        Vector3 start = new Vector3(a.x, a.y + 1.0f, a.z);
        Vector3 end = new Vector3(b.x, a.y + 1.0f, b.z);
        Vector3 d = end - start;
        float dist = d.magnitude;
        if (dist < 0.25f) return true;
        return !RaycastSolidWall(start, d / dist, dist - 0.15f, out _);
    }

    private bool RaycastSolidWall(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit bestHit)
    {
        bestHit = default;
        int count = Physics.RaycastNonAlloc(origin, dir, RayBuf, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float closest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Collider c = RayBuf[i].collider;
            if (IsIgnoredObstacleCollider(c)) continue;
            if (RayBuf[i].distance < closest)
            {
                closest = RayBuf[i].distance;
                bestHit = RayBuf[i];
                found = true;
            }
        }
        return found;
    }

    private bool IsIgnoredObstacleCollider(Collider c)
    {
        if (c == null || c.isTrigger || c.gameObject.layer == 2) return true;
        if (c.transform.IsChildOf(transform)) return true;
        if (playerTarget != null && c.transform.IsChildOf(playerTarget)) return true;
        if (mountedHeli != null && c.transform.IsChildOf(mountedHeli.transform)) return true;
        if (mountedCar != null && c.transform.IsChildOf(mountedCar.transform)) return true;
        if (c.GetComponentInParent<ArenaBotAgent>() != null || c.GetComponentInParent<LabMonsterAgent>() != null) return true;
        if (c.GetComponentInParent<AlliedSquadMember>() != null) return true;
        return false;
    }

    private bool TryFindTacticalCover(Vector3 enemyPos, out Vector3 coverPos)
    {
        coverPos = transform.position;
        Vector3 origin = transform.position + Vector3.up * 0.90f;
        Vector3 toEnemy = enemyPos - transform.position;
        toEnemy.y = 0f;
        if (toEnemy.sqrMagnitude < 4f) return false;
        Vector3 dirEnemy = toEnemy.normalized;

        float bestScore = float.MinValue;
        bool found = false;

        for (int i = 0; i < 10; i++)
        {
            float ang = -110f + i * 24f;
            Vector3 probeDir = Quaternion.Euler(0f, ang, 0f) * dirEnemy;
            if (RaycastSolidWall(origin, probeDir, 12.5f, out RaycastHit hit))
            {
                if (hit.distance < 2.2f || hit.collider == null) continue;

                // Katta tashqi xona devorlari va burchaklarni pana deb olib tiqilib qolmaslik uchun:
                Vector3 flatNorm = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (flatNorm.sqrMagnitude < 0.01f) continue;
                flatNorm.Normalize();

                Vector3 candidate = hit.point + flatNorm * 1.25f - dirEnemy * 0.85f;
                candidate.y = transform.position.y;
                candidate = PushAwayFromNearbyWalls(candidate, 1.05f);

                // Burchakda (2+ devor juda yaqin) bo'lsa yoki yo'l berk bo'lsa rad etamiz:
                if (CountCloseWalls(candidate, 1.15f) >= 2) continue;
                if (!HasClearObstacleSegment(transform.position, candidate)) continue;

                // Dushmandan chindan ham to'silganligini tekshiramiz:
                if (Physics.Linecast(candidate + Vector3.up * 0.95f, enemyPos + Vector3.up * 1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    float distFromMe = Vector3.Distance(transform.position, candidate);
                    float distToEnemy = Vector3.Distance(candidate, enemyPos);
                    if (distToEnemy < 5.5f || distToEnemy > 36f) continue;

                    float score = 20f - distFromMe - Mathf.Abs(distToEnemy - 15f) * 0.4f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        coverPos = candidate;
                        found = true;
                    }
                }
            }
        }
        return found;
    }

    private Vector3 ComputeNavMoveDir(Vector3 worldGoal, float dt)
    {
        Vector3 flat = worldGoal - transform.position;
        flat.y = 0f;
        Vector3 rawDir = flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward;
        if (RuntimeNavMeshSystem.IsReady)
        {
            navRefreshTimer -= dt;
            if (navRefreshTimer <= 0f)
            {
                navRefreshTimer = 0.28f;
                if (RuntimeNavMeshSystem.TryGetNextMoveDirection(transform.position, worldGoal, navPath, out Vector3 nd))
                {
                    cachedNavDir = nd;
                }
                else
                {
                    cachedNavDir = Vector3.zero;
                }
            }
            if (cachedNavDir.sqrMagnitude > 0.01f) return cachedNavDir;
        }
        return rawDir;
    }

    private void UpdateAnimatorAndSteps(float hSpeed, bool crouching, bool aiming, float dt)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            Vector3 localV = transform.InverseTransformDirection(moveVel);
            float normDiv = crouching ? 2.4f : 4.6f;
            animator.SetFloat(MoveXHash, Mathf.Clamp(localV.x / normDiv, -1.5f, 1.5f), 0.12f, dt);
            animator.SetFloat(MoveZHash, Mathf.Clamp(localV.z / normDiv, -1.5f, 1.5f), 0.12f, dt);
            animator.SetFloat(SpeedHash, hSpeed, 0.10f, dt);
            animator.SetBool(IsGroundedHash, controller != null && controller.isGrounded);
            animator.SetBool(IsCrouchingHash, crouching);
            animator.SetBool(IsAimingHash, aiming);
            animator.speed = hSpeed > 4.2f ? Mathf.Clamp(hSpeed / 5.4f, 0.96f, 1.24f) : 1.0f;

            // Burilish va yugurishda tabiiy tana og'ishi:
            float curYaw = transform.eulerAngles.y;
            float yawVel = Mathf.DeltaAngle(prevYaw, curYaw) / Mathf.Max(0.005f, dt);
            prevYaw = curYaw;
            if (visualRoot != null)
            {
                float targetLean = hSpeed > 1.2f ? Mathf.Clamp(-localV.x * 1.4f - yawVel * 0.016f, -5.5f, 5.5f) : 0f;
                visualLeanRoll = Mathf.Lerp(visualLeanRoll, targetLean, Mathf.Clamp01(dt * 8f));
                visualRoot.localRotation = Quaternion.Euler(0f, 0f, visualLeanRoll);
            }
        }

        if (hSpeed > 0.65f && controller != null && controller.isGrounded && spatialAudio != null)
        {
            footstepAccum += hSpeed * dt;
            if (footstepAccum >= 1.55f)
            {
                footstepAccum = 0f;
                AudioClip step = TacticalAudioBank.GetFootstepClip(stepIdx++);
                if (step != null)
                {
                    spatialAudio.pitch = Random.Range(0.92f, 1.08f);
                    spatialAudio.PlayOneShot(step, 0.24f);
                }
            }
        }
    }

    private Vector3 GetTargetAimPoint()
    {
        if (currentEnemyTransform == null) return transform.position + Vector3.up * 1.48f + transform.forward * 15f;
        if (currentEnemyMissile != null)
        {
            float dist = Vector3.Distance(transform.position, currentEnemyMissile.transform.position);
            return currentEnemyMissile.transform.position + currentEnemyMissile.Velocity * Mathf.Clamp(dist / 220f, 0.02f, 0.20f);
        }
        if (currentEnemyAirRocket != null)
        {
            float dist = Vector3.Distance(transform.position, currentEnemyAirRocket.transform.position);
            return currentEnemyAirRocket.transform.position + currentEnemyAirRocket.Velocity * Mathf.Clamp(dist / 220f, 0.02f, 0.20f);
        }
        if (currentEnemyBot != null) return currentEnemyBot.transform.position + Vector3.up * (currentEnemyBot.IsCrouching ? 0.92f : 1.32f);
        if (currentEnemyMonster != null) return currentEnemyMonster.transform.position + Vector3.up * (currentEnemyMonster.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut ? 1.85f : 1.28f);
        if (currentEnemyDrone != null) return currentEnemyDrone.transform.position;
        if (currentEnemyTurret != null) return currentEnemyTurret.transform.position + Vector3.up * 1.15f;
        if (currentEnemyDamageable is EnemyAttackHelicopter eh) return eh.GetCenterWorldPos();
        return currentEnemyTransform.position + Vector3.up * 1.0f;
    }

    private bool IsCurrentTargetValid()
    {
        if (currentEnemyTransform == null) return false;
        if (currentEnemyMissile != null) return currentEnemyMissile.IsActive;
        if (currentEnemyAirRocket != null) return currentEnemyAirRocket.IsActive;
        if (currentEnemyBot != null) return !currentEnemyBot.IsDead && (IsMountedInAnyVehicle ? currentEnemyBot.gameObject.activeInHierarchy : currentEnemyBot.IsZoneActive);
        if (currentEnemyMonster != null) return !currentEnemyMonster.IsDead && (IsMountedInAnyVehicle ? currentEnemyMonster.gameObject.activeInHierarchy : currentEnemyMonster.IsAwake);
        if (currentEnemyDrone != null) return !currentEnemyDrone.IsDestroyed;
        if (currentEnemyTurret != null) return !currentEnemyTurret.IsDestroyed && !currentEnemyTurret.IsAllied;
        if (currentEnemyDamageable is EnemyAttackHelicopter eh) return !eh.IsDestroyed && !eh.IsCrashing;
        if (currentEnemyDamageable is ExplosiveFuelBarrel b) return !b.IsExploded;
        if (currentEnemyDamageable != null) return currentEnemyTransform.gameObject.activeInHierarchy;
        return false;
    }

    private void ClearTarget()
    {
        currentEnemyTransform = null;
        currentEnemyMissile = null;
        currentEnemyAirRocket = null;
        currentEnemyBot = null;
        currentEnemyMonster = null;
        currentEnemyDrone = null;
        currentEnemyTurret = null;
        currentEnemyDamageable = null;
    }

    private bool TryAcquireIncomingMissile(float maxRange)
    {
        Vector3 origin = mountedHeli != null ? mountedHeli.GetCenterWorldPos() : transform.position;
        float bestDistSq = maxRange * maxRange;
        HomingSamMissile bestSam = null;
        HostileAirRocket bestAir = null;

        for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
        {
            HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
            if (m == null || !m.IsActive) continue;
            float dSq = (m.transform.position - origin).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestSam = m;
                bestAir = null;
            }
        }

        for (int i = 0; i < HostileAirRocket.ActiveRockets.Count; i++)
        {
            HostileAirRocket r = HostileAirRocket.ActiveRockets[i];
            if (r == null || !r.IsActive) continue;
            float dSq = (r.transform.position - origin).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestAir = r;
                bestSam = null;
            }
        }

        if (bestSam != null)
        {
            ClearTarget();
            currentEnemyTransform = bestSam.transform;
            currentEnemyMissile = bestSam;
            return true;
        }
        if (bestAir != null)
        {
            ClearTarget();
            currentEnemyTransform = bestAir.transform;
            currentEnemyAirRocket = bestAir;
            return true;
        }
        return false;
    }

    private void AcquireGroundEnemy()
    {
        ClearTarget();
        Vector3 eyePos = transform.position + Vector3.up * 1.55f;
        float bestDistSq = 58f * 58f;

        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.IsZoneActive) continue;
            float dSq = (b.transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq && HasClearSight(eyePos, b.transform.position + Vector3.up * 1.28f, b.transform))
            {
                bestDistSq = dSq;
                ClearTarget();
                currentEnemyTransform = b.transform;
                currentEnemyBot = b;
            }
        }

        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.IsAwake) continue;
            float dSq = (m.transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq && HasClearSight(eyePos, m.transform.position + Vector3.up * 1.25f, m.transform))
            {
                bestDistSq = dSq;
                ClearTarget();
                currentEnemyTransform = m.transform;
                currentEnemyMonster = m;
            }
        }

        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone d = FlyingCombatDrone.ActiveDrones[i];
            if (d == null || d.IsDestroyed) continue;
            float dSq = (d.transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq && HasClearSight(eyePos, d.transform.position, d.transform))
            {
                bestDistSq = dSq;
                ClearTarget();
                currentEnemyTransform = d.transform;
                currentEnemyDrone = d;
            }
        }

        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            float dSq = (t.transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq && HasClearSight(eyePos, t.transform.position + Vector3.up * 1.15f, t.transform))
            {
                bestDistSq = dSq;
                ClearTarget();
                currentEnemyTransform = t.transform;
                currentEnemyTurret = t;
            }
        }

        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter h = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (h == null || h.IsDestroyed || h.IsCrashing) continue;
            float dSq = (h.transform.position - transform.position).sqrMagnitude;
            if (dSq < 135f * 135f && dSq < bestDistSq * 4.5f)
            {
                bestDistSq = dSq;
                ClearTarget();
                currentEnemyTransform = h.transform;
                currentEnemyDamageable = h;
            }
        }
    }

    private void AcquireAerialTargetForDoor(bool preferLeftSide)
    {
        ClearTarget();
        if (mountedHeli == null) return;

        // 0. ENG YUQORI USTUVORLIK: bizga uchib kelayotgan SAM va havo raketalarini urib tushirish!
        if (TryAcquireIncomingMissile(138f)) return;

        Vector3 doorPos = transform.position;
        Vector3 sideNormal = preferLeftSide ? -mountedHeli.transform.right : mountedHeli.transform.right;
        float bestScore = float.MaxValue;
        const float maxRangeSq = 148f * 148f;

        // 1. Dushman vertolyoti va dronlar (havo ustuvorligi!):
        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter h = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (h == null || h.IsDestroyed || h.IsCrashing) continue;
            Vector3 d = h.GetCenterWorldPos() - doorPos;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.25f ? 0.55f : 1.45f;
            float score = dSq * sideBias * 0.5f;
            if (score < bestScore)
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = h.transform;
                currentEnemyDamageable = h;
            }
        }

        // 2. SAM va Avto-Turellar (vertolyot uchun asosiy xavf!):
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            Vector3 d = t.transform.position - doorPos;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.20f ? 0.65f : 1.6f;
            float score = dSq * sideBias * (t.HasAntiAirMissiles ? 0.45f : 0.75f);
            if (score < bestScore)
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = t.transform;
                currentEnemyTurret = t;
            }
        }

        // 3. Yerdagi dushman askarlar (vertolyotdan barcha faol ko'cha askarlari nishonga olinadi):
        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.gameObject.activeInHierarchy) continue;
            Vector3 d = b.transform.position - doorPos;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.15f ? 0.80f : 1.75f;
            float score = dSq * sideBias;
            if (score < bestScore)
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = b.transform;
                currentEnemyBot = b;
            }
        }

        // 4. Zombilar va mutantlar (ko'chadagi barcha tirik mutantlar havodan nishonga olinadi):
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            Vector3 d = m.transform.position - doorPos;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float sideBias = Vector3.Dot(d.normalized, sideNormal) >= -0.15f ? 0.85f : 1.85f;
            float score = dSq * sideBias;
            if (score < bestScore)
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = m.transform;
                currentEnemyMonster = m;
            }
        }

        // 5. Jangovar dronlar:
        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone dr = FlyingCombatDrone.ActiveDrones[i];
            if (dr == null || dr.IsDestroyed) continue;
            Vector3 d = dr.transform.position - doorPos;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float score = dSq * 0.72f;
            if (score < bestScore)
            {
                bestScore = score;
                ClearTarget();
                currentEnemyTransform = dr.transform;
                currentEnemyDrone = dr;
            }
        }
    }

    private bool HasClearSight(Vector3 origin, Vector3 targetPos, Transform targetRoot)
    {
        Vector3 delta = targetPos - origin;
        float dist = delta.magnitude;
        if (dist < 0.2f) return true;
        int count = Physics.RaycastNonAlloc(origin, delta / dist, RayBuf, dist - 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = RayBuf[i].collider;
            if (c == null || c.isTrigger || c.gameObject.layer == 2) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (playerTarget != null && c.transform.IsChildOf(playerTarget)) continue;
            if (mountedHeli != null && c.transform.IsChildOf(mountedHeli.transform)) continue;
            if (mountedCar != null && c.transform.IsChildOf(mountedCar.transform)) continue;
            if (targetRoot != null && (c.transform == targetRoot || c.transform.IsChildOf(targetRoot))) continue;
            return false;
        }
        return true;
    }

    private void UpdateBurstFire(float dt, bool isAerialDoorGunner)
    {
        burstTimer -= dt;
        if (burstTimer > 0f) return;

        if (burstShotsLeft <= 0)
        {
            burstShotsLeft = isAerialDoorGunner ? Random.Range(8, 14) : Random.Range(3, 6);
            burstTimer = isAerialDoorGunner ? Random.Range(0.18f, 0.36f) : Random.Range(0.42f, 0.88f);
            return;
        }

        FireSingleRound(isAerialDoorGunner);
        burstShotsLeft--;
        ammoInMag--;
        burstTimer = isAerialDoorGunner ? 0.072f : 0.115f;

        if (ammoInMag <= 0)
        {
            isReloading = true;
            reloadTimer = 2.1f;
            burstShotsLeft = 0;
            if (animator != null) animator.SetTrigger(ReloadTriggerHash);
        }
    }

    private void FireSingleRound(bool isAerialDoorGunner)
    {
        if (currentEnemyTransform == null) return;

        Vector3 muzzle = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.40f + transform.forward * 0.55f);
        Vector3 aimCenter = GetTargetAimPoint();
        Vector3 spread = Random.insideUnitSphere * (isAerialDoorGunner ? 0.55f : 0.24f);
        Vector3 targetPt = aimCenter + spread;
        Vector3 shotDir = (targetPt - muzzle).normalized;

        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleFlashTimer = 0.055f;
        }
        if (animator != null) animator.SetTrigger(FireTriggerHash);
        handMount?.TriggerShotKick(1.0f);
        if (muzzlePoint != null) TacticalVfxBank.SpawnMuzzleFlash(muzzlePoint, Vector3.zero, Quaternion.identity, isAerialDoorGunner ? 0.78f : 0.48f, fpsView: false);

        if (spatialAudio != null)
        {
            AudioClip shotClip = TacticalAudioBank.GetWeaponFireClip(slotIndex % 2 == 0 ? WeaponId.ACR : WeaponId.M16A3);
            if (shotClip != null)
            {
                spatialAudio.pitch = Random.Range(0.94f, 1.07f);
                spatialAudio.PlayOneShot(shotClip, isAerialDoorGunner ? 0.56f : 0.44f);
            }
        }

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzle, targetPt, -shotDir, true, false);
        if (isAerialDoorGunner)
        {
            pool.EjectCasing(muzzle - transform.forward * 0.28f, transform.rotation);
        }

        bool interceptingMissile = currentEnemyMissile != null || currentEnemyAirRocket != null;
        float hitChance = interceptingMissile ? 0.90f : (isAerialDoorGunner ? 0.72f : 0.66f);
        float dmgMul = isAerialDoorGunner ? 1.45f : 1.0f;
        if (Random.value <= hitChance)
        {
            if (currentEnemyMissile != null && currentEnemyMissile.IsActive)
            {
                currentEnemyMissile.TakeDamage(16f, targetPt, -shotDir);
            }
            else if (currentEnemyAirRocket != null && currentEnemyAirRocket.IsActive)
            {
                currentEnemyAirRocket.TakeDamage(14f, targetPt, -shotDir);
            }
            else if (currentEnemyBot != null && !currentEnemyBot.IsDead)
            {
                currentEnemyBot.ApplyDamage(20f * dmgMul, false, targetPt, -shotDir, shotDir, 3.6f);
            }
            else if (currentEnemyMonster != null && !currentEnemyMonster.IsDead)
            {
                currentEnemyMonster.ApplyDamage(24f * dmgMul, false, targetPt, -shotDir);
            }
            else if (currentEnemyDrone != null && !currentEnemyDrone.IsDestroyed)
            {
                currentEnemyDrone.TakeDamage(24f * dmgMul, targetPt, -shotDir);
            }
            else if (currentEnemyTurret != null && !currentEnemyTurret.IsDestroyed)
            {
                currentEnemyTurret.TakeDamage(26f * dmgMul, targetPt, -shotDir);
            }
            else if (currentEnemyDamageable != null)
            {
                currentEnemyDamageable.TakeDamage(28f * dmgMul, targetPt, -shotDir);
            }
        }
    }
}
