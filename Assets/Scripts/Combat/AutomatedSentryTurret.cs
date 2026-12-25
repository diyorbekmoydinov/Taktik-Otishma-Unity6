using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Metro 5-zona lazer darvozasini qo'riqlovchi avtomat ikki stvolli jangovar turel:
/// - Bo'sh vaqtda zalni lazer nuri bilan skanerlaydi
/// - O'yinchini ko'rganda burilib nishonga oladi va ikki stvoldan navbatma-navbat o't ochadi
/// - O'q va granatalar bilan portlatib yo'q qilinadi
/// </summary>
public class AutomatedSentryTurret : MonoBehaviour, IDamageable
{
    public static readonly List<AutomatedSentryTurret> ActiveTurrets = new List<AutomatedSentryTurret>(16);
    private static readonly RaycastHit[] RayBuf = new RaycastHit[12];
    private static Material sharedLaserMat;
    private static GameObject cachedCustomTurretPrefab;
    private static bool searchedCustomTurret;
    private static Material cachedCustomTurretPbrMat;
    private static Mesh cachedSplitBaseMesh;
    private static Mesh cachedSplitYawMesh;
    private static Mesh cachedSplitPitchMesh;
    private static Mesh cachedSplitBarrelAMesh;
    private static Mesh cachedSplitBarrelBMesh;
    private static Vector3 cachedSwivelPivotUnit;
    private static Vector3 cachedTrunnionPivotUnit;
    private static Vector3 cachedMuzzleAUnit;
    private static Vector3 cachedMuzzleBUnit;
    private static Vector3 cachedSensorUnit;
    private static bool cachedSplitReady;
    public static bool UsingCustomTurretModel => cachedCustomTurretPrefab != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveTurrets.Clear();
        sharedLaserMat = null;
        cachedCustomTurretPrefab = null;
        searchedCustomTurret = false;
        cachedCustomTurretPbrMat = null;
        cachedSplitBaseMesh = null;
        cachedSplitYawMesh = null;
        cachedSplitPitchMesh = null;
        cachedSplitBarrelAMesh = null;
        cachedSplitBarrelBMesh = null;
        cachedSplitReady = false;
    }

    private static Material GetCustomTurretPbrMaterial()
    {
        if (cachedCustomTurretPbrMat != null) return cachedCustomTurretPbrMat;
        Texture2D baseColor = Resources.Load<Texture2D>("Turrets/Textures/Sentry_BaseColor");
        if (baseColor == null) return null;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(lit);
        mat.name = "DarwinSentryTurret_URP_PBR";
        mat.mainTexture = baseColor;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseColor);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

        Texture2D metalSmooth = Resources.Load<Texture2D>("Turrets/Textures/Sentry_MetalSmooth");
        if (metalSmooth != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", metalSmooth);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        }
        else
        {
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.65f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.48f);
        }

        Texture2D normal = Resources.Load<Texture2D>("Turrets/Textures/Sentry_Normal");
        if (normal != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
        }

        cachedCustomTurretPbrMat = mat;
        return cachedCustomTurretPbrMat;
    }

    public static GameObject LoadPreferredTurretPrefab()
    {
        if (!searchedCustomTurret)
        {
            searchedCustomTurret = true;
            GameObject[] customTurrets = Resources.LoadAll<GameObject>("Turrets");
            if (customTurrets != null && customTurrets.Length > 0)
            {
                cachedCustomTurretPrefab = customTurrets[0];
            }
        }
        if (cachedCustomTurretPrefab != null) return cachedCustomTurretPrefab;
        return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-laser-turret");
    }

    void OnEnable()
    {
        if (!ActiveTurrets.Contains(this)) ActiveTurrets.Add(this);
    }

    void OnDisable()
    {
        ActiveTurrets.Remove(this);
    }

    public string TurretName { get; private set; } = "AVTO-TUREL";
    public bool IsDestroyed { get; private set; }
    public bool IsAllied { get; private set; }
    public bool HasAntiAirMissiles { get; private set; }

    private ArenaBotAgent alliedTargetBot;
    private LabMonsterAgent alliedTargetMonster;
    private FlyingCombatDrone alliedTargetDrone;
    private Vector3 alliedAimWorld;

    private Transform playerTarget;
    private Transform turretYawPivot;
    private Transform turretPitchPivot;
    private Transform barrelARecoilPivot;
    private Transform barrelBRecoilPivot;
    private Transform leftMuzzle;
    private Transform rightMuzzle;
    private Transform sensorOrigin;
    private Transform leftMissileMuzzle;
    private Transform rightMissileMuzzle;
    private Light muzzleLight;
    private Light aaBeaconLight;
    private LineRenderer laserLine;
    private AudioSource spatialAudio;

    private float aaMaxRange = 215f;
    private float aaMissileInterval = 4.6f;
    private float aaMissileDamage = 26f;
    private int aaSalvoSize = 1;
    private float aaMissileCooldown = 1.6f;
    private float aaLockTimer;
    private int aaSalvoRemaining;
    private float aaSalvoShotTimer;
    private int aaPodToggle;
    private bool aaPodsBuilt;

    private float baseYawDeg;
    private float currentYawDeg;
    private float currentYawVel;
    private float currentPitchDeg;
    private float currentPitchVel;
    private float barrelARecoil;
    private float barrelBRecoil;
    private bool usingArticulatedRig;
    private float maxHealth = 220f;
    private float currentHealth = 220f;
    private float scanPhase;
    private float maxEngageZ = float.PositiveInfinity;
    private float yawArcLimit = 82f;
    private bool zoneStreamingCulled;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;

    private float losNextCheckTime;
    private bool hasLos;
    private float suppressMemoryTimer;
    private Vector3 lastSeenPlayerPos;

    private float laserProbeNextTime;
    private Vector3 cachedLaserEnd;

    private float burstCooldown;
    private float shotTimer;
    private int burstShotsLeft;
    private int barrelToggle;
    private float muzzleLightTimer;

    public void Initialize(
        string turretName,
        Transform target,
        float baseYaw,
        float maxHp = 220f,
        float phaseOffset = 0f,
        float maxTargetZ = float.PositiveInfinity,
        float maxYawArc = 82f)
    {
        TurretName = string.IsNullOrEmpty(turretName) ? "AVTO-TUREL" : turretName;
        playerTarget = target;
        baseYawDeg = baseYaw;
        currentYawDeg = baseYaw;
        transform.rotation = Quaternion.Euler(0f, currentYawDeg, 0f);

        maxHealth = Mathf.Max(60f, maxHp);
        currentHealth = maxHealth;
        IsDestroyed = false;
        scanPhase = phaseOffset;
        maxEngageZ = maxTargetZ;
        yawArcLimit = Mathf.Clamp(maxYawArc, 15f, 180f);
        burstCooldown = 0.15f + (Mathf.Abs(phaseOffset) % 0.45f);

        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedColliders = GetComponentsInChildren<Collider>(true);
        OptimizeRenderers();
        BuildWeaponRig();
    }

    public void InitializeAllied(string turretName, float baseYaw, float maxHp = 350f)
    {
        IsAllied = true;
        Initialize(turretName, null, baseYaw, maxHp, 0f, float.PositiveInfinity, 180f);
        SetLaserBeamColor(false);
    }

    public void ConfigureAntiAirMissiles(
        bool enabled,
        float maxRange = 215f,
        float fireInterval = 4.6f,
        float missileDamage = 26f,
        int salvoCount = 1)
    {
        HasAntiAirMissiles = enabled;
        aaMaxRange = Mathf.Clamp(maxRange, 60f, 320f);
        aaMissileInterval = Mathf.Clamp(fireInterval, 2.2f, 12f);
        aaMissileDamage = Mathf.Clamp(missileDamage, 10f, 65f);
        aaSalvoSize = Mathf.Clamp(salvoCount, 1, 2);
        aaMissileCooldown = 1.2f + (Mathf.Abs(scanPhase) % 1.4f);
        aaLockTimer = 0f;
        aaSalvoRemaining = 0;

        if (enabled && !aaPodsBuilt)
        {
            BuildAntiAirMissilePods();
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            OptimizeRenderers();
        }
    }

    private void BuildAntiAirMissilePods()
    {
        aaPodsBuilt = true;
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material podMat = new Material(litSh) { color = new Color(0.20f, 0.24f, 0.19f) };
        if (podMat.HasProperty("_Metallic")) podMat.SetFloat("_Metallic", 0.55f);
        if (podMat.HasProperty("_Smoothness")) podMat.SetFloat("_Smoothness", 0.42f);

        Material darkMat = new Material(litSh) { color = new Color(0.10f, 0.11f, 0.13f) };
        if (darkMat.HasProperty("_Metallic")) darkMat.SetFloat("_Metallic", 0.72f);

        Material warheadMat = new Material(litSh) { color = new Color(0.86f, 0.24f, 0.10f) };
        warheadMat.EnableKeyword("_EMISSION");
        if (warheadMat.HasProperty("_EmissionColor")) warheadMat.SetColor("_EmissionColor", new Color(0.95f, 0.22f, 0.06f) * 1.4f);

        GameObject launcherPrefab = Resources.Load<GameObject>("Projectiles/H70_RocketLauncher");
        Transform podParent = turretYawPivot != null ? turretYawPivot : transform;
        float parentYOff = turretYawPivot != null ? turretYawPivot.localPosition.y : 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject podRoot = new GameObject(side < 0 ? "SAM_Pod_L" : "SAM_Pod_R");
            podRoot.transform.SetParent(podParent, false);
            podRoot.transform.localPosition = new Vector3(side * 0.76f, 1.12f - parentYOff, 0.08f);
            podRoot.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);

            // Mustahkam yon tayanch:
            GameObject strut = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strut.name = "PodMountStrut";
            Destroy(strut.GetComponent<Collider>());
            strut.transform.SetParent(podRoot.transform, false);
            strut.transform.localPosition = new Vector3(-side * 0.24f, -0.06f, -0.05f);
            strut.transform.localScale = new Vector3(0.42f, 0.14f, 0.34f);
            strut.GetComponent<Renderer>().sharedMaterial = darkMat;

            bool spawnedReal = false;
            if (launcherPrefab != null)
            {
                GameObject realPod = RealisticPropHelper.SpawnFittedHorizontal(
                    podRoot.transform,
                    side < 0 ? "H70Pod_L" : "H70Pod_R",
                    launcherPrefab,
                    new Vector3(0.46f, 0.46f, 1.38f),
                    new Vector3(0f, 0f, 0.12f),
                    0f,
                    worldSpace: false,
                    groundBottom: false,
                    uniformScale: true,
                    alignLongestHorizontalToZ: true,
                    addBoxCollider: false);
                spawnedReal = realPod != null;
            }

            if (!spawnedReal)
            {
                GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                housing.name = "SamTubeBox";
                Destroy(housing.GetComponent<Collider>());
                housing.transform.SetParent(podRoot.transform, false);
                housing.transform.localPosition = new Vector3(0f, 0f, 0.10f);
                housing.transform.localScale = new Vector3(0.42f, 0.38f, 1.24f);
                housing.GetComponent<Renderer>().sharedMaterial = podMat;

                for (int r = 0; r < 4; r++)
                {
                    float ox = (r % 2 == 0 ? -0.10f : 0.10f);
                    float oy = (r < 2 ? 0.09f : -0.09f);
                    GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    tip.name = "WarheadTip_" + r;
                    Destroy(tip.GetComponent<Collider>());
                    tip.transform.SetParent(podRoot.transform, false);
                    tip.transform.localPosition = new Vector3(ox, oy, 0.74f);
                    tip.transform.localScale = new Vector3(0.11f, 0.11f, 0.16f);
                    tip.GetComponent<Renderer>().sharedMaterial = warheadMat;
                }
            }

            GameObject muz = new GameObject(side < 0 ? "SAM_Muzzle_L" : "SAM_Muzzle_R");
            muz.transform.SetParent(podRoot.transform, false);
            muz.transform.localPosition = new Vector3(0f, 0.02f, 0.92f);
            muz.transform.localRotation = Quaternion.identity;
            if (side < 0) leftMissileMuzzle = muz.transform;
            else rightMissileMuzzle = muz.transform;
        }

        // Yuqori qismdagi SAM havo-mudofaa radar mayoqchasi:
        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        beacon.name = "SAM_RadarBeacon";
        Destroy(beacon.GetComponent<Collider>());
        beacon.transform.SetParent(podParent, false);
        beacon.transform.localPosition = new Vector3(0f, 1.48f - parentYOff, -0.06f);
        beacon.transform.localScale = new Vector3(0.22f, 0.18f, 0.22f);
        beacon.GetComponent<Renderer>().sharedMaterial = warheadMat;

        GameObject blGo = new GameObject("SAM_BeaconLight");
        blGo.transform.SetParent(beacon.transform, false);
        aaBeaconLight = blGo.AddComponent<Light>();
        aaBeaconLight.type = LightType.Point;
        aaBeaconLight.color = new Color(1.0f, 0.26f, 0.08f);
        aaBeaconLight.range = 6.5f;
        aaBeaconLight.intensity = 2.6f;
        aaBeaconLight.shadows = LightShadows.None;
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
        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null) cachedColliders[i].enabled = active && !IsDestroyed;
            }
        }
        if (!active)
        {
            burstShotsLeft = 0;
            aaSalvoRemaining = 0;
            aaLockTimer = 0f;
            if (laserLine != null) laserLine.enabled = false;
            if (muzzleLight != null) muzzleLight.enabled = false;
            if (aaBeaconLight != null) aaBeaconLight.enabled = false;
        }
        else if (aaBeaconLight != null && !IsDestroyed)
        {
            aaBeaconLight.enabled = true;
        }
    }

    private void OptimizeRenderers()
    {
        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }

    private void BuildWeaponRig()
    {
        usingArticulatedRig = false;
        if (UsingCustomTurretModel)
        {
            Material pbr = GetCustomTurretPbrMaterial();
            usingArticulatedRig = TryBuildArticulatedCustomTurretRig(pbr);
            if (!usingArticulatedRig && pbr != null && cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    Renderer r = cachedRenderers[i];
                    if (r == null || r is LineRenderer || r is ParticleSystemRenderer) continue;
                    if (r.name.StartsWith("H70", System.StringComparison.Ordinal) ||
                        r.name.StartsWith("SAM_", System.StringComparison.Ordinal) ||
                        r.name.StartsWith("Pod", System.StringComparison.Ordinal))
                    {
                        continue;
                    }
                    r.sharedMaterial = pbr;
                }
            }
        }
        else
        {
            BuildHeavyMilitaryCannonOverlay();
        }

        if (!usingArticulatedRig)
        {
            leftMuzzle = CreateMountPoint("LeftMuzzle", new Vector3(-0.30f, 0.94f, 1.38f));
            rightMuzzle = CreateMountPoint("RightMuzzle", new Vector3(0.30f, 0.94f, 1.38f));
            sensorOrigin = CreateMountPoint("SensorOrigin", new Vector3(0f, 1.02f, 0.72f));
        }

        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        OptimizeRenderers();

        GameObject lightGo = new GameObject("TurretMuzzleLight");
        lightGo.transform.SetParent(sensorOrigin, false);
        muzzleLight = lightGo.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1.0f, 0.62f, 0.18f);
        muzzleLight.range = 5.5f;
        muzzleLight.intensity = 4.5f;
        muzzleLight.shadows = LightShadows.None;
        muzzleLight.renderMode = LightRenderMode.Auto;
        muzzleLight.enabled = false;

        if (sharedLaserMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            sharedLaserMat = new Material(sh);
            sharedLaserMat.color = Color.white;
        }

        GameObject laserGo = new GameObject("TurretLaserSight");
        laserGo.transform.SetParent(sensorOrigin, false);
        laserLine = laserGo.AddComponent<LineRenderer>();
        laserLine.useWorldSpace = true;
        laserLine.positionCount = 2;
        laserLine.startWidth = 0.022f;
        laserLine.endWidth = 0.012f;
        laserLine.shadowCastingMode = ShadowCastingMode.Off;
        laserLine.receiveShadows = false;
        laserLine.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        laserLine.lightProbeUsage = LightProbeUsage.Off;
        laserLine.reflectionProbeUsage = ReflectionProbeUsage.Off;
        laserLine.sharedMaterial = sharedLaserMat;
        SetLaserBeamColor(false);
        cachedLaserEnd = sensorOrigin.position + transform.forward * 24f;
        laserLine.SetPosition(0, sensorOrigin.position);
        laserLine.SetPosition(1, cachedLaserEnd);

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 0.82f;
        spatialAudio.minDistance = 8.0f;
        spatialAudio.maxDistance = 58.0f;
        spatialAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialAudio.dopplerLevel = 0f;
    }

    private void BuildHeavyMilitaryCannonOverlay()
    {
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material gunMetal = new Material(litSh) { color = new Color(0.13f, 0.14f, 0.16f) };
        if (gunMetal.HasProperty("_Metallic")) gunMetal.SetFloat("_Metallic", 0.82f);
        if (gunMetal.HasProperty("_Smoothness")) gunMetal.SetFloat("_Smoothness", 0.52f);

        Material oliveArmor = new Material(litSh) { color = new Color(0.22f, 0.26f, 0.20f) };
        if (oliveArmor.HasProperty("_Metallic")) oliveArmor.SetFloat("_Metallic", 0.48f);
        if (oliveArmor.HasProperty("_Smoothness")) oliveArmor.SetFloat("_Smoothness", 0.36f);

        Material sensorMat = new Material(litSh) { color = new Color(0.92f, 0.18f, 0.10f) };
        sensorMat.EnableKeyword("_EMISSION");
        if (sensorMat.HasProperty("_EmissionColor")) sensorMat.SetColor("_EmissionColor", new Color(1.0f, 0.22f, 0.10f) * 2.2f);

        GameObject rig = new GameObject("MilitaryRWS_CannonAssembly");
        rig.transform.SetParent(transform, false);

        // Old zirh qalqoni (armored gun shield) va o'q qutisi:
        MakeTurretPart(PrimitiveType.Cube, "ArmorShield", rig.transform, new Vector3(0f, 0.98f, 0.42f), new Vector3(0.92f, 0.50f, 0.09f), Quaternion.Euler(-14f, 0f, 0f), oliveArmor);
        MakeTurretPart(PrimitiveType.Cube, "AmmoDrumL", rig.transform, new Vector3(-0.48f, 0.86f, 0.14f), new Vector3(0.26f, 0.30f, 0.44f), Quaternion.identity, oliveArmor);
        MakeTurretPart(PrimitiveType.Cube, "AmmoDrumR", rig.transform, new Vector3(0.48f, 0.86f, 0.14f), new Vector3(0.26f, 0.30f, 0.44f), Quaternion.identity, oliveArmor);
        MakeTurretPart(PrimitiveType.Cube, "OpticBox", rig.transform, new Vector3(0f, 1.18f, 0.32f), new Vector3(0.32f, 0.22f, 0.34f), Quaternion.identity, gunMetal);
        MakeTurretPart(PrimitiveType.Cylinder, "OpticLens", rig.transform, new Vector3(0f, 1.18f, 0.50f), new Vector3(0.11f, 0.04f, 0.11f), Quaternion.Euler(90f, 0f, 0f), sensorMat);

        // Ikki stvolli og'ir 25mm avtomat pushka (stvollar + sovutish qobig'i + olov so'ndirgich):
        for (int s = -1; s <= 1; s += 2)
        {
            float sx = s * 0.30f;
            MakeTurretPart(PrimitiveType.Cube, "Breech_" + s, rig.transform, new Vector3(sx, 0.94f, 0.32f), new Vector3(0.18f, 0.20f, 0.62f), Quaternion.identity, gunMetal);
            MakeTurretPart(PrimitiveType.Cylinder, "CoolingShroud_" + s, rig.transform, new Vector3(sx, 0.94f, 0.82f), new Vector3(0.12f, 0.32f, 0.12f), Quaternion.Euler(90f, 0f, 0f), oliveArmor);
            MakeTurretPart(PrimitiveType.Cylinder, "HeavyBarrel_" + s, rig.transform, new Vector3(sx, 0.94f, 1.06f), new Vector3(0.068f, 0.46f, 0.068f), Quaternion.Euler(90f, 0f, 0f), gunMetal);
            MakeTurretPart(PrimitiveType.Cylinder, "MuzzleBrake_" + s, rig.transform, new Vector3(sx, 0.94f, 1.36f), new Vector3(0.105f, 0.085f, 0.105f), Quaternion.Euler(90f, 0f, 0f), gunMetal);
        }
    }

    private static void MakeTurretPart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        GameObject o = GameObject.CreatePrimitive(type);
        o.name = name;
        Destroy(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localRotation = rot;
        o.transform.localScale = scale;
        Renderer r = o.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private Vector3 TurretAimForward => turretPitchPivot != null ? turretPitchPivot.forward : (turretYawPivot != null ? turretYawPivot.forward : transform.forward);

    private bool TryBuildArticulatedCustomTurretRig(Material pbrMat)
    {
        MeshFilter srcMf = null;
        MeshRenderer srcMr = null;
        MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.name.StartsWith("H70", System.StringComparison.Ordinal) ||
                mf.name.StartsWith("SAM_", System.StringComparison.Ordinal) ||
                mf.name.StartsWith("Pod", System.StringComparison.Ordinal))
            {
                continue;
            }
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            srcMf = mf;
            srcMr = mr;
            break;
        }
        if (srcMf == null || srcMr == null) return false;

        Mesh srcMesh = srcMf.sharedMesh;
        Matrix4x4 toRoot = transform.worldToLocalMatrix * srcMf.transform.localToWorldMatrix;

        // O'lchamni root fazosida aniq hisoblash:
        Bounds bLocal = srcMesh.bounds;
        Vector3 minR = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 maxR = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int cx = 0; cx < 2; cx++)
        {
            for (int cy = 0; cy < 2; cy++)
            {
                for (int cz = 0; cz < 2; cz++)
                {
                    Vector3 corner = new Vector3(
                        cx == 0 ? bLocal.min.x : bLocal.max.x,
                        cy == 0 ? bLocal.min.y : bLocal.max.y,
                        cz == 0 ? bLocal.min.z : bLocal.max.z);
                    Vector3 p = toRoot.MultiplyPoint3x4(corner);
                    minR = Vector3.Min(minR, p);
                    maxR = Vector3.Max(maxR, p);
                }
            }
        }
        Vector3 rootSize = maxR - minR;
        float rigScale = Mathf.Max(0.4f, Mathf.Max(rootSize.x, Mathf.Max(rootSize.y, rootSize.z)));

        if (!cachedSplitReady)
        {
            if (!srcMesh.isReadable)
            {
                return false;
            }
            if (!BuildCachedArticulatedTurretMeshes(srcMesh, toRoot, out float measuredMaxDim))
            {
                return false;
            }
            if (measuredMaxDim > 0.2f) rigScale = measuredMaxDim;
        }
        else if (srcMesh.isReadable)
        {
            // Har bir turelning aniq o'lchamini (2.2m yoki 2.45m SAM) vertexlardan olamiz:
            Vector3[] vs = srcMesh.vertices;
            Vector3 vMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 vMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(vs[i]);
                vMin = Vector3.Min(vMin, p);
                vMax = Vector3.Max(vMax, p);
            }
            Vector3 d = vMax - vMin;
            float m = Mathf.Max(d.x, Mathf.Max(d.y, d.z));
            if (m > 0.2f) rigScale = m;
        }

        Material matToUse = pbrMat != null ? pbrMat : srcMr.sharedMaterial;
        srcMr.enabled = false;

        GameObject rigRoot = new GameObject("ArticulatedTurretRig");
        rigRoot.transform.SetParent(transform, false);
        rigRoot.transform.localPosition = Vector3.zero;
        rigRoot.transform.localRotation = Quaternion.identity;
        rigRoot.transform.localScale = Vector3.one;

        // 1. Qimirlamaydigan pastki zanjirli baza + burilish halqasi:
        CreateArticulatedMeshPart("TurretBaseVisual", rigRoot.transform, cachedSplitBaseMesh, matToUse, Vector3.zero, rigScale);

        // 2. 360° gorizontal buriladigan ustki minora (Yaw):
        GameObject yawObj = new GameObject("TurretYawPivot");
        yawObj.transform.SetParent(rigRoot.transform, false);
        yawObj.transform.localPosition = cachedSwivelPivotUnit * rigScale;
        yawObj.transform.localRotation = Quaternion.identity;
        turretYawPivot = yawObj.transform;
        CreateArticulatedMeshPart("TurretYawVisual", turretYawPivot, cachedSplitYawMesh, matToUse, Vector3.zero, rigScale);

        // 3. Tepaga/pastga ko'tariladigan asosiy jangovar minora va stvollar (Pitch):
        GameObject pitchObj = new GameObject("TurretPitchPivot");
        pitchObj.transform.SetParent(turretYawPivot, false);
        pitchObj.transform.localPosition = (cachedTrunnionPivotUnit - cachedSwivelPivotUnit) * rigScale;
        pitchObj.transform.localRotation = Quaternion.identity;
        turretPitchPivot = pitchObj.transform;
        CreateArticulatedMeshPart("TurretPitchVisual", turretPitchPivot, cachedSplitPitchMesh, matToUse, Vector3.zero, rigScale);

        // 4. Navbatma-navbat orqaga tepuvchi 2 ta alohida pushka stvoli + aniq uchidagi muzzellar:
        GameObject recA = new GameObject("BarrelARecoilPivot");
        recA.transform.SetParent(turretPitchPivot, false);
        recA.transform.localPosition = Vector3.zero;
        recA.transform.localRotation = Quaternion.identity;
        barrelARecoilPivot = recA.transform;
        CreateArticulatedMeshPart("TurretBarrelAVisual", barrelARecoilPivot, cachedSplitBarrelAMesh, matToUse, Vector3.zero, rigScale);

        GameObject recB = new GameObject("BarrelBRecoilPivot");
        recB.transform.SetParent(turretPitchPivot, false);
        recB.transform.localPosition = Vector3.zero;
        recB.transform.localRotation = Quaternion.identity;
        barrelBRecoilPivot = recB.transform;
        CreateArticulatedMeshPart("TurretBarrelBVisual", barrelBRecoilPivot, cachedSplitBarrelBMesh, matToUse, Vector3.zero, rigScale);

        GameObject muzA = new GameObject("LeftMuzzle");
        muzA.transform.SetParent(barrelARecoilPivot, false);
        muzA.transform.localPosition = (cachedMuzzleAUnit - cachedTrunnionPivotUnit) * rigScale;
        muzA.transform.localRotation = Quaternion.identity;
        leftMuzzle = muzA.transform;

        GameObject muzB = new GameObject("RightMuzzle");
        muzB.transform.SetParent(barrelBRecoilPivot, false);
        muzB.transform.localPosition = (cachedMuzzleBUnit - cachedTrunnionPivotUnit) * rigScale;
        muzB.transform.localRotation = Quaternion.identity;
        rightMuzzle = muzB.transform;

        GameObject sens = new GameObject("SensorOrigin");
        sens.transform.SetParent(turretPitchPivot, false);
        sens.transform.localPosition = (cachedSensorUnit - cachedTrunnionPivotUnit) * rigScale;
        sens.transform.localRotation = Quaternion.identity;
        sensorOrigin = sens.transform;

        return true;
    }

    private static void CreateArticulatedMeshPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, float scale)
    {
        if (mesh == null || mesh.vertexCount == 0) return;
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * scale;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    private static int FindRoot(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }
        return x;
    }

    private static void UnionSet(int[] parent, int a, int b)
    {
        int ra = FindRoot(parent, a);
        int rb = FindRoot(parent, b);
        if (ra != rb) parent[ra] = rb;
    }

    private static bool BuildCachedArticulatedTurretMeshes(Mesh srcMesh, Matrix4x4 toRoot, out float measuredMaxDim)
    {
        measuredMaxDim = 1f;
        Vector3[] srcVerts = srcMesh.vertices;
        int[] srcTris = srcMesh.triangles;
        if (srcVerts == null || srcVerts.Length < 24 || srcTris == null || srcTris.Length < 12) return false;

        Vector3[] srcNorms = srcMesh.normals;
        Vector2[] srcUvs = srcMesh.uv;
        bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
        bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

        int vCount = srcVerts.Length;
        Vector3[] vRoot = new Vector3[vCount];
        Vector3[] nRoot = new Vector3[vCount];
        Vector3 minV = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 maxV = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int i = 0; i < vCount; i++)
        {
            Vector3 p = toRoot.MultiplyPoint3x4(srcVerts[i]);
            vRoot[i] = p;
            nRoot[i] = hasNorms ? toRoot.MultiplyVector(srcNorms[i]).normalized : Vector3.up;
            minV = Vector3.Min(minV, p);
            maxV = Vector3.Max(maxV, p);
        }

        Vector3 size = maxV - minV;
        float totalH = Mathf.Max(0.05f, size.y);
        float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        if (maxDim < 0.05f) return false;
        measuredMaxDim = maxDim;

        // 1. Stvollar aynan qaysi gorizontal yo'nalishga (+X, -X, +Z, -Z) qarab turganini avtomatik aniqlash:
        Vector3 midXZ = new Vector3(0.5f * (minV.x + maxV.x), 0f, 0.5f * (minV.z + maxV.z));
        Vector3 farthestUpper = midXZ;
        float bestHorizSq = -1f;
        for (int i = 0; i < vCount; i++)
        {
            if (vRoot[i].y < minV.y + totalH * 0.52f) continue;
            float dx = vRoot[i].x - midXZ.x;
            float dz = vRoot[i].z - midXZ.z;
            float hSq = dx * dx + dz * dz;
            if (hSq > bestHorizSq)
            {
                bestHorizSq = hSq;
                farthestUpper = vRoot[i];
            }
        }

        float fdx = farthestUpper.x - midXZ.x;
        float fdz = farthestUpper.z - midXZ.z;
        Quaternion alignRot;
        if (Mathf.Abs(fdx) >= Mathf.Abs(fdz))
        {
            alignRot = fdx >= 0f ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.Euler(0f, 90f, 0f);
        }
        else
        {
            alignRot = fdz >= 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        }

        // 2. Barcha vertexlarni +Z oldinga qaratib, pastki bazani (x=0, y=0, z=0) va maxDim=1 ga normallash:
        Vector3[] vAlign = new Vector3[vCount];
        Vector3[] nAlign = new Vector3[vCount];
        float aMinY = float.MaxValue;
        float aMaxY = float.MinValue;
        for (int i = 0; i < vCount; i++)
        {
            Vector3 p = alignRot * (vRoot[i] - midXZ);
            vAlign[i] = p;
            nAlign[i] = (alignRot * nRoot[i]).normalized;
            if (p.y < aMinY) aMinY = p.y;
            if (p.y > aMaxY) aMaxY = p.y;
        }
        float aH = Mathf.Max(0.05f, aMaxY - aMinY);

        // Pastki burilish halqasining aniq markazini (swivel center) topish:
        float baseMinX = float.MaxValue, baseMaxX = float.MinValue;
        float baseMinZ = float.MaxValue, baseMaxZ = float.MinValue;
        bool hasBaseVerts = false;
        for (int i = 0; i < vCount; i++)
        {
            float ty = (vAlign[i].y - aMinY) / aH;
            if (ty >= 0.30f && ty <= 0.42f)
            {
                Vector3 p = vAlign[i];
                if (p.x < baseMinX) baseMinX = p.x;
                if (p.x > baseMaxX) baseMaxX = p.x;
                if (p.z < baseMinZ) baseMinZ = p.z;
                if (p.z > baseMaxZ) baseMaxZ = p.z;
                hasBaseVerts = true;
            }
        }
        float swivelOffX = hasBaseVerts ? 0.5f * (baseMinX + baseMaxX) : 0f;
        float swivelOffZ = hasBaseVerts ? 0.5f * (baseMinZ + baseMaxZ) : 0f;

        float invScale = 1f / maxDim;
        Vector3[] vUnit = new Vector3[vCount];
        float unitH = aH * invScale;
        float globalMaxZ = float.MinValue;
        float globalMinZ = float.MaxValue;
        for (int i = 0; i < vCount; i++)
        {
            Vector3 p = new Vector3(
                (vAlign[i].x - swivelOffX) * invScale,
                (vAlign[i].y - aMinY) * invScale,
                (vAlign[i].z - swivelOffZ) * invScale);
            vUnit[i] = p;
            if (p.z > globalMaxZ) globalMaxZ = p.z;
            if (p.z < globalMinZ) globalMinZ = p.z;
        }

        // 3. Ikki stvol uchidagi vertexlardan aniq o'q chiqish nuqtalarini (Muzzle A / Muzzle B) hisoblash:
        float zSpan = Mathf.Max(0.05f, globalMaxZ - globalMinZ);
        float tipThresholdZ = globalMaxZ - zSpan * 0.035f;
        float tipMinX = float.MaxValue, tipMaxX = float.MinValue;
        float tipMinY = float.MaxValue, tipMaxY = float.MinValue;
        List<int> tipVerts = new List<int>(256);
        for (int i = 0; i < vCount; i++)
        {
            if (vUnit[i].z >= tipThresholdZ)
            {
                tipVerts.Add(i);
                if (vUnit[i].x < tipMinX) tipMinX = vUnit[i].x;
                if (vUnit[i].x > tipMaxX) tipMaxX = vUnit[i].x;
                if (vUnit[i].y < tipMinY) tipMinY = vUnit[i].y;
                if (vUnit[i].y > tipMaxY) tipMaxY = vUnit[i].y;
            }
        }

        bool stackedBarrels = (tipMaxY - tipMinY) >= (tipMaxX - tipMinX);
        float midTipY = 0.5f * (tipMinY + tipMaxY);
        float midTipX = 0.5f * (tipMinX + tipMaxX);

        Vector3 sumA = Vector3.zero, sumB = Vector3.zero;
        int cntA = 0, cntB = 0;
        for (int i = 0; i < tipVerts.Count; i++)
        {
            Vector3 p = vUnit[tipVerts[i]];
            bool isA = stackedBarrels ? (p.y >= midTipY) : (p.x < midTipX);
            if (isA) { sumA += p; cntA++; }
            else { sumB += p; cntB++; }
        }
        Vector3 muzA = cntA > 0 ? (sumA / cntA) : new Vector3(-0.12f, 0.78f * unitH, globalMaxZ);
        Vector3 muzB = cntB > 0 ? (sumB / cntB) : new Vector3(0.12f, 0.70f * unitH, globalMaxZ);
        muzA.z = globalMaxZ + 0.012f;
        muzB.z = globalMaxZ + 0.012f;

        cachedSwivelPivotUnit = new Vector3(0f, 0.375f * unitH, 0f);
        cachedTrunnionPivotUnit = new Vector3(0f, 0.751f * unitH, 0f);
        cachedMuzzleAUnit = muzA;
        cachedMuzzleBUnit = muzB;
        Vector3 barrelMid = (muzA + muzB) * 0.5f;
        cachedSensorUnit = new Vector3(barrelMid.x * 0.35f, barrelMid.y, Mathf.Min(globalMaxZ * 0.36f, 0.24f));

        // 4. Bog'langan 3D bo'laklar (Spatial Union-Find) orqali 5 ta toza mexanik qismga ajratish:
        int[] uf = new int[vCount];
        for (int i = 0; i < vCount; i++) uf[i] = i;

        Dictionary<Vector3Int, int> cellOwner = new Dictionary<Vector3Int, int>(vCount);
        const float quant = 220f;
        for (int i = 0; i < vCount; i++)
        {
            Vector3 p = vUnit[i];
            Vector3Int key = new Vector3Int(
                Mathf.RoundToInt(p.x * quant),
                Mathf.RoundToInt(p.y * quant),
                Mathf.RoundToInt(p.z * quant));
            if (cellOwner.TryGetValue(key, out int existing))
            {
                UnionSet(uf, i, existing);
            }
            else
            {
                cellOwner[key] = i;
            }
        }
        for (int t = 0; t + 2 < srcTris.Length; t += 3)
        {
            UnionSet(uf, srcTris[t], srcTris[t + 1]);
            UnionSet(uf, srcTris[t + 1], srcTris[t + 2]);
        }

        // Har bir bog'langan orolning (island) chegaralarini hisoblash:
        Dictionary<int, float> islMinY = new Dictionary<int, float>(128);
        Dictionary<int, float> islMaxY = new Dictionary<int, float>(128);
        Dictionary<int, float> islSumY = new Dictionary<int, float>(128);
        Dictionary<int, float> islMinZ = new Dictionary<int, float>(128);
        Dictionary<int, float> islMaxZ = new Dictionary<int, float>(128);
        Dictionary<int, float> islSumX = new Dictionary<int, float>(128);
        Dictionary<int, int> islCnt = new Dictionary<int, int>(128);

        for (int i = 0; i < vCount; i++)
        {
            int r = FindRoot(uf, i);
            Vector3 p = vUnit[i];
            if (!islCnt.ContainsKey(r))
            {
                islMinY[r] = p.y; islMaxY[r] = p.y; islSumY[r] = p.y;
                islMinZ[r] = p.z; islMaxZ[r] = p.z; islSumX[r] = p.x;
                islCnt[r] = 1;
            }
            else
            {
                if (p.y < islMinY[r]) islMinY[r] = p.y;
                if (p.y > islMaxY[r]) islMaxY[r] = p.y;
                islSumY[r] += p.y;
                if (p.z < islMinZ[r]) islMinZ[r] = p.z;
                if (p.z > islMaxZ[r]) islMaxZ[r] = p.z;
                islSumX[r] += p.x;
                islCnt[r]++;
            }
        }

        // Har bir orolni 5 qismdan biriga ajratish: 0=Base, 1=Yaw, 2=Pitch, 3=BarrelA, 4=BarrelB
        Dictionary<int, int> islPart = new Dictionary<int, int>(islCnt.Count);
        foreach (KeyValuePair<int, int> kv in islCnt)
        {
            int r = kv.Key;
            float cnt = kv.Value;
            float tMinY = islMinY[r] / unitH;
            float tMaxY = islMaxY[r] / unitH;
            float tAvgY = (islSumY[r] / cnt) / unitH;
            float minZ = islMinZ[r];
            float maxZ = islMaxZ[r];
            float avgY = islSumY[r] / cnt;
            float avgX = islSumX[r] / cnt;

            if (tMaxY <= 0.39f)
            {
                islPart[r] = 0; // Pastki zanjirli baza + burilish halqasi
            }
            else if (minZ >= globalMaxZ * 0.46f)
            {
                bool isA = stackedBarrels ? (avgY >= midTipY) : (avgX < midTipX);
                islPart[r] = isA ? 3 : 4; // Orqaga tepuvchi 1- va 2-stvollar
            }
            else if (tMinY >= 0.56f || maxZ > globalMaxZ * 0.36f || tAvgY >= 0.62f)
            {
                islPart[r] = 2; // Yuqori-pastga ko'tariluvchi qurol minorasi
            }
            else
            {
                islPart[r] = 1; // 360° buriluvchi tayanch stoli
            }
        }

        List<int>[] partTris = new List<int>[5];
        for (int p = 0; p < 5; p++) partTris[p] = new List<int>(srcTris.Length / 4);
        for (int t = 0; t + 2 < srcTris.Length; t += 3)
        {
            int r = FindRoot(uf, srcTris[t]);
            int part = islPart.TryGetValue(r, out int pv) ? pv : 2;
            partTris[part].Add(srcTris[t]);
            partTris[part].Add(srcTris[t + 1]);
            partTris[part].Add(srcTris[t + 2]);
        }

        cachedSplitBaseMesh = BuildSubMesh("DarwinTurret_Base", vUnit, nAlign, hasUvs ? srcUvs : null, partTris[0], Vector3.zero);
        cachedSplitYawMesh = BuildSubMesh("DarwinTurret_Yaw", vUnit, nAlign, hasUvs ? srcUvs : null, partTris[1], cachedSwivelPivotUnit);
        cachedSplitPitchMesh = BuildSubMesh("DarwinTurret_Pitch", vUnit, nAlign, hasUvs ? srcUvs : null, partTris[2], cachedTrunnionPivotUnit);
        cachedSplitBarrelAMesh = BuildSubMesh("DarwinTurret_BarrelA", vUnit, nAlign, hasUvs ? srcUvs : null, partTris[3], cachedTrunnionPivotUnit);
        cachedSplitBarrelBMesh = BuildSubMesh("DarwinTurret_BarrelB", vUnit, nAlign, hasUvs ? srcUvs : null, partTris[4], cachedTrunnionPivotUnit);
        cachedSplitReady = true;
        return true;
    }

    private static Mesh BuildSubMesh(string meshName, Vector3[] allVerts, Vector3[] allNorms, Vector2[] allUvs, List<int> triList, Vector3 pivotOffset)
    {
        if (triList == null || triList.Count < 3) return null;
        Dictionary<int, int> remap = new Dictionary<int, int>(triList.Count / 2);
        List<Vector3> verts = new List<Vector3>(triList.Count / 2);
        List<Vector3> norms = new List<Vector3>(triList.Count / 2);
        List<Vector2> uvs = allUvs != null ? new List<Vector2>(triList.Count / 2) : null;
        int[] tris = new int[triList.Count];

        for (int i = 0; i < triList.Count; i++)
        {
            int oldIdx = triList[i];
            if (!remap.TryGetValue(oldIdx, out int newIdx))
            {
                newIdx = verts.Count;
                remap[oldIdx] = newIdx;
                verts.Add(allVerts[oldIdx] - pivotOffset);
                norms.Add(allNorms[oldIdx]);
                if (uvs != null) uvs.Add(allUvs[oldIdx]);
            }
            tris[i] = newIdx;
        }

        Mesh m = new Mesh { name = meshName };
        if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetNormals(norms);
        if (uvs != null) m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private void AimTurretSmooth(bool tracking, Vector3 aimTargetWorld, float dt, float maxYawSpeed, float scanAmp, float scanFreq)
    {
        float desiredYaw;
        float desiredPitch = 0f;

        if (tracking)
        {
            Vector3 pivotPos = turretPitchPivot != null ? turretPitchPivot.position : (transform.position + Vector3.up * 1.15f);
            Vector3 toTarget = aimTargetWorld - pivotPos;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            float horizDist = flat.magnitude;
            if (horizDist > 0.1f)
            {
                desiredYaw = Quaternion.LookRotation(flat / horizDist, Vector3.up).eulerAngles.y;
                // Ikki stvolning yon ofsetini (parallax) yaqin masofada aniq kompensatsiya qilish:
                if (usingArticulatedRig && leftMuzzle != null && rightMuzzle != null && turretPitchPivot != null && horizDist > 1.2f)
                {
                    float localBarrelX = 0.5f * (leftMuzzle.localPosition.x + rightMuzzle.localPosition.x);
                    if (Mathf.Abs(localBarrelX) > 0.02f)
                    {
                        float sinComp = Mathf.Clamp(localBarrelX / horizDist, -0.35f, 0.35f);
                        desiredYaw -= Mathf.Asin(sinComp) * Mathf.Rad2Deg;
                    }
                }
                if (yawArcLimit < 179f)
                {
                    desiredYaw = baseYawDeg + Mathf.Clamp(Mathf.DeltaAngle(baseYawDeg, desiredYaw), -yawArcLimit, yawArcLimit);
                }
                desiredPitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, horizDist) * Mathf.Rad2Deg, -62f, 22f);
            }
            else
            {
                desiredYaw = currentYawDeg;
            }
        }
        else
        {
            desiredYaw = baseYawDeg + Mathf.Sin(Time.time * scanFreq + scanPhase) * scanAmp;
            desiredPitch = 0f;
        }

        float smoothTime = tracking ? 0.14f : 0.34f;
        float speedCap = tracking ? maxYawSpeed : (maxYawSpeed * 0.42f);
        currentYawDeg = Mathf.SmoothDampAngle(currentYawDeg, desiredYaw, ref currentYawVel, smoothTime, speedCap, dt);
        currentPitchDeg = Mathf.SmoothDampAngle(currentPitchDeg, desiredPitch, ref currentPitchVel, tracking ? 0.12f : 0.32f, tracking ? 115f : 42f, dt);

        if (usingArticulatedRig && turretYawPivot != null)
        {
            // Zanjirli baza yerda qimirlamaydi — faqat ustki minora va stvollar haqiqiydek buriladi!
            transform.rotation = Quaternion.Euler(0f, baseYawDeg, 0f);
            turretYawPivot.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(baseYawDeg, currentYawDeg), 0f);
            if (turretPitchPivot != null)
            {
                turretPitchPivot.localRotation = Quaternion.Euler(currentPitchDeg, 0f, 0f);
            }
        }
        else
        {
            transform.rotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        }
    }

    private void UpdateBarrelRecoil(float dt)
    {
        if (!usingArticulatedRig) return;
        if (barrelARecoil > 0f)
        {
            barrelARecoil = Mathf.MoveTowards(barrelARecoil, 0f, dt * 0.72f);
            if (barrelARecoilPivot != null) barrelARecoilPivot.localPosition = new Vector3(0f, 0f, -barrelARecoil);
        }
        if (barrelBRecoil > 0f)
        {
            barrelBRecoil = Mathf.MoveTowards(barrelBRecoil, 0f, dt * 0.72f);
            if (barrelBRecoilPivot != null) barrelBRecoilPivot.localPosition = new Vector3(0f, 0f, -barrelBRecoil);
        }
    }

    private bool IsAimAligned(Vector3 aimTargetWorld, float minDot = 0.92f)
    {
        Vector3 origin = sensorOrigin != null ? sensorOrigin.position : (transform.position + Vector3.up * 1.1f);
        Vector3 toTarget = aimTargetWorld - origin;
        if (toTarget.sqrMagnitude < 0.04f) return true;
        if (usingArticulatedRig && turretPitchPivot != null)
        {
            return Vector3.Dot(turretPitchPivot.forward, toTarget.normalized) >= minDot;
        }
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f) return true;
        return Vector3.Dot(transform.forward, toTarget.normalized) >= minDot;
    }

    private Vector3 ComputeBarrelAlignedShotDir(Transform activeMuzzle, Vector3 aimTargetWorld, float maxSpreadDeg)
    {
        Vector3 muzzlePos = activeMuzzle.position;
        Vector3 barrelFwd = activeMuzzle.forward;
        Vector3 toAim = aimTargetWorld - muzzlePos;
        Vector3 desiredDir = toAim.sqrMagnitude > 0.04f ? toAim.normalized : barrelFwd;
        // O'q har doim aynan stvol ichidan to'g'ri uchib chiqishi uchun burchakni stvol o'qiga moslaymiz:
        if (usingArticulatedRig)
        {
            desiredDir = Vector3.RotateTowards(barrelFwd, desiredDir, 4.5f * Mathf.Deg2Rad, 0f);
        }
        Quaternion spread = Quaternion.Euler(Random.Range(-maxSpreadDeg, maxSpreadDeg), Random.Range(-maxSpreadDeg, maxSpreadDeg), 0f);
        return (spread * desiredDir).normalized;
    }

    private Transform CreateMountPoint(string pointName, Vector3 localPos)
    {
        GameObject go = new GameObject(pointName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }

    void Update()
    {
        if (IsDestroyed || zoneStreamingCulled) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdateBarrelRecoil(dt);

        if (muzzleLightTimer > 0f)
        {
            muzzleLightTimer -= dt;
            if (muzzleLightTimer <= 0f && muzzleLight != null)
            {
                muzzleLight.enabled = false;
            }
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen))
        {
            burstShotsLeft = 0;
            if (laserLine != null && laserLine.enabled) laserLine.enabled = false;
            return;
        }

        if (laserLine != null && !laserLine.enabled) laserLine.enabled = true;

        if (IsAllied)
        {
            UpdateAlliedTurret(dt);
            return;
        }

        // 1. Vertolyot havoda bo'lsa — Havo-Mudofaa (SAM) raketa ta'qibi rejimi:
        FlyableHelicopterController activeHeli = FlyableHelicopterController.ActiveFlyingInstance;
        if (HasAntiAirMissiles && activeHeli != null && activeHeli.IsFlying && !activeHeli.IsDestroyedOrCrashing)
        {
            if (UpdateAntiAirMissileEngagement(activeHeli, dt))
            {
                return;
            }
        }
        else
        {
            aaLockTimer = Mathf.Max(0f, aaLockTimer - dt * 2f);
            aaSalvoRemaining = 0;
        }

        bool inZone = false;
        float horizDist = float.MaxValue;
        Vector3 flatToPlayer = transform.forward;
        bool targetingLowHeli = activeHeli != null && activeHeli.IsFlying && !activeHeli.IsDestroyedOrCrashing;

        if (targetingLowHeli)
        {
            Vector3 hPos = activeHeli.GetCenterWorldPos();
            float dy = Mathf.Abs(hPos.y - transform.position.y);
            Vector3 flatDelta = hPos - transform.position;
            flatDelta.y = 0f;
            float sqDist = flatDelta.sqrMagnitude;
            if (dy < 30f && sqDist <= 68f * 68f && sqDist > 0.04f)
            {
                inZone = true;
                horizDist = Mathf.Sqrt(sqDist);
                flatToPlayer = flatDelta / horizDist;
            }
        }
        else if (playerTarget != null)
        {
            Vector3 pPos = playerTarget.position;
            float dy = Mathf.Abs(pPos.y - transform.position.y);
            Vector3 flatDelta = pPos - transform.position;
            flatDelta.y = 0f;
            float sqDist = flatDelta.sqrMagnitude;
            if (dy < 5.5f && pPos.z <= maxEngageZ && sqDist <= 52f * 52f && sqDist > 0.04f)
            {
                inZone = true;
                horizDist = Mathf.Sqrt(sqDist);
                flatToPlayer = flatDelta / horizDist;
            }
        }

        if (suppressMemoryTimer > 0f)
        {
            suppressMemoryTimer = Mathf.Max(0f, suppressMemoryTimer - dt);
        }

        if (inZone)
        {
            if (Time.time >= losNextCheckTime)
            {
                losNextCheckTime = Time.time + 0.14f;
                hasLos = targetingLowHeli ? CheckAirLineOfSight(activeHeli) : CheckLineOfSight();
                if (hasLos)
                {
                    suppressMemoryTimer = 0.9f;
                    lastSeenPlayerPos = targetingLowHeli
                        ? activeHeli.GetCenterWorldPos()
                        : (playerTarget != null ? playerTarget.position + Vector3.up * 1.25f : lastSeenPlayerPos);
                }
            }
        }
        else
        {
            hasLos = false;
            suppressMemoryTimer = 0f;
            burstShotsLeft = 0;
        }

        bool tracking = inZone && (hasLos || suppressMemoryTimer > 0f);
        Vector3 aimTargetWorld = hasLos
            ? (targetingLowHeli ? activeHeli.GetCenterWorldPos() : (playerTarget != null ? playerTarget.position + Vector3.up * 1.28f : lastSeenPlayerPos))
            : lastSeenPlayerPos;

        AimTurretSmooth(tracking, aimTargetWorld, dt, 155f, 34f, 0.72f);

        bool aligned = tracking && IsAimAligned(aimTargetWorld, 0.92f);

        if (burstCooldown > 0f)
        {
            burstCooldown = Mathf.Max(0f, burstCooldown - dt);
        }

        if (tracking && aligned)
        {
            if (burstShotsLeft <= 0 && burstCooldown <= 0f)
            {
                burstShotsLeft = Random.Range(5, 9);
                burstCooldown = Random.Range(0.55f, 1.05f);
                shotTimer = 0f;
            }
        }
        else if (!tracking)
        {
            burstShotsLeft = 0;
        }

        bool firingThisFrame = false;
        if (burstShotsLeft > 0 && tracking)
        {
            shotTimer -= dt;
            if (shotTimer <= 0f)
            {
                shotTimer = 0.095f;
                burstShotsLeft--;
                FireSingleRound(aimTargetWorld);
                firingThisFrame = true;
            }
        }

        UpdateLaserSight(tracking && aligned, aimTargetWorld, firingThisFrame || burstShotsLeft > 0);
    }

    private bool UpdateAntiAirMissileEngagement(FlyableHelicopterController heli, float dt)
    {
        if (heli == null) return false;
        Vector3 heliCenter = heli.GetCenterWorldPos();
        Vector3 delta = heliCenter - transform.position;
        float distSq = delta.sqrMagnitude;
        if (distSq > aaMaxRange * aaMaxRange || distSq < 4f)
        {
            aaLockTimer = Mathf.Max(0f, aaLockTimer - dt * 1.5f);
            aaSalvoRemaining = 0;
            return false;
        }

        if (aaMissileCooldown > 0f) aaMissileCooldown = Mathf.Max(0f, aaMissileCooldown - dt);

        if (Time.time >= losNextCheckTime)
        {
            losNextCheckTime = Time.time + 0.20f;
            hasLos = CheckAirLineOfSight(heli);
            if (hasLos)
            {
                suppressMemoryTimer = 1.2f;
                lastSeenPlayerPos = heliCenter;
            }
        }

        if (suppressMemoryTimer > 0f) suppressMemoryTimer = Mathf.Max(0f, suppressMemoryTimer - dt);
        bool tracking = hasLos || suppressMemoryTimer > 0f;

        if (!tracking)
        {
            aaLockTimer = Mathf.Max(0f, aaLockTimer - dt * 1.8f);
            aaSalvoRemaining = 0;
            AimTurretSmooth(false, heliCenter, dt, 165f, 42f, 0.85f);
            UpdateLaserSight(false, heliCenter, false);
            return true;
        }

        AimTurretSmooth(true, heliCenter, dt, 185f, 42f, 0.85f);
        bool aligned = IsAimAligned(heliCenter, 0.86f);

        if (aaBeaconLight != null)
        {
            aaBeaconLight.intensity = aligned ? (3.2f + Mathf.PingPong(Time.time * 18f, 3.6f)) : 2.2f;
        }

        if (aligned && hasLos)
        {
            aaLockTimer += dt;
            if (aaLockTimer >= 0.35f)
            {
                heli.NotifyRadarLockWarning(transform.position);
            }
            if (aaSalvoRemaining <= 0 && aaMissileCooldown <= 0f && aaLockTimer >= 1.15f)
            {
                aaSalvoRemaining = aaSalvoSize;
                aaSalvoShotTimer = 0f;
                aaMissileCooldown = aaMissileInterval * Random.Range(0.90f, 1.15f);
                aaLockTimer = 0.25f;
            }
        }
        else
        {
            aaLockTimer = Mathf.Max(0f, aaLockTimer - dt * 1.4f);
        }

        bool firedMissile = false;
        if (aaSalvoRemaining > 0 && aligned)
        {
            aaSalvoShotTimer -= dt;
            if (aaSalvoShotTimer <= 0f)
            {
                aaSalvoShotTimer = 0.55f;
                aaSalvoRemaining--;
                LaunchHomingSamMissile(heli, heliCenter);
                firedMissile = true;
            }
        }

        // Vertolyot juda yaqin (<= 55m) kelib qolsa pulemyot bilan ham qo'shimcha o't ochadi:
        if (distSq <= 55f * 55f && aligned && hasLos)
        {
            if (burstCooldown > 0f) burstCooldown = Mathf.Max(0f, burstCooldown - dt);
            if (burstShotsLeft <= 0 && burstCooldown <= 0f)
            {
                burstShotsLeft = 5;
                burstCooldown = 0.72f;
                shotTimer = 0f;
            }
            if (burstShotsLeft > 0)
            {
                shotTimer -= dt;
                if (shotTimer <= 0f)
                {
                    shotTimer = 0.10f;
                    burstShotsLeft--;
                    FireSingleRound(heliCenter);
                }
            }
        }
        else
        {
            burstShotsLeft = 0;
        }

        UpdateLaserSight(aligned && hasLos, heliCenter, firedMissile || aaLockTimer >= 0.45f || aaSalvoRemaining > 0, aaMaxRange);
        return true;
    }

    private void LaunchHomingSamMissile(FlyableHelicopterController heli, Vector3 heliCenter)
    {
        aaPodToggle = 1 - aaPodToggle;
        Transform launchPoint = (aaPodToggle == 0 ? leftMissileMuzzle : rightMissileMuzzle) ?? sensorOrigin ?? transform;
        Vector3 spawnPos = launchPoint.position;

        Vector3 toHeli = (heliCenter - spawnPos).normalized;
        // Raketa uchishda osmonga chiroyli yoy bilan chiqib, so'ng tezlikda vertolyotni quvadi:
        Vector3 launchDir = (toHeli * 0.72f + Vector3.up * 0.48f).normalized;
        float topSpd = Random.Range(64f, 74f);
        float turnRate = Random.Range(122f, 138f);

        HomingSamMissile.Spawn(
            spawnPos,
            launchDir,
            heli,
            transform,
            TurretName,
            aaMissileDamage,
            topSpd,
            turnRate);

        TacticalVfxBank.SpawnMuzzleFlash(launchPoint, Vector3.zero, Quaternion.identity, 0.85f, fpsView: false);
        if (muzzleLight != null)
        {
            muzzleLight.transform.position = spawnPos;
            muzzleLight.enabled = true;
            muzzleLightTimer = 0.10f;
        }
    }

    private bool CheckAirLineOfSight(FlyableHelicopterController heli)
    {
        if (heli == null || sensorOrigin == null) return false;
        Vector3 origin = sensorOrigin.position + Vector3.up * 0.35f;
        Vector3 targetPos = heli.GetCenterWorldPos();
        Vector3 toTarget = targetPos - origin;
        float dist = toTarget.magnitude;
        if (dist <= 0.5f) return true;

        Vector3 dir = toTarget / dist;
        if (ProbeRay(origin, dir, dist + 0.5f, ignoreCharacterHitboxes: true, out RaycastHit hit))
        {
            if (hit.transform == heli.transform || hit.transform.IsChildOf(heli.transform)) return true;
            if (playerTarget != null && (hit.transform == playerTarget || hit.transform.IsChildOf(playerTarget))) return true;
            return false;
        }
        return true;
    }

    private bool CheckLineOfSight()
    {
        if (playerTarget == null || sensorOrigin == null) return false;

        Vector3 origin = sensorOrigin.position;
        Vector3 targetChest = playerTarget.position + Vector3.up * 1.32f;
        Vector3 toChest = targetChest - origin;
        float dist = toChest.magnitude;
        if (dist <= 0.25f) return true;

        Vector3 dir = toChest / dist;
        if (ProbeRay(origin, dir, dist + 0.15f, ignoreCharacterHitboxes: true, out RaycastHit hit))
        {
            return hit.transform.IsChildOf(playerTarget);
        }
        return true;
    }

    private void UpdateLaserSight(bool lockedAndAligned, Vector3 aimTargetWorld, bool combatGlow, float maxBeamRange = 54f)
    {
        if (laserLine == null || sensorOrigin == null) return;

        Vector3 origin = sensorOrigin.position;
        Vector3 aimDir = lockedAndAligned
            ? (aimTargetWorld - origin).normalized
            : TurretAimForward;

        if (Time.time >= laserProbeNextTime)
        {
            laserProbeNextTime = Time.time + 0.06f;
            float beamMax = lockedAndAligned ? maxBeamRange : 32f;
            if (ProbeRay(origin, aimDir, beamMax, ignoreCharacterHitboxes: false, out RaycastHit hit))
            {
                cachedLaserEnd = hit.point;
            }
            else
            {
                cachedLaserEnd = origin + aimDir * beamMax;
            }
        }

        SetLaserBeamColor(combatGlow);
        laserLine.SetPosition(0, origin);
        laserLine.SetPosition(1, cachedLaserEnd);
    }

    private void SetLaserBeamColor(bool firing)
    {
        if (laserLine == null) return;
        if (firing)
        {
            laserLine.startColor = IsAllied ? new Color(0.18f, 0.96f, 0.55f, 0.92f) : new Color(1.0f, 0.36f, 0.10f, 0.92f);
            laserLine.endColor = IsAllied ? new Color(0.12f, 0.85f, 0.45f, 0.28f) : new Color(1.0f, 0.22f, 0.06f, 0.28f);
        }
        else
        {
            laserLine.startColor = IsAllied ? new Color(0.16f, 0.86f, 1.0f, 0.72f) : new Color(1.0f, 0.12f, 0.10f, 0.72f);
            laserLine.endColor = IsAllied ? new Color(0.10f, 0.65f, 0.95f, 0.16f) : new Color(1.0f, 0.08f, 0.08f, 0.16f);
        }
    }

    private void UpdateAlliedTurret(float dt)
    {
        if (Time.time >= losNextCheckTime)
        {
            losNextCheckTime = Time.time + 0.24f;
            AcquireAlliedTarget();
        }

        bool hasTarget = IsAlliedTargetValid(out Vector3 targetWorld);
        if (hasTarget) alliedAimWorld = targetWorld;
        AimTurretSmooth(hasTarget, alliedAimWorld, dt, 185f, 48f, 0.85f);

        bool aligned = hasTarget && IsAimAligned(alliedAimWorld, 0.92f);

        if (burstCooldown > 0f) burstCooldown = Mathf.Max(0f, burstCooldown - dt);

        if (hasTarget && aligned)
        {
            if (burstShotsLeft <= 0 && burstCooldown <= 0f)
            {
                burstShotsLeft = 5;
                burstCooldown = 0.48f;
                shotTimer = 0f;
            }
        }
        else if (!hasTarget)
        {
            burstShotsLeft = 0;
        }

        bool firingThisFrame = false;
        if (burstShotsLeft > 0 && hasTarget)
        {
            shotTimer -= dt;
            if (shotTimer <= 0f)
            {
                shotTimer = 0.095f;
                burstShotsLeft--;
                FireAlliedRound(alliedAimWorld);
                firingThisFrame = true;
            }
        }

        UpdateLaserSight(hasTarget && aligned, alliedAimWorld, firingThisFrame || burstShotsLeft > 0);
    }

    private void AcquireAlliedTarget()
    {
        alliedTargetBot = null;
        alliedTargetMonster = null;
        alliedTargetDrone = null;
        if (sensorOrigin == null) return;

        Vector3 origin = sensorOrigin.position;
        float bestSq = 36f * 36f;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null)
        {
            for (int i = 0; i < mgr.Bots.Count; i++)
            {
                ArenaBotAgent bot = mgr.Bots[i];
                if (bot == null || bot.IsDead || !bot.IsZoneActive) continue;
                Vector3 chest = bot.transform.position + Vector3.up * 1.15f;
                float sq = (chest - origin).sqrMagnitude;
                if (sq < bestSq && HasAlliedLos(origin, chest, bot.transform))
                {
                    bestSq = sq;
                    alliedTargetBot = bot;
                    alliedTargetMonster = null;
                    alliedTargetDrone = null;
                }
            }
        }

        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead) continue;
            Vector3 chest = m.transform.position + Vector3.up * 1.0f;
            float sq = (chest - origin).sqrMagnitude;
            if (sq < bestSq && HasAlliedLos(origin, chest, m.transform))
            {
                bestSq = sq;
                alliedTargetBot = null;
                alliedTargetMonster = m;
                alliedTargetDrone = null;
            }
        }

        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone d = FlyingCombatDrone.ActiveDrones[i];
            if (d == null || d.IsDestroyed) continue;
            Vector3 chest = d.transform.position;
            float sq = (chest - origin).sqrMagnitude;
            if (sq < bestSq && HasAlliedLos(origin, chest, d.transform))
            {
                bestSq = sq;
                alliedTargetBot = null;
                alliedTargetMonster = null;
                alliedTargetDrone = d;
            }
        }
    }

    private bool HasAlliedLos(Vector3 origin, Vector3 targetPos, Transform expectedRoot)
    {
        Vector3 delta = targetPos - origin;
        float dist = delta.magnitude;
        if (dist < 0.25f) return true;
        if (ProbeRay(origin, delta / dist, dist, ignoreCharacterHitboxes: false, out RaycastHit hit))
        {
            return hit.transform == expectedRoot || hit.transform.IsChildOf(expectedRoot);
        }
        return true;
    }

    private bool IsAlliedTargetValid(out Vector3 targetWorld)
    {
        if (alliedTargetBot != null && !alliedTargetBot.IsDead && alliedTargetBot.IsZoneActive)
        {
            targetWorld = alliedTargetBot.transform.position + Vector3.up * 1.15f;
            return true;
        }
        if (alliedTargetMonster != null && !alliedTargetMonster.IsDead)
        {
            targetWorld = alliedTargetMonster.transform.position + Vector3.up * 1.0f;
            return true;
        }
        if (alliedTargetDrone != null && !alliedTargetDrone.IsDestroyed)
        {
            targetWorld = alliedTargetDrone.transform.position;
            return true;
        }
        targetWorld = transform.position + transform.forward * 6f;
        return false;
    }

    private void FireAlliedRound(Vector3 aimTargetWorld)
    {
        barrelToggle = 1 - barrelToggle;
        Transform activeMuzzle = (barrelToggle == 0 ? leftMuzzle : rightMuzzle) ?? sensorOrigin ?? transform;
        if (usingArticulatedRig)
        {
            if (barrelToggle == 0) barrelARecoil = 0.085f;
            else barrelBRecoil = 0.085f;
        }
        Vector3 muzzlePos = activeMuzzle.position;

        Vector3 shotDir = ComputeBarrelAlignedShotDir(activeMuzzle, aimTargetWorld, 1.2f);
        Vector3 endPoint = muzzlePos + shotDir * 60f;
        Vector3 hitNormal = -shotDir;

        if (alliedTargetBot != null && !alliedTargetBot.IsDead)
        {
            endPoint = alliedTargetBot.transform.position + Vector3.up * 1.15f;
            alliedTargetBot.ApplyDamage(24f, false, endPoint, -shotDir, shotDir, 1.2f);
        }
        else if (alliedTargetMonster != null && !alliedTargetMonster.IsDead)
        {
            endPoint = alliedTargetMonster.transform.position + Vector3.up * 1.0f;
            alliedTargetMonster.ApplyDamage(24f, false, endPoint, -shotDir);
        }
        else if (alliedTargetDrone != null && !alliedTargetDrone.IsDestroyed)
        {
            endPoint = alliedTargetDrone.transform.position;
            alliedTargetDrone.TakeDamage(24f, endPoint, -shotDir);
        }

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzlePos, endPoint, hitNormal, true, false);
        TacticalVfxBank.SpawnMuzzleFlash(activeMuzzle, Vector3.zero, Quaternion.identity, 0.44f, fpsView: false);

        if (muzzleLight != null)
        {
            muzzleLight.transform.position = muzzlePos;
            muzzleLight.enabled = true;
            muzzleLightTimer = 0.04f;
        }

        if (spatialAudio != null)
        {
            AudioClip shotClip = TacticalAudioBank.GetRifleShotClip();
            if (shotClip != null)
            {
                spatialAudio.pitch = Random.Range(0.95f, 1.05f);
                spatialAudio.PlayOneShot(shotClip, 0.72f);
            }
        }
    }

    private void FireSingleRound(Vector3 aimTargetWorld)
    {
        barrelToggle = 1 - barrelToggle;
        Transform activeMuzzle = (barrelToggle == 0 ? leftMuzzle : rightMuzzle) ?? sensorOrigin ?? transform;
        if (usingArticulatedRig)
        {
            if (barrelToggle == 0) barrelARecoil = 0.085f;
            else barrelBRecoil = 0.085f;
        }
        Vector3 muzzlePos = activeMuzzle.position;

        Vector3 shotDir = ComputeBarrelAlignedShotDir(activeMuzzle, aimTargetWorld, 1.8f);

        Vector3 endPoint = muzzlePos + shotDir * 65f;
        Vector3 hitNormal = -shotDir;
        bool hasHit = false;
        bool hitPlayer = false;
        FlyableHelicopterController hitHeli = null;

        if (ProbeRay(muzzlePos, shotDir, 72f, ignoreCharacterHitboxes: true, out RaycastHit bestHit))
        {
            endPoint = bestHit.point;
            hitNormal = bestHit.normal;
            hasHit = true;
            EscapeCarController hitCar = bestHit.collider.GetComponentInParent<EscapeCarController>();
            if (hitCar != null && !hitCar.IsDestroyed)
            {
                hitCar.TakeDamage(11f, endPoint, hitNormal);
                hitPlayer = false;
            }
            else if (playerTarget != null && (bestHit.transform == playerTarget || bestHit.transform.IsChildOf(playerTarget)))
            {
                hitPlayer = true;
            }
            else
            {
                hitHeli = bestHit.collider.GetComponent<FlyableHelicopterController>()
                    ?? bestHit.collider.GetComponentInParent<FlyableHelicopterController>();
            }
        }

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzlePos, endPoint, hitNormal, hasHit, hasHit && !hitPlayer && hitHeli == null);
        TacticalVfxBank.SpawnMuzzleFlash(activeMuzzle, Vector3.zero, Quaternion.identity, 0.48f, fpsView: false);

        if (muzzleLight != null)
        {
            muzzleLight.transform.position = muzzlePos;
            muzzleLight.enabled = true;
            muzzleLightTimer = 0.045f;
        }

        if (spatialAudio != null)
        {
            AudioClip shotClip = TacticalAudioBank.GetRifleShotClip();
            if (shotClip != null)
            {
                spatialAudio.pitch = Random.Range(0.76f, 0.86f);
                spatialAudio.PlayOneShot(shotClip, 0.82f);
            }
        }

        if (hitHeli != null && hitHeli.IsFlying)
        {
            hitHeli.ApplyBulletChipDamage(3.0f, endPoint, TurretName);
        }
        else if (hitPlayer)
        {
            EscapeCarController drivenCar = EscapeCarController.ActiveDrivingInstance;
            if (drivenCar != null && !drivenCar.IsDestroyed)
            {
                drivenCar.TakeDamage(11f, endPoint, hitNormal);
            }
            else
            {
                ArenaMatchManager.Instance?.ApplyLocalDamageFromBot(TurretName, 7f, false, transform.position);
            }
        }
    }

    private bool ProbeRay(Vector3 origin, Vector3 dir, float maxDist, bool ignoreCharacterHitboxes, out RaycastHit closest)
    {
        closest = default;
        int count = Physics.RaycastNonAlloc(origin, dir, RayBuf, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = RayBuf[i];
            Collider col = h.collider;
            if (col == null || col.gameObject.layer == 2) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (ignoreCharacterHitboxes &&
                (col.TryGetComponent<BotHitbox>(out _) || col.TryGetComponent<LabMonsterHitbox>(out _)))
            {
                continue;
            }

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                closest = h;
                found = true;
            }
        }
        return found;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDestroyed || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        bool killed = currentHealth <= 0f;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, killed);
        TacticalVfxBank.SpawnBulletImpact(hitPoint, hitNormal, isMetal: true, scale: 0.72f);

        if (!killed) return;

        IsDestroyed = true;
        if (laserLine != null) laserLine.enabled = false;
        if (muzzleLight != null) muzzleLight.enabled = false;
        if (aaBeaconLight != null) aaBeaconLight.enabled = false;

        Vector3 blastPos = transform.position + Vector3.up * 0.65f;
        TacticalVfxBank.SpawnRocketExplosion(blastPos, 1.85f);
        for (int k = 0; k < 8; k++)
        {
            GameObject shard = GameObject.CreatePrimitive(k % 2 == 0 ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            shard.name = "TurretWreckageShard";
            shard.transform.position = blastPos + Random.insideUnitSphere * 0.45f;
            shard.transform.localScale = new Vector3(Random.Range(0.08f, 0.24f), Random.Range(0.05f, 0.14f), Random.Range(0.12f, 0.34f));
            Destroy(shard.GetComponent<Collider>());
            shard.AddComponent<BlastDebrisChunk>();
        }

        AudioClip explodeClip = TacticalAudioBank.GetRocketExplodeClip();
        if (explodeClip != null)
        {
            AudioSource.PlayClipAtPoint(explodeClip, blastPos, 0.85f);
        }

        if (playerTarget != null)
        {
            float dist = Vector3.Distance(blastPos, playerTarget.position);
            if (dist < 26f)
            {
                PlayerCameraRig.AddCameraShake((1f - dist / 26f) * 0.85f);
            }
        }

        ArenaMatchManager.Instance?.NotifyBotKilled(TurretName, false);
        Destroy(gameObject);
    }
}
