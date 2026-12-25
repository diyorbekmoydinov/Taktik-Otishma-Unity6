using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Call of Duty: Modern Warfare darajasidagi 4-slotli Universal FPS qurol boshqaruvchisi (Zero-GC):
/// - 2-tartibli prujina-dempfer (Spring-Damper) otish tepkisi, tushish og'irligi va kamera silkinishi
/// - Taktik (patron qolgan — tez) va To'liq (bo'sh — zatvor tortishli) o'qlash animatsiyasi
/// - MW2019 High-Ready Tactical Sprint, ADS cant o'tishi, inertsion burilish va [F] qurol ko'rish
/// - [G] Qurolni yerga tashlash, [E] Yerdagi yoki o'lgan botdagi qurolni ko'tarib olish
/// </summary>
public class FpsWeaponController : MonoBehaviour
{
    private struct InventorySlot
    {
        public WeaponId Id;
        public int Ammo;
        public int Reserve;
    }

    private struct WeaponVisualEntry
    {
        public GameObject Root;
        public Transform RightGrip;
        public Transform LeftGrip;
        public Transform MagPoint;
        public Transform BoltPoint;
        public Transform Muzzle;
        public Transform Eject;
        public Transform AimSight;
        public Transform MagVisual;
        public Vector3 MagDefaultLocalPos;
        public Quaternion MagDefaultLocalRot;
        public Vector3 MagPullAxisLocal;
        public Transform BoltVisual;
        public Vector3 BoltDefaultLocalPos;
        public Vector3 BoltPullAxisLocal;
    }

    [Header("Yagona FPS Qo'l Bog'lanishlari")]
    public UniversalFpsHandsRig handsRig;
    public Transform weaponPivot;

    [Header("Legacy / Umumiy Bog'lanishlar")]
    public Animator animator;
    public Transform muzzlePoint;
    public Transform ejectionPort;
    public Camera playerCamera;
    public PlayerMovement playerMovement;
    public StealthTakedownController stealthController;
    public GameObject rifleVisualRoot;
    public GameObject knifeHandsRoot;
    public Animator knifeAnimator;

    [Header("Aktiv Qurol Xususiyatlari")]
    public string weaponName = "M16A3 AUTO";
    public float damage = 28f;
    public float fireRate = 10.5f;
    public float range = 180f;
    public int magazineSize = 30;
    public float reloadDuration = 1.25f;
    public float bulletSpawnForwardOffset = 0.42f;

    [Header("Pozitsiyalar (Hip / ADS / Sprint)")]
    public Vector3 hipLocalPos = Vector3.zero;
    public Vector3 adsLocalPos = new Vector3(-0.08f, 0.03f, -0.05f);
    public Vector3 sprintLocalPos = new Vector3(0.04f, -0.05f, 0.02f);
    public Vector3 sprintLocalEuler = new Vector3(12f, -24f, 6f);
    public float adsSpeed = 16.5f;
    public float recoilKickZ = 0.032f;
    public float recoilPitchKick = 1.4f;

    public bool UsesUnifiedRig => handsRig != null && weaponPivot != null;
    public bool UsesMultiViewmodelMode { get; set; }
    public WeaponPickup FocusedPickup { get; private set; }
    public WeaponId ActiveWeaponId => slots[ActiveSlotIndex].Id;
    public int CurrentAmmo { get; private set; }
    public int CurrentReserveAmmo { get; private set; }
    public bool IsReloading { get; private set; }
    public bool IsAiming { get; private set; }
    public float AdsBlend => adsBlend;
    public bool IsSniperScoped => IsAiming && ActiveWeaponId == WeaponId.SniperRifle && adsBlend >= 0.72f;
    public bool IsHolstered => ActiveWeaponId == WeaponId.None || ActiveWeaponId == WeaponId.TacticalKnife;
    public bool IsKnifeEquipped => ActiveWeaponId == WeaponId.TacticalKnife;
    public bool IsEmptyHands => ActiveWeaponId == WeaponId.None;
    public float ReloadProgress { get; private set; }
    public float CameraRecoilPitch { get; private set; }
    public float CameraRecoilRoll { get; private set; }
    public float CrosshairRecoilBloom { get; private set; }
    public float HitMarkerTimer { get; private set; }
    public bool InputEnabled { get; set; } = true;
    // Mashina haydash kabi tashqi holatlar uchun: true bo'lsa viewmodel HECH QACHON ko'rsatilmaydi:
    public bool SuppressViewmodel { get; set; }
    public int ActiveSlotIndex { get; private set; }
    public int SlotCount => slots.Length;
    public int VisibleSlotCount => slots.Length >= 4 && slots[3].Id != WeaponId.None ? 4 : (slots.Length >= 3 && slots[2].Id != WeaponId.None ? 3 : (slots.Length >= 2 && slots[1].Id != WeaponId.None ? 2 : 1));
    public float ActiveAdsFov => WeaponCatalog.Get(ActiveWeaponId).AdsFov;
    public int ActiveMagazineSize => magazineSize;
    public Action<Vector3, Vector3, Vector3, bool> OnShotFired;

    private static readonly int ShootHash = Animator.StringToHash("Shoot");
    private static readonly int ReloadHash = Animator.StringToHash("Reload");
    private static readonly int ReloadEmptyHash = Animator.StringToHash("ReloadEmpty");
    private static readonly int WatchHash = Animator.StringToHash("Watch");
    private static readonly int TakeHash = Animator.StringToHash("Take");
    private static readonly int IsHiddenHash = Animator.StringToHash("IsHidden");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsSprintingHash = Animator.StringToHash("IsSprinting");
    private static readonly int KnifeStabHash = Animator.StringToHash("Stab");

    private const float EquipDrawDuration = 0.24f;
    private const float InspectDuration = 1.85f;
    private const float PosSpringStiffness = 220f;
    private const float PosSpringDamping = 18f;
    private const float RotSpringStiffness = 240f;
    private const float RotSpringDamping = 17f;
    private const float CamRollStiffness = 180f;
    private const float CamRollDamping = 16f;

    private readonly InventorySlot[] slots = new InventorySlot[4];
    private readonly WeaponVisualEntry[] weaponCache = new WeaponVisualEntry[10];
    private readonly FpsViewmodelRig[] viewmodelCache = new FpsViewmodelRig[10];
    private readonly bool[] viewmodelPolished = new bool[10];
    private static readonly RaycastHit[] shotHitBuffer = new RaycastHit[24];
    private static readonly Dictionary<EntityId, byte> surfaceFlagCache = new Dictionary<EntityId, byte>(128);
    private const byte SurfaceFlagAllowHole = 1;
    private const byte SurfaceFlagMetal = 2;
    private FpsViewmodelRig activeViewmodel;
    private bool lastAnimMoving;
    private bool lastAnimSprinting;

