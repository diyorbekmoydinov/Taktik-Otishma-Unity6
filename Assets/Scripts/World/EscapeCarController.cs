using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// 6-Zona Yer Osti Bazasidan oxirida haydab chiqib ketish uchun Ferrari F40 / Qochish Mashinasi:
/// - ALFA-MUTANT o'lgandan keyin [E] bilan mashinaga o'tiriladi
/// - WASD bilan boshqariladi, S/Space = Haqiqiy Tormoz, Shift = Nitro tezlanish
/// - Haqiqiy V8 motor ovozi, tormoz chiyillashi, g'ildirak burilishi/aylanishi va podveska og'ishi
/// - Qochish tunnelidan (z >= 562m) chiqib ketganda missiya g'alaba bilan tugaydi!
/// </summary>
public class EscapeCarController : MonoBehaviour, IDamageable
{
    private struct WheelRig
    {
        public Transform SteerPivot;
        public Transform SpinPivot;
        public bool IsFront;
        public bool IsLeft;
        public float Radius;
        public float SpinDeg;
        public Quaternion BaseSteerLocalRot;
        public Quaternion BaseSpinLocalRot;
        public Vector3 SteerAxisLocal;
        public Vector3 SpinAxisLocal;
        public bool CombinedSteerAndSpin;
    }

    private static WheelRig CreateStandardWheelRig(Transform steerPivot, Transform spinPivot, bool isFront, bool isLeft, float radius)
    {
        return new WheelRig
        {
            SteerPivot = steerPivot,
            SpinPivot = spinPivot,
            IsFront = isFront,
            IsLeft = isLeft,
            Radius = radius,
            SpinDeg = 0f,
            BaseSteerLocalRot = steerPivot != null ? steerPivot.localRotation : Quaternion.identity,
            BaseSpinLocalRot = spinPivot != null ? spinPivot.localRotation : Quaternion.identity,
            SteerAxisLocal = Vector3.up,
            SpinAxisLocal = Vector3.right,
            CombinedSteerAndSpin = false
        };
    }

    public static readonly List<EscapeCarController> ActiveCars = new List<EscapeCarController>(8);
    public static EscapeCarController ActiveDrivingInstance { get; private set; }

    public bool IsUnlocked { get; set; }
    public bool IsDriving { get; private set; }
    public bool IsHeavyTruck => isHeavyTruck;
    public float MaxHealth => maxCarHealth;
    public float CurrentHealth => currentCarHealth;
    public float Health01 => Mathf.Clamp01(currentCarHealth / Mathf.Max(1f, maxCarHealth));
    public bool IsDestroyed => carDestroyed;
    public Vector3 CurrentVelocity => worldVelocity;
    public Bounds VehicleLocalBounds => vehicleLocalBounds;
    public Transform VisualChassisPivot => chassisPivot != null ? chassisPivot : transform;
    public bool AllowExit { get; set; }
    public bool FreeRoamCityMode { get; set; }
    public Rect FreeRoamBounds { get; set; } = new Rect(-150f, -150f, 300f, 300f);
    public string PromptText { get; set; } = "[E] MASHINAGA O'TIRISH (QOCHISH)";

    private Action onEscaped;
    private string customCarResourcePath;
    private Bounds vehicleLocalBounds = new Bounds(new Vector3(0f, 0.72f, 0f), new Vector3(2.1f, 1.35f, 4.5f));
    private bool isHeavyTruck;
    private BoxCollider carCollider;
    private BoxCollider cabinCollider;
    private readonly Collider[] obstacleOverlapBuf = new Collider[28];
    private readonly HashSet<object> ramHitDedup = new HashSet<object>();
    private Transform playerTransform;
    private CharacterController playerCC;
    private PlayerMovement playerMovement;
    private PlayerCameraRig playerCamRig;
    private FpsWeaponController fpsWeapon;
    private Camera mainCam;

    private Vector3 worldVelocity;
    private float speed;
    private float currentLateralSpeed;
    private float steerInputSmoothed;
    private float engineRpm01;
    private int currentGear;
    private bool isBraking;
    private bool isHandbraking;
    private bool isReversing;
    private int blinkerDir;
    private float blinkerTimer;
    private bool wasBlinkerOn;
    private bool nitroActive;
    private float bodyPitchDeg;
    private float bodyRollDeg;
    private float cameraYawDeg;
    private float idleVibrationTime;
    private Vector3 camLookAheadSmoothed;
    private bool isFocused;
    private bool escaped;
    private float nextWallImpactSfxTime;
    private float carWeaponCooldown;
    private float carReticleFlashTimer;
    private bool carHoveringEnemy;
    private readonly RaycastHit[] carAimBuf = new RaycastHit[20];
    private static GUIStyle carWeaponHintStyle;
    private static AudioClip cachedHornClip;

    private Vector3 carSpawnPos;
    private float carSpawnYaw;
    private float maxCarHealth = 340f;
    private float currentCarHealth = 340f;
    private bool carDestroyed;
    private float carRespawnTimer;
    private float carDamageFlashTimer;
    private float lastCarDamageTime = -99f;
    private float carBurnWarnTimer;
    private float hornCooldown;
    private int carDamageVfxTier;
    private GameObject carHoodSmokeObj;
    private GameObject carHoodFireObj;

    private Transform chassisPivot;
    private readonly List<WheelRig> wheels = new List<WheelRig>(6);
    private readonly List<Mesh> runtimeSplitMeshes = new List<Mesh>(16);
    private readonly List<Renderer> carExteriorRenderers = new List<Renderer>(32);
    private readonly List<TrailRenderer> tireSkidTrails = new List<TrailRenderer>(4);
    private float measuredWheelbase = 2.75f;
    private float measuredTrackWidth = 1.85f;
    private float rearAxleLocalZ = -1.35f;
    private float frontAxleLocalZ = 1.40f;
    private float visualWheelSteerDeg;
    private static Material sharedTacticalTireMat;
    private static Material sharedTacticalRimMat;
    private static Material sharedTacticalHubMat;
    private static Material sharedWheelWellMat;
    private int carCameraMode;
    private float freeLookYawOffset;
    private float freeLookPitchOffset;
    private float freeLookIdleTimer;
    private float savedCarNearClip = 0.25f;
    private bool hasSavedCarNearClip;
    private GameObject driverCockpitRoot;
    private Transform steeringWheelPivot;
    private LODGroup carLodGroup;
    private Material skidTrailMat;
    private readonly List<Material> brakeMaterials = new List<Material>(8);
    private Material[] outerTailMats;
    private Material[] innerLampMats;
    private Material[] blinkerMats;
    private Light[] headlights;
    private Light[] brakeLights;
    private Light[] reverseLights;
    private Light[] blinkerLights;
    private readonly Vector3[] rearOuterLampPos = new Vector3[2];
    private readonly Vector3[] rearInnerLampPos = new Vector3[2];
    private readonly Vector3[] frontHeadLampPos = new Vector3[2];
    private bool lampAnchorsReady;

    private AudioSource engineAudio;
    private AudioSource brakeAudio;
    private AudioSource sfxAudio;

