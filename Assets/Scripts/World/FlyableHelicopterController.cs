using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ochiq Shahar missiyalari uchun boshqariladigan va qurollangan harbiy vertolyot:
/// - [E] bilan o'tirish / yerga qo'nib tushish
/// - [WASD] uchish va burilish, [Space] tepaga, [C / Ctrl] pastga
/// - [Chap tugma] 30mm pulemyot, [O'ng tugma] Hydra raketalari
/// - Assets/Resources/Vehicles/Helicopter/ ichiga real .glb/.fbx qo'yilsa avtomatik yuklaydi
/// </summary>
public class FlyableHelicopterController : MonoBehaviour
{
    private struct ActiveRocket
    {
        public GameObject Go;
        public Vector3 Velocity;
        public float Life;
        public Transform GuidanceTarget;
        public Vector3 GuidanceOffset;
    }

    private struct ActiveCannonRound
    {
        public GameObject Go;
        public TrailRenderer Trail;
        public Vector3 Velocity;
        public float Life;
    }

    private struct PooledCannonRound
    {
        public GameObject Go;
        public TrailRenderer Trail;
    }

    private struct VisualFx
    {
        public GameObject Go;
        public Light Glow;
        public float Life;
        public float MaxLife;
        public float EndScale;
    }

    private struct EjectedShell
    {
        public GameObject Go;
        public Vector3 Velocity;
        public Vector3 SpinVel;
        public float Life;
    }

    public static readonly List<FlyableHelicopterController> ActiveHelicopters = new List<FlyableHelicopterController>(4);
    public static FlyableHelicopterController ActiveFlyingInstance { get; private set; }

    public bool IsFlying { get; private set; }
    public float CurrentAltitudeAboveGround => GetAltitudeAboveGround();
    public float MaxHullHealth => maxHullHealth;
    public float CurrentHullHealth => currentHullHealth;
    public float HullHealth01 => Mathf.Clamp01(currentHullHealth / Mathf.Max(1f, maxHullHealth));
    public Vector3 CurrentVelocity => worldVelocity;
    public bool IsDestroyedOrCrashing => isCrashing || isWrecked;
    public Vector3 GetCenterWorldPos() => transform.position + Vector3.up * 1.55f;

    private Vector3 spawnHomePos;
    private float spawnHomeYaw;
    private float maxHullHealth = 220f;
    private float currentHullHealth = 220f;
    private bool isCrashing;
    private bool isWrecked;
    private float crashTimer;
    private float crashSpinSpeed;
    private bool crashMidBlastDone;
    private float wreckRespawnTimer;
    private float damageFlashTimer;
    private float radarLockWarnTimer;
    private float rwrBeepTimer;
    private int incomingMissileCount;
    private float nearestMissileDist = 999f;
    private string lastAttackerName = "SAM-TUREL";

    private GameObject damageSmokeObj;
    private GameObject damageFireObj;
    private ParticleSystem damageSmokePs;
    private TrailRenderer damageSmokeTrail;
    private Material cachedDamageTrailMat;
    private int activeDamageVfxTier; // 0 = clean, 1 = smoke, 2 = heavy smoke + fire

    private Transform playerTransform;
    private CharacterController playerCC;
    private PlayerMovement playerMovement;
    private PlayerCameraRig playerCamRig;
    private FpsWeaponController fpsWeapon;
    private Camera mainCam;

    private Rect flightBounds = new Rect(-155f, -155f, 310f, 310f);
    private Transform visualPivot;
    private Transform mainRotorPivot;
    private Transform tailRotorPivot;
    private Transform cannonMuzzle;
    private Transform cannonMuzzleLeft;
    private Transform cannonMuzzleRight;
    private Transform barrelSpinGroupL;
    private Transform barrelSpinGroupR;
    private int cannonPodSide;
    private Light muzzleLight;
    private GameObject muzzleFlashGo;
    private GameObject muzzleFlashL;
    private GameObject muzzleFlashR;
    private float muzzleFlashTimer;
    private float muzzleFlashTimerL;
    private float muzzleFlashTimerR;
    private BoxCollider heliCollider;

    private Vector3 worldVelocity;
    private float rotorRpm01;
    private float mainRotorDeg;
    private float tailRotorDeg;
    private float barrelSpinSpeed;
    private float barrelSpinDeg;
    private float pitchAngleDeg;
    private float rollAngleDeg;
    private float heliCamYawDeg;
    private float desiredAimYawDeg;
    private float aimYawOffset;
    private float aimPitchOffset = 14f;
    private bool combatFocusActive;
    private bool hasPredictedHit;
    private bool hasLockedEnemyTarget;
    private Vector3 predictedHitPoint;
    private Transform softLockTransform;
    private Vector3 softLockAimOffset;
    private Vector3 softLockVelocity;
    private string lockedTargetLabel = string.Empty;
    private float lockedTargetHp01 = -1f;
    private float lockedTargetDist;
    private float hitmarkerTimer;
    private bool hitmarkerWasKill;
    private float nextHitmarkerSfxTime;
    private float cannonCooldown;
    private float rocketCooldown;
    private const int MaxRocketAmmo = 12;
    private int rocketAmmo = MaxRocketAmmo;
    private float rocketReloadTimer;
    private int rocketPodSide;
    private float crewScanTimer;
    private int crewBurstShotsLeft;
    private float crewBurstPauseTimer;
    private bool crewFiringWeapons;
    private Transform crewTargetTransform;
    private HomingSamMissile crewTargetMissile;
    private HostileAirRocket crewTargetAirRocket;
    private EnemyAttackHelicopter crewTargetHostileHeli;
    private AutomatedSentryTurret crewTargetTurret;
    private FlyingCombatDrone crewTargetDrone;
    private ArenaBotAgent crewTargetBot;
    private LabMonsterAgent crewTargetMonster;
    private float landHintTimer;
    private bool isFocused;
    private float unmannedFallVel;
    private float crashImpactCooldown;
    private float crashAlarmTimer;

    // Issiqlik tuzoqlari ([X] Flares) va parrak shamol-chang to'lqini (Rotor Downwash Dust):
    private float flareCooldown;
    private int flareSalvoPairsLeft;
    private float flareSalvoTimer;
    private ParticleSystem downwashDustPs;
    private static Material cachedDownwashDustMat;

    private static readonly Vector3 CockpitEyeLocalPos = new Vector3(0.0f, 2.08f, 4.92f);
    private static readonly Vector3 GunnerOpticLocalPos = new Vector3(0.0f, 0.72f, 5.45f);
    private int heliCameraMode = 2; // 2 = TASHQI JANGOVAR, 1 = OPTIK NISHONCHI (TADS), 0 = KABINA
    private float savedNearClipPlane = 0.25f;
    private bool hasSavedNearClip;
    private GameObject cockpitInteriorRoot;
    private readonly List<Renderer> exteriorHullRenderers = new List<Renderer>(16);

    private AudioSource engineAudio;
    private AudioSource weaponAudio;
    private Material cachedTracerMat;
    private Material cachedTrailMat;
    private Gradient cachedCannonTrailGradient;
    private Material cachedShellMat;
    private Material cachedRocketBodyMat;
    private Material cachedRocketFlameMat;
    private Material cachedRocketSmokeMat;
    private readonly List<ActiveRocket> rockets = new List<ActiveRocket>(8);
    private readonly List<ActiveCannonRound> cannonRounds = new List<ActiveCannonRound>(32);
    private readonly Queue<PooledCannonRound> cannonRoundPool = new Queue<PooledCannonRound>(24);
    private readonly List<EjectedShell> shells = new List<EjectedShell>(32);
    private readonly List<VisualFx> effects = new List<VisualFx>(16);
    private readonly Collider[] overlapBuf = new Collider[16];
    private readonly Collider[] hitBuf = new Collider[24];
    private readonly RaycastHit[] aimHitBuf = new RaycastHit[24];
    private readonly HashSet<object> hitDedup = new HashSet<object>();

    private bool hasSavedShadowDist;
    private float savedShadowDist = 46f;
    private float shadowDistanceUpdateTimer;