    private AudioSource audioSource;
    private AudioSource reloadAudio;
    private AudioReverbFilter weaponReverbFilter;
    private MatchMode lastAcousticMode = (MatchMode)(-1);
    private float nextAcousticCheckTime;
    private Light muzzleLight;
    private ParticleSystem gunSmokePs;
    private static Material cachedGunSmokeMat;
    private float nextGunSmokeTime;
    private bool prewarmStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedGunSmokeMat = null;
        surfaceFlagCache.Clear();
    }
    private float nextFireTime;
    private float nextScrollSwitchTime;
    private float bobTimer;
    private float breatheTimer;
    private float muzzleFlashTimer;
    private float doorReachTimer;
    private float knifeSlashTimer;
    private float equipDrawTimer;
    private float inspectTimer;
    private float adsBlend;
    private bool wasGrounded = true;

    private Vector3 springPos;
    private Vector3 springPosVel;
    private Vector3 springRotEuler;
    private Vector3 springRotVel;
    private float camRollVel;
    private Vector3 swayRotEuler;

    private Vector3 activeAdsLocalPos;
    private Quaternion activeHipLocalRot = Quaternion.identity;
    private Quaternion activeSprintLocalRot = Quaternion.identity;
    private Vector3 knifeDefaultLocalPos;
    private Quaternion knifeDefaultLocalRot = Quaternion.identity;
    private bool knifeBaseCaptured;
    private bool initialized;
    private int preTakedownSlot = -1;
    private bool forcedKnifeTakedown;

    private bool magHeldInLeftHand;
    private int magHeldWeaponIdx = -1;
    private Vector3 magOffsetInLeftHandPos;
    private Quaternion magOffsetInLeftHandRot = Quaternion.identity;

    public void PlayDoorOpenReach()
    {
        doorReachTimer = 0.38f;
        inspectTimer = 0f;
        if (handsRig != null)
        {
            handsRig.TriggerDoorReach();
        }
    }

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (playerMovement == null) playerMovement = GetComponentInParent<PlayerMovement>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 1.0f;

        weaponReverbFilter = GetComponent<AudioReverbFilter>();
        if (weaponReverbFilter == null) weaponReverbFilter = gameObject.AddComponent<AudioReverbFilter>();
        weaponReverbFilter.reverbPreset = AudioReverbPreset.User;
        weaponReverbFilter.dryLevel = 0f;
        weaponReverbFilter.roomHF = -400f;
        weaponReverbFilter.roomLF = -200f;
        weaponReverbFilter.diffusion = 85f;
        weaponReverbFilter.density = 90f;
        UpdateEnvironmentAcoustics(true);

        reloadAudio = gameObject.AddComponent<AudioSource>();
        reloadAudio.playOnAwake = false;
        reloadAudio.spatialBlend = 0f;
        reloadAudio.volume = 1.0f;

        InitDefaultLoadout();
        ApplySlotConfig(0, false);
        initialized = true;
    }

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        SetupMuzzleLight();
        BallisticPool.GetOrCreate();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        if (!prewarmStarted && !UsesUnifiedRig)
        {
            prewarmStarted = true;
            StartCoroutine(PrewarmCommonWeaponsAsync());
        }
    }

    private IEnumerator PrewarmCommonWeaponsAsync()
    {
        yield return null;
        yield return null;

        WeaponId[] warmList =
        {
            WeaponId.ACR,
            WeaponId.AK74M,
            WeaponId.Smg,
            WeaponId.Saiga,
            WeaponId.TacticalPistol,
            WeaponId.SniperRifle,
            WeaponId.M16A3
        };

        for (int i = 0; i < warmList.Length; i++)
        {
            WeaponId id = warmList[i];
            int idx = (int)id;
            if (idx < 0 || idx >= viewmodelCache.Length || viewmodelCache[idx] != null) continue;

            WeaponSpec spec = WeaponCatalog.Get(id);
            if (string.IsNullOrEmpty(spec.FpsViewmodelPath)) continue;

            ResourceRequest req = Resources.LoadAsync<GameObject>(spec.FpsViewmodelPath);
            while (req != null && !req.isDone)
            {
                yield return null;
            }

            if (viewmodelCache[idx] != null) continue;
            GameObject loaded = req != null ? (req.asset as GameObject) : null;
            if (loaded == null) continue;

            FpsViewmodelRig rig = InstantiateBakedViewmodelFromPrefab(id, spec, loaded);
            if (rig != null)
            {
                if (!viewmodelPolished[idx])
                {
                    ApplyBakedViewmodelAdsPolish(id, rig);
                    viewmodelPolished[idx] = true;
                }
                if (activeViewmodel != rig)
                {
                    rig.gameObject.SetActive(false);
                }
            }
            yield return null;
            yield return null;
        }
    }

    void OnEnable()
    {
        if (!initialized) return;
        IsReloading = false;
        ReloadProgress = 0f;
        inspectTimer = 0f;
        ReleaseHeldMagazine();
        ApplySlotConfig(ActiveSlotIndex, true);
    }

    void OnDisable()
    {
        FocusedPickup = null;
        if (reloadAudio != null && reloadAudio.isPlaying) reloadAudio.Stop();
        if (animator != null) animator.speed = 1f;
        ReleaseHeldMagazine();
    }

    private void InitDefaultLoadout()
    {
        // O'yin boshida faqat 1 ta qurol beriladi, qolgan qurollar askarlardan olinadi:
        WeaponId primary = Resources.Load<GameObject>("Weapons/ACR_FPS_Hands") != null ? WeaponId.ACR : WeaponId.M16A3;

        slots[0] = new InventorySlot { Id = primary, Ammo = WeaponCatalog.Get(primary).MagSize, Reserve = GetStartingReserve(primary) };
        slots[1] = new InventorySlot { Id = WeaponId.None, Ammo = 0, Reserve = 0 };
        slots[2] = new InventorySlot { Id = WeaponId.None, Ammo = 0, Reserve = 0 };
        slots[3] = new InventorySlot { Id = WeaponId.None, Ammo = 0, Reserve = 0 };
    }

    private static int GetStartingReserve(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Saiga: return 16;
            case WeaponId.SniperRifle: return 15;
            case WeaponId.M4DMR: return 30;
            case WeaponId.TacticalPistol: return 45;
            case WeaponId.Smg: return 64;
            case WeaponId.ACR:
            case WeaponId.M16A3:
            case WeaponId.AK74M: return 60;
            default: return 0;
        }
    }

    private static int GetMaxReserve(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Saiga: return 48;
            case WeaponId.SniperRifle: return 40;
            case WeaponId.M4DMR: return 75;
            case WeaponId.TacticalPistol: return 120;
            case WeaponId.Smg: return 192;
            case WeaponId.ACR:
            case WeaponId.M16A3:
            case WeaponId.AK74M: return 150;
            default: return 0;
        }
    }

    public void ReinitializeLoadout()
    {
        InitDefaultLoadout();
        ApplySlotConfig(0, false);
    }

    public void SetActiveViewmodelVisible(bool visible)
    {
        bool show = visible && !SuppressViewmodel;
        if (activeViewmodel != null)
        {
            activeViewmodel.gameObject.SetActive(show && !IsSniperScoped);
        }
        if (handsRig != null)
        {
            handsRig.gameObject.SetActive(show);
        }
        if (weaponPivot != null)
        {
            weaponPivot.gameObject.SetActive(show);
        }
        if (knifeHandsRoot != null)
        {
            bool allowKnife = show && IsKnifeEquipped && (stealthController == null || !stealthController.IsPerformingTakedown);
            knifeHandsRoot.SetActive(allowKnife);
        }
        if (rifleVisualRoot != null)
        {
            rifleVisualRoot.SetActive(show && !IsHolstered);
        }
    }

    public WeaponId GetSlotWeaponId(int idx)
    {
        if (idx < 0 || idx >= slots.Length) return WeaponId.None;
        return slots[idx].Id;
    }

    public string GetSlotShortName(int idx)
    {
        if (idx < 0 || idx >= slots.Length) return string.Empty;
        WeaponId id = slots[idx].Id;
        if (id == WeaponId.None)
        {
            return "BO'SH";
        }
        return WeaponCatalog.Get(id).ShortName;
    }

    public void SelectSlot(int idx)
    {
        if (idx < 0 || idx >= slots.Length || idx == ActiveSlotIndex) return;
        if (slots[idx].Id == WeaponId.None) return;

        slots[ActiveSlotIndex].Ammo = CurrentAmmo;
        slots[ActiveSlotIndex].Reserve = CurrentReserveAmmo;
        ApplySlotConfig(idx, true);
    }

    public void ResetMagazine()
    {
        StopAllCoroutines();
        if (reloadAudio != null) reloadAudio.Stop();
        if (animator != null) animator.speed = 1f;
        IsReloading = false;
        ReloadProgress = 0f;
        forcedKnifeTakedown = false;
        inspectTimer = 0f;
        ReleaseHeldMagazine();
        handsRig?.SetReloadState(false, 0f, true);
        InitDefaultLoadout();
        ApplySlotConfig(0, false);
    }

    public void RefillAllAmmo()
    {
        AddAmmoForAllFirearms(30, 8);
    }

    public void GiveWeaponToPlayer(WeaponId id)
    {
        WeaponSpec spec = WeaponCatalog.Get(id);
        if (spec.Category != WeaponCategory.Firearm) return;

        if (ActiveSlotIndex >= 0 && ActiveSlotIndex < slots.Length)
        {
            slots[ActiveSlotIndex].Ammo = CurrentAmmo;
            slots[ActiveSlotIndex].Reserve = CurrentReserveAmmo;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Id == id)
            {
                slots[i].Ammo = spec.MagSize;
                slots[i].Reserve = Mathf.Max(slots[i].Reserve, GetStartingReserve(id));
                ApplySlotConfig(i, i != ActiveSlotIndex);
                return;
            }
        }

        int targetSlot = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Id == WeaponId.None)
            {
                targetSlot = i;
                break;
            }
        }
        if (targetSlot < 0)
        {
            targetSlot = (ActiveSlotIndex >= 0 && ActiveSlotIndex < slots.Length &&
                          WeaponCatalog.Get(slots[ActiveSlotIndex].Id).Category == WeaponCategory.Firearm)
                ? ActiveSlotIndex
                : 0;
        }

        slots[targetSlot].Id = id;
        slots[targetSlot].Ammo = spec.MagSize;
        slots[targetSlot].Reserve = GetStartingReserve(id);
        ApplySlotConfig(targetSlot, true);
    }

    public int AddAmmoForAllFirearms(int rifleRounds, int shotgunShells)
    {
        int totalAdded = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            WeaponId id = slots[i].Id;
            WeaponSpec spec = WeaponCatalog.Get(id);
            if (spec.Category != WeaponCategory.Firearm) continue;

            int cap = GetMaxReserve(id);
            int amount = id == WeaponId.Saiga ? shotgunShells : rifleRounds;
            int before = slots[i].Reserve;
            int after = Mathf.Min(cap, before + Mathf.Max(0, amount));
            slots[i].Reserve = after;
            totalAdded += Mathf.Max(0, after - before);
        }

        if (ActiveSlotIndex >= 0 && ActiveSlotIndex < slots.Length)
        {
            CurrentReserveAmmo = slots[ActiveSlotIndex].Reserve;
        }
        return totalAdded;
    }

    public void BeginForcedKnifeTakedown()
    {
        if (!UsesUnifiedRig) return;

        StopAllCoroutines();
        if (reloadAudio != null) reloadAudio.Stop();
        IsReloading = false;
        ReloadProgress = 0f;
        inspectTimer = 0f;
        ReleaseHeldMagazine();
        handsRig?.SetReloadState(false, 0f, true);

        preTakedownSlot = ActiveSlotIndex;
        forcedKnifeTakedown = true;
        ActivateUnifiedWeaponVisual(WeaponId.TacticalKnife);

        WeaponSpec knifeSpec = WeaponCatalog.Get(WeaponId.TacticalKnife);
        weaponPivot.localPosition = knifeSpec.HipLocalPos;
        weaponPivot.localRotation = Quaternion.Euler(knifeSpec.HipLocalEuler);
        handsRig.SetPoseMode(UniversalFpsHandsRig.HandsPoseMode.Knife);
        handsRig.TriggerKnifeSlash(true);
    }

    public void EndForcedKnifeTakedown()
    {
        if (!forcedKnifeTakedown) return;
        forcedKnifeTakedown = false;
        int restoreSlot = preTakedownSlot >= 0 && preTakedownSlot < slots.Length ? preTakedownSlot : 0;
        preTakedownSlot = -1;
        ApplySlotConfig(restoreSlot, false);
    }

    private void ApplySlotConfig(int idx, bool playAnim)
    {
        StopAllCoroutines();
        if (reloadAudio != null) reloadAudio.Stop();
        IsReloading = false;
        ReloadProgress = 0f;
        inspectTimer = 0f;
        ReleaseHeldMagazine();
        handsRig?.SetReloadState(false, 0f, true);

        ActiveSlotIndex = idx;
        WeaponId id = slots[idx].Id;
        WeaponSpec spec = WeaponCatalog.Get(id);

        weaponName = spec.DisplayName;
        damage = spec.Damage;
        fireRate = spec.FireRate;
        range = spec.Range;
        magazineSize = spec.MagSize;
        if (spec.ReloadDuration > 0f) reloadDuration = spec.ReloadDuration;
        recoilKickZ = spec.RecoilKickZ;
        recoilPitchKick = spec.RecoilPitch;
        CurrentAmmo = slots[idx].Ammo;
        CurrentReserveAmmo = slots[idx].Reserve;
        CrosshairRecoilBloom = 0f;

        if (playerMovement != null)
        {
            playerMovement.SpeedMultiplier = spec.SpeedMultiplier;
        }

        if (UsesUnifiedRig)
        {
            ActivateUnifiedWeaponVisual(id);
            hipLocalPos = spec.HipLocalPos;
            sprintLocalPos = spec.SprintLocalPos;
            sprintLocalEuler = spec.SprintLocalEuler;
            activeHipLocalRot = Quaternion.Euler(spec.HipLocalEuler);
            activeSprintLocalRot = Quaternion.Euler(spec.SprintLocalEuler);

            UniversalFpsHandsRig.HandsPoseMode pose = spec.Category == WeaponCategory.Firearm
                ? UniversalFpsHandsRig.HandsPoseMode.Rifle
                : (spec.Category == WeaponCategory.Melee
                    ? UniversalFpsHandsRig.HandsPoseMode.Knife
                    : UniversalFpsHandsRig.HandsPoseMode.EmptyHands);
            handsRig.SetPoseMode(pose);

            if (playAnim)
            {
                equipDrawTimer = EquipDrawDuration;
                weaponPivot.localPosition = hipLocalPos + new Vector3(0.04f, -0.22f, -0.06f);
                weaponPivot.localRotation = activeHipLocalRot * Quaternion.Euler(32f, -16f, -14f);
                handsRig.SnapIkNextFrame();
            }
            else
            {
                equipDrawTimer = 0f;
            }
            return;
        }

        if (UsesMultiViewmodelMode)
        {
            ActivateBakedViewmodel(id, playAnim);
            return;
        }

        if (rifleVisualRoot != null)
        {
            rifleVisualRoot.SetActive(!IsHolstered);
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(IsHiddenHash, IsHolstered);
            if (playAnim && !IsHolstered)
            {
                animator.ResetTrigger(TakeHash);
                animator.SetTrigger(TakeHash);
            }
        }

        if (knifeHandsRoot != null)
        {
            if (!knifeBaseCaptured)
            {
                knifeDefaultLocalPos = knifeHandsRoot.transform.localPosition;
                knifeDefaultLocalRot = knifeHandsRoot.transform.localRotation;
                knifeBaseCaptured = true;
            }
            bool allowShowKnife = IsKnifeEquipped && (stealthController == null || !stealthController.IsPerformingTakedown);
            knifeHandsRoot.SetActive(allowShowKnife);
        }
    }

    private void ActivateBakedViewmodel(WeaponId id, bool playAnim)
    {
        int targetIdx = (int)id;
        for (int i = 0; i < viewmodelCache.Length; i++)
        {
            if (viewmodelCache[i] != null && i != targetIdx)
            {
                viewmodelCache[i].gameObject.SetActive(false);
            }
        }

        if (knifeHandsRoot != null)
        {
            if (!knifeBaseCaptured)
            {
                knifeDefaultLocalPos = knifeHandsRoot.transform.localPosition;
                knifeDefaultLocalRot = knifeHandsRoot.transform.localRotation;
                knifeBaseCaptured = true;
            }
            bool allowShowKnife = IsKnifeEquipped && (stealthController == null || !stealthController.IsPerformingTakedown);
            knifeHandsRoot.SetActive(allowShowKnife);
        }

        WeaponSpec spec = WeaponCatalog.Get(id);
        if (spec.Category != WeaponCategory.Firearm)
        {
            activeViewmodel = null;
            animator = null;
            muzzlePoint = null;
            ejectionPort = null;
            equipDrawTimer = 0f;
            return;
        }

        WeaponHudIconGenerator.DeferCapture(6);
        FpsViewmodelRig rig = EnsureBakedViewmodel(id, spec);
        if (rig != null && !viewmodelPolished[targetIdx])
        {
            ApplyBakedViewmodelAdsPolish(id, rig);
            viewmodelPolished[targetIdx] = true;
        }
        activeViewmodel = rig;
        if (rig == null)
        {
            animator = null;
            muzzlePoint = null;
            ejectionPort = null;
            return;
        }

        rig.gameObject.SetActive(!SuppressViewmodel);
        animator = rig.animator;
        muzzlePoint = rig.muzzlePoint;
        ejectionPort = rig.ejectionPort;
        hipLocalPos = rig.hipLocalPos;
        adsLocalPos = rig.adsLocalPos;
        sprintLocalPos = rig.sprintLocalPos;
        sprintLocalEuler = rig.sprintLocalEuler;
        if (spec.ReloadDuration > 0f) reloadDuration = spec.ReloadDuration;
        else if (rig.reloadDuration > 0f) reloadDuration = rig.reloadDuration * 0.62f;

        if (animator != null) animator.speed = 1f;

        if (muzzleLight != null)
        {
            muzzleLight.transform.SetParent(muzzlePoint != null ? muzzlePoint : transform, false);
            muzzleLight.transform.localPosition = Vector3.zero;
        }

        lastAnimMoving = false;
        lastAnimSprinting = false;

        if (animator != null && animator.isActiveAndEnabled)
        {
            if (rig.hasWalkAnim) animator.SetBool(IsMovingHash, false);
            if (rig.hasRunAnim) animator.SetBool(IsSprintingHash, false);
            if (playAnim && rig.hasDrawAnim)
            {
                animator.ResetTrigger(TakeHash);
                animator.SetTrigger(TakeHash);
                equipDrawTimer = 0f;
                return;
            }
        }

        equipDrawTimer = playAnim ? 0.28f : 0f;
    }

    private FpsViewmodelRig EnsureBakedViewmodel(WeaponId id, in WeaponSpec spec)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= viewmodelCache.Length) return null;
        if (viewmodelCache[idx] != null) return viewmodelCache[idx];
        if (string.IsNullOrEmpty(spec.FpsViewmodelPath)) return null;

        GameObject prefab = Resources.Load<GameObject>(spec.FpsViewmodelPath);
        if (prefab == null && id == WeaponId.AK74M) prefab = Resources.Load<GameObject>("Weapons/AK74M_New/source/FpsAnims");
        if (prefab == null && id == WeaponId.SniperRifle) prefab = Resources.Load<GameObject>("Weapons/Sniper_New/source/BoltActionRifle");
        if (prefab == null && id == WeaponId.TacticalPistol) prefab = Resources.Load<GameObject>("Weapons/Pistol_New/source/Armpist");
        if (prefab == null) prefab = Resources.Load<GameObject>("Weapons/M16A3_FPS_Hands");
        if (prefab == null) return null;

        return InstantiateBakedViewmodelFromPrefab(id, spec, prefab);
    }

    private FpsViewmodelRig InstantiateBakedViewmodelFromPrefab(WeaponId id, in WeaponSpec spec, GameObject prefab)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= viewmodelCache.Length || prefab == null) return null;
        if (viewmodelCache[idx] != null) return viewmodelCache[idx];

        GameObject go = Instantiate(prefab, transform);
        go.name = "VM_" + spec.ShortName;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        // FBX/prefab ichidagi ortiqcha kamera, chiroq va koliderlarni tozalash:
        Camera[] extraCams = go.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < extraCams.Length; i++) if (extraCams[i] != null) Destroy(extraCams[i]);
        Light[] extraLights = go.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < extraLights.Length; i++) if (extraLights[i] != null) Destroy(extraLights[i]);
        AudioListener[] extraListeners = go.GetComponentsInChildren<AudioListener>(true);
        for (int i = 0; i < extraListeners.Length; i++) if (extraListeners[i] != null) Destroy(extraListeners[i]);
        Collider[] extraCols = go.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < extraCols.Length; i++) if (extraCols[i] != null) Destroy(extraCols[i]);

        FpsViewmodelRig rig = go.GetComponent<FpsViewmodelRig>();
        FpsWeaponController legacy = go.GetComponent<FpsWeaponController>();
        if (legacy != null)
        {
            if (rig == null) rig = go.AddComponent<FpsViewmodelRig>();
            rig.animator = legacy.animator != null ? legacy.animator : go.GetComponentInChildren<Animator>();
            rig.muzzlePoint = legacy.muzzlePoint;
            rig.ejectionPort = legacy.ejectionPort;
            rig.hipLocalPos = legacy.hipLocalPos;
            rig.adsLocalPos = new Vector3(-0.076f, -0.024f, -0.06f);
            rig.sprintLocalPos = legacy.sprintLocalPos;
            rig.sprintLocalEuler = legacy.sprintLocalEuler;
            rig.reloadDuration = legacy.reloadDuration;
            rig.hasInspectAnim = true;
            rig.hasDrawAnim = true;
            Destroy(legacy);

            // AudioReverbFilter ni AudioSource dan OLDIN o'chiramiz (Unity "Can't remove AudioSource" xatosiz!):
            AudioReverbFilter[] childReverbs = go.GetComponents<AudioReverbFilter>();
            for (int i = 0; i < childReverbs.Length; i++) Destroy(childReverbs[i]);
            AudioSource[] childAudio = go.GetComponents<AudioSource>();
            for (int i = 0; i < childAudio.Length; i++) Destroy(childAudio[i]);
        }
        else if (rig == null)
        {
            rig = go.AddComponent<FpsViewmodelRig>();
            rig.animator = go.GetComponentInChildren<Animator>();
            rig.hipLocalPos = spec.HipLocalPos != Vector3.zero ? spec.HipLocalPos : new Vector3(0.06f, -0.14f, 0.22f);
            rig.adsLocalPos = rig.hipLocalPos + new Vector3(-0.06f, 0.03f, -0.05f);
            rig.sprintLocalPos = spec.SprintLocalPos;
            rig.sprintLocalEuler = spec.SprintLocalEuler;
            rig.reloadDuration = spec.ReloadDuration;

            // Yangi yuklangan FBX o'lchamini FPS kameraga moslash:
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool hasB = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasB) { b = rends[i].bounds; hasB = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            if (hasB && b.size.magnitude > 0.001f)
            {
                float mag = b.size.magnitude;
                if (mag > 2.2f || mag < 0.25f)
                {
                    float normScale = 0.85f / mag;
                    go.transform.localScale = Vector3.one * normScale;
                }
            }

            GameObject muz = new GameObject("AutoMuzzlePoint");
            muz.transform.SetParent(go.transform, false);
            muz.transform.localPosition = new Vector3(0f, 0.06f, 0.52f);
            rig.muzzlePoint = muz.transform;
        }

        viewmodelCache[idx] = rig;
        DisableShadowCasting(go);
        return rig;
    }

    private static void DisableShadowCasting(GameObject root)
    {
        if (root == null) return;
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] != null) rends[i].shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void ActivateUnifiedWeaponVisual(WeaponId id)
    {
        for (int i = 0; i < weaponCache.Length; i++)
        {
            if (weaponCache[i].Root != null && i != (int)id)
            {
                RestoreMagAndBoltVisual(weaponCache[i]);
                weaponCache[i].Root.SetActive(false);
            }
        }

        if (id == WeaponId.None)
        {
            muzzlePoint = null;
            ejectionPort = null;
            handsRig.SetWeaponGripTargets(null, null, null, null);
            activeAdsLocalPos = Vector3.zero;
            return;
        }

        WeaponVisualEntry entry = EnsureWeaponEntry(id);
        if (entry.Root == null)
        {
            handsRig.SetWeaponGripTargets(null, null, null, null);
            return;
        }

        entry.Root.SetActive(true);
        RestoreMagAndBoltVisual(entry);

        muzzlePoint = entry.Muzzle;
        ejectionPort = entry.Eject;
        handsRig.SetWeaponGripTargets(entry.RightGrip, entry.LeftGrip, entry.MagPoint, entry.BoltPoint);

        if (entry.AimSight != null)
        {
            Vector3 sightLocal = entry.AimSight.localPosition;
            activeAdsLocalPos = new Vector3(-sightLocal.x, -sightLocal.y - 0.008f, 0.24f);
        }
        else
        {
            activeAdsLocalPos = new Vector3(0f, -0.095f, 0.22f);
        }

        if (muzzleLight != null)
        {
            muzzleLight.transform.SetParent(muzzlePoint != null ? muzzlePoint : weaponPivot, false);
            muzzleLight.transform.localPosition = Vector3.zero;
        }
    }

    private WeaponVisualEntry EnsureWeaponEntry(WeaponId id)
    {
        int index = (int)id;
        if (index < 0 || index >= weaponCache.Length) return default;
        if (weaponCache[index].Root != null) return weaponCache[index];

        WeaponSpec spec = WeaponCatalog.Get(id);
        if (string.IsNullOrEmpty(spec.PrefabResourcePath)) return default;

        GameObject prefab = Resources.Load<GameObject>(spec.PrefabResourcePath);
        if (prefab == null) return default;

        GameObject go = Instantiate(prefab, weaponPivot);
        go.name = "FPS_" + spec.ShortName;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        SciFiWeapon sw = go.GetComponent<SciFiWeapon>();
        if (sw != null) sw.enabled = false;

        Transform rightGrip = FindChildIgnoreCase(go.transform, "RightHandGrip");
        Transform leftGrip = FindChildIgnoreCase(go.transform, "FpsLeftHandPalm");
        if (leftGrip == null) leftGrip = FindChildIgnoreCase(go.transform, "LeftHandGrip");
        Transform magPoint = FindChildIgnoreCase(go.transform, "FpsMagPalm");
        if (magPoint == null) magPoint = FindChildIgnoreCase(go.transform, "MagPoint");
        Transform boltPoint = FindChildIgnoreCase(go.transform, "FpsBoltPalm");
        if (boltPoint == null) boltPoint = FindChildIgnoreCase(go.transform, "BoltPoint");
        Transform muzzle = FindChildIgnoreCase(go.transform, "MuzzlePoint");
        Transform eject = FindChildIgnoreCase(go.transform, "EjectionPort");
        Transform sight = FindChildIgnoreCase(go.transform, "AimSightPoint");
        Transform magVis = FindChildIgnoreCase(go.transform, "mag_low");
        if (magVis == null) magVis = FindChildIgnoreCase(go.transform, "mag");
        Transform boltVis = FindChildIgnoreCase(go.transform, "bolt_low");
        if (boltVis == null) boltVis = FindChildIgnoreCase(go.transform, "bolt");

        Vector3 magPullAxis = Vector3.down;
        if (magVis != null && magVis.parent != null)
        {
            Vector3 worldDown = go.transform.TransformDirection(Vector3.down);
            magPullAxis = magVis.parent.InverseTransformVector(worldDown).normalized;
        }

        Vector3 boltPullAxis = Vector3.back;
        if (boltVis != null && boltVis.parent != null)
        {
            Vector3 worldBack = go.transform.TransformDirection(Vector3.back);
            boltPullAxis = boltVis.parent.InverseTransformVector(worldBack).normalized;
        }

        WeaponVisualEntry entry = new WeaponVisualEntry
        {
            Root = go,
            RightGrip = rightGrip,
            LeftGrip = leftGrip,
            MagPoint = magPoint,
            BoltPoint = boltPoint,
            Muzzle = muzzle,
            Eject = eject,
            AimSight = sight,
            MagVisual = magVis,
            MagDefaultLocalPos = magVis != null ? magVis.localPosition : Vector3.zero,
            MagDefaultLocalRot = magVis != null ? magVis.localRotation : Quaternion.identity,
            MagPullAxisLocal = magPullAxis,
            BoltVisual = boltVis,
            BoltDefaultLocalPos = boltVis != null ? boltVis.localPosition : Vector3.zero,
            BoltPullAxisLocal = boltPullAxis
        };

        weaponCache[index] = entry;
        DisableShadowCasting(go);
        return entry;
    }

    private void UpdateEnvironmentAcoustics(bool force)
    {
        if (weaponReverbFilter == null) return;
        MatchMode curMode = ArenaMatchManager.Instance != null ? ArenaMatchManager.Instance.Mode : MatchMode.Solo;
        if (!force && curMode == lastAcousticMode) return;
        lastAcousticMode = curMode;

        if (curMode == MatchMode.Campaign)
        {
            // Metro yer osti tunellari: yumshoq aks-sado (qurolning asl o'q ovozini buzmasdan)
            weaponReverbFilter.room = -1550f;
            weaponReverbFilter.decayTime = 0.85f;
            weaponReverbFilter.reflectionsDelay = 0.020f;
            weaponReverbFilter.reflectionsLevel = -1400f;
            weaponReverbFilter.reverbDelay = 0.032f;
            weaponReverbFilter.reverbLevel = -1250f;
        }
        else if (curMode == MatchMode.OpenCity)
        {
            // Ochiq shahar ko'chalari: juda engil tabiiy faza (AK-47/M4 toza original ovozi)
            weaponReverbFilter.room = -2400f;
            weaponReverbFilter.decayTime = 0.45f;
            weaponReverbFilter.reflectionsDelay = 0.048f;
            weaponReverbFilter.reflectionsLevel = -2000f;
            weaponReverbFilter.reverbDelay = 0.062f;
            weaponReverbFilter.reverbLevel = -1900f;
        }
        else
        {
            // Harbiy Arena: toza tabiiy qurol zarbasi, ortiqcha bo'g'iq reverb yo'q
            weaponReverbFilter.room = -2200f;
            weaponReverbFilter.decayTime = 0.50f;
            weaponReverbFilter.reflectionsDelay = 0.025f;
            weaponReverbFilter.reflectionsLevel = -1850f;
            weaponReverbFilter.reverbDelay = 0.038f;
            weaponReverbFilter.reverbLevel = -1750f;
        }
    }

    private void SetupMuzzleLight()
    {
        if (muzzleLight != null) return;

        GameObject lightObj = new GameObject("MuzzleFlashLight");
        Transform parentTr = muzzlePoint != null ? muzzlePoint : (weaponPivot != null ? weaponPivot : transform);
        lightObj.transform.SetParent(parentTr, false);
        muzzleLight = lightObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.shadows = LightShadows.None;
        muzzleLight.renderMode = LightRenderMode.ForceVertex;
        muzzleLight.color = new Color(1.0f, 0.72f, 0.30f, 1f);
        muzzleLight.range = 5.5f;
        muzzleLight.intensity = 4.2f;
        muzzleLight.enabled = false;

        if (gunSmokePs == null)
        {
            GameObject smObj = new GameObject("FpsMuzzleSmokePs");
            smObj.transform.SetParent(parentTr, false);
            gunSmokePs = smObj.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule smMain = gunSmokePs.main;
            smMain.loop = false;
            smMain.playOnAwake = false;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            smMain.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.12f);
            smMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smMain.gravityModifier = -0.18f;
            smMain.maxParticles = 14;
            smMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smMain.startColor = new Color(0.84f, 0.85f, 0.88f, 0.24f);

            ParticleSystem.EmissionModule smEm = gunSmokePs.emission;
            smEm.rateOverTime = 0f;

            ParticleSystem.ShapeModule smShape = gunSmokePs.shape;
            smShape.shapeType = ParticleSystemShapeType.Cone;
            smShape.angle = 14f;
            smShape.radius = 0.012f;

            ParticleSystem.SizeOverLifetimeModule smSol = gunSmokePs.sizeOverLifetime;
            smSol.enabled = true;
            smSol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.2f));

            ParticleSystem.ColorOverLifetimeModule smCol = gunSmokePs.colorOverLifetime;
            smCol.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.86f, 0.86f, 0.88f), 0f), new GradientColorKey(new Color(0.70f, 0.72f, 0.75f), 1f) },
                new[] { new GradientAlphaKey(0.28f, 0f), new GradientAlphaKey(0.14f, 0.45f), new GradientAlphaKey(0f, 1f) });
            smCol.color = g;

            ParticleSystemRenderer psr = gunSmokePs.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                if (cachedGunSmokeMat == null)
                {
                    cachedGunSmokeMat = TacticalVfxBank.CreateSoftParticleMaterial(new Color(0.90f, 0.91f, 0.93f, 0.38f), additive: false);
                }
                psr.sharedMaterial = cachedGunSmokeMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float clampedDt = Mathf.Min(dt, 0.04f);

        if (Time.time >= nextAcousticCheckTime)
        {
            nextAcousticCheckTime = Time.time + 0.5f;
            UpdateEnvironmentAcoustics(false);
        }

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleLight != null)
            {
                muzzleLight.enabled = false;
            }
        }

        CameraRecoilPitch = Mathf.Lerp(CameraRecoilPitch, 0f, dt * 18f);
        float rollVal = CameraRecoilRoll;
        StepSpringFloat(ref rollVal, ref camRollVel, CamRollStiffness, CamRollDamping, clampedDt);
        CameraRecoilRoll = rollVal;
        StepSpring(ref springPos, ref springPosVel, PosSpringStiffness, PosSpringDamping, clampedDt);
        StepSpring(ref springRotEuler, ref springRotVel, RotSpringStiffness, RotSpringDamping, clampedDt);

        if (CrosshairRecoilBloom > 0.001f)
        {
            CrosshairRecoilBloom = Mathf.Lerp(CrosshairRecoilBloom, 0f, 1f - Mathf.Exp(-10.5f * clampedDt));
            if (CrosshairRecoilBloom < 0.05f) CrosshairRecoilBloom = 0f;
        }

        if (HitMarkerTimer > 0f) HitMarkerTimer = Mathf.Max(0f, HitMarkerTimer - dt);
        if (doorReachTimer > 0f) doorReachTimer = Mathf.Max(0f, doorReachTimer - dt);
        if (knifeSlashTimer > 0f) knifeSlashTimer = Mathf.Max(0f, knifeSlashTimer - dt);
        if (equipDrawTimer > 0f) equipDrawTimer = Mathf.Max(0f, equipDrawTimer - dt);
        if (inspectTimer > 0f) inspectTimer = Mathf.Max(0f, inspectTimer - dt);

        if (forcedKnifeTakedown)
        {
            UpdateForcedTakedownKnifePose(dt);
            return;
        }

        if (!InputEnabled || Cursor.lockState != CursorLockMode.Locked)
        {
            FocusedPickup = null;
            IsAiming = false;
            inspectTimer = 0f;
            UpdateViewmodelLocomotionBools(false, false);
            UpdateWeaponPose(null);
            if (!UsesUnifiedRig) UpdateLegacyKnifePose(null);
            if (SuppressViewmodel) SetActiveViewmodelVisible(false);
            return;
        }

        if (playerMovement != null)
        {
            bool nowGrounded = playerMovement.IsGrounded;
            if (!wasGrounded && nowGrounded)
            {
                AddWeaponSpringImpulse(
                    new Vector3(0f, -0.065f, 0f),
                    new Vector3(12f, 0f, -4f),
                    0.75f,
                    0.5f);
            }
            wasGrounded = nowGrounded;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        UpdateFocusedPickup();

        if (kb.digit1Key.wasPressedThisFrame) SelectSlot(0);
        else if (kb.digit2Key.wasPressedThisFrame) SelectSlot(1);
        else if (kb.digit3Key.wasPressedThisFrame) SelectSlot(2);
        else if (kb.digit4Key.wasPressedThisFrame) SelectSlot(3);
        else
        {
            float scrollY = mouse.scroll.ReadValue().y;
            int padSlotDir = GamepadInput.SlotNextPressed ? 1 : (GamepadInput.SlotPrevPressed ? -1 : 0);
            if ((Mathf.Abs(scrollY) > 0.1f || padSlotDir != 0) && Time.time >= nextScrollSwitchTime)
            {
                nextScrollSwitchTime = Time.time + 0.15f;
                int dir = padSlotDir != 0 ? padSlotDir : (scrollY > 0f ? -1 : 1);
                for (int step = 1; step <= slots.Length; step++)
                {
                    int candidate = (ActiveSlotIndex + dir * step + slots.Length * 2) % slots.Length;
                    if (slots[candidate].Id != WeaponId.None)
                    {
                        SelectSlot(candidate);
                        break;
                    }
                }
            }
        }

        if (!IsReloading && (kb.xKey.wasPressedThisFrame || GamepadInput.DropPressed))
        {
            TryDropActiveWeapon();
        }
        else if (FocusedPickup != null && (kb.eKey.wasPressedThisFrame || GamepadInput.InteractPressed))
        {
            TryPickupFocusedWeapon();
        }

        WeaponSpec activeSpec = WeaponCatalog.Get(ActiveWeaponId);
        IsAiming = !IsReloading && activeSpec.Category == WeaponCategory.Firearm && (mouse.rightButton.isPressed || GamepadInput.AimHeld);
        if (IsAiming || IsReloading || (playerMovement != null && playerMovement.IsSprinting))
        {
            inspectTimer = 0f;
        }

        if (handsRig != null && playerMovement != null)
        {
            float speedNorm = playerMovement.IsMoving ? (playerMovement.IsSprinting ? 1.0f : 0.6f) : 0f;
            handsRig.SetMoveBob(speedNorm, playerMovement.IsSprinting, dt);
        }

        bool animMoving = !IsAiming && !IsReloading && activeSpec.Category == WeaponCategory.Firearm &&
                          playerMovement != null && playerMovement.IsMoving;
        bool animSprinting = animMoving && playerMovement.IsSprinting;
        UpdateViewmodelLocomotionBools(animMoving, animSprinting);

        UpdateWeaponPose(mouse);
        if (!UsesUnifiedRig)
        {
            UpdateLegacyKnifePose(mouse);
            if (activeViewmodel != null)
            {
                bool shouldShow = !IsSniperScoped && !SuppressViewmodel;
                if (activeViewmodel.gameObject.activeSelf != shouldShow)
                {
                    activeViewmodel.gameObject.SetActive(shouldShow);
                }
            }
        }

        if (ActiveWeaponId == WeaponId.TacticalKnife)
        {
            if ((mouse.leftButton.wasPressedThisFrame || GamepadInput.FirePressed) && Time.time >= nextFireTime)
            {
                inspectTimer = 0f;
                PerformKnifeSlash();
                return;
            }
        }

        bool blockInspectForStealth = stealthController != null &&
                                      (stealthController.CurrentTarget != null || stealthController.IsPerformingTakedown);
        if (!blockInspectForStealth && kb.iKey.wasPressedThisFrame && !mouse.leftButton.isPressed &&
            activeSpec.Category != WeaponCategory.Empty && !IsAiming && !IsReloading)
        {
            if (UsesUnifiedRig)
            {
                inspectTimer = InspectDuration;
            }
            else if (activeSpec.Category == WeaponCategory.Firearm)
            {
                if (activeViewmodel != null && !activeViewmodel.hasInspectAnim)
                {
                    inspectTimer = 1.2f;
                }
                else if (animator != null && animator.isActiveAndEnabled)
                {
                    animator.SetTrigger(WatchHash);
                }
            }
        }

        if (activeSpec.Category != WeaponCategory.Firearm || IsReloading) return;

        if ((kb.rKey.wasPressedThisFrame || GamepadInput.ReloadPressed) && CurrentAmmo < magazineSize && CurrentReserveAmmo > 0)
        {
            inspectTimer = 0f;
            StartCoroutine(ReloadRoutine());
            return;
        }

        bool isAuto = activeSpec.IsAutomatic;
        bool wantFire = isAuto ? (mouse.leftButton.isPressed || GamepadInput.FireHeld) : (mouse.leftButton.wasPressedThisFrame || GamepadInput.FirePressed);
        if (wantFire && Time.time >= nextFireTime)
        {
            inspectTimer = 0f;
            if (CurrentAmmo <= 0)
            {
                if (CurrentReserveAmmo > 0)
                {
                    StartCoroutine(ReloadRoutine());
                }
                else
                {
                    nextFireTime = Time.time + 0.28f;
                    if (audioSource != null)
                    {
                        audioSource.pitch = 1.45f;
                        audioSource.PlayOneShot(TacticalAudioBank.GetFlashlightClickClip(), 0.45f);
                    }
                }
                return;
            }

            nextFireTime = Time.time + (1f / Mathf.Max(0.1f, fireRate));
            FireShot();
        }
    }

    void LateUpdate()
    {
        if (!magHeldInLeftHand || handsRig == null || handsRig.LeftHandBone == null) return;
        if (magHeldWeaponIdx < 0 || magHeldWeaponIdx >= weaponCache.Length) return;

        Transform mag = weaponCache[magHeldWeaponIdx].MagVisual;
        if (mag == null || !mag.gameObject.activeInHierarchy) return;

        Transform leftHand = handsRig.LeftHandBone;
        mag.position = leftHand.TransformPoint(magOffsetInLeftHandPos);
        mag.rotation = leftHand.rotation * magOffsetInLeftHandRot;
    }

    private static void StepSpring(ref Vector3 value, ref Vector3 vel, float stiffness, float damping, float dt)
    {
        Vector3 accel = -stiffness * value - damping * vel;
        vel += accel * dt;
        value += vel * dt;
    }

    private static void StepSpringFloat(ref float value, ref float vel, float stiffness, float damping, float dt)
    {
        float accel = -stiffness * value - damping * vel;
        vel += accel * dt;
        value += vel * dt;
    }

    private void AddWeaponSpringImpulse(Vector3 posImpulse, Vector3 rotImpulse, float camPitchImpulse, float camRollImpulse)
    {
        springPosVel += posImpulse * 7.2f;
        springRotVel += rotImpulse * 6.2f;
        CameraRecoilPitch = Mathf.Clamp(CameraRecoilPitch + camPitchImpulse, -2.6f, 2.6f);
        camRollVel += camRollImpulse * 3.5f;
    }

    private void UpdateFocusedPickup()
    {
        FocusedPickup = null;
        if (playerCamera == null || WeaponPickup.AllPickups.Count == 0) return;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camFwd = playerCamera.transform.forward;
        const float maxDistSq = 3.85f * 3.85f;
        float bestScore = float.MinValue;

        for (int i = 0; i < WeaponPickup.AllPickups.Count; i++)
        {
            WeaponPickup pickup = WeaponPickup.AllPickups[i];
            if (pickup == null || !pickup.isActiveAndEnabled) continue;

            Vector3 toPickup = pickup.InteractionPoint - camPos;
            float distSq = toPickup.sqrMagnitude;
            if (distSq > maxDistSq || distSq < 0.01f) continue;

            float dist = Mathf.Sqrt(distSq);
            float dot = Vector3.Dot(camFwd, toPickup / dist);
            float horizDist = Mathf.Sqrt(toPickup.x * toPickup.x + toPickup.z * toPickup.z);
            float minDot = horizDist <= 2.1f ? 0.14f : 0.30f;
            if (dot < minDot) continue;

            float score = dot * 2.4f - dist * 0.45f;
            if (score > bestScore)
            {
                bestScore = score;
                FocusedPickup = pickup;
            }
        }
    }

    private void TryDropActiveWeapon()
    {
        WeaponId curId = slots[ActiveSlotIndex].Id;
        WeaponSpec spec = WeaponCatalog.Get(curId);
        if (spec.Category != WeaponCategory.Firearm || playerCamera == null) return;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camFwd = playerCamera.transform.forward;
        Vector3 camUp = playerCamera.transform.up;
        Vector3 spawnPos = camPos + camFwd * 0.65f - camUp * 0.14f;
        Vector3 throwVel = camFwd * 2.8f + Vector3.up * 0.65f;

        WeaponPickup.SpawnDrop(curId, CurrentAmmo, spawnPos, throwVel, false, CurrentReserveAmmo);

        slots[ActiveSlotIndex].Id = WeaponId.None;
        slots[ActiveSlotIndex].Ammo = 0;
        slots[ActiveSlotIndex].Reserve = 0;
        CurrentAmmo = 0;
        CurrentReserveAmmo = 0;

        int nextSlot = FindBestNonEmptySlot(ActiveSlotIndex);
        ApplySlotConfig(nextSlot, true);
    }

    private void TryPickupFocusedWeapon()
    {
        if (FocusedPickup == null || playerCamera == null) return;

        WeaponPickup pickup = FocusedPickup;
        WeaponId newId = pickup.weaponId;
        int newAmmo = pickup.ammoInMag;
        WeaponSpec newSpec = WeaponCatalog.Get(newId);
        if (newSpec.Category != WeaponCategory.Firearm) return;

        slots[ActiveSlotIndex].Ammo = CurrentAmmo;
        slots[ActiveSlotIndex].Reserve = CurrentReserveAmmo;

        int existingSlot = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Id == newId)
            {
                existingSlot = i;
                break;
            }
        }

        if (existingSlot >= 0)
        {
            slots[existingSlot].Ammo = Mathf.Max(slots[existingSlot].Ammo, newAmmo);
            int addRes = pickup.reserveAmmo >= 0
                ? pickup.reserveAmmo + newAmmo
                : Mathf.Max(newAmmo, newSpec.MagSize);
            slots[existingSlot].Reserve = Mathf.Min(GetMaxReserve(newId), slots[existingSlot].Reserve + addRes);

            FocusedPickup = null;
            Destroy(pickup.gameObject);

            if (audioSource != null)
            {
                audioSource.pitch = 1.12f;
                audioSource.PlayOneShot(TacticalAudioBank.GetReloadMagInClip(), 0.55f);
            }

            handsRig?.TriggerDoorReach();
            AddWeaponSpringImpulse(new Vector3(0f, -0.04f, -0.02f), new Vector3(8f, -6f, -5f), 0.3f, -0.4f);
            ApplySlotConfig(existingSlot, existingSlot != ActiveSlotIndex);
            return;
        }

        int targetSlot = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Id == WeaponId.None)
            {
                targetSlot = i;
                break;
            }
        }

        if (targetSlot < 0)
        {
            if (WeaponCatalog.Get(slots[ActiveSlotIndex].Id).Category == WeaponCategory.Firearm)
            {
                targetSlot = ActiveSlotIndex;
            }
            else
            {
                targetSlot = ActiveSlotIndex;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (WeaponCatalog.Get(slots[i].Id).Category == WeaponCategory.Firearm)
                    {
                        targetSlot = i;
                        break;
                    }
                }
            }
        }

        WeaponId oldId = slots[targetSlot].Id;
        int oldAmmo = slots[targetSlot].Ammo;
        int oldReserve = slots[targetSlot].Reserve;
        if (WeaponCatalog.Get(oldId).Category == WeaponCategory.Firearm)
        {
            Vector3 dropPos = playerCamera.transform.position + playerCamera.transform.forward * 0.65f - Vector3.up * 0.35f;
            Vector3 dropVel = playerCamera.transform.forward * 1.9f + Vector3.up * 0.45f;
            WeaponPickup.SpawnDrop(oldId, oldAmmo, dropPos, dropVel, false, oldReserve);
        }

        slots[targetSlot].Id = newId;
        slots[targetSlot].Ammo = newAmmo;
        slots[targetSlot].Reserve = pickup.reserveAmmo >= 0 ? pickup.reserveAmmo : GetStartingReserve(newId);

        FocusedPickup = null;
        Destroy(pickup.gameObject);

        if (audioSource != null)
        {
            audioSource.pitch = 1.12f;
            audioSource.PlayOneShot(TacticalAudioBank.GetReloadMagInClip(), 0.55f);
        }

        handsRig?.TriggerDoorReach();
        AddWeaponSpringImpulse(new Vector3(0f, -0.04f, -0.02f), new Vector3(8f, -6f, -5f), 0.3f, -0.4f);
        ApplySlotConfig(targetSlot, true);
    }

    private int FindBestNonEmptySlot(int excludedIdx)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (i != excludedIdx && slots[i].Id != WeaponId.None) return i;
        }
        return excludedIdx;
    }

    private void UpdateForcedTakedownKnifePose(float dt)
    {
        if (weaponPivot == null) return;
        WeaponSpec knifeSpec = WeaponCatalog.Get(WeaponId.TacticalKnife);
        float slashArch = knifeSlashTimer > 0f ? Mathf.Sin((1f - knifeSlashTimer / 0.56f) * Mathf.PI) : 0f;
        Vector3 desiredPos = knifeSpec.HipLocalPos + new Vector3(-0.04f, 0.03f, 0.16f) * slashArch;
        Quaternion desiredRot = Quaternion.Euler(knifeSpec.HipLocalEuler) * Quaternion.Euler(20f * slashArch, -24f * slashArch, 12f * slashArch);
        weaponPivot.localPosition = Vector3.Lerp(weaponPivot.localPosition, desiredPos, dt * 18f);
        weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, desiredRot, dt * 18f);
    }

    private void UpdateWeaponPose(Mouse mouse)
    {
        Transform pivotTarget = weaponPivot != null ? weaponPivot : transform;
        WeaponSpec activeSpec = WeaponCatalog.Get(ActiveWeaponId);
        bool sprinting = !IsAiming && !IsReloading && activeSpec.Category != WeaponCategory.Empty &&
                         playerMovement != null && playerMovement.IsSprinting;
        bool tacSprinting = sprinting && playerMovement != null && playerMovement.IsTacSprinting;
        bool sliding = !IsAiming && !IsReloading && activeSpec.Category != WeaponCategory.Empty &&
                       playerMovement != null && playerMovement.IsSliding;

        adsBlend = Mathf.MoveTowards(adsBlend, IsAiming ? 1f : 0f, Time.deltaTime * adsSpeed);

        Vector3 baseTargetPos;
        Quaternion baseTargetRot;

        if (UsesUnifiedRig)
        {
            Vector3 normalPos = sprinting ? sprintLocalPos : hipLocalPos;
            Quaternion normalRot = sprinting ? activeSprintLocalRot : activeHipLocalRot;
            if (tacSprinting)
            {
                normalPos = hipLocalPos + new Vector3(0.024f, -0.038f, -0.052f);
                normalRot = activeHipLocalRot * Quaternion.Euler(10f, -26f, -8f);
            }
            else if (sliding)
            {
                normalPos = hipLocalPos + new Vector3(-0.02f, -0.025f, -0.015f);
                normalRot = activeHipLocalRot * Quaternion.Euler(4f, -8f, 18f);
            }
            baseTargetPos = Vector3.Lerp(normalPos, activeAdsLocalPos, adsBlend);
            baseTargetRot = Quaternion.Slerp(normalRot, Quaternion.identity, adsBlend);
        }
        else
        {
            Vector3 bakedHip = hipLocalPos + new Vector3(0.010f, -0.015f, -0.032f);
            bool softSprint = sprinting && activeViewmodel != null && activeViewmodel.hasRunAnim;
            Vector3 sPos = softSprint
                ? Vector3.Lerp(bakedHip, sprintLocalPos + new Vector3(0.012f, -0.020f, -0.038f), 0.25f)
                : sprintLocalPos + new Vector3(0.012f, -0.022f, -0.042f);
            Vector3 sEuler = softSprint ? sprintLocalEuler * 0.25f : sprintLocalEuler;
            if (tacSprinting)
            {
                sPos = bakedHip + new Vector3(0.020f, -0.032f, -0.044f);
                sEuler = new Vector3(10f, -26f, -8f);
            }
            else if (sliding)
            {
                sPos = bakedHip + new Vector3(-0.015f, -0.022f, -0.015f);
                sEuler = new Vector3(4f, -8f, 18f);
            }
            baseTargetPos = IsAiming ? adsLocalPos : ((sprinting || sliding) ? sPos : bakedHip);
            baseTargetRot = (sprinting || sliding) ? Quaternion.Euler(sEuler) : Quaternion.identity;
        }

        Vector3 sway = Vector3.zero;
        Vector3 targetSwayRot = Vector3.zero;
        if (mouse != null && activeSpec.Category != WeaponCategory.Empty)
        {
            Vector2 delta = mouse.delta.ReadValue();
            float swayScale = IsAiming ? 0.00008f : 0.0011f;
            float rotScale = IsAiming ? 0.08f : 1.0f;
            sway.x = Mathf.Clamp(-delta.x * swayScale, -0.016f, 0.016f);
            sway.y = Mathf.Clamp(-delta.y * swayScale, -0.016f, 0.016f);
            targetSwayRot = new Vector3(
                Mathf.Clamp(delta.y * 0.16f * rotScale, -4.5f, 4.5f),
                Mathf.Clamp(-delta.x * 0.18f * rotScale, -5.5f, 5.5f),
                Mathf.Clamp(-delta.x * 0.24f * rotScale, -6.5f, 6.5f));
        }
        swayRotEuler = Vector3.Lerp(swayRotEuler, targetSwayRot, Time.deltaTime * 11f);

        float strafeBankZ = 0f;
        if (playerMovement != null && activeSpec.Category != WeaponCategory.Empty)
        {
            float bankScale = IsAiming ? -0.25f : -3.8f;
            strafeBankZ = Mathf.Clamp(playerMovement.LocalMoveX, -1.2f, 1.2f) * bankScale;
        }

        Vector3 bob = Vector3.zero;
        float sprintRollPump = 0f;
        if (playerMovement != null && playerMovement.IsMoving && !IsAiming && activeSpec.Category != WeaponCategory.Empty)
        {
            float freq = sprinting ? 12.8f : 7.8f;
            float amp = sprinting ? 0.013f : 0.005f;
            if (activeViewmodel != null && ((sprinting && activeViewmodel.hasRunAnim) || (!sprinting && activeViewmodel.hasWalkAnim)))
            {
                amp *= 0.35f;
            }
            bobTimer += Time.deltaTime * freq;
            bob.x = Mathf.Sin(bobTimer * 0.5f) * amp;
            bob.y = Mathf.Cos(bobTimer) * (amp * 0.85f);
            if (sprinting)
            {
                sprintRollPump = Mathf.Sin(bobTimer * 0.5f) * (activeViewmodel != null && activeViewmodel.hasRunAnim ? 1.5f : 4.5f);
            }
        }

        breatheTimer += Time.deltaTime * (IsAiming ? 1.5f : 2.1f);
        float breatheAmp = activeSpec.Category != WeaponCategory.Empty ? (IsAiming ? 0.00018f : 0.0022f) : 0f;
        Vector3 breathe = new Vector3(Mathf.Cos(breatheTimer * 0.7f) * breatheAmp * 0.45f, Mathf.Sin(breatheTimer) * breatheAmp, 0f);

        float drawT = equipDrawTimer > 0f ? (equipDrawTimer / EquipDrawDuration) : 0f;
        float drawSmooth = drawT * drawT;
        Vector3 equipOffset = new Vector3(0.04f * drawSmooth, -0.22f * drawSmooth, -0.06f * drawSmooth);
        Quaternion equipRot = Quaternion.Euler(32f * drawSmooth, -16f * drawSmooth, -14f * drawSmooth);

        float inspectEnv = 0f;
        if (inspectTimer > 0f)
        {
            float u = 1f - (inspectTimer / InspectDuration);
            float arch = Mathf.Sin(u * Mathf.PI);
            inspectEnv = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, arch * 1.45f));
        }
        Vector3 inspectPos = new Vector3(-0.04f, 0.04f, 0.06f) * inspectEnv;
        Quaternion inspectRot = Quaternion.Euler(8f * inspectEnv, -48f * inspectEnv, 32f * inspectEnv);

        float slashArch = knifeSlashTimer > 0f ? Mathf.Sin((1f - knifeSlashTimer / 0.40f) * Mathf.PI) : 0f;
        Vector3 slashPos = IsKnifeEquipped ? new Vector3(-0.05f, 0.03f, 0.14f) * slashArch : Vector3.zero;
        Quaternion slashRot = IsKnifeEquipped
            ? Quaternion.Euler(20f * slashArch, -26f * slashArch, 14f * slashArch)
            : Quaternion.identity;

        Vector3 reloadPos;
        Quaternion reloadRot;
        if (UsesUnifiedRig && IsReloading)
        {
            float reloadEnv = Mathf.Sin(ReloadProgress * Mathf.PI);
            reloadPos = new Vector3(-0.02f, -0.02f, 0.02f) * reloadEnv;
            reloadRot = Quaternion.Euler(-18f * reloadEnv, -14f * reloadEnv, 30f * reloadEnv);
        }
        else if (!UsesUnifiedRig && IsReloading)
        {
            // Barcha qurollarni o'qlaganda qo'lning yelka kesimi kamera kadriga kirib qolmasligi uchun
            // qurolni biroz orqaroq (-Z) va pastroq (-Y) ushlaymiz — magazin va qo'llar toza ko'rinadi:
            float bakedReloadEnv = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, Mathf.Sin(ReloadProgress * Mathf.PI) * 1.45f));
            reloadPos = new Vector3(0.0f, -0.018f, -0.044f) * bakedReloadEnv;
            reloadRot = Quaternion.Euler(2.5f * bakedReloadEnv, 0f, 0f);
        }
        else
        {
            reloadPos = Vector3.zero;
            reloadRot = Quaternion.identity;
        }

        float adsCant = -5.5f * Mathf.Sin(adsBlend * Mathf.PI);

        float doorArch = (!UsesUnifiedRig && doorReachTimer > 0f) ? Mathf.Sin((1f - doorReachTimer / 0.38f) * Mathf.PI) : 0f;
        Vector3 reachPos = new Vector3(0.08f, -0.09f, 0.05f) * doorArch;
        Quaternion reachRot = Quaternion.Euler(14f * doorArch, -22f * doorArch, -16f * doorArch);

        Vector3 springOffset = UsesUnifiedRig ? springPos : new Vector3(springPos.x * 0.45f, springPos.y * 0.45f, springPos.z);
        Quaternion springRot = Quaternion.Euler(springRotEuler);
        Quaternion dynamicFeelRot = Quaternion.Euler(swayRotEuler.x, swayRotEuler.y, swayRotEuler.z + strafeBankZ + sprintRollPump + adsCant);
        Quaternion bakedAdsRot = (!UsesUnifiedRig && activeViewmodel != null && activeViewmodel.adsLocalEuler.sqrMagnitude > 0.0001f)
            ? Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(activeViewmodel.adsLocalEuler), adsBlend)
            : Quaternion.identity;

        Vector3 finalTarget = baseTargetPos + sway + bob + breathe + equipOffset + inspectPos + slashPos + reloadPos + reachPos + springOffset;
        Quaternion finalRot = bakedAdsRot * baseTargetRot * dynamicFeelRot * equipRot * inspectRot * slashRot * reloadRot * reachRot * springRot;

        float lerpRate = equipDrawTimer > 0f ? 11f : (IsAiming ? adsSpeed * 1.15f : adsSpeed);
        pivotTarget.localPosition = Vector3.Lerp(pivotTarget.localPosition, finalTarget, Time.deltaTime * lerpRate);
        pivotTarget.localRotation = Quaternion.Slerp(pivotTarget.localRotation, finalRot, Time.deltaTime * lerpRate);
    }

    private void ApplyBakedViewmodelAdsPolish(WeaponId id, FpsViewmodelRig rig)
    {
        if (rig == null) return;

        // Kalashnikov (AK-74M) ADS: eski +Z (0.055) qo'l yenglarini kamera near-plane'ga kesib
        // ikkala burchakda qora uchburchak chiqarar va dumba yuzini kameraga tiqar edi.
        if (id == WeaponId.AK74M && rig.adsLocalPos.z > -0.020f && rig.adsLocalEuler.sqrMagnitude < 0.0001f)
        {
            rig.adsLocalPos = new Vector3(-0.0270f, 0.0556f, -0.028f);
            rig.adsLocalEuler = new Vector3(0f, 0.44f, 0f);
        }

        // SST-30 SMG ADS: eski +Z (+0.045) chap qo'lning kesilgan yelka uchini kadrga chiqarar edi;
        // faqat Z o'qida kameraga yaqinlashtirish nishon tekisligini buzmasdan yeng uchini yashiradi.
        if (id == WeaponId.Smg && rig.adsLocalPos.z > -0.045f)
        {
            rig.adsLocalPos = new Vector3(rig.adsLocalPos.x, rig.adsLocalPos.y, -0.060f);
        }
        else if (id == WeaponId.TacticalPistol && rig.adsLocalPos.z > -0.010f)
        {
            rig.adsLocalPos = new Vector3(rig.adsLocalPos.x, rig.adsLocalPos.y, -0.020f);
        }

        // BARCHA qurollarning (ACR, Saiga, M16A3, AK74M, Pistol, Sniper) yelka kesimini tozalaymiz:
        TrimProximalUpperArmCuffsRuntime(rig.transform);
    }

    private static void TrimProximalUpperArmCuffsRuntime(Transform rigRoot)
    {
        if (rigRoot == null) return;
        SkinnedMeshRenderer[] smrs = rigRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int s = 0; s < smrs.Length; s++)
        {
            SkinnedMeshRenderer smr = smrs[s];
            if (smr == null || smr.sharedMesh == null) continue;

            Mesh src = smr.sharedMesh;
            if (!src.isReadable) continue;
            if (src.name != null &&
                (src.name.IndexOf("_SleevesSealed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 src.name.IndexOf("_ArmsClean", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                continue;
            }

            // Ochiq chap/o'ng yeng uchlarini kesmasdan kamera ortigacha silliq uzaytirib, oxirini zich yopamiz:
            if (FpsViewmodelRig.TryExtendAndCapArmSleeves(src, smr.bones, out Mesh extended))
            {
                smr.sharedMesh = extended;
                smr.updateWhenOffscreen = true;
            }
        }
    }

    private void UpdateLegacyKnifePose(Mouse mouse)
    {
        if (knifeHandsRoot == null || !IsKnifeEquipped) return;
        if (stealthController != null && stealthController.IsPerformingTakedown) return;

        if (!knifeBaseCaptured)
        {
            knifeDefaultLocalPos = knifeHandsRoot.transform.localPosition;
            knifeDefaultLocalRot = knifeHandsRoot.transform.localRotation;
            knifeBaseCaptured = true;
        }

        Vector3 sway = Vector3.zero;
        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue();
            sway.x = Mathf.Clamp(-delta.x * 0.0012f, -0.02f, 0.02f);
            sway.y = Mathf.Clamp(-delta.y * 0.0012f, -0.02f, 0.02f);
        }

        Vector3 bob = Vector3.zero;
        if (playerMovement != null && playerMovement.IsMoving)
        {
            bool sprinting = playerMovement.IsSprinting;
            float freq = sprinting ? 13f : 8.5f;
            float amp = sprinting ? 0.012f : 0.006f;
            bobTimer += Time.deltaTime * freq;
            bob.x = Mathf.Cos(bobTimer * 0.5f) * amp;
            bob.y = Mathf.Abs(Mathf.Sin(bobTimer)) * amp;
        }

        float doorArch = doorReachTimer > 0f ? Mathf.Sin((1f - doorReachTimer / 0.38f) * Mathf.PI) : 0f;
        Vector3 doorPos = new Vector3(0.06f, -0.08f, 0.04f) * doorArch;
        Quaternion doorRot = Quaternion.Euler(12f * doorArch, -18f * doorArch, -12f * doorArch);

        float slashArch = knifeSlashTimer > 0f ? Mathf.Sin((1f - knifeSlashTimer / 0.40f) * Mathf.PI) : 0f;
        Vector3 slashPos = new Vector3(-0.025f, 0.02f, 0.08f) * slashArch;
        Quaternion slashRot = Quaternion.Euler(8f * slashArch, -10f * slashArch, 6f * slashArch);

        float strafeBankZ = playerMovement != null
            ? Mathf.Clamp(playerMovement.LocalMoveX, -1.2f, 1.2f) * -3.2f
            : 0f;
        Vector3 landingDip = new Vector3(0f, springPos.y * 0.35f, 0f);
        Quaternion feelRot = Quaternion.Euler(swayRotEuler.x * 0.55f, swayRotEuler.y * 0.55f, swayRotEuler.z * 0.55f + strafeBankZ);

        Vector3 desiredPos = knifeDefaultLocalPos + sway + bob + doorPos + slashPos + landingDip;
        Quaternion desiredRot = knifeDefaultLocalRot * feelRot * doorRot * slashRot;

        knifeHandsRoot.transform.localPosition = Vector3.Lerp(knifeHandsRoot.transform.localPosition, desiredPos, Time.deltaTime * 16f);
        knifeHandsRoot.transform.localRotation = Quaternion.Slerp(knifeHandsRoot.transform.localRotation, desiredRot, Time.deltaTime * 16f);
    }

    private void PerformKnifeSlash()
    {
        nextFireTime = Time.time + 0.58f;
        knifeSlashTimer = 0.40f;

        if (UsesUnifiedRig)
        {
            handsRig.TriggerKnifeSlash(false);
            AddWeaponSpringImpulse(new Vector3(-0.02f, 0.01f, 0.06f), new Vector3(10f, -14f, 8f), 0.35f, -0.8f);
        }
        else
        {
            if (knifeAnimator == null && knifeHandsRoot != null)
            {
                knifeAnimator = knifeHandsRoot.GetComponentInChildren<Animator>();
            }
            if (knifeAnimator != null)
            {
                knifeAnimator.ResetTrigger(KnifeStabHash);
                knifeAnimator.SetTrigger(KnifeStabHash);
            }
        }

        Vector3 rayOrigin = playerCamera != null ? playerCamera.transform.position : transform.position;
        Vector3 rayDir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
        Transform playerRoot = playerMovement != null ? playerMovement.transform : null;

        bool hitTarget = false;
        if (Physics.SphereCast(rayOrigin, 0.28f, rayDir, out RaycastHit hit, 2.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (playerRoot == null || !hit.transform.IsChildOf(playerRoot))
            {
                BotHitbox botHit = hit.collider.GetComponent<BotHitbox>();
                if (botHit != null)
                {
                    hitTarget = true;
                    float meleeDamage = damage;
                    if (botHit.bot != null &&
                        Vector3.Dot(botHit.bot.transform.forward, rayDir) > 0.25f)
                    {
                        meleeDamage = 120f;
                    }

                    botHit.TakeBallisticHit(meleeDamage, hit.point, hit.normal, rayDir, 4.8f);
                    AddWeaponSpringImpulse(new Vector3(0f, 0.015f, -0.04f), new Vector3(-6f, 0f, -12f), 1.6f, 1.4f);
                }
                else
                {
                    IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target != null)
                    {
                        hitTarget = true;
                        target.TakeDamage(damage, hit.point, hit.normal);
                        BallisticPool.GetOrCreate().SpawnBloodImpact(hit.point, hit.normal, true, true);
                        AddWeaponSpringImpulse(new Vector3(0f, 0.015f, -0.04f), new Vector3(-6f, 0f, -12f), 1.6f, 1.4f);
                    }
                }
            }
        }

        if (audioSource != null)
        {
            AudioClip clip = TacticalAudioBank.GetKnifeStabClip();
            audioSource.pitch = hitTarget ? UnityEngine.Random.Range(0.94f, 1.06f) : UnityEngine.Random.Range(1.28f, 1.40f);
            audioSource.PlayOneShot(clip, hitTarget ? 0.92f : 0.34f);
        }
    }

    private void FireShot()
    {
        CurrentAmmo--;
        slots[ActiveSlotIndex].Ammo = CurrentAmmo;

        float adsMul = IsAiming ? 0.40f : 1.0f;
        AddWeaponSpringImpulse(
            new Vector3(UnityEngine.Random.Range(-0.0010f, 0.0010f) * adsMul, 0.0016f * adsMul, -recoilKickZ * 0.85f * adsMul),
            new Vector3(-recoilPitchKick * 0.72f * adsMul, UnityEngine.Random.Range(-0.14f, 0.14f) * adsMul, UnityEngine.Random.Range(-0.24f, 0.24f) * adsMul),
            recoilPitchKick * 0.28f * adsMul,
            UnityEngine.Random.Range(-0.08f, 0.08f) * adsMul);
        PlayerCameraRig.AddCameraShake(0.032f * adsMul);

        float shotBloom;
        switch (ActiveWeaponId)
        {
            case WeaponId.Saiga: shotBloom = 16f; break;
            case WeaponId.SniperRifle: shotBloom = 22f; break;
            case WeaponId.M4DMR: shotBloom = 12f; break;
            case WeaponId.TacticalPistol: shotBloom = 8.5f; break;
            default: shotBloom = 7.5f; break;
        }
        CrosshairRecoilBloom = Mathf.Min(CrosshairRecoilBloom + shotBloom * (IsAiming ? 0.35f : 1.0f), 36f);

        if (!UsesUnifiedRig && animator != null && animator.isActiveAndEnabled)
        {
            animator.SetTrigger(ShootHash);
        }

        if (muzzleLight != null)
        {
            muzzleLight.intensity = 4.8f;
            muzzleLight.range = 6.0f;
            muzzleLight.enabled = true;
            muzzleFlashTimer = 0.045f;
        }
        if (muzzlePoint != null)
        {
            TacticalVfxBank.SpawnMuzzleFlash(muzzlePoint, Vector3.zero, Quaternion.identity, IsAiming ? 0.08f : 0.12f, fpsView: true);
            if (gunSmokePs != null && Time.time >= nextGunSmokeTime)
            {
                nextGunSmokeTime = Time.time + 0.11f;
                gunSmokePs.transform.SetPositionAndRotation(muzzlePoint.position, muzzlePoint.rotation);
                gunSmokePs.Emit(ActiveWeaponId == WeaponId.Saiga ? 2 : 1);
            }
        }

        WeaponSpec spec = WeaponCatalog.Get(ActiveWeaponId);
        if (audioSource != null)
        {
            audioSource.pitch = UnityEngine.Random.Range(spec.FirePitchMin, spec.FirePitchMax);
            audioSource.PlayOneShot(TacticalAudioBank.GetWeaponFireClip(ActiveWeaponId), spec.FireVolume);
        }

        Vector3 rayOrigin = playerCamera != null ? playerCamera.transform.position : transform.position;
        Vector3 rayDir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
        Vector3 camRight = playerCamera != null ? playerCamera.transform.right : transform.right;
        Vector3 camUp = playerCamera != null ? playerCamera.transform.up : transform.up;
        Transform playerRoot = playerMovement != null ? playerMovement.transform : null;

        BallisticPool pool = BallisticPool.GetOrCreate();
        Vector3 spawnOrigin = muzzlePoint != null ? muzzlePoint.position : rayOrigin + rayDir * 0.55f;
        int pellets = Mathf.Max(1, spec.PelletsPerShot);
        float spreadRad = spec.SpreadDegrees * (IsAiming ? 0.42f : 1.0f) * Mathf.Deg2Rad;

        Vector3 mainTargetPoint = rayOrigin + rayDir * range;
        Vector3 mainHitNormal = -rayDir;
        bool mainHasHit = false;
        bool countedShotHit = false;

        for (int p = 0; p < pellets; p++)
        {
            Vector3 shotDir = rayDir;
            if (p > 0 && pellets > 1 && spreadRad > 0.0001f)
            {
                Vector2 rnd = UnityEngine.Random.insideUnitCircle * spreadRad;
                shotDir = (rayDir + camRight * rnd.x + camUp * rnd.y).normalized;
            }

            Vector3 targetPoint = rayOrigin + shotDir * range;
            Vector3 hitNormal = -shotDir;
            bool hasHit = false;
            bool hitLivingTarget = false;

            int hitCount = Physics.RaycastNonAlloc(
                rayOrigin,
                shotDir,
                shotHitBuffer,
                range,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            int bestIdx = -1;
            float bestDist = float.MaxValue;
            for (int h = 0; h < hitCount; h++)
            {
                Transform tr = shotHitBuffer[h].transform;
                if (playerRoot != null && tr.IsChildOf(playerRoot)) continue;
                if (shotHitBuffer[h].distance < bestDist)
                {
                    bestDist = shotHitBuffer[h].distance;
                    bestIdx = h;
                }
            }

            if (bestIdx >= 0)
            {
                RaycastHit hit = shotHitBuffer[bestIdx];
                targetPoint = hit.point;
                hitNormal = hit.normal;
                hasHit = true;

                BotHitbox botHitbox = hit.collider.GetComponent<BotHitbox>();
                if (botHitbox != null)
                {
                    hitLivingTarget = true;
                    HitMarkerTimer = 0.14f;
                    if (!countedShotHit)
                    {
                        countedShotHit = true;
                        ArenaMatchManager.Instance?.NotifyLocalShotHit();
                    }
                    float knockback = GetWeaponKnockbackImpulse(ActiveWeaponId, hit.distance);
                    botHitbox.TakeBallisticHit(damage, hit.point, hit.normal, shotDir, knockback);
                }
                else
                {
                    IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target != null)
                    {
                        hitLivingTarget = true;
                        HitMarkerTimer = 0.14f;
                        if (!countedShotHit)
                        {
                            countedShotHit = true;
                            ArenaMatchManager.Instance?.NotifyLocalShotHit();
                        }
                        target.TakeDamage(damage, hit.point, hit.normal);
                    }
                }
            }

            bool allowBulletHole = false;
            bool isMetalHit = false;
            if (hasHit && !hitLivingTarget)
            {
                Collider hitCol = shotHitBuffer[bestIdx].collider;
                if (hitCol != null)
                {
                    byte surfFlags = GetCachedSurfaceFlags(hitCol);
                    allowBulletHole = (surfFlags & SurfaceFlagAllowHole) != 0;
                    isMetalHit = (surfFlags & SurfaceFlagMetal) != 0;
                }
            }

            Vector3 toTarget = targetPoint - spawnOrigin;
            float distToTarget = toTarget.magnitude;
            Vector3 bulletStart = distToTarget > 0.05f
                ? spawnOrigin + (toTarget / distToTarget) * Mathf.Min(bulletSpawnForwardOffset, distToTarget * 0.45f)
                : spawnOrigin;
            pool.SpawnBullet(bulletStart, targetPoint, hitNormal, hasHit, allowBulletHole, isMetalHit, holePreValidated: true);
            if (p == 0)
            {
                mainTargetPoint = targetPoint;
                mainHitNormal = hitNormal;
                mainHasHit = hasHit;
            }
        }

        OnShotFired?.Invoke(spawnOrigin, mainTargetPoint, mainHitNormal, mainHasHit);
        float heardRadius = ActiveWeaponId == WeaponId.ACR ? 16f : 44f;
        ArenaBotAgent.NotifyGunshotHeard(spawnOrigin, heardRadius);

        if (ejectionPort != null)
        {
            pool.EjectCasing(ejectionPort.position, ejectionPort.rotation);
        }
        else
        {
            pool.EjectCasing(spawnOrigin - rayDir * 0.28f, transform.rotation);
        }
    }

    private static byte GetCachedSurfaceFlags(Collider col)
    {
        if (col == null) return 0;
        EntityId id = col.GetEntityId();
        if (surfaceFlagCache.TryGetValue(id, out byte cached)) return cached;

        bool isDynamicOrSpecial =
            col.isTrigger ||
            col.gameObject.layer == 2 ||
            col is CharacterController ||
            col.attachedRigidbody != null ||
            col.GetComponentInParent<PlayerMovement>() != null ||
            col.GetComponentInParent<EscapeCarController>() != null ||
            col.GetComponentInParent<FlyableHelicopterController>() != null ||
            col.GetComponentInParent<EnemyAttackHelicopter>() != null ||
            col.GetComponentInParent<FlyingCombatDrone>() != null ||
            col.GetComponentInParent<DroneRealPartDebris>() != null ||
            col.GetComponentInParent<AutomatedSentryTurret>() != null ||
            col.GetComponentInParent<HomingSamMissile>() != null ||
            col.GetComponentInParent<HostileAirRocket>() != null ||
            col.GetComponentInParent<TacticalDoor>() != null ||
            col.GetComponentInParent<ExplosiveFuelBarrel>() != null ||
            col.GetComponentInParent<ArenaBotAgent>() != null ||
            col.GetComponentInParent<LabMonsterAgent>() != null ||
            col.GetComponentInParent<AlliedSquadMember>() != null ||
            col.GetComponentInParent<BreakableLabGlass>() != null ||
            col.GetComponentInParent<WeaponPickup>() != null ||
            col.name.StartsWith("LaserGate", StringComparison.Ordinal);

        bool isMetal =
            col.GetComponentInParent<EscapeCarController>() != null ||
            col.GetComponentInParent<FlyableHelicopterController>() != null ||
            col.GetComponentInParent<AutomatedSentryTurret>() != null ||
            col.GetComponentInParent<FlyingCombatDrone>() != null ||
            col.GetComponentInParent<TacticalDoor>() != null ||
            col.GetComponentInParent<ExplosiveFuelBarrel>() != null;

        if (!isMetal)
        {
            string n = col.name;
            isMetal = n.IndexOf("metal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("steel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("container", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("crane", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("forklift", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("pipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("fence", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      n.IndexOf("tank", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        byte flags = 0;
        if (!isDynamicOrSpecial) flags |= SurfaceFlagAllowHole;
        if (isMetal) flags |= SurfaceFlagMetal;

        if (surfaceFlagCache.Count >= 512) surfaceFlagCache.Clear();
        surfaceFlagCache[id] = flags;
        return flags;
    }

    private static float GetWeaponKnockbackImpulse(WeaponId id, float hitDistance)
    {
        float baseImpulse;
        switch (id)
        {
            case WeaponId.Saiga:
                baseImpulse = 8.8f;
                break;
            case WeaponId.SniperRifle:
                baseImpulse = 12.5f;
                break;
            case WeaponId.M4DMR:
                baseImpulse = 7.2f;
                break;
            case WeaponId.TacticalPistol:
                baseImpulse = 4.6f;
                break;
            case WeaponId.M16A3:
            case WeaponId.AK74M:
                baseImpulse = 6.2f;
                break;
            case WeaponId.ACR:
                baseImpulse = 5.4f;
                break;
            default:
                baseImpulse = 5.5f;
                break;
        }

        float closeBoost = Mathf.Lerp(1.26f, 0.90f, Mathf.Clamp01(hitDistance / 22f));
        return baseImpulse * closeBoost;
    }

    private void UpdateViewmodelLocomotionBools(bool moving, bool sprinting)
    {
        if (activeViewmodel == null || animator == null || !animator.isActiveAndEnabled) return;

        if (activeViewmodel.hasWalkAnim && moving != lastAnimMoving)
        {
            animator.SetBool(IsMovingHash, moving);
            lastAnimMoving = moving;
        }
        if (activeViewmodel.hasRunAnim && sprinting != lastAnimSprinting)
        {
            animator.SetBool(IsSprintingHash, sprinting);
            lastAnimSprinting = sprinting;
        }
    }

    private IEnumerator ReloadRoutine()
    {
        bool isEmptyReload = CurrentAmmo <= 0;
        IsReloading = true;
        ReloadProgress = 0f;
        ReleaseHeldMagazine();
        handsRig?.SetReloadState(true, 0f, isEmptyReload);

        bool useEmptyClip = !UsesUnifiedRig && isEmptyReload && activeViewmodel != null && activeViewmodel.hasEmptyReload;
        float duration = useEmptyClip
            ? Mathf.Max(0.45f, activeViewmodel.reloadEmptyDuration * 0.62f)
            : ((!UsesUnifiedRig || isEmptyReload)
                ? Mathf.Max(0.42f, reloadDuration)
                : Mathf.Max(0.38f, reloadDuration * 0.80f));

        if (!UsesUnifiedRig && animator != null && animator.isActiveAndEnabled)
        {
            // Shoot / Take / Walk holatlari Reload animatsiyasini to'sib qo'ymasligi uchun hammasini tozalab to'g'ridan-to'g'ri CrossFade qilamiz:
            animator.ResetTrigger(ShootHash);
            animator.ResetTrigger(TakeHash);
            animator.ResetTrigger(WatchHash);
            animator.ResetTrigger(ReloadHash);
            if (activeViewmodel != null && activeViewmodel.hasEmptyReload)
            {
                animator.ResetTrigger(ReloadEmptyHash);
            }
            UpdateViewmodelLocomotionBools(false, false);
            float baseClipDur = useEmptyClip && activeViewmodel != null
                ? activeViewmodel.reloadEmptyDuration
                : (activeViewmodel != null && activeViewmodel.reloadDuration > 0f ? activeViewmodel.reloadDuration : reloadDuration);
            animator.speed = Mathf.Clamp(baseClipDur / Mathf.Max(0.40f, duration), 1.0f, 1.95f);

            int targetReloadHash = useEmptyClip ? ReloadEmptyHash : ReloadHash;
            if (animator.HasState(0, targetReloadHash))
            {
                animator.CrossFadeInFixedTime(targetReloadHash, 0.05f, 0, 0f);
            }
            else if (animator.HasState(0, ReloadHash))
            {
                animator.CrossFadeInFixedTime(ReloadHash, 0.05f, 0, 0f);
            }
            else
            {
                animator.SetTrigger(useEmptyClip ? ReloadEmptyHash : ReloadHash);
            }
        }

        float outT;
        float inT;
        float boltT;
        bool shouldPlayBolt;
        switch (ActiveWeaponId)
        {
            case WeaponId.ACR:
                outT = 0.20f;
                inT = 0.56f;
                boltT = 0.80f;
                shouldPlayBolt = true;
                break;
            case WeaponId.Saiga:
                if (useEmptyClip || isEmptyReload)
                {
                    outT = 0.16f;
                    inT = 0.50f;
                    boltT = 0.74f;
                    shouldPlayBolt = true;
                }
                else
                {
                    outT = 0.20f;
                    inT = 0.62f;
                    boltT = 0.85f;
                    shouldPlayBolt = false;
                }
                break;
            default:
                outT = 0.18f;
                inT = 0.56f;
                boltT = 0.78f;
                shouldPlayBolt = !UsesUnifiedRig || isEmptyReload;
                break;
        }

        AudioSource foleySource = reloadAudio != null ? reloadAudio : audioSource;
        if (foleySource != null && foleySource.isPlaying) foleySource.Stop();

        bool magOutPlayed = false;
        bool magInPlayed = false;
        bool boltPlayed = false;
        bool magGrabbed = false;
        bool magInserted = false;
        bool boltJolted = false;
        float elapsed = 0f;
        int idx = (int)ActiveWeaponId;

        float magGrabTime = isEmptyReload ? 0.16f : 0.18f;
        float magInsertTime = isEmptyReload ? 0.66f : 0.78f;
        float hideStart = isEmptyReload ? 0.38f : 0.44f;
        float hideEnd = isEmptyReload ? 0.46f : 0.54f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(elapsed / duration);
            handsRig?.SetReloadState(true, ReloadProgress, isEmptyReload);

            if (UsesUnifiedRig && idx >= 0 && idx < weaponCache.Length)
            {
                WeaponVisualEntry entry = weaponCache[idx];
                if (!magGrabbed && ReloadProgress >= magGrabTime)
                {
                    magGrabbed = true;
                    TryAttachMagToLeftHand(idx, entry);
                    AddWeaponSpringImpulse(
                        new Vector3(0f, -0.015f, 0f),
                        new Vector3(4f, 0f, -5f),
                        0f,
                        -0.35f);
                }

                if (magHeldInLeftHand && entry.MagVisual != null)
                {
                    bool hideInPouch = ReloadProgress >= hideStart && ReloadProgress < hideEnd;
                    if (entry.MagVisual.gameObject.activeSelf == hideInPouch)
                    {
                        entry.MagVisual.gameObject.SetActive(!hideInPouch);
                    }
                }
                else if (!magInserted)
                {
                    UpdateMagFallbackSlide(entry, ReloadProgress, magGrabTime, magInsertTime, hideStart, hideEnd);
                }

                if (!magInserted && ReloadProgress >= magInsertTime)
                {
                    magInserted = true;
                    magHeldInLeftHand = false;
                    magHeldWeaponIdx = -1;
                    RestoreMagAndBoltVisual(entry);
                    AddWeaponSpringImpulse(
                        new Vector3(0f, 0.042f, 0.008f),
                        new Vector3(-10f, 2f, 7f),
                        -0.6f,
                        0.85f);
                }

                if (isEmptyReload && entry.BoltVisual != null)
                {
                    if (ReloadProgress >= 0.74f && ReloadProgress <= 0.86f)
                    {
                        float u = Mathf.Sin(((ReloadProgress - 0.74f) / 0.12f) * Mathf.PI);
                        entry.BoltVisual.localPosition = entry.BoltDefaultLocalPos + entry.BoltPullAxisLocal * (u * 0.085f);
                        if (!boltJolted && ReloadProgress >= 0.80f)
                        {
                            boltJolted = true;
                            AddWeaponSpringImpulse(
                                new Vector3(0f, -0.012f, -0.035f),
                                new Vector3(6f, -3f, 11f),
                                0.45f,
                                -0.95f);
                        }
                    }
                    else
                    {
                        entry.BoltVisual.localPosition = entry.BoltDefaultLocalPos;
                    }
                }
            }

            if (foleySource != null)
            {
                if (!magOutPlayed && ReloadProgress >= outT)
                {
                    magOutPlayed = true;
                    foleySource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                    foleySource.PlayOneShot(TacticalAudioBank.GetReloadMagOutClip(ActiveWeaponId), 0.88f);
                    if (!UsesUnifiedRig)
                    {
                        AddWeaponSpringImpulse(new Vector3(0f, -0.012f, 0f), new Vector3(3.5f, 0f, -4.5f), 0f, -0.30f);
                    }
                }
                if (!magInPlayed && ReloadProgress >= inT)
                {
                    magInPlayed = true;
                    foleySource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                    foleySource.PlayOneShot(TacticalAudioBank.GetReloadMagInClip(ActiveWeaponId), 0.94f);
                    if (!UsesUnifiedRig)
                    {
                        AddWeaponSpringImpulse(new Vector3(0f, 0.028f, 0.006f), new Vector3(-7.5f, 1.5f, 5.5f), -0.45f, 0.65f);
                    }
                }
                if (shouldPlayBolt && !boltPlayed && ReloadProgress >= boltT)
                {
                    boltPlayed = true;
                    foleySource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                    foleySource.PlayOneShot(TacticalAudioBank.GetReloadBoltRackClip(ActiveWeaponId), 0.96f);
                    if (!UsesUnifiedRig)
                    {
                        AddWeaponSpringImpulse(new Vector3(0f, -0.010f, -0.026f), new Vector3(5.0f, -2.5f, 8.0f), 0.35f, -0.75f);
                    }
                }
            }

            yield return null;
        }

        ReleaseHeldMagazine();
        int needed = Mathf.Max(0, magazineSize - CurrentAmmo);
        int load = Mathf.Min(needed, CurrentReserveAmmo);
        CurrentAmmo += load;
        CurrentReserveAmmo -= load;
        slots[ActiveSlotIndex].Ammo = CurrentAmmo;
        slots[ActiveSlotIndex].Reserve = CurrentReserveAmmo;
        IsReloading = false;
        ReloadProgress = 0f;
        if (animator != null) animator.speed = 1f;
        handsRig?.SetReloadState(false, 0f, true);
    }

    private void TryAttachMagToLeftHand(int weaponIdx, in WeaponVisualEntry entry)
    {
        if (entry.MagVisual == null || handsRig == null || handsRig.LeftHandBone == null) return;

        Transform leftHand = handsRig.LeftHandBone;
        magOffsetInLeftHandPos = leftHand.InverseTransformPoint(entry.MagVisual.position);
        magOffsetInLeftHandRot = Quaternion.Inverse(leftHand.rotation) * entry.MagVisual.rotation;
        magHeldWeaponIdx = weaponIdx;
        magHeldInLeftHand = true;
    }

    private void ReleaseHeldMagazine()
    {
        magHeldInLeftHand = false;
        magHeldWeaponIdx = -1;
        for (int i = 0; i < weaponCache.Length; i++)
        {
            if (weaponCache[i].Root != null)
            {
                RestoreMagAndBoltVisual(weaponCache[i]);
            }
        }
    }

    private static void UpdateMagFallbackSlide(
        in WeaponVisualEntry entry,
        float t,
        float grabT,
        float insertT,
        float hideStart,
        float hideEnd)
    {
        if (entry.MagVisual == null) return;
        if (t < grabT || t >= insertT)
        {
            RestoreMagAndBoltVisual(entry);
        }
        else if (t < hideStart)
        {
            if (!entry.MagVisual.gameObject.activeSelf) entry.MagVisual.gameObject.SetActive(true);
            float u = Mathf.SmoothStep(0f, 1f, (t - grabT) / Mathf.Max(0.01f, hideStart - grabT));
            entry.MagVisual.localPosition = entry.MagDefaultLocalPos + entry.MagPullAxisLocal * (u * 0.22f);
        }
        else if (t < hideEnd)
        {
            if (entry.MagVisual.gameObject.activeSelf) entry.MagVisual.gameObject.SetActive(false);
        }
        else
        {
            if (!entry.MagVisual.gameObject.activeSelf) entry.MagVisual.gameObject.SetActive(true);
            float u = 1f - Mathf.SmoothStep(0f, 1f, (t - hideEnd) / Mathf.Max(0.01f, insertT - hideEnd));
            entry.MagVisual.localPosition = entry.MagDefaultLocalPos + entry.MagPullAxisLocal * (u * 0.22f);
        }
    }

    private static void RestoreMagAndBoltVisual(in WeaponVisualEntry entry)
    {
        if (entry.MagVisual != null)
        {
            if (!entry.MagVisual.gameObject.activeSelf) entry.MagVisual.gameObject.SetActive(true);
            entry.MagVisual.localPosition = entry.MagDefaultLocalPos;
            entry.MagVisual.localRotation = entry.MagDefaultLocalRot;
        }
        if (entry.BoltVisual != null)
        {
            entry.BoltVisual.localPosition = entry.BoltDefaultLocalPos;
        }
    }

    private static Transform FindChildIgnoreCase(Transform root, string keyword)
    {
        if (string.Equals(root.name, keyword, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildIgnoreCase(root.GetChild(i), keyword);
            if (found != null) return found;
        }
        return null;
    }
}