    private static Texture2D solidTex;
    private static GUIStyle promptStyle;
    private static GUIStyle speedStyle;
    private static GUIStyle brakeBadgeStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveCars.Clear();
        ActiveDrivingInstance = null;
        solidTex = null;
        promptStyle = null;
        speedStyle = null;
        brakeBadgeStyle = null;
        carWeaponHintStyle = null;
        cachedHornClip = null;
        sharedTacticalTireMat = null;
        sharedTacticalRimMat = null;
        sharedTacticalHubMat = null;
        sharedWheelWellMat = null;
    }

    void OnEnable()
    {
        if (!ActiveCars.Contains(this)) ActiveCars.Add(this);
    }

    void OnDisable()
    {
        ActiveCars.Remove(this);
        if (ActiveDrivingInstance == this) ActiveDrivingInstance = null;
        if (IsDriving)
        {
            AlliedSquadMember.DismountCarSquad(transform.position, transform.forward);
        }
    }

    public void Initialize(Vector3 worldPos, float yawDeg, Transform playerTr, Action escapedCallback, string optionalResourcePath = null)
    {
        AllowExit = false;
        FreeRoamCityMode = false;
        PromptText = "[E] MASHINAGA O'TIRISH (QOCHISH)";
        InitCommon(worldPos, yawDeg, playerTr, escapedCallback, optionalResourcePath);
    }

    public void InitializeCityCar(Vector3 worldPos, float yawDeg, Transform playerTr, Rect roamBounds, string optionalResourcePath = null)
    {
        AllowExit = true;
        FreeRoamCityMode = true;
        IsUnlocked = true;
        FreeRoamBounds = roamBounds;
        PromptText = "[E] MASHINAGA O'TIRISH";
        InitCommon(worldPos, yawDeg, playerTr, null, optionalResourcePath);
    }

    private void InitCommon(Vector3 worldPos, float yawDeg, Transform playerTr, Action escapedCallback, string resourcePath)
    {
        transform.position = worldPos;
        transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        carSpawnPos = worldPos;
        carSpawnYaw = yawDeg;
        playerTransform = playerTr;
        onEscaped = escapedCallback;
        customCarResourcePath = resourcePath;
        if (playerTr != null)
        {
            playerCC = playerTr.GetComponent<CharacterController>();
            playerMovement = playerTr.GetComponent<PlayerMovement>();
            playerCamRig = playerTr.GetComponent<PlayerCameraRig>();
            fpsWeapon = playerTr.GetComponentInChildren<FpsWeaponController>(true);
        }
        ResolveWeaponAndCameraRefs();

        BuildVisual();
        SetupAudio();
        string resL = string.IsNullOrEmpty(resourcePath) ? string.Empty : resourcePath.ToLowerInvariant();
        maxCarHealth = isHeavyTruck ? 480f : (resL.Contains("police") || resL.Contains("sedan") ? 260f : 340f);
        currentCarHealth = maxCarHealth;
        carDestroyed = false;
        carDamageVfxTier = 0;
        float chassisW = Mathf.Clamp(vehicleLocalBounds.size.x * 0.78f, 1.45f, 2.60f);
        float chassisH = Mathf.Clamp(vehicleLocalBounds.size.y * 0.46f, 0.70f, 1.42f);
        float chassisL = Mathf.Clamp(vehicleLocalBounds.size.z * 0.84f, 3.4f, 6.8f);
        carCollider = gameObject.AddComponent<BoxCollider>();
        carCollider.center = new Vector3(0f, chassisH * 0.50f, 0f);
        carCollider.size = new Vector3(chassisW, chassisH, chassisL);

        float cabinH = Mathf.Clamp(vehicleLocalBounds.size.y * 0.30f, 0.40f, 1.05f);
        cabinCollider = gameObject.AddComponent<BoxCollider>();
        cabinCollider.center = new Vector3(0f, chassisH + cabinH * 0.44f, 0f);
        cabinCollider.size = new Vector3(
            chassisW * 0.64f,
            cabinH,
            chassisL * (isHeavyTruck ? 0.52f : 0.42f));
    }

    private void SetupAudio()
    {
        engineAudio = gameObject.AddComponent<AudioSource>();
        engineAudio.playOnAwake = false;
        engineAudio.loop = true;
        engineAudio.spatialBlend = 0f;
        engineAudio.volume = 0f;
        engineAudio.clip = isHeavyTruck
            ? TacticalAudioBank.GetTruckEngineLoopClip()
            : TacticalAudioBank.GetCarEngineLoopClip();

        brakeAudio = gameObject.AddComponent<AudioSource>();
        brakeAudio.playOnAwake = false;
        brakeAudio.loop = true;
        brakeAudio.spatialBlend = 0f;
        brakeAudio.volume = 0f;
        brakeAudio.clip = isHeavyTruck
            ? TacticalAudioBank.GetTruckBrakeScreechClip()
            : TacticalAudioBank.GetCarBrakeScreechClip();

        sfxAudio = gameObject.AddComponent<AudioSource>();
        sfxAudio.playOnAwake = false;
        sfxAudio.loop = false;
        sfxAudio.spatialBlend = 0f;
    }

    private void BuildVisual()
    {
        GameObject chassisGo = new GameObject("FerrariF40_ChassisSuspensionPivot");
        chassisGo.transform.SetParent(transform, false);
        chassisGo.transform.localPosition = Vector3.zero;
        chassisGo.transform.localRotation = Quaternion.identity;
        chassisPivot = chassisGo.transform;

        GameObject carPrefab = !string.IsNullOrEmpty(customCarResourcePath)
            ? Resources.Load<GameObject>(customCarResourcePath)
            : null;
        if (carPrefab == null && FreeRoamCityMode)
        {
            GameObject[] extras = Resources.LoadAll<GameObject>("Vehicles/ExtraCars");
            if (extras != null && extras.Length > 0) carPrefab = extras[0];
        }
        if (carPrefab == null)
        {
            carPrefab = Resources.Load<GameObject>("Vehicles/CrossroadPickup/Crossroad_Pickup_URP")
                ?? Resources.Load<GameObject>("Vehicles/CityCars/military-utility-4x4");
        }
        if (carPrefab != null)
        {
            GameObject pivot = new GameObject("Vehicle_AlignPivot");
            pivot.transform.SetParent(chassisPivot, false);
            pivot.transform.localPosition = Vector3.zero;
            pivot.transform.localRotation = Quaternion.identity;
            pivot.transform.localScale = Vector3.one;

            GameObject inst = Instantiate(carPrefab, pivot.transform);
            inst.name = "Vehicle_Model";
            inst.transform.localPosition = Vector3.zero;

            // Asset Store / FBX mashina prefablaridagi begona skript, Rigidbody (yerga tushib yo'qolish!), Animator va kollayderlarni darhol tozalaymiz:
            foreach (MonoBehaviour mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null) { mb.enabled = false; DestroyImmediate(mb); }
            }
            foreach (Joint j in inst.GetComponentsInChildren<Joint>(true)) if (j != null) DestroyImmediate(j);
            foreach (Rigidbody rb in inst.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb != null) { rb.isKinematic = true; rb.useGravity = false; DestroyImmediate(rb); }
            }
            foreach (Animator anim in inst.GetComponentsInChildren<Animator>(true)) if (anim != null) { anim.enabled = false; DestroyImmediate(anim); }
            foreach (LODGroup lg in inst.GetComponentsInChildren<LODGroup>(true)) if (lg != null) DestroyImmediate(lg);
            foreach (AudioSource au in inst.GetComponentsInChildren<AudioSource>(true)) if (au != null) { au.enabled = false; DestroyImmediate(au); }
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) DestroyImmediate(c);
            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; DestroyImmediate(c); }
            foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) { l.enabled = false; DestroyImmediate(l); }
            foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; DestroyImmediate(a); }
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null) smr.updateWhenOffscreen = true;
            }

            // G'ildiraklari pastda (wheelB.center.y < cb.center.y) va uzun o'qi gorizontal qoladigan tik orientatsiyani tanlaymiz:
            Quaternion[] candidates =
            {
                Quaternion.identity,
                Quaternion.Euler(-90f, 0f, 0f),
                Quaternion.Euler(90f, 0f, 0f),
                Quaternion.Euler(0f, 0f, 90f),
                Quaternion.Euler(0f, 0f, -90f),
                Quaternion.Euler(180f, 0f, 0f)
            };
            Quaternion bestRot = Quaternion.identity;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < candidates.Length; i++)
            {
                pivot.transform.localRotation = candidates[i];
                if (!TryComputeModelBounds(inst, out Bounds cb)) continue;
                float score = Mathf.Max(cb.size.x, cb.size.z) - cb.size.y * 1.4f;
                if (candidates[i] == Quaternion.identity) score += 2.0f;

                if (TryGetMatchingExactBounds(inst.transform, out Bounds wheelB, "tire", "wheel", "axle", "spare"))
                {
                    bool wheelsAtBottom = wheelB.center.y < cb.center.y - 0.08f && wheelB.size.y < Mathf.Max(wheelB.size.x, wheelB.size.z) * 0.92f;
                    score += wheelsAtBottom ? 1000f : -1000f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    bestRot = candidates[i];
                }
            }
            pivot.transform.localRotation = bestRot;

            if (TryComputeModelBounds(inst, out Bounds flatB))
            {
                if (flatB.size.x > flatB.size.z * 1.15f)
                {
                    pivot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * bestRot;
                    TryComputeModelBounds(inst, out flatB);
                }

                // Old (headlight/hood/grile) +Z va orqa (rearlight/glassback/cargo) -Z tekshiruvi:
                bool hasHead = TryGetPartCenterLocalZ(inst.transform, "headlight", out float headZ) ||
                               TryGetPartCenterLocalZ(inst.transform, "hood", out headZ) ||
                               TryGetPartCenterLocalZ(inst.transform, "grile", out headZ);
                bool hasRear = TryGetPartCenterLocalZ(inst.transform, "rearlight", out float rearZ) ||
                               TryGetPartCenterLocalZ(inst.transform, "glassback", out rearZ) ||
                               TryGetPartCenterLocalZ(inst.transform, "cargo", out rearZ);
                if (hasHead && hasRear && headZ < rearZ)
                {
                    pivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * pivot.transform.localRotation;
                    TryComputeModelBounds(inst, out flatB);
                }

                float length = Mathf.Max(0.2f, flatB.size.z);
                string resLower = string.IsNullOrEmpty(customCarResourcePath) ? string.Empty : customCarResourcePath.ToLowerInvariant();
                bool isMintHeavy = resLower.Contains("swat") || resLower.Contains("apc") || resLower.Contains("personnel-carrier") ||
                                   resLower.Contains("cargo-truck") || resLower.Contains("tanker") || resLower.Contains("bus") ||
                                   resLower.Contains("ural") || resLower.Contains("tank");
                bool isMintMedium = resLower.Contains("suv") || resLower.Contains("4x4") || resLower.Contains("ambulance") ||
                                    resLower.Contains("pickup") || resLower.Contains("crossroad");
                bool isMintLightCar = resLower.Contains("police") || resLower.Contains("sedan") || resLower.Contains("taxi") || resLower.Contains("ferrari");

                if (isMintHeavy)
                {
                    isHeavyTruck = true;
                    float desiredLenHeavy = resLower.Contains("bus")
                        ? 11.0f
                        : (resLower.Contains("tank") && !resLower.Contains("tanker") || resLower.Contains("apc") || resLower.Contains("personnel-carrier")
                            ? 8.2f
                            : (resLower.Contains("swat") ? 7.4f : 8.0f));
                    pivot.transform.localScale = Vector3.one * Mathf.Clamp(desiredLenHeavy / length, 0.05f, 12f);
                }
                else if (isMintMedium || isMintLightCar)
                {
                    isHeavyTruck = false;
                    float desiredLenCar = isMintMedium ? 5.6f : 5.0f;
                    pivot.transform.localScale = Vector3.one * Mathf.Clamp(desiredLenCar / length, 0.05f, 12f);
                }
                else
                {
                    isHeavyTruck = flatB.size.y > length * 0.29f;
                    float desiredLength = isHeavyTruck ? 6.9f : 4.6f;
                    float norm = desiredLength / length;
                    pivot.transform.localScale = Vector3.one * Mathf.Clamp(norm, 0.05f, 12f);
                }

                if (TryComputeModelBounds(inst, out Bounds finalB))
                {
                    Vector3 offset = new Vector3(
                        transform.position.x - finalB.center.x,
                        transform.position.y - finalB.min.y,
                        transform.position.z - finalB.center.z);
                    pivot.transform.position += offset;
                    if (TryComputeModelBounds(inst, out Bounds centeredB))
                    {
                        Vector3 lc = transform.InverseTransformPoint(centeredB.center);
                        Vector3 lmin = transform.InverseTransformPoint(centeredB.min);
                        Vector3 lmax = transform.InverseTransformPoint(centeredB.max);
                        vehicleLocalBounds = new Bounds(lc, Vector3.zero);
                        vehicleLocalBounds.Encapsulate(lmin);
                        vehicleLocalBounds.Encapsulate(lmax);
                    }
                }
            }

            SetupGlbWheels(inst.transform);
            carExteriorRenderers.Clear();
            List<Renderer> lodRenderers = new List<Renderer>(32);
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.enabled) lodRenderers.Add(r);
            }
            foreach (Renderer r in chassisPivot.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.enabled) carExteriorRenderers.Add(r);
            }
            if (lodRenderers.Count > 0)
            {
                carLodGroup = gameObject.GetComponent<LODGroup>();
                if (carLodGroup == null) carLodGroup = gameObject.AddComponent<LODGroup>();
                carLodGroup.SetLODs(new[] { new LOD(0.002f, lodRenderers.ToArray()) });
                carLodGroup.RecalculateBounds();
                carLodGroup.ForceLOD(IsDriving ? 0 : -1);
            }
            ComputeMeasuredAxlesAndTrails();
            CollectBrakeLightMaterials(inst.transform);
            CreateCarLightClusters(inst.transform);
        }
        else
        {
            // Zaxira qizil F40 sportkar korpusi (GLB import bo'lmagan holat uchun):
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material redMat = new Material(sh);
            redMat.color = new Color(0.84f, 0.08f, 0.08f);
            if (redMat.HasProperty("_Smoothness")) redMat.SetFloat("_Smoothness", 0.85f);
            Material darkMat = new Material(sh);
            darkMat.color = new Color(0.10f, 0.11f, 0.13f);
            Material glassMat = new Material(sh);
            glassMat.color = new Color(0.10f, 0.16f, 0.24f);

            carExteriorRenderers.Clear();
            MakeBox("LowerBody", new Vector3(0f, 0.45f, 0f), new Vector3(2.05f, 0.50f, 4.4f), redMat, chassisPivot);
            MakeBox("Cabin", new Vector3(0f, 0.90f, -0.15f), new Vector3(1.62f, 0.46f, 1.85f), redMat, chassisPivot);
            MakeBox("Windshield", new Vector3(0f, 0.88f, 0.80f), new Vector3(1.48f, 0.36f, 0.10f), glassMat, chassisPivot);
            MakeBox("RearWing", new Vector3(0f, 1.08f, -2.02f), new Vector3(2.04f, 0.10f, 0.38f), redMat, chassisPivot);
            MakeBox("WingLegL", new Vector3(-0.92f, 0.84f, -2.02f), new Vector3(0.08f, 0.46f, 0.34f), redMat, chassisPivot);
            MakeBox("WingLegR", new Vector3(0.92f, 0.84f, -2.02f), new Vector3(0.08f, 0.46f, 0.34f), redMat, chassisPivot);
            foreach (Renderer r in chassisPivot.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null) carExteriorRenderers.Add(r);
            }

            float[] wz = { 1.38f, -1.38f };
            for (int i = 0; i < 2; i++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject steerObj = new GameObject($"FallbackWheelSteer_{i}_{s}");
                    steerObj.transform.SetParent(transform, false);
                    steerObj.transform.localPosition = new Vector3(s * 0.98f, 0.34f, wz[i]);

                    GameObject spinObj = new GameObject($"FallbackWheelSpin_{i}_{s}");
                    spinObj.transform.SetParent(steerObj.transform, false);

                    GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    w.transform.SetParent(spinObj.transform, false);
                    w.transform.localPosition = Vector3.zero;
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.transform.localScale = new Vector3(0.68f, 0.18f, 0.68f);
                    Destroy(w.GetComponent<Collider>());
                    w.GetComponent<Renderer>().sharedMaterial = darkMat;

                    wheels.Add(CreateStandardWheelRig(steerObj.transform, spinObj.transform, i == 0, s < 0, 0.34f));
                }
            }

            ComputeMeasuredAxlesAndTrails();
            CreateCarLightClusters(null);
        }

        BuildCarDriverCockpit();

        float frontLampZ = vehicleLocalBounds.max.z + 0.04f;
        float rearLampZ = vehicleLocalBounds.min.z - 0.04f;
        float lampSideX = Mathf.Clamp(vehicleLocalBounds.extents.x * 0.76f, 0.56f, 1.05f);
        float frontLampY = isHeavyTruck ? 1.15f : 0.62f;
        float rearLampY = isHeavyTruck ? 1.05f : 0.72f;

        headlights = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject lObj = new GameObject("CarHeadlight_" + i);
            lObj.transform.SetParent(chassisPivot, false);
            lObj.transform.localPosition = lampAnchorsReady
                ? frontHeadLampPos[i] + new Vector3(0f, 0f, 0.04f)
                : new Vector3(i == 0 ? -lampSideX : lampSideX, frontLampY, frontLampZ);
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.0f, 0.96f, 0.85f);
            l.range = 54f;
            l.spotAngle = 66f;
            l.intensity = 28f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            headlights[i] = l;
        }

        brakeLights = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject blObj = new GameObject("CarBrakeLight_" + i);
            blObj.transform.SetParent(chassisPivot, false);
            blObj.transform.localPosition = lampAnchorsReady
                ? rearOuterLampPos[i] + new Vector3(0f, 0f, -0.05f)
                : new Vector3(i == 0 ? -lampSideX : lampSideX, rearLampY, rearLampZ);
            blObj.transform.localRotation = Quaternion.Euler(12f, 180f, 0f);
            Light bl = blObj.AddComponent<Light>();
            bl.type = LightType.Spot;
            bl.color = new Color(1.0f, 0.08f, 0.04f);
            bl.range = 12f;
            bl.spotAngle = 92f;
            bl.intensity = 0f;
            bl.shadows = LightShadows.None;
            bl.enabled = false;
            brakeLights[i] = bl;
        }

        reverseLights = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject rlObj = new GameObject("CarReverseLight_" + i);
            rlObj.transform.SetParent(chassisPivot, false);
            rlObj.transform.localPosition = lampAnchorsReady
                ? rearInnerLampPos[i] + new Vector3(0f, 0f, -0.05f)
                : new Vector3(i == 0 ? -lampSideX * 0.62f : lampSideX * 0.62f, rearLampY, rearLampZ);
            rlObj.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
            Light rl = rlObj.AddComponent<Light>();
            rl.type = LightType.Spot;
            rl.color = new Color(0.95f, 0.98f, 1.0f);
            rl.range = 20f;
            rl.spotAngle = 84f;
            rl.intensity = 0f;
            rl.shadows = LightShadows.None;
            rl.enabled = false;
            reverseLights[i] = rl;
        }

        blinkerLights = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject blnkObj = new GameObject("CarBlinkerLight_" + i);
            blnkObj.transform.SetParent(chassisPivot, false);
            blnkObj.transform.localPosition = lampAnchorsReady
                ? rearOuterLampPos[i] + new Vector3(i == 0 ? -0.06f : 0.06f, 0f, -0.06f)
                : new Vector3(i == 0 ? -(lampSideX + 0.12f) : (lampSideX + 0.12f), rearLampY, rearLampZ);
            Light pl = blnkObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.56f, 0.06f);
            pl.range = 5.5f;
            pl.intensity = 0f;
            pl.shadows = LightShadows.None;
            pl.enabled = false;
            blinkerLights[i] = pl;
        }
    }

    private void SetupGlbWheels(Transform modelRoot)
    {
        Transform[] all = modelRoot.GetComponentsInChildren<Transform>(true);
        List<Transform> tireAssemblies = new List<Transform>(4);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == modelRoot) continue;
            if (!t.name.StartsWith("Tire", StringComparison.OrdinalIgnoreCase)) continue;

            bool nestedUnderTire = false;
            Transform p = t.parent;
            while (p != null && p != modelRoot)
            {
                if (p.name.StartsWith("Tire", StringComparison.OrdinalIgnoreCase))
                {
                    nestedUnderTire = true;
                    break;
                }
                p = p.parent;
            }
            if (!nestedUnderTire) tireAssemblies.Add(t);
        }

        for (int i = 0; i < tireAssemblies.Count; i++)
        {
            Transform tireRoot = tireAssemblies[i];
            Bounds wheelB;
            bool hasWheelB = TryGetMatchingExactBounds(tireRoot, out wheelB, "tire", "rim", "brakedisc", null);
            if (!hasWheelB)
            {
                hasWheelB = TryComputeModelBounds(tireRoot.gameObject, out wheelB);
            }
            if (!hasWheelB) continue;

            Vector3 hubWorld = wheelB.center;
            float localZ = transform.InverseTransformPoint(hubWorld).z;
            float radius = Mathf.Clamp(wheelB.extents.y, 0.24f, 0.65f);

            GameObject steerObj = new GameObject($"CarWheelSteer_{i}");
            steerObj.transform.SetParent(transform, false);
            steerObj.transform.position = hubWorld;
            steerObj.transform.rotation = transform.rotation;

            GameObject spinObj = new GameObject($"CarWheelSpin_{i}");
            spinObj.transform.SetParent(steerObj.transform, false);
            spinObj.transform.localPosition = Vector3.zero;
            spinObj.transform.localRotation = Quaternion.identity;

            List<Transform> children = new List<Transform>(tireRoot.childCount);
            for (int c = 0; c < tireRoot.childCount; c++)
            {
                children.Add(tireRoot.GetChild(c));
            }
            for (int c = 0; c < children.Count; c++)
            {
                Transform child = children[c];
                bool isCaliperGroup = child.name.IndexOf("brake", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                      child.name.IndexOf("brakedisc", StringComparison.OrdinalIgnoreCase) < 0;
                child.SetParent(isCaliperGroup ? steerObj.transform : spinObj.transform, true);
            }

            wheels.Add(CreateStandardWheelRig(
                steerObj.transform,
                spinObj.transform,
                localZ > 0f,
                transform.InverseTransformPoint(hubWorld).x < 0f,
                radius));
        }

        if (wheels.Count == 0)
        {
            SetupRiggedBoneWheels(modelRoot);
        }
        if (wheels.Count == 0)
        {
            SetupCombinedTruckWheels(modelRoot);
        }
        if (wheels.Count == 0)
        {
            SetupSingleMeshVehicleWheels(modelRoot);
        }
    }

    private void SetupRiggedBoneWheels(Transform modelRoot)
    {
        if (modelRoot == null) return;
        Transform[] all = modelRoot.GetComponentsInChildren<Transform>(true);
        Transform fl = null, fr = null, rl = null, rr = null;

        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == modelRoot) continue;
            string n = t.name.Trim();
            if (n.IndexOf("collider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("suspension", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("spare", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("steer", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            if (fl == null && (n.Equals("F.L", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("FL", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("Wheel_FL", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("WheelFL", StringComparison.OrdinalIgnoreCase)))
            {
                fl = t;
            }
            else if (fr == null && (n.Equals("F.R", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("FR", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("Wheel_FR", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("WheelFR", StringComparison.OrdinalIgnoreCase)))
            {
                fr = t;
            }
            else if (rl == null && (n.Equals("R.L", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("B.L", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("RL", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("Wheel_RL", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("WheelRL", StringComparison.OrdinalIgnoreCase)))
            {
                rl = t;
            }
            else if (rr == null && (n.Equals("R.R", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("B.R", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("RR", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("Wheel_RR", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("WheelRR", StringComparison.OrdinalIgnoreCase)))
            {
                rr = t;
            }
        }

        if (fl == null || fr == null || rl == null || rr == null) return;

        Transform[] found = { fl, fr, rl, rr };
        for (int i = 0; i < 4; i++)
        {
            Transform bone = found[i];
            Vector3 hubInCar = transform.InverseTransformPoint(bone.position);
            float radius = Mathf.Clamp(hubInCar.y, 0.26f, 0.78f);
            Quaternion invBoneWorld = Quaternion.Inverse(bone.rotation);
            Vector3 steerAxis = (invBoneWorld * transform.up).normalized;
            Vector3 spinAxis = (invBoneWorld * transform.right).normalized;

            wheels.Add(new WheelRig
            {
                SteerPivot = bone,
                SpinPivot = bone,
                IsFront = hubInCar.z >= 0f,
                IsLeft = hubInCar.x < 0f,
                Radius = radius,
                SpinDeg = 0f,
                BaseSteerLocalRot = bone.localRotation,
                BaseSpinLocalRot = bone.localRotation,
                SteerAxisLocal = steerAxis.sqrMagnitude > 0.01f ? steerAxis : Vector3.up,
                SpinAxisLocal = spinAxis.sqrMagnitude > 0.01f ? spinAxis : Vector3.right,
                CombinedSteerAndSpin = true
            });
        }
    }

    private void SetupSingleMeshVehicleWheels(Transform modelRoot)
    {
        if (modelRoot == null) return;
        MeshFilter[] mfs = modelRoot.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter targetMf = null;
        MeshRenderer targetMr = null;
        int maxVerts = 0;
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            if (mf.sharedMesh.vertexCount > maxVerts)
            {
                maxVerts = mf.sharedMesh.vertexCount;
                targetMf = mf;
                targetMr = mr;
            }
        }
        if (targetMf == null || targetMr == null) return;

        Mesh src = targetMf.sharedMesh;
        Vector3[] srcVerts = src.vertices;
        Vector3[] srcNorms = src.normals;
        Vector4[] srcTangs = src.tangents;
        Vector2[] srcUv = src.uv;
        Color32[] srcCols = src.colors32;
        bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
        bool hasTangs = srcTangs != null && srcTangs.Length == srcVerts.Length;
        bool hasUv = srcUv != null && srcUv.Length == srcVerts.Length;
        bool hasCols = srcCols != null && srcCols.Length == srcVerts.Length;

        Matrix4x4 m2car = transform.worldToLocalMatrix * targetMf.transform.localToWorldMatrix;
        Vector3[] carVerts = new Vector3[srcVerts.Length];
        float minY = float.MaxValue, maxY = float.MinValue, maxAbsX = 0f;
        for (int v = 0; v < srcVerts.Length; v++)
        {
            Vector3 cp = m2car.MultiplyPoint3x4(srcVerts[v]);
            carVerts[v] = cp;
            if (cp.y < minY) minY = cp.y;
            if (cp.y > maxY) maxY = cp.y;
            float ax = Mathf.Abs(cp.x);
            if (ax > maxAbsX) maxAbsX = ax;
        }
        float sizeY = Mathf.Max(0.5f, maxY - minY);
        if (maxAbsX < 0.35f) return;

        // 1. Yer bilan tutashgan g'ildirak nuqtalaridan old/orqa o'q va kenglikni aniq o'lchaymiz:
        float frontSumZ = 0f, rearSumZ = 0f;
        int frontCount = 0, rearCount = 0;
        float frontMinAbsX = float.MaxValue, frontMaxAbsX = 0f;
        float rearMinAbsX = float.MaxValue, rearMaxAbsX = 0f;
        float groundBandY = minY + Mathf.Clamp(sizeY * 0.045f, 0.06f, 0.14f);
        float sideGateX = maxAbsX * 0.42f;
        for (int v = 0; v < carVerts.Length; v++)
        {
            Vector3 cp = carVerts[v];
            float ax = Mathf.Abs(cp.x);
            if (cp.y <= groundBandY && ax >= sideGateX)
            {
                if (cp.z > 0f)
                {
                    frontSumZ += cp.z;
                    frontCount++;
                    if (ax < frontMinAbsX) frontMinAbsX = ax;
                    if (ax > frontMaxAbsX) frontMaxAbsX = ax;
                }
                else
                {
                    rearSumZ += cp.z;
                    rearCount++;
                    if (ax < rearMinAbsX) rearMinAbsX = ax;
                    if (ax > rearMaxAbsX) rearMaxAbsX = ax;
                }
            }
        }
        if (frontCount < 6 || rearCount < 6) return;

        float frontZ = frontSumZ / frontCount;
        float rearZ = rearSumZ / rearCount;
        if (frontZ - rearZ < 1.2f) return;

        // 2. Haqiqiy g'ildirak radiusini aylana vatar (chord) geometriyasi bilan aniq hisoblaymiz:
        float estRad = Mathf.Clamp(sizeY * (isHeavyTruck ? 0.194f : 0.204f), 0.30f, 0.90f);
        float probeDy = Mathf.Clamp(estRad * 0.42f, 0.12f, 0.36f);
        float probeY = minY + probeDy;
        float probeTol = Mathf.Clamp(estRad * 0.09f, 0.03f, 0.07f);
        float fMinZ = float.MaxValue, fMaxZ = float.MinValue;
        float rMinZ = float.MaxValue, rMaxZ = float.MinValue;
        float probeMinX = Mathf.Min(frontMinAbsX, rearMinAbsX);
        if (probeMinX > maxAbsX) probeMinX = maxAbsX * 0.55f;
        for (int v = 0; v < carVerts.Length; v++)
        {
            Vector3 cp = carVerts[v];
            if (Mathf.Abs(cp.y - probeY) > probeTol) continue;
            if (Mathf.Abs(cp.x) < probeMinX * 0.92f) continue;
            if (Mathf.Abs(cp.z - frontZ) < estRad * 1.15f)
            {
                if (cp.z < fMinZ) fMinZ = cp.z;
                if (cp.z > fMaxZ) fMaxZ = cp.z;
            }
            if (Mathf.Abs(cp.z - rearZ) < estRad * 1.15f)
            {
                if (cp.z < rMinZ) rMinZ = cp.z;
                if (cp.z > rMaxZ) rMaxZ = cp.z;
            }
        }

        float radSum = 0f;
        int radSamples = 0;
        if (fMaxZ > fMinZ)
        {
            float c = 0.5f * (fMaxZ - fMinZ);
            if (c > estRad * 0.48f && c < estRad * 1.06f)
            {
                radSum += (c * c + probeDy * probeDy) / (2f * probeDy);
                radSamples++;
            }
        }
        if (rMaxZ > rMinZ)
        {
            float c = 0.5f * (rMaxZ - rMinZ);
            if (c > estRad * 0.48f && c < estRad * 1.06f)
            {
                radSum += (c * c + probeDy * probeDy) / (2f * probeDy);
                radSamples++;
            }
        }
        float wheelRad = radSamples > 0
            ? Mathf.Clamp(Mathf.Lerp(estRad, radSum / radSamples, 0.55f), estRad * 0.88f, estRad * 1.08f)
            : estRad;

        float wheelCenterY = minY + wheelRad;
        float[] axleZ = { frontZ, rearZ };
        float[] axleMinX = { frontMinAbsX, rearMinAbsX };
        float[] axleMaxX = { frontMaxAbsX, rearMaxAbsX };
        float[] axleTireW = new float[2];
        float[] axleHubX = new float[2];
        for (int a = 0; a < 2; a++)
        {
            float rawW = Mathf.Max(0.18f, axleMaxX[a] - axleMinX[a]);
            axleTireW[a] = Mathf.Clamp(rawW * 1.05f, wheelRad * 0.44f, wheelRad * 0.72f);
            axleHubX[a] = Mathf.Clamp(axleMaxX[a] - axleTireW[a] * 0.48f, maxAbsX * 0.54f, maxAbsX * 0.94f);
        }

        // 3. Yopishib qolgan eski g'ildirak uchburchaklarini kuzovdan toza qilib olib tashlaymiz (arkalar butun qoladi):
        int subCount = src.subMeshCount;
        List<int>[] bodySubs = new List<int>[subCount];
        for (int s = 0; s < subCount; s++) bodySubs[s] = new List<int>(src.GetTriangles(s).Length);

        float cutRadSq = (wheelRad * 1.055f) * (wheelRad * 1.055f);
        float cutMaxCtrY = minY + wheelRad * 1.94f;
        float cutMaxVertY = minY + wheelRad * 2.18f;
        int removedTris = 0;

        for (int s = 0; s < subCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            List<int> dst = bodySubs[s];
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                Vector3 a = carVerts[i0], b = carVerts[i1], c = carVerts[i2];
                Vector3 ctr = (a + b + c) / 3f;
                int axleIdx = ctr.z > 0f ? 0 : 1;
                float cutInnerX = Mathf.Max(maxAbsX * 0.42f, axleHubX[axleIdx] - axleTireW[axleIdx] * 0.64f);

                bool isOldWheelTri = false;
                if (Mathf.Abs(ctr.x) >= cutInnerX && ctr.y <= cutMaxCtrY)
                {
                    float maxVy = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    if (maxVy <= cutMaxVertY)
                    {
                        float dz = ctr.z - axleZ[axleIdx];
                        float dy = ctr.y - wheelCenterY;
                        if (dz * dz + dy * dy <= cutRadSq)
                        {
                            isOldWheelTri = true;
                        }
                    }
                }

                if (isOldWheelTri)
                {
                    removedTris++;
                }
                else
                {
                    dst.Add(i0);
                    dst.Add(i1);
                    dst.Add(i2);
                }
            }
        }

        if (removedTris < 24) return;

        // Kuzov meshini qayta yig'amiz:
        int totalBodyIdx = 0;
        for (int s = 0; s < subCount; s++) totalBodyIdx += bodySubs[s].Count;
        if (totalBodyIdx < 60) return;

        Dictionary<int, int> remap = new Dictionary<int, int>(totalBodyIdx);
        List<Vector3> outV = new List<Vector3>(totalBodyIdx);
        List<Vector3> outN = hasNorms ? new List<Vector3>(totalBodyIdx) : null;
        List<Vector4> outT = hasTangs ? new List<Vector4>(totalBodyIdx) : null;
        List<Vector2> outUv = hasUv ? new List<Vector2>(totalBodyIdx) : null;
        List<Color32> outC = hasCols ? new List<Color32>(totalBodyIdx) : null;

        List<int>[] remappedSubs = new List<int>[subCount];
        for (int s = 0; s < subCount; s++)
        {
            List<int> srcList = bodySubs[s];
            List<int> dstList = new List<int>(srcList.Count);
            for (int k = 0; k < srcList.Count; k++)
            {
                int oldIdx = srcList[k];
                if (!remap.TryGetValue(oldIdx, out int newIdx))
                {
                    newIdx = outV.Count;
                    remap[oldIdx] = newIdx;
                    outV.Add(carVerts[oldIdx]);
                    if (hasNorms) outN.Add(m2car.MultiplyVector(srcNorms[oldIdx]).normalized);
                    if (hasTangs)
                    {
                        Vector3 wt = m2car.MultiplyVector(new Vector3(srcTangs[oldIdx].x, srcTangs[oldIdx].y, srcTangs[oldIdx].z)).normalized;
                        outT.Add(new Vector4(wt.x, wt.y, wt.z, srcTangs[oldIdx].w));
                    }
                    if (hasUv) outUv.Add(srcUv[oldIdx]);
                    if (hasCols) outC.Add(srcCols[oldIdx]);
                }
                dstList.Add(newIdx);
            }
            remappedSubs[s] = dstList;
        }

        Mesh bodyMesh = new Mesh();
        runtimeSplitMeshes.Add(bodyMesh);
        bodyMesh.name = "SplitCarBody";
        if (outV.Count > 65000) bodyMesh.indexFormat = IndexFormat.UInt32;
        bodyMesh.SetVertices(outV);
        if (hasNorms) bodyMesh.SetNormals(outN);
        if (hasTangs) bodyMesh.SetTangents(outT);
        if (hasUv) bodyMesh.SetUVs(0, outUv);
        if (hasCols) bodyMesh.SetColors(outC);
        bodyMesh.subMeshCount = subCount;
        for (int s = 0; s < subCount; s++) bodyMesh.SetTriangles(remappedSubs[s], s, true);
        bodyMesh.RecalculateBounds();

        GameObject bodyGo = new GameObject("SplitCarBody");
        bodyGo.transform.SetParent(chassisPivot, false);
        bodyGo.transform.localPosition = Vector3.zero;
        bodyGo.transform.localRotation = Quaternion.identity;
        bodyGo.transform.localScale = Vector3.one;
        bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        MeshRenderer bodyMr = bodyGo.AddComponent<MeshRenderer>();
        bodyMr.sharedMaterials = targetMr.sharedMaterials;
        bodyMr.shadowCastingMode = targetMr.shadowCastingMode;
        targetMr.enabled = false;

        // 4. Har 4 g'ildirak o'rniga mukammal aylana 3D taktik harbiy shina + disk + ichki arka qo'yamiz:
        EnsureTacticalWheelMaterials();
        bool heavyRim = isHeavyTruck || wheelRad >= 0.48f;
        for (int bi = 0; bi < 4; bi++)
        {
            int axleIdx = bi < 2 ? 0 : 1;
            bool isLeft = (bi % 2) == 0;
            float signX = isLeft ? -1f : 1f;
            float tireW = axleTireW[axleIdx];
            Vector3 hubLocal = new Vector3(signX * axleHubX[axleIdx], wheelCenterY, axleZ[axleIdx]);

            // Ichki qora arka qoplamasi (g'ildirak burilganda ichidan bo'shliq ko'rinmasligi uchun):
            GameObject wellGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wellGo.name = $"WheelWellLiner_{bi}";
            wellGo.transform.SetParent(chassisPivot, false);
            wellGo.transform.localPosition = new Vector3(signX * (axleHubX[axleIdx] - tireW * 0.44f), wheelCenterY + wheelRad * 0.04f, axleZ[axleIdx]);
            wellGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            wellGo.transform.localScale = new Vector3(wheelRad * 1.88f, 0.04f, wheelRad * 1.88f);
            Destroy(wellGo.GetComponent<Collider>());
            Renderer wellR = wellGo.GetComponent<Renderer>();
            if (wellR != null)
            {
                wellR.sharedMaterial = sharedWheelWellMat;
                wellR.shadowCastingMode = ShadowCastingMode.Off;
            }

            GameObject steerObj = new GameObject($"SingleMeshWheelSteer_{bi}");
            steerObj.transform.SetParent(transform, false);
            steerObj.transform.localPosition = hubLocal;
            steerObj.transform.localRotation = Quaternion.identity;

            GameObject spinObj = new GameObject($"SingleMeshWheelSpin_{bi}");
            spinObj.transform.SetParent(steerObj.transform, false);
            spinObj.transform.localPosition = Vector3.zero;
            spinObj.transform.localRotation = Quaternion.identity;

            BuildProceduralTacticalWheel(spinObj.transform, wheelRad, tireW, isLeft, heavyRim, targetMr.shadowCastingMode);
            wheels.Add(CreateStandardWheelRig(steerObj.transform, spinObj.transform, bi < 2, isLeft, wheelRad));
        }
    }

    private static void EnsureTacticalWheelMaterials()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (sharedTacticalTireMat == null)
        {
            sharedTacticalTireMat = new Material(sh) { name = "TacticalRubberTireMat" };
            Color col = new Color(0.085f, 0.090f, 0.098f);
            sharedTacticalTireMat.color = col;
            if (sharedTacticalTireMat.HasProperty("_BaseColor")) sharedTacticalTireMat.SetColor("_BaseColor", col);
            if (sharedTacticalTireMat.HasProperty("_Metallic")) sharedTacticalTireMat.SetFloat("_Metallic", 0.04f);
            if (sharedTacticalTireMat.HasProperty("_Smoothness")) sharedTacticalTireMat.SetFloat("_Smoothness", 0.22f);
        }
        if (sharedTacticalRimMat == null)
        {
            sharedTacticalRimMat = new Material(sh) { name = "TacticalArmoredRimMat" };
            Color col = new Color(0.22f, 0.24f, 0.27f);
            sharedTacticalRimMat.color = col;
            if (sharedTacticalRimMat.HasProperty("_BaseColor")) sharedTacticalRimMat.SetColor("_BaseColor", col);
            if (sharedTacticalRimMat.HasProperty("_Metallic")) sharedTacticalRimMat.SetFloat("_Metallic", 0.78f);
            if (sharedTacticalRimMat.HasProperty("_Smoothness")) sharedTacticalRimMat.SetFloat("_Smoothness", 0.56f);
        }
        if (sharedTacticalHubMat == null)
        {
            sharedTacticalHubMat = new Material(sh) { name = "TacticalWheelHubBoltsMat" };
            Color col = new Color(0.56f, 0.59f, 0.63f);
            sharedTacticalHubMat.color = col;
            if (sharedTacticalHubMat.HasProperty("_BaseColor")) sharedTacticalHubMat.SetColor("_BaseColor", col);
            if (sharedTacticalHubMat.HasProperty("_Metallic")) sharedTacticalHubMat.SetFloat("_Metallic", 0.88f);
            if (sharedTacticalHubMat.HasProperty("_Smoothness")) sharedTacticalHubMat.SetFloat("_Smoothness", 0.72f);
        }
        if (sharedWheelWellMat == null)
        {
            sharedWheelWellMat = new Material(sh) { name = "TacticalWheelWellMat" };
            Color col = new Color(0.04f, 0.045f, 0.05f);
            sharedWheelWellMat.color = col;
            if (sharedWheelWellMat.HasProperty("_BaseColor")) sharedWheelWellMat.SetColor("_BaseColor", col);
            if (sharedWheelWellMat.HasProperty("_Metallic")) sharedWheelWellMat.SetFloat("_Metallic", 0.10f);
            if (sharedWheelWellMat.HasProperty("_Smoothness")) sharedWheelWellMat.SetFloat("_Smoothness", 0.12f);
        }
    }

    private void BuildProceduralTacticalWheel(Transform spinPivot, float radius, float width, bool isLeft, bool heavyDuty, ShadowCastingMode shadowMode)
    {
        float halfW = width * 0.5f;
        float outSign = isLeft ? -1f : 1f;
        float rimR = radius * (heavyDuty ? 0.56f : 0.62f);

        // 1. Shina rezina + 16 ta bo'rtma protektor tishlari:
        Mesh tireMesh = new Mesh { name = "ProceduralTacticalTire" };
        runtimeSplitMeshes.Add(tireMesh);
        List<Vector3> tv = new List<Vector3>(1024);
        List<Vector3> tn = new List<Vector3>(1024);
        List<int> tt = new List<int>(2048);

        float[] profX =
        {
            -halfW * 0.86f,
            -halfW * 0.96f,
            -halfW * 1.00f,
            -halfW * 0.88f,
            +halfW * 0.88f,
            +halfW * 1.00f,
            +halfW * 0.96f,
            +halfW * 0.86f
        };
        float[] profR =
        {
            rimR * 0.96f,
            Mathf.Lerp(rimR, radius, 0.34f),
            Mathf.Lerp(rimR, radius, 0.74f),
            radius * 0.985f,
            radius * 0.985f,
            Mathf.Lerp(rimR, radius, 0.74f),
            Mathf.Lerp(rimR, radius, 0.34f),
            rimR * 0.96f
        };
        AppendLatheRing(tv, tn, tt, profX, profR, 32);

        // 3D off-road protektor tishlari (aylanishi ko'zga yaqqol tashlanadi):
        int lugCount = heavyDuty ? 16 : 14;
        float lugThickness = Mathf.Clamp(radius * 0.042f, 0.014f, 0.036f);
        float lugChord = (2f * Mathf.PI * radius / lugCount) * 0.46f;
        float lugWidth = width * 0.42f;
        for (int i = 0; i < lugCount; i++)
        {
            float ang = (i / (float)lugCount) * Mathf.PI * 2f;
            float nextAng = ((i + 0.5f) / lugCount) * Mathf.PI * 2f;
            float rLug = radius - lugThickness * 0.35f;

            Vector3 cL = new Vector3(-halfW * 0.44f, Mathf.Cos(ang) * rLug, Mathf.Sin(ang) * rLug);
            Quaternion qL = Quaternion.Euler(ang * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, 12f, 0f);
            AppendOrientedBox(tv, tn, tt, cL, new Vector3(lugWidth, lugThickness, lugChord), qL);

            Vector3 cR = new Vector3(halfW * 0.44f, Mathf.Cos(nextAng) * rLug, Mathf.Sin(nextAng) * rLug);
            Quaternion qR = Quaternion.Euler(nextAng * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, -12f, 0f);
            AppendOrientedBox(tv, tn, tt, cR, new Vector3(lugWidth, lugThickness, lugChord), qR);
        }

        tireMesh.SetVertices(tv);
        tireMesh.SetNormals(tn);
        tireMesh.SetTriangles(tt, 0, true);
        tireMesh.RecalculateBounds();

        GameObject tireGo = new GameObject("TacticalTireMesh");
        tireGo.transform.SetParent(spinPivot, false);
        tireGo.AddComponent<MeshFilter>().sharedMesh = tireMesh;
        MeshRenderer tireMr = tireGo.AddComponent<MeshRenderer>();
        tireMr.sharedMaterial = sharedTacticalTireMat;
        tireMr.shadowCastingMode = shadowMode;

        // 2. Zirhli harbiy po'lat disk (chuqur gardish + 6 ta qalin spitsa + ichki tormoz diski):
        Mesh rimMesh = new Mesh { name = "ProceduralTacticalRim" };
        runtimeSplitMeshes.Add(rimMesh);
        List<Vector3> rv = new List<Vector3>(768);
        List<Vector3> rn = new List<Vector3>(768);
        List<int> rt = new List<int>(1536);

        float outerLipX = outSign * (halfW * 0.86f);
        float innerDiscX = outSign * (halfW * 0.24f);
        float backX = -outSign * (halfW * 0.78f);
        // Har ikki tomon (chap/o'ng) uchun tashqariga qaragan aniq chuqur-gardish (deep-dish) kontur:
        float[] rimX = isLeft
            ? new[] { innerDiscX, innerDiscX, outerLipX, outerLipX, backX, backX }
            : new[] { backX, backX, outerLipX, outerLipX, innerDiscX, innerDiscX };
        float[] rimRadProf = isLeft
            ? new[] { 0.01f, rimR * 0.84f, rimR * 0.84f, rimR * 1.01f, rimR * 0.98f, 0.01f }
            : new[] { 0.01f, rimR * 0.98f, rimR * 1.01f, rimR * 0.84f, rimR * 0.84f, 0.01f };
        AppendLatheRing(rv, rn, rt, rimX, rimRadProf, 24, true);

        // Zirhli qalin spitsa nurlari:
        int spokeCount = heavyDuty ? 6 : 5;
        float spokeLen = rimR * 0.64f;
        float spokeMidR = rimR * 0.54f;
        float spokeThickX = width * 0.19f;
        float spokeThickZ = rimR * (heavyDuty ? 0.22f : 0.15f);
        float spokeCenterX = outSign * (halfW * 0.50f);
        for (int s = 0; s < spokeCount; s++)
        {
            float ang = (s / (float)spokeCount) * Mathf.PI * 2f;
            Vector3 sc = new Vector3(spokeCenterX, Mathf.Cos(ang) * spokeMidR, Mathf.Sin(ang) * spokeMidR);
            Quaternion sq = Quaternion.Euler(ang * Mathf.Rad2Deg, 0f, 0f);
            AppendOrientedBox(rv, rn, rt, sc, new Vector3(spokeThickX, spokeLen, spokeThickZ), sq);
        }

        rimMesh.SetVertices(rv);
        rimMesh.SetNormals(rn);
        rimMesh.SetTriangles(rt, 0, true);
        rimMesh.RecalculateBounds();

        GameObject rimGo = new GameObject("TacticalRimMesh");
        rimGo.transform.SetParent(spinPivot, false);
        rimGo.AddComponent<MeshFilter>().sharedMesh = rimMesh;
        MeshRenderer rimMr = rimGo.AddComponent<MeshRenderer>();
        rimMr.sharedMaterial = sharedTacticalRimMat;
        rimMr.shadowCastingMode = shadowMode;

        // 3. Markaziy stupitsa + 6 ta g'ildirak bolti + 12 ta beadlock murvati (aylanishni aniq ko'rsatadi):
        Mesh hubMesh = new Mesh { name = "ProceduralTacticalHub" };
        runtimeSplitMeshes.Add(hubMesh);
        List<Vector3> hv = new List<Vector3>(512);
        List<Vector3> hn = new List<Vector3>(512);
        List<int> ht = new List<int>(1024);

        float hubCapBaseX = outSign * (halfW * 0.36f);
        float hubCapTipX = outSign * (halfW * 0.80f);
        float[] capX = isLeft
            ? new[] { hubCapTipX, hubCapTipX, hubCapBaseX }
            : new[] { hubCapBaseX, hubCapTipX, hubCapTipX };
        float[] capR = isLeft
            ? new[] { 0.004f, rimR * 0.23f, rimR * 0.27f }
            : new[] { rimR * 0.27f, rimR * 0.23f, 0.004f };
        AppendLatheRing(hv, hn, ht, capX, capR, 14, true);

        // 6 ta markaziy gayka/bolt:
        float lugR = rimR * 0.38f;
        float boltSz = Mathf.Clamp(rimR * 0.095f, 0.016f, 0.044f);
        float boltX = outSign * (halfW * 0.64f);
        for (int b = 0; b < 6; b++)
        {
            float ang = (b / 6f) * Mathf.PI * 2f;
            Vector3 bc = new Vector3(boltX, Mathf.Cos(ang) * lugR, Mathf.Sin(ang) * lugR);
            AppendOrientedBox(hv, hn, ht, bc, new Vector3(boltSz * 1.4f, boltSz, boltSz), Quaternion.Euler(ang * Mathf.Rad2Deg, 0f, 0f));
        }

        // 12 ta tashqi beadlock bolti:
        float beadR = rimR * 0.92f;
        float beadSz = Mathf.Clamp(rimR * 0.068f, 0.012f, 0.032f);
        float beadX = outSign * (halfW * 0.88f);
        for (int b = 0; b < 12; b++)
        {
            float ang = (b / 12f) * Mathf.PI * 2f;
            Vector3 bc = new Vector3(beadX, Mathf.Cos(ang) * beadR, Mathf.Sin(ang) * beadR);
            AppendOrientedBox(hv, hn, ht, bc, new Vector3(beadSz * 1.1f, beadSz, beadSz), Quaternion.Euler(ang * Mathf.Rad2Deg, 0f, 0f));
        }

        hubMesh.SetVertices(hv);
        hubMesh.SetNormals(hn);
        hubMesh.SetTriangles(ht, 0, true);
        hubMesh.RecalculateBounds();

        GameObject hubGo = new GameObject("TacticalHubMesh");
        hubGo.transform.SetParent(spinPivot, false);
        hubGo.AddComponent<MeshFilter>().sharedMesh = hubMesh;
        MeshRenderer hubMr = hubGo.AddComponent<MeshRenderer>();
        hubMr.sharedMaterial = sharedTacticalHubMat;
        hubMr.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void AppendLatheRing(List<Vector3> verts, List<Vector3> norms, List<int> tris, float[] profX, float[] profR, int segs, bool hardProfileEdges = false)
    {
        int pLen = profX.Length;
        int ringStride = segs + 1;

        if (hardProfileEdges)
        {
            for (int k = 0; k < pLen - 1; k++)
            {
                float x0 = profX[k], r0 = profR[k];
                float x1 = profX[k + 1], r1 = profR[k + 1];
                Vector2 n2 = new Vector2(-(r1 - r0), x1 - x0);
                if (n2.sqrMagnitude < 1e-6f) continue;
                n2.Normalize();

                int row0 = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    verts.Add(new Vector3(x0, ca * r0, sa * r0));
                    norms.Add(new Vector3(n2.x, ca * n2.y, sa * n2.y).normalized);
                }
                int row1 = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    verts.Add(new Vector3(x1, ca * r1, sa * r1));
                    norms.Add(new Vector3(n2.x, ca * n2.y, sa * n2.y).normalized);
                }
                for (int i = 0; i < segs; i++)
                {
                    int i00 = row0 + i;
                    int i01 = row0 + i + 1;
                    int i10 = row1 + i;
                    int i11 = row1 + i + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }
            return;
        }

        int baseIdx = verts.Count;
        for (int k = 0; k < pLen; k++)
        {
            float x = profX[k];
            float r = profR[k];
            int kPrev = Mathf.Max(0, k - 1);
            int kNext = Mathf.Min(pLen - 1, k + 1);
            float tx = profX[kNext] - profX[kPrev];
            float tr = profR[kNext] - profR[kPrev];
            Vector2 n2 = new Vector2(-tr, tx);
            if (n2.sqrMagnitude < 1e-6f) n2 = Vector2.up;
            else n2.Normalize();

            for (int i = 0; i <= segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                verts.Add(new Vector3(x, ca * r, sa * r));
                norms.Add(new Vector3(n2.x, ca * n2.y, sa * n2.y).normalized);
            }
        }

        for (int k = 0; k < pLen - 1; k++)
        {
            int row0 = baseIdx + k * ringStride;
            int row1 = baseIdx + (k + 1) * ringStride;
            for (int i = 0; i < segs; i++)
            {
                int i00 = row0 + i;
                int i01 = row0 + i + 1;
                int i10 = row1 + i;
                int i11 = row1 + i + 1;
                tris.Add(i00); tris.Add(i01); tris.Add(i11);
                tris.Add(i00); tris.Add(i11); tris.Add(i10);
            }
        }
    }

    private static void AppendOrientedBox(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 center, Vector3 size, Quaternion rot)
    {
        Vector3 h = size * 0.5f;
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z), new Vector3(h.x, -h.y, h.z), Vector3.right);
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), Vector3.left);
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(-h.x, h.y, -h.z), new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(h.x, h.y, -h.z), Vector3.up);
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), Vector3.down);
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, -h.y, h.z), Vector3.forward);
        AddBoxFace(verts, norms, tris, center, rot,
            new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, -h.y, -h.z), Vector3.back);
    }

    private static void AddBoxFace(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 center, Quaternion rot,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 localNormal)
    {
        int bi = verts.Count;
        Vector3 wn = rot * localNormal;
        verts.Add(center + rot * a);
        verts.Add(center + rot * b);
        verts.Add(center + rot * c);
        verts.Add(center + rot * d);
        norms.Add(wn); norms.Add(wn); norms.Add(wn); norms.Add(wn);
        tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
        tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
    }

    private void ComputeMeasuredAxlesAndTrails()
    {
        float fSum = 0f, rSum = 0f, absXSum = 0f;
        int fCnt = 0, rCnt = 0, xCnt = 0;
        for (int i = 0; i < wheels.Count; i++)
        {
            if (wheels[i].SteerPivot == null) continue;
            Vector3 hubCar = transform.InverseTransformPoint(wheels[i].SteerPivot.position);
            if (wheels[i].IsFront) { fSum += hubCar.z; fCnt++; }
            else { rSum += hubCar.z; rCnt++; }
            if (Mathf.Abs(hubCar.x) > 0.25f)
            {
                absXSum += Mathf.Abs(hubCar.x);
                xCnt++;
            }
        }
        frontAxleLocalZ = fCnt > 0 ? fSum / fCnt : (isHeavyTruck ? 2.15f : 1.38f);
        rearAxleLocalZ = rCnt > 0 ? rSum / rCnt : (isHeavyTruck ? -2.20f : -1.37f);
        measuredWheelbase = Mathf.Clamp(frontAxleLocalZ - rearAxleLocalZ, 2.1f, 5.2f);
        measuredTrackWidth = xCnt > 0
            ? Mathf.Clamp((absXSum / xCnt) * 2f, 1.35f, 3.85f)
            : (isHeavyTruck ? 2.45f : 1.85f);

        tireSkidTrails.Clear();
        if (skidTrailMat == null)
        {
            Shader trSh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            skidTrailMat = new Material(trSh) { color = new Color(0.06f, 0.06f, 0.07f, 0.44f) };
        }

        float minRearZ = float.MaxValue;
        for (int i = 0; i < wheels.Count; i++)
        {
            if (!wheels[i].IsFront && wheels[i].SteerPivot != null)
            {
                float hz = transform.InverseTransformPoint(wheels[i].SteerPivot.position).z;
                minRearZ = Mathf.Min(minRearZ, hz);
            }
        }

        for (int i = 0; i < wheels.Count; i++)
        {
            WheelRig w = wheels[i];
            if (w.IsFront || w.SteerPivot == null) continue;
            Vector3 hubCar = transform.InverseTransformPoint(w.SteerPivot.position);
            if (hubCar.z > minRearZ + 0.55f) continue;

            GameObject trGo = new GameObject($"TireSkidTrail_{i}");
            trGo.transform.SetParent(transform, false);
            trGo.transform.localPosition = new Vector3(hubCar.x, 0.035f, hubCar.z);

            TrailRenderer tr = trGo.AddComponent<TrailRenderer>();
            tr.sharedMaterial = skidTrailMat;
            tr.time = 6.0f;
            tr.minVertexDistance = 0.28f;
            float width = isHeavyTruck ? 0.34f : 0.24f;
            tr.startWidth = width;
            tr.endWidth = width * 0.85f;
            tr.startColor = new Color(0.05f, 0.05f, 0.06f, 0.44f);
            tr.endColor = new Color(0.05f, 0.05f, 0.06f, 0.0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            tireSkidTrails.Add(tr);
        }
    }

    private void BuildCarDriverCockpit()
    {
        if (chassisPivot == null) return;
        driverCockpitRoot = new GameObject("DriverCockpitInterior");
        driverCockpitRoot.transform.SetParent(chassisPivot, false);
        Transform cp = driverCockpitRoot.transform;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material interiorDark = new Material(sh) { color = new Color(0.09f, 0.10f, 0.12f) };
        if (interiorDark.HasProperty("_Smoothness")) interiorDark.SetFloat("_Smoothness", 0.32f);

        Material hoodColorMat = new Material(sh)
        {
            color = isHeavyTruck ? new Color(0.18f, 0.23f, 0.14f) : new Color(0.16f, 0.17f, 0.20f)
        };
        if (hoodColorMat.HasProperty("_Metallic")) hoodColorMat.SetFloat("_Metallic", 0.30f);
        if (hoodColorMat.HasProperty("_Smoothness")) hoodColorMat.SetFloat("_Smoothness", 0.55f);

        Material gaugeMat = new Material(sh) { color = new Color(0.05f, 0.18f, 0.12f) };
        gaugeMat.EnableKeyword("_EMISSION");
        if (gaugeMat.HasProperty("_EmissionColor"))
        {
            gaugeMat.SetColor("_EmissionColor", isHeavyTruck ? new Color(0.95f, 0.58f, 0.14f) * 1.35f : new Color(0.18f, 0.88f, 0.96f) * 1.45f);
        }

        Material glassMat = CreateCockpitClearGlassMat(sh, new Color(0.28f, 0.65f, 0.82f, 0.045f));

        float driverX = isHeavyTruck ? -0.46f : -0.36f;
        float dashY = isHeavyTruck ? 1.82f : 0.86f;
        float dashZ = isHeavyTruck ? 1.82f : 0.78f;
        float cabWidth = isHeavyTruck ? 2.15f : 1.66f;
        float roofY = isHeavyTruck ? 2.68f : 1.40f;
        float roofZ = isHeavyTruck ? 1.46f : 0.28f;
        float wheelTiltDeg = isHeavyTruck ? 38f : 18f;

        // Old kapot (haydovchi pastidan ko'rinib turadi):
        float hoodY = isHeavyTruck ? 1.56f : 0.68f;
        float hoodZ = isHeavyTruck ? 2.86f : 1.66f;
        float hoodLen = isHeavyTruck ? 1.65f : 1.38f;
        MakeCockpitPart(PrimitiveType.Cube, "DriverHood", cp, new Vector3(0f, hoodY, hoodZ), new Vector3(cabWidth * 0.92f, 0.16f, hoodLen), Quaternion.Euler(8f, 0f, 0f), hoodColorMat);

        // Asboblar paneli (Dashboard) va spidometr ekrani:
        MakeCockpitPart(PrimitiveType.Cube, "DashCowl", cp, new Vector3(0f, dashY, dashZ), new Vector3(cabWidth * 0.94f, 0.26f, 0.42f), Quaternion.identity, interiorDark);
        MakeCockpitPart(PrimitiveType.Cube, "InstrumentCluster", cp, new Vector3(driverX, dashY + 0.05f, dashZ - 0.16f), new Vector3(0.42f, 0.13f, 0.04f), Quaternion.Euler(-14f, 0f, 0f), gaugeMat);

        // Old oyna A-ustunlari, tom cheti va shaffof oyna:
        float pillarMidY = (dashY + 0.10f + roofY) * 0.5f;
        float pillarMidZ = (dashZ + 0.18f + roofZ) * 0.5f;
        float dY = roofY - (dashY + 0.10f);
        float dZ = (dashZ + 0.18f) - roofZ;
        float pillarLen = Mathf.Sqrt(dY * dY + dZ * dZ) + 0.04f;
        float slopeDeg = -Mathf.Atan2(dZ, dY) * Mathf.Rad2Deg;
        Quaternion winRot = Quaternion.Euler(slopeDeg, 0f, 0f);
        float halfW = cabWidth * 0.48f;

        MakeCockpitPart(PrimitiveType.Cube, "APillar_L", cp, new Vector3(-halfW, pillarMidY, pillarMidZ), new Vector3(0.055f, pillarLen, 0.065f), winRot, interiorDark);
        MakeCockpitPart(PrimitiveType.Cube, "APillar_R", cp, new Vector3(halfW, pillarMidY, pillarMidZ), new Vector3(0.055f, pillarLen, 0.065f), winRot, interiorDark);
        MakeCockpitPart(PrimitiveType.Cube, "WindshieldHeader", cp, new Vector3(0f, roofY, roofZ), new Vector3(cabWidth, 0.09f, 0.24f), Quaternion.identity, interiorDark);
        MakeCockpitPart(PrimitiveType.Cube, "ClearWindshieldGlass", cp, new Vector3(0f, pillarMidY, pillarMidZ), new Vector3(cabWidth * 0.92f, pillarLen * 0.94f, 0.01f), winRot, glassMat);

        // Rul kolonka va buriladigan 3D Rul (CockpitProps):
        GameObject colObj = new GameObject("SteeringColumnPivot");
        colObj.transform.SetParent(cp, false);
        colObj.transform.localPosition = new Vector3(driverX, dashY + 0.02f, dashZ - 0.30f);
        colObj.transform.localRotation = Quaternion.Euler(wheelTiltDeg, 0f, 0f);

        GameObject wheelPivotObj = new GameObject("SteeringWheelSpinPivot");
        wheelPivotObj.transform.SetParent(colObj.transform, false);
        wheelPivotObj.transform.localPosition = Vector3.zero;
        wheelPivotObj.transform.localRotation = Quaternion.identity;
        steeringWheelPivot = wheelPivotObj.transform;

        GameObject wheelPrefab = isHeavyTruck
            ? RealisticPropHelper.LoadFirstAvailable("CockpitProps/car-steering-wheel", "CockpitProps/racing-steering-wheel")
            : RealisticPropHelper.LoadFirstAvailable("CockpitProps/racing-steering-wheel", "CockpitProps/car-steering-wheel");
        if (wheelPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                steeringWheelPivot,
                "DriverSteeringWheelModel",
                wheelPrefab,
                isHeavyTruck ? 0.46f : 0.34f,
                Vector3.zero,
                0f,
                worldSpace: false,
                groundBottom: false,
                alignLongestHorizontalToZ: false,
                addBoxCollider: false);
            RealisticPropHelper.SetShadowCasting(steeringWheelPivot.gameObject, ShadowCastingMode.Off);
        }
        else
        {
            MakeCockpitPart(PrimitiveType.Cylinder, "FallbackSteeringRim", steeringWheelPivot, Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), Quaternion.Euler(90f, 0f, 0f), interiorDark);
        }

        GameObject seatPrefab = RealisticPropHelper.LoadFirstAvailable("CockpitProps/racing-bucket-seat", "CockpitProps/sci-fi-pilot-seat");
        if (seatPrefab != null && !isHeavyTruck)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                cp, "PassengerSeatModel", seatPrefab, 0.95f,
                new Vector3(0.38f, 0.25f, 0.08f), 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SetShadowCasting(cp.gameObject, ShadowCastingMode.Off);
        }

        driverCockpitRoot.SetActive(false);
    }

    private static void MakeCockpitPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject o = GameObject.CreatePrimitive(type);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = localPos;
        o.transform.localRotation = localRot;
        o.transform.localScale = localScale;
        Destroy(o.GetComponent<Collider>());
        Renderer r = o.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private static Material CreateCockpitClearGlassMat(Shader sh, Color tint)
    {
        Material mat = new Material(sh);
        mat.name = "CarCockpitClearGlass";
        mat.color = tint;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.95f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private void ApplyCarCameraModeState()
    {
        bool cockpitActive = IsDriving && carCameraMode == 1;
        for (int i = 0; i < carExteriorRenderers.Count; i++)
        {
            if (carExteriorRenderers[i] != null)
            {
                carExteriorRenderers[i].enabled = !cockpitActive;
            }
        }
        if (driverCockpitRoot != null)
        {
            driverCockpitRoot.SetActive(cockpitActive);
        }
        if (carLodGroup != null)
        {
            carLodGroup.ForceLOD(IsDriving ? 0 : -1);
        }
        if (mainCam != null)
        {
            if (cockpitActive || (IsDriving && carCameraMode == 2))
            {
                if (!hasSavedCarNearClip)
                {
                    savedCarNearClip = mainCam.nearClipPlane;
                    hasSavedCarNearClip = true;
                }
                mainCam.nearClipPlane = 0.06f;
            }
            else if (hasSavedCarNearClip)
            {
                mainCam.nearClipPlane = savedCarNearClip;
                hasSavedCarNearClip = false;
            }
        }
    }

    private void SetupCombinedTruckWheels(Transform modelRoot)
    {
        Transform[] all = modelRoot.GetComponentsInChildren<Transform>(true);
        Transform wheelGroup = null;
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == modelRoot) continue;
            string n = t.name;
            if (n.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0 &&
                n.IndexOf("spare", StringComparison.OrdinalIgnoreCase) < 0 &&
                t.GetComponentInChildren<MeshFilter>(true) != null)
            {
                wheelGroup = t;
                break;
            }
        }
        if (wheelGroup == null) return;

        MeshFilter[] srcFilters = wheelGroup.GetComponentsInChildren<MeshFilter>(true);
        if (srcFilters == null || srcFilters.Length == 0) return;

        // Orqa g'ildiraklar bogie'si (6x6 URAL-4320 kabi 2 ta orqa o'q bo'lsa o'rtasidan ajratamiz):
        float rearMinZ = float.MaxValue;
        float rearMaxZ = float.MinValue;
        bool hasRearVerts = false;
        for (int f = 0; f < srcFilters.Length; f++)
        {
            MeshFilter mf = srcFilters[f];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Vector3[] verts = mf.sharedMesh.vertices;
            Matrix4x4 m2car = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int v = 0; v < verts.Length; v++)
            {
                float cz = m2car.MultiplyPoint3x4(verts[v]).z;
                if (cz <= 0.25f)
                {
                    if (cz < rearMinZ) rearMinZ = cz;
                    if (cz > rearMaxZ) rearMaxZ = cz;
                    hasRearVerts = true;
                }
            }
        }
        float rearSplitZ = (hasRearVerts && (rearMaxZ - rearMinZ) > 1.35f)
            ? (rearMinZ + rearMaxZ) * 0.5f
            : float.NegativeInfinity;

        Bounds[] bucketBounds = new Bounds[6];
        bool[] bucketHasVerts = new bool[6];

        // 1-o'tish: har bir g'ildirak o'qi markazini (hubLocal) aniq hisoblaymiz:
        for (int f = 0; f < srcFilters.Length; f++)
        {
            MeshFilter mf = srcFilters[f];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Mesh src = mf.sharedMesh;
            Vector3[] verts = src.vertices;
            Matrix4x4 m2car = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] carVerts = new Vector3[verts.Length];
            for (int v = 0; v < verts.Length; v++) carVerts[v] = m2car.MultiplyPoint3x4(verts[v]);

            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = carVerts[tris[t]];
                    Vector3 b = carVerts[tris[t + 1]];
                    Vector3 c = carVerts[tris[t + 2]];
                    Vector3 ctr = (a + b + c) / 3f;
                    int side = ctr.x >= 0f ? 1 : 0;
                    int axle = ctr.z > 0.25f ? 0 : (ctr.z > rearSplitZ ? 1 : 2);
                    int bi = axle * 2 + side;

                    if (!bucketHasVerts[bi])
                    {
                        bucketBounds[bi] = new Bounds(a, Vector3.zero);
                        bucketHasVerts[bi] = true;
                    }
                    else
                    {
                        bucketBounds[bi].Encapsulate(a);
                    }
                    bucketBounds[bi].Encapsulate(b);
                    bucketBounds[bi].Encapsulate(c);
                }
            }
        }

        Transform[] steerPivots = new Transform[6];
        Transform[] spinPivots = new Transform[6];
        Vector3[] hubLocals = new Vector3[6];

        for (int bi = 0; bi < 6; bi++)
        {
            if (!bucketHasVerts[bi]) continue;
            Vector3 hubLocal = bucketBounds[bi].center;
            hubLocals[bi] = hubLocal;
            float rad = Mathf.Clamp(bucketBounds[bi].extents.y, 0.28f, 0.72f);

            GameObject steerObj = new GameObject("TruckWheelSteer_" + bi);
            steerObj.transform.SetParent(transform, false);
            steerObj.transform.localPosition = hubLocal;
            steerObj.transform.localRotation = Quaternion.identity;

            GameObject spinObj = new GameObject("TruckWheelSpin_" + bi);
            spinObj.transform.SetParent(steerObj.transform, false);
            spinObj.transform.localPosition = Vector3.zero;
            spinObj.transform.localRotation = Quaternion.identity;

            steerPivots[bi] = steerObj.transform;
            spinPivots[bi] = spinObj.transform;

            wheels.Add(CreateStandardWheelRig(steerObj.transform, spinObj.transform, bi < 2, (bi % 2) == 0, rad));
        }

        // 2-o'tish: uchburchaklarni 6 ta alohida Mesh qilib spinPivot larga joylaymiz:
        for (int f = 0; f < srcFilters.Length; f++)
        {
            MeshFilter mf = srcFilters[f];
            MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

            Mesh src = mf.sharedMesh;
            Vector3[] srcVerts = src.vertices;
            Vector3[] srcNorms = src.normals;
            Vector4[] srcTangs = src.tangents;
            Vector2[] srcUv = src.uv;
            Color32[] srcCols = src.colors32;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasTangs = srcTangs != null && srcTangs.Length == srcVerts.Length;
            bool hasUv = srcUv != null && srcUv.Length == srcVerts.Length;
            bool hasCols = srcCols != null && srcCols.Length == srcVerts.Length;

            Matrix4x4 m2car = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] carVerts = new Vector3[srcVerts.Length];
            for (int v = 0; v < srcVerts.Length; v++) carVerts[v] = m2car.MultiplyPoint3x4(srcVerts[v]);

            int subCount = src.subMeshCount;
            List<int>[][] bucketSubTris = new List<int>[6][];
            for (int bi = 0; bi < 6; bi++)
            {
                bucketSubTris[bi] = new List<int>[subCount];
                for (int s = 0; s < subCount; s++) bucketSubTris[bi][s] = new List<int>(256);
            }

            for (int s = 0; s < subCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 ctr = (carVerts[i0] + carVerts[i1] + carVerts[i2]) / 3f;
                    int side = ctr.x >= 0f ? 1 : 0;
                    int axle = ctr.z > 0.25f ? 0 : (ctr.z > rearSplitZ ? 1 : 2);
                    int bi = axle * 2 + side;
                    List<int> dst = bucketSubTris[bi][s];
                    dst.Add(i0);
                    dst.Add(i1);
                    dst.Add(i2);
                }
            }

            Material[] srcMats = mr.sharedMaterials;
            bool anySplitBuilt = false;
            for (int bi = 0; bi < 6; bi++)
            {
                if (spinPivots[bi] == null) continue;
                int totalTris = 0;
                for (int s = 0; s < subCount; s++) totalTris += bucketSubTris[bi][s].Count;
                if (totalTris == 0) continue;

                Dictionary<int, int> remap = new Dictionary<int, int>(totalTris);
                List<Vector3> outV = new List<Vector3>(totalTris);
                List<Vector3> outN = hasNorms ? new List<Vector3>(totalTris) : null;
                List<Vector4> outT = hasTangs ? new List<Vector4>(totalTris) : null;
                List<Vector2> outUv = hasUv ? new List<Vector2>(totalTris) : null;
                List<Color32> outC = hasCols ? new List<Color32>(totalTris) : null;
                Vector3 hub = hubLocals[bi];

                List<int>[] remappedSubs = new List<int>[subCount];
                for (int s = 0; s < subCount; s++)
                {
                    List<int> srcList = bucketSubTris[bi][s];
                    List<int> dstList = new List<int>(srcList.Count);
                    for (int k = 0; k < srcList.Count; k++)
                    {
                        int oldIdx = srcList[k];
                        if (!remap.TryGetValue(oldIdx, out int newIdx))
                        {
                            newIdx = outV.Count;
                            remap[oldIdx] = newIdx;
                            outV.Add(carVerts[oldIdx] - hub);
                            if (hasNorms) outN.Add(m2car.MultiplyVector(srcNorms[oldIdx]).normalized);
                            if (hasTangs)
                            {
                                Vector3 wt = m2car.MultiplyVector(new Vector3(srcTangs[oldIdx].x, srcTangs[oldIdx].y, srcTangs[oldIdx].z)).normalized;
                                outT.Add(new Vector4(wt.x, wt.y, wt.z, srcTangs[oldIdx].w));
                            }
                            if (hasUv) outUv.Add(srcUv[oldIdx]);
                            if (hasCols) outC.Add(srcCols[oldIdx]);
                        }
                        dstList.Add(newIdx);
                    }
                    remappedSubs[s] = dstList;
                }

                Mesh wMesh = new Mesh();
                runtimeSplitMeshes.Add(wMesh);
                wMesh.name = $"SplitWheel_{f}_{bi}";
                if (outV.Count > 65000) wMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                wMesh.SetVertices(outV);
                if (hasNorms) wMesh.SetNormals(outN);
                if (hasTangs) wMesh.SetTangents(outT);
                if (hasUv) wMesh.SetUVs(0, outUv);
                if (hasCols) wMesh.SetColors(outC);
                wMesh.subMeshCount = subCount;
                for (int s = 0; s < subCount; s++)
                {
                    wMesh.SetTriangles(remappedSubs[s], s, true);
                }
                wMesh.RecalculateBounds();

                GameObject partGo = new GameObject($"TruckWheelPart_{f}_{bi}");
                partGo.transform.SetParent(spinPivots[bi], false);
                partGo.transform.localPosition = Vector3.zero;
                partGo.transform.localRotation = Quaternion.identity;
                partGo.transform.localScale = Vector3.one;
                MeshFilter pmf = partGo.AddComponent<MeshFilter>();
                pmf.sharedMesh = wMesh;
                MeshRenderer pmr = partGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterials = srcMats;
                pmr.shadowCastingMode = mr.shadowCastingMode;
                anySplitBuilt = true;
            }

            if (anySplitBuilt)
            {
                mr.enabled = false;
            }
        }
    }

    private void CollectBrakeLightMaterials(Transform modelRoot)
    {
        Renderer[] rends = modelRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            bool isRearLamp = RendererMatchesKeyword(r, modelRoot, "rearlight") ||
                              RendererMatchesKeyword(r, modelRoot, "redglass") ||
                              (isHeavyTruck && RendererMatchesKeyword(r, modelRoot, "light") &&
                               !RendererMatchesKeyword(r, modelRoot, "search") &&
                               transform.InverseTransformPoint(r.bounds.center).z < 0f);
            if (!isRearLamp) continue;

            Material[] mats = r.materials;
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null) continue;
                mat.EnableKeyword("_EMISSION");
                brakeMaterials.Add(mat);
            }
        }
    }

    private void ComputeRealLampAnchors(Transform modelRoot)
    {
        Bounds rearLocalB = new Bounds(
            new Vector3(0f, isHeavyTruck ? 0.96f : 0.74f, vehicleLocalBounds.min.z + 0.03f),
            new Vector3(vehicleLocalBounds.size.x * 0.84f, 0.16f, 0.14f));
        Bounds headLocalB = new Bounds(
            new Vector3(0f, isHeavyTruck ? 1.18f : 0.56f, vehicleLocalBounds.max.z - 0.04f),
            new Vector3(vehicleLocalBounds.size.x * 0.82f, 0.16f, 0.16f));

        if (modelRoot != null)
        {
            if (TryGetSubtreeLocalBoundsZFiltered(modelRoot, "redglass", -99f, 0f, out Bounds foundRearGlass) ||
                TryGetSubtreeLocalBoundsZFiltered(modelRoot, "rearlight", -99f, 0f, out foundRearGlass) ||
                TryGetSubtreeLocalBoundsZFiltered(modelRoot, "light", -99f, -1.2f, out foundRearGlass))
            {
                rearLocalB = foundRearGlass;
            }

            if (TryGetSubtreeLocalBoundsZFiltered(modelRoot, "headlight", 0f, 99f, out Bounds foundHead) ||
                TryGetSubtreeLocalBoundsZFiltered(modelRoot, "light", 1.2f, 99f, out foundHead))
            {
                headLocalB = foundHead;
            }
        }

        float lampY = rearLocalB.center.y;
        float rearZ = rearLocalB.min.z - 0.008f;
        float outerX = Mathf.Clamp(rearLocalB.extents.x * 0.86f, 0.54f, 1.04f);
        float innerX = Mathf.Clamp(rearLocalB.extents.x * 0.64f, 0.34f, 0.82f);

        float headX = Mathf.Clamp(headLocalB.extents.x * 0.84f, 0.56f, 1.02f);
        float headY = headLocalB.center.y;
        float headZ = headLocalB.max.z + 0.008f;

        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            rearOuterLampPos[side] = new Vector3(sign * outerX, lampY, rearZ);
            rearInnerLampPos[side] = new Vector3(sign * innerX, lampY, rearZ);
            frontHeadLampPos[side] = new Vector3(sign * headX, headY, headZ);
        }
        lampAnchorsReady = true;
    }

    private void CreateCarLightClusters(Transform modelRoot)
    {
        ComputeRealLampAnchors(modelRoot);

        outerTailMats = new Material[2];
        innerLampMats = new Material[2];
        blinkerMats = new Material[2];
        float lensDia = isHeavyTruck ? 0.095f : 0.098f;

        for (int side = 0; side < 2; side++)
        {
            outerTailMats[side] = CreateLampDisc($"CarOuterBrakeLamp_{side}", rearOuterLampPos[side], lensDia);
            innerLampMats[side] = CreateLampDisc($"CarInnerReverseLamp_{side}", rearInnerLampPos[side], lensDia * 0.92f);
            blinkerMats[side] = CreateLampDisc($"CarFrontBlinkerLamp_{side}", frontHeadLampPos[side] + new Vector3(side == 0 ? -0.05f : 0.05f, -0.03f, 0f), 0.068f);
        }

        UpdateCarLightsVisual(false, false, false, 0, false);
    }

    private bool TryGetSubtreeLocalBoundsZFiltered(Transform root, string keyword, float minZ, float maxZ, out Bounds localBounds)
    {
        Bounds carBounds = default;
        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !RendererMatchesKeyword(r, root, keyword)) continue;

            Vector3[] verts = mf.sharedMesh.vertices;
            Matrix4x4 m2car = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 cp = m2car.MultiplyPoint3x4(verts[v]);
                if (cp.z < minZ || cp.z > maxZ) continue;
                if (!hasAny)
                {
                    carBounds = new Bounds(cp, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    carBounds.Encapsulate(cp);
                }
            }
        }
        localBounds = carBounds;
        return hasAny;
    }

    private Material CreateLampDisc(string name, Vector3 localPos, float diameter)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(sh);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);

        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.SetParent(chassisPivot, false);
        disc.transform.localPosition = localPos;
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = new Vector3(diameter, 0.012f, diameter);
        Destroy(disc.GetComponent<Collider>());
        Renderer r = disc.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return mat;
    }

    private bool TryGetSubtreeLocalBounds(Transform root, string keyword, out Bounds localBounds)
    {
        Bounds wb = default;
        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !RendererMatchesKeyword(r, root, keyword)) continue;
            TronEnvironmentBuilder.EncapsulateTransformedBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref wb, ref hasAny);
        }
        if (!hasAny)
        {
            localBounds = default;
            return false;
        }
        Vector3 c = transform.InverseTransformPoint(wb.center);
        Vector3 min = transform.InverseTransformPoint(wb.min);
        Vector3 max = transform.InverseTransformPoint(wb.max);
        localBounds = new Bounds(c, Vector3.zero);
        localBounds.Encapsulate(min);
        localBounds.Encapsulate(max);
        return true;
    }

    private static void SetLampMaterialState(Material mat, Color baseCol, Color emitCol)
    {
        if (mat == null) return;
        mat.color = baseCol;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emitCol);
        if (mat.HasProperty("_EmissiveFactor")) mat.SetColor("_EmissiveFactor", emitCol);
    }

    private void UpdateCarLightsVisual(bool engineOn, bool brakingNow, bool reversingNow, int turnDir, bool blinkPulseOn)
    {
        Color meshTint = engineOn
            ? (brakingNow ? new Color(1.0f, 0.15f, 0.10f) * 4.5f : new Color(1.0f, 0.90f, 0.90f) * 2.2f)
            : Color.white * 0.4f;
        for (int i = 0; i < brakeMaterials.Count; i++)
        {
            Material m = brakeMaterials[i];
            if (m == null) continue;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", meshTint);
            if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", meshTint);
        }

        if (outerTailMats != null)
        {
            Color baseRed = brakingNow ? new Color(1.0f, 0.12f, 0.06f) : (engineOn ? new Color(0.75f, 0.05f, 0.03f) : new Color(0.28f, 0.03f, 0.02f));
            Color emitRed = brakingNow ? new Color(1.0f, 0.08f, 0.03f) * 8.5f : (engineOn ? new Color(0.95f, 0.05f, 0.02f) * 2.0f : Color.black);
            for (int i = 0; i < outerTailMats.Length; i++)
            {
                SetLampMaterialState(outerTailMats[i], baseRed, emitRed);
            }
        }

        if (innerLampMats != null)
        {
            for (int i = 0; i < innerLampMats.Length; i++)
            {
                bool blinkThisSide = turnDir != 0 && ((turnDir < 0 && i == 0) || (turnDir > 0 && i == 1)) && blinkPulseOn;
                if (reversingNow && !blinkThisSide)
                {
                    SetLampMaterialState(innerLampMats[i], new Color(0.96f, 0.99f, 1.0f), new Color(0.92f, 0.98f, 1.0f) * 7.5f);
                }
                else if (blinkThisSide)
                {
                    SetLampMaterialState(innerLampMats[i], new Color(1.0f, 0.62f, 0.06f), new Color(1.0f, 0.52f, 0.04f) * 7.5f);
                }
                else
                {
                    Color baseCol = brakingNow ? new Color(0.95f, 0.10f, 0.05f) : (engineOn ? new Color(0.55f, 0.05f, 0.03f) : new Color(0.24f, 0.03f, 0.02f));
                    Color emitCol = brakingNow ? new Color(1.0f, 0.08f, 0.03f) * 6.0f : (engineOn ? new Color(0.80f, 0.04f, 0.02f) * 1.4f : Color.black);
                    SetLampMaterialState(innerLampMats[i], baseCol, emitCol);
                }
            }
        }

        if (blinkerMats != null)
        {
            for (int i = 0; i < blinkerMats.Length; i++)
            {
                int side = i % 2;
                bool activeSide = turnDir != 0 && ((turnDir < 0 && side == 0) || (turnDir > 0 && side == 1));
                bool lit = activeSide && blinkPulseOn;
                Color baseCol = lit ? new Color(1.0f, 0.60f, 0.05f) : new Color(0.25f, 0.12f, 0.02f);
                Color emitCol = lit ? new Color(1.0f, 0.52f, 0.04f) * 8.0f : Color.black;
                SetLampMaterialState(blinkerMats[i], baseCol, emitCol);
            }
        }

        if (brakeLights != null)
        {
            float targetInt = brakingNow ? 8.5f : (engineOn ? 1.8f : 0f);
            for (int i = 0; i < brakeLights.Length; i++)
            {
                Light bl = brakeLights[i];
                if (bl == null) continue;
                bl.enabled = targetInt > 0.05f;
                bl.intensity = targetInt;
            }
        }

        if (reverseLights != null)
        {
            float targetRev = reversingNow ? 9.5f : 0f;
            for (int i = 0; i < reverseLights.Length; i++)
            {
                Light rl = reverseLights[i];
                if (rl == null) continue;
                rl.enabled = reversingNow;
                rl.intensity = targetRev;
            }
        }

        if (blinkerLights != null)
        {
            for (int i = 0; i < blinkerLights.Length; i++)
            {
                Light pl = blinkerLights[i];
                if (pl == null) continue;
                bool lit = blinkPulseOn && ((turnDir < 0 && i == 0) || (turnDir > 0 && i == 1));
                pl.enabled = lit;
                pl.intensity = lit ? 5.2f : 0f;
            }
        }
    }

    private bool TryGetPartCenterLocalZ(Transform root, string keyword, out float localZ)
    {
        Bounds b = default;
        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !RendererMatchesKeyword(r, root, keyword)) continue;
            TronEnvironmentBuilder.EncapsulateTransformedBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref b, ref hasAny);
        }
        localZ = hasAny ? transform.InverseTransformPoint(b.center).z : 0f;
        return hasAny;
    }

    private bool TryGetMatchingExactBounds(Transform root, out Bounds b, string k1, string k2, string k3, string excludeKeyword)
    {
        b = default;
        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null) continue;
            if (!string.IsNullOrEmpty(excludeKeyword) && RendererMatchesKeyword(r, root, excludeKeyword)) continue;
            if (!RendererMatchesKeyword(r, root, k1) && !RendererMatchesKeyword(r, root, k2) && !RendererMatchesKeyword(r, root, k3)) continue;
            TronEnvironmentBuilder.EncapsulateTransformedBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref b, ref hasAny);
        }
        return hasAny;
    }

    private static bool RendererMatchesKeyword(Renderer r, Transform root, string keyword)
    {
        Transform cur = r.transform;
        while (cur != null)
        {
            if (cur.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (cur == root) break;
            cur = cur.parent;
        }

        Material[] mats = r.sharedMaterials;
        if (mats != null)
        {
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m != null && m.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool TryComputeModelBounds(GameObject root, out Bounds b)
    {
        return TronEnvironmentBuilder.TryComputeExactBounds(root, out b);
    }

    private static void MakeBox(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localScale = scale;
        Destroy(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial = mat;
    }

    void Update()
    {
        if (IsDriving && ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsLocalDead)
        {
            ExitCar(true);
            return;
        }

        float dt = Time.deltaTime;
        if (carDamageFlashTimer > 0f) carDamageFlashTimer = Mathf.Max(0f, carDamageFlashTimer - dt);
        if (hornCooldown > 0f) hornCooldown = Mathf.Max(0f, hornCooldown - dt);

        if (carDestroyed)
        {
            if (FreeRoamCityMode)
            {
                carRespawnTimer -= dt;
                if (carRespawnTimer <= 0f)
                {
                    RespawnFreshCar();
                }
            }
            return;
        }

        // Mashina tinch holatda 8 soniyadan keyin asta-sekin ta'mirlanadi (to'xtab turganda):
        if (!carDestroyed && currentCarHealth < maxCarHealth && Time.time - lastCarDamageTime > 8.0f && Mathf.Abs(speed) < 1.5f)
        {
            currentCarHealth = Mathf.Min(maxCarHealth, currentCarHealth + 14f * dt);
            UpdateCarDamageVfx();
        }

        // Og'ir shikastlangan (yonayotgan) mashina asta-sekin yonib portlashga yetadi (o'yinchi [E] bilan chiqib ketishi uchun vaqt bor!):
        if (!carDestroyed && Health01 <= 0.24f)
        {
            currentCarHealth = Mathf.Max(0f, currentCarHealth - 9.5f * dt);
            if (IsDriving)
            {
                carBurnWarnTimer -= dt;
                if (carBurnWarnTimer <= 0f && sfxAudio != null)
                {
                    carBurnWarnTimer = 0.55f;
                    AudioClip beep = TacticalAudioBank.GetMissileWarningBeepClip();
                    if (beep != null) { sfxAudio.pitch = 1.08f; sfxAudio.PlayOneShot(beep, 0.34f); }
                }
            }
            if (currentCarHealth <= 0f)
            {
                DetonateCar();
                return;
            }
        }

        bool blocked = ArenaMatchManager.Instance != null &&
                       (ArenaMatchManager.Instance.IsPaused || ArenaMatchManager.Instance.IsLocalDead || ArenaMatchManager.Instance.IsOverlayOpen);
        if (escaped || !IsUnlocked || blocked)
        {
            if (engineAudio != null && engineAudio.isPlaying) engineAudio.Pause();
            if (brakeAudio != null && brakeAudio.isPlaying) brakeAudio.Pause();
            return;
        }

        Keyboard kb = Keyboard.current;
        if (!IsDriving)
        {
            if (playerTransform == null) return;
            float dSq = (playerTransform.position - transform.position).sqrMagnitude;
            isFocused = dSq <= 4.6f * 4.6f;
            if (isFocused && ((kb != null && kb.eKey.wasPressedThisFrame) || GamepadInput.InteractPressed))
            {
                EnterCar();
            }
            return;
        }

        if (AllowExit && kb != null && kb.eKey.wasPressedThisFrame)
        {
            ExitCar(false);
            return;
        }
        if (kb != null && kb.hKey.wasPressedThisFrame && hornCooldown <= 0f)
        {
            PlayCarHorn();
        }
        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            carCameraMode = (carCameraMode + 1) % 3;
            freeLookYawOffset = 0f;
            freeLookPitchOffset = 0f;
            ApplyCarCameraModeState();
        }

        if (engineAudio != null && !engineAudio.isPlaying) engineAudio.UnPause();
        if (brakeAudio != null && !brakeAudio.isPlaying) brakeAudio.UnPause();

        Mouse mouse = Mouse.current;
        if (carWeaponCooldown > 0f) carWeaponCooldown = Mathf.Max(0f, carWeaponCooldown - dt);
        if (carReticleFlashTimer > 0f) carReticleFlashTimer = Mathf.Max(0f, carReticleFlashTimer - dt);
        bool holdingCarFire = mouse != null && mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 md = mouse.delta.ReadValue();
            if (md.sqrMagnitude > 0.04f)
            {
                freeLookYawOffset = Mathf.Clamp(freeLookYawOffset + md.x * 0.085f, -115f, 115f);
                freeLookPitchOffset = Mathf.Clamp(freeLookPitchOffset - md.y * 0.065f, -18f, 24f);
                freeLookIdleTimer = 1.6f;
            }
            else if (holdingCarFire)
            {
                freeLookIdleTimer = 1.6f;
            }
            else if (freeLookIdleTimer > 0f)
            {
                freeLookIdleTimer -= dt;
            }
            else
            {
                freeLookYawOffset = Mathf.MoveTowards(freeLookYawOffset, 0f, dt * 42f);
                freeLookPitchOffset = Mathf.MoveTowards(freeLookPitchOffset, 0f, dt * 32f);
            }
        }

        bool wantForward = (kb != null && kb.wKey.isPressed) || GamepadInput.FireHeld || GamepadInput.Move.y > 0.35f;
        bool wantReverseOrBrake = (kb != null && kb.sKey.isPressed) || GamepadInput.AimHeld || GamepadInput.Move.y < -0.35f;
        isHandbraking = (kb != null && kb.spaceKey.isPressed) || GamepadInput.CrouchHeld;
        float steer = 0f;
        if (kb != null)
        {
            if (kb.dKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed) steer -= 1f;
        }
        steer += GamepadInput.Move.x;
        steer = Mathf.Clamp(steer, -1f, 1f);

        float prevSpeed = speed;
        float preFwdSpeed = Vector3.Dot(worldVelocity, transform.forward);

        // Sportkar (Ferrari F40: 160-211 km/s) va og'ir Kamaz/Ural-4320 (92-117 km/s) uchun haqiqiy orqa-o'q Ackermann burilish va tezlik:
        float maxFwdSpd = isHeavyTruck ? 25.5f : 44.5f;
        float maxNitroSpd = isHeavyTruck ? 32.5f : 58.5f;
        float maxRevSpd = isHeavyTruck ? -9.5f : -14.5f;
        float baseAccel = isHeavyTruck ? 8.8f : 16.5f;
        float turboAccel = isHeavyTruck ? 12.2f : 24.5f;
        float footBrakeDecel = isHeavyTruck ? 26.0f : 44.0f;
        float handBrakeDecel = isHeavyTruck ? 28.0f : 34.0f;
        float coastDrag = isHeavyTruck ? 4.8f : 7.4f;
        float wheelbase = Mathf.Max(2.0f, measuredWheelbase);
        float steerTurnSpeed = isHeavyTruck ? 4.4f : 5.4f;
        float steerReturnSpeed = isHeavyTruck ? 5.8f : 6.8f;
        float maxSteerLock = isHeavyTruck ? 35f : 38f;
        float minHighSpeedSteer = isHeavyTruck ? 5.2f : 6.0f;
        float maxLatAccel = isHeavyTruck ? 11.2f : 14.8f;

        isBraking = false;
        isReversing = false;
        nitroActive = ((kb != null && kb.leftShiftKey.isPressed) || GamepadInput.SprintHeld) && wantForward && !isHandbraking && preFwdSpeed > 1.5f;

        float preAbsSpeed = Mathf.Abs(preFwdSpeed);
        float steerRate = Mathf.Abs(steer) > 0.05f ? steerTurnSpeed : steerReturnSpeed;
        steerInputSmoothed = Mathf.MoveTowards(steerInputSmoothed, steer, dt * steerRate);
        float shapedSteer = Mathf.Sign(steerInputSmoothed) * Mathf.Pow(Mathf.Abs(steerInputSmoothed), 1.08f);

        // Haqiqiy Ackermann fizika: maksimal burchak joriy tezlikdagi shinalar ishqalanishi (a_lat = v^2 * tan(delta) / L) bilan bog'langan!
        // Shu burchak 1:1 nisbatda HAM fizik burilish yoyiga, HAM oldingi g'ildiraklarning vizual burilishiga qo'llanadi:
        float gripMaxSteerDeg = preAbsSpeed > 2.2f
            ? Mathf.Atan(wheelbase * maxLatAccel / (preAbsSpeed * preAbsSpeed)) * Mathf.Rad2Deg
            : maxSteerLock;
        float allowedSteerDeg = Mathf.Clamp(gripMaxSteerDeg, minHighSpeedSteer, maxSteerLock);
        float physicsSteerDeg = shapedSteer * allowedSteerDeg;
        visualWheelSteerDeg = physicsSteerDeg;

        // 1. Orqa g'ildirak o'qiga bog'langan haqiqiy Ackermann aylana-yoy traektoriyasi:
        Vector3 rearAxleWorld = transform.position + transform.forward * rearAxleLocalZ;
        float forwardSpeed = Vector3.Dot(worldVelocity, transform.forward);
        float lateralSpeed = Vector3.Dot(worldVelocity, transform.right);

        if (isHandbraking)
        {
            isBraking = true;
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, handBrakeDecel * dt);
        }
        else if (wantReverseOrBrake)
        {
            if (forwardSpeed > 0.6f)
            {
                isBraking = true;
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, footBrakeDecel * dt);
            }
            else
            {
                isReversing = true;
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, maxRevSpd, (isHeavyTruck ? 8.2f : 16.5f) * dt);
            }
        }
        else if (wantForward)
        {
            if (forwardSpeed < -0.6f)
            {
                isBraking = true;
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, footBrakeDecel * dt);
            }
            else
            {
                float maxSpd = nitroActive ? maxNitroSpd : maxFwdSpd;
                float speedFrac = Mathf.Clamp01(forwardSpeed / maxSpd);
                float torqueCurve = Mathf.Lerp(isHeavyTruck ? 1.32f : 1.42f, 0.55f, speedFrac);
                float accel = (nitroActive ? turboAccel : baseAccel) * torqueCurve;
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, maxSpd, accel * dt);
            }
        }
        else
        {
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, coastDrag * dt);
        }

        float deltaYawDeg = 0f;
        bool driftingTurn = isHandbraking && Mathf.Abs(forwardSpeed) > 4.0f && Mathf.Abs(physicsSteerDeg) > 1.5f;
        if (Mathf.Abs(forwardSpeed) > 0.04f && Mathf.Abs(physicsSteerDeg) > 0.04f)
        {
            float steerRad = physicsSteerDeg * Mathf.Deg2Rad;
            float kappa = Mathf.Tan(steerRad) / wheelbase;
            float yawRadPerSec = forwardSpeed * kappa * (driftingTurn ? 1.24f : 1.0f);
            deltaYawDeg = yawRadPerSec * Mathf.Rad2Deg * dt;
            if (driftingTurn)
            {
                lateralSpeed = Mathf.Clamp(lateralSpeed - Mathf.Sign(physicsSteerDeg) * Mathf.Abs(forwardSpeed) * 0.42f * dt, -7.5f, 7.5f);
            }
        }

        // Burilishda shinalarning real lateral ishqalanishi va sirpanish qarshiligi:
        float absSpeed = Mathf.Abs(forwardSpeed);
        float normalGrip = Mathf.Lerp(isHeavyTruck ? 11.0f : 14.0f, isHeavyTruck ? 7.0f : 9.0f, Mathf.Clamp01(absSpeed / maxFwdSpd));
        float lateralGrip = isHandbraking ? 2.4f : normalGrip;
        lateralSpeed = Mathf.Lerp(lateralSpeed, 0f, dt * lateralGrip);
        if (Mathf.Abs(lateralSpeed) > 1.2f)
        {
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, Mathf.Abs(lateralSpeed) * (isHandbraking ? 0.34f : 0.12f) * dt);
        }

        Quaternion midRot = Quaternion.Euler(0f, deltaYawDeg * 0.5f, 0f) * transform.rotation;
        Quaternion newRot = Quaternion.Euler(0f, deltaYawDeg, 0f) * transform.rotation;
        Vector3 rearAxleNext = rearAxleWorld + (midRot * Vector3.forward) * (forwardSpeed * dt) + (midRot * Vector3.right) * (lateralSpeed * dt);
        Vector3 nextPos = rearAxleNext - (newRot * Vector3.forward) * rearAxleLocalZ;

        worldVelocity = (newRot * Vector3.forward) * forwardSpeed + (newRot * Vector3.right) * lateralSpeed;
        worldVelocity.y = 0f;
        speed = forwardSpeed;
        currentLateralSpeed = lateralSpeed;

        if (FreeRoamCityMode)
        {
            if (nextPos.x < FreeRoamBounds.xMin || nextPos.x > FreeRoamBounds.xMax)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, FreeRoamBounds.xMin, FreeRoamBounds.xMax);
                worldVelocity.x = 0f;
                speed = Vector3.Dot(worldVelocity, newRot * Vector3.forward);
            }
            if (nextPos.z < FreeRoamBounds.yMin || nextPos.z > FreeRoamBounds.yMax)
            {
                nextPos.z = Mathf.Clamp(nextPos.z, FreeRoamBounds.yMin, FreeRoamBounds.yMax);
                worldVelocity.z = 0f;
                speed = Vector3.Dot(worldVelocity, newRot * Vector3.forward);
            }
            transform.rotation = newRot;
            nextPos = ResolveCityObstacleCollision(nextPos);
        }
        else
        {
            transform.rotation = newRot;
            CrushAndLaunchEntitiesInPath(nextPos);
            if (nextPos.z < 356f)
            {
                nextPos.z = 356f;
                if (worldVelocity.z < 0f) worldVelocity.z = 0f;
            }
            float maxHalfX = nextPos.z > 492f ? 4.8f : 24f;
            if (Mathf.Abs(nextPos.x) > maxHalfX)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -maxHalfX, maxHalfX);
                worldVelocity.x = 0f;
                speed = Vector3.Dot(worldVelocity, newRot * Vector3.forward);
            }
        }
        transform.position = nextPos;

        if (playerTransform != null)
        {
            playerTransform.position = transform.position + Vector3.up * 0.5f;
        }
        if (playerCamRig != null && playerCamRig.fpsHandsRoot != null && playerCamRig.fpsHandsRoot.activeSelf)
        {
            playerCamRig.fpsHandsRoot.SetActive(false);
        }

        // Burilish povrot chiroqlari (A / D) miltillashi va rele tovushi:
        blinkerDir = steer > 0.1f ? 1 : (steer < -0.1f ? -1 : 0);
        bool blinkPulseOn = false;
        if (blinkerDir != 0)
        {
            blinkerTimer = (blinkerTimer + dt * 2.2f) % 1f;
            blinkPulseOn = blinkerTimer < 0.55f;
            if (blinkPulseOn != wasBlinkerOn && sfxAudio != null)
            {
                AudioClip clickClip = TacticalAudioBank.GetCarBlinkerClickClip();
                if (clickClip != null) sfxAudio.PlayOneShot(clickClip, blinkPulseOn ? 0.36f : 0.22f);
            }
            wasBlinkerOn = blinkPulseOn;
        }
        else
        {
            blinkerTimer = 0f;
            wasBlinkerOn = false;
        }

        UpdateWheelsVisual(dt, visualWheelSteerDeg);
        UpdateSuspensionVisual(dt, prevSpeed, wantForward);
        UpdateCarLightsVisual(true, isBraking, isReversing, blinkerDir, blinkPulseOn);
        UpdateEngineAndBrakeAudio(dt, absSpeed, wantForward);

        bool emitSkid = (isHandbraking && absSpeed > 3.5f) || (isBraking && absSpeed > 12f) || (Mathf.Abs(steerInputSmoothed) > 0.55f && absSpeed > (isHeavyTruck ? 12f : 17f));
        for (int ti = 0; ti < tireSkidTrails.Count; ti++)
        {
            if (tireSkidTrails[ti] != null) tireSkidTrails[ti].emitting = emitSkid;
        }

        if (mainCam != null)
        {
            float speedFovRatio = Mathf.Clamp01(absSpeed / (isHeavyTruck ? 30f : 54f));
            if (carCameraMode == 1)
            {
                Vector3 driverEyeLocal = isHeavyTruck ? new Vector3(-0.46f, 2.24f, 1.38f) : new Vector3(-0.36f, 1.18f, 0.25f);
                mainCam.transform.position = chassisPivot != null ? chassisPivot.TransformPoint(driverEyeLocal) : transform.TransformPoint(driverEyeLocal);
                float lookYaw = transform.eulerAngles.y + freeLookYawOffset + steerInputSmoothed * 6.5f;
                Quaternion lookRot = Quaternion.Euler(freeLookPitchOffset, lookYaw, -bodyRollDeg * 0.35f);
                mainCam.transform.rotation = lookRot;
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, 74f + speedFovRatio * 7f + (nitroActive ? 3.5f : 0f), dt * 8f);
            }
            else if (carCameraMode == 2)
            {
                Vector3 hoodEyeLocal = isHeavyTruck ? new Vector3(0f, 2.68f, 1.75f) : new Vector3(0f, 1.44f, 0.85f);
                mainCam.transform.position = chassisPivot != null ? chassisPivot.TransformPoint(hoodEyeLocal) : transform.TransformPoint(hoodEyeLocal);
                float lookYaw = transform.eulerAngles.y + freeLookYawOffset + steerInputSmoothed * 7.5f;
                mainCam.transform.rotation = Quaternion.Euler(freeLookPitchOffset + 2.5f, lookYaw, -bodyRollDeg * 0.25f);
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, 72f + speedFovRatio * 9f + (nitroActive ? 4f : 0f), dt * 8f);
            }
            else
            {
                float slipYaw = absSpeed > 3.5f
                    ? Mathf.Clamp(Mathf.Atan2(currentLateralSpeed, Mathf.Max(3f, absSpeed)) * Mathf.Rad2Deg * 0.45f, -18f, 18f)
                    : 0f;
                float targetCamYaw = transform.eulerAngles.y + slipYaw + freeLookYawOffset;
                cameraYawDeg = Mathf.LerpAngle(cameraYawDeg, targetCamYaw, dt * (isHeavyTruck ? 6.8f : 7.6f));
                Vector3 camFollowFwd = Quaternion.Euler(0f, cameraYawDeg, 0f) * Vector3.forward;

                float baseDist = isHeavyTruck ? 8.9f : 5.65f;
                float followDist = Mathf.Lerp(baseDist, baseDist + 1.25f, speedFovRatio) + (isReversing ? 0.85f : 0f) + (nitroActive ? 0.45f : 0f);
                float camHeight = isHeavyTruck ? 4.75f : 2.60f;

                Vector3 desiredCam = transform.position
                    - camFollowFwd * followDist
                    + Vector3.up * (isReversing ? camHeight + 0.35f : camHeight);
                desiredCam.y = Mathf.Min(desiredCam.y, transform.position.y + (isHeavyTruck ? 6.2f : 4.5f));
                if (!FreeRoamCityMode && desiredCam.z > 492f)
                {
                    desiredCam.x = Mathf.Clamp(desiredCam.x, -5.0f, 5.0f);
                }

                // 3-shaxs kamerasi bino devorlari ichiga kirib qolmasligi uchun to'siq raycasti:
                Vector3 camOrbitOrigin = transform.position + Vector3.up * (isHeavyTruck ? 2.15f : 1.35f);
                Vector3 camVec = desiredCam - camOrbitOrigin;
                float camLen = camVec.magnitude;
                if (camLen > 0.6f)
                {
                    int cHits = Physics.RaycastNonAlloc(camOrbitOrigin, camVec / camLen, carAimBuf, camLen, ~0, QueryTriggerInteraction.Ignore);
                    float closestDist = camLen;
                    for (int h = 0; h < cHits; h++)
                    {
                        Collider col = carAimBuf[h].collider;
                        if (col == null || col == carCollider || col == cabinCollider || col.transform.IsChildOf(transform)) continue;
                        if (playerTransform != null && (col.transform == playerTransform || col.transform.IsChildOf(playerTransform))) continue;
                        if (col.GetComponentInParent<ArenaBotAgent>() != null || col.GetComponentInParent<LabMonsterAgent>() != null) continue;
                        if (carAimBuf[h].distance > 1.6f && carAimBuf[h].distance < closestDist)
                        {
                            closestDist = carAimBuf[h].distance - 0.35f;
                        }
                    }
                    desiredCam = camOrbitOrigin + (camVec / camLen) * Mathf.Max(2.2f, closestDist);
                }

                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desiredCam, dt * 11.5f);

                float lookHeight = isHeavyTruck ? 2.05f : 1.15f;
                float lookAhead = isHeavyTruck ? (isReversing ? 4.0f : 16.5f) : (isReversing ? 3.5f : 15.5f);
                Vector3 lookDirHoriz = Quaternion.Euler(0f, transform.eulerAngles.y + freeLookYawOffset, 0f) * Vector3.forward;
                Vector3 desiredLookTarget = transform.position
                    + Vector3.up * lookHeight
                    + lookDirHoriz * lookAhead
                    + transform.right * (steerInputSmoothed * (isHeavyTruck ? 2.4f : 1.8f))
                    + Vector3.up * (-freeLookPitchOffset * 0.28f);
                camLookAheadSmoothed = camLookAheadSmoothed == Vector3.zero
                    ? desiredLookTarget
                    : Vector3.Lerp(camLookAheadSmoothed, desiredLookTarget, dt * 11.5f);
                mainCam.transform.rotation = Quaternion.Slerp(
                    mainCam.transform.rotation,
                    Quaternion.LookRotation(camLookAheadSmoothed - mainCam.transform.position),
                    dt * 11.0f);
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, (isHeavyTruck ? 66f : 66f) + speedFovRatio * 12f + (nitroActive ? 4.5f : 0f), dt * 6f);
            }
            UpdateCarManualShooting(holdingCarFire);
        }

        if (!FreeRoamCityMode && transform.position.z >= 562f)
        {
            escaped = true;
            if (engineAudio != null) engineAudio.Stop();
            if (brakeAudio != null) brakeAudio.Stop();
        AlliedSquadMember.DismountCarSquad(transform.position, transform.forward);
            onEscaped?.Invoke();
        }
    }

    private void CrushAndLaunchEntitiesInPath(Vector3 candidatePos)
    {
        if (carCollider == null || worldVelocity.sqrMagnitude < 2.25f) return;

        Vector3 center = candidatePos + Vector3.up * Mathf.Max(0.92f, carCollider.center.y);
        Vector3 halfExt = new Vector3(carCollider.size.x * 0.52f, carCollider.size.y * 0.48f, carCollider.size.z * 0.52f);
        int count = Physics.OverlapBoxNonAlloc(center, halfExt, obstacleOverlapBuf, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        if (count <= 0) return;

        ramHitDedup.Clear();
        bool crushedAny = false;
        for (int i = 0; i < count; i++)
        {
            Collider other = obstacleOverlapBuf[i];
            if (other == null || other == carCollider || other == cabinCollider || other.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (other.transform == playerTransform || other.transform.IsChildOf(playerTransform))) continue;

            LabMonsterAgent monster = other.GetComponentInParent<LabMonsterAgent>();
            if (monster != null && !monster.IsDead && ramHitDedup.Add(monster))
            {
                monster.ApplyVehicleImpact(candidatePos, worldVelocity, isHeavyTruck);
                crushedAny = true;
                continue;
            }

            ArenaBotAgent bot = other.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead && ramHitDedup.Add(bot))
            {
                bot.ApplyVehicleImpact(candidatePos, worldVelocity, isHeavyTruck);
                crushedAny = true;
            }
        }

        if (crushedAny)
        {
            if (sfxAudio != null)
            {
                AudioClip thud = TacticalAudioBank.GetBodyFallClip();
                if (thud != null)
                {
                    sfxAudio.pitch = UnityEngine.Random.Range(0.86f, 1.04f);
                    sfxAudio.PlayOneShot(thud, 1.0f);
                }
                AudioClip crunch = TacticalAudioBank.GetLandImpactClip();
                if (crunch != null)
                {
                    sfxAudio.pitch = UnityEngine.Random.Range(0.75f, 0.92f);
                    sfxAudio.PlayOneShot(crunch, 0.92f);
                }
            }
            bodyPitchDeg = Mathf.Clamp(bodyPitchDeg - 1.5f, -4.5f, 4.5f);
            worldVelocity *= isHeavyTruck ? 0.97f : 0.92f;
            speed = Vector3.Dot(worldVelocity, transform.forward);
        }
    }

    private Vector3 ResolveCityObstacleCollision(Vector3 candidatePos)
    {
        if (carCollider == null) return candidatePos;

        CrushAndLaunchEntitiesInPath(candidatePos);

        Vector3 center = candidatePos + Vector3.up * Mathf.Max(0.92f, carCollider.center.y);
        Vector3 halfExt = new Vector3(carCollider.size.x * 0.48f, carCollider.size.y * 0.42f, carCollider.size.z * 0.48f);
        int count = Physics.OverlapBoxNonAlloc(center, halfExt, obstacleOverlapBuf, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = obstacleOverlapBuf[i];
            if (other == null || other == carCollider || other == cabinCollider || other.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (other.transform == playerTransform || other.transform.IsChildOf(playerTransform))) continue;
            if (other.GetComponentInParent<LabMonsterAgent>() != null || other.GetComponentInParent<ArenaBotAgent>() != null) continue;
            if (other.bounds.max.y < transform.position.y + 0.25f) continue;

            if (Physics.ComputePenetration(
                    carCollider, candidatePos, transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 dir, out float dist))
            {
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    dir.Normalize();
                    candidatePos += dir * (dist + 0.02f);
                    float intoWall = Vector3.Dot(worldVelocity, dir);
                    if (intoWall < 0f)
                    {
                        if (intoWall < -4.5f && Time.time >= nextWallImpactSfxTime && sfxAudio != null)
                        {
                            nextWallImpactSfxTime = Time.time + 0.28f;
                            AudioClip crash = TacticalAudioBank.GetLandImpactClip();
                            if (crash != null)
                            {
                                float vol = Mathf.Clamp01(Mathf.Abs(intoWall) / 22f) * 0.95f;
                                sfxAudio.pitch = UnityEngine.Random.Range(0.72f, 0.90f);
                                sfxAudio.PlayOneShot(crash, Mathf.Max(0.35f, vol));
                            }
                            if (intoWall < -14f)
                            {
                                float crashDmg = (Mathf.Abs(intoWall) - 13f) * (isHeavyTruck ? 1.8f : 2.6f);
                                Vector3 sparkPos = candidatePos + Vector3.up * 0.9f - dir * (carCollider.size.z * 0.4f);
                                TakeDamage(crashDmg, sparkPos, dir);
                            }
                        }
                        worldVelocity -= dir * (intoWall * 1.15f);
                        speed = Vector3.Dot(worldVelocity, transform.forward);
                    }
                }
            }
        }
        return candidatePos;
    }

    private void UpdateWheelsVisual(float dt, float wheelSteerDeg)
    {
        float spinFactor = isHandbraking ? 0.10f : (isBraking ? 0.45f : 1.0f);
        float L = Mathf.Max(2.0f, measuredWheelbase);
        float halfW = Mathf.Max(0.65f, measuredTrackWidth * 0.5f);
        float absSteerRad = Mathf.Abs(wheelSteerDeg) * Mathf.Deg2Rad;
        bool isTurning = absSteerRad > 0.004f;
        float turnRadius = isTurning ? L / Mathf.Tan(absSteerRad) : 10000f;
        float steerSign = Mathf.Sign(wheelSteerDeg);

        float innerFrontDeg = wheelSteerDeg;
        float outerFrontDeg = wheelSteerDeg;
        if (isTurning)
        {
            innerFrontDeg = steerSign * Mathf.Atan(L / Mathf.Max(0.45f, turnRadius - halfW)) * Mathf.Rad2Deg;
            outerFrontDeg = steerSign * Mathf.Atan(L / (turnRadius + halfW)) * Mathf.Rad2Deg;
        }

        for (int i = 0; i < wheels.Count; i++)
        {
            WheelRig w = wheels[i];
            bool isInnerWheel = (wheelSteerDeg < 0f && w.IsLeft) || (wheelSteerDeg > 0f && !w.IsLeft);
            float wheelAckermannDeg = w.IsFront ? (isInnerWheel ? innerFrontDeg : outerFrontDeg) : 0f;

            // Differensial aylanish tezligi: burilishda tashqi g'ildirak ichkisidan tezroq aylanadi (nol sirpanish!):
            float diffScale = 1f;
            if (isTurning)
            {
                float sideR = isInnerWheel ? Mathf.Max(0.45f, turnRadius - halfW) : (turnRadius + halfW);
                float wheelPathR = w.IsFront ? Mathf.Sqrt(sideR * sideR + L * L) : sideR;
                diffScale = Mathf.Clamp(wheelPathR / Mathf.Max(0.5f, turnRadius), 0.45f, 1.65f);
            }

            float r = Mathf.Max(0.22f, w.Radius);
            w.SpinDeg = (w.SpinDeg + ((speed * spinFactor * diffScale * dt) / r) * Mathf.Rad2Deg) % 360f;
            if (w.SpinDeg < 0f) w.SpinDeg += 360f;

            if (w.CombinedSteerAndSpin && w.SpinPivot != null)
            {
                Quaternion steerQ = w.IsFront ? Quaternion.AngleAxis(wheelAckermannDeg, w.SteerAxisLocal) : Quaternion.identity;
                Quaternion spinQ = Quaternion.AngleAxis(w.SpinDeg, w.SpinAxisLocal);
                w.SpinPivot.localRotation = w.BaseSpinLocalRot * steerQ * spinQ;
            }
            else
            {
                if (w.IsFront && w.SteerPivot != null)
                {
                    w.SteerPivot.localRotation = w.BaseSteerLocalRot * Quaternion.AngleAxis(wheelAckermannDeg, w.SteerAxisLocal);
                }
                if (w.SpinPivot != null)
                {
                    w.SpinPivot.localRotation = w.BaseSpinLocalRot * Quaternion.AngleAxis(w.SpinDeg, w.SpinAxisLocal);
                }
            }
            wheels[i] = w;
        }
        if (steeringWheelPivot != null)
        {
            steeringWheelPivot.localRotation = Quaternion.Euler(0f, 0f, -wheelSteerDeg * 7.5f);
        }
    }

    private void UpdateSuspensionVisual(float dt, float prevSpeed, bool wantForward)
    {
        if (chassisPivot == null) return;

        float accelG = (speed - prevSpeed) / Mathf.Max(0.001f, dt);
        float targetPitch = Mathf.Clamp(-accelG * 0.10f, -3.2f, 4.2f);
        if (isBraking && Mathf.Abs(speed) > 1.2f)
        {
            targetPitch = Mathf.Max(targetPitch, 2.8f);
        }
        else if (wantForward && nitroActive)
        {
            targetPitch = Mathf.Min(targetPitch, -2.5f);
        }

        float speedFactor = Mathf.Clamp01(Mathf.Abs(speed) / (isHeavyTruck ? 20f : 30f));
        float latRoll = Mathf.Clamp(-currentLateralSpeed * (isHeavyTruck ? 0.28f : 0.36f), -3.2f, 3.2f);
        float targetRoll = Mathf.Clamp(steerInputSmoothed * speedFactor * (isHeavyTruck ? 4.4f : 3.2f) + latRoll, -6.5f, 6.5f);

        bodyPitchDeg = Mathf.Lerp(bodyPitchDeg, targetPitch, dt * 8.5f);
        bodyRollDeg = Mathf.Lerp(bodyRollDeg, targetRoll, dt * 7.5f);

        idleVibrationTime += dt * (28f + engineRpm01 * 36f);
        float idleShake = Mathf.Sin(idleVibrationTime) * Mathf.Lerp(0.0032f, 0.0012f, Mathf.Clamp01(Mathf.Abs(speed) / 10f));
        chassisPivot.localPosition = new Vector3(0f, idleShake, 0f);
        chassisPivot.localRotation = Quaternion.Euler(bodyPitchDeg, 0f, bodyRollDeg);
    }

    private void UpdateEngineAndBrakeAudio(float dt, float absSpeed, bool wantForward)
    {
        float maxTopSpd = isHeavyTruck ? 32.5f : 58.5f;
        float speedNorm = Mathf.Clamp01(absSpeed / maxTopSpd);

        if (speed < -0.35f)
        {
            currentGear = -1;
        }
        else if (absSpeed < 0.45f && !wantForward)
        {
            currentGear = 0;
        }
        else
        {
            if (speedNorm < 0.18f) currentGear = 1;
            else if (speedNorm < 0.36f) currentGear = 2;
            else if (speedNorm < 0.56f) currentGear = 3;
            else if (speedNorm < 0.78f) currentGear = 4;
            else currentGear = 5;
        }

        float gearMinN = 0f;
        float gearMaxN = 0.20f;
        if (currentGear == -1) { gearMinN = 0f; gearMaxN = 0.30f; }
        else if (currentGear == 1) { gearMinN = 0f; gearMaxN = 0.20f; }
        else if (currentGear == 2) { gearMinN = 0.14f; gearMaxN = 0.38f; }
        else if (currentGear == 3) { gearMinN = 0.31f; gearMaxN = 0.58f; }
        else if (currentGear == 4) { gearMinN = 0.50f; gearMaxN = 0.80f; }
        else if (currentGear == 5) { gearMinN = 0.70f; gearMaxN = 1.00f; }

        float gearFrac = Mathf.Clamp01((speedNorm - gearMinN) / Mathf.Max(0.05f, gearMaxN - gearMinN));
        float targetRpm = 0.14f + gearFrac * 0.74f + (wantForward ? 0.12f : 0f) + (nitroActive ? 0.12f : 0f);
        if (currentGear == 0) targetRpm = 0.14f;
        targetRpm = Mathf.Clamp01(targetRpm);
        engineRpm01 = Mathf.MoveTowards(engineRpm01, targetRpm, dt * (wantForward ? 2.6f : 1.7f));

        if (engineAudio != null && engineAudio.clip != null)
        {
            if (!engineAudio.isPlaying) engineAudio.Play();
            float minPitch = isHeavyTruck ? 0.64f : 0.56f;
            float maxPitch = isHeavyTruck ? (nitroActive ? 1.38f : 1.18f) : (nitroActive ? 2.15f : 1.92f);
            engineAudio.pitch = Mathf.Lerp(minPitch, maxPitch, engineRpm01);
            float targetVol = Mathf.Lerp(isHeavyTruck ? 0.36f : 0.24f, isHeavyTruck ? 0.68f : 0.58f, engineRpm01) + (wantForward ? 0.06f : 0f);
            engineAudio.volume = Mathf.MoveTowards(engineAudio.volume, targetVol, dt * 1.8f);
        }

        if (brakeAudio != null && brakeAudio.clip != null)
        {
            bool drifting = Mathf.Abs(currentLateralSpeed) > 4.0f && absSpeed > 5.0f;
            float targetBrakeVol = (isBraking && absSpeed > 3.2f) || drifting
                ? Mathf.Clamp01((absSpeed - 3.2f) / 24f) * (isHandbraking || drifting ? 0.44f : 0.30f)
                : 0f;
            if (targetBrakeVol > 0.01f && !brakeAudio.isPlaying) brakeAudio.Play();
            brakeAudio.volume = Mathf.MoveTowards(brakeAudio.volume, targetBrakeVol, dt * 4.5f);
            brakeAudio.pitch = Mathf.Lerp(0.86f, 1.18f, speedNorm);
            if (brakeAudio.volume <= 0.005f && brakeAudio.isPlaying && targetBrakeVol <= 0f)
            {
                brakeAudio.Stop();
            }
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (carDestroyed || amount <= 0f) return;
        float scaled = amount * (isHeavyTruck ? 0.72f : 0.92f);
        currentCarHealth = Mathf.Max(0f, currentCarHealth - scaled);
        lastCarDamageTime = Time.time;
        carDamageFlashTimer = Mathf.Max(carDamageFlashTimer, Mathf.Clamp(scaled * 0.025f, 0.14f, 0.45f));

        TacticalVfxBank.SpawnBulletImpact(hitPoint, hitNormal.sqrMagnitude > 0.01f ? hitNormal : Vector3.up, isMetal: true, scale: 0.9f);
        if (IsDriving)
        {
            PlayerCameraRig.AddCameraShake(Mathf.Clamp(scaled * 0.008f, 0.04f, 0.35f));
            if (sfxAudio != null && scaled >= 16f)
            {
                AudioClip hitClip = TacticalAudioBank.GetLandImpactClip();
                if (hitClip != null) { sfxAudio.pitch = UnityEngine.Random.Range(0.88f, 1.10f); sfxAudio.PlayOneShot(hitClip, 0.45f); }
            }
        }

        UpdateCarDamageVfx();
        if (currentCarHealth <= 0f)
        {
            DetonateCar();
        }
    }

    private void UpdateCarDamageVfx()
    {
        float hp01 = Health01;
        int wantTier = carDestroyed ? 0 : (hp01 <= 0.30f ? 2 : (hp01 <= 0.65f ? 1 : 0));
        if (wantTier == carDamageVfxTier) return;
        carDamageVfxTier = wantTier;

        if (wantTier == 0)
        {
            ClearCarDamageVfx();
            return;
        }

        Transform attach = chassisPivot != null ? chassisPivot : transform;
        Vector3 hoodLocal = new Vector3(0f, vehicleLocalBounds.size.y * 0.56f, vehicleLocalBounds.max.z * 0.68f);

        if (wantTier >= 1 && carHoodSmokeObj == null)
        {
            carHoodSmokeObj = TacticalVfxBank.SpawnTimedExplosionFire(attach.TransformPoint(hoodLocal), isHeavyTruck ? 0.72f : 0.52f, burnSeconds: 999f, snapToGround: false, attachTo: attach);
            if (carHoodSmokeObj != null)
            {
                carHoodSmokeObj.name = "CarHoodDamageSmoke";
                carHoodSmokeObj.transform.localPosition = hoodLocal;
                // 1-darajada faqat kapot tutuni (olov yo'q):
                Transform fl = carHoodSmokeObj.transform.Find("BlastVolumetricFlames");
                if (fl != null) fl.gameObject.SetActive(wantTier >= 2);
            }
        }
        else if (carHoodSmokeObj != null)
        {
            Transform fl = carHoodSmokeObj.transform.Find("BlastVolumetricFlames");
            if (fl != null) fl.gameObject.SetActive(wantTier >= 2);
        }

        if (wantTier >= 2 && carHoodFireObj == null)
        {
            carHoodFireObj = TacticalVfxBank.SpawnAmbientFire(attach, attach.TransformPoint(hoodLocal), isHeavyTruck ? 1.15f : 0.85f);
            if (carHoodFireObj != null)
            {
                carHoodFireObj.name = "CarHoodEngineFire";
                carHoodFireObj.transform.localPosition = hoodLocal;
            }
        }
        else if (wantTier < 2 && carHoodFireObj != null)
        {
            Destroy(carHoodFireObj);
            carHoodFireObj = null;
        }
    }

    private void ClearCarDamageVfx()
    {
        if (carHoodSmokeObj != null) { Destroy(carHoodSmokeObj); carHoodSmokeObj = null; }
        if (carHoodFireObj != null) { Destroy(carHoodFireObj); carHoodFireObj = null; }
        carDamageVfxTier = 0;
    }

    private void DetonateCar()
    {
        if (carDestroyed) return;
        carDestroyed = true;
        carRespawnTimer = 14.0f;

        Vector3 blastPos = transform.position + Vector3.up * 1.15f;
        bool wasDriving = IsDriving;
        if (wasDriving)
        {
            ExitCar(false);
        }

        TacticalVfxBank.SpawnRocketExplosion(blastPos, isHeavyTruck ? 2.6f : 2.1f);
        AudioClip blastClip = TacticalAudioBank.GetRocketExplodeClip();
        if (blastClip != null) AudioSource.PlayClipAtPoint(blastClip, blastPos, 1.0f);
        PlayerCameraRig.AddCameraShake(0.95f);

        // Yaqin atrofdagi dushmanlarga ham portlash zarbasi:
        int hitCount = Physics.OverlapSphereNonAlloc(blastPos, 8.5f, obstacleOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
        ramHitDedup.Clear();
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = obstacleOverlapBuf[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;
            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead && ramHitDedup.Add(bot))
            {
                bot.ApplyDamage(160f, false, bot.transform.position + Vector3.up, Vector3.up, (bot.transform.position - blastPos).normalized, 6f);
                continue;
            }
            LabMonsterAgent z = c.GetComponentInParent<LabMonsterAgent>();
            if (z != null && !z.IsDead && ramHitDedup.Add(z))
            {
                z.ApplyDamage(160f, false, z.transform.position + Vector3.up, (z.transform.position - blastPos).normalized);
            }
        }

        if (wasDriving)
        {
            ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("MASHINA PORTLASHI", 55f, false, blastPos);
        }

        ClearCarDamageVfx();
        if (chassisPivot != null) chassisPivot.gameObject.SetActive(false);
        for (int i = 0; i < wheels.Count; i++)
        {
            if (wheels[i].SteerPivot != null && wheels[i].SteerPivot.parent == transform)
            {
                wheels[i].SteerPivot.gameObject.SetActive(false);
            }
        }
        if (carCollider != null) carCollider.enabled = false;
        if (cabinCollider != null) cabinCollider.enabled = false;
    }

    private void RespawnFreshCar()
    {
        carDestroyed = false;
        currentCarHealth = maxCarHealth;
        worldVelocity = Vector3.zero;
        speed = 0f;
        currentLateralSpeed = 0f;
        ClearCarDamageVfx();
        transform.position = carSpawnPos;
        transform.rotation = Quaternion.Euler(0f, carSpawnYaw, 0f);
        if (chassisPivot != null) chassisPivot.gameObject.SetActive(true);
        for (int i = 0; i < wheels.Count; i++)
        {
            if (wheels[i].SteerPivot != null && wheels[i].SteerPivot.parent == transform)
            {
                wheels[i].SteerPivot.gameObject.SetActive(true);
            }
        }
        if (carCollider != null) carCollider.enabled = true;
        if (cabinCollider != null) cabinCollider.enabled = true;
    }

    private void PlayCarHorn()
    {
        hornCooldown = 0.55f;
        if (sfxAudio == null) return;
        if (cachedHornClip == null)
        {
            const int sr = 22050;
            int len = (int)(sr * 0.42f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.025f) * Mathf.Clamp01((0.42f - t) / 0.06f);
                float f1 = 295f;
                float f2 = 370f;
                float s = (Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.55f * Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) +
                           Mathf.Sin(2f * Mathf.PI * f2 * t) + 0.50f * Mathf.Sin(2f * Mathf.PI * f2 * 2f * t)) * 0.24f;
                data[i] = Mathf.Clamp(s * env, -0.95f, 0.95f);
            }
            cachedHornClip = AudioClip.Create("TacticalCarHorn", len, 1, sr, false);
            cachedHornClip.SetData(data, 0);
        }
        sfxAudio.pitch = isHeavyTruck ? 0.72f : 1.05f;
        sfxAudio.PlayOneShot(cachedHornClip, 0.62f);
    }

    void OnDestroy()
    {
        if (ActiveDrivingInstance == this) ActiveDrivingInstance = null;
        ClearCarDamageVfx();
        // Missiya teardown/yo'q qilinganda qurol flagini va kamera/kollayder holatini qaytarib qo'yamiz:
        if (engineAudio != null) engineAudio.Stop();
        if (brakeAudio != null) brakeAudio.Stop();
        AlliedSquadMember.DismountCarSquad(transform.position, transform.forward);
        if (mainCam != null && hasSavedCarNearClip)
        {
            mainCam.nearClipPlane = savedCarNearClip;
            hasSavedCarNearClip = false;
        }
        if (fpsWeapon != null)
        {
            fpsWeapon.SuppressViewmodel = false;
            fpsWeapon.InputEnabled = true;
        }
        if (playerCamRig != null)
        {
            playerCamRig.enabled = true;
        }
        if (playerCC != null)
        {
            playerCC.enabled = true;
        }
        for (int i = 0; i < runtimeSplitMeshes.Count; i++)
        {
            if (runtimeSplitMeshes[i] != null) Destroy(runtimeSplitMeshes[i]);
        }
        runtimeSplitMeshes.Clear();
    }

    private void ResolveWeaponAndCameraRefs()
    {
        if (fpsWeapon == null && playerCamRig != null)
        {
            fpsWeapon = playerCamRig.fpsWeapon;
        }
        if (fpsWeapon == null && playerMovement != null)
        {
            fpsWeapon = playerMovement.fpsWeapon;
        }
        if (fpsWeapon == null)
        {
            fpsWeapon = FindAnyObjectByType<FpsWeaponController>(FindObjectsInactive.Include);
        }
        if (mainCam == null)
        {
            mainCam = Camera.main;
        }
    }

    private void EnterCar()
    {
        ResolveWeaponAndCameraRefs();
        IsDriving = true;
        ActiveDrivingInstance = this;
        isFocused = false;
        carCameraMode = 0;
        freeLookYawOffset = 0f;
        freeLookPitchOffset = 0f;
        speed = 0f;
        currentLateralSpeed = 0f;
        worldVelocity = Vector3.zero;
        cameraYawDeg = transform.eulerAngles.y;
        camLookAheadSmoothed = transform.position + Vector3.up * (isHeavyTruck ? 2.05f : 1.15f) + transform.forward * 14f;
        ApplyCarCameraModeState();

        if (playerCC != null) playerCC.enabled = false;
        if (playerMovement != null) playerMovement.InputEnabled = false;
        if (playerCamRig != null)
        {
            playerCamRig.enabled = false;
            if (playerCamRig.fpsHandsRoot != null)
            {
                playerCamRig.fpsHandsRoot.SetActive(false);
            }
            if (playerCamRig.tpsWeaponMount != null && playerCamRig.tpsWeaponMount.equippedWeapon != null)
            {
                playerCamRig.tpsWeaponMount.equippedWeapon.gameObject.SetActive(false);
            }
        }
        if (playerTransform != null)
        {
            Renderer[] playerRends = playerTransform.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < playerRends.Length; i++)
            {
                if (playerRends[i] != null) playerRends[i].enabled = false;
            }
        }
        if (fpsWeapon != null)
        {
            fpsWeapon.InputEnabled = false;
            fpsWeapon.SuppressViewmodel = true;
            fpsWeapon.SetActiveViewmodelVisible(false);
        }
        if (headlights != null)
        {
            for (int i = 0; i < headlights.Length; i++)
            {
                if (headlights[i] != null) headlights[i].enabled = true;
            }
        }
        UpdateCarLightsVisual(true, false, false, 0, false);
        AlliedSquadMember.BoardCarSquad(this);

        if (sfxAudio != null)
        {
            AudioClip startClip = isHeavyTruck
                ? TacticalAudioBank.GetTruckStartClip()
                : TacticalAudioBank.GetCarStartClip();
            if (startClip != null) sfxAudio.PlayOneShot(startClip, isHeavyTruck ? 0.88f : 0.72f);
        }
        if (engineAudio != null && engineAudio.clip != null)
        {
            engineAudio.pitch = isHeavyTruck ? 0.68f : 0.62f;
            engineAudio.volume = isHeavyTruck ? 0.34f : 0.24f;
            engineAudio.Play();
        }
    }

    public void ExitCar(bool silent)
    {
        if (!IsDriving) return;
        IsDriving = false;
        if (ActiveDrivingInstance == this) ActiveDrivingInstance = null;
        ApplyCarCameraModeState();
        for (int ti = 0; ti < tireSkidTrails.Count; ti++)
        {
            if (tireSkidTrails[ti] != null) tireSkidTrails[ti].emitting = false;
        }
        isBraking = false;
        isHandbraking = false;
        isReversing = false;
        blinkerDir = 0;
        speed = 0f;
        currentLateralSpeed = 0f;
        worldVelocity = Vector3.zero;
        if (engineAudio != null) engineAudio.Stop();
        if (brakeAudio != null) brakeAudio.Stop();
        AlliedSquadMember.DismountCarSquad(transform.position, transform.forward);
        if (headlights != null)
        {
            for (int i = 0; i < headlights.Length; i++)
            {
                if (headlights[i] != null) headlights[i].enabled = false;
            }
        }
        UpdateCarLightsVisual(false, false, false, 0, false);

        Vector3 exitPos = transform.position - transform.right * 2.05f;
        if (Physics.Raycast(exitPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            exitPos.y = groundHit.point.y + 0.05f;
        }
        else
        {
            exitPos.y = transform.position.y + 0.05f;
        }

        if (playerCC != null) playerCC.enabled = true;
        if (playerMovement != null)
        {
            if (!silent)
            {
                playerMovement.TeleportTo(exitPos, transform.eulerAngles.y);
            }
            playerMovement.InputEnabled = true;
        }
        else if (playerTransform != null && !silent)
        {
            playerTransform.position = exitPos;
        }

        if (playerCamRig != null)
        {
            playerCamRig.enabled = true;
            playerCamRig.SetFirstPerson(playerCamRig.IsFirstPerson);
        }
        if (fpsWeapon != null)
        {
            fpsWeapon.SuppressViewmodel = false;
            fpsWeapon.InputEnabled = true;
            bool showFps = playerCamRig == null || playerCamRig.IsFirstPerson;
            fpsWeapon.SetActiveViewmodelVisible(showFps);
        }
    }

    private void UpdateCarManualShooting(bool wantFire)
    {
        carHoveringEnemy = false;
        if (mainCam == null) return;

        Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.RaycastNonAlloc(centerRay, carAimBuf, 150f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        int bestIdx = -1;
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = carAimBuf[i].collider;
            if (c == null || c == carCollider || c == cabinCollider || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
            if (carAimBuf[i].distance > 2.2f && carAimBuf[i].distance < bestDist)
            {
                bestDist = carAimBuf[i].distance;
                bestIdx = i;
            }
        }

        Vector3 targetPoint = bestIdx >= 0 ? carAimBuf[bestIdx].point : centerRay.GetPoint(130f);
        Collider targetCol = bestIdx >= 0 ? carAimBuf[bestIdx].collider : null;
        Vector3 targetNorm = bestIdx >= 0 ? carAimBuf[bestIdx].normal : -centerRay.direction;

        if (targetCol != null)
        {
            LabMonsterAgent z = targetCol.GetComponentInParent<LabMonsterAgent>();
            ArenaBotAgent b = targetCol.GetComponentInParent<ArenaBotAgent>();
            IDamageable id = targetCol.GetComponent<IDamageable>() ?? targetCol.GetComponentInParent<IDamageable>();
            if ((z != null && !z.IsDead) || (b != null && !b.IsDead) || id != null)
            {
                carHoveringEnemy = true;
            }
        }

        if (!wantFire || carWeaponCooldown > 0f) return;

        carWeaponCooldown = 0.115f;
        carReticleFlashTimer = 0.08f;

        Vector3 muzzleOrigin = transform.position + Vector3.up * (isHeavyTruck ? 2.55f : 1.52f) + transform.right * (isHeavyTruck ? -0.55f : -0.45f);
        Vector3 shotDir = (targetPoint - muzzleOrigin).normalized;
        muzzleOrigin += shotDir * 0.65f;

        if (sfxAudio != null)
        {
            AudioClip shotClip = TacticalAudioBank.GetWeaponFireClip(WeaponId.AK74M);
            if (shotClip != null)
            {
                sfxAudio.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
                sfxAudio.PlayOneShot(shotClip, 0.78f);
            }
        }
        PlayerCameraRig.AddCameraShake(0.012f);

        bool hitSomething = false;
        Vector3 finalHitPt = targetPoint;
        Vector3 finalHitNorm = targetNorm;
        Collider hitCol = targetCol;

        int muzHits = Physics.RaycastNonAlloc(muzzleOrigin, shotDir, carAimBuf, 150f, ~0, QueryTriggerInteraction.Ignore);
        float bestMuzDist = float.MaxValue;
        int bestMuzIdx = -1;
        for (int i = 0; i < muzHits; i++)
        {
            Collider c = carAimBuf[i].collider;
            if (c == null || c == carCollider || c == cabinCollider || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
            if (carAimBuf[i].distance < bestMuzDist)
            {
                bestMuzDist = carAimBuf[i].distance;
                bestMuzIdx = i;
            }
        }
        if (bestMuzIdx >= 0)
        {
            hitSomething = true;
            hitCol = carAimBuf[bestMuzIdx].collider;
            finalHitPt = carAimBuf[bestMuzIdx].point;
            finalHitNorm = carAimBuf[bestMuzIdx].normal;
        }

        bool damagedEnemy = false;
        if (hitSomething && hitCol != null)
        {
            LabMonsterAgent monster = hitCol.GetComponentInParent<LabMonsterAgent>();
            if (monster != null && !monster.IsDead)
            {
                bool hs = hitCol.GetComponent<LabMonsterHitbox>() != null && hitCol.GetComponent<LabMonsterHitbox>().isHead;
                monster.ApplyDamage(hs ? 68f : 38f, hs, finalHitPt, shotDir);
                BallisticPool.GetOrCreate().SpawnBloodImpact(finalHitPt, finalHitNorm, isHeavy: hs);
                damagedEnemy = true;
            }
            else
            {
                ArenaBotAgent bot = hitCol.GetComponentInParent<ArenaBotAgent>();
                if (bot != null && !bot.IsDead)
                {
                    BotHitbox hb = hitCol.GetComponent<BotHitbox>();
                    bool hs = hb != null && hb.isHead;
                    bot.ApplyDamage(hs ? 68f : 38f, hs, finalHitPt, finalHitNorm, shotDir, 2.2f);
                    BallisticPool.GetOrCreate().SpawnBloodImpact(finalHitPt, finalHitNorm, isHeavy: hs);
                    damagedEnemy = true;
                }
                else
                {
                    IDamageable dmg = hitCol.GetComponent<IDamageable>() ?? hitCol.GetComponentInParent<IDamageable>();
                    if (dmg != null)
                    {
                        dmg.TakeDamage(38f, finalHitPt, shotDir);
                        TacticalVfxBank.SpawnBulletImpact(finalHitPt, finalHitNorm, isMetal: true, scale: 0.85f);
                        damagedEnemy = true;
                    }
                    else
                    {
                        TacticalVfxBank.SpawnBulletImpact(finalHitPt, finalHitNorm, isMetal: false, scale: 0.72f);
                    }
                }
            }
        }

        BallisticPool.GetOrCreate().SpawnBullet(muzzleOrigin, finalHitPt, finalHitNorm, hitSomething, spawnHole: !damagedEnemy, isMetalHit: false);
        if (damagedEnemy)
        {
            ArenaMatchManager.Instance?.NotifyLocalShotHit();
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || carDestroyed) return;
        if (ArenaMatchManager.Instance != null &&
            (ArenaMatchManager.Instance.IsPaused || ArenaMatchManager.Instance.IsLocalDead || ArenaMatchManager.Instance.IsOverlayOpen))
        {
            return;
        }

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            promptStyle.normal.textColor = new Color(0.98f, 0.84f, 0.34f);
        }
        if (speedStyle == null)
        {
            speedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            speedStyle.normal.textColor = Color.white;
        }
        if (carWeaponHintStyle == null)
        {
            carWeaponHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            carWeaponHintStyle.normal.textColor = new Color(0.88f, 0.92f, 0.96f);
        }

        if (!IsDriving)
        {
            if (isFocused && IsUnlocked)
            {
                const float pw = 340f;
                const float ph = 32f;
                float px = (Screen.width - pw) * 0.5f;
                float py = Screen.height * 0.72f;
                GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.84f);
                GUI.DrawTexture(new Rect(px, py, pw, ph), solidTex);
                GUI.color = new Color(0.96f, 0.76f, 0.24f, 0.92f);
                GUI.DrawTexture(new Rect(px, py, pw, 2f), solidTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(px, py + 2f, pw, ph - 2f), PromptText, promptStyle);
            }
            return;
        }

        float w = Screen.width;
        float h = Screen.height;

        // Zarba yoki yonish qizil ogohlantirish chegarasi:
        if (carDamageFlashTimer > 0.01f)
        {
            float a = Mathf.Clamp01(carDamageFlashTimer / 0.45f) * 0.34f;
            GUI.color = new Color(1.0f, 0.16f, 0.08f, a);
            GUI.DrawTexture(new Rect(0f, 0f, w, 12f), solidTex);
            GUI.DrawTexture(new Rect(0f, h - 12f, w, 12f), solidTex);
            GUI.DrawTexture(new Rect(0f, 12f, 12f, h - 24f), solidTex);
            GUI.DrawTexture(new Rect(w - 12f, 12f, 12f, h - 24f), solidTex);
        }
        if (Health01 <= 0.24f)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 16f);
            GUI.color = new Color(0.55f, 0.07f, 0.04f, 0.86f * pulse);
            GUI.DrawTexture(new Rect(w * 0.5f - 175f, 44f, 350f, 28f), solidTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(w * 0.5f - 175f, 45f, 350f, 26f), "! MASHINA YONYAPTI — [E] TUSHING !", promptStyle);
        }

        // Mashinadan o'yinchi o'zi o'q uzishi uchun markaziy nishon to'ri:
        float cx = w * 0.5f;
        float cy = h * 0.5f;
        float gap = carReticleFlashTimer > 0f ? 9f : 6f;
        const float arm = 9f;
        GUI.color = carHoveringEnemy
            ? new Color(1.0f, 0.24f, 0.16f, 0.95f)
            : (carReticleFlashTimer > 0f ? new Color(1.0f, 0.76f, 0.24f, 0.95f) : new Color(0.95f, 0.97f, 1.0f, 0.80f));
        GUI.DrawTexture(new Rect(cx - gap - arm, cy - 1f, arm, 2f), solidTex);
        GUI.DrawTexture(new Rect(cx + gap, cy - 1f, arm, 2f), solidTex);
        GUI.DrawTexture(new Rect(cx - 1f, cy - gap - arm, 2f, arm), solidTex);
        GUI.DrawTexture(new Rect(cx - 1f, cy + gap, 2f, arm), solidTex);
        GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), solidTex);

        // Pastki-chap: Spidometr + Uzatma + Mashina Zirhi (HP) paneli:
        const float panelW = 196f;
        const float panelH = 60f;
        float pxL = 20f;
        float pyL = h - panelH - 20f;
        GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.82f);
        GUI.DrawTexture(new Rect(pxL, pyL, panelW, panelH), solidTex);
        GUI.color = new Color(0.95f, 0.75f, 0.24f, 0.90f);
        GUI.DrawTexture(new Rect(pxL, pyL, panelW, 2f), solidTex);
        GUI.color = Color.white;

        int kmh = Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f);
        string gearStr = currentGear < 0 ? "R" : (currentGear == 0 ? "N" : currentGear.ToString());
        string nitroStr = nitroActive ? "  NITRO" : "";
        GUI.Label(new Rect(pxL + 10f, pyL + 6f, panelW - 20f, 24f), $"{kmh} km/s   [{gearStr}]{nitroStr}", speedStyle);

        float hp01 = Health01;
        GUI.color = new Color(0.10f, 0.13f, 0.16f, 0.92f);
        GUI.DrawTexture(new Rect(pxL + 10f, pyL + 36f, panelW - 20f, 8f), solidTex);
        GUI.color = hp01 > 0.60f
            ? new Color(0.24f, 0.92f, 0.54f, 0.95f)
            : (hp01 > 0.30f ? new Color(1.0f, 0.74f, 0.16f, 0.95f) : new Color(1.0f, 0.22f, 0.14f, 0.95f));
        GUI.DrawTexture(new Rect(pxL + 10f, pyL + 36f, (panelW - 20f) * hp01, 8f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(pxL + 10f, pyL + 45f, panelW - 20f, 14f), $"ZIRH {Mathf.RoundToInt(hp01 * 100f)}%", carWeaponHintStyle);

        // O'ng-pastda ixcham boshqaruv indikatori:
        const float bw = 278f;
        const float bh = 28f;
        float bx = w - bw - 20f;
        float by = h - bh - 20f;
        GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.80f);
        GUI.DrawTexture(new Rect(bx, by, bw, bh), solidTex);
        GUI.color = new Color(0.95f, 0.75f, 0.24f, 0.90f);
        GUI.DrawTexture(new Rect(bx, by, bw, 2f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(bx + 4f, by + 4f, bw - 8f, bh - 4f),
            AllowExit ? "[LMB] OTISH • [SHIFT] NITRO • [H] SIGNAL • [V] KAM • [E] TUSHISH" : "[LMB] OTISH • [SHIFT] NITRO • [H] SIGNAL • [V] KAMERA",
            carWeaponHintStyle);
    }
}