    private static Texture2D solidTex;
    private static GUIStyle promptStyle;
    private static GUIStyle hudStyle;
    private static GUIStyle warnStyle;
    private static GUIStyle reticleLabelStyle;
    private static GUIStyle compassStyle;
    private static GUIStyle tagStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveHelicopters.Clear();
        ActiveFlyingInstance = null;
        solidTex = null;
        promptStyle = null;
        hudStyle = null;
        warnStyle = null;
        reticleLabelStyle = null;
        compassStyle = null;
        tagStyle = null;
        cachedDownwashDustMat = null;
    }

    void OnEnable()
    {
        if (!ActiveHelicopters.Contains(this)) ActiveHelicopters.Add(this);
    }

    void OnDisable()
    {
        ActiveHelicopters.Remove(this);
        RestoreFlyingShadowDistance();
    }

    public void Initialize(Vector3 worldPos, float yawDeg, Transform playerTr, Rect bounds)
    {
        transform.position = worldPos;
        transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        spawnHomePos = worldPos;
        spawnHomeYaw = yawDeg;
        playerTransform = playerTr;
        flightBounds = bounds;
        currentHullHealth = maxHullHealth;
        isCrashing = false;
        isWrecked = false;
        activeDamageVfxTier = 0;

        if (playerTr != null)
        {
            playerCC = playerTr.GetComponent<CharacterController>();
            playerMovement = playerTr.GetComponent<PlayerMovement>();
            playerCamRig = playerTr.GetComponent<PlayerCameraRig>();
            fpsWeapon = playerTr.GetComponentInChildren<FpsWeaponController>(true);
        }
        ResolveRefs();

        BuildVisual();
        SetupAudio();

        heliCollider = gameObject.AddComponent<BoxCollider>();
        heliCollider.center = new Vector3(0f, 1.45f, 0f);
        heliCollider.size = new Vector3(2.65f, 2.45f, 8.6f);
    }

    private void ResolveRefs()
    {
        if (fpsWeapon == null && playerCamRig != null) fpsWeapon = playerCamRig.fpsWeapon;
        if (fpsWeapon == null && playerMovement != null) fpsWeapon = playerMovement.fpsWeapon;
        if (fpsWeapon == null) fpsWeapon = FindAnyObjectByType<FpsWeaponController>(FindObjectsInactive.Include);
        if (mainCam == null) mainCam = Camera.main;
    }

    private void SetupAudio()
    {
        engineAudio = gameObject.AddComponent<AudioSource>();
        engineAudio.playOnAwake = false;
        engineAudio.loop = true;
        engineAudio.spatialBlend = 0f;
        engineAudio.volume = 0f;
        engineAudio.clip = TacticalAudioBank.GetHelicopterLoopClip();

        weaponAudio = gameObject.AddComponent<AudioSource>();
        weaponAudio.playOnAwake = false;
        weaponAudio.loop = false;
        weaponAudio.spatialBlend = 0f;
    }

    private void BuildVisual()
    {
        GameObject vPivotObj = new GameObject("Helicopter_VisualPivot");
        vPivotObj.transform.SetParent(transform, false);
        vPivotObj.transform.localPosition = Vector3.zero;
        vPivotObj.transform.localRotation = Quaternion.identity;
        visualPivot = vPivotObj.transform;

        GameObject[] loadedPrefabs = Resources.LoadAll<GameObject>("Vehicles/Helicopter");
        GameObject customPrefab = (loadedPrefabs != null && loadedPrefabs.Length > 0) ? loadedPrefabs[0] : null;
        if (customPrefab != null)
        {
            GameObject alignPivot = new GameObject("CustomHelicopter_AlignPivot");
            alignPivot.transform.SetParent(visualPivot, false);
            alignPivot.transform.localPosition = Vector3.zero;
            alignPivot.transform.localRotation = Quaternion.identity;
            alignPivot.transform.localScale = Vector3.one;

            GameObject inst = Instantiate(customPrefab, alignPivot.transform);
            inst.name = "CustomHelicopter_Model";
            foreach (MonoBehaviour mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) { mb.enabled = false; DestroyImmediate(mb); }
            foreach (Joint j in inst.GetComponentsInChildren<Joint>(true)) if (j != null) DestroyImmediate(j);
            foreach (Rigidbody rb in inst.GetComponentsInChildren<Rigidbody>(true)) if (rb != null) { rb.isKinematic = true; rb.useGravity = false; DestroyImmediate(rb); }
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) DestroyImmediate(c);
            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; DestroyImmediate(c); }
            foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; DestroyImmediate(a); }
            foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) { l.enabled = false; DestroyImmediate(l); }
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr != null) smr.updateWhenOffscreen = true;

            // UH-60M kabi SpecularGlossiness/MASK GLB materiallarini tabiiy kunduzgi harbiy zaytun/mat URP/Lit rangga o'tkazamiz:
            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] srcMats = r.sharedMaterials;
                Material[] outMats = new Material[srcMats.Length];
                for (int m = 0; m < srcMats.Length; m++)
                {
                    Material oldMat = srcMats[m];
                    Texture diffTex = ExtractDiffuseTexture(oldMat);
                    if (litSh != null && diffTex != null)
                    {
                        Material cleanMat = new Material(litSh);
                        cleanMat.name = (oldMat != null ? oldMat.name : "Heli") + "_TacticalOpaque";
                        cleanMat.color = Color.white;
                        cleanMat.mainTexture = diffTex;
                        if (cleanMat.HasProperty("_BaseMap")) cleanMat.SetTexture("_BaseMap", diffTex);
                        if (cleanMat.HasProperty("_BaseColor")) cleanMat.SetColor("_BaseColor", new Color(0.92f, 0.94f, 0.90f, 1f));
                        if (cleanMat.HasProperty("_Metallic")) cleanMat.SetFloat("_Metallic", 0.25f);
                        if (cleanMat.HasProperty("_Smoothness")) cleanMat.SetFloat("_Smoothness", 0.38f);
                        if (cleanMat.HasProperty("_Cull")) cleanMat.SetFloat("_Cull", 0f);
                        outMats[m] = cleanMat;
                    }
                    else
                    {
                        outMats[m] = oldMat;
                    }
                }
                r.materials = outMats;
            }

            // Asosiy va dum rotor tugunlarini avval topib olamiz (tepasi va dumini aniq bilish uchun):
            Transform foundMain = null;
            Transform foundTail = null;
            Transform[] children = inst.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (t == null || t == inst.transform) continue;
                string n = t.name.ToLowerInvariant();
                if (foundTail == null && (n.Contains("tailrotor") || n.Contains("tail_rotor") || n.Contains("rearrotor") ||
                                          (n.Contains("tail") && (n.Contains("rotor") || n.Contains("blade") || n.Contains("prop")))))
                {
                    foundTail = t;
                }
                else if (foundMain == null && ((n.Contains("main") && (n.Contains("rotor") || n.Contains("prop") || n.Contains("blade"))) ||
                                               n.Contains("mainrotor") || n.Contains("main_rotor") || n.Contains("rotor") || n.Contains("blade") || n.Contains("prop")))
                {
                    foundMain = t;
                }
            }

            // Modelni tik (asosiy rotor TEPADA!) va +Z oldinga qarab tekislash:
            Quaternion[] candidates =
            {
                Quaternion.identity,
                Quaternion.Euler(90f, 0f, 0f),
                Quaternion.Euler(-90f, 0f, 0f),
                Quaternion.Euler(0f, 0f, 90f),
                Quaternion.Euler(0f, 0f, -90f),
                Quaternion.Euler(180f, 0f, 0f)
            };
            Quaternion bestRot = Quaternion.identity;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < candidates.Length; i++)
            {
                alignPivot.transform.localRotation = candidates[i];
                if (!TryComputeBounds(inst, out Bounds cb)) continue;
                float score = Mathf.Max(cb.size.x, cb.size.z) - cb.size.y * 1.4f;
                if (foundMain != null && TryComputeBounds(foundMain.gameObject, out Bounds mrB))
                {
                    if (mrB.center.y > cb.center.y + 0.05f) score += 1000f;
                    else score -= 1000f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    bestRot = candidates[i];
                }
            }
            alignPivot.transform.localRotation = bestRot;

            if (TryComputeBounds(inst, out Bounds flatB))
            {
                if (flatB.size.x > flatB.size.z * 1.15f)
                {
                    alignPivot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * bestRot;
                    TryComputeBounds(inst, out flatB);
                }

                // Dum (-Z) orqada va burun (+Z) oldinda ekanini tekshiramiz:
                bool flip180 = false;
                if (foundTail != null && TryComputeBounds(foundTail.gameObject, out Bounds trB))
                {
                    float tailZ = transform.InverseTransformPoint(trB.center).z;
                    float bodyZ = transform.InverseTransformPoint(flatB.center).z;
                    if (tailZ > bodyZ) flip180 = true;
                }
                else
                {
                    bool hasNose = TryGetPartLocalZ(inst.transform, "cockpit", out float noseZ) ||
                                   TryGetPartLocalZ(inst.transform, "nose", out noseZ) ||
                                   TryGetPartLocalZ(inst.transform, "windshield", out noseZ) ||
                                   TryGetPartLocalZ(inst.transform, "gun", out noseZ);
                    bool hasTail = TryGetPartLocalZ(inst.transform, "tail", out float tailZ) ||
                                   TryGetPartLocalZ(inst.transform, "fin", out tailZ) ||
                                   TryGetPartLocalZ(inst.transform, "rear", out tailZ);
                    if (hasNose && hasTail && noseZ < tailZ) flip180 = true;
                }
                if (flip180)
                {
                    alignPivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * alignPivot.transform.localRotation;
                    TryComputeBounds(inst, out flatB);
                }

                float maxLen = Mathf.Max(0.5f, flatB.size.z);
                float scale = Mathf.Clamp(17.8f / maxLen, 0.05f, 24f);
                alignPivot.transform.localScale = Vector3.one * scale;
                if (TryComputeBounds(inst, out Bounds finalB))
                {
                    alignPivot.transform.position += new Vector3(
                        transform.position.x - finalB.center.x,
                        transform.position.y - finalB.min.y,
                        transform.position.z - finalB.center.z);
                }
            }

            if (foundMain != null) mainRotorPivot = WrapRotorAtBoundsCenter("CustomMainRotorPivot", foundMain);
            if (foundTail != null) tailRotorPivot = WrapRotorAtBoundsCenter("CustomTailRotorPivot", foundTail);

            exteriorHullRenderers.Clear();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                bool isMainRotor = foundMain != null && (r.transform == foundMain || r.transform.IsChildOf(foundMain));
                bool isTailRotor = foundTail != null && (r.transform == foundTail || r.transform.IsChildOf(foundTail));
                if (!isMainRotor && !isTailRotor) exteriorHullRenderers.Add(r);
            }

            GameObject muzzleObj = new GameObject("CannonMuzzle");
            muzzleObj.transform.SetParent(visualPivot, false);
            muzzleObj.transform.localPosition = new Vector3(0f, 1.38f, 5.2f);
            cannonMuzzle = muzzleObj.transform;

            BuildHeliWingWeaponPods();
        }
        else
        {
            BuildProceduralGunship();
        }

        BuildPilotCockpitInterior();
        SetupRotorDownwashDust();

        GameObject mlObj = new GameObject("HeliMuzzleFlash");
        mlObj.transform.SetParent(cannonMuzzle != null ? cannonMuzzle : visualPivot, false);
        muzzleLight = mlObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1.0f, 0.72f, 0.22f);
        muzzleLight.range = 14f;
        muzzleLight.intensity = 0f;
        muzzleLight.shadows = LightShadows.None;

        Shader mfSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mfMat = new Material(mfSh) { color = new Color(1.0f, 0.82f, 0.30f) };
        mfMat.EnableKeyword("_EMISSION");
        if (mfMat.HasProperty("_EmissionColor")) mfMat.SetColor("_EmissionColor", new Color(1.0f, 0.68f, 0.16f) * 9f);
        muzzleFlashGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        muzzleFlashGo.name = "HeliMuzzleFlashMesh";
        Destroy(muzzleFlashGo.GetComponent<Collider>());
        muzzleFlashGo.transform.SetParent(mlObj.transform, false);
        muzzleFlashGo.transform.localScale = new Vector3(0.32f, 0.32f, 0.85f);
        muzzleFlashGo.GetComponent<Renderer>().sharedMaterial = mfMat;
        muzzleFlashGo.SetActive(false);
    }

    private void BuildProceduralGunship()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material hullMat = new Material(sh) { color = new Color(0.18f, 0.21f, 0.20f) };
        if (hullMat.HasProperty("_Metallic")) hullMat.SetFloat("_Metallic", 0.55f);
        if (hullMat.HasProperty("_Smoothness")) hullMat.SetFloat("_Smoothness", 0.52f);

        Material darkMat = new Material(sh) { color = new Color(0.08f, 0.09f, 0.11f) };
        if (darkMat.HasProperty("_Smoothness")) darkMat.SetFloat("_Smoothness", 0.65f);

        Material glassMat = new Material(sh) { color = new Color(0.10f, 0.28f, 0.36f) };
        if (glassMat.HasProperty("_Smoothness")) glassMat.SetFloat("_Smoothness", 0.92f);
        glassMat.EnableKeyword("_EMISSION");
        if (glassMat.HasProperty("_EmissionColor")) glassMat.SetColor("_EmissionColor", new Color(0.04f, 0.16f, 0.22f));

        Material accentMat = new Material(sh) { color = new Color(0.75f, 0.22f, 0.12f) };

        // Asosiy korpus va kabina:
        exteriorHullRenderers.Clear();
        GameObject fus = MakePartWithReturn(PrimitiveType.Cube, "Fuselage", visualPivot, new Vector3(0f, 1.45f, 0.15f), new Vector3(1.52f, 1.18f, 4.15f), Quaternion.identity, hullMat);
        GameObject nose = MakePartWithReturn(PrimitiveType.Cube, "NoseCockpit", visualPivot, new Vector3(0f, 1.32f, 2.35f), new Vector3(1.22f, 0.88f, 1.25f), Quaternion.Euler(14f, 0f, 0f), glassMat);
        GameObject turb = MakePartWithReturn(PrimitiveType.Cube, "UpperTurbine", visualPivot, new Vector3(0f, 2.15f, -0.15f), new Vector3(1.05f, 0.55f, 2.65f), Quaternion.identity, darkMat);
        AddRendererIfPresent(fus);
        AddRendererIfPresent(nose);
        AddRendererIfPresent(turb);

        // Qanotlar va ikki tomonlama 6-stvolli M134/GAU-19 pulemyot + Hydra raketa bloklari:
        MakePart(PrimitiveType.Cube, "StubWings", visualPivot, new Vector3(0f, 1.48f, 0.35f), new Vector3(4.15f, 0.14f, 0.72f), Quaternion.identity, hullMat);
        BuildHeliWingWeaponPods();

        // Qo'nish shassisi (chang'ilari):
        for (int s = -1; s <= 1; s += 2)
        {
            MakePart(PrimitiveType.Cylinder, "Skid_" + s, visualPivot, new Vector3(s * 0.95f, 0.10f, 0.25f), new Vector3(0.11f, 2.15f, 0.11f), Quaternion.Euler(90f, 0f, 0f), darkMat);
            MakePart(PrimitiveType.Cube, "SkidStrutF_" + s, visualPivot, new Vector3(s * 0.80f, 0.52f, 1.15f), new Vector3(0.09f, 0.88f, 0.10f), Quaternion.Euler(0f, 0f, -s * 18f), darkMat);
            MakePart(PrimitiveType.Cube, "SkidStrutB_" + s, visualPivot, new Vector3(s * 0.80f, 0.52f, -0.75f), new Vector3(0.09f, 0.88f, 0.10f), Quaternion.Euler(0f, 0f, -s * 18f), darkMat);
        }

        // Burundagi 30mm pulemyot:
        GameObject turretBase = new GameObject("NoseTurret");
        turretBase.transform.SetParent(visualPivot, false);
        turretBase.transform.localPosition = new Vector3(0f, 0.78f, 2.45f);
        MakePart(PrimitiveType.Cylinder, "CannonBarrel", turretBase.transform, new Vector3(0f, -0.02f, 0.55f), new Vector3(0.10f, 0.55f, 0.10f), Quaternion.Euler(90f, 0f, 0f), darkMat);
        GameObject mObj = new GameObject("CannonMuzzle");
        mObj.transform.SetParent(turretBase.transform, false);
        mObj.transform.localPosition = new Vector3(0f, -0.02f, 1.12f);
        cannonMuzzle = mObj.transform;

        // Dum va stabilizator qanotlar:
        MakePart(PrimitiveType.Cube, "TailBoom", visualPivot, new Vector3(0f, 1.72f, -3.55f), new Vector3(0.40f, 0.42f, 3.65f), Quaternion.identity, hullMat);
        MakePart(PrimitiveType.Cube, "TailFin", visualPivot, new Vector3(0f, 2.25f, -5.15f), new Vector3(0.14f, 1.25f, 0.65f), Quaternion.Euler(-16f, 0f, 0f), accentMat);

        // Asosiy 4-parrakli rotor:
        GameObject mr = new GameObject("MainRotorPivot");
        mr.transform.SetParent(visualPivot, false);
        mr.transform.localPosition = new Vector3(0f, 2.52f, 0.1f);
        mainRotorPivot = mr.transform;
        MakePart(PrimitiveType.Cylinder, "RotorMast", mr.transform, Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), Quaternion.identity, darkMat);
        MakePart(PrimitiveType.Cube, "BladeA", mr.transform, new Vector3(0f, 0.12f, 0f), new Vector3(9.4f, 0.04f, 0.30f), Quaternion.identity, darkMat);
        MakePart(PrimitiveType.Cube, "BladeB", mr.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.30f, 0.04f, 9.4f), Quaternion.identity, darkMat);

        // Dum rotori:
        GameObject tr = new GameObject("TailRotorPivot");
        tr.transform.SetParent(visualPivot, false);
        tr.transform.localPosition = new Vector3(0.22f, 2.48f, -5.22f);
        tailRotorPivot = tr.transform;
        MakePart(PrimitiveType.Cube, "TailBladeA", tr.transform, Vector3.zero, new Vector3(0.05f, 1.55f, 0.14f), Quaternion.identity, accentMat);
        MakePart(PrimitiveType.Cube, "TailBladeB", tr.transform, Vector3.zero, new Vector3(0.05f, 0.14f, 1.55f), Quaternion.identity, accentMat);
    }

    private static GameObject MakePartWithReturn(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool disableShadows = false)
    {
        GameObject o = GameObject.CreatePrimitive(type);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localRotation = rot;
        o.transform.localScale = scale;
        Destroy(o.GetComponent<Collider>());
        Renderer r = o.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            if (disableShadows)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
        return o;
    }

    private void AddRendererIfPresent(GameObject go)
    {
        if (go == null) return;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) exteriorHullRenderers.Add(r);
    }

    private static GameObject MakeStrutBetween(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
    {
        Vector3 delta = b - a;
        float len = delta.magnitude;
        if (len < 0.001f) return null;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, delta / len);
        return MakePartWithReturn(
            PrimitiveType.Cylinder,
            name,
            parent,
            (a + b) * 0.5f,
            new Vector3(radius * 2f, len * 0.5f, radius * 2f),
            rot,
            mat,
            true);
    }

    private void BuildPilotCockpitInterior()
    {
        if (visualPivot == null) return;
        cockpitInteriorRoot = new GameObject("UH60M_PilotCockpitInterior");
        cockpitInteriorRoot.transform.SetParent(visualPivot, false);
        Transform cp = cockpitInteriorRoot.transform;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material armorMat = new Material(sh) { color = new Color(0.11f, 0.13f, 0.12f) };
        if (armorMat.HasProperty("_Metallic")) armorMat.SetFloat("_Metallic", 0.40f);
        if (armorMat.HasProperty("_Smoothness")) armorMat.SetFloat("_Smoothness", 0.34f);

        Material darkMetalMat = new Material(sh) { color = new Color(0.06f, 0.07f, 0.08f) };
        if (darkMetalMat.HasProperty("_Metallic")) darkMetalMat.SetFloat("_Metallic", 0.78f);
        if (darkMetalMat.HasProperty("_Smoothness")) darkMetalMat.SetFloat("_Smoothness", 0.50f);

        Material mfdScreenMat = new Material(sh) { color = new Color(0.06f, 0.22f, 0.14f) };
        mfdScreenMat.EnableKeyword("_EMISSION");
        if (mfdScreenMat.HasProperty("_EmissionColor")) mfdScreenMat.SetColor("_EmissionColor", new Color(0.14f, 0.92f, 0.48f) * 1.35f);

        Material amberLedMat = new Material(sh) { color = new Color(0.85f, 0.50f, 0.10f) };
        amberLedMat.EnableKeyword("_EMISSION");
        if (amberLedMat.HasProperty("_EmissionColor")) amberLedMat.SetColor("_EmissionColor", new Color(1.0f, 0.62f, 0.12f) * 1.4f);

        Material clearGlassMat = CreateTransparentWindshieldMaterial(sh, new Color(0.28f, 0.72f, 0.86f, 0.032f));

        // 1. Faqat pilot ostidagi ixcham pol, yon boshqaruv panellari va 3D o'rindiq (oldingi pastki oyna butunlay ochiq):
        MakePartWithReturn(PrimitiveType.Cube, "CabinFloor", cp, new Vector3(0f, 0.78f, 4.02f), new Vector3(1.62f, 0.08f, 1.25f), Quaternion.identity, armorMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "SideConsole_L", cp, new Vector3(-0.76f, 1.18f, 4.62f), new Vector3(0.12f, 0.18f, 1.10f), Quaternion.identity, armorMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "SideConsole_R", cp, new Vector3(0.76f, 1.18f, 4.62f), new Vector3(0.12f, 0.18f, 1.10f), Quaternion.identity, armorMat, true);

        GameObject pilotSeatPrefab = Resources.Load<GameObject>("CockpitProps/sci-fi-pilot-seat");
        if (pilotSeatPrefab != null)
        {
            GameObject pilotSeat = RealisticPropHelper.SpawnFittedHorizontal(
                cp, "PilotSeat_Mint", pilotSeatPrefab, new Vector3(0.66f, 1.02f, 0.72f),
                new Vector3(0f, 0.80f, 4.20f), 0f,
                worldSpace: false, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SetShadowCasting(pilotSeat, ShadowCastingMode.Off);
        }
        else
        {
            MakePartWithReturn(PrimitiveType.Cube, "PilotSeatBack", cp, new Vector3(0f, 1.40f, 4.18f), new Vector3(0.56f, 0.95f, 0.14f), Quaternion.Euler(-8f, 0f, 0f), armorMat, true);
        }

        // 2. Pastga tushirilgan ixcham real 3D asboblar konsoli (ko'rish maydonini to'smaydigan Apache/gunship uslubi):
        MakePartWithReturn(PrimitiveType.Cube, "CompactAvionicsBase", cp, new Vector3(0f, 1.15f, 5.22f), new Vector3(0.64f, 0.14f, 0.26f), Quaternion.Euler(14f, 0f, 0f), armorMat, true);
        GameObject instPanelPrefab = Resources.Load<GameObject>("CockpitProps/airplane-cockpit-instrument-panel");
        if (instPanelPrefab != null)
        {
            GameObject avionicsPod = RealisticPropHelper.SpawnFittedHorizontal(
                cp, "CenterAvionicsPanel_Mint", instPanelPrefab, new Vector3(0.68f, 0.24f, 0.34f),
                new Vector3(0f, 1.22f, 5.26f), 0f,
                worldSpace: false, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SetShadowCasting(avionicsPod, ShadowCastingMode.Off);
        }
        MakePartWithReturn(PrimitiveType.Cube, "PilotMFD_L", cp, new Vector3(-0.18f, 1.27f, 5.10f), new Vector3(0.16f, 0.11f, 0.015f), Quaternion.Euler(-18f, 0f, 0f), mfdScreenMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "PilotMFD_R", cp, new Vector3(0.18f, 1.27f, 5.10f), new Vector3(0.16f, 0.11f, 0.015f), Quaternion.Euler(-18f, 0f, 0f), mfdScreenMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "CenterCautionStrip", cp, new Vector3(0f, 1.35f, 5.12f), new Vector3(0.16f, 0.024f, 0.015f), Quaternion.Euler(-18f, 0f, 0f), amberLedMat, true);
        MakePartWithReturn(PrimitiveType.Cylinder, "CyclicStickRod", cp, new Vector3(0f, 1.00f, 5.04f), new Vector3(0.036f, 0.22f, 0.036f), Quaternion.Euler(-14f, 0f, 0f), darkMetalMat, true);
        MakePartWithReturn(PrimitiveType.Cylinder, "CyclicStickGrip", cp, new Vector3(0f, 1.20f, 4.99f), new Vector3(0.052f, 0.075f, 0.052f), Quaternion.Euler(-22f, 0f, 0f), armorMat, true);

        // 3. Ingichka silindrsimon panoramali kabina karkasi (to'rtburchak devor va markaziy to'siqsiz):
        Vector3 topL = new Vector3(-0.62f, 2.74f, 4.54f);
        Vector3 topR = new Vector3(0.62f, 2.74f, 4.54f);
        Vector3 midL = new Vector3(-0.74f, 1.42f, 5.56f);
        Vector3 midR = new Vector3(0.74f, 1.42f, 5.56f);
        Vector3 chinL = new Vector3(-0.34f, 1.18f, 5.42f);
        Vector3 chinR = new Vector3(0.34f, 1.18f, 5.42f);
        Vector3 rearTopL = new Vector3(-0.68f, 2.74f, 3.96f);
        Vector3 rearTopR = new Vector3(0.68f, 2.74f, 3.96f);
        Vector3 rearBotL = new Vector3(-0.78f, 1.26f, 3.96f);
        Vector3 rearBotR = new Vector3(0.78f, 1.26f, 3.96f);

        MakeStrutBetween("CanopyStrut_L", cp, topL, midL, 0.022f, darkMetalMat);
        MakeStrutBetween("CanopyStrut_R", cp, topR, midR, 0.022f, darkMetalMat);
        MakeStrutBetween("ChinRail_L", cp, midL, chinL, 0.018f, darkMetalMat);
        MakeStrutBetween("ChinRail_R", cp, midR, chinR, 0.018f, darkMetalMat);
        MakeStrutBetween("SidePillarRear_L", cp, rearTopL, rearBotL, 0.024f, darkMetalMat);
        MakeStrutBetween("SidePillarRear_R", cp, rearTopR, rearBotR, 0.024f, darkMetalMat);
        MakeStrutBetween("RoofSideRail_L", cp, rearTopL, topL, 0.024f, darkMetalMat);
        MakeStrutBetween("RoofSideRail_R", cp, rearTopR, topR, 0.024f, darkMetalMat);
        MakeStrutBetween("CanopyBrow", cp, topL, topR, 0.026f, darkMetalMat);

        MakePartWithReturn(PrimitiveType.Cube, "OverheadConsole", cp, new Vector3(0f, 2.75f, 4.28f), new Vector3(0.48f, 0.045f, 0.42f), Quaternion.identity, armorMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "OverheadLedBar", cp, new Vector3(0f, 2.72f, 4.34f), new Vector3(0.34f, 0.012f, 0.04f), Quaternion.identity, amberLedMat, true);

        // 4. Juda tiniq panoramali kabina oynasi (old va yon shishalar):
        MakePartWithReturn(PrimitiveType.Cube, "FrontWindshieldGlass", cp, new Vector3(0f, 2.08f, 5.05f), new Vector3(1.28f, 1.62f, 0.01f), Quaternion.Euler(-37.7f, 0f, 0f), clearGlassMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "SideGlass_R", cp, new Vector3(0.74f, 2.02f, 4.55f), new Vector3(0.01f, 1.32f, 1.12f), Quaternion.identity, clearGlassMat, true);
        MakePartWithReturn(PrimitiveType.Cube, "SideGlass_L", cp, new Vector3(-0.74f, 2.02f, 4.55f), new Vector3(0.01f, 1.32f, 1.12f), Quaternion.identity, clearGlassMat, true);

        cockpitInteriorRoot.SetActive(false);
    }

    private static Material CreateTransparentWindshieldMaterial(Shader sh, Color tint)
    {
        Material mat = new Material(sh);
        mat.name = "HeliCockpitClearGlass";
        mat.color = tint;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.1f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.94f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private void ApplyCockpitViewState()
    {
        bool hideHull = IsFlying && (heliCameraMode == 0 || heliCameraMode == 1);
        bool showInterior = IsFlying && heliCameraMode == 0;
        for (int i = 0; i < exteriorHullRenderers.Count; i++)
        {
            if (exteriorHullRenderers[i] != null)
            {
                exteriorHullRenderers[i].enabled = true;
                exteriorHullRenderers[i].shadowCastingMode = hideHull
                    ? ShadowCastingMode.ShadowsOnly
                    : ShadowCastingMode.On;
            }
        }
        if (cockpitInteriorRoot != null)
        {
            cockpitInteriorRoot.SetActive(showInterior);
        }
        if (mainCam != null)
        {
            if (hideHull)
            {
                if (!hasSavedNearClip)
                {
                    savedNearClipPlane = mainCam.nearClipPlane;
                    hasSavedNearClip = true;
                }
                mainCam.nearClipPlane = 0.06f;
            }
            else if (hasSavedNearClip)
            {
                mainCam.nearClipPlane = savedNearClipPlane;
                hasSavedNearClip = false;
            }
        }
    }

    private static void MakePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        MakePartWithReturn(type, name, parent, pos, scale, rot, mat, false);
    }

    private static bool TryComputeBounds(GameObject root, out Bounds b)
    {
        return TronEnvironmentBuilder.TryComputeExactBounds(root, out b);
    }

    private bool TryGetPartLocalZ(Transform root, string keyword, out float localZ)
    {
        Bounds b = default;
        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null) continue;
            bool match = false;
            Transform cur = r.transform;
            while (cur != null)
            {
                if (cur.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) { match = true; break; }
                if (cur == root) break;
                cur = cur.parent;
            }
            if (!match && r.sharedMaterials != null)
            {
                for (int m = 0; m < r.sharedMaterials.Length; m++)
                {
                    if (r.sharedMaterials[m] != null && r.sharedMaterials[m].name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        match = true;
                        break;
                    }
                }
            }
            if (!match) continue;
            TronEnvironmentBuilder.EncapsulateTransformedBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref b, ref hasAny);
        }
        localZ = hasAny ? transform.InverseTransformPoint(b.center).z : 0f;
        return hasAny;
    }

    private static Texture ExtractDiffuseTexture(Material mat)
    {
        if (mat == null) return null;
        if (mat.mainTexture != null) return mat.mainTexture;
        string[] candidates = { "_BaseMap", "baseColorTexture", "diffuseTexture", "_MainTex" };
        for (int i = 0; i < candidates.Length; i++)
        {
            if (mat.HasProperty(candidates[i]))
            {
                Texture tex = mat.GetTexture(candidates[i]);
                if (tex != null) return tex;
            }
        }
        int[] texIds = mat.GetTexturePropertyNameIDs();
        for (int i = 0; i < texIds.Length; i++)
        {
            Texture tex = mat.GetTexture(texIds[i]);
            if (tex is Texture2D) return tex;
        }
        return null;
    }

    private Transform WrapRotorAtBoundsCenter(string pivotName, Transform rotorTransform)
    {
        bool hasB = TronEnvironmentBuilder.TryComputeExactBounds(rotorTransform.gameObject, out Bounds b);

        GameObject spinPivot = new GameObject(pivotName);
        spinPivot.transform.SetParent(visualPivot, false);
        spinPivot.transform.position = hasB ? b.center : rotorTransform.position;
        spinPivot.transform.rotation = transform.rotation;
        rotorTransform.SetParent(spinPivot.transform, true);
        return spinPivot.transform;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateProjectilesAndFx(dt);

        if (damageFlashTimer > 0f) damageFlashTimer = Mathf.Max(0f, damageFlashTimer - dt);
        if (radarLockWarnTimer > 0f) radarLockWarnTimer = Mathf.Max(0f, radarLockWarnTimer - dt);
        if (crashImpactCooldown > 0f) crashImpactCooldown = Mathf.Max(0f, crashImpactCooldown - dt);

        if (isWrecked)
        {
            wreckRespawnTimer -= dt;
            if (wreckRespawnTimer <= 0f)
            {
                RespawnFreshHelicopterAtHelipad();
            }
            return;
        }

        if (isCrashing)
        {
            UpdateCrashSequence(dt);
            return;
        }

        if (IsFlying && ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsLocalDead)
        {
            ExitHelicopter(true);
            return;
        }

        bool blocked = ArenaMatchManager.Instance != null &&
                       (ArenaMatchManager.Instance.IsPaused || ArenaMatchManager.Instance.IsLocalDead || ArenaMatchManager.Instance.IsOverlayOpen);
        if (blocked)
        {
            if (engineAudio != null && engineAudio.isPlaying) engineAudio.Pause();
            return;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (!IsFlying)
        {
            float parkGroundY = SampleSupportHeight(transform.position);
            if (transform.position.y > parkGroundY + 0.01f)
            {
                unmannedFallVel = Mathf.Min(unmannedFallVel + 12f * dt, 10f);
                Vector3 p = transform.position;
                p.y = Mathf.Max(parkGroundY, p.y - unmannedFallVel * dt);
                transform.position = p;
            }
            else
            {
                unmannedFallVel = 0f;
            }

            // Helipadda turgan shikastlangan vertolyot asta-sekin ta'mirlanadi:
            if (currentHullHealth < maxHullHealth && (transform.position - spawnHomePos).sqrMagnitude <= 16f * 16f)
            {
                currentHullHealth = Mathf.Min(maxHullHealth, currentHullHealth + 26f * dt);
                UpdateDamageSmokeAndFireVfx();
            }

            // Parvozdan chiqgandan keyin rotor sekin to'xtaydi:
            if (rotorRpm01 > 0.001f)
            {
                rotorRpm01 = Mathf.MoveTowards(rotorRpm01, 0f, dt * 0.35f);
                SpinRotors(dt);
            }

            if (playerTransform == null) return;
            float dSq = (playerTransform.position - transform.position).sqrMagnitude;
            isFocused = dSq <= 6.2f * 6.2f;
            if (isFocused && kb != null && kb.eKey.wasPressedThisFrame)
            {
                EnterHelicopter();
            }
            return;
        }

        UpdateIncomingMissileRwr(dt);

        // Helipadga qo'nib turganda asta-sekin ta'mirlash:
        if (currentHullHealth < maxHullHealth &&
            GetAltitudeAboveGround() <= 1.25f &&
            worldVelocity.sqrMagnitude <= 4.0f &&
            (transform.position - spawnHomePos).sqrMagnitude <= 16f * 16f)
        {
            currentHullHealth = Mathf.Min(maxHullHealth, currentHullHealth + 22f * dt);
            UpdateDamageSmokeAndFireVfx();
        }

        shadowDistanceUpdateTimer -= dt;
        if (shadowDistanceUpdateTimer <= 0f)
        {
            shadowDistanceUpdateTimer = 0.25f;
            UpdateFlyingShadowDistance();
        }

        if (engineAudio != null && !engineAudio.isPlaying) engineAudio.UnPause();
        if (landHintTimer > 0f) landHintTimer -= dt;
        if (hitmarkerTimer > 0f) hitmarkerTimer = Mathf.Max(0f, hitmarkerTimer - dt);
        if (cannonCooldown > 0f) cannonCooldown -= dt;
        if (rocketCooldown > 0f) rocketCooldown -= dt;
        if (muzzleLight != null && muzzleLight.intensity > 0f)
        {
            muzzleLight.intensity = Mathf.MoveTowards(muzzleLight.intensity, 0f, dt * 45f);
        }

        if (rocketAmmo < MaxRocketAmmo)
        {
            rocketReloadTimer += dt;
            if (rocketReloadTimer >= 1.55f)
            {
                rocketReloadTimer = 0f;
                rocketAmmo++;
            }
        }

        if (kb != null && kb.eKey.wasPressedThisFrame)
        {
            float groundDist = GetAltitudeAboveGround();
            if (groundDist <= 3.0f && worldVelocity.magnitude < 8.5f)
            {
                ExitHelicopter(false);
                return;
            }
            landHintTimer = 2.0f;
        }

        rotorRpm01 = Mathf.MoveTowards(rotorRpm01, 1f, dt * 0.85f);
        SpinRotors(dt);

        // O'yinchi vertolyotni ham boshqaradi, ham qurollardan o'zi o'q uzadi (ekipaj avtomatik otmaydi!):
        bool playerWantsCannon = mouse != null && mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked && rotorRpm01 > 0.45f;
        crewFiringWeapons = playerWantsCannon;

        bool firingNow = crewFiringWeapons && rotorRpm01 > 0.45f;
        float targetSpinSpeed = firingNow ? 2800f : 0f;
        barrelSpinSpeed = Mathf.MoveTowards(barrelSpinSpeed, targetSpinSpeed, dt * (firingNow ? 9600f : 2400f));
        if (barrelSpinSpeed > 0.5f)
        {
            barrelSpinDeg = (barrelSpinDeg + barrelSpinSpeed * dt) % 360f;
            if (barrelSpinGroupL != null) barrelSpinGroupL.localRotation = Quaternion.Euler(0f, 0f, barrelSpinDeg);
            if (barrelSpinGroupR != null) barrelSpinGroupR.localRotation = Quaternion.Euler(0f, 0f, -barrelSpinDeg);
        }

        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            // [V]: 2 (TASHQI JANGOVAR) -> 1 (OPTIK NISHONCHI TADS) -> 0 (KABINA) -> qayta 2
            heliCameraMode = heliCameraMode == 2 ? 1 : (heliCameraMode == 1 ? 0 : 2);
            ApplyCockpitViewState();
        }

        // [X] yoki [F] — issiqlik tuzoqlari (Thermal Flares) tashlab kelayotgan SAM raketalarini chalg'itish!
        if (flareCooldown > 0f) flareCooldown = Mathf.Max(0f, flareCooldown - dt);
        if (kb != null && (kb.xKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame) && flareCooldown <= 0f && flareSalvoPairsLeft <= 0)
        {
            flareCooldown = 4.5f;
            flareSalvoPairsLeft = 5;
            flareSalvoTimer = 0f;
        }
        UpdateFlareDispenser(dt);
        UpdateRotorDownwashDust(dt);

        combatFocusActive = kb != null && kb.leftShiftKey.isPressed;
        bool gunnerOpticView = heliCameraMode == 1;
        bool cockpitView = heliCameraMode == 0;

        float fwd = 0f;
        float strafe = 0f;
        float rudderExtra = 0f;
        float verticalInput = 0f;
        if (kb != null)
        {
            if (kb.wKey.isPressed) fwd += 1f;
            if (kb.sKey.isPressed) fwd -= 1f;
            if (kb.dKey.isPressed) strafe += 1f;
            if (kb.aKey.isPressed) strafe -= 1f;
            if (kb.qKey.isPressed) rudderExtra -= 1f;
            if (kb.zKey.isPressed) rudderExtra += 1f;
            if (kb.spaceKey.isPressed) verticalInput += 1f;
            if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) verticalInput -= 1f;
        }

        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 md = mouse.delta.ReadValue();
            float sens = combatFocusActive ? (gunnerOpticView ? 0.042f : 0.062f) : (gunnerOpticView ? 0.085f : 0.115f);
            float minPitchOff = gunnerOpticView ? -32f : -28f;
            float maxPitchOff = gunnerOpticView ? 76f : (cockpitView ? 62f : 68f);
            desiredAimYawDeg = (desiredAimYawDeg + md.x * sens) % 360f;
            aimPitchOffset = Mathf.Clamp(aimPitchOffset - md.y * (sens * 0.92f), minPitchOff, maxPitchOff);
        }
        if (Mathf.Abs(rudderExtra) > 0.01f)
        {
            desiredAimYawDeg = (desiredAimYawDeg + rudderExtra * 96f * dt) % 360f;
        }

        // 360° erkin sichqoncha nishoni + vertolyot korpusini silliq va tez nishon tomonga burish:
        float yawErr = Mathf.DeltaAngle(transform.eulerAngles.y, desiredAimYawDeg);
        float maxTurnDegSec = combatFocusActive ? 115f : 148f;
        float yawAlignStep = Mathf.Clamp(yawErr * dt * (combatFocusActive ? 4.4f : 5.6f), -maxTurnDegSec * dt, maxTurnDegSec * dt);
        transform.Rotate(Vector3.up, yawAlignStep, Space.World);
        aimYawOffset = Mathf.DeltaAngle(transform.eulerAngles.y, desiredAimYawDeg);

        // [W/S] oldinga/orqaga + [A/D] taktik yonbosh strafe (dushman atrofida aylanib otish va raketadan qochish uchun!):
        float liftFactor = Mathf.SmoothStep(0f, 1f, rotorRpm01);
        float maxHorizSpeed = combatFocusActive ? 24f : 44f;
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        Vector3 flatRight = new Vector3(transform.right.x, 0f, transform.right.z).normalized;
        Vector3 moveWish = flatForward * fwd + flatRight * strafe;
        if (moveWish.sqrMagnitude > 1f) moveWish.Normalize();
        Vector3 targetHoriz = moveWish * (maxHorizSpeed * liftFactor);
        // [Shift] bosilganda Auto-Hover barqarorlashtirgichi siljishni darhol to'xtatib, snayperday aniq otishga yordam beradi:
        float accelRate = moveWish.sqrMagnitude > 0.01f
            ? (combatFocusActive ? 3.8f : 3.4f)
            : (combatFocusActive ? 6.4f : 2.9f);
        worldVelocity.x = Mathf.Lerp(worldVelocity.x, targetHoriz.x, dt * accelRate);
        worldVelocity.z = Mathf.Lerp(worldVelocity.z, targetHoriz.z, dt * accelRate);

        float targetVy = verticalInput * 18.5f * liftFactor;
        float currentGroundY = SampleSupportHeight(transform.position);
        if (verticalInput <= 0f && moveWish.sqrMagnitude < 0.01f && (transform.position.y - currentGroundY) <= 1.35f && worldVelocity.y <= 0.15f)
        {
            targetVy = Mathf.Min(targetVy, -2.6f);
        }
        worldVelocity.y = Mathf.Lerp(worldVelocity.y, targetVy, dt * (Mathf.Abs(verticalInput) > 0.01f ? 4.4f : 5.2f));

        Vector3 nextPos = transform.position + worldVelocity * dt;
        nextPos.x = Mathf.Clamp(nextPos.x, flightBounds.xMin, flightBounds.xMax);
        nextPos.z = Mathf.Clamp(nextPos.z, flightBounds.yMin, flightBounds.yMax);

        float groundY = SampleSupportHeight(nextPos);
        if (nextPos.y <= groundY + 0.02f)
        {
            nextPos.y = groundY;
            if (worldVelocity.y < 0f) worldVelocity.y = 0f;
            worldVelocity.x = Mathf.Lerp(worldVelocity.x, 0f, dt * 4f);
            worldVelocity.z = Mathf.Lerp(worldVelocity.z, 0f, dt * 4f);
        }
        nextPos.y = Mathf.Min(nextPos.y, 96f);
        nextPos = ResolveBuildingCollision(nextPos);
        if (isCrashing || isWrecked) return;
        transform.position = nextPos;

        if (playerTransform != null)
        {
            playerTransform.position = transform.position + Vector3.up * 1.2f;
        }
        if (playerCamRig != null && playerCamRig.fpsHandsRoot != null && playerCamRig.fpsHandsRoot.activeSelf)
        {
            playerCamRig.fpsHandsRoot.SetActive(false);
        }

        // Haqiqiy jangovar vertolyot qiyshayishi (oldinga/orqaga pitch + strafe/burilishda tabiiy bank):
        float altNow = Mathf.Max(0f, nextPos.y - groundY);
        float airborneBlend = Mathf.Clamp01((altNow - 0.8f) / 2.8f);
        float fwdLocalSpd = Vector3.Dot(worldVelocity, flatForward);
        float rightLocalSpd = Vector3.Dot(worldVelocity, flatRight);
        float aimBodyPitch = Mathf.Clamp(aimPitchOffset * 0.36f, -12f, 22f);
        float targetPitch = Mathf.Clamp((aimBodyPitch + (fwdLocalSpd / 32f) * 14f) * airborneBlend, -20f, 34f);
        float targetRoll = Mathf.Clamp((-(rightLocalSpd / 28f) * 20f - Mathf.Clamp(aimYawOffset * 0.22f, -12f, 12f)) * airborneBlend, -26f, 26f);
        pitchAngleDeg = Mathf.Lerp(pitchAngleDeg, targetPitch, dt * 6.0f);
        rollAngleDeg = Mathf.Lerp(rollAngleDeg, targetRoll, dt * 6.0f);
        if (visualPivot != null)
        {
            visualPivot.localRotation = Quaternion.Euler(pitchAngleDeg, 0f, rollAngleDeg);
        }

        if (engineAudio != null && engineAudio.clip != null)
        {
            if (!engineAudio.isPlaying) engineAudio.Play();
            float thrustNorm = Mathf.Clamp01(moveWish.magnitude * 0.45f + Mathf.Abs(verticalInput) * 0.4f + (worldVelocity.magnitude / 38f) * 0.4f);
            float sputter = activeDamageVfxTier >= 2 ? Mathf.Sin(Time.time * 24f) * 0.09f : 0f;
            engineAudio.pitch = Mathf.Lerp(0.68f, 1.28f, rotorRpm01 * (0.72f + thrustNorm * 0.28f)) + sputter;
            engineAudio.volume = Mathf.Lerp(0.28f, 0.72f, rotorRpm01 * (0.65f + thrustNorm * 0.35f));
        }

        if (activeDamageVfxTier >= 2)
        {
            PlayerCameraRig.AddCameraShake(0.014f);
        }

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleFlashGo != null) muzzleFlashGo.SetActive(false);
        }
        if (muzzleFlashTimerL > 0f)
        {
            muzzleFlashTimerL -= dt;
            if (muzzleFlashTimerL <= 0f && muzzleFlashL != null) muzzleFlashL.SetActive(false);
        }
        if (muzzleFlashTimerR > 0f)
        {
            muzzleFlashTimerR -= dt;
            if (muzzleFlashTimerR <= 0f && muzzleFlashR != null) muzzleFlashR.SetActive(false);
        }

        if (mainCam != null)
        {
            heliCamYawDeg = Mathf.LerpAngle(heliCamYawDeg, desiredAimYawDeg, dt * 22f);
            Vector3 exactLookDir = Quaternion.Euler(aimPitchOffset, heliCamYawDeg, 0f) * Vector3.forward;

            if (cockpitView)
            {
                Vector3 cockpitWorldPos = visualPivot != null
                    ? visualPivot.TransformPoint(CockpitEyeLocalPos)
                    : transform.TransformPoint(CockpitEyeLocalPos);
                cockpitWorldPos.y = Mathf.Max(cockpitWorldPos.y, groundY + 0.65f);
                mainCam.transform.position = cockpitWorldPos;
                mainCam.transform.rotation = Quaternion.LookRotation(exactLookDir) * Quaternion.Euler(0f, 0f, rollAngleDeg * 0.22f);
                float targetFov = combatFocusActive ? 34f : 74f;
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, targetFov, dt * 11f);
            }
            else if (gunnerOpticView)
            {
                // Apache TADS burun osti jangovar optik kamerasi (100% ochiq ko'rish maydoni, 2.4x Zoom!):
                Vector3 opticPos = visualPivot != null
                    ? visualPivot.TransformPoint(GunnerOpticLocalPos)
                    : transform.TransformPoint(GunnerOpticLocalPos);
                opticPos.y = Mathf.Max(opticPos.y, groundY + 0.55f);
                mainCam.transform.position = opticPos;
                mainCam.transform.rotation = Quaternion.LookRotation(exactLookDir);
                float targetFov = combatFocusActive ? 24f : 56f;
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, targetFov, dt * 12f);
            }
            else
            {
                // To'liq tashqi jangovar kamera: vertolyot ekranning pastki qismida to'liq ko'rinadi, markaziy nishon esa 100% OCHIQ!
                Vector3 orbitPivot = transform.position + Vector3.up * 3.85f;
                float wantDist = combatFocusActive ? 11.2f : 14.4f;
                Vector3 backDir = -exactLookDir;
                Vector3 desiredCam = orbitPivot + backDir * wantDist + Vector3.up * 1.15f;

                // Bino devorining ichiga kirib qolmaslik uchun kamera to'siq tekshiruvi:
                Vector3 camVec = desiredCam - orbitPivot;
                float camLen = camVec.magnitude;
                if (camLen > 1f)
                {
                    int cHits = Physics.RaycastNonAlloc(orbitPivot, camVec / camLen, aimHitBuf, camLen, ~0, QueryTriggerInteraction.Ignore);
                    float closestWall = camLen;
                    for (int h = 0; h < cHits; h++)
                    {
                        Collider col = aimHitBuf[h].collider;
                        if (col == null || col == heliCollider || col.transform.IsChildOf(transform)) continue;
                        if (playerTransform != null && (col.transform == playerTransform || col.transform.IsChildOf(playerTransform))) continue;
                        if (col.GetComponentInParent<ArenaBotAgent>() != null || col.GetComponentInParent<LabMonsterAgent>() != null) continue;
                        if (aimHitBuf[h].distance > 2.8f && aimHitBuf[h].distance < closestWall)
                        {
                            closestWall = aimHitBuf[h].distance - 0.55f;
                        }
                    }
                    desiredCam = orbitPivot + (camVec / camLen) * Mathf.Max(3.6f, closestWall);
                }

                float camGround = SampleSupportHeight(desiredCam);
                if (desiredCam.y < camGround + 1.5f) desiredCam.y = camGround + 1.5f;

                mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desiredCam, dt * 15f);
                mainCam.transform.rotation = Quaternion.LookRotation(exactLookDir);
                float targetFov = combatFocusActive ? 42f : 68f;
                mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, targetFov, dt * 10f);
            }
            UpdateAimPrediction();
        }

        // O'YINCHI QO'LDA O'Q UZISHI: [LMB] = 30mm qanot pulemyotlari (lead-assist), [RMB] bosib turish = Hydra-70 boshqariluvchi raketa salpi:
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked && rotorRpm01 > 0.45f)
        {
            Vector3 playerAimTarget = GetResolvedPlayerAimPoint(forCannon: true);
            if (mouse.leftButton.isPressed && cannonCooldown <= 0f)
            {
                FireCannonAtWorldPoint(playerAimTarget, isCiwsIntercept: false);
            }
            if (mouse.rightButton.isPressed && rocketCooldown <= 0f && rocketAmmo > 0)
            {
                FireRocketAtWorldPoint(GetResolvedPlayerAimPoint(forCannon: false), softLockTransform, softLockAimOffset);
            }
        }
    }

    private void SpinRotors(float dt)
    {
        float deg = dt * Mathf.Lerp(0f, 1480f, rotorRpm01);
        mainRotorDeg = (mainRotorDeg + deg) % 360f;
        tailRotorDeg = (tailRotorDeg + deg * 1.45f) % 360f;
        if (mainRotorPivot != null) mainRotorPivot.localRotation = Quaternion.Euler(0f, mainRotorDeg, 0f);
        if (tailRotorPivot != null) tailRotorPivot.localRotation = Quaternion.Euler(tailRotorDeg, 0f, 0f);
    }

    private float SampleSupportHeight(Vector3 pos)
    {
        int count = Physics.RaycastNonAlloc(new Vector3(pos.x, pos.y + 1.2f, pos.z), Vector3.down, aimHitBuf, 90f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = 0f;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = aimHitBuf[i];
            Collider c = hit.collider;
            if (c == null || c == heliCollider || c.gameObject.layer == 2 || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
            if (hit.normal.y < 0.65f) continue;
            if (c.GetComponent<BotHitbox>() != null ||
                c.GetComponent<LabMonsterHitbox>() != null ||
                c.GetComponent<RemotePlayerHitbox>() != null ||
                c.GetComponentInParent<ArenaBotAgent>() != null ||
                c.GetComponentInParent<LabMonsterAgent>() != null)
            {
                continue;
            }
            if (hit.point.y > bestY) bestY = hit.point.y;
        }
        return bestY;
    }

    private float GetAltitudeAboveGround()
    {
        float groundY = SampleSupportHeight(transform.position);
        return Mathf.Max(0f, transform.position.y - groundY);
    }

    private Vector3 ResolveBuildingCollision(Vector3 pos)
    {
        if (heliCollider == null) return pos;
        int count = Physics.OverlapSphereNonAlloc(pos + Vector3.up * 1.6f, 2.5f, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = overlapBuf[i];
            if (other == null || other == heliCollider || other.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (other.transform == playerTransform || other.transform.IsChildOf(playerTransform))) continue;
            if (other.bounds.max.y <= pos.y + 0.35f) continue;

            if (Physics.ComputePenetration(
                    heliCollider, pos, transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 dir, out float dist))
            {
                if (pos.y <= SampleSupportHeight(pos) + 1.5f)
                {
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.001f) dir.Normalize();
                }
                pos += dir * (dist + 0.04f);
                float into = Vector3.Dot(worldVelocity, dir);
                if (into < 0f)
                {
                    worldVelocity -= dir * into;
                }
            }
        }
        return pos;
    }

    private void UpdateAimPrediction()
    {
        hasPredictedHit = false;
        hasLockedEnemyTarget = false;
        softLockTransform = null;
        softLockAimOffset = Vector3.zero;
        softLockVelocity = Vector3.zero;
        lockedTargetLabel = string.Empty;
        lockedTargetHp01 = -1f;
        lockedTargetDist = 0f;
        if (mainCam == null) return;

        Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int count = Physics.RaycastNonAlloc(centerRay, aimHitBuf, 340f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        Collider bestCol = null;
        Vector3 bestPt = Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = aimHitBuf[i];
            Collider c = hit.collider;
            if (c == null || c == heliCollider || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
            if (hit.distance > 4f && hit.distance < bestDist)
            {
                bestDist = hit.distance;
                bestCol = c;
                bestPt = hit.point;
            }
        }

        if (bestCol != null)
        {
            hasPredictedHit = true;
            predictedHitPoint = bestPt;
            lockedTargetDist = bestDist;

            EnemyAttackHelicopter directHeli = bestCol.GetComponentInParent<EnemyAttackHelicopter>();
            if (directHeli != null && !directHeli.IsDestroyed && !directHeli.IsCrashing)
            {
                hasLockedEnemyTarget = true;
                softLockTransform = directHeli.transform;
                softLockAimOffset = directHeli.GetCenterWorldPos() - directHeli.transform.position;
                softLockVelocity = directHeli.Velocity;
                lockedTargetLabel = "KOBRA-01";
                lockedTargetHp01 = Mathf.Clamp01(directHeli.CurrentHealth / Mathf.Max(1f, directHeli.MaxHealth));
                return;
            }
            AutomatedSentryTurret directTurret = bestCol.GetComponentInParent<AutomatedSentryTurret>();
            if (directTurret != null && !directTurret.IsDestroyed && !directTurret.IsAllied)
            {
                hasLockedEnemyTarget = true;
                softLockTransform = directTurret.transform;
                softLockAimOffset = Vector3.up * 1.15f;
                lockedTargetLabel = directTurret.HasAntiAirMissiles ? "SAM-TUREL" : "AVTO-TUREL";
                return;
            }
            FlyingCombatDrone directDrone = bestCol.GetComponentInParent<FlyingCombatDrone>();
            if (directDrone != null && !directDrone.IsDestroyed)
            {
                hasLockedEnemyTarget = true;
                softLockTransform = directDrone.transform;
                lockedTargetLabel = "JANGOVAR DRON";
                return;
            }
            LabMonsterAgent zombie = bestCol.GetComponentInParent<LabMonsterAgent>();
            if (zombie != null && !zombie.IsDead)
            {
                hasLockedEnemyTarget = true;
                softLockTransform = zombie.transform;
                softLockAimOffset = Vector3.up * 1.35f;
                lockedTargetLabel = zombie.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut ? "TITAN" : "MUTANT";
                return;
            }
            ArenaBotAgent bot = bestCol.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead)
            {
                hasLockedEnemyTarget = true;
                softLockTransform = bot.transform;
                softLockAimOffset = Vector3.up * 1.25f;
                lockedTargetLabel = "DUSHMAN";
                return;
            }
            IDamageable dmgTarget = bestCol.GetComponent<IDamageable>() ?? bestCol.GetComponentInParent<IDamageable>();
            if (dmgTarget != null)
            {
                hasLockedEnemyTarget = true;
                lockedTargetLabel = "NISHON";
                return;
            }
        }

        // Aqlli Soft-Lock (nishon markazidan 6.2° konus ichidagi eng yaqin tirik tahdidni avtomatik qulflash):
        Vector3 camPos = centerRay.origin;
        Vector3 camFwd = centerRay.direction;
        float minCos = Mathf.Cos((combatFocusActive ? 5.2f : 6.4f) * Mathf.Deg2Rad);
        float bestLockScore = float.MaxValue;

        void ConsiderSoftLock(Transform tr, Vector3 aimOff, Vector3 vel, string label, float hp01, float priorityWeight)
        {
            if (tr == null) return;
            Vector3 pt = tr.position + aimOff;
            Vector3 to = pt - camPos;
            float d = to.magnitude;
            if (d < 8f || d > 250f) return;
            float dot = Vector3.Dot(to / d, camFwd);
            if (dot < minCos) return;
            if (hasPredictedHit && d > bestDist + 6f) return; // Bino ortidagi nishonni qulflamaslik
            float angPenalty = (1f - dot) * 4200f;
            float score = (angPenalty + d * 0.25f) * priorityWeight;
            if (score < bestLockScore)
            {
                bestLockScore = score;
                hasLockedEnemyTarget = true;
                softLockTransform = tr;
                softLockAimOffset = aimOff;
                softLockVelocity = vel;
                lockedTargetLabel = label;
                lockedTargetHp01 = hp01;
                lockedTargetDist = d;
            }
        }

        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter h = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (h == null || h.IsDestroyed || h.IsCrashing) continue;
            ConsiderSoftLock(h.transform, h.GetCenterWorldPos() - h.transform.position, h.Velocity, "KOBRA-01",
                Mathf.Clamp01(h.CurrentHealth / Mathf.Max(1f, h.MaxHealth)), 0.55f);
        }
        for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
        {
            HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
            if (m == null || !m.IsActive) continue;
            ConsiderSoftLock(m.transform, Vector3.zero, m.Velocity, "SAM RAKETA", -1f, 0.45f);
        }
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            ConsiderSoftLock(t.transform, Vector3.up * 1.15f, Vector3.zero, t.HasAntiAirMissiles ? "SAM-TUREL" : "AVTO-TUREL", -1f, 0.72f);
        }
        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone dr = FlyingCombatDrone.ActiveDrones[i];
            if (dr == null || dr.IsDestroyed) continue;
            ConsiderSoftLock(dr.transform, Vector3.zero, Vector3.zero, "JANGOVAR DRON", -1f, 0.78f);
        }
        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.gameObject.activeInHierarchy) continue;
            ConsiderSoftLock(b.transform, Vector3.up * 1.25f, Vector3.zero, "DUSHMAN", -1f, 1.0f);
        }
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            ConsiderSoftLock(m.transform, Vector3.up * 1.35f, Vector3.zero,
                m.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut ? "TITAN" : "MUTANT", -1f, 1.05f);
        }
    }

    private Vector3 GetResolvedPlayerAimPoint(bool forCannon)
    {
        if (softLockTransform != null)
        {
            Vector3 targetPt = softLockTransform.position + softLockAimOffset;
            if (forCannon && softLockVelocity.sqrMagnitude > 0.25f)
            {
                float d = Vector3.Distance(GetCenterWorldPos(), targetPt);
                targetPt += softLockVelocity * Mathf.Clamp(d / 285f, 0.02f, 0.45f) * 0.75f;
            }
            return targetPt;
        }
        if (hasPredictedHit) return predictedHitPoint;
        if (mainCam != null) return mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).GetPoint(200f);
        return transform.position + transform.forward * 140f;
    }

    private void RegisterHeliHit(bool killed)
    {
        hitmarkerTimer = killed ? 0.28f : 0.16f;
        hitmarkerWasKill = killed || (hitmarkerWasKill && hitmarkerTimer > 0.12f);
        if (weaponAudio != null && Time.time >= nextHitmarkerSfxTime)
        {
            nextHitmarkerSfxTime = Time.time + 0.065f;
            AudioClip clip = TacticalAudioBank.GetHitmarkerClip(killed);
            if (clip != null)
            {
                weaponAudio.pitch = killed ? 1.08f : 1.0f;
                weaponAudio.PlayOneShot(clip, killed ? 0.55f : 0.34f);
            }
        }
    }

    private Vector3 GetAimWorldDirection(Vector3 origin)
    {
        if (mainCam == null) return transform.forward;
        if (hasPredictedHit)
        {
            return (predictedHitPoint - origin).normalized;
        }
        Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        return (centerRay.origin + centerRay.direction * 180f - origin).normalized;
    }

    private void BuildHeliWingWeaponPods()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material gunMetal = new Material(sh) { color = new Color(0.14f, 0.15f, 0.17f) };
        if (gunMetal.HasProperty("_Metallic")) gunMetal.SetFloat("_Metallic", 0.78f);
        if (gunMetal.HasProperty("_Smoothness")) gunMetal.SetFloat("_Smoothness", 0.46f);

        Material barrelSteel = new Material(sh) { color = new Color(0.22f, 0.24f, 0.27f) };
        if (barrelSteel.HasProperty("_Metallic")) barrelSteel.SetFloat("_Metallic", 0.88f);
        if (barrelSteel.HasProperty("_Smoothness")) barrelSteel.SetFloat("_Smoothness", 0.58f);

        Material olivePod = new Material(sh) { color = new Color(0.22f, 0.25f, 0.20f) };
        Material warheadMat = new Material(sh) { color = new Color(0.76f, 0.30f, 0.12f) };

        Material flashMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? sh)
        {
            color = new Color(1.0f, 0.86f, 0.35f)
        };
        if (flashMat.HasProperty("_BaseColor")) flashMat.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.35f));

        for (int s = 0; s < 2; s++)
        {
            float sign = s == 0 ? -1f : 1f;
            GameObject pod = new GameObject(s == 0 ? "HeliWeaponPod_L" : "HeliWeaponPod_R");
            pod.transform.SetParent(visualPivot, false);
            pod.transform.localPosition = new Vector3(sign * 2.08f, 1.42f, 2.95f);

            // Qanot piloni + M134/GAU-19 korpusi + Hydra-70 raketa bloki:
            MakePart(PrimitiveType.Cube, "PylonStrut", pod.transform, new Vector3(-sign * 0.44f, 0.14f, -0.55f), new Vector3(0.95f, 0.14f, 1.35f), Quaternion.identity, olivePod);
            MakePart(PrimitiveType.Cylinder, "CannonPodHousing", pod.transform, new Vector3(0f, 0f, 0.05f), new Vector3(0.32f, 0.58f, 0.32f), Quaternion.Euler(90f, 0f, 0f), gunMetal);

            // 6 stvolli aylanuvchi Gatling bloki:
            GameObject spinGrp = new GameObject(s == 0 ? "GatlingBarrels_L" : "GatlingBarrels_R");
            spinGrp.transform.SetParent(pod.transform, false);
            spinGrp.transform.localPosition = new Vector3(0f, 0f, 0.52f);
            for (int b = 0; b < 6; b++)
            {
                float ang = b * 60f * Mathf.Deg2Rad;
                Vector3 bPos = new Vector3(Mathf.Cos(ang) * 0.088f, Mathf.Sin(ang) * 0.088f, 0.65f);
                MakePart(PrimitiveType.Cylinder, $"Barrel_{b}", spinGrp.transform, bPos, new Vector3(0.036f, 0.68f, 0.036f), Quaternion.Euler(90f, 0f, 0f), barrelSteel);
            }
            MakePart(PrimitiveType.Cylinder, "ClampMid", spinGrp.transform, new Vector3(0f, 0f, 0.65f), new Vector3(0.24f, 0.05f, 0.24f), Quaternion.Euler(90f, 0f, 0f), gunMetal);
            MakePart(PrimitiveType.Cylinder, "ClampTip", spinGrp.transform, new Vector3(0f, 0f, 1.24f), new Vector3(0.24f, 0.055f, 0.24f), Quaternion.Euler(90f, 0f, 0f), gunMetal);

            // Hydra-70 ko'p stvolli raketa bloki:
            MakePart(PrimitiveType.Cylinder, "RocketLauncherTube", pod.transform, new Vector3(sign * 0.38f, -0.06f, 0.05f), new Vector3(0.42f, 0.85f, 0.42f), Quaternion.Euler(90f, 0f, 0f), olivePod);
            for (int r = 0; r < 6; r++)
            {
                float rang = r * 60f * Mathf.Deg2Rad;
                Vector3 tipPos = new Vector3(sign * 0.38f + Mathf.Cos(rang) * 0.11f, -0.06f + Mathf.Sin(rang) * 0.11f, 0.90f);
                MakePart(PrimitiveType.Cylinder, $"RocketTip_{r}", pod.transform, tipPos, new Vector3(0.07f, 0.03f, 0.07f), Quaternion.Euler(90f, 0f, 0f), warheadMat);
            }

            GameObject muz = new GameObject(s == 0 ? "WingMuzzle_L" : "WingMuzzle_R");
            muz.transform.SetParent(pod.transform, false);
            muz.transform.localPosition = new Vector3(0f, 0f, 1.92f);

            GameObject flashRoot = new GameObject(s == 0 ? "WingFlash_L" : "WingFlash_R");
            flashRoot.transform.SetParent(muz.transform, false);
            MakePart(PrimitiveType.Sphere, "Core", flashRoot.transform, Vector3.zero, new Vector3(0.28f, 0.28f, 0.42f), Quaternion.identity, flashMat);
            MakePart(PrimitiveType.Cube, "StarH", flashRoot.transform, new Vector3(0f, 0f, 0.24f), new Vector3(0.75f, 0.12f, 0.48f), Quaternion.identity, flashMat);
            MakePart(PrimitiveType.Cube, "StarV", flashRoot.transform, new Vector3(0f, 0f, 0.24f), new Vector3(0.12f, 0.75f, 0.48f), Quaternion.identity, flashMat);
            flashRoot.SetActive(false);

            if (s == 0)
            {
                barrelSpinGroupL = spinGrp.transform;
                cannonMuzzleLeft = muz.transform;
                muzzleFlashL = flashRoot;
            }
            else
            {
                barrelSpinGroupR = spinGrp.transform;
                cannonMuzzleRight = muz.transform;
                muzzleFlashR = flashRoot;
            }
        }
    }

    private void ClearCrewTarget()
    {
        crewTargetTransform = null;
        crewTargetMissile = null;
        crewTargetAirRocket = null;
        crewTargetHostileHeli = null;
        crewTargetTurret = null;
        crewTargetDrone = null;
        crewTargetBot = null;
        crewTargetMonster = null;
    }

    private bool IsCrewTargetValid()
    {
        if (crewTargetTransform == null) return false;
        if (crewTargetMissile != null) return crewTargetMissile.IsActive;
        if (crewTargetAirRocket != null) return crewTargetAirRocket.IsActive;
        if (crewTargetHostileHeli != null) return !crewTargetHostileHeli.IsDestroyed && !crewTargetHostileHeli.IsCrashing;
        if (crewTargetTurret != null) return !crewTargetTurret.IsDestroyed && !crewTargetTurret.IsAllied;
        if (crewTargetDrone != null) return !crewTargetDrone.IsDestroyed;
        if (crewTargetBot != null) return !crewTargetBot.IsDead && crewTargetBot.gameObject.activeInHierarchy;
        if (crewTargetMonster != null) return !crewTargetMonster.IsDead && crewTargetMonster.gameObject.activeInHierarchy;
        return false;
    }

    private Vector3 GetCrewTargetAimPoint()
    {
        Vector3 heliCenter = GetCenterWorldPos();
        if (crewTargetMissile != null)
        {
            float dist = Vector3.Distance(heliCenter, crewTargetMissile.transform.position);
            return crewTargetMissile.transform.position + crewTargetMissile.Velocity * Mathf.Clamp(dist / 245f, 0.02f, 0.22f);
        }
        if (crewTargetAirRocket != null)
        {
            float dist = Vector3.Distance(heliCenter, crewTargetAirRocket.transform.position);
            return crewTargetAirRocket.transform.position + crewTargetAirRocket.Velocity * Mathf.Clamp(dist / 245f, 0.02f, 0.22f);
        }
        if (crewTargetHostileHeli != null) return crewTargetHostileHeli.GetCenterWorldPos();
        if (crewTargetTurret != null) return crewTargetTurret.transform.position + Vector3.up * 1.15f;
        if (crewTargetDrone != null) return crewTargetDrone.transform.position;
        if (crewTargetBot != null) return crewTargetBot.transform.position + Vector3.up * 1.25f;
        if (crewTargetMonster != null) return crewTargetMonster.transform.position + Vector3.up * 1.35f;
        return transform.position + transform.forward * 45f;
    }

    private void UpdateCrewAutoWeapons(float dt)
    {
        crewFiringWeapons = false;
        if (!IsFlying || isCrashing || isWrecked || rotorRpm01 <= 0.50f) return;

        // 0-USTUVORLIK: Uchib kelayotgan SAM va havo raketalarini CIWS pulemyot bilan darhol havoda urib tushirish!
        bool hasMissileNow = (crewTargetMissile != null && crewTargetMissile.IsActive) || (crewTargetAirRocket != null && crewTargetAirRocket.IsActive);
        crewScanTimer -= dt;
        if (!hasMissileNow && crewScanTimer <= 0f)
        {
            AcquireCrewWeaponTarget();
            crewScanTimer = (crewTargetMissile != null || crewTargetAirRocket != null) ? 0.08f : 0.18f;
        }
        else if (!IsCrewTargetValid())
        {
            AcquireCrewWeaponTarget();
            crewScanTimer = 0.14f;
        }

        if (!IsCrewTargetValid()) return;

        bool isMissileThreat = crewTargetMissile != null || crewTargetAirRocket != null;
        Vector3 aimPt = GetCrewTargetAimPoint();
        Vector3 heliCenter = GetCenterWorldPos();
        Vector3 toTarget = aimPt - heliCenter;
        float dist = toTarget.magnitude;
        if (dist < 2.5f || dist > 170f)
        {
            ClearCrewTarget();
            return;
        }

        // Raketalar har qanday burchakdan CIWS orqali urib tushiriladi; qolgan nishonlar uchun keng old/yon sektor:
        float fwdDot = Vector3.Dot(toTarget / dist, transform.forward);
        if (!isMissileThreat && fwdDot < -0.30f)
        {
            return;
        }

        if (isMissileThreat)
        {
            crewFiringWeapons = true;
            if (cannonCooldown <= 0f)
            {
                FireCannonAtWorldPoint(aimPt, isCiwsIntercept: true);
                if (crewTargetMissile != null && crewTargetMissile.IsActive && UnityEngine.Random.value <= 0.78f)
                {
                    crewTargetMissile.TakeDamage(15f, aimPt, -toTarget.normalized);
                }
                else if (crewTargetAirRocket != null && crewTargetAirRocket.IsActive && UnityEngine.Random.value <= 0.80f)
                {
                    crewTargetAirRocket.TakeDamage(14f, aimPt, -toTarget.normalized);
                }
            }
            return;
        }

        // Ekipaj qanot 30mm pulemyot/pushkalarini real seriyalar bilan otadi:
        if (crewBurstPauseTimer > 0f)
        {
            crewBurstPauseTimer -= dt;
        }
        else
        {
            if (crewBurstShotsLeft <= 0)
            {
                crewBurstShotsLeft = UnityEngine.Random.Range(8, 16);
            }
            crewFiringWeapons = true;
            if (cannonCooldown <= 0f)
            {
                FireCannonAtWorldPoint(aimPt, isCiwsIntercept: false);
                crewBurstShotsLeft--;
                if (crewBurstShotsLeft <= 0)
                {
                    crewBurstPauseTimer = UnityEngine.Random.Range(0.28f, 0.56f);
                }
            }
        }

        // Og'ir nishonlar (KOBRA-01, SAM turel yoki Titan) old sektorda bo'lsa, Hydra-70 raketa uchirish:
        bool isHeavyTarget = crewTargetHostileHeli != null || crewTargetTurret != null ||
                             (crewTargetMonster != null && crewTargetMonster.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut);
        if (isHeavyTarget && fwdDot >= 0.48f && dist >= 22f && dist <= 155f && rocketCooldown <= 0f && rocketAmmo > 0)
        {
            FireRocketAtWorldPoint(aimPt);
            rocketCooldown = 2.6f;
        }
    }

    private void AcquireCrewWeaponTarget()
    {
        ClearCrewTarget();
        Vector3 heliCenter = GetCenterWorldPos();

        // 1. ENG YUQORI USTUVORLIK — bizga kelayotgan SAM va havo raketalari (140m gacha):
        float bestMissileDistSq = 140f * 140f;
        for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
        {
            HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
            if (m == null || !m.IsActive) continue;
            float dSq = (m.transform.position - heliCenter).sqrMagnitude;
            if (dSq < bestMissileDistSq)
            {
                bestMissileDistSq = dSq;
                ClearCrewTarget();
                crewTargetTransform = m.transform;
                crewTargetMissile = m;
            }
        }
        for (int i = 0; i < HostileAirRocket.ActiveRockets.Count; i++)
        {
            HostileAirRocket r = HostileAirRocket.ActiveRockets[i];
            if (r == null || !r.IsActive) continue;
            float dSq = (r.transform.position - heliCenter).sqrMagnitude;
            if (dSq < bestMissileDistSq)
            {
                bestMissileDistSq = dSq;
                ClearCrewTarget();
                crewTargetTransform = r.transform;
                crewTargetAirRocket = r;
            }
        }
        if (crewTargetTransform != null) return;

        float bestScore = float.MaxValue;
        const float maxRangeSq = 158f * 158f;

        // 2. Dushman KOBRA-01 hujum vertolyoti:
        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter h = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (h == null || h.IsDestroyed || h.IsCrashing) continue;
            Vector3 d = h.GetCenterWorldPos() - heliCenter;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float fwdDot = Vector3.Dot(d.normalized, transform.forward);
            if (fwdDot < -0.25f) continue;
            float score = dSq * 0.35f * (fwdDot > 0.35f ? 0.65f : 1.2f);
            if (score < bestScore)
            {
                bestScore = score;
                ClearCrewTarget();
                crewTargetTransform = h.transform;
                crewTargetHostileHeli = h;
            }
        }

        // 3. SAM va avto-turellar:
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            Vector3 d = t.transform.position - heliCenter;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float fwdDot = Vector3.Dot(d.normalized, transform.forward);
            if (fwdDot < -0.25f) continue;
            float score = dSq * (t.HasAntiAirMissiles ? 0.42f : 0.70f) * (fwdDot > 0.30f ? 0.72f : 1.25f);
            if (score < bestScore)
            {
                bestScore = score;
                ClearCrewTarget();
                crewTargetTransform = t.transform;
                crewTargetTurret = t;
            }
        }

        // 4. Jangovar dronlar:
        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone dr = FlyingCombatDrone.ActiveDrones[i];
            if (dr == null || dr.IsDestroyed) continue;
            Vector3 d = dr.transform.position - heliCenter;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float fwdDot = Vector3.Dot(d.normalized, transform.forward);
            if (fwdDot < -0.25f) continue;
            float score = dSq * 0.68f;
            if (score < bestScore)
            {
                bestScore = score;
                ClearCrewTarget();
                crewTargetTransform = dr.transform;
                crewTargetDrone = dr;
            }
        }

        // 5. Yerdagi dushman askarlar:
        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.gameObject.activeInHierarchy) continue;
            Vector3 d = b.transform.position - heliCenter;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float fwdDot = Vector3.Dot(d.normalized, transform.forward);
            if (fwdDot < -0.20f) continue;
            float score = dSq * (fwdDot > 0.35f ? 0.78f : 1.35f);
            if (score < bestScore)
            {
                bestScore = score;
                ClearCrewTarget();
                crewTargetTransform = b.transform;
                crewTargetBot = b;
            }
        }

        // 6. Ko'chadagi zombilar va mutantlar:
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            Vector3 d = m.transform.position - heliCenter;
            float dSq = d.sqrMagnitude;
            if (dSq > maxRangeSq) continue;
            float fwdDot = Vector3.Dot(d.normalized, transform.forward);
            if (fwdDot < -0.20f) continue;
            float score = dSq * (fwdDot > 0.35f ? 0.84f : 1.40f);
            if (score < bestScore)
            {
                bestScore = score;
                ClearCrewTarget();
                crewTargetTransform = m.transform;
                crewTargetMonster = m;
            }
        }
    }

    private void FireCannonAtWorldPoint(Vector3 targetWorldPoint, bool isCiwsIntercept)
    {
        cannonCooldown = isCiwsIntercept ? 0.070f : 0.092f;
        cannonPodSide = 1 - cannonPodSide;
        bool leftSide = cannonPodSide == 0;
        Transform activeMuzzle = leftSide
            ? (cannonMuzzleLeft != null ? cannonMuzzleLeft : cannonMuzzle)
            : (cannonMuzzleRight != null ? cannonMuzzleRight : cannonMuzzle);
        Vector3 origin = activeMuzzle != null ? activeMuzzle.position : (transform.position + transform.forward * 4.2f + Vector3.up * 1.1f);
        Vector3 dir = (targetWorldPoint - origin).normalized;
        float spread = isCiwsIntercept ? 0.0040f : (combatFocusActive ? 0.0055f : 0.0085f);
        dir = (dir + new Vector3(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread))).normalized;

        if (weaponAudio != null)
        {
            AudioClip clip = TacticalAudioBank.GetHelicopterCannonClip();
            if (clip != null)
            {
                weaponAudio.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                weaponAudio.PlayOneShot(clip, 0.76f);
            }
        }
        if (muzzleLight != null)
        {
            muzzleLight.transform.position = origin;
            muzzleLight.intensity = 22f;
        }
        if (activeMuzzle != null)
        {
            TacticalVfxBank.SpawnMuzzleFlash(activeMuzzle, Vector3.zero, Quaternion.identity, 0.72f, fpsView: false);
        }
        GameObject wingFlash = leftSide ? muzzleFlashL : muzzleFlashR;
        if (wingFlash != null)
        {
            wingFlash.SetActive(true);
            wingFlash.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            wingFlash.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.88f, 1.24f);
            if (leftSide) muzzleFlashTimerL = 0.036f;
            else muzzleFlashTimerR = 0.036f;
        }
        else if (muzzleFlashGo != null)
        {
            muzzleFlashGo.SetActive(true);
            muzzleFlashGo.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            muzzleFlashGo.transform.localScale = new Vector3(0.38f, 0.38f, 0.95f);
            muzzleFlashTimer = 0.042f;
        }
        PlayerCameraRig.AddCameraShake(0.018f);

        SpawnBrassShell(origin - transform.forward * 1.2f, leftSide ? -1f : 1f);

        // Haqiqiy tez uchuvchi 30mm M230 oq-issiq trasser snaryad + olovli tutun izi:
        if (cachedTracerMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedTracerMat = new Material(sh) { color = new Color(1.0f, 0.96f, 0.78f) };
            cachedTracerMat.EnableKeyword("_EMISSION");
            if (cachedTracerMat.HasProperty("_EmissionColor")) cachedTracerMat.SetColor("_EmissionColor", new Color(1.0f, 0.76f, 0.32f) * 16f);
        }
        if (cachedTrailMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            cachedTrailMat = new Material(sh) { color = Color.white };
        }
        if (cachedCannonTrailGradient == null)
        {
            cachedCannonTrailGradient = new Gradient();
            cachedCannonTrailGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(1.0f, 0.60f, 0.16f), 0.32f),
                    new GradientColorKey(new Color(0.55f, 0.48f, 0.42f), 0.72f),
                    new GradientColorKey(new Color(0.28f, 0.28f, 0.28f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.98f, 0.00f),
                    new GradientAlphaKey(0.84f, 0.30f),
                    new GradientAlphaKey(0.36f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
        }

        PooledCannonRound pooledRound;
        if (cannonRoundPool.Count > 0)
        {
            pooledRound = cannonRoundPool.Dequeue();
        }
        else
        {
            GameObject roundGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            roundGo.name = "Heli30mmRound";
            Destroy(roundGo.GetComponent<Collider>());
            roundGo.transform.localScale = new Vector3(0.055f, 0.92f, 0.055f);
            Renderer roundRend = roundGo.GetComponent<Renderer>();
            roundRend.sharedMaterial = cachedTracerMat;
            roundRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TrailRenderer tr = roundGo.AddComponent<TrailRenderer>();
            tr.time = 0.22f;
            tr.startWidth = 0.22f;
            tr.endWidth = 0.04f;
            tr.minVertexDistance = 0.25f;
            tr.numCornerVertices = 2;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.sharedMaterial = cachedTrailMat;
            tr.colorGradient = cachedCannonTrailGradient;

            pooledRound = new PooledCannonRound { Go = roundGo, Trail = tr };
        }

        if (pooledRound.Go == null) return;
        pooledRound.Go.transform.position = origin;
        pooledRound.Go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
        if (!pooledRound.Go.activeSelf) pooledRound.Go.SetActive(true);
        if (pooledRound.Trail != null) pooledRound.Trail.Clear();

        cannonRounds.Add(new ActiveCannonRound
        {
            Go = pooledRound.Go,
            Trail = pooledRound.Trail,
            Velocity = dir * 285f,
            Life = 1.25f
        });
    }

    private void SpawnBrassShell(Vector3 pos, float sideSign)
    {
        if (shells.Count >= 32) return;
        if (cachedShellMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedShellMat = new Material(sh) { color = new Color(0.86f, 0.68f, 0.26f) };
            if (cachedShellMat.HasProperty("_Metallic")) cachedShellMat.SetFloat("_Metallic", 0.85f);
            if (cachedShellMat.HasProperty("_Smoothness")) cachedShellMat.SetFloat("_Smoothness", 0.72f);
        }

        GameObject sg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        sg.name = "Heli20mmShell";
        Destroy(sg.GetComponent<Collider>());
        sg.transform.position = pos;
        sg.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(0f, 180f), UnityEngine.Random.Range(0f, 180f), 0f);
        sg.transform.localScale = new Vector3(0.045f, 0.11f, 0.045f);
        sg.GetComponent<Renderer>().sharedMaterial = cachedShellMat;

        Vector3 ejectVel = worldVelocity * 0.35f +
                           transform.right * (sideSign * UnityEngine.Random.Range(4.2f, 6.8f)) +
                           Vector3.down * UnityEngine.Random.Range(1.0f, 2.5f);
        shells.Add(new EjectedShell
        {
            Go = sg,
            Velocity = ejectVel,
            SpinVel = new Vector3(UnityEngine.Random.Range(-720f, 720f), UnityEngine.Random.Range(-540f, 540f), UnityEngine.Random.Range(-720f, 720f)),
            Life = 0.95f
        });
    }

    private void FireRocketAtWorldPoint(Vector3 targetWorldPoint, Transform guidanceTarget = null, Vector3 guidanceOffset = default)
    {
        rocketCooldown = 0.36f;
        rocketAmmo = Mathf.Max(0, rocketAmmo - 1);
        rocketPodSide = 1 - rocketPodSide;

        float sideSign = rocketPodSide == 0 ? -1f : 1f;
        Vector3 origin = visualPivot != null
            ? visualPivot.TransformPoint(new Vector3(sideSign * 2.48f, 1.44f, 3.95f))
            : (transform.position + transform.right * (sideSign * 2.48f) + transform.up * 1.44f + transform.forward * 3.95f);
        Vector3 dir = (targetWorldPoint - origin).normalized;

        if (weaponAudio != null)
        {
            AudioClip clip = TacticalAudioBank.GetRocketLaunchClip();
            if (clip != null)
            {
                weaponAudio.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
                weaponAudio.PlayOneShot(clip, 0.88f);
            }
        }
        PlayerCameraRig.AddCameraShake(0.08f);

        GameObject rRoot = new GameObject("HeliHydraRocket");
        rRoot.transform.position = origin;
        rRoot.transform.rotation = Quaternion.LookRotation(dir);

        GameObject realRocket = TacticalVfxBank.InstantiateRealHydraRocket(rRoot.transform, 1.48f);
        if (realRocket == null)
        {
            if (cachedRocketBodyMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                cachedRocketBodyMat = new Material(sh) { color = new Color(0.24f, 0.28f, 0.22f) };
            }
            if (cachedRocketFlameMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                cachedRocketFlameMat = new Material(sh) { color = new Color(1.0f, 0.65f, 0.16f) };
                cachedRocketFlameMat.EnableKeyword("_EMISSION");
                if (cachedRocketFlameMat.HasProperty("_EmissionColor")) cachedRocketFlameMat.SetColor("_EmissionColor", new Color(1.0f, 0.52f, 0.10f) * 9f);
            }
            if (cachedRocketSmokeMat == null)
            {
                cachedRocketSmokeMat = TacticalVfxBank.CreateSoftParticleMaterial(new Color(0.88f, 0.78f, 0.66f, 0.45f), additive: false);
            }

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(rRoot.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.16f, 0.55f, 0.16f);
            body.GetComponent<Renderer>().sharedMaterial = cachedRocketBodyMat;

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(flame.GetComponent<Collider>());
            flame.transform.SetParent(rRoot.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0f, -0.62f);
            flame.transform.localScale = new Vector3(0.22f, 0.22f, 0.52f);
            flame.GetComponent<Renderer>().sharedMaterial = cachedRocketFlameMat;

            TrailRenderer rTrail = rRoot.AddComponent<TrailRenderer>();
            rTrail.time = 0.55f;
            rTrail.startWidth = 0.34f;
            rTrail.endWidth = 0.95f;
            rTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rTrail.sharedMaterial = cachedRocketSmokeMat;
        }

        rockets.Add(new ActiveRocket
        {
            Go = rRoot,
            Velocity = dir * 88f,
            Life = 3.4f,
            GuidanceTarget = guidanceTarget,
            GuidanceOffset = guidanceOffset
        });
    }

    private void UpdateProjectilesAndFx(float dt)
    {
        for (int i = cannonRounds.Count - 1; i >= 0; i--)
        {
            ActiveCannonRound cr = cannonRounds[i];
            if (cr.Go == null)
            {
                cannonRounds.RemoveAt(i);
                continue;
            }

            Vector3 curPos = cr.Go.transform.position;
            cr.Velocity.y -= 9.8f * dt;
            Vector3 step = cr.Velocity * dt;
            float dist = step.magnitude;
            bool hitSomething = false;

            if (dist > 0.01f)
            {
                Vector3 stepDir = step / dist;
                cr.Go.transform.rotation = Quaternion.LookRotation(stepDir) * Quaternion.Euler(90f, 0f, 0f);
                int hitCount = Physics.RaycastNonAlloc(curPos, stepDir, aimHitBuf, dist + 0.5f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                int bestIdx = -1;
                for (int h = 0; h < hitCount; h++)
                {
                    Collider c = aimHitBuf[h].collider;
                    if (c == null || c == heliCollider || c.transform.IsChildOf(transform)) continue;
                    if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
                    if (aimHitBuf[h].distance < bestDist)
                    {
                        bestDist = aimHitBuf[h].distance;
                        bestIdx = h;
                    }
                }
                if (bestIdx >= 0)
                {
                    RaycastHit bestHit = aimHitBuf[bestIdx];
                    ApplyDirectHitDamage(bestHit.collider, 58f, bestHit.point, bestHit.normal);
                    ApplyCannonSplashDamage(bestHit.point, bestHit.collider);
                    SpawnCannonImpactFx(bestHit.point, bestHit.normal, isMetal: true, impactScale: 1.55f);
                    hitSomething = true;
                }
            }

            cr.Life -= dt;
            if (hitSomething || cr.Life <= 0f || curPos.y <= 0.1f)
            {
                if (!hitSomething && curPos.y <= 0.1f)
                {
                    ApplyCannonSplashDamage(curPos, null);
                    SpawnCannonImpactFx(curPos, Vector3.up, isMetal: false, impactScale: 1.40f);
                }
                if (cannonRoundPool.Count < 24)
                {
                    if (cr.Trail != null) cr.Trail.Clear();
                    cr.Go.SetActive(false);
                    cannonRoundPool.Enqueue(new PooledCannonRound { Go = cr.Go, Trail = cr.Trail });
                }
                else
                {
                    Destroy(cr.Go);
                }
                cannonRounds.RemoveAt(i);
            }
            else
            {
                cr.Go.transform.position = curPos + step;
                cannonRounds[i] = cr;
            }
        }
        for (int i = shells.Count - 1; i >= 0; i--)
        {
            EjectedShell shItem = shells[i];
            if (shItem.Go == null)
            {
                shells.RemoveAt(i);
                continue;
            }
            shItem.Life -= dt;
            if (shItem.Life <= 0f || shItem.Go.transform.position.y <= 0.05f)
            {
                Destroy(shItem.Go);
                shells.RemoveAt(i);
            }
            else
            {
                shItem.Velocity.y -= 18f * dt;
                shItem.Go.transform.position += shItem.Velocity * dt;
                shItem.Go.transform.Rotate(shItem.SpinVel * dt, Space.Self);
                shells[i] = shItem;
            }
        }
        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            ActiveRocket r = rockets[i];
            if (r.Go == null)
            {
                rockets.RemoveAt(i);
                continue;
            }

            Vector3 curPos = r.Go.transform.position;
            // Qulflangan nishon bo'lsa Hydra-70 raketasi lazer yo'naltirgich bilan silliq nishon tomon buriladi:
            if (r.GuidanceTarget != null && r.GuidanceTarget.gameObject.activeInHierarchy)
            {
                Vector3 toTarget = (r.GuidanceTarget.position + r.GuidanceOffset) - curPos;
                float td = toTarget.magnitude;
                if (td > 2.0f && td < 280f)
                {
                    float curSpd = Mathf.Min(118f, r.Velocity.magnitude + 34f * dt);
                    Vector3 curDir = r.Velocity.normalized;
                    if (Vector3.Dot(curDir, toTarget / td) > 0.25f)
                    {
                        Vector3 newDir = Vector3.RotateTowards(curDir, toTarget / td, 2.35f * dt, 0f);
                        r.Velocity = newDir * curSpd;
                        r.Go.transform.rotation = Quaternion.LookRotation(newDir);
                    }
                }
            }
            Vector3 step = r.Velocity * dt;
            float dist = step.magnitude;
            bool exploded = false;

            if (dist > 0.01f)
            {
                int hitCount = Physics.RaycastNonAlloc(curPos, step / dist, aimHitBuf, dist + 0.4f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                int bestIdx = -1;
                for (int h = 0; h < hitCount; h++)
                {
                    Collider c = aimHitBuf[h].collider;
                    if (c == null || c == heliCollider || c.transform.IsChildOf(transform)) continue;
                    if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;
                    if (aimHitBuf[h].distance < bestDist)
                    {
                        bestDist = aimHitBuf[h].distance;
                        bestIdx = h;
                    }
                }
                if (bestIdx >= 0)
                {
                    ExplodeRocket(aimHitBuf[bestIdx].point);
                    exploded = true;
                }
            }

            r.Life -= dt;
            if (!exploded && (r.Life <= 0f || curPos.y <= 0.15f))
            {
                ExplodeRocket(curPos);
                exploded = true;
            }

            if (exploded)
            {
                Destroy(r.Go);
                rockets.RemoveAt(i);
            }
            else
            {
                r.Go.transform.position = curPos + step;
                rockets[i] = r;
            }
        }

        for (int i = effects.Count - 1; i >= 0; i--)
        {
            VisualFx fx = effects[i];
            if (fx.Go == null)
            {
                effects.RemoveAt(i);
                continue;
            }
            fx.Life -= dt;
            if (fx.Life <= 0f)
            {
                Destroy(fx.Go);
                effects.RemoveAt(i);
            }
            else
            {
                float t = 1f - (fx.Life / Mathf.Max(0.01f, fx.MaxLife));
                float sc = Mathf.Lerp(0.4f, fx.EndScale, t);
                fx.Go.transform.localScale = Vector3.one * sc;
                if (fx.Glow != null) fx.Glow.intensity = Mathf.Lerp(18f, 0f, t);
                effects[i] = fx;
            }
        }
    }

    private void ExplodeRocket(Vector3 center)
    {
        if (!TacticalVfxBank.SpawnRocketExplosion(center, 1.85f))
        {
            SpawnExplosionOrSpark(center, 7.5f, new Color(1.0f, 0.42f, 0.08f), 0.46f, 28f);
        }
        if (weaponAudio != null)
        {
            weaponAudio.pitch = UnityEngine.Random.Range(0.94f, 1.05f);
            weaponAudio.PlayOneShot(TacticalAudioBank.GetRocketExplodeClip(), 0.94f);
        }
        PlayerCameraRig.AddCameraShake(0.35f);

        hitDedup.Clear();
        int count = Physics.OverlapSphereNonAlloc(center, 9.0f, hitBuf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = hitBuf[i];
            if (c == null || c == heliCollider || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;

            Vector3 closest = c.ClosestPoint(center);
            float falloff = Mathf.Clamp(1f - Vector3.Distance(center, closest) / 9.5f, 0.35f, 1f);
            float dmg = 190f * falloff;

            LabMonsterAgent monster = c.GetComponentInParent<LabMonsterAgent>();
            if (monster != null)
            {
                if (hitDedup.Add(monster))
                {
                    bool wasAlive = !monster.IsDead;
                    monster.ApplyDamage(dmg, false, closest, (closest - center).normalized);
                    if (wasAlive) RegisterHeliHit(monster.IsDead);
                }
                continue;
            }

            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null)
            {
                if (hitDedup.Add(bot))
                {
                    bool wasAlive = !bot.IsDead;
                    bot.ApplyDamage(dmg, false, closest, (closest - center).normalized, (closest - center).normalized, 4f);
                    if (wasAlive) RegisterHeliHit(bot.IsDead);
                }
                continue;
            }

            IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
            if (idmg != null && hitDedup.Add(idmg))
            {
                idmg.TakeDamage(dmg, closest, (closest - center).normalized);
                RegisterHeliHit(false);
            }
        }
    }

    private void ApplyDirectHitDamage(Collider c, float dmg, Vector3 point, Vector3 normal)
    {
        IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
        if (idmg != null)
        {
            idmg.TakeDamage(dmg, point, normal);
            RegisterHeliHit(false);
            return;
        }
        LabMonsterAgent monster = c.GetComponentInParent<LabMonsterAgent>();
        if (monster != null)
        {
            bool wasAlive = !monster.IsDead;
            monster.ApplyDamage(dmg, false, point, normal);
            if (wasAlive) RegisterHeliHit(monster.IsDead);
            return;
        }
        ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
        if (bot != null)
        {
            bool wasAlive = !bot.IsDead;
            bot.ApplyDamage(dmg, false, point, normal, -normal, 1.5f);
            if (wasAlive) RegisterHeliHit(bot.IsDead);
        }
    }

    private void ApplyCannonSplashDamage(Vector3 center, Collider directCol)
    {
        const float splashRadius = 3.0f;
        const float baseSplashDmg = 34f;
        hitDedup.Clear();
        if (directCol != null)
        {
            object directTarget = (object)(directCol.GetComponent<IDamageable>() ?? directCol.GetComponentInParent<IDamageable>())
                                  ?? (object)directCol.GetComponentInParent<LabMonsterAgent>()
                                  ?? directCol.GetComponentInParent<ArenaBotAgent>();
            if (directTarget != null) hitDedup.Add(directTarget);
        }

        int count = Physics.OverlapSphereNonAlloc(center, splashRadius, hitBuf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = hitBuf[i];
            if (c == null || c == directCol || c == heliCollider || c.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (c.transform == playerTransform || c.transform.IsChildOf(playerTransform))) continue;

            Vector3 closest = c.ClosestPoint(center);
            float falloff = Mathf.Clamp(1f - Vector3.Distance(center, closest) / (splashRadius + 0.35f), 0.28f, 1f);
            float dmg = baseSplashDmg * falloff;
            Vector3 pushDir = (closest - center).sqrMagnitude > 0.0001f ? (closest - center).normalized : Vector3.up;

            IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
            if (idmg != null)
            {
                if (hitDedup.Add(idmg))
                {
                    idmg.TakeDamage(dmg, closest, pushDir);
                    RegisterHeliHit(false);
                }
                continue;
            }
            LabMonsterAgent monster = c.GetComponentInParent<LabMonsterAgent>();
            if (monster != null)
            {
                if (hitDedup.Add(monster))
                {
                    bool wasAlive = !monster.IsDead;
                    monster.ApplyDamage(dmg, false, closest, pushDir);
                    if (wasAlive) RegisterHeliHit(monster.IsDead);
                }
                continue;
            }
            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && hitDedup.Add(bot))
            {
                bool wasAlive = !bot.IsDead;
                bot.ApplyDamage(dmg, false, closest, pushDir, pushDir, 2f);
                if (wasAlive) RegisterHeliHit(bot.IsDead);
            }
        }
    }

    private void SpawnCannonImpactFx(Vector3 point, Vector3 normal, bool isMetal, float impactScale)
    {
        if (TacticalVfxBank.SpawnBulletImpact(point, normal, isMetal: isMetal, scale: impactScale))
        {
            // Micro fiery point flash (no opaque primitive sphere) for HE-I 30mm impact punch.
            GameObject flashGo = new GameObject("Heli30mmImpactLight");
            flashGo.transform.position = point + normal * 0.14f;
            Light gl = flashGo.AddComponent<Light>();
            gl.type = LightType.Point;
            gl.color = new Color(1.0f, 0.70f, 0.25f);
            gl.range = 8.5f;
            gl.intensity = 12f;
            gl.shadows = LightShadows.None;
            effects.Add(new VisualFx
            {
                Go = flashGo,
                Glow = gl,
                Life = 0.08f,
                MaxLife = 0.08f,
                EndScale = 1f
            });
            return;
        }
        SpawnExplosionOrSpark(point, 0.95f, new Color(1.0f, 0.72f, 0.22f), 0.14f, 8f);
    }

    private void SpawnTracerLine(Vector3 a, Vector3 b)
    {
        GameObject tracer = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tracer.name = "HeliTracer";
        Vector3 mid = (a + b) * 0.5f;
        float len = Mathf.Max(0.5f, Vector3.Distance(a, b));
        tracer.transform.position = mid;
        tracer.transform.rotation = Quaternion.LookRotation((b - a).normalized);
        tracer.transform.localScale = new Vector3(0.05f, 0.05f, len);
        Destroy(tracer.GetComponent<Collider>());
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { color = new Color(1.0f, 0.85f, 0.35f) };
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.25f) * 6f);
        tracer.GetComponent<Renderer>().sharedMaterial = m;

        effects.Add(new VisualFx
        {
            Go = tracer,
            Glow = null,
            Life = 0.055f,
            MaxLife = 0.055f,
            EndScale = tracer.transform.localScale.x
        });
    }

    private void SpawnExplosionOrSpark(Vector3 pos, float endScale, Color col, float life, float lightRange)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "HeliExplosionFx";
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.35f;
        Destroy(go.GetComponent<Collider>());

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { color = col };
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 7f);
        go.GetComponent<Renderer>().sharedMaterial = m;

        Light gl = go.AddComponent<Light>();
        gl.type = LightType.Point;
        gl.color = col;
        gl.range = lightRange;
        gl.intensity = 18f;
        gl.shadows = LightShadows.None;

        effects.Add(new VisualFx
        {
            Go = go,
            Glow = gl,
            Life = life,
            MaxLife = life,
            EndScale = endScale
        });
    }

    public void NotifyRadarLockWarning(Vector3 emitterPos)
    {
        if (!IsFlying || isCrashing || isWrecked) return;
        radarLockWarnTimer = Mathf.Max(radarLockWarnTimer, 0.45f);
    }

    public void ApplyMissileDamage(float damageAmount, Vector3 hitPos, string attackerName)
    {
        if (isCrashing || isWrecked || damageAmount <= 0f) return;

        lastAttackerName = string.IsNullOrEmpty(attackerName) ? "SAM-TUREL" : attackerName;
        currentHullHealth = Mathf.Max(0f, currentHullHealth - damageAmount);
        damageFlashTimer = 0.58f;
        DynamicCombatMusic.TriggerCombatHeat(1.0f);

        // Raketa zarbasidan korpus kuchli silkinadi va kamera titraydi:
        Vector3 localHit = transform.InverseTransformPoint(hitPos);
        rollAngleDeg = Mathf.Clamp(rollAngleDeg + (localHit.x >= 0f ? -14f : 14f), -32f, 32f);
        pitchAngleDeg = Mathf.Clamp(pitchAngleDeg + UnityEngine.Random.Range(-7f, 9f), -24f, 48f);
        if (IsFlying)
        {
            PlayerCameraRig.AddCameraShake(0.68f);
            if (weaponAudio != null)
            {
                AudioClip hitBlast = TacticalAudioBank.GetRocketExplodeClip();
                if (hitBlast != null)
                {
                    weaponAudio.pitch = UnityEngine.Random.Range(0.92f, 1.06f);
                    weaponAudio.PlayOneShot(hitBlast, 0.86f);
                }
            }
        }

        UpdateDamageSmokeAndFireVfx();

        if (currentHullHealth <= 0f)
        {
            BeginCrashSequence();
        }
    }

    public void ApplyBulletChipDamage(float damageAmount, Vector3 hitPos, string attackerName)
    {
        if (isCrashing || isWrecked || damageAmount <= 0f) return;

        lastAttackerName = string.IsNullOrEmpty(attackerName) ? "AVTO-TUREL" : attackerName;
        currentHullHealth = Mathf.Max(0f, currentHullHealth - damageAmount);
        damageFlashTimer = Mathf.Max(damageFlashTimer, 0.16f);
        if (IsFlying)
        {
            PlayerCameraRig.AddCameraShake(0.08f);
        }

        UpdateDamageSmokeAndFireVfx();

        if (currentHullHealth <= 0f)
        {
            BeginCrashSequence();
        }
    }

    private void UpdateIncomingMissileRwr(float dt)
    {
        incomingMissileCount = 0;
        nearestMissileDist = 999f;
        Vector3 myCenter = GetCenterWorldPos();

        for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
        {
            HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
            if (m == null || !m.IsActive || m.TargetHelicopter != this) continue;
            incomingMissileCount++;
            float d = Vector3.Distance(myCenter, m.transform.position);
            if (d < nearestMissileDist) nearestMissileDist = d;
        }

        if (rwrBeepTimer > 0f) rwrBeepTimer -= dt;

        bool urgentMissile = incomingMissileCount > 0;
        bool radarLock = !urgentMissile && radarLockWarnTimer > 0f;
        if ((urgentMissile || radarLock) && rwrBeepTimer <= 0f)
        {
            if (urgentMissile)
            {
                rwrBeepTimer = Mathf.Lerp(0.11f, 0.42f, Mathf.Clamp01(nearestMissileDist / 140f));
            }
            else
            {
                rwrBeepTimer = 0.65f;
            }

            if (weaponAudio != null)
            {
                AudioClip beep = TacticalAudioBank.GetMissileWarningBeepClip();
                if (beep != null)
                {
                    weaponAudio.pitch = urgentMissile ? Mathf.Lerp(1.22f, 0.96f, Mathf.Clamp01(nearestMissileDist / 120f)) : 0.88f;
                    weaponAudio.PlayOneShot(beep, urgentMissile ? 0.56f : 0.34f);
                }
            }
        }
    }

    private void UpdateDamageSmokeAndFireVfx()
    {
        float hp01 = HullHealth01;
        int wantTier = hp01 <= 0.38f ? 2 : (hp01 <= 0.68f ? 1 : 0);
        if (wantTier == activeDamageVfxTier) return;

        activeDamageVfxTier = wantTier;
        if (wantTier == 0)
        {
            ClearDamageVfx();
            return;
        }

        Transform attachRoot = visualPivot != null ? visualPivot : transform;

        if (damageSmokeObj == null)
        {
            damageSmokeObj = TacticalVfxBank.SpawnAmbientSmokePlume(attachRoot, attachRoot.TransformPoint(new Vector3(0f, 2.35f, -1.75f)), 1.65f);
            if (damageSmokeObj != null)
            {
                damageSmokeObj.name = "HeliDamageSmoke";
                damageSmokeObj.transform.localPosition = new Vector3(0f, 2.35f, -1.75f);
            }
        }
        if (damageSmokeObj != null)
        {
            damageSmokeObj.transform.localScale = Vector3.one * (wantTier >= 2 ? 2.45f : 1.65f);
        }

        // Tez parvozda orqadan uzluksiz tutun bulutlari va tutun izi chiqishi uchun haqiqiy yumshoq zarrachalar:
        if (damageSmokePs == null)
        {
            GameObject psGo = new GameObject("HeliDamageSmokePuffs");
            psGo.transform.SetParent(attachRoot, false);
            psGo.transform.localPosition = new Vector3(0f, 2.25f, -2.15f);
            damageSmokePs = psGo.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule smMain = damageSmokePs.main;
            smMain.loop = true;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            smMain.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
            smMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smMain.gravityModifier = -0.14f;
            smMain.maxParticles = 40;
            smMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smMain.startColor = new Color(0.24f, 0.24f, 0.25f, 0.65f);

            ParticleSystem.ShapeModule smShape = damageSmokePs.shape;
            smShape.shapeType = ParticleSystemShapeType.Sphere;
            smShape.radius = 0.45f;

            ParticleSystem.SizeOverLifetimeModule smSol = damageSmokePs.sizeOverLifetime;
            smSol.enabled = true;
            smSol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 2.35f));

            ParticleSystem.ColorOverLifetimeModule smCol = damageSmokePs.colorOverLifetime;
            smCol.enabled = true;
            Gradient sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(new Color(0.18f, 0.18f, 0.20f), 0f), new GradientColorKey(new Color(0.32f, 0.32f, 0.34f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.15f), new GradientAlphaKey(0f, 1f) });
            smCol.color = sg;

            ParticleSystemRenderer smPsr = damageSmokePs.GetComponent<ParticleSystemRenderer>();
            if (smPsr != null)
            {
                if (cachedDamageTrailMat == null)
                {
                    cachedDamageTrailMat = TacticalVfxBank.CreateSoftParticleMaterial(Color.white, additive: false);
                }
                smPsr.sharedMaterial = cachedDamageTrailMat;
                smPsr.shadowCastingMode = ShadowCastingMode.Off;
                smPsr.receiveShadows = false;
            }
        }
        if (damageSmokePs != null)
        {
            ParticleSystem.MainModule smMain = damageSmokePs.main;
            smMain.startSize = wantTier >= 2 ? new ParticleSystem.MinMaxCurve(1.4f, 2.6f) : new ParticleSystem.MinMaxCurve(0.95f, 1.75f);
            smMain.startColor = wantTier >= 2 ? new Color(0.14f, 0.14f, 0.15f, 0.78f) : new Color(0.34f, 0.34f, 0.36f, 0.56f);
            ParticleSystem.EmissionModule smEm = damageSmokePs.emission;
            smEm.rateOverTime = wantTier >= 2 ? 20f : 11f;
            if (!damageSmokePs.isPlaying) damageSmokePs.Play();
        }

        if (damageSmokeTrail == null)
        {
            if (cachedDamageTrailMat == null)
            {
                cachedDamageTrailMat = TacticalVfxBank.CreateSoftParticleMaterial(Color.white, additive: false);
            }
            GameObject trailGo = new GameObject("HeliDamageSmokeTrail");
            trailGo.transform.SetParent(attachRoot, false);
            trailGo.transform.localPosition = new Vector3(0f, 2.25f, -2.55f);
            damageSmokeTrail = trailGo.AddComponent<TrailRenderer>();
            damageSmokeTrail.time = 1.65f;
            damageSmokeTrail.minVertexDistance = 0.65f;
            damageSmokeTrail.numCornerVertices = 2;
            damageSmokeTrail.shadowCastingMode = ShadowCastingMode.Off;
            damageSmokeTrail.receiveShadows = false;
            damageSmokeTrail.sharedMaterial = cachedDamageTrailMat;
        }

        Gradient g = new Gradient();
        if (wantTier >= 2)
        {
            damageSmokeTrail.startWidth = 0.85f;
            damageSmokeTrail.endWidth = 2.65f;
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.36f, 0.08f), 0.00f),
                    new GradientColorKey(new Color(0.14f, 0.14f, 0.15f), 0.18f),
                    new GradientColorKey(new Color(0.10f, 0.10f, 0.11f), 0.72f),
                    new GradientColorKey(new Color(0.18f, 0.18f, 0.19f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.82f, 0.00f),
                    new GradientAlphaKey(0.72f, 0.25f),
                    new GradientAlphaKey(0.35f, 0.75f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
        }
        else
        {
            damageSmokeTrail.startWidth = 0.55f;
            damageSmokeTrail.endWidth = 1.85f;
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.32f, 0.32f, 0.34f), 0.00f),
                    new GradientColorKey(new Color(0.24f, 0.24f, 0.26f), 0.55f),
                    new GradientColorKey(new Color(0.28f, 0.28f, 0.30f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.56f, 0.00f),
                    new GradientAlphaKey(0.38f, 0.50f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
        }
        damageSmokeTrail.colorGradient = g;

        if (wantTier >= 2)
        {
            if (damageFireObj == null)
            {
                damageFireObj = TacticalVfxBank.SpawnAmbientFire(attachRoot, attachRoot.TransformPoint(new Vector3(0f, 2.15f, -1.45f)), 1.55f);
                if (damageFireObj != null)
                {
                    damageFireObj.name = "HeliEngineFire";
                    damageFireObj.transform.localPosition = new Vector3(0f, 2.15f, -1.45f);
                }
            }
        }
        else if (damageFireObj != null)
        {
            Destroy(damageFireObj);
            damageFireObj = null;
        }
    }

    private void ClearDamageVfx()
    {
        if (damageSmokeObj != null) { Destroy(damageSmokeObj); damageSmokeObj = null; }
        if (damageFireObj != null) { Destroy(damageFireObj); damageFireObj = null; }
        if (damageSmokePs != null) { Destroy(damageSmokePs.gameObject); damageSmokePs = null; }
        if (damageSmokeTrail != null) { Destroy(damageSmokeTrail.gameObject); damageSmokeTrail = null; }
        activeDamageVfxTier = 0;
    }

    private void ApplyCollisionCrashDamage(float dmg, Vector3 hitPos, bool immediateFatalDetonate, string causeLabel)
    {
        if (isWrecked) return;
        crashImpactCooldown = 0.40f;
        lastAttackerName = string.IsNullOrEmpty(causeLabel) ? "VERTOLYOT HALOKATI" : causeLabel;
        currentHullHealth = Mathf.Max(0f, currentHullHealth - Mathf.Max(18f, dmg));
        damageFlashTimer = 0.65f;
        PlayerCameraRig.AddCameraShake(0.85f);
        TacticalVfxBank.SpawnDroneExplosion(hitPos, 1.45f);
        if (weaponAudio != null)
        {
            AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
            if (blast != null) weaponAudio.PlayOneShot(blast, 0.90f);
        }
        UpdateDamageSmokeAndFireVfx();

        if (immediateFatalDetonate)
        {
            currentHullHealth = 0f;
            DetonateHelicopterCompletely();
        }
        else if (currentHullHealth <= 0f)
        {
            BeginCrashSequence(lastAttackerName);
        }
    }

    private void BeginCrashSequence(string causeOverride = null)
    {
        if (isCrashing || isWrecked) return;
        if (!string.IsNullOrEmpty(causeOverride)) lastAttackerName = causeOverride;
        if (string.IsNullOrEmpty(lastAttackerName)) lastAttackerName = "VERTOLYOT HALOKATI";

        isCrashing = true;
        crashTimer = 3.4f;
        crashAlarmTimer = 0f;
        crashMidBlastDone = false;
        crashSpinSpeed = UnityEngine.Random.value > 0.5f ? 235f : -235f;
        UpdateDamageSmokeAndFireVfx();

        Vector3 enginePos = transform.position + Vector3.up * 2.1f;
        TacticalVfxBank.SpawnDroneExplosion(enginePos, 2.3f);
        if (weaponAudio != null)
        {
            AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
            if (blast != null) weaponAudio.PlayOneShot(blast, 1.0f);
        }
        PlayerCameraRig.AddCameraShake(1.05f);

        // Halokat lahzasi kinematografik ko'rinishi uchun tashqi kameraga o'tkazamiz:
        if (IsFlying && heliCameraMode != 2)
        {
            heliCameraMode = 2;
            ApplyCockpitViewState();
        }
    }

    private bool HasCrashBuildingImpact(Vector3 pos)
    {
        if (heliCollider == null) return false;
        int count = Physics.OverlapSphereNonAlloc(pos + Vector3.up * 1.6f, 2.35f, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = overlapBuf[i];
            if (other == null || other == heliCollider || other.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && (other.transform == playerTransform || other.transform.IsChildOf(playerTransform))) continue;
            if (other.bounds.max.y <= pos.y + 0.65f) continue;
            if (Physics.ComputePenetration(
                    heliCollider, pos, transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out _, out _))
            {
                return true;
            }
        }
        return false;
    }

    private void UpdateCrashSequence(float dt)
    {
        crashTimer -= dt;
        SpinRotors(dt * 0.45f);

        // Halokat paytida dvigatel uzilib-uzilib pasayadi va kabinada favqulodda siren chalinadi:
        if (engineAudio != null && engineAudio.isPlaying)
        {
            engineAudio.pitch = Mathf.MoveTowards(engineAudio.pitch, 0.34f, dt * 0.36f) + Mathf.Sin(Time.time * 32f) * 0.08f;
            engineAudio.volume = Mathf.Clamp(engineAudio.volume, 0.45f, 0.80f);
        }
        crashAlarmTimer -= dt;
        if (crashAlarmTimer <= 0f && weaponAudio != null)
        {
            crashAlarmTimer = 0.24f;
            AudioClip warn = TacticalAudioBank.GetMissileWarningBeepClip();
            if (warn != null)
            {
                weaponAudio.pitch = 1.24f;
                weaponAudio.PlayOneShot(warn, 0.72f);
            }
        }

        transform.Rotate(Vector3.up, crashSpinSpeed * dt, Space.World);
        pitchAngleDeg = Mathf.Lerp(pitchAngleDeg, 42f, dt * 3.8f);
        rollAngleDeg = Mathf.Lerp(rollAngleDeg, Mathf.Sign(crashSpinSpeed) * 38f, dt * 3.4f);
        if (visualPivot != null)
        {
            visualPivot.localRotation = Quaternion.Euler(pitchAngleDeg, 0f, rollAngleDeg);
        }

        worldVelocity.y = Mathf.Max(worldVelocity.y - 24f * dt, -30f);
        Vector3 nextPos = transform.position + worldVelocity * dt;
        float groundY = SampleSupportHeight(nextPos);
        bool hitGround = nextPos.y <= groundY + 0.45f;
        if (hitGround) nextPos.y = groundY + 0.15f;
        bool hitBuilding = !hitGround && HasCrashBuildingImpact(nextPos);
        transform.position = nextPos;

        if (playerTransform != null && IsFlying)
        {
            playerTransform.position = transform.position + Vector3.up * 1.2f;
        }

        if (!crashMidBlastDone && crashTimer <= 2.35f)
        {
            crashMidBlastDone = true;
            TacticalVfxBank.SpawnDroneExplosion(transform.position + Vector3.up * 1.8f, 2.1f);
            if (weaponAudio != null)
            {
                AudioClip midBlast = TacticalAudioBank.GetRocketExplodeClip();
                if (midBlast != null) weaponAudio.PlayOneShot(midBlast, 0.88f);
            }
            PlayerCameraRig.AddCameraShake(0.75f);
        }

        if (IsFlying && mainCam != null)
        {
            Vector3 desiredCam = transform.position - transform.forward * 16.5f + Vector3.up * 6.5f;
            float camGround = SampleSupportHeight(desiredCam);
            if (desiredCam.y < camGround + 1.8f) desiredCam.y = camGround + 1.8f;
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, desiredCam, dt * 6f);
            mainCam.transform.rotation = Quaternion.LookRotation((GetCenterWorldPos() - mainCam.transform.position).normalized);
        }

        if (hitGround || hitBuilding || crashTimer <= 0f)
        {
            DetonateHelicopterCompletely();
        }
    }

    private void DetonateHelicopterCompletely()
    {
        if (isWrecked) return;
        isCrashing = false;
        isWrecked = true;
        wreckRespawnTimer = 5.5f;

        Vector3 blastCenter = GetCenterWorldPos();
        TacticalVfxBank.SpawnRocketExplosion(blastCenter, 3.6f);
        TacticalVfxBank.SpawnRocketExplosion(blastCenter + transform.right * 2.4f + Vector3.up * 0.9f, 2.8f);
        TacticalVfxBank.SpawnRocketExplosion(blastCenter - transform.right * 2.1f + Vector3.up * 0.6f, 2.6f);
        TacticalVfxBank.SpawnDroneExplosion(blastCenter - transform.forward * 2.4f, 2.8f);

        AudioClip blastClip = TacticalAudioBank.GetRocketExplodeClip();
        if (blastClip != null)
        {
            AudioSource.PlayClipAtPoint(blastClip, blastCenter, 1.0f);
        }
        PlayerCameraRig.AddCameraShake(1.65f);

        bool pilotWasInside = IsFlying;
        if (pilotWasInside)
        {
            ExitHelicopter(true);
        }

        ClearDamageVfx();
        SetHelicopterVisibleAndSolid(false);

        if (pilotWasInside)
        {
            // Vertolyot qulab portlaganda ichidagi o'yinchi 100% halok bo'ladi (zirh ham saqlab qolmaydi!):
            string cause = string.IsNullOrEmpty(lastAttackerName) ? "VERTOLYOT HALOKATI" : lastAttackerName;
            ArenaMatchManager.Instance?.KillLocalPlayerImmediately(cause, blastCenter);
        }
    }

    private void SetHelicopterVisibleAndSolid(bool visible)
    {
        if (visualPivot != null) visualPivot.gameObject.SetActive(visible);
        if (heliCollider != null) heliCollider.enabled = visible;
    }

    private void RespawnFreshHelicopterAtHelipad()
    {
        isWrecked = false;
        isCrashing = false;
        currentHullHealth = maxHullHealth;
        worldVelocity = Vector3.zero;
        rotorRpm01 = 0f;
        pitchAngleDeg = 0f;
        rollAngleDeg = 0f;
        rocketAmmo = MaxRocketAmmo;
        ClearDamageVfx();

        transform.position = spawnHomePos;
        transform.rotation = Quaternion.Euler(0f, spawnHomeYaw, 0f);
        if (visualPivot != null) visualPivot.localRotation = Quaternion.identity;
        SetHelicopterVisibleAndSolid(true);
    }

    private void EnterHelicopter()
    {
        ResolveRefs();
        IsFlying = true;
        ActiveFlyingInstance = this;
        isFocused = false;
        heliCameraMode = 2; // To'liq tashqi vertolyot ko'rinishi (hamma qismi + eshik o'qchilari + pulemyotlar ko'rinadi!)
        ClearCrewTarget();
        crewFiringWeapons = false;
        crewBurstShotsLeft = 0;
        crewBurstPauseTimer = 0f;
        worldVelocity = Vector3.zero;
        aimYawOffset = 0f;
        aimPitchOffset = 14f;
        desiredAimYawDeg = transform.eulerAngles.y;
        heliCamYawDeg = transform.eulerAngles.y;
        hitmarkerTimer = 0f;
        softLockTransform = null;

        if (playerCC != null) playerCC.enabled = false;
        if (playerMovement != null) playerMovement.InputEnabled = false;
        if (playerCamRig != null)
        {
            playerCamRig.enabled = false;
            if (playerCamRig.fpsHandsRoot != null) playerCamRig.fpsHandsRoot.SetActive(false);
            if (playerCamRig.tpsWeaponMount != null && playerCamRig.tpsWeaponMount.equippedWeapon != null)
            {
                playerCamRig.tpsWeaponMount.equippedWeapon.gameObject.SetActive(false);
            }
        }
        if (playerTransform != null)
        {
            Renderer[] rs = playerTransform.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].enabled = false;
        }
        if (fpsWeapon != null)
        {
            fpsWeapon.InputEnabled = false;
            fpsWeapon.SuppressViewmodel = true;
            fpsWeapon.SetActiveViewmodelVisible(false);
        }
        ApplyCockpitViewState();
        UpdateFlyingShadowDistance();
        AlliedSquadMember.BoardHelicopterSquad(this, visualPivot);
        if (engineAudio != null && engineAudio.clip != null)
        {
            engineAudio.pitch = 0.56f;
            engineAudio.volume = 0.22f;
            engineAudio.Play();
        }
    }

    public void ExitHelicopter(bool silent)
    {
        if (!IsFlying) return;
        IsFlying = false;
        if (ActiveFlyingInstance == this) ActiveFlyingInstance = null;
        RestoreFlyingShadowDistance();
        ApplyCockpitViewState();
        combatFocusActive = false;
        hasPredictedHit = false;
        hasLockedEnemyTarget = false;
        crewFiringWeapons = false;
        ClearCrewTarget();
        barrelSpinSpeed = 0f;
        muzzleFlashTimerL = 0f;
        muzzleFlashTimerR = 0f;
        if (muzzleFlashL != null) muzzleFlashL.SetActive(false);
        if (muzzleFlashR != null) muzzleFlashR.SetActive(false);
        worldVelocity = Vector3.zero;
        pitchAngleDeg = 0f;
        rollAngleDeg = 0f;
        unmannedFallVel = 2.5f;
        if (visualPivot != null) visualPivot.localRotation = Quaternion.identity;
        if (engineAudio != null) engineAudio.Stop();
        flareSalvoPairsLeft = 0;
        if (downwashDustPs != null)
        {
            var em = downwashDustPs.emission;
            em.rateOverTime = 0f;
        }
        AlliedSquadMember.DismountHelicopterSquad(transform.position, transform.forward);

        Vector3 exitPos = transform.position - transform.right * 3.1f;
        exitPos.y = SampleSupportHeight(exitPos) + 0.08f;

        if (playerCC != null) playerCC.enabled = true;
        if (playerMovement != null)
        {
            if (!silent) playerMovement.TeleportTo(exitPos, transform.eulerAngles.y);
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

    void OnDestroy()
    {
        if (ActiveFlyingInstance == this) ActiveFlyingInstance = null;
        AlliedSquadMember.DismountHelicopterSquad(transform.position, transform.forward);
        RestoreFlyingShadowDistance();
        ClearDamageVfx();
        if (engineAudio != null) engineAudio.Stop();
        for (int i = 0; i < cannonRounds.Count; i++) if (cannonRounds[i].Go != null) Destroy(cannonRounds[i].Go);
        while (cannonRoundPool.Count > 0)
        {
            PooledCannonRound p = cannonRoundPool.Dequeue();
            if (p.Go != null) Destroy(p.Go);
        }
        for (int i = 0; i < shells.Count; i++) if (shells[i].Go != null) Destroy(shells[i].Go);
        for (int i = 0; i < rockets.Count; i++) if (rockets[i].Go != null) Destroy(rockets[i].Go);
        for (int i = 0; i < effects.Count; i++) if (effects[i].Go != null) Destroy(effects[i].Go);

        if (IsFlying)
        {
            if (mainCam != null && hasSavedNearClip)
            {
                mainCam.nearClipPlane = savedNearClipPlane;
                hasSavedNearClip = false;
            }
            if (fpsWeapon != null) { fpsWeapon.SuppressViewmodel = false; fpsWeapon.InputEnabled = true; }
            if (playerCamRig != null) playerCamRig.enabled = true;
            if (playerCC != null) playerCC.enabled = true;
        }
    }

    private void UpdateFlyingShadowDistance()
    {
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) return;
        if (!hasSavedShadowDist)
        {
            savedShadowDist = urp.shadowDistance;
            hasSavedShadowDist = true;
        }
        float desired = Mathf.Clamp(GetAltitudeAboveGround() + 22f, savedShadowDist, 60f);
        if (Mathf.Abs(urp.shadowDistance - desired) > 2.0f)
        {
            urp.shadowDistance = desired;
        }
    }

    private void RestoreFlyingShadowDistance()
    {
        if (!hasSavedShadowDist) return;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            urp.shadowDistance = savedShadowDist;
        }
        hasSavedShadowDist = false;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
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
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            promptStyle.normal.textColor = new Color(0.24f, 0.94f, 1.0f);
        }
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            hudStyle.normal.textColor = new Color(0.32f, 0.98f, 0.62f);
        }
        if (warnStyle == null)
        {
            warnStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            warnStyle.normal.textColor = new Color(1.0f, 0.72f, 0.22f);
        }
        if (reticleLabelStyle == null)
        {
            reticleLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }
        if (compassStyle == null)
        {
            compassStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            compassStyle.normal.textColor = new Color(0.76f, 0.96f, 0.84f);
        }
        if (tagStyle == null)
        {
            tagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        if (IsFlying)
        {
            DrawHelicopterTacticalTargets();
            DrawHelicopterCombatReticle();
            DrawHelicopterCombatIntegrityHud();
            GUI.color = Color.white;
        }
        else if (isFocused && !isCrashing && !isWrecked)
        {
            const float pw = 310f;
            const float ph = 34f;
            float px = (Screen.width - pw) * 0.5f;
            float py = Screen.height * 0.72f;
            GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.84f);
            GUI.DrawTexture(new Rect(px, py, pw, ph), solidTex);
            GUI.color = new Color(0.24f, 0.94f, 1.0f, 0.90f);
            GUI.DrawTexture(new Rect(px, py, pw, 2f), solidTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(px, py + 2f, pw, ph - 2f), "[E] HARBIY VERTOLYOTGA O'TIRISH", promptStyle);
        }
    }

    private void DrawHelicopterTacticalTargets()
    {
        if (mainCam == null) return;
        float w = Screen.width;
        float h = Screen.height;
        float cx = w * 0.5f;
        float cy = h * 0.5f;
        Vector3 camPos = mainCam.transform.position;

        void DrawThreatMarker(Vector3 worldPos, Color col, string label, float size, float hp01, bool onlyNearCenter)
        {
            float dist = Vector3.Distance(camPos, worldPos);
            if (dist < 6f || dist > (onlyNearCenter ? 135f : 220f)) return;
            Vector3 sp = mainCam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.5f) return;
            float sx = sp.x;
            float sy = h - sp.y;
            if (sx < 34f || sx > w - 34f || sy < 44f || sy > h - 68f) return;
            if (onlyNearCenter)
            {
                float dx = sx - cx;
                float dy = sy - cy;
                if (dx * dx + dy * dy > (h * 0.34f) * (h * 0.34f)) return;
            }

            GUI.color = col;
            if (onlyNearCenter)
            {
                // Yerdagi dushmanlar uchun ixcham toza qizil uchburchak-belgi:
                GUI.DrawTexture(new Rect(sx - 5f, sy - size - 6f, 10f, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx - 3f, sy - size - 4f, 6f, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx - 1f, sy - size - 2f, 2f, 2f), solidTex);
            }
            else
            {
                // Muhim tahdidlar (KOBRA-01, SAM-TUREL, DRON) uchun burchak ramka + masofa:
                float r = size;
                float arm = 5f;
                GUI.DrawTexture(new Rect(sx - r, sy - r, arm, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx - r, sy - r, 2f, arm), solidTex);
                GUI.DrawTexture(new Rect(sx + r - arm, sy - r, arm, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx + r - 2f, sy - r, 2f, arm), solidTex);
                GUI.DrawTexture(new Rect(sx - r, sy + r - 2f, arm, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx - r, sy + r - arm, 2f, arm), solidTex);
                GUI.DrawTexture(new Rect(sx + r - arm, sy + r - 2f, arm, 2f), solidTex);
                GUI.DrawTexture(new Rect(sx + r - 2f, sy + r - arm, 2f, arm), solidTex);

                if (hp01 >= 0f)
                {
                    float bw = r * 2.2f;
                    GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.78f);
                    GUI.DrawTexture(new Rect(sx - bw * 0.5f, sy - r - 8f, bw, 4f), solidTex);
                    GUI.color = col;
                    GUI.DrawTexture(new Rect(sx - bw * 0.5f, sy - r - 8f, bw * hp01, 4f), solidTex);
                }

                GUI.color = Color.white;
                tagStyle.normal.textColor = col;
                GUI.Label(new Rect(sx - 54f, sy + r + 1f, 108f, 15f), $"{label} {(int)dist}m", tagStyle);
            }
        }

        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter hObj = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (hObj == null || hObj.IsDestroyed || hObj.IsCrashing) continue;
            DrawThreatMarker(hObj.GetCenterWorldPos(), new Color(1.0f, 0.24f, 0.18f, 0.94f), "KOBRA-01", 16f,
                Mathf.Clamp01(hObj.CurrentHealth / Mathf.Max(1f, hObj.MaxHealth)), onlyNearCenter: false);
        }
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            DrawThreatMarker(t.transform.position + Vector3.up * 1.4f,
                t.HasAntiAirMissiles ? new Color(1.0f, 0.34f, 0.14f, 0.92f) : new Color(1.0f, 0.66f, 0.18f, 0.88f),
                t.HasAntiAirMissiles ? "SAM" : "TUREL", 12f, -1f, onlyNearCenter: false);
        }
        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone dr = FlyingCombatDrone.ActiveDrones[i];
            if (dr == null || dr.IsDestroyed) continue;
            DrawThreatMarker(dr.transform.position, new Color(1.0f, 0.78f, 0.22f, 0.90f), "DRON", 10f, -1f, onlyNearCenter: false);
        }
        for (int i = 0; i < ArenaBotAgent.ActiveBots.Count; i++)
        {
            ArenaBotAgent b = ArenaBotAgent.ActiveBots[i];
            if (b == null || b.IsDead || !b.gameObject.activeInHierarchy) continue;
            DrawThreatMarker(b.transform.position + Vector3.up * 1.7f, new Color(1.0f, 0.32f, 0.24f, 0.80f), "", 4f, -1f, onlyNearCenter: true);
        }
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            bool isTitan = m.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut;
            DrawThreatMarker(m.transform.position + Vector3.up * (isTitan ? 2.6f : 1.7f),
                isTitan ? new Color(1.0f, 0.28f, 0.16f, 0.94f) : new Color(1.0f, 0.48f, 0.18f, 0.78f),
                isTitan ? "TITAN" : "", isTitan ? 13f : 4f, -1f, onlyNearCenter: !isTitan);
        }
    }

    private void DrawHelicopterCombatReticle()
    {
        float w = Screen.width;
        float h = Screen.height;
        float cx = w * 0.5f;
        float cy = h * 0.5f;
        bool opticMode = heliCameraMode == 1;

        // Apache TADS optik rejimda kinematografik burchak ramkalari:
        if (opticMode)
        {
            float fw = w * 0.34f;
            float fh = h * 0.34f;
            float flen = 34f;
            GUI.color = new Color(0.24f, 0.96f, 0.58f, 0.52f);
            GUI.DrawTexture(new Rect(cx - fw, cy - fh, flen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - fw, cy - fh, 2f, flen), solidTex);
            GUI.DrawTexture(new Rect(cx + fw - flen, cy - fh, flen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx + fw - 2f, cy - fh, 2f, flen), solidTex);
            GUI.DrawTexture(new Rect(cx - fw, cy + fh - 2f, flen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - fw, cy + fh - flen, 2f, flen), solidTex);
            GUI.DrawTexture(new Rect(cx + fw - flen, cy + fh - 2f, flen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx + fw - 2f, cy + fh - flen, 2f, flen), solidTex);
        }

        Color retCol = hasLockedEnemyTarget
            ? new Color(1.0f, 0.26f, 0.16f, 0.98f)
            : (crewFiringWeapons
                ? new Color(1.0f, 0.72f, 0.18f, 0.96f)
                : new Color(0.26f, 0.98f, 0.58f, 0.90f));
        float gap = crewFiringWeapons ? 11f : (combatFocusActive ? 6f : 8f);
        float arm = opticMode ? 18f : 13f;

        GUI.color = retCol;
        GUI.DrawTexture(new Rect(cx - gap - arm, cy - 1f, arm, 2f), solidTex);
        GUI.DrawTexture(new Rect(cx + gap, cy - 1f, arm, 2f), solidTex);
        GUI.DrawTexture(new Rect(cx - 1f, cy - gap - arm, 2f, arm), solidTex);
        GUI.DrawTexture(new Rect(cx - 1f, cy + gap, 2f, arm), solidTex);
        GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), solidTex);

        if (hasLockedEnemyTarget)
        {
            float pulse = 1.0f + 0.08f * Mathf.Sin(Time.time * 16f);
            float br = (opticMode ? 24f : 21f) * pulse;
            GUI.DrawTexture(new Rect(cx - br, cy - br, 7f, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - br, cy - br, 2f, 7f), solidTex);
            GUI.DrawTexture(new Rect(cx + br - 7f, cy - br, 7f, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx + br - 2f, cy - br, 2f, 7f), solidTex);
            GUI.DrawTexture(new Rect(cx - br, cy + br - 2f, 7f, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - br, cy + br - 7f, 2f, 7f), solidTex);
            GUI.DrawTexture(new Rect(cx + br - 7f, cy + br - 2f, 7f, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx + br - 2f, cy + br - 7f, 2f, 7f), solidTex);

            GUI.color = Color.white;
            reticleLabelStyle.normal.textColor = new Color(1.0f, 0.42f, 0.24f);
            string lockInfo = !string.IsNullOrEmpty(lockedTargetLabel)
                ? $"[LOCK] {lockedTargetLabel} • {(int)lockedTargetDist}m"
                : $"[LOCK] {(int)lockedTargetDist}m";
            GUI.Label(new Rect(cx - 120f, cy + br + 6f, 240f, 18f), lockInfo, reticleLabelStyle);
        }
        else if (hasPredictedHit)
        {
            GUI.color = Color.white;
            tagStyle.normal.textColor = new Color(0.68f, 0.96f, 0.80f, 0.84f);
            GUI.Label(new Rect(cx - 45f, cy + 24f, 90f, 16f), $"{(int)lockedTargetDist}m", tagStyle);
        }

        // O'q yoki raketa tekkanda aniq X Hitmarker:
        if (hitmarkerTimer > 0f)
        {
            float a = Mathf.Clamp01(hitmarkerTimer / 0.18f);
            GUI.color = hitmarkerWasKill
                ? new Color(1.0f, 0.20f, 0.14f, a)
                : new Color(1.0f, 0.98f, 0.92f, a);
            for (int step = 0; step < 7; step++)
            {
                float o = 5f + step * 1.4f;
                GUI.DrawTexture(new Rect(cx - o - 1f, cy - o - 1f, 2.5f, 2.5f), solidTex);
                GUI.DrawTexture(new Rect(cx + o - 1f, cy - o - 1f, 2.5f, 2.5f), solidTex);
                GUI.DrawTexture(new Rect(cx - o - 1f, cy + o - 1f, 2.5f, 2.5f), solidTex);
                GUI.DrawTexture(new Rect(cx + o - 1f, cy + o - 1f, 2.5f, 2.5f), solidTex);
            }
        }
    }

    private void DrawHelicopterCombatIntegrityHud()
    {
        float w = Screen.width;
        float h = Screen.height;

        // 0. Yuqori ixcham aviatsiya telemetriya paneli (Yo'nalish • Balandlik • Tezlik • Kamera):
        const float topW = 360f;
        const float topH = 26f;
        float topX = (w - topW) * 0.5f;
        GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.74f);
        GUI.DrawTexture(new Rect(topX, 12f, topW, topH), solidTex);
        GUI.color = new Color(0.28f, 0.94f, 0.58f, 0.72f);
        GUI.DrawTexture(new Rect(topX, 12f + topH - 2f, topW, 2f), solidTex);
        GUI.color = Color.white;

        int hdg = Mathf.RoundToInt(Mathf.Repeat(transform.eulerAngles.y, 360f));
        int altM = Mathf.RoundToInt(GetAltitudeAboveGround());
        int spdKmh = Mathf.RoundToInt(worldVelocity.magnitude * 3.6f);
        string camLabel = heliCameraMode == 1 ? "OPTIK" : (heliCameraMode == 0 ? "KABINA" : "TASHQI");
        string hoverTag = combatFocusActive ? " • HOVER" : "";
        GUI.Label(new Rect(topX, 13f, topW, topH - 2f),
            $"HDG {hdg:000}°  •  ALT {altM}m  •  {spdKmh} km/s  •  {camLabel}{hoverTag}", compassStyle);

        // Qo'nish maslahati ([E] havoda bosilganda):
        if (landHintTimer > 0f)
        {
            GUI.color = new Color(0.06f, 0.08f, 0.10f, 0.84f);
            GUI.DrawTexture(new Rect(w * 0.5f - 175f, 44f, 350f, 26f), solidTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(w * 0.5f - 175f, 44f, 350f, 26f), "TUSHISH UCHUN [C] BILAN YERGA QO'NING", warnStyle);
        }
        else if (incomingMissileCount > 0)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 18f);
            GUI.color = new Color(0.55f, 0.06f, 0.04f, 0.86f * pulse);
            GUI.DrawTexture(new Rect(w * 0.5f - 185f, 44f, 370f, 28f), solidTex);
            GUI.color = Color.white;
            warnStyle.normal.textColor = new Color(1.0f, 0.92f, 0.72f);
            GUI.Label(new Rect(w * 0.5f - 185f, 45f, 370f, 26f),
                $"! RAKETA KELMOQDA ({(int)nearestMissileDist}m) — [X] FLARE !", warnStyle);
            warnStyle.normal.textColor = new Color(1.0f, 0.72f, 0.22f);
        }

        // 1. Zarba yoki yaqinlashayotgan raketa qizil chegara impulsi:
        float dangerAlpha = damageFlashTimer > 0f ? Mathf.Clamp01(damageFlashTimer / 0.58f) * 0.42f : 0f;
        if (incomingMissileCount > 0 && nearestMissileDist < 42f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
            dangerAlpha = Mathf.Max(dangerAlpha, pulse * 0.26f);
        }
        if (dangerAlpha > 0.01f)
        {
            float border = 14f;
            GUI.color = new Color(1.0f, 0.14f, 0.08f, dangerAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, w, border), solidTex);
            GUI.DrawTexture(new Rect(0f, h - border, w, border), solidTex);
            GUI.DrawTexture(new Rect(0f, border, border, h - border * 2f), solidTex);
            GUI.DrawTexture(new Rect(w - border, border, border, h - border * 2f), solidTex);
        }

        // 2. Vertolyot korpusi zirh (HP) + Flare holati (pastki-chapda):
        float hp01 = HullHealth01;
        float barW = 176f;
        float barH = 9f;
        float bx = 22f;
        float by = h - 54f;
        GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.80f);
        GUI.DrawTexture(new Rect(bx - 8f, by - 20f, barW + 16f, 52f), solidTex);
        GUI.color = Color.white;
        tagStyle.normal.textColor = new Color(0.76f, 0.84f, 0.90f);
        GUI.Label(new Rect(bx - 4f, by - 18f, barW + 8f, 16f), $"ZIRH {Mathf.RoundToInt(hp01 * 100f)}%   •   [X] FLARE", tagStyle);

        GUI.color = new Color(0.10f, 0.13f, 0.16f, 0.90f);
        GUI.DrawTexture(new Rect(bx, by, barW, barH), solidTex);
        Color fillCol;
        if (hp01 > 0.65f) fillCol = new Color(0.24f, 0.92f, 0.54f, 0.95f);
        else if (hp01 > 0.36f) fillCol = new Color(1.0f, 0.72f, 0.16f, 0.95f);
        else
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 14f);
            fillCol = new Color(1.0f, 0.20f, 0.14f, blink);
        }
        GUI.color = fillCol;
        GUI.DrawTexture(new Rect(bx, by, barW * hp01, barH), solidTex);

        // Issiqlik tuzog'i ([X] Flares) tayyorlik chizig'i:
        float flare01 = 1f - Mathf.Clamp01(flareCooldown / 4.5f);
        float fby = by + barH + 6f;
        GUI.color = new Color(0.10f, 0.13f, 0.16f, 0.85f);
        GUI.DrawTexture(new Rect(bx, fby, barW, 5f), solidTex);
        GUI.color = flare01 >= 0.99f
            ? new Color(1.0f, 0.84f, 0.24f, 0.96f)
            : new Color(0.32f, 0.74f, 0.92f, 0.80f);
        GUI.DrawTexture(new Rect(bx, fby, barW * flare01, 5f), solidTex);

        // 2.6. O'ng-pastki burchak: O'yinchi qo'lda qurol ko'rsatkichi ([LMB] 30mm / [RMB] 12x Hydra Raketa):
        const float wpW = 264f;
        const float wpH = 66f;
        float wpx = w - wpW - 22f;
        float wpy = h - wpH - 22f;
        GUI.color = new Color(0.04f, 0.06f, 0.09f, 0.82f);
        GUI.DrawTexture(new Rect(wpx, wpy, wpW, wpH), solidTex);
        GUI.color = new Color(0.95f, 0.74f, 0.22f, 0.92f);
        GUI.DrawTexture(new Rect(wpx, wpy, wpW, 2f), solidTex);
        GUI.color = Color.white;

        reticleLabelStyle.normal.textColor = new Color(0.95f, 0.97f, 0.99f);
        GUI.Label(new Rect(wpx + 6f, wpy + 5f, wpW - 12f, 18f),
            $"[LMB] 30MM  •  [RMB] HYDRA {rocketAmmo}/{MaxRocketAmmo}", reticleLabelStyle);

        // 12 ta Hydra raketa indikatori:
        float pipStartX = wpx + 12f;
        float pipY = wpy + 28f;
        float pipW = (wpW - 24f - (MaxRocketAmmo - 1) * 3f) / MaxRocketAmmo;
        for (int r = 0; r < MaxRocketAmmo; r++)
        {
            GUI.color = r < rocketAmmo
                ? new Color(1.0f, 0.62f, 0.16f, 0.96f)
                : new Color(0.18f, 0.22f, 0.26f, 0.72f);
            GUI.DrawTexture(new Rect(pipStartX + r * (pipW + 3f), pipY, pipW, 9f), solidTex);
        }
        GUI.color = Color.white;
        tagStyle.normal.textColor = new Color(0.72f, 0.80f, 0.88f);
        GUI.Label(new Rect(wpx + 4f, wpy + 44f, wpW - 8f, 16f), "[WASD] UCHISH • [SPACE/C] BALANDLIK • [SHIFT] ZOOM • [V] OPTIK", tagStyle);

        // 3. Quvib kelayotgan raketalar uchun qizil RWR nishon belgilari (ekran ichida yoki chetida):
        if (mainCam != null && incomingMissileCount > 0)
        {
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float ringR = Mathf.Min(w, h) * 0.30f;
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 22f);
            Color mCol = new Color(1.0f, 0.22f, 0.12f, blink);

            for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
            {
                HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
                if (m == null || !m.IsActive || m.TargetHelicopter != this) continue;

                Vector3 sp = mainCam.WorldToScreenPoint(m.transform.position);
                bool inFront = sp.z > 0.1f;
                float sx = sp.x;
                float sy = h - sp.y;
                float px, py;

                if (inFront && sx >= 46f && sx <= w - 46f && sy >= 46f && sy <= h - 46f)
                {
                    px = sx;
                    py = sy;
                }
                else
                {
                    float dx = inFront ? (sx - cx) : (cx - sx);
                    float dy = inFront ? (sy - cy) : (cy - sy);
                    float mag = Mathf.Sqrt(dx * dx + dy * dy);
                    if (mag < 0.001f) { dx = 0f; dy = -1f; mag = 1f; }
                    px = cx + (dx / mag) * ringR;
                    py = cy + (dy / mag) * ringR;
                }

                // Kichik qizil kvadrat ramka (RWR raketa ogohlantirishi):
                const float r = 9f;
                GUI.color = mCol;
                GUI.DrawTexture(new Rect(px - r, py - r, r * 2f, 2f), solidTex);
                GUI.DrawTexture(new Rect(px - r, py + r - 2f, r * 2f, 2f), solidTex);
                GUI.DrawTexture(new Rect(px - r, py - r, 2f, r * 2f), solidTex);
                GUI.DrawTexture(new Rect(px + r - 2f, py - r, 2f, r * 2f), solidTex);
                GUI.DrawTexture(new Rect(px - 2f, py - 2f, 4f, 4f), solidTex);
            }
        }
    }

    private void SetupRotorDownwashDust()
    {
        GameObject psGo = new GameObject("HeliRotorDownwashDust");
        psGo.transform.SetParent(transform, false);
        downwashDustPs = psGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = downwashDustPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 8.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.3f, 2.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.05f;
        main.maxParticles = 42;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new Color(0.74f, 0.72f, 0.68f, 0.28f);

        ParticleSystem.EmissionModule em = downwashDustPs.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = downwashDustPs.shape;
        shape.shapeType = ParticleSystemShapeType.Donut;
        shape.radius = 3.6f;
        shape.donutRadius = 0.65f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule sol = downwashDustPs.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.65f));

        ParticleSystem.RotationOverLifetimeModule rol = downwashDustPs.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

        ParticleSystem.ColorOverLifetimeModule col = downwashDustPs.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.78f, 0.76f, 0.72f), 0f), new GradientColorKey(new Color(0.60f, 0.60f, 0.58f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.28f, 0.22f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer psr = downwashDustPs.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            if (cachedDownwashDustMat == null)
            {
                cachedDownwashDustMat = TacticalVfxBank.CreateSoftParticleMaterial(new Color(0.84f, 0.80f, 0.74f, 0.48f), additive: false);
            }
            psr.sharedMaterial = cachedDownwashDustMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
    }

    private void UpdateFlareDispenser(float dt)
    {
        if (flareSalvoPairsLeft <= 0) return;
        flareSalvoTimer -= dt;
        if (flareSalvoTimer > 0f) return;

        flareSalvoPairsLeft--;
        flareSalvoTimer = 0.11f;

        Vector3 leftOrigin = visualPivot != null
            ? visualPivot.TransformPoint(new Vector3(-1.35f, 1.35f, -3.2f))
            : (transform.position - transform.right * 1.35f - transform.forward * 3.2f + Vector3.up * 1.35f);
        Vector3 rightOrigin = visualPivot != null
            ? visualPivot.TransformPoint(new Vector3(1.35f, 1.35f, -3.2f))
            : (transform.position + transform.right * 1.35f - transform.forward * 3.2f + Vector3.up * 1.35f);

        Vector3 leftVel = worldVelocity * 0.45f - transform.right * UnityEngine.Random.Range(14f, 19f) - transform.forward * 7f - Vector3.up * 3.5f;
        Vector3 rightVel = worldVelocity * 0.45f + transform.right * UnityEngine.Random.Range(14f, 19f) - transform.forward * 7f - Vector3.up * 3.5f;

        ThermalFlareDecoy.Spawn(leftOrigin, leftVel);
        ThermalFlareDecoy.Spawn(rightOrigin, rightVel);

        if (weaponAudio != null)
        {
            AudioClip pop = TacticalAudioBank.GetWeaponFireClip(WeaponId.Saiga);
            if (pop != null)
            {
                weaponAudio.pitch = UnityEngine.Random.Range(1.55f, 1.78f);
                weaponAudio.PlayOneShot(pop, 0.46f);
            }
        }
    }

    private void UpdateRotorDownwashDust(float dt)
    {
        if (downwashDustPs == null) return;
        float groundY = SampleSupportHeight(transform.position);
        float alt = Mathf.Max(0f, transform.position.y - groundY);
        ParticleSystem.EmissionModule em = downwashDustPs.emission;

        if (!IsFlying || isWrecked || rotorRpm01 < 0.30f || alt >= 18f)
        {
            em.rateOverTime = 0f;
            return;
        }

        float intensity = rotorRpm01 * Mathf.Clamp01(1f - alt / 18f);
        downwashDustPs.transform.position = new Vector3(transform.position.x, groundY + 0.16f, transform.position.z);
        downwashDustPs.transform.rotation = Quaternion.identity;
        em.rateOverTime = intensity * 28f;
    }
}
