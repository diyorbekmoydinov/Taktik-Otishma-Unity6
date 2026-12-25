using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Katta Ochiq Shahar missiyasida o'q, granata va vertolyot raketalari bilan
/// yo'q qilinadigan Zararlangan Bio-Uya / nishon obyekti.
/// </summary>
public class OpenCityDestructibleTarget : MonoBehaviour, IDamageable
{
    public bool IsDestroyed { get; private set; }
    public float MaxHealth { get; private set; } = 260f;
    public float CurrentHealth { get; private set; } = 260f;

    private Renderer coreRenderer;
    private Light beaconLight;
    private GameObject beamObj;
    private float flashTimer;

    public void InitializeTarget(float maxHp, Renderer coreRend, Light glow, GameObject beam)
    {
        MaxHealth = Mathf.Max(80f, maxHp);
        CurrentHealth = MaxHealth;
        coreRenderer = coreRend;
        beaconLight = glow;
        beamObj = beam;
    }

    void Update()
    {
        if (IsDestroyed) return;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && coreRenderer != null)
            {
                coreRenderer.material.color = new Color(0.95f, 0.24f, 0.08f);
            }
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDestroyed || amount <= 0f) return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        bool destroyedNow = CurrentHealth <= 0f;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, destroyedNow);
        flashTimer = 0.10f;
        if (coreRenderer != null)
        {
            coreRenderer.material.color = Color.white;
        }
        if (destroyedNow)
        {
            IsDestroyed = true;
            if (beamObj != null) beamObj.SetActive(false);
            if (beaconLight != null) beaconLight.enabled = false;

            Vector3 blastPos = transform.position + Vector3.up * 1.1f;
            TacticalVfxBank.SpawnDroneExplosion(blastPos, 1.45f);
            AudioClip explodeClip = TacticalAudioBank.GetRocketExplodeClip();
            if (explodeClip != null)
            {
                AudioSource.PlayClipAtPoint(explodeClip, blastPos, 0.85f);
            }
            Camera cam = Camera.main;
            if (cam != null)
            {
                float d = Vector3.Distance(blastPos, cam.transform.position);
                if (d < 28f) PlayerCameraRig.AddCameraShake((1f - d / 28f) * 0.85f);
            }

            gameObject.SetActive(false);
        }
    }
}

/// <summary>
/// KATTA SHAHAR (Open City 840x840m):
/// - Kunduzgi shaffof fotorealistik shahar atmosferasi, 1-zona osmono'par binolari va to'siqsiz keng shoh ko'chalar
/// - Ko'p sonli ko'cha zombilari, mutantlar, qurolli askar garnizonlari va jangovor dronlar
/// - Erkin [E] kirish-chiqishli Ferrari F40, URAL-4320 yuk mashinalari va qurollangan UH-60M Vertolyot
/// - 7 bosqichli keng shahar kampaniyasi: Maydon -> Aloqa Posti -> Garnizonlar -> Omborlar -> Server -> Bio-Uyalar -> Evakuatsiya!
/// </summary>
public class OpenCityMissionController : MonoBehaviour
{
    public enum CityStage
    {
        ClearPlazaZombies,
        ClearFactoryComplex,
        HackWestRelay,
        DestroyTurretCheckpoints,
        EliminateOutposts,
        InterceptDroneSwarm,
        DestroySupplyDepots,
        SecureIntelServer,
        DefeatCityAlphaBoss,
        HelicopterStrike,
        CityEvacuate,
        Victory
    }

    public bool IsMissionComplete { get; private set; }
    public Vector3 CurrentCheckpointPos { get; private set; } = new Vector3(0f, 0.1f, -118f);
    public float CurrentCheckpointYaw { get; private set; }
    public bool TryGetObjectiveWorldPos(out Vector3 pos)
    {
        if (matchManager != null && matchManager.Mode == MatchMode.OpenCity && !IsMissionComplete)
        {
            pos = ActiveObjectivePos;
            return true;
        }
        pos = Vector3.zero;
        return false;
    }

    public Vector3 ActiveObjectivePos { get; private set; }

    public static readonly Vector3 MetroStationEntrancePos = new Vector3(17.5f, 0.1f, -96f);
    private static readonly Vector3 MetroStationDoorPos = new Vector3(15.6f, 0.1f, -96f);
    private static readonly Vector3 MetroPortalTriggerPos = new Vector3(21.4f, 0.1f, -96f);
    public const string ManualCityBuildingsRootName = "MyCity_Buildings";

    private GameObject manualCityBuildingsRoot;
    private bool usingManualSceneBuildings;

    public bool IsPlayerOperatingVehicle
    {
        get
        {
            for (int i = 0; i < cityCars.Count; i++)
            {
                if (cityCars[i] != null && cityCars[i].IsDriving) return true;
            }
            if (cityHelicopter != null && cityHelicopter.IsFlying) return true;
            return false;
        }
    }

    private ArenaMatchManager matchManager;
    private Transform playerTransform;
    private Camera playerCamera;
    private GameObject cityRoot;

    private readonly List<EscapeCarController> cityCars = new List<EscapeCarController>(8);
    private readonly List<LabMonsterAgent> cityMonsters = new List<LabMonsterAgent>(24);
    private readonly List<LabMonsterAgent> roamingMonsters = new List<LabMonsterAgent>(96);
    private readonly List<ArenaBotAgent> cityBots = new List<ArenaBotAgent>(58);
    private readonly List<ArenaBotAgent> factoryBots = new List<ArenaBotAgent>(8);
    private readonly List<ArenaBotAgent> outpostBots = new List<ArenaBotAgent>(14);
    private readonly List<ArenaBotAgent> bossGuards = new List<ArenaBotAgent>(4);
    private readonly List<FlyingCombatDrone> cityDrones = new List<FlyingCombatDrone>(12);
    private readonly List<AutomatedSentryTurret> cityTurrets = new List<AutomatedSentryTurret>(6);
    private readonly List<AutomatedSentryTurret> citySamTurrets = new List<AutomatedSentryTurret>(6);
    private readonly List<OpenCityDestructibleTarget> factoryTargets = new List<OpenCityDestructibleTarget>(4);
    private readonly List<OpenCityDestructibleTarget> depotTargets = new List<OpenCityDestructibleTarget>(4);
    private readonly List<OpenCityDestructibleTarget> bioTargets = new List<OpenCityDestructibleTarget>(5);
    private LabMonsterAgent cityBossMonster;
    private const int DroneInterceptGoal = 6;
    private readonly List<GameObject> staticBatchCandidates = new List<GameObject>(380);
    private readonly List<Light> fireLights = new List<Light>(8);
    private struct CitySmokePuff { public Transform Tr; public Vector3 Origin; public float Phase; public float Speed; }
    private readonly List<CitySmokePuff> smokePuffs = new List<CitySmokePuff>(18);
    private struct CityDistrictChunk { public GameObject Root; public Vector2 CenterXZ; }
    private readonly List<CityDistrictChunk> districtChunks = new List<CityDistrictChunk>(96);
    private float districtStreamTimer;
    private int lastCityZoneId = -1;
    private float lastCityZoneSoundTime = -30f;
    private int stageSoundVariant;

    private FlyableHelicopterController cityHelicopter;
    private EnemyAttackHelicopter hostileGunshipBoss;
    private C4ExplosiveObjective cityC4Objective;
    private bool cityC4Detonated;
    private bool extractionDefenseActive;
    private bool extractionDefenseComplete;
    private float extractionDefenseTimer;
    private float extractionWaveTimer;
    private GameObject relayTerminalObj;
    private Transform relayDishPivot;
    private Renderer relayScreenRend;
    private Light relayLight;
    private GameObject intelTerminalObj;
    private Transform intelDishPivot;
    private Renderer intelScreenRend;
    private Light intelLight;
    private GameObject extractPortalObj;
    private Light extractLight;
    private Transform metroPortalRingTr;
    private Transform metroBeaconBeamTr;
    private Light metroTunnelLight;
    private bool nearMetroEntrance;
    private bool metroDescentTriggered;
    private float metroDescentTimer;
    private AudioSource ambientAudio;

    private CityStage stage;
    private int initialZombieTargetCount = 18;
    private float relayHackProgress;
    private float intelDownloadProgress;
    private float missionStartTime;
    private float missionElapsedTime;
    private int killsCount;
    private string radioToastText = string.Empty;
    private float radioToastTimer;
    private bool victoryTriggered;

    private static Texture2D solidTex;
    private static Material nightCitySkyboxMat;
    private static GUIStyle objTitleStyle;
    private static GUIStyle objSubStyle;
    private static GUIStyle checklistStyle;
    private static GUIStyle toastStyle;
    private static GUIStyle waypointStyle;
    private static GUIStyle promptStyle;
    private static GUIStyle victoryTitleStyle;
    private static GUIStyle victoryBodyStyle;
    private static GUIStyle btnStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        solidTex = null;
        nightCitySkyboxMat = null;
        objTitleStyle = null;
        objSubStyle = null;
        checklistStyle = null;
        toastStyle = null;
        waypointStyle = null;
        promptStyle = null;
        victoryTitleStyle = null;
        victoryBodyStyle = null;
        btnStyle = null;
    }

    public void StartMission(ArenaMatchManager manager, Transform playerTr, Camera cam, bool fromMetroEscape = false)
    {
        TeardownMission();

        matchManager = manager;
        playerTransform = playerTr;
        playerCamera = cam != null ? cam : Camera.main;

        IsMissionComplete = false;
        victoryTriggered = false;
        nearMetroEntrance = false;
        metroDescentTriggered = false;
        metroDescentTimer = 0f;
        stage = CityStage.ClearPlazaZombies;
        cityC4Objective = null;
        cityC4Detonated = false;
        extractionDefenseActive = false;
        extractionDefenseComplete = false;
        extractionDefenseTimer = 45f;
        extractionWaveTimer = 14f;
        relayHackProgress = 0f;
        intelDownloadProgress = 0f;
        killsCount = 0;
        lastCityZoneId = -1;
        lastCityZoneSoundTime = Time.time;
        stageSoundVariant = 0;
        missionStartTime = Time.time;
        CurrentCheckpointPos = new Vector3(0f, 0.1f, -114f);
        CurrentCheckpointYaw = 0f;

        manualCityBuildingsRoot = FindSceneRootByName(ManualCityBuildingsRootName);
        usingManualSceneBuildings = manualCityBuildingsRoot != null && manualCityBuildingsRoot.transform.childCount > 0;
        if (manualCityBuildingsRoot != null)
        {
            manualCityBuildingsRoot.SetActive(true);
            if (usingManualSceneBuildings) EnsureCollidersOnManualCityObjects(manualCityBuildingsRoot.transform);
        }

        BuildOpenCityWorld();
        Physics.SyncTransforms();
        if (cityRoot != null)
        {
            RuntimeNavMeshSystem.RebuildAsyncForRoot(
                cityRoot.transform,
                new Bounds(new Vector3(0f, 4f, 0f), new Vector3(440f, 24f, 440f)),
                voxelSize: 0.36f,
                extraRoot: usingManualSceneBuildings ? manualCityBuildingsRoot.transform : null);
        }
        ApplyCityAtmosphere(playerCamera);
        SpawnVehicles();
        SpawnCityForces();
        SpawnCityBarrelsAndGunshipBoss();
        TacticalGrenadeSystem.ResetGrenades(4);

        // Avval o'yinchini Shahar yuzasiga (y = 0.1) ko'chiramiz, KEYIN ittifoqchi askarlarni yaratamiz
        // (aks holda metrodan chiqqanda askarlar yer ostida y = -10m da tug'ilib pastga tushib ketardi!):
        if (matchManager != null && matchManager.localMovement != null)
        {
            matchManager.localMovement.TeleportTo(CurrentCheckpointPos, CurrentCheckpointYaw);
        }
        else if (playerTransform != null)
        {
            playerTransform.position = CurrentCheckpointPos;
            playerTransform.rotation = Quaternion.Euler(0f, CurrentCheckpointYaw, 0f);
        }
        Physics.SyncTransforms();
        AlliedSquadMember.SpawnSquadForPlayer(playerTransform, 3);

        if (matchManager != null && matchManager.fpsWeapon != null)
        {
            matchManager.fpsWeapon.ReinitializeLoadout();
            matchManager.fpsWeapon.SuppressViewmodel = false;
            matchManager.fpsWeapon.InputEnabled = true;
        }

        ActiveObjectivePos = new Vector3(0f, 1.5f, 0f);
        string introMsg = "2-BOSQICH: KATTA SHAHAR! O'ng tomondagi Metro Bekatidan (M) istalgan payt yer osti Metrosiga tushishingiz mumkin!";
        ShowRadioToast(introMsg, 6.0f);
    }

    public void TeardownMission()
    {
        if (ambientAudio != null) ambientAudio.Stop();

        for (int i = 0; i < cityCars.Count; i++)
        {
            if (cityCars[i] != null)
            {
                if (cityCars[i].IsDriving) cityCars[i].ExitCar(true);
                Destroy(cityCars[i].gameObject);
            }
        }
        cityCars.Clear();

        if (cityHelicopter != null)
        {
            if (cityHelicopter.IsFlying) cityHelicopter.ExitHelicopter(true);
            Destroy(cityHelicopter.gameObject);
            cityHelicopter = null;
        }
        if (hostileGunshipBoss != null)
        {
            Destroy(hostileGunshipBoss.gameObject);
            hostileGunshipBoss = null;
        }
        cityC4Objective = null;
        cityC4Detonated = false;
        extractionDefenseActive = false;
        extractionDefenseComplete = false;
        AlliedSquadMember.ClearAllAllies();

        for (int i = 0; i < cityMonsters.Count; i++)
        {
            if (cityMonsters[i] != null) Destroy(cityMonsters[i].gameObject);
        }
        cityMonsters.Clear();

        for (int i = 0; i < roamingMonsters.Count; i++)
        {
            if (roamingMonsters[i] != null) Destroy(roamingMonsters[i].gameObject);
        }
        roamingMonsters.Clear();

        for (int i = 0; i < cityBots.Count; i++)
        {
            if (cityBots[i] != null) Destroy(cityBots[i].gameObject);
        }
        cityBots.Clear();
        factoryBots.Clear();
        outpostBots.Clear();
        bossGuards.Clear();
        cityBossMonster = null;

        for (int i = 0; i < cityDrones.Count; i++)
        {
            if (cityDrones[i] != null) Destroy(cityDrones[i].gameObject);
        }
        cityDrones.Clear();

        for (int i = 0; i < cityTurrets.Count; i++)
        {
            if (cityTurrets[i] != null) Destroy(cityTurrets[i].gameObject);
        }
        cityTurrets.Clear();

        for (int i = 0; i < citySamTurrets.Count; i++)
        {
            if (citySamTurrets[i] != null) Destroy(citySamTurrets[i].gameObject);
        }
        citySamTurrets.Clear();

        for (int i = HomingSamMissile.ActiveMissiles.Count - 1; i >= 0; i--)
        {
            HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
            if (m != null) Destroy(m.gameObject);
        }
        for (int i = HostileAirRocket.ActiveRockets.Count - 1; i >= 0; i--)
        {
            HostileAirRocket r = HostileAirRocket.ActiveRockets[i];
            if (r != null) Destroy(r.gameObject);
        }

        factoryTargets.Clear();
        depotTargets.Clear();
        bioTargets.Clear();
        staticBatchCandidates.Clear();
        fireLights.Clear();
        smokePuffs.Clear();
        relayTerminalObj = null;
        relayDishPivot = null;
        intelTerminalObj = null;
        intelDishPivot = null;
        extractPortalObj = null;
        metroPortalRingTr = null;
        metroBeaconBeamTr = null;
        metroTunnelLight = null;
        nearMetroEntrance = false;
        metroDescentTriggered = false;
        metroDescentTimer = 0f;
        districtChunks.Clear();
        districtStreamTimer = 0f;

        if (cityRoot != null)
        {
            Destroy(cityRoot);
            cityRoot = null;
        }
        if (manualCityBuildingsRoot != null)
        {
            Transform mRoot = manualCityBuildingsRoot.transform;
            for (int i = 0; i < mRoot.childCount; i++)
            {
                Transform ch = mRoot.GetChild(i);
                if (ch != null && !ch.gameObject.activeSelf) ch.gameObject.SetActive(true);
            }
            manualCityBuildingsRoot.SetActive(false);
        }
        usingManualSceneBuildings = false;
        RuntimeNavMeshSystem.Clear();

        IsMissionComplete = false;
        if (playerCamera != null)
        {
            TronEnvironmentBuilder.ApplyTronAtmosphereAndLighting(playerCamera);
        }
    }

    public void NotifyBotKilled(string botName)
    {
        killsCount++;
    }

    private void ShowRadioToast(string text, float dur)
    {
        // Ekrandagi ortiqcha gap-matnlar olib tashlandi — zamonaviy toza HUD:
        radioToastText = string.Empty;
        radioToastTimer = 0f;
    }

    private void BuildOpenCityWorld()
    {
        cityRoot = new GameObject("OpenCity_World");

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Asfalt, eskirgan beton va devor uchun HAQIQIY foto-PBR teksturalar va normal xaritalar:
        Texture2D asphaltDiff = Resources.Load<Texture2D>("CityTextures/asphalt_diff");
        Texture2D asphaltNor = Resources.Load<Texture2D>("CityTextures/asphalt_nor");
        Texture2D yardDiff = Resources.Load<Texture2D>("CityTextures/arena_concrete_yard") ?? Resources.Load<Texture2D>("CityTextures/concrete_diff");
        Texture2D concreteNor = Resources.Load<Texture2D>("CityTextures/arena_yard_nor") ?? Resources.Load<Texture2D>("CityTextures/concrete_nor");
        Texture2D wallDiff = Resources.Load<Texture2D>("CityTextures/wall_diff");
        Texture2D wallNor = Resources.Load<Texture2D>("CityTextures/arena_wall_nor") ?? Resources.Load<Texture2D>("CityTextures/wall_nor");

        Material asphaltMatNS = new Material(sh) { color = asphaltDiff != null ? new Color(0.56f, 0.58f, 0.63f) : new Color(0.11f, 0.12f, 0.15f) };
        Material asphaltMatEW = new Material(sh) { color = asphaltDiff != null ? new Color(0.56f, 0.58f, 0.63f) : new Color(0.11f, 0.12f, 0.15f) };
        if (asphaltDiff != null)
        {
            asphaltMatNS.mainTexture = asphaltDiff;
            if (asphaltMatNS.HasProperty("_BaseMap")) asphaltMatNS.SetTexture("_BaseMap", asphaltDiff);
            asphaltMatNS.SetTextureScale("_BaseMap", new Vector2(3.5f, 150f));
            asphaltMatEW.mainTexture = asphaltDiff;
            if (asphaltMatEW.HasProperty("_BaseMap")) asphaltMatEW.SetTexture("_BaseMap", asphaltDiff);
            asphaltMatEW.SetTextureScale("_BaseMap", new Vector2(150f, 3.5f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(asphaltMatNS, asphaltNor, null, new Vector2(3.5f, 150f), 0.78f);
        TronEnvironmentBuilder.ApplyPbrMaps(asphaltMatEW, asphaltNor, null, new Vector2(150f, 3.5f), 0.78f);
        if (asphaltMatNS.HasProperty("_Smoothness")) asphaltMatNS.SetFloat("_Smoothness", 0.36f);
        if (asphaltMatEW.HasProperty("_Smoothness")) asphaltMatEW.SetFloat("_Smoothness", 0.36f);

        Material groundConcreteMat = new Material(sh) { color = yardDiff != null ? new Color(0.64f, 0.63f, 0.61f) : new Color(0.24f, 0.26f, 0.30f) };
        Material sidewalkMat = new Material(sh) { color = yardDiff != null ? new Color(0.76f, 0.75f, 0.72f) : new Color(0.32f, 0.35f, 0.39f) };
        if (yardDiff != null)
        {
            groundConcreteMat.mainTexture = yardDiff;
            if (groundConcreteMat.HasProperty("_BaseMap")) groundConcreteMat.SetTexture("_BaseMap", yardDiff);
            groundConcreteMat.SetTextureScale("_BaseMap", new Vector2(160f, 160f));

            sidewalkMat.mainTexture = yardDiff;
            if (sidewalkMat.HasProperty("_BaseMap")) sidewalkMat.SetTexture("_BaseMap", yardDiff);
            sidewalkMat.SetTextureScale("_BaseMap", new Vector2(9f, 9f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(groundConcreteMat, concreteNor, null, new Vector2(160f, 160f), 0.75f);
        TronEnvironmentBuilder.ApplyPbrMaps(sidewalkMat, concreteNor, null, new Vector2(9f, 9f), 0.75f);
        if (groundConcreteMat.HasProperty("_Smoothness")) groundConcreteMat.SetFloat("_Smoothness", 0.18f);
        if (sidewalkMat.HasProperty("_Smoothness")) sidewalkMat.SetFloat("_Smoothness", 0.24f);

        Material stripeWhiteMat = MakeEmissiveMat(sh, new Color(0.84f, 0.86f, 0.90f), new Color(0.14f, 0.16f, 0.20f));
        Material stripeYellowMat = MakeEmissiveMat(sh, new Color(0.92f, 0.68f, 0.14f), new Color(0.18f, 0.12f, 0.02f));
        Material lampGlowMat = MakeEmissiveMat(sh, new Color(1.0f, 0.88f, 0.62f), new Color(1.0f, 0.75f, 0.36f) * 4.4f);
        Material neonCyanSignMat = MakeEmissiveMat(sh, new Color(0.18f, 0.88f, 1.0f), new Color(0.16f, 0.84f, 1.0f) * 3.4f);
        Material fireEmberMat = MakeEmissiveMat(sh, new Color(1.0f, 0.44f, 0.08f), new Color(1.0f, 0.38f, 0.06f) * 4.8f);

        Material barrierMatNS = new Material(sh) { color = wallDiff != null ? new Color(0.82f, 0.83f, 0.85f) : new Color(0.26f, 0.28f, 0.31f) };
        Material barrierMatEW = new Material(sh) { color = wallDiff != null ? new Color(0.82f, 0.83f, 0.85f) : new Color(0.26f, 0.28f, 0.31f) };
        if (wallDiff != null)
        {
            barrierMatNS.mainTexture = wallDiff;
            if (barrierMatNS.HasProperty("_BaseMap")) barrierMatNS.SetTexture("_BaseMap", wallDiff);
            barrierMatNS.SetTextureScale("_BaseMap", new Vector2(160f, 1.5f));
            barrierMatEW.mainTexture = wallDiff;
            if (barrierMatEW.HasProperty("_BaseMap")) barrierMatEW.SetTexture("_BaseMap", wallDiff);
            barrierMatEW.SetTextureScale("_BaseMap", new Vector2(1.5f, 160f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(barrierMatNS, wallNor, null, new Vector2(160f, 1.5f), 0.85f);
        TronEnvironmentBuilder.ApplyPbrMaps(barrierMatEW, wallNor, null, new Vector2(1.5f, 160f), 0.85f);
        Material barrierMat = barrierMatNS;
        Material asphaltMat = asphaltMatNS;
        Material sandbagMat = new Material(sh) { color = new Color(0.34f, 0.30f, 0.22f) };
        Material crateMat = new Material(sh) { color = new Color(0.22f, 0.30f, 0.22f) };
        Material poleMat = new Material(sh) { color = new Color(0.14f, 0.15f, 0.17f) };

        // 1. MONUMENTAL KENGAYTIRILGAN SHAHAR MAYDONI (2040x2040m asos, 1640x1640m o'ynaladigan megapolis!):
        MakeStaticBox("CityBaseGround", cityRoot.transform, new Vector3(0f, -0.25f, 0f), new Vector3(2040f, 0.5f, 2040f), groundConcreteMat, true);

        // 2. Keng asfalt ko'chalar (1640m markaziy shoh ko'chalar va 5 ta ulkan halqa shoh yo'llari):
        MakeStaticBox("Ave_Center_NS", cityRoot.transform, new Vector3(0f, 0.01f, 0f), new Vector3(18f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Center_EW", cityRoot.transform, new Vector3(0f, 0.015f, 0f), new Vector3(1640f, 0.02f, 18f), asphaltMatEW, false);
        MakeStaticBox("Ave_Ring_West", cityRoot.transform, new Vector3(-80f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Ring_East", cityRoot.transform, new Vector3(80f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Ring_South", cityRoot.transform, new Vector3(0f, 0.016f, -80f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Ring_North", cityRoot.transform, new Vector3(0f, 0.016f, 80f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Outer_West", cityRoot.transform, new Vector3(-165f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Outer_East", cityRoot.transform, new Vector3(165f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Outer_South", cityRoot.transform, new Vector3(0f, 0.016f, -165f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Outer_North", cityRoot.transform, new Vector3(0f, 0.016f, 165f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Far_West", cityRoot.transform, new Vector3(-300f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Far_East", cityRoot.transform, new Vector3(300f, 0.012f, 0f), new Vector3(14f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Far_South", cityRoot.transform, new Vector3(0f, 0.016f, -300f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Far_North", cityRoot.transform, new Vector3(0f, 0.016f, 300f), new Vector3(1640f, 0.02f, 14f), asphaltMatEW, false);
        MakeStaticBox("Ave_Mega_West", cityRoot.transform, new Vector3(-460f, 0.012f, 0f), new Vector3(16f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Mega_East", cityRoot.transform, new Vector3(460f, 0.012f, 0f), new Vector3(16f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Mega_South", cityRoot.transform, new Vector3(0f, 0.016f, -460f), new Vector3(1640f, 0.02f, 16f), asphaltMatEW, false);
        MakeStaticBox("Ave_Mega_North", cityRoot.transform, new Vector3(0f, 0.016f, 460f), new Vector3(1640f, 0.02f, 16f), asphaltMatEW, false);
        MakeStaticBox("Ave_Super_West", cityRoot.transform, new Vector3(-640f, 0.012f, 0f), new Vector3(16f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Super_East", cityRoot.transform, new Vector3(640f, 0.012f, 0f), new Vector3(16f, 0.02f, 1640f), asphaltMatNS, false);
        MakeStaticBox("Ave_Super_South", cityRoot.transform, new Vector3(0f, 0.016f, -640f), new Vector3(1640f, 0.02f, 16f), asphaltMatEW, false);
        MakeStaticBox("Ave_Super_North", cityRoot.transform, new Vector3(0f, 0.016f, 640f), new Vector3(1640f, 0.02f, 16f), asphaltMatEW, false);

        // Yo'l chiziqlari:
        for (int z = -796; z <= 796; z += 22)
        {
            if (Mathf.Abs(z) < 12 || Mathf.Abs(Mathf.Abs(z) - 80) < 10 || Mathf.Abs(Mathf.Abs(z) - 165) < 10 || Mathf.Abs(Mathf.Abs(z) - 300) < 10 || Mathf.Abs(Mathf.Abs(z) - 460) < 11 || Mathf.Abs(Mathf.Abs(z) - 640) < 12) continue;
            MakeStaticBox("LineNS_" + z, cityRoot.transform, new Vector3(0f, 0.03f, z), new Vector3(0.24f, 0.01f, 6.8f), stripeYellowMat, false);
            MakeStaticBox("LineW_" + z, cityRoot.transform, new Vector3(-80f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineE_" + z, cityRoot.transform, new Vector3(80f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineOW_" + z, cityRoot.transform, new Vector3(-165f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineOE_" + z, cityRoot.transform, new Vector3(165f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineFW_" + z, cityRoot.transform, new Vector3(-300f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineFE_" + z, cityRoot.transform, new Vector3(300f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineMW_" + z, cityRoot.transform, new Vector3(-460f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineME_" + z, cityRoot.transform, new Vector3(460f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineSW_" + z, cityRoot.transform, new Vector3(-640f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
            MakeStaticBox("LineSE_" + z, cityRoot.transform, new Vector3(640f, 0.03f, z), new Vector3(0.22f, 0.01f, 5.8f), stripeWhiteMat, false);
        }

        // Metro Chiqish Tunneli arkasi (janubiy bulvar kirishi Z = -126) + haqiqiy Metro stansiya kirish pavilyonlari:
        Material archSteelMat = new Material(sh) { color = new Color(0.20f, 0.22f, 0.26f) };
        Material archGlowMat = MakeEmissiveMat(sh, new Color(0.24f, 0.88f, 1.0f), new Color(0.24f, 0.88f, 1.0f) * 3.5f);
        GameObject subwayEntPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/subway-station-entrance");
        if (subwayEntPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(cityRoot.transform, "MetroExit_BoothL", subwayEntPrefab, new Vector3(5.4f, 4.8f, 8.8f), new Vector3(-14.2f, 0f, -126f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(cityRoot.transform, "MetroExit_BoothR", subwayEntPrefab, new Vector3(5.4f, 4.8f, 8.8f), new Vector3(14.2f, 0f, -126f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            MakeStaticBox("MetroExit_RoofBeam", cityRoot.transform, new Vector3(0f, 6.2f, -126f), new Vector3(20.6f, 0.55f, 2.2f), archSteelMat, false);
            MakeStaticBox("MetroExit_Sign", cityRoot.transform, new Vector3(0f, 5.75f, -124.8f), new Vector3(11.5f, 0.30f, 0.18f), archGlowMat, false);
        }
        else
        {
            MakeStaticBox("MetroExit_PillarL", cityRoot.transform, new Vector3(-9.5f, 3.2f, -126f), new Vector3(1.6f, 6.4f, 5.2f), archSteelMat, true);
            MakeStaticBox("MetroExit_PillarR", cityRoot.transform, new Vector3(9.5f, 3.2f, -126f), new Vector3(1.6f, 6.4f, 5.2f), archSteelMat, true);
            MakeStaticBox("MetroExit_Roof", cityRoot.transform, new Vector3(0f, 6.6f, -126f), new Vector3(20.6f, 1.2f, 5.4f), archSteelMat, true);
            MakeStaticBox("MetroExit_Sign", cityRoot.transform, new Vector3(0f, 5.85f, -123.2f), new Vector3(12f, 0.35f, 0.2f), archGlowMat, false);
        }
        // Shahar yonidagi HAQIQIY ichiga kirib tushiladigan METRO BEKATI (Janubiy shoh ko'cha o'ng tomoni: X = +17.5, Z = -96):
        BuildCityMetroEntranceStation(sh, sidewalkMat, barrierMatNS, archSteelMat, archGlowMat, subwayEntPrefab);

        for (int x = -796; x <= 796; x += 22)
        {
            if (Mathf.Abs(x) < 12 || Mathf.Abs(Mathf.Abs(x) - 80) < 10 || Mathf.Abs(Mathf.Abs(x) - 165) < 10 || Mathf.Abs(Mathf.Abs(x) - 300) < 10 || Mathf.Abs(Mathf.Abs(x) - 460) < 11 || Mathf.Abs(Mathf.Abs(x) - 640) < 12) continue;
            MakeStaticBox("LineEW_" + x, cityRoot.transform, new Vector3(x, 0.03f, 0f), new Vector3(6.8f, 0.01f, 0.24f), stripeYellowMat, false);
            MakeStaticBox("LineN_" + x, cityRoot.transform, new Vector3(x, 0.03f, 80f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineS_" + x, cityRoot.transform, new Vector3(x, 0.03f, -80f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineON_" + x, cityRoot.transform, new Vector3(x, 0.03f, 165f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineOS_" + x, cityRoot.transform, new Vector3(x, 0.03f, -165f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineFN_" + x, cityRoot.transform, new Vector3(x, 0.03f, 300f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineFS_" + x, cityRoot.transform, new Vector3(x, 0.03f, -300f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineMN_" + x, cityRoot.transform, new Vector3(x, 0.03f, 460f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineMS_" + x, cityRoot.transform, new Vector3(x, 0.03f, -460f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineSN_" + x, cityRoot.transform, new Vector3(x, 0.03f, 640f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
            MakeStaticBox("LineSS_" + x, cityRoot.transform, new Vector3(x, 0.03f, -640f), new Vector3(5.8f, 0.01f, 0.22f), stripeWhiteMat, false);
        }

        // 3. Zich shahar chegarasi (CityBorder +-495m) tashqarisidagi 360° osmono'par halqa (bo'sh cho'lsiz!):
        GameObject skylinePrefab = Resources.Load<GameObject>("CitySkyline/Background Buildings");
        Vector4[] perimeterSkyline =
        {
            // Shimol tomon (z = +535):
            new Vector4(-440f, 535f, 88f, 138f), new Vector4(-260f, 538f, 90f, 152f), new Vector4(-85f, 536f, 86f, 146f),
            new Vector4(  85f, 536f, 86f, 150f), new Vector4( 260f, 538f, 90f, 154f), new Vector4(440f, 535f, 88f, 140f),
            // Janub tomon (z = -535):
            new Vector4(-440f,-535f, 88f, 140f), new Vector4(-260f,-538f, 90f, 150f), new Vector4(-85f,-536f, 86f, 144f),
            new Vector4(  85f,-536f, 86f, 148f), new Vector4( 260f,-538f, 90f, 152f), new Vector4(440f,-535f, 88f, 138f),
            // G'arb tomon (x = -535):
            new Vector4(-535f,-400f, 88f, 142f), new Vector4(-538f,-210f, 90f, 154f), new Vector4(-536f,  0f, 86f, 148f),
            new Vector4(-538f, 210f, 90f, 152f), new Vector4(-535f, 400f, 88f, 140f),
            // Sharq tomon (x = +535):
            new Vector4( 535f,-400f, 88f, 140f), new Vector4( 538f,-210f, 90f, 150f), new Vector4( 536f,  0f, 86f, 154f),
            new Vector4( 538f, 210f, 90f, 152f), new Vector4( 535f, 400f, 88f, 142f),
            // 4 burchak mega-binolari:
            new Vector4(-540f, 540f, 94f, 162f), new Vector4( 540f, 540f, 94f, 160f),
            new Vector4(-540f,-540f, 94f, 158f), new Vector4( 540f,-540f, 94f, 164f)
        };

        if (skylinePrefab != null)
        {
            Material nightSkyMat = BuildNightSkylineMaterial(sh);
            Material redRoofBeaconMat = MakeEmissiveMat(sh, new Color(1.0f, 0.16f, 0.10f), new Color(1.0f, 0.12f, 0.06f) * 5.0f);
            for (int i = 0; i < perimeterSkyline.Length; i++)
            {
                Vector4 ob = perimeterSkyline[i];
                SpawnRealBuildingOnBlock(skylinePrefab, "OuterSkyline_" + i, new Vector3(ob.x, 0f, ob.y), ob.z, ob.w, (i * 90f) % 360f, nightSkyMat, redRoofBeaconMat);
            }
        }
        else
        {
            TronEnvironmentBuilder.BuildSkyscraperRing(cityRoot.transform, perimeterSkyline, barrierMat, 0f, false);
        }

        // Shahar tashqi chegara to'siqlari (+-495m — bo'sh chekka cho'lsiz zich shahar chegarasi):
        MakeStaticBox("CityBorderN", cityRoot.transform, new Vector3(0f, 2.5f, 495f), new Vector3(994f, 5.0f, 2f), barrierMatNS, true);
        MakeStaticBox("CityBorderS", cityRoot.transform, new Vector3(0f, 2.5f, -495f), new Vector3(994f, 5.0f, 2f), barrierMatNS, true);
        MakeStaticBox("CityBorderE", cityRoot.transform, new Vector3(495f, 2.5f, 0f), new Vector3(2f, 5.0f, 994f), barrierMatEW, true);
        MakeStaticBox("CityBorderW", cityRoot.transform, new Vector3(-495f, 2.5f, 0f), new Vector3(2f, 5.0f, 994f), barrierMatEW, true);

        // 4. Haqiqiy fotorealistik 3D ko'cha fonarlari va beton to'siqlar (multik/low-poly Q o'rniga faqat PH/Real):
        GameObject streetLampPhPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/street_lamp_01/street_lamp_01_1k", "CityProps/Mint/double-arm-street-lamp");
        GameObject streetLamp2PhPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/double-arm-street-lamp", "CityProps/Mint/modern-led-street-light", "CityProps/PH/street_lamp_01/street_lamp_01_1k");
        GameObject trafficConePrefab = Resources.Load<GameObject>("CityProps/Real/traffic_cone");
        GameObject concreteBarrierPrefab = Resources.Load<GameObject>("CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k");
        GameObject concreteBarrier2Prefab = Resources.Load<GameObject>("CityProps/PH/concrete_road_barrier_02/concrete_road_barrier_02_1k");
        GameObject barrel1Prefab = Resources.Load<GameObject>("CityProps/PH/Barrel_01/Barrel_01_1k");
        GameObject barrel3Prefab = Resources.Load<GameObject>("CityProps/PH/barrel_03/barrel_03_1k");
        GameObject milCratePrefab = Resources.Load<GameObject>("CityProps/PH/old_military_crate/old_military_crate_1k");
        GameObject woodCratePrefab = Resources.Load<GameObject>("CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        GameObject ammoBoxPrefab = Resources.Load<GameObject>("CityProps/PH/ammo_box/ammo_box_1k");
        GameObject generatorPrefab = Resources.Load<GameObject>("CityProps/PH/portable_generator/portable_generator_1k");

        Vector2[] lampCoords =
        {
            new Vector2(-10f, -96f), new Vector2(10f, -64f), new Vector2(-10f, -24f), new Vector2(10f, 24f),
            new Vector2(-10f, 64f), new Vector2(10f, 104f), new Vector2(-42f, -10f), new Vector2(42f, 10f),
            new Vector2(-90f, 68f), new Vector2(-68f, 92f), new Vector2(68f, 38f), new Vector2(96f, 64f)
        };
        for (int i = 0; i < lampCoords.Length; i++)
        {
            Vector2 lc = lampCoords[i];
            float lampYaw = Mathf.Abs(lc.y) == 10f ? (lc.y > 0f ? 180f : 0f) : (lc.x < 0f ? 90f : -90f);
            GameObject chosenLamp = (i % 2 == 0) ? (streetLampPhPrefab ?? streetLamp2PhPrefab) : (streetLamp2PhPrefab ?? streetLampPhPrefab);
            if (chosenLamp != null)
            {
                GameObject lampInst = SpawnFittedModel(chosenLamp, "StreetLamp_" + i, cityRoot.transform, new Vector3(lc.x, 0f, lc.y), 6.2f, lampYaw, true);
                AttachStreetLampGlow(lampInst, lampGlowMat, isDoubleArm: (i % 2 != 0));
            }
            else
            {
                MakeStaticBox("LampPole_" + i, cityRoot.transform, new Vector3(lc.x, 3.4f, lc.y), new Vector3(0.22f, 6.8f, 0.22f), poleMat, true);
                MakeStaticBox("LampHead_" + i, cityRoot.transform, new Vector3(lc.x, 6.7f, lc.y), new Vector3(0.9f, 0.22f, 0.9f), lampGlowMat, false);
            }
        }

        if (trafficConePrefab != null)
        {
            // Yo'l konuslari faqat chekka bordyur burchaklariga qo'yiladi (asfalt yo'l ochiq qoladi):
            Vector3[] conePos =
            {
                new Vector3(-10.5f, 0f, -12.5f), new Vector3(10.5f, 0f, 12.5f),
                new Vector3(-88.5f, 0f, 71.5f), new Vector3(71.5f, 0f, 71.5f)
            };
            for (int t = 0; t < conePos.Length; t++)
            {
                SpawnFittedModel(trafficConePrefab, "RoadCone_" + t, cityRoot.transform, conePos[t], 0.85f, 0f, true);
            }
        }

        // 4.5. Piyodalar o'tish zebra chiziqlari va svetofor ko'priklari (chorrahalarga hayotiylik beradi):
        Vector3[] crosswalkCenters =
        {
            new Vector3(0f, 0.032f, -10.5f), new Vector3(0f, 0.032f, 10.5f),
            new Vector3(-10.5f, 0.032f, 0f), new Vector3(10.5f, 0.032f, 0f),
            new Vector3(0f, 0.032f, -90.5f), new Vector3(-80f, 0.032f, 69.5f)
        };
        for (int c = 0; c < crosswalkCenters.Length; c++)
        {
            Vector3 cw = crosswalkCenters[c];
            bool alongX = Mathf.Abs(cw.x) == 10.5f;
            for (int s = -3; s <= 3; s++)
            {
                Vector3 pos = alongX ? cw + new Vector3(0f, 0f, s * 1.9f) : cw + new Vector3(s * 1.9f, 0f, 0f);
                Vector3 sz = alongX ? new Vector3(2.8f, 0.01f, 0.85f) : new Vector3(0.85f, 0.01f, 2.8f);
                MakeStaticBox($"Crosswalk_{c}_{s}", cityRoot.transform, pos, sz, stripeWhiteMat, false);
            }
        }

        Vector3[] gantryCenters =
        {
            new Vector3(0f, 0f, -44f), new Vector3(0f, 0f, 44f), new Vector3(-80f, 0f, 44f),
            new Vector3(0f, 0f, -220f), new Vector3(0f, 0f, 220f),
            new Vector3(-165f, 0f, -120f), new Vector3(165f, 0f, 120f),
            new Vector3(-300f, 0f, 0f), new Vector3(300f, 0f, 0f)
        };
        GameObject trafficLightPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/three-lamp-traffic-light");
        GameObject stopSignPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/red-octagonal-stop-sign");
        GameObject dualLampPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/double-arm-street-lamp", "CityProps/Mint/modern-led-street-light");
        for (int g = 0; g < gantryCenters.Length; g++)
        {
            Vector3 gp = gantryCenters[g];
            if (trafficLightPrefab != null)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(cityRoot.transform, $"TrafficPoleL_{g}", trafficLightPrefab, 5.8f, gp + new Vector3(-9.3f, 0f, 0f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedByMaxDim(cityRoot.transform, $"TrafficPoleR_{g}", trafficLightPrefab, 5.8f, gp + new Vector3( 9.3f, 0f, 0f), -90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
            else
            {
                MakeStaticBox($"GantryL_{g}", cityRoot.transform, gp + new Vector3(-9.2f, 3.6f, 0f), new Vector3(0.35f, 7.2f, 0.35f), poleMat, true);
                MakeStaticBox($"GantryR_{g}", cityRoot.transform, gp + new Vector3( 9.2f, 3.6f, 0f), new Vector3(0.35f, 7.2f, 0.35f), poleMat, true);
                MakeStaticBox($"GantryBar_{g}", cityRoot.transform, gp + new Vector3(0f, 7.1f, 0f), new Vector3(19.0f, 0.38f, 0.42f), poleMat, false);
                MakeStaticBox($"TrafficRed_{g}", cityRoot.transform, gp + new Vector3(-3.2f, 6.7f, -0.26f), new Vector3(0.9f, 0.36f, 0.14f), fireEmberMat, false);
                MakeStaticBox($"TrafficCyan_{g}", cityRoot.transform, gp + new Vector3(3.2f, 6.7f, -0.26f), new Vector3(0.9f, 0.36f, 0.14f), neonCyanSignMat, false);
            }
            if (dualLampPrefab != null && (g % 2 == 0))
            {
                GameObject blLamp = RealisticPropHelper.SpawnFittedByMaxDim(cityRoot.transform, $"BoulevardLamp_{g}", dualLampPrefab, 6.4f, gp + new Vector3(-10.8f, 0f, 14f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                AttachStreetLampGlow(blLamp, lampGlowMat, isDoubleArm: true);
            }
        }
        if (stopSignPrefab != null)
        {
            Vector3[] stopSpots =
            {
                new Vector3(-10.5f, 0f, -14.2f), new Vector3(10.5f, 0f, 14.2f),
                new Vector3(-89.8f, 0f, 69.5f),  new Vector3(89.8f, 0f, -69.5f),
                new Vector3(-10.5f, 0f, -118f),  new Vector3(-174.5f, 0f, -9.5f)
            };
            float[] stopYaws = { 180f, 0f, 180f, 0f, 180f, 90f };
            for (int ss = 0; ss < stopSpots.Length; ss++)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(cityRoot.transform, $"StopSign_{ss}", stopSignPrefab, 3.0f, stopSpots[ss], stopYaws[ss], worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
        }

        // 5. Markaziy maydon burchaklaridagi real beton to'siqlar va yonayotgan harbiy bochkalar (yo'llar mutlaqo ochiq!):
        if (concreteBarrierPrefab != null)
        {
            SpawnFittedModel(concreteBarrierPrefab, "PlazaBarrier1", cityRoot.transform, new Vector3(-11.8f, 0f, -12.5f), 1.08f, 0f, true);
            SpawnFittedModel(concreteBarrier2Prefab ?? concreteBarrierPrefab, "PlazaBarrier2", cityRoot.transform, new Vector3(11.8f, 0f, 12.5f), 1.08f, 180f, true);
            SpawnFittedModel(concreteBarrierPrefab, "PlazaBarrier3", cityRoot.transform, new Vector3(-13.2f, 0f, 11.2f), 1.05f, 35f, true);
            SpawnFittedModel(concreteBarrier2Prefab ?? concreteBarrierPrefab, "PlazaBarrier4", cityRoot.transform, new Vector3(13.2f, 0f, -11.2f), 1.05f, -145f, true);
        }
        else
        {
            MakeStaticBox("PlazaBarrier1", cityRoot.transform, new Vector3(-11.8f, 0.65f, -12.5f), new Vector3(3.4f, 1.3f, 0.8f), barrierMat, true);
            MakeStaticBox("PlazaBarrier2", cityRoot.transform, new Vector3(11.8f, 0.65f, 12.5f), new Vector3(3.4f, 1.3f, 0.8f), barrierMat, true);
            MakeStaticBox("PlazaSandbag1", cityRoot.transform, new Vector3(-13.2f, 0.45f, 11.2f), new Vector3(2.8f, 0.9f, 1.1f), sandbagMat, true);
            MakeStaticBox("PlazaSandbag2", cityRoot.transform, new Vector3(13.2f, 0.45f, -11.2f), new Vector3(2.8f, 0.9f, 1.1f), sandbagMat, true);
        }

        Vector3[] fireBarrels =
        {
            new Vector3(-10.8f, 0f, 10.8f),
            new Vector3(10.8f, 0f, -12.5f),
            new Vector3(-10.2f, 0f, -110f),
            new Vector3(-88.8f, 0f, 71.2f),
            new Vector3(10.8f, 0f, 92f)
        };
        Material smokeMat = new Material(sh) { color = new Color(0.22f, 0.20f, 0.22f, 0.65f) };
        for (int f = 0; f < fireBarrels.Length; f++)
        {
            Vector3 fb = fireBarrels[f];
            GameObject chosenBarrel = (f % 2 == 0) ? (barrel1Prefab ?? barrel3Prefab) : (barrel3Prefab ?? barrel1Prefab);
            if (chosenBarrel != null)
            {
                SpawnFittedModel(chosenBarrel, "FireBarrel_" + f, cityRoot.transform, fb, 1.05f, f * 48f, true);
            }
            else
            {
                MakeStaticBox("FireBarrel_" + f, cityRoot.transform, fb + new Vector3(0f, 0.55f, 0f), new Vector3(0.75f, 1.1f, 0.75f), poleMat, true);
            }
            MakeStaticBox("FireTop_" + f, cityRoot.transform, fb + new Vector3(0f, 1.06f, 0f), new Vector3(0.42f, 0.14f, 0.42f), fireEmberMat, false);
            GameObject vfxFire = TacticalVfxBank.SpawnAmbientFire(cityRoot.transform, fb + new Vector3(0f, 1.04f, 0f), 0.95f);
            if (vfxFire == null)
            {
                for (int k = 0; k < 2; k++)
                {
                    GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sp.name = $"FireSmoke_{f}_{k}";
                    Destroy(sp.GetComponent<Collider>());
                    sp.transform.SetParent(cityRoot.transform, false);
                    Renderer sr = sp.GetComponent<Renderer>();
                    sr.sharedMaterial = smokeMat;
                    sr.shadowCastingMode = ShadowCastingMode.Off;
                    smokePuffs.Add(new CitySmokePuff
                    {
                        Tr = sp.transform,
                        Origin = fb + new Vector3(0f, 1.35f, 0f),
                        Phase = (f * 0.37f + k * 0.5f) % 1f,
                        Speed = 0.28f + k * 0.08f
                    });
                }
            }
        }

        // Uzoq binolar ortidan ko'tariluvchi 4 ta jang maydoni tutun ustuni (GPU fillrate uchun ixcham):
        Vector4[] smokePlumeSpecs =
        {
            new Vector4(-95f, 22f, 160f, 4.4f),
            new Vector4(110f, 26f, 190f, 5.0f),
            new Vector4(-135f, 18f, -95f, 4.2f),
            new Vector4(145f, 24f, -120f, 4.8f)
        };
        for (int p = 0; p < smokePlumeSpecs.Length; p++)
        {
            Vector4 sp = smokePlumeSpecs[p];
            TacticalVfxBank.SpawnAmbientSmokePlume(cityRoot.transform, new Vector3(sp.x, sp.y, sp.z), sp.w);
        }

        // Markaziy shoh ko'cha chetidagi beton himoya bloklari (17m yo'l qatnov qismi mutlaqo ochiq!):
        GameObject curbJersey = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/concrete-jersey-barrier", "CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k");
        if (curbJersey != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(cityRoot.transform, "BoulevardCurbCover_W", curbJersey, new Vector3(1.1f, 1.08f, 3.2f), new Vector3(-10.8f, 0f, -24f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(cityRoot.transform, "BoulevardCurbCover_E", curbJersey, new Vector3(1.1f, 1.08f, 3.2f), new Vector3(10.8f, 0f, 24f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        // 6. Sharqiy Vertolyot Maydonchasi (Helipad at 114, 0, 52 — keraksiz neon chiroqlarsiz toza harbiy belgi):
        MakeStaticBox("HelipadFloor", cityRoot.transform, new Vector3(114f, 0.08f, 52f), new Vector3(18f, 0.16f, 18f), sidewalkMat, true);
        MakeStaticBox("Helipad_H_L", cityRoot.transform, new Vector3(111.5f, 0.17f, 52f), new Vector3(1.1f, 0.02f, 7.2f), stripeYellowMat, false);
        MakeStaticBox("Helipad_H_R", cityRoot.transform, new Vector3(116.5f, 0.17f, 52f), new Vector3(1.1f, 0.02f, 7.2f), stripeYellowMat, false);
        MakeStaticBox("Helipad_H_M", cityRoot.transform, new Vector3(114f, 0.17f, 52f), new Vector3(4.2f, 0.02f, 1.1f), stripeYellowMat, false);

        // 7. G'arbiy Aloqa Minorasi Posti (-92.5, 0, 92.5) — chorraha yo'lini to'smasdan burchak maydonda joylashgan:
        GameObject termBase = new GameObject("WestRelayTerminal");
        termBase.transform.SetParent(cityRoot.transform, false);
        Vector3 relayOrigin = new Vector3(-92.5f, 0f, 92.5f);
        termBase.transform.position = relayOrigin;
        relayTerminalObj = termBase;
        GameObject deskPrefab = Resources.Load<GameObject>("CityProps/PH/metal_office_desk/metal_office_desk_1k");
        GameObject laptopPrefab = Resources.Load<GameObject>("CityProps/PH/classic_laptop/classic_laptop_1k");
        GameObject radioPrefab = Resources.Load<GameObject>("CityProps/PH/vintage_radio_transceiver/vintage_radio_transceiver_1k");
        GameObject commsTowerPrefab = Resources.Load<GameObject>("CityProps/Real/sdr_antenna");
        GameObject powerBoxPrefab = Resources.Load<GameObject>("CityProps/PH/power_box_01/power_box_01_1k");
        GameObject utilityBoxPrefab = Resources.Load<GameObject>("CityProps/PH/utility_box_01/utility_box_01_1k");
        GameObject secCam1Prefab = Resources.Load<GameObject>("CityProps/PH/security_camera_01/security_camera_01_1k");
        GameObject secCam2Prefab = Resources.Load<GameObject>("CityProps/PH/security_camera_02/security_camera_02_1k");
        GameObject lampPostPrefab = streetLamp2PhPrefab ?? streetLampPhPrefab;

        MakeStaticBox("RelayStationPlinth", termBase.transform, new Vector3(-0.6f, 0.04f, 0.6f), new Vector3(9.4f, 0.08f, 9.4f), sidewalkMat, false);

        if (deskPrefab != null)
        {
            SpawnFittedModel(deskPrefab, "RelayFieldDesk", termBase.transform, relayOrigin, 0.78f, 135f, true);
        }
        if (laptopPrefab != null)
        {
            SpawnFittedModel(laptopPrefab, "RelayLaptop", termBase.transform, relayOrigin + new Vector3(-0.20f, 0.78f, 0.14f), 0.34f, 125f, false);
        }
        if (radioPrefab != null)
        {
            SpawnFittedModel(radioPrefab, "RelayRadioUnit", termBase.transform, relayOrigin + new Vector3(0.22f, 0.78f, -0.18f), 0.42f, 150f, false);
        }
        GameObject scr = MakeStaticBox("RelayStatusOrb", termBase.transform, new Vector3(0f, 1.42f, 0f), new Vector3(0.22f, 0.22f, 0.22f), fireEmberMat, false);
        relayScreenRend = scr.GetComponent<Renderer>();

        // Tik turuvchi stasionar aloqa minorasi va shkaflar (post orqa burchagida, yo'ldan tashqarida):
        Vector3 relayTowerPos = relayOrigin + new Vector3(-2.6f, 0.08f, 2.6f);
        if (commsTowerPrefab != null)
        {
            SpawnUprightTower(commsTowerPrefab, "RelayCommsTower", termBase.transform, relayTowerPos, 14.5f, 0f, true);
        }
        else
        {
            MakeStaticBox("RelayTowerMast", termBase.transform, new Vector3(-2.6f, 6.2f, 2.6f), new Vector3(0.55f, 12.4f, 0.55f), poleMat, true);
        }
        if (powerBoxPrefab != null)
        {
            SpawnFittedModel(powerBoxPrefab, "RelayPowerCabinet", termBase.transform, relayOrigin + new Vector3(-3.8f, 0.08f, 0.8f), 1.50f, 135f, true);
        }
        if (utilityBoxPrefab != null)
        {
            SpawnFittedModel(utilityBoxPrefab, "RelayUtilityCabinet", termBase.transform, relayOrigin + new Vector3(-0.8f, 0.08f, 3.8f), 1.50f, 135f, true);
        }

        // Yuqori balandlikda (y = 6.4m) kollaydersiz kuzatuv/skaner boshi:
        GameObject dishPivot = new GameObject("RelayDishPivot");
        dishPivot.transform.SetParent(termBase.transform, false);
        dishPivot.transform.localPosition = new Vector3(-2.6f, 6.4f, 2.6f);
        relayDishPivot = dishPivot.transform;
        MakeStaticBox("RelayScannerArm", dishPivot.transform, Vector3.zero, new Vector3(1.15f, 0.10f, 0.12f), poleMat, false);
        if (secCam1Prefab != null)
        {
            SpawnFittedModel(secCam1Prefab, "RelayScannerCamL", dishPivot.transform, relayTowerPos + new Vector3(-0.52f, 6.32f, 0f), 0.55f, -90f, false);
        }
        if (secCam2Prefab != null || secCam1Prefab != null)
        {
            SpawnFittedModel(secCam2Prefab ?? secCam1Prefab, "RelayScannerCamR", dishPivot.transform, relayTowerPos + new Vector3(0.52f, 6.32f, 0f), 0.55f, 90f, false);
        }
        foreach (Collider c in dishPivot.GetComponentsInChildren<Collider>(true))
        {
            if (c != null) Destroy(c);
        }

        if (concreteBarrierPrefab != null)
        {
            SpawnFittedModel(concreteBarrierPrefab, "RelayCoverL", termBase.transform, relayOrigin + new Vector3(-3.4f, 0f, -1.6f), 1.05f, 45f, true);
            SpawnFittedModel(concreteBarrier2Prefab ?? concreteBarrierPrefab, "RelayCoverR", termBase.transform, relayOrigin + new Vector3(1.6f, 0f, 3.4f), 1.05f, 45f, true);
        }
        if (generatorPrefab != null) SpawnFittedModel(generatorPrefab, "RelayGenerator", termBase.transform, relayOrigin + new Vector3(-4.0f, 0f, 2.4f), 1.30f, 90f, true);
        if (lampPostPrefab != null)
        {
            GameObject rLamp = SpawnFittedModel(lampPostPrefab, "RelayPostLamp", termBase.transform, relayOrigin + new Vector3(2.8f, 0f, 2.8f), 4.6f, -135f, true);
            AttachStreetLampGlow(rLamp, lampGlowMat, isDoubleArm: true);
        }
        GameObject fieldOfficePrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/construction-site-office-container");
        if (fieldOfficePrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(termBase.transform, "RelayCommandContainer", fieldOfficePrefab, new Vector3(5.6f, 2.9f, 2.8f), relayOrigin + new Vector3(-5.8f, 0f, 5.2f), 45f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject lightTowerPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/portable-light-tower");
        if (lightTowerPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(termBase.transform, "RelayFloodTower", lightTowerPrefab, 4.6f, relayOrigin + new Vector3(3.4f, 0f, -3.2f), -45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        relayLight = CreatePointLight("RelayBeacon", termBase.transform, new Vector3(0f, 2.8f, 0f), new Color(1.0f, 0.56f, 0.14f), 18f, 9f);

        // 7.5. G'arbiy Sanoat Server Posti (-180.5, 0, 14.5) — 5-topshiriq uchun (yo'ldan chetda):
        GameObject intelBase = new GameObject("IntelServerTerminal");
        intelBase.transform.SetParent(cityRoot.transform, false);
        Vector3 intelOrigin = new Vector3(-180.5f, 0f, 14.5f);
        intelBase.transform.position = intelOrigin;
        intelTerminalObj = intelBase;
        MakeStaticBox("IntelPad", intelBase.transform, new Vector3(0f, 0.04f, 0f), new Vector3(9.6f, 0.08f, 8.2f), sidewalkMat, false);
        if (deskPrefab != null) SpawnFittedModel(deskPrefab, "IntelDesk", intelBase.transform, intelOrigin, 0.78f, 0f, true);
        if (laptopPrefab != null) SpawnFittedModel(laptopPrefab, "IntelLaptop", intelBase.transform, intelOrigin + new Vector3(-0.22f, 0.78f, 0f), 0.34f, 12f, false);
        if (radioPrefab != null) SpawnFittedModel(radioPrefab, "IntelRadio", intelBase.transform, intelOrigin + new Vector3(0.26f, 0.78f, 0.04f), 0.42f, -15f, false);
        GameObject intelScr = MakeStaticBox("IntelStatusOrb", intelBase.transform, new Vector3(0f, 1.42f, 0f), new Vector3(0.24f, 0.24f, 0.24f), neonCyanSignMat, false);
        intelScreenRend = intelScr.GetComponent<Renderer>();
        if (commsTowerPrefab != null) SpawnUprightTower(commsTowerPrefab, "IntelCommsTower", intelBase.transform, intelOrigin + new Vector3(0f, 0.08f, 2.8f), 13.5f, 0f, true);
        if (powerBoxPrefab != null) SpawnFittedModel(powerBoxPrefab, "IntelPowerBox", intelBase.transform, intelOrigin + new Vector3(-2.6f, 0.08f, 2.4f), 1.48f, 180f, true);
        if (utilityBoxPrefab != null) SpawnFittedModel(utilityBoxPrefab, "IntelUtilityBox", intelBase.transform, intelOrigin + new Vector3(2.6f, 0.08f, 2.4f), 1.48f, 180f, true);
        if (generatorPrefab != null) SpawnFittedModel(generatorPrefab, "IntelGenerator", intelBase.transform, intelOrigin + new Vector3(-3.2f, 0f, 0.4f), 1.25f, 90f, true);
        if (concreteBarrierPrefab != null)
        {
            SpawnFittedModel(concreteBarrierPrefab, "IntelCoverL", intelBase.transform, intelOrigin + new Vector3(-2.6f, 0f, -2.5f), 1.05f, 12f, true);
            SpawnFittedModel(concreteBarrier2Prefab ?? concreteBarrierPrefab, "IntelCoverR", intelBase.transform, intelOrigin + new Vector3(2.6f, 0f, -2.5f), 1.05f, -12f, true);
        }
        GameObject iPivot = new GameObject("IntelScannerPivot");
        iPivot.transform.SetParent(intelBase.transform, false);
        iPivot.transform.localPosition = new Vector3(0f, 6.2f, 2.8f);
        intelDishPivot = iPivot.transform;
        MakeStaticBox("IntelScannerBar", iPivot.transform, Vector3.zero, new Vector3(1.1f, 0.10f, 0.12f), poleMat, false);
        if (secCam1Prefab != null) SpawnFittedModel(secCam1Prefab, "IntelCam", iPivot.transform, intelOrigin + new Vector3(0.42f, 6.22f, 2.8f), 0.55f, 90f, false);
        foreach (Collider c in iPivot.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);
        if (fieldOfficePrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(intelBase.transform, "IntelCommandContainer", fieldOfficePrefab, new Vector3(5.6f, 2.9f, 2.8f), intelOrigin + new Vector3(-5.8f, 0f, 3.8f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        if (lightTowerPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(intelBase.transform, "IntelFloodTower", lightTowerPrefab, 4.6f, intelOrigin + new Vector3(4.2f, 0f, -3.0f), -45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        intelLight = CreatePointLight("IntelBeacon", intelBase.transform, new Vector3(0f, 2.8f, 0f), new Color(0.22f, 0.90f, 1.0f), 20f, 9f);

        // 7.8. Shahar burchaklaridagi 3 ta Dushman Yoqilg'i va Zaxira Ombori (4-topshiriq, yo'l chetida):
        Vector3[] depotPositions =
        {
            new Vector3(-180f, 0f,  180f),
            new Vector3(-180f, 0f, -180f),
            new Vector3( 180f, 0f, -180f)
        };
        for (int i = 0; i < depotPositions.Length; i++)
        {
            SpawnSupplyDepotTarget("SupplyDepot_" + i, depotPositions[i], sidewalkMat);
        }

        // 8. Shimoliy Infeksiya Bio-Uyalari (6-topshiriq — vertolyot bilan 4 ta bio-uyani yo'q qilish uchun):
        Vector3[] nestPositions =
        {
            new Vector3(-56f, 0f, 122f),
            new Vector3(-18f, 0f, 132f),
            new Vector3( 18f, 0f, 132f),
            new Vector3( 56f, 0f, 122f)
        };
        for (int i = 0; i < nestPositions.Length; i++)
        {
            SpawnBioNestTarget("BioNest_" + i, nestPositions[i]);
        }

        // 9. Evakuatsiya Portali (Markaziy Maydon, 7-topshiriqda yonadi — harbiy qo'nish zonasi):
        extractPortalObj = new GameObject("CityExtractionZone");
        extractPortalObj.transform.SetParent(cityRoot.transform, false);
        extractPortalObj.transform.position = new Vector3(0f, 0f, 0f);
        Material greenMat = MakeEmissiveMat(sh, new Color(0.22f, 0.96f, 0.48f), new Color(0.20f, 0.96f, 0.48f) * 3.5f);
        MakeStaticBox("ExtractRing", extractPortalObj.transform, new Vector3(0f, 0.04f, 0f), new Vector3(9.5f, 0.03f, 9.5f), greenMat, false);
        if (lampPostPrefab != null)
        {
            SpawnFittedModel(lampPostPrefab, "EvacLamp_L", extractPortalObj.transform, new Vector3(-9.5f, 0f, -9.5f), 4.8f, 45f, false);
            SpawnFittedModel(lampPostPrefab, "EvacLamp_R", extractPortalObj.transform, new Vector3( 9.5f, 0f,  9.5f), 4.8f, -135f, false);
        }
        MakeStaticBox("ExtractBeam", extractPortalObj.transform, new Vector3(0f, 18f, 0f), new Vector3(0.32f, 36f, 0.32f), greenMat, false);
        extractLight = CreatePointLight("ExtractLight", extractPortalObj.transform, new Vector3(0f, 3.5f, 0f), new Color(0.22f, 0.98f, 0.50f), 22f, 11f);
        extractPortalObj.SetActive(false);

        // 10. O'q-dori va qurol nuqtalari (yo'llar bo'sh, maydon va post burchaklarida):
        GameObject crateChoice = woodCratePrefab ?? milCratePrefab;
        SpawnCityCrate("Crate_Start", new Vector3(-9.5f, 0f, -112f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_Plaza", new Vector3(-11.5f, 0f, -9.5f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_West", new Vector3(-88.8f, 0f, 88.8f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_North", new Vector3(-10.5f, 0f, 92f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_Intel", new Vector3(-174.5f, 0f, 11.5f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_SW_Depot", new Vector3(-186f, 0f, -186f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_SE_Refinery", new Vector3(186f, 0f, -186f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_NW_FOB", new Vector3(-186f, 0f, 186f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);
        SpawnCityCrate("Crate_EastOutpost", new Vector3(154f, 0f, -68f), crateChoice, ammoBoxPrefab, crateMat, stripeYellowMat);

        // 11. Kengaytirilgan 840x840m shahardagi bo'sh kvartallarni faqat FOTOREALISTIK 3D modellar bilan to'ldirish:
        PopulateExpandedCityDistricts(sh, asphaltMatNS, sidewalkMat, stripeWhiteMat, lampGlowMat);

        // Statik yo'llar va cheklovlarni StaticBatchingUtility bilan bitta guruhga birlashtirish:
        TronEnvironmentBuilder.CombineStaticBatchSafely(staticBatchCandidates, cityRoot);
    }

    private void BuildCityMetroEntranceStation(
        Shader sh,
        Material sidewalkMat,
        Material wallConcreteMat,
        Material steelMat,
        Material cyanGlowMat,
        GameObject subwayEntPrefab)
    {
        if (cityRoot == null) return;

        GameObject stationRoot = new GameObject("CityMetroStationEntrance");
        stationRoot.transform.SetParent(cityRoot.transform, false);
        Transform p = stationRoot.transform;

        Material darkTunnelMat = new Material(sh) { color = new Color(0.03f, 0.04f, 0.06f) };
        if (darkTunnelMat.HasProperty("_Smoothness")) darkTunnelMat.SetFloat("_Smoothness", 0.12f);
        Material stepConcreteMat = new Material(sh) { color = new Color(0.28f, 0.30f, 0.34f) };
        Material metroPortalMat = MakeEmissiveMat(sh, new Color(0.16f, 0.94f, 1.0f), new Color(0.18f, 0.96f, 1.0f) * 3.8f);
        Material warmStepGlowMat = MakeEmissiveMat(sh, new Color(1.0f, 0.78f, 0.34f), new Color(1.0f, 0.72f, 0.28f) * 2.8f);

        // Stansiya oldi maydonchasi (X = 11.2 .. 24.6, Z = -100.8 .. -91.2 — yo'ldan va binolardan to'liq xoli):
        MakeStaticBox("MetroStation_Plaza", p, new Vector3(17.9f, 0.025f, -96f), new Vector3(13.4f, 0.05f, 9.6f), sidewalkMat, false);

        // Haqiqiy 3D PBR Metro bekati pavilyoni (kollaydersiz — o'yinchi ichkariga bemalol kirib boradi):
        if (subwayEntPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                p, "MetroStation_Pavilion", subwayEntPrefab,
                new Vector3(5.6f, 4.9f, 7.6f), new Vector3(13.8f, 0f, -96f), -90f,
                worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        // Kirish tepasidagi yorug' "METRO" ko'rsatkich arkasi va yon ustunlar:
        MakeStaticBox("MetroStation_PillarL", p, new Vector3(12.2f, 2.35f, -99.2f), new Vector3(0.65f, 4.7f, 0.65f), steelMat, true);
        MakeStaticBox("MetroStation_PillarR", p, new Vector3(12.2f, 2.35f, -92.8f), new Vector3(0.65f, 4.7f, 0.65f), steelMat, true);
        MakeStaticBox("MetroStation_Header", p, new Vector3(12.2f, 4.65f, -96f), new Vector3(0.85f, 0.65f, 7.1f), steelMat, false);
        MakeStaticBox("MetroStation_SignBar", p, new Vector3(11.72f, 4.65f, -96f), new Vector3(0.14f, 0.32f, 5.6f), cyanGlowMat, false);

        // Yer ostiga tushish beton vestibyuli (ochiq old eshik, 2 yon devor, tom va qorong'i tunnel og'zi):
        MakeStaticBox("MetroVestibule_WallL", p, new Vector3(20.1f, 2.35f, -99.3f), new Vector3(8.4f, 4.7f, 0.55f), wallConcreteMat, true);
        MakeStaticBox("MetroVestibule_WallR", p, new Vector3(20.1f, 2.35f, -92.7f), new Vector3(8.4f, 4.7f, 0.55f), wallConcreteMat, true);
        MakeStaticBox("MetroVestibule_Roof", p, new Vector3(20.1f, 4.72f, -96f), new Vector3(8.6f, 0.45f, 7.2f), steelMat, true);
        MakeStaticBox("MetroVestibule_BackDark", p, new Vector3(24.1f, 2.35f, -96f), new Vector3(0.45f, 4.7f, 6.6f), darkTunnelMat, true);
        MakeStaticBox("MetroVestibule_Floor", p, new Vector3(20.0f, 0.045f, -96f), new Vector3(8.0f, 0.03f, 6.1f), darkTunnelMat, false);

        // Ichkariga yo'naltiruvchi qorong'i zina chiziqlari va yon yorug'lik lenta:
        for (int s = 0; s < 4; s++)
        {
            float sx = 16.6f + s * 1.15f;
            MakeStaticBox("MetroStepBar_" + s, p, new Vector3(sx, 0.065f, -96f), new Vector3(0.55f, 0.02f, 4.6f), stepConcreteMat, false);
            MakeStaticBox("MetroStepEdge_" + s, p, new Vector3(sx - 0.28f, 0.078f, -96f), new Vector3(0.06f, 0.015f, 4.2f), warmStepGlowMat, false);
        }
        MakeStaticBox("MetroTunnel_StripL", p, new Vector3(20.1f, 3.85f, -98.95f), new Vector3(7.2f, 0.12f, 0.08f), cyanGlowMat, false);
        MakeStaticBox("MetroTunnel_StripR", p, new Vector3(20.1f, 3.85f, -93.05f), new Vector3(7.2f, 0.12f, 0.08f), cyanGlowMat, false);

        // Turniket dekoratsiyasi (faqat yon devor bo'ylab — markaziy kirish yo'li mutlaqo ochiq!):
        GameObject turnstilePrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/subway-turnstile");
        if (turnstilePrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(p, "MetroTurnstile_L", turnstilePrefab, 1.35f, new Vector3(15.8f, 0.04f, -98.4f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(p, "MetroTurnstile_R", turnstilePrefab, 1.35f, new Vector3(15.8f, 0.04f, -93.6f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        // Yer osti Metroga tushish portali halqasi (o'yinchi ichkariga yurganda Metroga tushadi):
        GameObject portalRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        portalRing.name = "MetroDescentPortalRing";
        Destroy(portalRing.GetComponent<Collider>());
        portalRing.transform.SetParent(p, false);
        portalRing.transform.localPosition = new Vector3(21.4f, 0.09f, -96f);
        portalRing.transform.localScale = new Vector3(3.2f, 0.03f, 3.2f);
        Renderer pr = portalRing.GetComponent<Renderer>();
        if (pr != null)
        {
            pr.sharedMaterial = metroPortalMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
        metroPortalRingTr = portalRing.transform;

        // Shaharning uzoq joyidan ham Metro Bekati aniq ko'rinishi uchun yengil osmonga nur ustuni:
        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beacon.name = "MetroStationBeaconBeam";
        Destroy(beacon.GetComponent<Collider>());
        beacon.transform.SetParent(p, false);
        beacon.transform.localPosition = new Vector3(17.5f, 18.5f, -96f);
        beacon.transform.localScale = new Vector3(0.28f, 14f, 0.28f);
        Renderer br = beacon.GetComponent<Renderer>();
        if (br != null)
        {
            br.sharedMaterial = cyanGlowMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;
        }
        metroBeaconBeamTr = beacon.transform;

        metroTunnelLight = CreatePointLight("MetroTunnelEntranceLight", p, new Vector3(20.6f, 3.4f, -96f), new Color(0.26f, 0.92f, 1.0f), 16f, 16f);
    }

    private GameObject SpawnFittedModel(GameObject prefab, string objName, Transform parent, Vector3 groundWorldPos, float targetHeight, float yawDeg, bool addCollider)
    {
        if (prefab == null) return null;
        GameObject holder = new GameObject(objName);
        holder.transform.SetParent(parent, true);
        holder.transform.position = groundWorldPos;
        holder.transform.rotation = Quaternion.identity;

        GameObject align = new GameObject(objName + "_Pivot");
        align.transform.SetParent(holder.transform, false);
        align.transform.localPosition = Vector3.zero;
        align.transform.localRotation = Quaternion.identity;
        align.transform.localScale = Vector3.one;

        GameObject inst = Instantiate(prefab, align.transform);
        inst.transform.localPosition = Vector3.zero;

        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; Destroy(c); }
        foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; Destroy(a); }
        foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) { l.enabled = false; Destroy(l); }

        align.transform.localRotation = RealisticPropHelper.ComputeBestHorizontalUprightRotation(inst, align.transform, false);

        Bounds finalOptBounds = default;
        bool hasFinalOpt = false;
        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            float scale = targetHeight / Mathf.Max(0.15f, b.size.y);
            align.transform.localScale = Vector3.one * scale;

            if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds fb))
            {
                align.transform.position += new Vector3(
                    groundWorldPos.x - fb.center.x,
                    groundWorldPos.y - fb.min.y,
                    groundWorldPos.z - fb.center.z);
                finalOptBounds = fb;
                hasFinalOpt = true;

                if (addCollider && TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds cb))
                {
                    Vector3 localC = holder.transform.InverseTransformPoint(cb.center);
                    Vector3 localMin = holder.transform.InverseTransformPoint(cb.min);
                    float trimmedY = Mathf.Max(0.24f, cb.size.y * 0.74f);
                    BoxCollider bc = holder.AddComponent<BoxCollider>();
                    bc.center = new Vector3(localC.x, localMin.y + trimmedY * 0.5f, localC.z);
                    bc.size = new Vector3(
                        Mathf.Max(0.24f, cb.size.x * 0.78f),
                        trimmedY,
                        Mathf.Max(0.24f, cb.size.z * 0.78f));
                }
            }
        }
        holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        if (hasFinalOpt) RealisticPropHelper.OptimizePropRendering(holder, finalOptBounds, isWorldProp: true);
        return holder;
    }

    private GameObject SpawnUprightTower(GameObject prefab, string objName, Transform parent, Vector3 groundWorldPos, float targetHeight, float yawDeg, bool addCollider)
    {
        if (prefab == null) return null;
        GameObject holder = new GameObject(objName);
        holder.transform.SetParent(parent, true);
        holder.transform.position = groundWorldPos;
        holder.transform.rotation = Quaternion.identity;

        GameObject align = new GameObject(objName + "_Pivot");
        align.transform.SetParent(holder.transform, false);
        align.transform.localPosition = Vector3.zero;
        align.transform.localRotation = Quaternion.identity;
        align.transform.localScale = Vector3.one;

        GameObject inst = Instantiate(prefab, align.transform);
        inst.transform.localPosition = Vector3.zero;

        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; Destroy(c); }
        foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; Destroy(a); }
        foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) { l.enabled = false; Destroy(l); }

        Bounds finalOptBounds = default;
        bool hasFinalOpt = false;
        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            // Yotiq import bo'lgan minora/machtalarni doimo vertikal (+Y) tiklaymiz:
            if (b.size.z > b.size.y * 1.4f && b.size.z >= b.size.x)
            {
                inst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            else if (b.size.x > b.size.y * 1.4f && b.size.x >= b.size.z)
            {
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds uprightB))
            {
                // Yuqori qism (masalan oq radar gumbazi) pastga qarab qolgan bo'lsa 180° ag'daramiz:
                Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
                if (rends != null && rends.Length >= 2)
                {
                    Renderer topPart = null;
                    float minVolume = float.MaxValue;
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (rends[r] == null) continue;
                        Bounds rb = rends[r].bounds;
                        float vol = rb.size.x * rb.size.y * rb.size.z;
                        if (vol > 0.0001f && vol < minVolume)
                        {
                            minVolume = vol;
                            topPart = rends[r];
                        }
                    }
                    if (topPart != null && topPart.bounds.center.y < uprightB.center.y - uprightB.size.y * 0.1f)
                    {
                        inst.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * inst.transform.localRotation;
                        TronEnvironmentBuilder.TryComputeExactBounds(inst, out uprightB);
                    }
                }

                float scale = targetHeight / Mathf.Max(0.4f, uprightB.size.y);
                align.transform.localScale = Vector3.one * scale;

                if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds fb))
                {
                    align.transform.position += new Vector3(
                        groundWorldPos.x - fb.center.x,
                        groundWorldPos.y - fb.min.y,
                        groundWorldPos.z - fb.center.z);
                    finalOptBounds = fb;
                    hasFinalOpt = true;

                    if (addCollider && TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds cb))
                    {
                        Vector3 localC = holder.transform.InverseTransformPoint(cb.center);
                        Vector3 localMin = holder.transform.InverseTransformPoint(cb.min);
                        float trimmedY = Mathf.Max(1.6f, cb.size.y * 0.90f);
                        BoxCollider bc = holder.AddComponent<BoxCollider>();
                        bc.center = new Vector3(localC.x, localMin.y + trimmedY * 0.5f, localC.z);
                        bc.size = new Vector3(
                            Mathf.Clamp(cb.size.x * 0.54f, 0.38f, 1.6f),
                            trimmedY,
                            Mathf.Clamp(cb.size.z * 0.54f, 0.38f, 1.6f));
                    }
                }
            }
        }
        holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        if (hasFinalOpt) RealisticPropHelper.OptimizePropRendering(holder, finalOptBounds, isWorldProp: true);
        return holder;
    }

    private void PopulateExpandedCityDistricts(
        Shader sh,
        Material asphaltMat,
        Material sidewalkMat,
        Material stripeWhiteMat,
        Material lampGlowMat)
    {
        // Yengil (<3.5 MB) haqiqiy sanoat zavod uskunalari (og'ir 12-20MB bloat modellarsiz — barqaror 60 FPS uchun):
        GameObject cranePrefab = Resources.Load<GameObject>("CityProps/PH/overhead_crane/overhead_crane_1k");
        GameObject forkliftPrefab = Resources.Load<GameObject>("CityProps/Real/forklift");
        GameObject machinePrefab = Resources.Load<GameObject>("CityProps/Real/machine");
        GameObject tableRealPrefab = Resources.Load<GameObject>("CityProps/Real/industrial_table");
        GameObject workbenchPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/wooden-workbench");
        GameObject milCratePrefab = Resources.Load<GameObject>("CityProps/PH/old_military_crate/old_military_crate_1k");
        GameObject woodCratePrefab = Resources.Load<GameObject>("CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        GameObject ammoBoxPrefab = Resources.Load<GameObject>("CityProps/PH/ammo_box/ammo_box_1k");
        GameObject barrel1Prefab = Resources.Load<GameObject>("CityProps/PH/Barrel_01/Barrel_01_1k");
        GameObject barrel3Prefab = Resources.Load<GameObject>("CityProps/PH/barrel_03/barrel_03_1k");
        GameObject redDrumPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/red-oil-drum");
        GameObject pipePhPrefab = Resources.Load<GameObject>("CityProps/PH/modular_industrial_pipes_01/modular_industrial_pipes_01_1k");
        GameObject generatorPrefab = Resources.Load<GameObject>("CityProps/PH/portable_generator/portable_generator_1k");
        GameObject compressorPrefab = Resources.Load<GameObject>("CityProps/PH/old_military_compressor/old_military_compressor_1k");
        GameObject propanePrefab = Resources.Load<GameObject>("CityProps/PH/propane_tank/propane_tank_1k");
        GameObject gasCylinderPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/industrial-gas-cylinder");
        GameObject utilityBoxPrefab = Resources.Load<GameObject>("CityProps/PH/utility_box_01/utility_box_01_1k");
        GameObject powerBoxPrefab = Resources.Load<GameObject>("CityProps/PH/power_box_01/power_box_01_1k");
        GameObject tyrePrefab = Resources.Load<GameObject>("CityProps/PH/old_tyre/old_tyre_1k");
        GameObject shippingContainerPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/shipping-container");
        GameObject pipeSectionPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/concrete-pipe-section");
        GameObject scaffoldPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/steel-scaffolding-section");
        GameObject jerseyBarrierPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/concrete-jersey-barrier", "CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k");
        GameObject streetLamp1Prefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/street_lamp_01/street_lamp_01_1k", "CityProps/Mint/double-arm-street-lamp");
        GameObject streetLamp2Prefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/double-arm-street-lamp", "CityProps/Mint/modern-led-street-light");
        GameObject fieldOfficePrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/construction-site-office-container");
        GameObject boomGatePrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/parking-boom-barrier-gate");
        GameObject lightTowerCityPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/portable-light-tower");
        GameObject controlTowerPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/airport-control-tower");
        GameObject quonsetPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/quonset-hut-garage");
        GameObject windsockPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/airport-windsock");
        GameObject fuelTankerPrefab = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/aircraft-fuel-tanker-truck");
        GameObject fuelPumpPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/modern-fuel-pump");
        GameObject jerryCanPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/red-fuel-jerry-can");
        GameObject apcPrefab = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/armored-personnel-carrier");
        GameObject armyTruckPrefab = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/army-cargo-truck");

        // Foto-PBR Zavod materiallari:
        Texture2D floorTex = Resources.Load<Texture2D>("CityTextures/metro_wet_floor") ?? Resources.Load<Texture2D>("CityTextures/arena_concrete_yard");
        Texture2D wallTex = Resources.Load<Texture2D>("CityTextures/arena_concrete_wall") ?? Resources.Load<Texture2D>("CityTextures/wall_diff");
        Texture2D wallNor = Resources.Load<Texture2D>("CityTextures/wall_nor");
        Texture2D concreteNor = Resources.Load<Texture2D>("CityTextures/concrete_nor");

        Material factoryFloorMat = new Material(sh) { color = new Color(0.84f, 0.85f, 0.87f) };
        if (floorTex != null)
        {
            factoryFloorMat.mainTexture = floorTex;
            if (factoryFloorMat.HasProperty("_BaseMap")) factoryFloorMat.SetTexture("_BaseMap", floorTex);
            factoryFloorMat.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(factoryFloorMat, concreteNor, null, new Vector2(8f, 8f), 0.72f);
        if (factoryFloorMat.HasProperty("_Metallic")) factoryFloorMat.SetFloat("_Metallic", 0.15f);
        if (factoryFloorMat.HasProperty("_Smoothness")) factoryFloorMat.SetFloat("_Smoothness", 0.42f);

        Material factoryWallConcreteMat = new Material(sh) { color = new Color(0.86f, 0.87f, 0.89f) };
        if (wallTex != null)
        {
            factoryWallConcreteMat.mainTexture = wallTex;
            if (factoryWallConcreteMat.HasProperty("_BaseMap")) factoryWallConcreteMat.SetTexture("_BaseMap", wallTex);
            factoryWallConcreteMat.SetTextureScale("_BaseMap", new Vector2(4f, 1.5f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(factoryWallConcreteMat, wallNor, null, new Vector2(4f, 1.5f), 0.82f);

        // Shom osmonini tabiiy aks ettiruvchi mat sanoat po'lat qoplamasi (qop-qora yog'li dog'siz):
        Material factorySteelMat = new Material(sh) { color = new Color(0.48f, 0.51f, 0.57f) };
        if (wallTex != null)
        {
            factorySteelMat.mainTexture = wallTex;
            if (factorySteelMat.HasProperty("_BaseMap")) factorySteelMat.SetTexture("_BaseMap", wallTex);
            factorySteelMat.SetTextureScale("_BaseMap", new Vector2(6f, 2f));
        }
        TronEnvironmentBuilder.ApplyPbrMaps(factorySteelMat, wallNor, null, new Vector2(6f, 2f), 0.26f);
        if (factorySteelMat.HasProperty("_Metallic")) factorySteelMat.SetFloat("_Metallic", 0.22f);
        if (factorySteelMat.HasProperty("_Smoothness")) factorySteelMat.SetFloat("_Smoothness", 0.28f);

        Material factoryCraneYellowMat = new Material(sh) { color = new Color(0.90f, 0.64f, 0.12f) };
        if (factoryCraneYellowMat.HasProperty("_Metallic")) factoryCraneYellowMat.SetFloat("_Metallic", 0.35f);
        if (factoryCraneYellowMat.HasProperty("_Smoothness")) factoryCraneYellowMat.SetFloat("_Smoothness", 0.44f);

        Material factorySafetyLineMat = MakeEmissiveMat(sh, new Color(0.94f, 0.72f, 0.14f), new Color(0.18f, 0.13f, 0.02f));
        Material factorySkylightMat = MakeEmissiveMat(sh, new Color(1.0f, 0.88f, 0.66f), new Color(1.0f, 0.80f, 0.48f) * 2.4f);

        districtChunks.Clear();

        // 1. Helipad yonidagi Haqiqiy Aviabaza (streamed districtChunk sifatida):
        GameObject heliChunkObj = new GameObject("District_HelipadBase");
        heliChunkObj.transform.SetParent(cityRoot.transform, false);
        heliChunkObj.transform.position = new Vector3(141f, 0f, 50f);
        districtChunks.Add(new CityDistrictChunk { Root = heliChunkObj, CenterXZ = new Vector2(132f, 52f) });

        List<GameObject> heliStatics = new List<GameObject>(4);
        MakeHallBox("HS_Pad", heliChunkObj.transform, new Vector3(0f, 0.02f, 0f), new Vector3(20f, 0.04f, 28f), asphaltMat, false, false, heliStatics);
        if (controlTowerPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "Helipad_ControlTower", controlTowerPrefab, 16.5f, new Vector3(131f, 0f, 67f), -135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (quonsetPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(heliChunkObj.transform, "Helipad_QuonsetHangar", quonsetPrefab, new Vector3(11.5f, 5.4f, 15.5f), new Vector3(144f, 0f, 56f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (windsockPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "Helipad_Windsock", windsockPrefab, 4.4f, new Vector3(124.5f, 0f, 41.5f), 45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (lightTowerCityPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "Helipad_FloodTowerL", lightTowerCityPrefab, 5.2f, new Vector3(103.5f, 0f, 62.5f), 135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "Helipad_FloodTowerR", lightTowerCityPrefab, 5.2f, new Vector3(124.5f, 0f, 62.5f), -135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        if (fuelTankerPrefab != null) RealisticPropHelper.SpawnFittedVehicleByLength(heliChunkObj.transform, "Helipad_FuelTanker", fuelTankerPrefab, 8.8f, new Vector3(136f, 0f, 42f), -45f, worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.4f);
        if (compressorPrefab != null) SpawnFittedModel(compressorPrefab, "HS_Compressor", heliChunkObj.transform, new Vector3(144f, 0f, 44f), 1.95f, 0f, true);
        if (generatorPrefab != null) SpawnFittedModel(generatorPrefab, "HS_Generator", heliChunkObj.transform, new Vector3(136f, 0f, 46.5f), 1.45f, 0f, true);
        if (streetLamp2Prefab != null)
        {
            GameObject hsLamp = SpawnFittedModel(streetLamp2Prefab, "HS_Lamp", heliChunkObj.transform, new Vector3(134f, 0f, 50f), 4.8f, -90f, true);
            AttachStreetLampGlow(hsLamp, lampGlowMat, isDoubleArm: true);
        }
        if (barrel1Prefab != null) SpawnFittedModel(barrel1Prefab, "HS_Drum1", heliChunkObj.transform, new Vector3(142f, 0f, 49f), 1.05f, 25f, true);
        if (barrel3Prefab != null) SpawnFittedModel(barrel3Prefab, "HS_Drum2", heliChunkObj.transform, new Vector3(143.5f, 0f, 49.8f), 1.05f, 110f, true);
        if (propanePrefab != null) SpawnFittedModel(propanePrefab, "HS_Propane", heliChunkObj.transform, new Vector3(138f, 0f, 55f), 1.45f, 45f, true);
        if (fuelPumpPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "HS_FuelPump", fuelPumpPrefab, 2.25f, new Vector3(139.5f, 0f, 52.5f), -90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (jerryCanPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(heliChunkObj.transform, "HS_JerryCan", jerryCanPrefab, 0.56f, new Vector3(141.2f, 0f, 51.8f), 25f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        TronEnvironmentBuilder.CombineStaticBatchSafely(heliStatics, heliChunkObj);

        // 2. KATTA ZAVOD MAJMUASI: 4 ta ulkan ichiga kiriladigan / mashina kiradigan sanoat sexi (Har bir kvadrantda):
        // Sex #1 (Janubiy-G'arbiy -44, -44): CNC & Dastgohlar Sexi
        GameObject hallSW = BuildGiantFactoryHall(
            "ZavodHall_SW_MachineShop", new Vector3(-44f, 0f, -44f),
            doorTowardPlusX: true, doorTowardPlusZ: true,
            factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factoryCraneYellowMat, factorySafetyLineMat, factorySkylightMat);
        Vector3 swC = hallSW.transform.position;
        if (machinePrefab != null)
        {
            SpawnFittedModel(machinePrefab, "SW_CNC_1", hallSW.transform, swC + new Vector3(-13f, 0.04f, -12f), 2.5f, 90f, true);
            SpawnFittedModel(machinePrefab, "SW_CNC_2", hallSW.transform, swC + new Vector3(-13f, 0.04f,  12f), 2.5f, 90f, true);
            SpawnFittedModel(machinePrefab, "SW_CNC_3", hallSW.transform, swC + new Vector3( 12f, 0.04f, -13f), 2.5f, 180f, true);
        }
        if (workbenchPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(hallSW.transform, "SW_Bench_1", workbenchPrefab, new Vector3(2.4f, 0.95f, 1.0f), swC + new Vector3(-12f, 0.04f, 0f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (tableRealPrefab != null) SpawnFittedModel(tableRealPrefab, "SW_Table_1", hallSW.transform, swC + new Vector3(-4f, 0.04f, -14f), 0.92f, 0f, true);
        if (forkliftPrefab != null) SpawnFittedModel(forkliftPrefab, "SW_Forklift", hallSW.transform, swC + new Vector3(-7.5f, 0.04f, 11.5f), 2.5f, 135f, true);
        if (cranePrefab != null) SpawnFittedModel(cranePrefab, "SW_JibCrane", hallSW.transform, swC + new Vector3(13f, 0.04f, 13f), 5.6f, -135f, true);
        if (scaffoldPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(hallSW.transform, "SW_Scaffold", scaffoldPrefab, new Vector3(2.4f, 4.4f, 2.0f), swC + new Vector3(-17.5f, 0.04f, -17f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (compressorPrefab != null) SpawnFittedModel(compressorPrefab, "SW_Comp", hallSW.transform, swC + new Vector3(-17f, 0.04f, 17f), 2.0f, 45f, true);
        if (woodCratePrefab != null) SpawnFittedModel(woodCratePrefab, "SW_Crate1", hallSW.transform, swC + new Vector3(14f, 0.04f, -17f), 1.08f, 15f, true);
        if (barrel1Prefab != null) SpawnFittedModel(barrel1Prefab, "SW_Drum1", hallSW.transform, swC + new Vector3(17f, 0.04f, 16f), 1.05f, 40f, true);
        SpawnFactoryBioGenerator(hallSW.transform, "FactoryGen_SW", swC + new Vector3(6f, 0f, 0f), sh);

        // Sex #2 (Janubiy-Sharqiy +44, -44): Yuk & Konteynerlar Ombori
        GameObject hallSE = BuildGiantFactoryHall(
            "ZavodHall_SE_Warehouse", new Vector3(44f, 0f, -44f),
            doorTowardPlusX: false, doorTowardPlusZ: true,
            factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factoryCraneYellowMat, factorySafetyLineMat, factorySkylightMat);
        Vector3 seC = hallSE.transform.position;
        if (shippingContainerPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(hallSE.transform, "SE_Container_1", shippingContainerPrefab, new Vector3(2.6f, 2.7f, 6.2f), seC + new Vector3(-13f, 0.04f, -13f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(hallSE.transform, "SE_Container_2", shippingContainerPrefab, new Vector3(2.6f, 2.7f, 6.2f), seC + new Vector3( 13f, 0.04f, -13f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(hallSE.transform, "SE_Container_3", shippingContainerPrefab, new Vector3(2.6f, 2.7f, 6.2f), seC + new Vector3( 14f, 0.04f,  13f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        if (forkliftPrefab != null) SpawnFittedModel(forkliftPrefab, "SE_Forklift", hallSE.transform, seC + new Vector3(-9f, 0.04f, 11f), 2.5f, 35f, true);
        if (pipeSectionPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(hallSE.transform, "SE_Pipes", pipeSectionPrefab, 2.4f, seC + new Vector3(-16f, 0.04f, 15f), 0f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        if (milCratePrefab != null) SpawnFittedModel(milCratePrefab, "SE_MilCrate1", hallSE.transform, seC + new Vector3(-16f, 0.04f, -18f), 1.08f, 25f, true);
        if (woodCratePrefab != null) SpawnFittedModel(woodCratePrefab, "SE_WoodCrate1", hallSE.transform, seC + new Vector3(-13.8f, 0.04f, -18f), 1.08f, 0f, true);
        if (ammoBoxPrefab != null) SpawnFittedModel(ammoBoxPrefab, "SE_Ammo", hallSE.transform, seC + new Vector3(10f, 0.04f, 17f), 0.55f, 12f, true);
        if (powerBoxPrefab != null) SpawnFittedModel(powerBoxPrefab, "SE_PowerBox", hallSE.transform, seC + new Vector3(18f, 0.04f, 0f), 1.55f, -90f, true);
        if (barrel3Prefab != null) SpawnFittedModel(barrel3Prefab, "SE_Drum", hallSE.transform, seC + new Vector3(17f, 0.04f, -17f), 1.05f, 95f, true);

        // Sex #3 (Shimoliy-G'arbiy -44, +44): Energetika, Quvurlar & Generator Sexi
        GameObject hallNW = BuildGiantFactoryHall(
            "ZavodHall_NW_PowerWorkshop", new Vector3(-44f, 0f, 44f),
            doorTowardPlusX: true, doorTowardPlusZ: false,
            factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factoryCraneYellowMat, factorySafetyLineMat, factorySkylightMat);
        Vector3 nwC = hallNW.transform.position;
        if (pipePhPrefab != null)
        {
            SpawnFittedModel(pipePhPrefab, "NW_Pipes_1", hallNW.transform, nwC + new Vector3(-13f, 0.04f, -12f), 2.5f, 0f, true);
            SpawnFittedModel(pipePhPrefab, "NW_Pipes_2", hallNW.transform, nwC + new Vector3(-13f, 0.04f,  12f), 2.5f, 90f, true);
        }
        if (propanePrefab != null)
        {
            SpawnFittedModel(propanePrefab, "NW_Tank_1", hallNW.transform, nwC + new Vector3(14f, 0.04f, 13f), 1.75f, 45f, true);
            SpawnFittedModel(propanePrefab, "NW_Tank_2", hallNW.transform, nwC + new Vector3(17f, 0.04f, 13f), 1.75f, 45f, true);
        }
        if (generatorPrefab != null) SpawnFittedModel(generatorPrefab, "NW_Gen_1", hallNW.transform, nwC + new Vector3(-16f, 0.04f, 0f), 1.60f, 90f, true);
        if (compressorPrefab != null) SpawnFittedModel(compressorPrefab, "NW_Comp_1", hallNW.transform, nwC + new Vector3(14f, 0.04f, -14f), 2.0f, -135f, true);
        if (machinePrefab != null) SpawnFittedModel(machinePrefab, "NW_Turbine", hallNW.transform, nwC + new Vector3(-14f, 0.04f, 17f), 2.5f, 180f, true);
        if (gasCylinderPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(hallNW.transform, "NW_GasCyl", gasCylinderPrefab, 1.55f, nwC + new Vector3(17.5f, 0.04f, -11f), 0f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (scaffoldPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(hallNW.transform, "NW_Scaffold", scaffoldPrefab, new Vector3(2.4f, 4.4f, 2.0f), nwC + new Vector3(-17.5f, 0.04f, 16f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (jerryCanPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(hallNW.transform, "NW_JerryCan", jerryCanPrefab, 0.56f, nwC + new Vector3(16.5f, 0.04f, -15f), 25f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);

        // Sex #4 (Shimoliy-Sharqiy +44, +44): Zirhli Texnika Ta'mirlash Angari
        GameObject hallNE = BuildGiantFactoryHall(
            "ZavodHall_NE_VehicleHangar", new Vector3(44f, 0f, 44f),
            doorTowardPlusX: false, doorTowardPlusZ: false,
            factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factoryCraneYellowMat, factorySafetyLineMat, factorySkylightMat);
        Vector3 neC = hallNE.transform.position;
        if (apcPrefab != null) RealisticPropHelper.SpawnFittedVehicleByLength(hallNE.transform, "NE_RepairAPC", apcPrefab, 8.2f, neC + new Vector3(-11f, 0.04f, 11f), 145f, worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.3f);
        if (armyTruckPrefab != null) RealisticPropHelper.SpawnFittedVehicleByLength(hallNE.transform, "NE_RepairTruck", armyTruckPrefab, 8.0f, neC + new Vector3(12f, 0.04f, -11f), -45f, worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.3f);
        if (forkliftPrefab != null) SpawnFittedModel(forkliftPrefab, "NE_Forklift", hallNE.transform, neC + new Vector3(13f, 0.04f, 13f), 2.5f, -145f, true);
        if (workbenchPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(hallNE.transform, "NE_Bench", workbenchPrefab, new Vector3(2.4f, 0.95f, 1.0f), neC + new Vector3(17.5f, 0.04f, 0f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (scaffoldPrefab != null) RealisticPropHelper.SpawnFittedHorizontal(hallNE.transform, "NE_GantryScaffold", scaffoldPrefab, new Vector3(2.4f, 4.4f, 2.0f), neC + new Vector3(-17f, 0.04f, -15f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (tyrePrefab != null)
        {
            SpawnFittedModel(tyrePrefab, "NE_Tyre1", hallNE.transform, neC + new Vector3(17f, 0.04f, 5f), 0.78f, 0f, true);
            SpawnFittedModel(tyrePrefab, "NE_Tyre2", hallNE.transform, neC + new Vector3(17f, 0.04f, 6.2f), 0.78f, 35f, true);
        }
        if (fuelPumpPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(hallNE.transform, "NE_FuelPump", fuelPumpPrefab, 2.2f, neC + new Vector3(-17.5f, 0.04f, 16f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        if (redDrumPrefab != null) RealisticPropHelper.SpawnFittedByMaxDim(hallNE.transform, "NE_RedDrum", redDrumPrefab, 1.05f, neC + new Vector3(-17.5f, 0.04f, 14f), 20f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        SpawnFactoryBioGenerator(hallNE.transform, "FactoryGen_NE", neC + new Vector3(-6f, 0f, 0f), sh);

        // 3. Zavod Bosh Darvozasi (Janubiy shoh ko'chada z = -84m, yo'l to'silmagan holda):
        BuildFactoryMainGate(
            new Vector3(0f, 0f, -84f),
            factoryWallConcreteMat, factorySteelMat, factoryCraneYellowMat, factorySafetyLineMat,
            fieldOfficePrefab, boomGatePrefab, lightTowerCityPrefab);

        // 4. Harbiy garnizon va Aloqa postlari ustiga yengil Sanoat Angar Soyabonlari (yo'l kesishmalaridan chetda, districtChunks bilan streamed):
        BuildFactoryOutpostCanopy("District_Canopy_EastGarrison", new Vector3(184f, 0f, -98f), 20f, 18f, factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factorySteelMat);
        BuildFactoryOutpostCanopy("District_Canopy_SouthGarrison", new Vector3(-98f, 0f, -184f), 20f, 18f, factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factorySteelMat);
        BuildFactoryOutpostCanopy("District_Canopy_WestRelay", new Vector3(-92.5f, 0f, 92.5f), 18f, 18f, factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factorySteelMat);
        BuildFactoryOutpostCanopy("District_Canopy_IntelServer", new Vector3(-180.5f, 0f, 14.5f), 18f, 18f, factoryFloorMat, factoryWallConcreteMat, factorySteelMat, factorySteelMat);

        // 5. Agar Unity Scene'da "MyCity_Buildings" ichiga o'zingiz binolar joylagan bo'lsangiz, kod-binolar avtomatik o'chiriladi:
        if (!usingManualSceneBuildings)
        {
            OpenCityRealDistrictsPopulator.PopulateAllRealDistricts(
                cityRoot.transform,
                (chunkRoot, centerXZ) => districtChunks.Add(new CityDistrictChunk { Root = chunkRoot, CenterXZ = centerXZ }));
        }
        else if (manualCityBuildingsRoot != null)
        {
            RegisterManualCityStreamingChunks(manualCityBuildingsRoot.transform);
        }
        UpdateDistrictStreaming(true);
    }

    private void RegisterManualCityStreamingChunks(Transform manualRoot)
    {
        if (manualRoot == null) return;
        for (int i = 0; i < manualRoot.childCount; i++)
        {
            Transform ch = manualRoot.GetChild(i);
            if (ch == null) continue;
            string n = ch.name;
            bool isStreamableChunk = n.StartsWith("Props_") || n.StartsWith("Civic_") || n.StartsWith("Landmark_") ||
                                     n.StartsWith("Residential_") || n.EndsWith("_Details");
            if (!isStreamableChunk) continue;
            if (TronEnvironmentBuilder.TryComputeExactBounds(ch.gameObject, out Bounds b))
            {
                districtChunks.Add(new CityDistrictChunk
                {
                    Root = ch.gameObject,
                    CenterXZ = new Vector2(b.center.x, b.center.z)
                });
            }
        }
    }

    public static GameObject FindSceneRootByName(string rootName)
    {
        UnityEngine.SceneManagement.Scene sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!sc.IsValid()) return null;
        GameObject[] roots = sc.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == rootName) return roots[i];
        }
        return null;
    }

    private static void EnsureCollidersOnManualCityObjects(Transform root)
    {
        if (root == null) return;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null || !child.gameObject.activeSelf) continue;
            if (child.GetComponent<Collider>() != null) continue;

            // Guruh papkalarini (Props_, Civic_, Residential_, va h.k.) bitta ulkan qutiga o'ramasdan ichiga kiramiz:
            bool hasOwnMesh = child.GetComponent<MeshRenderer>() != null;
            bool isGroupContainer = !hasOwnMesh && child.childCount > 1 &&
                (child.name.StartsWith("Props_") || child.name.StartsWith("Civic_") ||
                 child.name.StartsWith("Landmark_") || child.name.StartsWith("Residential_") ||
                 child.name.EndsWith("_Details") || child.name.StartsWith("District_"));
            if (isGroupContainer)
            {
                EnsureCollidersOnManualCityObjects(child);
                continue;
            }

            if (child.GetComponentInChildren<Collider>(true) != null) continue;
            if (child.GetComponentInChildren<MeshRenderer>(true) == null) continue;

            // Burilgan uylar/obyektlarda ko'rinmas burchak devor chiqmasligi uchun o'z mahalliy o'qida hisoblaymiz:
            Quaternion savedRot = child.rotation;
            child.rotation = Quaternion.identity;
            bool gotBounds = TronEnvironmentBuilder.TryComputeExactBounds(child.gameObject, out Bounds b);
            if (gotBounds && b.size.x <= 95f && b.size.z <= 95f)
            {
                Vector3 localC = child.InverseTransformPoint(b.center);
                Vector3 localMin = child.InverseTransformPoint(b.min);
                Vector3 ls = child.lossyScale;
                float sx = Mathf.Max(0.01f, Mathf.Abs(ls.x));
                float sy = Mathf.Max(0.01f, Mathf.Abs(ls.y));
                float sz = Mathf.Max(0.01f, Mathf.Abs(ls.z));
                bool lowCover = b.size.y <= 2.35f;
                float horizMul = lowCover ? 0.78f : 0.85f;
                float vertMul = lowCover ? 0.74f : 0.88f;
                float trimmedLocalY = Mathf.Max(0.2f, (b.size.y * vertMul) / sy);

                BoxCollider bc = child.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(localC.x, localMin.y + trimmedLocalY * 0.5f, localC.z);
                bc.size = new Vector3(
                    Mathf.Max(0.2f, (b.size.x * horizMul) / sx),
                    trimmedLocalY,
                    Mathf.Max(0.2f, (b.size.z * horizMul) / sz));
            }
            child.rotation = savedRot;
        }
    }

    private GameObject BuildGiantFactoryHall(
        string hallName,
        Vector3 center,
        bool doorTowardPlusX,
        bool doorTowardPlusZ,
        Material floorMat,
        Material concreteWallMat,
        Material steelMat,
        Material yellowSteelMat,
        Material safetyLineMat,
        Material skylightMat)
    {
        GameObject hall = new GameObject("District_" + hallName);
        hall.transform.SetParent(cityRoot.transform, false);
        hall.transform.position = center;
        districtChunks.Add(new CityDistrictChunk { Root = hall, CenterXZ = new Vector2(center.x, center.z) });

        List<GameObject> statics = new List<GameObject>(48);
        Transform p = hall.transform;

        const float halfX = 23f;
        const float halfZ = 24f;
        const float hallH = 13.5f;
        const float dadoH = 4.6f;
        const float wallThick = 0.65f;
        const float doorHalf = 8.0f; // 16m keng eshik — tank/Kamaz/o'yinchi bemalol kiradi
        const float doorH = 7.6f;

        // Pol va xavfsizlik yo'lak chiziqlari:
        MakeHallBox("Floor", p, new Vector3(0f, 0.02f, 0f), new Vector3(halfX * 2f, 0.04f, halfZ * 2f), floorMat, false, false, statics);
        MakeHallBox("AisleStripeL", p, new Vector3(-doorHalf, 0.046f, 0f), new Vector3(0.24f, 0.01f, halfZ * 2f - 2f), safetyLineMat, false, false, statics);
        MakeHallBox("AisleStripeR", p, new Vector3( doorHalf, 0.046f, 0f), new Vector3(0.24f, 0.01f, halfZ * 2f - 2f), safetyLineMat, false, false, statics);

        // 4 tomon devorlari (ochiq darvozalar + yuqori yorug' deraza qatorlari bilan):
        BuildFactoryWallWithBayDoor(p, "SouthWall", -halfZ, true, true, halfX, dadoH, hallH, wallThick, 7.0f, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);
        BuildFactoryWallWithBayDoor(p, "NorthWall",  halfZ, true, true, halfX, dadoH, hallH, wallThick, 7.0f, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);

        if (doorTowardPlusX)
        {
            BuildFactoryWallWithBayDoor(p, "EastWall",  halfX, false, true, halfZ, dadoH, hallH, wallThick, doorHalf, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);
            BuildFactoryWallWithBayDoor(p, "WestWall", -halfX, false, false, halfZ, dadoH, hallH, wallThick, doorHalf, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);
        }
        else
        {
            BuildFactoryWallWithBayDoor(p, "WestWall", -halfX, false, true, halfZ, dadoH, hallH, wallThick, doorHalf, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);
            BuildFactoryWallWithBayDoor(p, "EastWall",  halfX, false, false, halfZ, dadoH, hallH, wallThick, doorHalf, doorH, concreteWallMat, steelMat, yellowSteelMat, skylightMat, statics);
        }

        // Ikki yon tom yopma + markaziy 8m ochiq quyosh/havo tuynugi + po'lat fermalar + ko'prikli sariq kran:
        const float wingW = halfX - 4.0f; // 19m chap + 19m o'ng tom qanotlari -> o'rtada 8m keng osmon yorug'ligi
        MakeHallBox("RoofWingL", p, new Vector3(-4.0f - wingW * 0.5f, hallH - 0.2f, 0f), new Vector3(wingW, 0.4f, halfZ * 2f + 0.6f), steelMat, false, true, statics);
        MakeHallBox("RoofWingR", p, new Vector3( 4.0f + wingW * 0.5f, hallH - 0.2f, 0f), new Vector3(wingW, 0.4f, halfZ * 2f + 0.6f), steelMat, false, true, statics);

        for (float tz = -18f; tz <= 18f; tz += 12f)
        {
            MakeHallBox("ColumnL_" + tz, p, new Vector3(-halfX + 0.65f, hallH * 0.5f, tz), new Vector3(0.65f, hallH, 0.65f), steelMat, true, false, statics);
            MakeHallBox("ColumnR_" + tz, p, new Vector3( halfX - 0.65f, hallH * 0.5f, tz), new Vector3(0.65f, hallH, 0.65f), steelMat, true, false, statics);
            MakeHallBox("RoofTruss_" + tz, p, new Vector3(0f, hallH - 1.1f, tz), new Vector3(halfX * 2f - 1.2f, 0.55f, 0.55f), steelMat, false, true, statics);
        }

        // Ko'prikli sariq zavod krani (har bir sex ichida haqiqiy sanoat ko'rinishi beradi):
        float craneZ = doorTowardPlusZ ? -6f : 6f;
        MakeHallBox("CraneRailL", p, new Vector3(-halfX + 1.15f, 9.6f, 0f), new Vector3(0.35f, 0.45f, halfZ * 2f - 2f), yellowSteelMat, false, false, statics);
        MakeHallBox("CraneRailR", p, new Vector3( halfX - 1.15f, 9.6f, 0f), new Vector3(0.35f, 0.45f, halfZ * 2f - 2f), yellowSteelMat, false, false, statics);
        MakeHallBox("OverheadCraneBridge", p, new Vector3(0f, 10.15f, craneZ), new Vector3(halfX * 2f - 2.0f, 0.85f, 1.1f), yellowSteelMat, false, true, statics);
        MakeHallBox("OverheadCraneTrolley", p, new Vector3(4.5f, 9.45f, craneZ), new Vector3(2.2f, 0.9f, 1.6f), steelMat, false, false, statics);

        TronEnvironmentBuilder.CombineStaticBatchSafely(statics, hall);
        return hall;
    }

    private void BuildFactoryWallWithBayDoor(
        Transform p,
        string prefix,
        float coordOffset,
        bool isZWall,
        bool hasDoor,
        float wallHalfSpan,
        float dadoH,
        float totalH,
        float thick,
        float doorHalfSpan,
        float doorH,
        Material concreteMat,
        Material steelMat,
        Material yellowMat,
        Material skylightMat,
        List<GameObject> statics)
    {
        float upperH = totalH - dadoH;
        float glassY = totalH - 2.6f;

        if (!hasDoor)
        {
            Vector3 cDado = isZWall ? new Vector3(0f, dadoH * 0.5f, coordOffset) : new Vector3(coordOffset, dadoH * 0.5f, 0f);
            Vector3 sDado = isZWall ? new Vector3(wallHalfSpan * 2f, dadoH, thick) : new Vector3(thick, dadoH, wallHalfSpan * 2f);
            MakeHallBox(prefix + "_Dado", p, cDado, sDado, concreteMat, true, true, statics);

            Vector3 cUpper = isZWall ? new Vector3(0f, dadoH + upperH * 0.5f, coordOffset) : new Vector3(coordOffset, dadoH + upperH * 0.5f, 0f);
            Vector3 sUpper = isZWall ? new Vector3(wallHalfSpan * 2f, upperH, thick * 0.85f) : new Vector3(thick * 0.85f, upperH, wallHalfSpan * 2f);
            MakeHallBox(prefix + "_Upper", p, cUpper, sUpper, steelMat, true, false, statics);

            Vector3 sGlass = isZWall ? new Vector3(wallHalfSpan * 1.65f, 1.4f, thick + 0.08f) : new Vector3(thick + 0.08f, 1.4f, wallHalfSpan * 1.65f);
            Vector3 cGlass = isZWall ? new Vector3(0f, glassY, coordOffset) : new Vector3(coordOffset, glassY, 0f);
            MakeHallBox(prefix + "_Glass", p, cGlass, sGlass, skylightMat, false, false, statics);
            return;
        }

        float wingSpan = Mathf.Max(2f, wallHalfSpan - doorHalfSpan);
        float wingMid = doorHalfSpan + wingSpan * 0.5f;
        for (int side = -1; side <= 1; side += 2)
        {
            float m = side * wingMid;
            string sName = side < 0 ? "_L" : "_R";
            Vector3 cDado = isZWall ? new Vector3(m, dadoH * 0.5f, coordOffset) : new Vector3(coordOffset, dadoH * 0.5f, m);
            Vector3 sDado = isZWall ? new Vector3(wingSpan, dadoH, thick) : new Vector3(thick, dadoH, wingSpan);
            MakeHallBox(prefix + sName + "_Dado", p, cDado, sDado, concreteMat, true, true, statics);

            Vector3 cUp = isZWall ? new Vector3(m, dadoH + upperH * 0.5f, coordOffset) : new Vector3(coordOffset, dadoH + upperH * 0.5f, m);
            Vector3 sUp = isZWall ? new Vector3(wingSpan, upperH, thick * 0.85f) : new Vector3(thick * 0.85f, upperH, wingSpan);
            MakeHallBox(prefix + sName + "_Upper", p, cUp, sUp, steelMat, true, false, statics);
        }

        float lintelH = totalH - doorH;
        Vector3 cLintel = isZWall ? new Vector3(0f, doorH + lintelH * 0.5f, coordOffset) : new Vector3(coordOffset, doorH + lintelH * 0.5f, 0f);
        Vector3 sLintel = isZWall ? new Vector3(doorHalfSpan * 2f, lintelH, thick * 0.9f) : new Vector3(thick * 0.9f, lintelH, doorHalfSpan * 2f);
        MakeHallBox(prefix + "_Lintel", p, cLintel, sLintel, steelMat, true, true, statics);

        Vector3 cTrim = isZWall ? new Vector3(0f, doorH + 0.16f, coordOffset) : new Vector3(coordOffset, doorH + 0.16f, 0f);
        Vector3 sTrim = isZWall ? new Vector3(doorHalfSpan * 2f + 0.4f, 0.32f, thick + 0.16f) : new Vector3(thick + 0.16f, 0.32f, doorHalfSpan * 2f + 0.4f);
        MakeHallBox(prefix + "_DoorTrim", p, cTrim, sTrim, yellowMat, false, false, statics);
    }

    private void BuildFactoryMainGate(
        Vector3 gatePos,
        Material concreteMat,
        Material steelMat,
        Material yellowMat,
        Material safetyLineMat,
        GameObject guardhousePrefab,
        GameObject boomGatePrefab,
        GameObject lightTowerPrefab)
    {
        GameObject gateRoot = new GameObject("District_ZavodMainGate");
        gateRoot.transform.SetParent(cityRoot.transform, false);
        gateRoot.transform.position = gatePos;
        districtChunks.Add(new CityDistrictChunk { Root = gateRoot, CenterXZ = new Vector2(gatePos.x, gatePos.z) });

        List<GameObject> statics = new List<GameObject>(16);
        Transform p = gateRoot.transform;

        MakeHallBox("GatePierL", p, new Vector3(-11.5f, 4.2f, 0f), new Vector3(2.2f, 8.4f, 2.2f), concreteMat, true, true, statics);
        MakeHallBox("GatePierR", p, new Vector3( 11.5f, 4.2f, 0f), new Vector3(2.2f, 8.4f, 2.2f), concreteMat, true, true, statics);
        MakeHallBox("GateGantryBeam", p, new Vector3(0f, 8.8f, 0f), new Vector3(25.8f, 1.4f, 1.8f), steelMat, false, true, statics);
        MakeHallBox("GateGantryStripe", p, new Vector3(0f, 7.95f, 0f), new Vector3(22.0f, 0.28f, 1.95f), safetyLineMat, false, false, statics);

        if (guardhousePrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(p, "GateGuardhouse", guardhousePrefab, new Vector3(5.6f, 2.9f, 2.8f), gatePos + new Vector3(-16.2f, 0f, -1.5f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        if (boomGatePrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(p, "GateBoomL", boomGatePrefab, 3.6f, gatePos + new Vector3(-11.4f, 0f, -2.0f), 0f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        if (lightTowerPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(p, "GateFloodTower", lightTowerPrefab, 5.2f, gatePos + new Vector3(14.5f, 0f, -2.0f), -135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        TronEnvironmentBuilder.CombineStaticBatchSafely(statics, gateRoot);
    }

    private void BuildFactoryOutpostCanopy(
        string chunkName,
        Vector3 center,
        float spanX,
        float spanZ,
        Material floorMat,
        Material concreteMat,
        Material steelMat,
        Material yellowMat)
    {
        GameObject canopy = new GameObject(chunkName);
        canopy.transform.SetParent(cityRoot.transform, false);
        canopy.transform.position = center;
        districtChunks.Add(new CityDistrictChunk { Root = canopy, CenterXZ = new Vector2(center.x, center.z) });

        List<GameObject> statics = new List<GameObject>(16);
        Transform p = canopy.transform;
        float hx = spanX * 0.5f - 1.2f;
        float hz = spanZ * 0.5f - 1.2f;
        const float h = 7.4f;

        MakeHallBox("CanopyPad", p, new Vector3(0f, 0.02f, 0f), new Vector3(spanX, 0.04f, spanZ), floorMat, false, false, statics);
        MakeHallBox("CanopyRoof", p, new Vector3(0f, h, 0f), new Vector3(spanX + 1.0f, 0.45f, spanZ + 1.0f), steelMat, false, true, statics);
        MakeHallBox("CanopyTrim", p, new Vector3(0f, h - 0.35f, 0f), new Vector3(spanX + 1.2f, 0.25f, spanZ + 1.2f), yellowMat, false, false, statics);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                MakeHallBox($"CanopyPillar_{sx}_{sz}", p, new Vector3(sx * hx, h * 0.5f, sz * hz), new Vector3(0.75f, h, 0.75f), concreteMat, true, false, statics);
            }
        }
        TronEnvironmentBuilder.CombineStaticBatchSafely(statics, canopy);
    }

    private static GameObject MakeHallBox(
        string name,
        Transform parent,
        Vector3 localPos,
        Vector3 scale,
        Material mat,
        bool collider,
        bool castShadows,
        List<GameObject> localBatch)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = localPos;
        o.transform.localScale = scale;
        if (!collider)
        {
            Collider c = o.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        Renderer r = o.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        localBatch?.Add(o);
        return o;
    }

    private void UpdateDistrictStreaming(bool force)
    {
        Vector3 refPos = playerTransform != null
            ? playerTransform.position
            : (playerCamera != null ? playerCamera.transform.position : Vector3.zero);
        bool flying = FlyableHelicopterController.ActiveFlyingInstance != null;
        float radius = flying ? 580f : 360f;
        float radiusSq = radius * radius;

        for (int i = 0; i < districtChunks.Count; i++)
        {
            CityDistrictChunk chunk = districtChunks[i];
            if (chunk.Root == null) continue;
            float dx = chunk.CenterXZ.x - refPos.x;
            float dz = chunk.CenterXZ.y - refPos.z;
            bool wantActive = (dx * dx + dz * dz) <= radiusSq;
            if (force || chunk.Root.activeSelf != wantActive)
            {
                chunk.Root.SetActive(wantActive);
            }
        }

        // Uzoqdagi zombilar, askarlar va dronlarni Animator/Physics yukidan bo'shatish (60 FPS uchun):
        // MUHIM: O'lgan askar yoki zombi to'liq yerga qulab tushmaguncha (IsCorpseSettled == false) streaming orqali muzlatilmaydi!
        float aiRadius = flying ? 85f : 50f;
        float aiRadiusSq = aiRadius * aiRadius;
        float corpseRadiusSq = 34f * 34f;
        float droneRadius = flying ? 130f : 74f;
        float droneRadiusSq = droneRadius * droneRadius;

        CullMonsterList(cityMonsters, refPos, aiRadiusSq, corpseRadiusSq);
        CullMonsterList(roamingMonsters, refPos, aiRadiusSq, corpseRadiusSq);
        LabMonsterAgent.ApplyCrowdShadowLod(cityMonsters, roamingMonsters, refPos, 14f, 20f, 2);

        for (int i = 0; i < cityBots.Count; i++)
        {
            ArenaBotAgent bot = cityBots[i];
            if (bot == null) continue;
            Vector3 p = bot.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            float dSq = dx * dx + dz * dz;
            bool near = bot.IsDead ? (!bot.IsCorpseSettled || dSq <= corpseRadiusSq) : dSq <= aiRadiusSq;
            bot.SetZoneStreamingActive(near);
        }
        ArenaBotAgent.ApplyCrowdDetailLod(cityBots, refPos, 15f, 2, 18f, 3);

        for (int i = 0; i < cityDrones.Count; i++)
        {
            FlyingCombatDrone d = cityDrones[i];
            if (d == null) continue;
            Vector3 p = d.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            d.SetZoneStreamingActive((dx * dx + dz * dz) <= droneRadiusSq);
        }

        float turretRadius = flying ? 230f : 64f;
        float turretRadiusSq = turretRadius * turretRadius;
        for (int i = 0; i < cityTurrets.Count; i++)
        {
            AutomatedSentryTurret t = cityTurrets[i];
            if (t == null || t.IsDestroyed) continue;
            Vector3 p = t.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            t.SetZoneStreamingActive((dx * dx + dz * dz) <= turretRadiusSq);
        }

        for (int i = 0; i < citySamTurrets.Count; i++)
        {
            AutomatedSentryTurret t = citySamTurrets[i];
            if (t == null || t.IsDestroyed) continue;
            Vector3 p = t.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            t.SetZoneStreamingActive((dx * dx + dz * dz) <= turretRadiusSq);
        }
    }

    private static void CullMonsterList(List<LabMonsterAgent> list, Vector3 refPos, float aiRadiusSq, float corpseRadiusSq)
    {
        for (int i = 0; i < list.Count; i++)
        {
            LabMonsterAgent m = list[i];
            if (m == null) continue;
            Vector3 p = m.transform.position;
            float dx = p.x - refPos.x;
            float dz = p.z - refPos.z;
            float dSq = dx * dx + dz * dz;
            bool near = m.IsDead ? (!m.IsCorpseSettled || dSq <= corpseRadiusSq) : dSq <= aiRadiusSq;
            m.SetZoneStreamingActive(near);
        }
    }

    private void InstantiateStaticProp(GameObject prefab, Transform parent, Vector3 localPos, float scaleFactor, float yawDeg)
    {
        if (prefab == null) return;
        GameObject inst = Instantiate(prefab, parent);
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one * scaleFactor;
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; Destroy(c); }
        foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; Destroy(a); }
        foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) { l.enabled = false; Destroy(l); }
        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);

        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            Vector3 localC = inst.transform.InverseTransformPoint(b.center);
            Vector3 localMin = inst.transform.InverseTransformPoint(b.min);
            float trimmedY = Mathf.Max(0.26f, (b.size.y * 0.74f) / Mathf.Max(0.1f, inst.transform.lossyScale.y));
            BoxCollider bc = inst.AddComponent<BoxCollider>();
            bc.center = new Vector3(localC.x, localMin.y + trimmedY * 0.5f, localC.z);
            bc.size = new Vector3(
                Mathf.Max(0.26f, (b.size.x * 0.78f) / Mathf.Max(0.1f, inst.transform.lossyScale.x)),
                trimmedY,
                Mathf.Max(0.26f, (b.size.z * 0.78f) / Mathf.Max(0.1f, inst.transform.lossyScale.z)));
        }
        inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
    }

    private static Material BuildNightSkylineMaterial(Shader sh)
    {
        Texture2D diffuse = Resources.Load<Texture2D>("CitySkyline/Textures/Diffuse");
        Texture2D emissive = Resources.Load<Texture2D>("CitySkyline/Textures/Emmsive");
        if (diffuse == null && emissive == null) return null;

        Material mat = new Material(sh) { color = new Color(0.86f, 0.84f, 0.92f) };
        if (diffuse != null)
        {
            mat.mainTexture = diffuse;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diffuse);
        }
        if (emissive != null)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissive);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(1.0f, 0.84f, 0.58f) * 1.15f);
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.28f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.54f);
        mat.enableInstancing = true;
        return mat;
    }

    private static void AttachStreetLampGlow(GameObject lampHolder, Material lampGlowMat, bool isDoubleArm)
    {
        if (lampHolder == null || lampGlowMat == null) return;
        if (!TronEnvironmentBuilder.TryComputeExactBounds(lampHolder, out Bounds b)) return;

        float topY = b.max.y - 0.16f;
        float horizSpan = Mathf.Max(b.size.x, b.size.z);
        bool spreadAlongX = b.size.x >= b.size.z;
        float armOffset = isDoubleArm ? Mathf.Clamp(horizSpan * 0.34f, 0.42f, 1.05f) : 0f;
        int bulbCount = isDoubleArm ? 2 : 1;

        for (int i = 0; i < bulbCount; i++)
        {
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "TwilightLampBulb_" + i;
            Collider c = bulb.GetComponent<Collider>();
            if (c != null) Destroy(c);
            bulb.transform.SetParent(lampHolder.transform, true);

            float side = isDoubleArm ? (i == 0 ? -armOffset : armOffset) : 0f;
            Vector3 worldPos = new Vector3(
                b.center.x + (spreadAlongX ? side : 0f),
                topY,
                b.center.z + (spreadAlongX ? 0f : side));
            bulb.transform.position = worldPos;
            bulb.transform.localScale = new Vector3(0.32f, 0.14f, 0.32f);

            Renderer r = bulb.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = lampGlowMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }
    }

    private void SpawnRealBuildingOnBlock(GameObject prefab, string objName, Vector3 groundPos, float footprintSize, float targetHeight, float yawDeg, Material overrideMat, Material roofBeaconMat)
    {
        if (prefab == null) return;
        GameObject holder = new GameObject(objName);
        holder.transform.SetParent(cityRoot.transform, false);
        holder.transform.position = groundPos;
        holder.transform.rotation = Quaternion.identity;

        GameObject alignPivot = new GameObject(objName + "_AlignPivot");
        alignPivot.transform.SetParent(holder.transform, false);
        alignPivot.transform.localPosition = Vector3.zero;
        alignPivot.transform.localRotation = Quaternion.identity;
        alignPivot.transform.localScale = Vector3.one;

        // Prefabning o'z aylanishi va o'lchamini (-90 X / 100x FBX) saqlab qolamiz:
        GameObject inst = Instantiate(prefab, alignPivot.transform);
        inst.transform.localPosition = Vector3.zero;

        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) if (c != null) { c.enabled = false; Destroy(c); }
        foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) { a.enabled = false; Destroy(a); }
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (overrideMat != null) r.sharedMaterial = overrideMat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            if (b.size.y < Mathf.Max(b.size.x, b.size.z) * 0.20f)
            {
                alignPivot.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                TronEnvironmentBuilder.TryComputeExactBounds(inst, out b);
            }

            float curHoriz = Mathf.Max(0.5f, Mathf.Max(b.size.x, b.size.z));
            float curH = Mathf.Max(0.5f, b.size.y);
            float scaleXZ = footprintSize / curHoriz;
            float scaleY = Mathf.Clamp(targetHeight / curH, scaleXZ * 1.15f, scaleXZ * 2.40f);
            alignPivot.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);

            if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds finalB))
            {
                alignPivot.transform.position += new Vector3(
                    groundPos.x - finalB.center.x,
                    groundPos.y - finalB.min.y,
                    groundPos.z - finalB.center.z);

                bool isFarOuterSkyline = objName != null && objName.StartsWith("OuterSkyline_");
                if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds colB))
                {
                    if (!isFarOuterSkyline)
                    {
                        // Bino burilishidan OLDIN mahalliy o'qda zich BoxCollider qo'yiladi (burchakda ko'rinmas devor chiqmasligi uchun!):
                        Vector3 localC = holder.transform.InverseTransformPoint(colB.center);
                        Vector3 localMin = holder.transform.InverseTransformPoint(colB.min);
                        float trimmedY = Mathf.Max(2.6f, colB.size.y * 0.90f);
                        BoxCollider bc = holder.AddComponent<BoxCollider>();
                        bc.center = new Vector3(localC.x, localMin.y + trimmedY * 0.5f, localC.z);
                        bc.size = new Vector3(
                            Mathf.Clamp(colB.size.x * 0.86f, 1.6f, footprintSize + 0.5f),
                            trimmedY,
                            Mathf.Clamp(colB.size.z * 0.86f, 1.6f, footprintSize + 0.5f));
                    }

                    holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

                    if (roofBeaconMat != null && colB.size.y >= 32f)
                    {
                        MakeStaticBox(objName + "_Beacon", cityRoot.transform, new Vector3(groundPos.x, groundPos.y + colB.size.y + 0.6f, groundPos.z), new Vector3(0.85f, 0.85f, 0.85f), roofBeaconMat, false);
                    }
                }
            }
        }
    }

    private void SpawnBioNestTarget(string name, Vector3 pos)
    {
        GameObject nest = new GameObject(name);
        nest.transform.SetParent(cityRoot.transform, false);
        nest.transform.position = pos;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material coreMat = MakeEmissiveMat(sh, new Color(1.0f, 0.25f, 0.08f), new Color(1.0f, 0.22f, 0.04f) * 4.5f);

        GameObject boulderPrefab = Resources.Load<GameObject>("CityProps/PH/boulder_01/boulder_01_1k");
        GameObject rockPrefab = Resources.Load<GameObject>("CityProps/PH/rock_07/rock_07_1k");
        GameObject propanePrefab = Resources.Load<GameObject>("CityProps/PH/propane_tank/propane_tank_1k");
        GameObject pipePrefab = Resources.Load<GameObject>("CityProps/PH/modular_industrial_pipes_01/modular_industrial_pipes_01_1k");

        if (boulderPrefab != null)
        {
            SpawnFittedModel(boulderPrefab, "NestBoulderMain", nest.transform, pos + new Vector3(0f, 0f, 0.6f), 2.8f, 18f, true);
        }
        if (rockPrefab != null)
        {
            for (int p = 0; p < 3; p++)
            {
                float ang = p * 120f * Mathf.Deg2Rad;
                SpawnFittedModel(rockPrefab, "NestRock_" + p, nest.transform, pos + new Vector3(Mathf.Cos(ang) * 2.4f, 0f, Mathf.Sin(ang) * 2.4f), 1.65f, p * 110f, true);
            }
        }
        if (propanePrefab != null)
        {
            SpawnFittedModel(propanePrefab, "NestTankL", nest.transform, pos + new Vector3(-1.35f, 0f, -1.1f), 2.1f, 35f, true);
            SpawnFittedModel(propanePrefab, "NestTankR", nest.transform, pos + new Vector3( 1.35f, 0f, -1.1f), 2.1f, -35f, true);
        }
        if (pipePrefab != null)
        {
            SpawnFittedModel(pipePrefab, "NestPipeArc", nest.transform, pos + new Vector3(0f, 0f, 0f), 3.4f, 0f, true);
        }

        GameObject cryoPrefab = RealisticPropHelper.LoadFirstAvailable(
            "Monsters/Creatures/alien-egg-pod",
            "MetroProps/sci-fi-cryo-pod",
            "CityProps/Mint/industrial-gas-cylinder");
        if (cryoPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                nest.transform, "NestRealPod", cryoPrefab, 3.1f,
                new Vector3(0f, 0.06f, 0f), 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "NestCore";
        core.transform.SetParent(nest.transform, false);
        core.transform.localPosition = new Vector3(0f, cryoPrefab != null ? 2.95f : 2.3f, 0f);
        core.transform.localScale = cryoPrefab != null ? new Vector3(0.45f, 0.45f, 0.45f) : new Vector3(1.1f, 1.1f, 1.1f);
        Renderer coreR = core.GetComponent<Renderer>();
        coreR.material = coreMat;

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "NestBeaconBeam";
        beam.transform.SetParent(nest.transform, false);
        beam.transform.localPosition = new Vector3(0f, 22f, 0f);
        beam.transform.localScale = new Vector3(0.28f, 22f, 0.28f);
        Destroy(beam.GetComponent<Collider>());
        beam.GetComponent<Renderer>().sharedMaterial = coreMat;

        Light glow = CreatePointLight("NestGlow", nest.transform, new Vector3(0f, 3.6f, 0f), new Color(1.0f, 0.28f, 0.08f), 28f, 12f);

        OpenCityDestructibleTarget target = nest.AddComponent<OpenCityDestructibleTarget>();
        target.InitializeTarget(260f, coreR, glow, beam);
        bioTargets.Add(target);
    }

    private void SpawnSupplyDepotTarget(string name, Vector3 pos, Material padMat)
    {
        GameObject depot = new GameObject(name);
        depot.transform.SetParent(cityRoot.transform, false);
        depot.transform.position = pos;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material coreMat = MakeEmissiveMat(sh, new Color(1.0f, 0.28f, 0.08f), new Color(1.0f, 0.24f, 0.05f) * 4.5f);

        GameObject propanePrefab = Resources.Load<GameObject>("CityProps/PH/propane_tank/propane_tank_1k");
        GameObject barrel1Prefab = Resources.Load<GameObject>("CityProps/PH/Barrel_01/Barrel_01_1k");
        GameObject barrel3Prefab = Resources.Load<GameObject>("CityProps/PH/barrel_03/barrel_03_1k");
        GameObject milCratePrefab = Resources.Load<GameObject>("CityProps/PH/old_military_crate/old_military_crate_1k");
        GameObject genPrefab = Resources.Load<GameObject>("CityProps/PH/portable_generator/portable_generator_1k");
        GameObject barrierPrefab = Resources.Load<GameObject>("CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k");

        MakeStaticBox("DepotPad", depot.transform, new Vector3(0f, 0.03f, 0f), new Vector3(8.5f, 0.06f, 8.5f), padMat, false);
        if (propanePrefab != null)
        {
            SpawnFittedModel(propanePrefab, "DepotTank_0", depot.transform, pos + new Vector3(-1.3f, 0.06f,  0.8f), 2.15f, 20f, true);
            SpawnFittedModel(propanePrefab, "DepotTank_1", depot.transform, pos + new Vector3( 1.3f, 0.06f,  0.8f), 2.15f, -20f, true);
        }
        if (barrel1Prefab != null)
        {
            SpawnFittedModel(barrel1Prefab, "DepotBarrel_0", depot.transform, pos + new Vector3(-1.8f, 0.06f, -1.2f), 1.05f, 35f, true);
            SpawnFittedModel(barrel1Prefab, "DepotBarrel_1", depot.transform, pos + new Vector3( 0.0f, 0.06f, -1.5f), 1.05f, 85f, true);
        }
        if (barrel3Prefab != null)
        {
            SpawnFittedModel(barrel3Prefab, "DepotBarrel_2", depot.transform, pos + new Vector3(1.8f, 0.06f, -1.2f), 1.05f, 145f, true);
        }
        if (milCratePrefab != null) SpawnFittedModel(milCratePrefab, "DepotCrate", depot.transform, pos + new Vector3(0f, 0.06f, 2.2f), 1.08f, 0f, true);
        if (genPrefab != null) SpawnFittedModel(genPrefab, "DepotGen", depot.transform, pos + new Vector3(-2.6f, 0.06f, 2.2f), 1.30f, 90f, true);
        GameObject depotFuelPump = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/modern-fuel-pump");
        if (depotFuelPump != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(depot.transform, "DepotFuelPump", depotFuelPump, 2.15f, pos + new Vector3(2.5f, 0.06f, 2.1f), -90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject depotJerry = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/red-fuel-jerry-can");
        if (depotJerry != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(depot.transform, "DepotJerryCan", depotJerry, 0.56f, pos + new Vector3(2.9f, 0.06f, 1.3f), 30f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        if (barrierPrefab != null)
        {
            SpawnFittedModel(barrierPrefab, "DepotBar_N", depot.transform, pos + new Vector3(0f, 0f, 3.6f), 1.02f, 0f, true);
            SpawnFittedModel(barrierPrefab, "DepotBar_S", depot.transform, pos + new Vector3(0f, 0f, -3.6f), 1.02f, 180f, true);
        }

        GameObject depotPodPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/sci-fi-reactor-core",
            "CityProps/Mint/industrial-gas-cylinder",
            "MetroProps/sci-fi-fuel-barrel");
        if (depotPodPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                depot.transform, "DepotRealCore", depotPodPrefab, 2.65f,
                new Vector3(0f, 0.06f, 0f), 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "DepotCore";
        core.transform.SetParent(depot.transform, false);
        core.transform.localPosition = new Vector3(0f, depotPodPrefab != null ? 2.65f : 2.4f, 0f);
        core.transform.localScale = depotPodPrefab != null ? new Vector3(0.46f, 0.46f, 0.46f) : new Vector3(1.15f, 1.15f, 1.15f);
        Renderer coreR = core.GetComponent<Renderer>();
        coreR.material = coreMat;

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "DepotBeaconBeam";
        beam.transform.SetParent(depot.transform, false);
        beam.transform.localPosition = new Vector3(0f, 22f, 0f);
        beam.transform.localScale = new Vector3(0.28f, 22f, 0.28f);
        Destroy(beam.GetComponent<Collider>());
        beam.GetComponent<Renderer>().sharedMaterial = coreMat;

        Light glow = CreatePointLight("DepotGlow", depot.transform, new Vector3(0f, 3.8f, 0f), new Color(1.0f, 0.34f, 0.08f), 28f, 12f);

        OpenCityDestructibleTarget target = depot.AddComponent<OpenCityDestructibleTarget>();
        target.InitializeTarget(280f, coreR, glow, beam);
        depotTargets.Add(target);
    }

    private void SpawnCityCrate(string name, Vector3 pos, GameObject cratePrefab, GameObject ammoPrefab, Material crateMat, Material stripeMat)
    {
        if (cratePrefab != null)
        {
            SpawnFittedModel(cratePrefab, name, cityRoot.transform, pos, 1.05f, 0f, true);
            if (ammoPrefab != null)
            {
                SpawnFittedModel(ammoPrefab, name + "_Ammo", cityRoot.transform, pos + new Vector3(1.25f, 0f, 0.45f), 0.48f, 32f, true);
            }
            return;
        }
        GameObject crate = new GameObject(name);
        crate.transform.SetParent(cityRoot.transform, false);
        crate.transform.position = pos;
        MakeStaticBox("Body", crate.transform, new Vector3(0f, 0.48f, 0f), new Vector3(1.5f, 0.95f, 0.9f), crateMat, true);
        MakeStaticBox("Band", crate.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.54f, 0.14f, 0.94f), stripeMat, false);
    }

    private static Material CreateOpenCityNightSkyboxMaterial()
    {
        if (nightCitySkyboxMat != null) return nightCitySkyboxMat;

        Shader skyShader = Shader.Find("Skybox/6 Sided");
        if (skyShader == null) return TronEnvironmentBuilder.CreateTronSkyboxMaterial();

        Material skyMat = new Material(skyShader);
        skyMat.name = "OpenCity_NightSkybox";
        if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
        if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.0f);

        Texture2D sideF = CreateNightSkyTexture(false, 13);
        Texture2D sideB = CreateNightSkyTexture(false, 29);
        Texture2D sideL = CreateNightSkyTexture(false, 47);
        Texture2D sideR = CreateNightSkyTexture(false, 71);
        Texture2D topT = CreateNightSkyTexture(true, 97);
        Texture2D botT = CreateNightSkyTexture(true, 131, true);

        skyMat.SetTexture("_FrontTex", sideF);
        skyMat.SetTexture("_BackTex", sideB);
        skyMat.SetTexture("_LeftTex", sideL);
        skyMat.SetTexture("_RightTex", sideR);
        skyMat.SetTexture("_UpTex", topT);
        skyMat.SetTexture("_DownTex", botT);

        nightCitySkyboxMat = skyMat;
        return nightCitySkyboxMat;
    }

    private static Texture2D CreateNightSkyTexture(bool isCap, int seed, bool isGround = false)
    {
        const int sz = 256;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[sz * sz];

        Color zenith = new Color(0.03f, 0.05f, 0.12f);
        Color midNight = new Color(0.08f, 0.11f, 0.20f);
        Color horizonCityGlow = new Color(0.22f, 0.17f, 0.25f);
        Color groundCol = new Color(0.05f, 0.06f, 0.09f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            for (int x = 0; x < sz; x++)
            {
                Color c;
                if (isGround)
                {
                    c = groundCol;
                }
                else if (isCap)
                {
                    c = zenith;
                }
                else
                {
                    if (v >= 0.48f)
                    {
                        float up = Mathf.Clamp01((v - 0.48f) / 0.52f);
                        float hGlow = Mathf.Exp(-Mathf.Abs(v - 0.50f) * 8.5f);
                        c = Color.Lerp(midNight, zenith, Mathf.Pow(up, 0.62f));
                        c = Color.Lerp(c, horizonCityGlow, hGlow * 0.72f);
                    }
                    else
                    {
                        float dn = Mathf.Clamp01((0.48f - v) / 0.30f);
                        c = Color.Lerp(horizonCityGlow * 0.72f, groundCol, dn);
                    }
                }

                // Yumshoq tabiiy yulduzlar va sokin tungi bulut to'lqinlari (4-burchaksiz):
                if (!isGround && (isCap || v > 0.58f))
                {
                    float u = x / (float)sz;
                    float cloud = 0.5f + 0.5f * Mathf.Sin(u * 12.56f + seed) * Mathf.Cos(v * 9.42f - seed * 0.3f);
                    c = Color.Lerp(c, new Color(0.14f, 0.17f, 0.26f), cloud * 0.16f);

                    uint h = (uint)(x * 73856093 ^ y * 19349663 ^ seed * 83492791);
                    h ^= h >> 13;
                    if ((h & 0x3FFu) == 0u)
                    {
                        float starFade = isCap ? 1f : Mathf.Clamp01((v - 0.62f) / 0.25f);
                        c = Color.Lerp(c, new Color(0.90f, 0.94f, 1.0f), 0.75f * starFade);
                    }
                }

                px[y * sz + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    private void ApplyCityAtmosphere(Camera cam)
    {
        // Oltin-Shom (Golden-Hour Twilight) osmoniga to'liq bog'langan kino yoritish, tuman va rang korreksiyasi:
        TronEnvironmentBuilder.ApplyTronAtmosphereAndLighting(cam);
        Material sunsetSky = TronEnvironmentBuilder.GetOrCreateSunsetSkyboxMaterial();
        bool hasSunsetSky = sunsetSky != null;

        if (hasSunsetSky)
        {
            RenderSettings.skybox = sunsetSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.62f, 0.80f);     // Tabiiy shom osmon nuri
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.64f, 0.65f); // Iliq ufq shafag'i
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.35f, 0.38f);  // Chuqurlik beruvchi yer aks-nuri
            RenderSettings.ambientIntensity = 1.12f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.86f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.64f, 0.60f, 0.66f);            // Osmon ufqiga uyg'un real atmosfera tumani
            RenderSettings.fogDensity = 0.00124f;
        }
        else
        {
            RenderSettings.fogColor = new Color(0.76f, 0.81f, 0.86f);
            RenderSettings.fogDensity = 0.00125f;
        }

        Light[] lights = FindObjectsByType<Light>();
        Light dirLight = null;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                dirLight = lights[i];
                break;
            }
        }
        if (dirLight != null)
        {
            // Tabiiy tiniq kechki quyosh nuri (sariq parda qoldirmasdan asfalt, bino va askarlarni yoritadi):
            dirLight.color = hasSunsetSky ? new Color(1.0f, 0.94f, 0.87f) : new Color(1.0f, 0.98f, 0.95f);
            dirLight.intensity = hasSunsetSky ? 2.50f : 2.35f;
            dirLight.transform.rotation = hasSunsetSky ? Quaternion.Euler(29f, -26f, 0f) : Quaternion.Euler(36f, -38f, 0f);
            dirLight.shadowStrength = 0.64f;
            RenderSettings.sun = dirLight;
        }
        DynamicGI.UpdateEnvironment();

        // Butun shahar (mashina, vertolyot, bino oynalari, askarlar) real osmon aksini olishi uchun 1 marta renderlanadigan ReflectionProbe:
        if (cityRoot != null)
        {
            TronEnvironmentBuilder.CreateZoneReflectionProbe(
                "City_SkyReflectionProbe",
                cityRoot.transform,
                new Vector3(0f, 18f, -40f),
                new Vector3(920f, 220f, 920f));
        }

        // Yagona post-processing tizimi (CinematicAtmosphereController) OpenCity profilini qo'llaydi (qo'shaloq Volume to'qnashuvisiz):
        CinematicAtmosphereController.ReapplyCurrentMode();

        if (cam != null)
        {
            cam.farClipPlane = 920f;
            cam.backgroundColor = RenderSettings.fogColor;
        }

        ambientAudio = cityRoot.AddComponent<AudioSource>();
        ambientAudio.loop = true;
        ambientAudio.spatialBlend = 0f;
        ambientAudio.volume = 0.36f;
        ambientAudio.clip = TacticalAudioBank.GetCityAmbientClip();
        if (ambientAudio.clip != null) ambientAudio.Play();
    }

    private void SpawnVehicles()
    {
        Rect cityBounds = new Rect(-486f, -486f, 972f, 972f);

        GameObject carGo1 = new GameObject("CityCar_CrossroadPickup_SouthExit");
        EscapeCarController car1 = carGo1.AddComponent<EscapeCarController>();
        car1.InitializeCityCar(new Vector3(5.6f, 0.02f, -106f), 0f, playerTransform, cityBounds, "Vehicles/CrossroadPickup/Crossroad_Pickup_URP");
        car1.PromptText = "[E] ZIRHLI TAKTIK PIKAPGA O'TIRISH";
        cityCars.Add(car1);

        GameObject truckGo1 = new GameObject("CityTruck_Ural4320_Plaza");
        EscapeCarController truck1 = truckGo1.AddComponent<EscapeCarController>();
        truck1.InitializeCityCar(new Vector3(-6.2f, 0.02f, 28f), 180f, playerTransform, cityBounds, "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        truck1.PromptText = "[E] URAL-4320 HARBIY YUK MASHINASIGA O'TIRISH";
        cityCars.Add(truck1);

        GameObject policeGo = new GameObject("CityCar_PoliceCar_Plaza");
        EscapeCarController policeCar = policeGo.AddComponent<EscapeCarController>();
        policeCar.InitializeCityCar(new Vector3(6.2f, 0.02f, -26f), -12f, playerTransform, cityBounds, "Vehicles/CityCars/black-and-white-police-car");
        policeCar.PromptText = "[E] POLITSIYA PATRUL MASHINASIGA O'TIRISH";
        cityCars.Add(policeCar);

        GameObject suvGo = new GameObject("CityCar_ArmoredSUV_Intel");
        EscapeCarController suvCar = suvGo.AddComponent<EscapeCarController>();
        suvCar.InitializeCityCar(new Vector3(-160.2f, 0.02f, 26f), 180f, playerTransform, cityBounds, "Vehicles/CityCars/armored-black-suv");
        suvCar.PromptText = "[E] ZIRHLI SUV YO'LTANLAMASIGA O'TIRISH";
        cityCars.Add(suvCar);

        GameObject swatGo = new GameObject("CityCar_SwatTruck_East");
        EscapeCarController swatTruck = swatGo.AddComponent<EscapeCarController>();
        swatTruck.InitializeCityCar(new Vector3(159.5f, 0.02f, -52f), 180f, playerTransform, cityBounds, "Vehicles/CityCars/swat-armored-truck");
        swatTruck.PromptText = "[E] SWAT ZIRHLI FURGONIGA O'TIRISH";
        cityCars.Add(swatTruck);

        GameObject mil4x4Go = new GameObject("CityCar_Military4x4_North");
        EscapeCarController mil4x4 = mil4x4Go.AddComponent<EscapeCarController>();
        mil4x4.InitializeCityCar(new Vector3(-10.5f, 0.02f, 86f), -45f, playerTransform, cityBounds, "Vehicles/CityCars/military-utility-4x4");
        mil4x4.PromptText = "[E] HARBIY 4X4 JIPGA O'TIRISH";
        cityCars.Add(mil4x4);

        GameObject pickupGo = new GameObject("CityCar_CrossroadPickup_West");
        EscapeCarController pickupCar = pickupGo.AddComponent<EscapeCarController>();
        pickupCar.InitializeCityCar(new Vector3(-6.4f, 0.02f, -68f), 10f, playerTransform, cityBounds, "Vehicles/CrossroadPickup/Crossroad_Pickup_URP");
        pickupCar.PromptText = "[E] ZIRHLI TAKTIK PIKAPGA O'TIRISH";
        cityCars.Add(pickupCar);

        GameObject heliGo = new GameObject("CityHeli_UH60M_BlackHawk");
        cityHelicopter = heliGo.AddComponent<FlyableHelicopterController>();
        cityHelicopter.Initialize(new Vector3(114f, 0.17f, 52f), -135f, playerTransform, new Rect(-488f, -488f, 976f, 976f));
    }

    private void SpawnCityForces()
    {
        // 1. Markaziy Maydon va Zavod darvozalari atrofidagi zombilar (18 ta zombi va mutant):
        Vector3[] plazaSpawns =
        {
            new Vector3(-5f, 0f, -14f), new Vector3(4f, 0f, -10f), new Vector3(-2f, 0f, 4f), new Vector3(6f, 0f, 7f),
            new Vector3(-12f, 0f, 3f), new Vector3(12f, 0f, -4f), new Vector3(0f, 0f, 16f), new Vector3(-7f, 0f, 22f),
            new Vector3(7f, 0f, 24f), new Vector3(0f, 0f, -28f), new Vector3(-22f, 0f, 0f), new Vector3(22f, 0f, 0f),
            new Vector3(-24f, 0f, -28f), new Vector3(24f, 0f, -28f), new Vector3(-24f, 0f, 28f), new Vector3(24f, 0f, 28f),
            new Vector3(-3f, 0f, -48f), new Vector3(4f, 0f, 44f)
        };
        string[] zPrefabs =
        {
            "Monsters/Zombie/Prefabs/Zombie3",
            "Monsters/Zombie/Prefabs/Zombie2",
            "Monsters/Zombie/Prefabs/Zombie3"
        };
        for (int i = 0; i < plazaSpawns.Length; i++)
        {
            bool isBookMutant = i == 3 || i == 9 || i == 15;
            string pPath = isBookMutant ? "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood" : zPrefabs[i % zPrefabs.Length];
            string aPath = isBookMutant ? "Monsters/BookHeadMonster/Meshes/BookHeadMonster" : null;
            string animState = isBookMutant ? "Z_Walk1_InPlace" : "Z_Walk_InPlace";
            SpawnStreetZombie($"CityZombie_{i:00}", plazaSpawns[i], pPath, aPath, animState, isBookMutant ? 210f : 135f, 48f);
        }

        // 1.5. 4 ta Katta Zavod Sexining ichida qo'riqlovchi va suhbatlashuvchi dushman askarlari (10 ta):
        Vector3[] plazaSoldiers =
        {
            new Vector3(-34f, 0f, -34f), new Vector3(34f, 0f, -34f),
            new Vector3(-34f, 0f,  34f), new Vector3(34f, 0f,  34f)
        };
        for (int i = 0; i < plazaSoldiers.Length; i++)
        {
            ArenaBotAgent fa = SpawnTrackedSoldier($"PlazaTroop_{i}A", plazaSoldiers[i] + new Vector3(-1.1f, 0f, 0f), plazaSoldiers[i], 20f, 54f, 120f, 30f, false);
            ArenaBotAgent fb = SpawnTrackedSoldier($"PlazaTroop_{i}B", plazaSoldiers[i] + new Vector3( 1.1f, 0f, 0.3f), plazaSoldiers[i], 20f, 54f, 120f, 30f, false);
            fa.SetAssignedWeapon(i % 2 == 0 ? WeaponId.AK74M : WeaponId.Saiga);
            fb.SetAssignedWeapon(i % 2 == 0 ? WeaponId.M4DMR : WeaponId.ACR);
            fa.SetTalkingPartner(fb);
            fb.SetTalkingPartner(fa);
            factoryBots.Add(fa);
            factoryBots.Add(fb);
        }
        ArenaBotAgent foSw = SpawnTrackedSoldier("FactoryOfficer_SW", new Vector3(-44f, 0f, -40f), new Vector3(-44f, 0f, -44f), 22f, 56f, 165f, 45f, false);
        foSw.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        factoryBots.Add(foSw);
        ArenaBotAgent foNe = SpawnTrackedSoldier("FactoryOfficer_NE", new Vector3( 44f, 0f,  40f), new Vector3( 44f, 0f,  44f), 22f, 56f, 165f, 45f, false);
        foNe.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        factoryBots.Add(foNe);

        SpawnIntersectionTurrets();

        // 2. G'arbiy Aloqa Postini (-92.5, 92.5) qo'riqlayotgan kuchaytirilgan askar guruhi (6 ta, suhbatlashuvchi juftliklar + Komandir) va 2 ta dron:
        Vector3[] westGuards =
        {
            new Vector3(-86f, 0f, 88f), new Vector3(-88.2f, 0f, 88.4f),
            new Vector3(-96f, 0f, 96f), new Vector3(-98.2f, 0f, 96.4f),
            new Vector3(-78f, 0f, 92f), new Vector3(-92f, 0f, 78f)
        };
        ArenaBotAgent[] westSpawned = new ArenaBotAgent[westGuards.Length];
        for (int i = 0; i < westGuards.Length; i++)
        {
            westSpawned[i] = SpawnTrackedSoldier($"RelayGuard_{i}", westGuards[i], new Vector3(-92.5f, 0f, 92.5f), 24f, 52f, i == 5 ? 190f : 130f, i == 5 ? 55f : 35f, i == 5);
        }
        westSpawned[0].SetTalkingPartner(westSpawned[1]); westSpawned[1].SetTalkingPartner(westSpawned[0]);
        westSpawned[2].SetTalkingPartner(westSpawned[3]); westSpawned[3].SetTalkingPartner(westSpawned[2]);
        SpawnDrone("WestDrone_1", new Vector3(-92f, 5.2f, 86f), 145f);
        SpawnDrone("WestDrone_2", new Vector3(-104f, 5.6f, 98f), 145f);

        // 3. 3-topshiriq: Sharqiy (165, -80) va Janubiy (-80, -165) Askar Garnizonlari (12 ta kuchli askar, juftlikda suhbatlashib turadi):
        Vector3[] eastOutpostGuards =
        {
            new Vector3(153f, 0f, -68f), new Vector3(155.2f, 0f, -68.3f),
            new Vector3(175f, 0f, -92f), new Vector3(177.2f, 0f, -92.3f),
            new Vector3(165f, 0f, -64f), new Vector3(165f, 0f, -96f)
        };
        ArenaBotAgent[] eastG = new ArenaBotAgent[eastOutpostGuards.Length];
        for (int i = 0; i < eastOutpostGuards.Length; i++)
        {
            bool isCapt = i == 4;
            eastG[i] = SpawnOutpostSoldierAndReturn($"EastGarrison_{i}", eastOutpostGuards[i], new Vector3(165f, 0f, -80f), 28f, 58f, isCapt ? 200f : 135f, isCapt ? 60f : 35f, isCapt);
            if (i == 5) eastG[i].ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        }
        eastG[0].SetTalkingPartner(eastG[1]); eastG[1].SetTalkingPartner(eastG[0]);
        eastG[2].SetTalkingPartner(eastG[3]); eastG[3].SetTalkingPartner(eastG[2]);

        Vector3[] southOutpostGuards =
        {
            new Vector3(-68f, 0f, -153f), new Vector3(-70.2f, 0f, -153.3f),
            new Vector3(-90f, 0f, -177f), new Vector3(-92.2f, 0f, -177.3f),
            new Vector3(-80f, 0f, -148f), new Vector3(-80f, 0f, -182f)
        };
        ArenaBotAgent[] southG = new ArenaBotAgent[southOutpostGuards.Length];
        for (int i = 0; i < southOutpostGuards.Length; i++)
        {
            bool isCapt = i == 4;
            southG[i] = SpawnOutpostSoldierAndReturn($"SouthGarrison_{i}", southOutpostGuards[i], new Vector3(-80f, 0f, -165f), 28f, 58f, isCapt ? 200f : 135f, isCapt ? 60f : 35f, isCapt);
            if (i == 5) southG[i].ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        }
        southG[0].SetTalkingPartner(southG[1]); southG[1].SetTalkingPartner(southG[0]);
        southG[2].SetTalkingPartner(southG[3]); southG[3].SetTalkingPartner(southG[2]);
        SpawnDrone("EastOutpostDrone", new Vector3(165f, 5.5f, -80f), 150f);
        SpawnDrone("SouthOutpostDrone", new Vector3(-80f, 5.5f, -165f), 150f);

        // 4. 4-topshiriq Yoqilg'i Omborlari, 5-topshiriq Sanoat Serveri va Kengaytirilgan Tashqi Megapolis Postlari (16 ta elita askar):
        Vector3[] depotGuards =
        {
            new Vector3(-174f, 0f,  174f), new Vector3(-176.2f, 0f,  174.4f),
            new Vector3(-174f, 0f, -174f), new Vector3(-176.2f, 0f, -174.4f),
            new Vector3( 174f, 0f, -174f), new Vector3( 176.2f, 0f, -174.4f),
            new Vector3(-174f, 0f,    9f), new Vector3(-176.2f, 0f,    9.4f),
            // Yangi kengaytirilgan +-300..460m tashqi shoh ko'cha nazorat postlari (juftlikda gaplashib turadi):
            new Vector3( 298f, 0f,  298f), new Vector3( 300.2f, 0f,  298.4f),
            new Vector3(-298f, 0f,  298f), new Vector3(-300.2f, 0f,  298.4f),
            new Vector3( 298f, 0f, -298f), new Vector3( 300.2f, 0f, -298.4f),
            new Vector3(-298f, 0f, -298f), new Vector3(-300.2f, 0f, -298.4f)
        };
        for (int i = 0; i < depotGuards.Length; i += 2)
        {
            bool heavy = i >= 6;
            ArenaBotAgent a = SpawnTrackedSoldier($"DepotSecurity_{i}", depotGuards[i], depotGuards[i], 24f, 54f, heavy ? 165f : 130f, heavy ? 50f : 35f, heavy && i == 6);
            ArenaBotAgent b = SpawnTrackedSoldier($"DepotSecurity_{i + 1}", depotGuards[i + 1], depotGuards[i + 1], 24f, 54f, heavy ? 155f : 130f, heavy ? 45f : 35f, false);
            if (i % 4 == 0) a.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
            else b.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
            a.SetTalkingPartner(b);
            b.SetTalkingPartner(a);
        }

        // 5. Shimoliy Bio-Uyalar atrofidagi dronlar, qo'riqchi askarlar va kuchaytirilgan ALFA-BOSS:
        ArenaBotAgent nbg0 = SpawnTrackedSoldier("NorthBioGuard_0", new Vector3(-36f, 0f, 114f), new Vector3(-20f, 0f, 122f), 26f, 56f, 150f, 45f, false);
        ArenaBotAgent nbg1 = SpawnTrackedSoldier("NorthBioGuard_1", new Vector3( 36f, 0f, 114f), new Vector3( 20f, 0f, 122f), 26f, 56f, 150f, 45f, false);
        nbg0.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        nbg1.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        bossGuards.Add(nbg0);
        bossGuards.Add(nbg1);

        ArenaBotAgent hGuard0 = SpawnTrackedSoldier("HelipadOuterGuard_0", new Vector3(102f, 0f, 42f), new Vector3(114f, 0f, 52f), 26f, 52f, 135f, 35f, false);
        ArenaBotAgent hGuard1 = SpawnTrackedSoldier("HelipadOuterGuard_1", new Vector3(104.2f, 0f, 42.3f), new Vector3(114f, 0f, 52f), 26f, 52f, 135f, 35f, false);
        hGuard0.SetTalkingPartner(hGuard1);
        hGuard1.SetTalkingPartner(hGuard0);

        SpawnDrone("NorthDrone_1", new Vector3(-28f, 5.4f, 122f), 155f);
        SpawnDrone("NorthDrone_2", new Vector3( 28f, 5.4f, 122f), 155f);
        SpawnDrone("NorthDrone_3", new Vector3(  0f, 6.2f, 300f), 165f);
        SpawnDrone("MegaEastDrone", new Vector3( 300f, 6.2f,   0f), 165f);
        SpawnDrone("MegaWestDrone", new Vector3(-300f, 6.2f,   0f), 165f);
        SpawnDrone("MegaSouthDrone", new Vector3(  0f, 6.2f,-300f), 165f);
        cityBossMonster = SpawnTrackedStreetZombie(
            "CityBoss_AlfaMutant",
            new Vector3(0f, 0f, 118f),
            "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood",
            "Monsters/BookHeadMonster/Meshes/BookHeadMonster",
            "Z_Walk1_InPlace",
            720f,
            66f);

        // 6. Kengaytirilgan butun 840x840m shahar bo'ylab ko'p sonli ko'cha zombilari va mutant to'dalari (44 ta):
        Vector3[] outerZombieSpots =
        {
            new Vector3(-80f, 0f, -34f), new Vector3(-76f, 0f,  42f), new Vector3( 80f, 0f, -42f), new Vector3( 80f, 0f,  40f),
            new Vector3(-128f, 0f,   0f), new Vector3( 128f, 0f,   0f), new Vector3(  0f, 0f,  64f), new Vector3(  0f, 0f, -64f),
            new Vector3(-165f, 0f, -150f), new Vector3(-160f, 0f, -158f), new Vector3(-170f, 0f, -155f), new Vector3(-184f, 0f, -172f),
            new Vector3( 165f, 0f, -150f), new Vector3( 170f, 0f, -156f), new Vector3( 159f, 0f, -144f), new Vector3( 184f, 0f, -172f),
            new Vector3(-165f, 0f,  195f), new Vector3(-160f, 0f,  204f), new Vector3(-171f, 0f,  201f), new Vector3(-184f, 0f,  172f),
            new Vector3( 165f, 0f,  190f), new Vector3( 161f, 0f,  198f), new Vector3( 170f, 0f,  185f), new Vector3( 166f, 0f,   76f),
            new Vector3(   0f, 0f, -245f), new Vector3(  -6f, 0f, -252f), new Vector3(   6f, 0f, -250f), new Vector3(  -8f, 0f, -195f),
            new Vector3(   0f, 0f,  245f), new Vector3(  -5f, 0f,  254f), new Vector3(   5f, 0f,  250f), new Vector3(   8f, 0f,  195f),
            new Vector3(-300f, 0f,  -80f), new Vector3(-294f, 0f,   80f), new Vector3( 300f, 0f,  -80f), new Vector3( 294f, 0f,   80f),
            new Vector3(-165f, 0f,  -40f), new Vector3(-172f, 0f,   36f), new Vector3(-200f, 0f,   12f), new Vector3(-212f, 0f,  -12f),
            new Vector3( -54f, 0f,  106f), new Vector3(  54f, 0f,  106f), new Vector3( -80f, 0f, -130f), new Vector3( 150f, 0f,  -78f),
            // Kengaytirilgan +-460m tashqi megapolis xiyobonlari zombilari va mutantlari:
            new Vector3(-460f, 0f, -165f), new Vector3(-456f, 0f,    0f), new Vector3(-460f, 0f,  165f), new Vector3(-458f, 0f,  300f),
            new Vector3( 460f, 0f, -165f), new Vector3( 456f, 0f,    0f), new Vector3( 460f, 0f,  165f), new Vector3( 458f, 0f,  300f),
            new Vector3(-165f, 0f,  460f), new Vector3(   0f, 0f,  456f), new Vector3( 165f, 0f,  460f), new Vector3( 300f, 0f,  458f),
            new Vector3(-165f, 0f, -460f), new Vector3(   0f, 0f, -456f), new Vector3( 165f, 0f, -460f), new Vector3(-300f, 0f, -458f)
        };
        for (int i = 0; i < outerZombieSpots.Length; i++)
        {
            bool mutant = (i % 7 == 0);
            if (mutant)
            {
                SpawnStreetZombie($"OuterMutant_{i:00}", outerZombieSpots[i], "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 220f, 48f);
            }
            else
            {
                SpawnRoamingZombie($"OuterZombie_{i:00}", outerZombieSpots[i], zPrefabs[i % zPrefabs.Length], 140f, 48f);
            }
        }

        SpawnDrone("OuterDrone_SW", new Vector3(-180f, 5.8f, -180f), 135f);
        SpawnDrone("OuterDrone_SE", new Vector3( 180f, 5.8f, -180f), 135f);
        SpawnDrone("OuterDrone_NW", new Vector3(-180f, 5.8f,  180f), 135f);
        SpawnDrone("OuterDrone_Intel", new Vector3(-180f, 5.8f, 14f), 140f);

        // 7. 100% HAQIQIY SUYAK-ANIMATSIYALI MAXSUS MUTANTLAR (Mixamo/Humanoid skeletli — o'yinchoq modellarsiz, 60 FPS streamed!):
        // Tezkor Ovchi-Mutantlar (StalkerSprinter):
        SpawnCityMutant("OVCHI_SHAHAR_1", LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3(-22f, 0f, -64f), 205f);
        SpawnCityMutant("OVCHI_SHAHAR_2", LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3( 24f, 0f, -58f), 205f);
        SpawnCityMutant("OVCHI_PARK_W",   LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3(-118f, 0f, -34f), 220f);
        SpawnCityMutant("OVCHI_PARK_E",   LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3( 118f, 0f, -34f), 220f);

        // Kislota tupuruvchi zaharli mutantlar (AcidSpitter):
        SpawnCityMutant("KISLOTA_ZAVOD_1", LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(-66f, 0f,  -12f), 240f);
        SpawnCityMutant("KISLOTA_ZAVOD_2", LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3( 66f, 0f,   12f), 240f);
        SpawnCityMutant("KISLOTA_SHIMOL",  LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(-16f, 0f,  128f), 260f);
        SpawnCityMutant("KISLOTA_SHARQ",   LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(210f, 0f,   96f), 260f);

        // Radioaktiv Bio-Portlovchi mutantlar (BioExploder — o'lganda portlaydi!):
        SpawnCityMutant("PORTLOVCHI_1", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(-14f, 0f,  -22f), 185f);
        SpawnCityMutant("PORTLOVCHI_2", LabMonsterAgent.MutantVariant.BioExploder, new Vector3( 14f, 0f,   32f), 185f);
        SpawnCityMutant("PORTLOVCHI_3", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(-165f, 0f, -92f), 195f);
        SpawnCityMutant("PORTLOVCHI_4", LabMonsterAgent.MutantVariant.BioExploder, new Vector3( 165f, 0f,  -14f), 205f);
        SpawnCityMutant("PORTLOVCHI_5", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(-165f, 0f,   82f), 205f);
        SpawnCityMutant("PORTLOVCHI_6", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(  16f, 0f, -210f), 215f);

        // Katta gigant Titan-Juggernaut zombilari foydalanuvchi talabiga binoan olib tashlandi
        // (Shaharda normal bo'yli zombilar, tezkor mutantlar va elita harbiy askarlar qoldi).

        // Harbiy Aviabaza va shahar blokpostlarida elita og'ir qurolli harbiy askarlar (statik o'yinchoq mexlarsiz!):
        ArenaBotAgent airbaseBoss = SpawnOutpostSoldierAndReturn("AVIABAZA_KOMANDIR", new Vector3(346f, 0.08f, 224f), new Vector3(346f, 0f, 224f), 24f, 68f, 340f, 140f, true);
        airbaseBoss.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        ArenaBotAgent eliteWest = SpawnOutpostSoldierAndReturn("ELITA_GARB_BOJ", new Vector3(-92f, 0.08f, 76f), new Vector3(-92f, 0f, 76f), 18f, 58f, 220f, 95f, false);
        eliteWest.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        ArenaBotAgent eliteEast = SpawnOutpostSoldierAndReturn("ELITA_SHARQ_BOJ", new Vector3(154f, 0.08f, -78f), new Vector3(154f, 0f, -78f), 18f, 58f, 220f, 95f, false);
        eliteEast.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);

        // 8. SHAHAR XIYOBONLARI, CHORRAHALAR, BOG'LAR VA SANOAT ZONALARIDA QO'SHIMCHA HARBIY ASKAR PATRULLARI (32 ta askar):
        Vector3[] extraCitySquadSpots =
        {
            // Bosh shoh ko'chalar va chorrahalar:
            new Vector3(-11f, 0f, -76f), new Vector3(-13.2f, 0f, -76.3f),
            new Vector3( 11f, 0f, -54f), new Vector3( 13.2f, 0f, -54.3f),
            new Vector3(-76f, 0f, -12f), new Vector3(-78.2f, 0f, -12.3f),
            new Vector3( 76f, 0f,  12f), new Vector3( 78.2f, 0f,  12.3f),
            // Parklar va shahar markazi atrofi:
            new Vector3(-112f, 0f, -44f), new Vector3(-114.2f, 0f, -44.3f),
            new Vector3( 112f, 0f, -44f), new Vector3( 114.2f, 0f, -44.3f),
            new Vector3( -44f, 0f, 108f), new Vector3( -46.2f, 0f, 108.3f),
            new Vector3(  44f, 0f, 108f), new Vector3(  46.2f, 0f, 108.3f),
            // Kasalxona, Politsiya va Savdo markazi oldi:
            new Vector3(-102f, 0f, -104f), new Vector3(-104.2f, 0f, -104.3f),
            new Vector3(  96f, 0f, -106f), new Vector3(  98.2f, 0f, -106.3f),
            new Vector3(  -8f, 0f, -196f), new Vector3(  10f, 0f, -196f),
            // Shimoliy vokzal, stadion, neft zavodi va aeroport nazorati:
            new Vector3(  -8f, 0f,  204f), new Vector3(   8f, 0f,  204f),
            new Vector3( 206f, 0f,  112f), new Vector3( 208.2f, 0f,  112.3f),
            new Vector3( 352f, 0f,  212f), new Vector3( 354.2f, 0f,  212.3f),
            new Vector3(-350f, 0f, -110f), new Vector3(-352.2f, 0f, -110.3f),
            new Vector3(   0f, 0f,  352f), new Vector3(  12f, 0f,  352f)
        };
        for (int i = 0; i < extraCitySquadSpots.Length; i += 2)
        {
            Vector3 pA = extraCitySquadSpots[i];
            Vector3 pB = extraCitySquadSpots[i + 1];
            Vector3 center = (pA + pB) * 0.5f;
            ArenaBotAgent sA = SpawnTrackedSoldier($"CityPatrol_{i:00}", pA, center, 24f, 58f, 130f, 35f, false);
            ArenaBotAgent sB = SpawnTrackedSoldier($"CityPatrol_{i + 1:00}", pB, center, 24f, 58f, 130f, 35f, false);
            sA.SetAssignedWeapon(i % 4 == 0 ? WeaponId.AK74M : WeaponId.ACR);
            sB.SetAssignedWeapon(i % 4 == 0 ? WeaponId.M16A3 : WeaponId.M4DMR);
            if (i % 6 == 0) sB.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
            else if (i % 6 == 2) sA.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
            sA.SetTalkingPartner(sB);
            sB.SetTalkingPartner(sA);
        }
    }

    private void SpawnCityMutant(string label, LabMonsterAgent.MutantVariant variant, Vector3 pos, float hp)
    {
        string prefabPath = variant switch
        {
            LabMonsterAgent.MutantVariant.TitanJuggernaut => "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood",
            LabMonsterAgent.MutantVariant.AcidSpitter => "Monsters/Zombie/Prefabs/Zombie2",
            LabMonsterAgent.MutantVariant.BioExploder => "Monsters/Zombie/Prefabs/Zombie3",
            _ => "Monsters/Zombie/Prefabs/Zombie1"
        };
        string avatarPath = variant == LabMonsterAgent.MutantVariant.TitanJuggernaut
            ? "Monsters/BookHeadMonster/Meshes/BookHeadMonster"
            : null;
        GameObject go = new GameObject("CityMutant_" + label);
        LabMonsterAgent m = go.AddComponent<LabMonsterAgent>();
        m.AggroRange = 54f;
        m.Initialize(label, prefabPath, pos, UnityEngine.Random.Range(0f, 360f), Vector3.forward, hp, 3.6f, 22f, playerTransform, avatarPath, "Z_Walk_InPlace", 1.35f, 2.55f);
        m.ConfigureMutantVariant(variant);
        m.StartRoamActive();
        roamingMonsters.Add(m);
    }

    private void SpawnOutpostSoldier(string botName, Vector3 pos, Vector3 center, float guardRad, float aggroDist, float hp, float shield, bool isBoss)
    {
        SpawnOutpostSoldierAndReturn(botName, pos, center, guardRad, aggroDist, hp, shield, isBoss);
    }

    private ArenaBotAgent SpawnOutpostSoldierAndReturn(string botName, Vector3 pos, Vector3 center, float guardRad, float aggroDist, float hp, float shield, bool isBoss)
    {
        GameObject obj = new GameObject(botName);
        ArenaBotAgent bot = obj.AddComponent<ArenaBotAgent>();
        bot.Initialize(botName, pos, 0f, playerTransform);
        bot.ConfigureCampaignBot(center, guardRad, aggroDist, hp, shield, isBoss);
        cityBots.Add(bot);
        outpostBots.Add(bot);
        if (matchManager != null) matchManager.Bots.Add(bot);
        return bot;
    }

    private void SpawnRoamingZombie(string name, Vector3 pos, string prefabPath, float hp, float aggroRange)
    {
        GameObject go = new GameObject(name);
        LabMonsterAgent m = go.AddComponent<LabMonsterAgent>();
        m.AggroRange = aggroRange;
        m.Initialize(name, prefabPath, pos, UnityEngine.Random.Range(0f, 360f), Vector3.forward, hp, 3.6f, 18f, playerTransform, null, "Z_Walk_InPlace", 1.35f, 2.55f);
        m.StartRoamActive();
        roamingMonsters.Add(m);
    }

    private void SpawnStreetZombie(string name, Vector3 pos, string prefabPath, string avatarPath, string walkAnim, float hp, float aggroRange)
    {
        SpawnTrackedStreetZombie(name, pos, prefabPath, avatarPath, walkAnim, hp, aggroRange);
    }

    private LabMonsterAgent SpawnTrackedStreetZombie(string name, Vector3 pos, string prefabPath, string avatarPath, string walkAnim, float hp, float aggroRange)
    {
        GameObject go = new GameObject(name);
        LabMonsterAgent m = go.AddComponent<LabMonsterAgent>();
        m.AggroRange = aggroRange;
        m.Initialize(name, prefabPath, pos, UnityEngine.Random.Range(0f, 360f), Vector3.forward, hp, 3.6f, 20f, playerTransform, avatarPath, walkAnim, 1.35f, 2.55f);
        m.StartRoamActive();
        cityMonsters.Add(m);
        return m;
    }

    private void SpawnSoldier(string botName, Vector3 pos, Vector3 center, float guardRad, float aggroDist, float hp, float shield, bool isBoss)
    {
        SpawnTrackedSoldier(botName, pos, center, guardRad, aggroDist, hp, shield, isBoss);
    }

    private ArenaBotAgent SpawnTrackedSoldier(string botName, Vector3 pos, Vector3 center, float guardRad, float aggroDist, float hp, float shield, bool isBoss)
    {
        GameObject obj = new GameObject(botName);
        ArenaBotAgent bot = obj.AddComponent<ArenaBotAgent>();
        bot.Initialize(botName, pos, 0f, playerTransform);
        bot.ConfigureCampaignBot(center, guardRad, aggroDist, hp, shield, isBoss);
        cityBots.Add(bot);
        if (matchManager != null) matchManager.Bots.Add(bot);
        return bot;
    }

    private void SpawnFactoryBioGenerator(Transform parent, string objName, Vector3 worldPos, Shader sh)
    {
        GameObject holder = new GameObject(objName);
        holder.transform.SetParent(parent, false);
        holder.transform.position = worldPos;

        Material coreMat = MakeEmissiveMat(sh, new Color(1.0f, 0.34f, 0.08f), new Color(1.0f, 0.28f, 0.06f) * 4.2f);
        GameObject genPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/sci-fi-reactor-core",
            "CityProps/PH/portable_generator/portable_generator_1k");
        if (genPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                holder.transform, objName + "_Model", genPrefab, 2.65f,
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "GenCore";
        core.transform.SetParent(holder.transform, false);
        core.transform.localPosition = new Vector3(0f, 2.0f, 0f);
        core.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
        Renderer coreR = core.GetComponent<Renderer>();
        coreR.material = coreMat;

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "GenBeaconBeam";
        beam.transform.SetParent(holder.transform, false);
        beam.transform.localPosition = new Vector3(0f, 6.0f, 0f);
        beam.transform.localScale = new Vector3(0.20f, 4.5f, 0.20f);
        Destroy(beam.GetComponent<Collider>());
        beam.GetComponent<Renderer>().sharedMaterial = coreMat;

        OpenCityDestructibleTarget target = holder.AddComponent<OpenCityDestructibleTarget>();
        target.InitializeTarget(240f, coreR, null, beam);
        factoryTargets.Add(target);
    }

    private void SpawnIntersectionTurrets()
    {
        GameObject turretPrefab = AutomatedSentryTurret.LoadPreferredTurretPrefab();
        if (turretPrefab == null) return;

        Vector3[] positions =
        {
            new Vector3(-73f, 0f, -7f),
            new Vector3( 73f, 0f,  7f),
            new Vector3( -7f, 0f, 73f),
            new Vector3(  7f, 0f,-73f)
        };
        float[] yaws = { 90f, -90f, 180f, 0f };
        string[] names = { "SAM_TUREL_GARB", "SAM_TUREL_SHARQ", "TUREL_SHIMOL", "TUREL_JANUB" };
        bool[] hasMissiles = { true, true, false, false };

        GameObject sandbagPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/sandbag-wall-barricade");
        GameObject checkpointPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/military-checkpoint");
        GameObject bunkerPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/concrete-bunker");

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject tGo = RealisticPropHelper.SpawnFittedByMaxDim(
                cityRoot.transform,
                "CityTurret_" + i,
                turretPrefab,
                2.2f,
                positions[i],
                yaws[i],
                worldSpace: true,
                groundBottom: true,
                alignLongestHorizontalToZ: false,
                addBoxCollider: true);
            if (tGo != null)
            {
                AutomatedSentryTurret t = tGo.AddComponent<AutomatedSentryTurret>();
                t.Initialize(names[i], playerTransform, yaws[i], hasMissiles[i] ? 270f : 240f, i * 0.9f, float.PositiveInfinity, 180f);
                if (hasMissiles[i])
                {
                    t.ConfigureAntiAirMissiles(true, maxRange: 210f, fireInterval: 4.5f, missileDamage: 26f, salvoCount: 1);
                }
                cityTurrets.Add(t);
            }

            if (sandbagPrefab != null)
            {
                Vector3 fwd = Quaternion.Euler(0f, yaws[i], 0f) * Vector3.forward;
                RealisticPropHelper.SpawnFittedHorizontal(
                    cityRoot.transform, "CityTurretSandbag_" + i, sandbagPrefab,
                    new Vector3(3.4f, 1.15f, 1.2f), positions[i] + fwd * 2.4f, yaws[i],
                    worldSpace: true, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
        }

        // Tashqi chorrahalarda joylashgan 4 ta Havo-Mudofaa (SAM) raketa qurilmasi — vertolyotda uchganda tez quvib yuruvchi raketalar otadi:
        Vector3[] samPositions =
        {
            new Vector3(-150f, 0f,  73f),
            new Vector3(-150f, 0f, -73f),
            new Vector3(   0f, 0f, 150f),
            new Vector3(  73f, 0f,-150f)
        };
        float[] samYaws = { 90f, 45f, 180f, 0f };
        string[] samNames = { "SAM_SHIMOL_GARB", "SAM_JANUB_GARB", "SAM_SHIMOL_BOZOR", "SAM_JANUB_SHARQ" };
        int[] samSalvos = { 2, 1, 2, 1 };

        for (int i = 0; i < samPositions.Length; i++)
        {
            GameObject sGo = RealisticPropHelper.SpawnFittedByMaxDim(
                cityRoot.transform,
                "CitySamBattery_" + i,
                turretPrefab,
                2.45f,
                samPositions[i],
                samYaws[i],
                worldSpace: true,
                groundBottom: true,
                alignLongestHorizontalToZ: false,
                addBoxCollider: true);
            if (sGo != null)
            {
                AutomatedSentryTurret sam = sGo.AddComponent<AutomatedSentryTurret>();
                sam.Initialize(samNames[i], playerTransform, samYaws[i], 290f, i * 1.15f, float.PositiveInfinity, 180f);
                sam.ConfigureAntiAirMissiles(true, maxRange: 225f, fireInterval: 4.3f, missileDamage: 26f, salvoCount: samSalvos[i]);
                citySamTurrets.Add(sam);
            }

            // Har bir SAM batareya yonida haqiqiy beton bunker yoki nazorat posti:
            GameObject fortPrefab = (i % 2 == 0) ? bunkerPrefab : checkpointPrefab;
            if (fortPrefab != null)
            {
                Vector3 side = Quaternion.Euler(0f, samYaws[i] + 90f, 0f) * Vector3.forward;
                RealisticPropHelper.SpawnFittedHorizontal(
                    cityRoot.transform, "CitySamFort_" + i, fortPrefab,
                    new Vector3(4.8f, 3.0f, 4.2f), samPositions[i] + side * 4.6f, samYaws[i],
                    worldSpace: true, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
        }
    }

    private void SpawnDrone(string name, Vector3 pos, float hp)
    {
        GameObject dObj = new GameObject(name);
        FlyingCombatDrone drone = dObj.AddComponent<FlyingCombatDrone>();
        drone.Initialize(pos, playerTransform, hp);
        cityDrones.Add(drone);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (radioToastTimer > 0f) radioToastTimer = Mathf.Max(0f, radioToastTimer - dt);

        if (matchManager == null || matchManager.Mode != MatchMode.OpenCity || IsMissionComplete) return;
        if (matchManager.IsPaused || matchManager.IsLocalDead) return;

        if (relayDishPivot != null)
        {
            relayDishPivot.Rotate(Vector3.up, dt * 38f, Space.Self);
        }
        if (intelDishPivot != null)
        {
            intelDishPivot.Rotate(Vector3.up, -dt * 42f, Space.Self);
        }

        // Olov bochkalarining jonli miltillashi va ko'tariluvchi tutun ustunlari:
        float now = Time.time;
        for (int i = 0; i < fireLights.Count; i++)
        {
            if (fireLights[i] != null)
            {
                fireLights[i].intensity = 7.8f + Mathf.Sin(now * 11.5f + i * 2.1f) * 2.2f + Mathf.Sin(now * 19.3f + i) * 1.1f;
            }
        }
        for (int i = 0; i < smokePuffs.Count; i++)
        {
            CitySmokePuff p = smokePuffs[i];
            if (p.Tr == null) continue;
            p.Phase = (p.Phase + dt * p.Speed) % 1f;
            float u = p.Phase;
            p.Tr.position = p.Origin + new Vector3(Mathf.Sin(u * 6.28f + i) * 0.45f, u * 5.2f, u * 0.9f);
            float s = Mathf.Lerp(0.45f, 1.45f, u) * Mathf.Clamp01((1f - u) * 3.5f);
            p.Tr.localScale = Vector3.one * s;
            smokePuffs[i] = p;
        }

        districtStreamTimer -= dt;
        if (districtStreamTimer <= 0f)
        {
            districtStreamTimer = 0.40f;
            UpdateDistrictStreaming(false);
            CheckCityZoneTransitionAudio();
        }

        UpdateMetroStationEntrance(dt);
        if (metroDescentTriggered) return;

        UpdateStageLogic(dt);
    }

    private void UpdateMetroStationEntrance(float dt)
    {
        float pulse = 1f + Mathf.Sin(Time.time * 3.6f) * 0.08f;
        if (metroPortalRingTr != null)
        {
            metroPortalRingTr.localScale = new Vector3(3.2f * pulse, 0.03f, 3.2f * pulse);
        }
        if (metroBeaconBeamTr != null)
        {
            metroBeaconBeamTr.localScale = new Vector3(0.26f * pulse, 14f, 0.26f * pulse);
        }
        if (metroTunnelLight != null)
        {
            metroTunnelLight.intensity = 14.5f + Mathf.Sin(Time.time * 4.2f) * 2.5f;
        }

        if (metroDescentTriggered)
        {
            metroDescentTimer -= dt;
            if (metroDescentTimer <= 0f && matchManager != null)
            {
                matchManager.AdvanceToMetroFromCity();
            }
            return;
        }

        nearMetroEntrance = false;
        if (playerTransform == null || IsPlayerOperatingVehicle) return;

        Vector3 p = playerTransform.position;
        Vector2 pXZ = new Vector2(p.x, p.z);
        float distToPortalSq = (pXZ - new Vector2(MetroPortalTriggerPos.x, MetroPortalTriggerPos.z)).sqrMagnitude;
        float distToDoorSq = (pXZ - new Vector2(MetroStationDoorPos.x, MetroStationDoorPos.z)).sqrMagnitude;

        if (p.y <= 3.5f && (distToPortalSq <= 4.8f * 4.8f || distToDoorSq <= 5.4f * 5.4f))
        {
            nearMetroEntrance = true;
            Keyboard kb = Keyboard.current;
            bool walkedInsideTunnel = distToPortalSq <= 2.35f * 2.35f;
            bool pressedEnter = kb != null && kb.eKey.wasPressedThisFrame;
            if (walkedInsideTunnel || pressedEnter)
            {
                BeginMetroDescent();
            }
        }
    }

    private void BeginMetroDescent()
    {
        if (metroDescentTriggered) return;
        metroDescentTriggered = true;
        nearMetroEntrance = false;
        metroDescentTimer = 0.42f;
        if (ambientAudio != null)
        {
            AudioClip c = TacticalAudioBank.GetTerminalHackClip() ?? TacticalAudioBank.GetLaserGateDownClip();
            if (c != null) ambientAudio.PlayOneShot(c, 0.92f);
        }
        ShowRadioToast("METRO BEKATIGA TUSHILMOQDA — 3-BOSQICH: YER OSTI METROSI BOSHLANADI!", 3.0f);
    }

    private void CheckCityZoneTransitionAudio()
    {
        if (playerTransform == null || ambientAudio == null) return;
        Vector3 p = playerTransform.position;
        int zoneId;
        if (Mathf.Abs(p.x) < 72f && Mathf.Abs(p.z) < 72f) zoneId = 0; // Markaziy Zavod Majmuasi
        else if (p.z >= 180f) zoneId = 1; // Shimoliy Aeroport / Stadion / Tranzit
        else if (p.z <= -180f) zoneId = 2; // Janubiy Megapolis Bulvari
        else if (p.x <= -140f) zoneId = 3; // G'arbiy Biznes & Sanoat Serveri
        else if (p.x >= 140f) zoneId = 4; // Sharqiy Neft Zavodi & Harbiy Garnizon
        else if (p.x > 65f && p.z > 20f) zoneId = 5; // Helipad Aviabaza
        else zoneId = 6; // Shahar Halqa Ko'chalari

        if (lastCityZoneId < 0)
        {
            lastCityZoneId = zoneId;
            return;
        }
        if (zoneId != lastCityZoneId)
        {
            lastCityZoneId = zoneId;
            if (Time.time - lastCityZoneSoundTime >= 11f)
            {
                lastCityZoneSoundTime = Time.time;
                AudioClip sting = TacticalAudioBank.GetZoneTransitionStingerClip(zoneId);
                if (sting != null) ambientAudio.PlayOneShot(sting, 0.88f);
            }
        }
    }

    private void PlayStageChime()
    {
        if (ambientAudio != null)
        {
            AudioClip c = TacticalAudioBank.GetZoneTransitionStingerClip(stageSoundVariant++);
            if (c != null) ambientAudio.PlayOneShot(c, 0.94f);
        }
    }

    private void UpdateStageLogic(float dt)
    {
        switch (stage)
        {
            case CityStage.ClearPlazaZombies:
            {
                int deadZombies = CountDeadStreetZombies();
                LabMonsterAgent nearestPlazaZ = null;
                float bestPlazaSq = float.MaxValue;
                Vector3 pRef = playerTransform != null ? playerTransform.position : Vector3.zero;
                for (int i = 0; i < cityMonsters.Count; i++)
                {
                    LabMonsterAgent zm = cityMonsters[i];
                    if (zm == null || zm.IsDead) continue;
                    float sq = (zm.transform.position - pRef).sqrMagnitude;
                    if (sq < bestPlazaSq)
                    {
                        bestPlazaSq = sq;
                        nearestPlazaZ = zm;
                    }
                }
                ActiveObjectivePos = (deadZombies >= 8 && nearestPlazaZ != null)
                    ? nearestPlazaZ.transform.position + Vector3.up * 1.4f
                    : new Vector3(0f, 1.5f, 0f);
                if (deadZombies >= initialZombieTargetCount)
                {
                    stage = CityStage.ClearFactoryComplex;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, -6f);
                    ActiveObjectivePos = new Vector3(-38f, 2.0f, -44f);
                    ShowRadioToast("1/11 BAJARILDI! 4 ta Katta Zavod Sexidagi askarlar va 2 ta Zavod Bio-Generatorini yo'q qiling!", 6.5f);
                }
                break;
            }

            case CityStage.ClearFactoryComplex:
            {
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                int aliveFactoryBots = 0;
                int aliveGens = 0;
                Vector3 bestTargetPos = new Vector3(-38f, 2.0f, -44f);
                float bestSq = float.MaxValue;

                for (int i = 0; i < factoryBots.Count; i++)
                {
                    ArenaBotAgent b = factoryBots[i];
                    if (b == null || b.IsDead) continue;
                    aliveFactoryBots++;
                    float sq = (b.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; bestTargetPos = b.transform.position + Vector3.up * 1.8f; }
                }
                for (int i = 0; i < factoryTargets.Count; i++)
                {
                    OpenCityDestructibleTarget ft = factoryTargets[i];
                    if (ft == null || ft.IsDestroyed) continue;
                    aliveGens++;
                    float sq = (ft.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; bestTargetPos = ft.transform.position + Vector3.up * 2.4f; }
                }

                ActiveObjectivePos = bestTargetPos;
                if (aliveFactoryBots == 0 && aliveGens == 0)
                {
                    stage = CityStage.HackWestRelay;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, 6f);
                    ActiveObjectivePos = relayTerminalObj != null ? relayTerminalObj.transform.position + Vector3.up * 1.6f : new Vector3(-92.5f, 1.6f, 92.5f);
                    ShowRadioToast("2/11 BAJARILDI! G'arbiy Aloqa Postiga (-92, 92) borib [E] bilan aloqani uzing!", 6.5f);
                }
                break;
            }

            case CityStage.HackWestRelay:
            {
                Vector3 termPos = relayTerminalObj != null ? relayTerminalObj.transform.position : new Vector3(-92.5f, 0f, 92.5f);
                ActiveObjectivePos = termPos + Vector3.up * 1.6f;
                if (playerTransform != null && !IsPlayerOperatingVehicle)
                {
                    float dSq = (playerTransform.position - termPos).sqrMagnitude;
                    Keyboard kb = Keyboard.current;
                    if (dSq <= 4.6f * 4.6f && kb != null && kb.eKey.isPressed)
                    {
                        relayHackProgress = Mathf.Min(1f, relayHackProgress + dt / 2.6f);
                        if (relayHackProgress >= 1f)
                        {
                            if (relayScreenRend != null) relayScreenRend.material.color = new Color(0.24f, 0.96f, 0.48f);
                            if (relayLight != null) relayLight.color = new Color(0.24f, 0.96f, 0.48f);
                            stage = CityStage.DestroyTurretCheckpoints;
                            PlayStageChime();
                            CurrentCheckpointPos = new Vector3(-80f, 0.1f, 76f);
                            ShowRadioToast("3/11 BAJARILDI! Shahar chorrahalaridagi 4 ta Avtomat Turel blokpostini portlating!", 7.0f);
                        }
                    }
                    else
                    {
                        relayHackProgress = Mathf.Max(0f, relayHackProgress - dt * 0.25f);
                    }
                }
                break;
            }

            case CityStage.DestroyTurretCheckpoints:
            {
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                int aliveTurrets = 0;
                float bestSq = float.MaxValue;
                AutomatedSentryTurret nearest = null;
                for (int i = 0; i < cityTurrets.Count; i++)
                {
                    AutomatedSentryTurret t = cityTurrets[i];
                    if (t == null || t.IsDestroyed) continue;
                    aliveTurrets++;
                    float sq = (t.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; nearest = t; }
                }
                if (nearest != null)
                {
                    ActiveObjectivePos = nearest.transform.position + Vector3.up * 1.6f;
                }
                if (aliveTurrets == 0)
                {
                    stage = CityStage.EliminateOutposts;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, 0f);
                    ShowRadioToast("4/11 BAJARILDI! Sharqiy (165, -80) va Janubiy (-80, -165) Askar Garnizonlarini tor-mor qiling!", 7.0f);
                }
                break;
            }

            case CityStage.EliminateOutposts:
            {
                ArenaBotAgent nearestOutpostBot = null;
                float bestSq = float.MaxValue;
                int aliveCount = 0;
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                for (int i = 0; i < outpostBots.Count; i++)
                {
                    ArenaBotAgent b = outpostBots[i];
                    if (b == null || b.IsDead) continue;
                    aliveCount++;
                    float sq = (b.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        nearestOutpostBot = b;
                    }
                }
                if (nearestOutpostBot != null)
                {
                    ActiveObjectivePos = nearestOutpostBot.transform.position + Vector3.up * 1.8f;
                }
                if (aliveCount == 0)
                {
                    stage = CityStage.InterceptDroneSwarm;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, -80f);
                    ShowRadioToast("5/11 BAJARILDI! Shahar osmonidagi kamida 4 ta Dushman Dronini urib tushiring!", 7.0f);
                }
                break;
            }

            case CityStage.InterceptDroneSwarm:
            {
                int deadDrones = CountDestroyedCityDrones();
                int goal = Mathf.Min(DroneInterceptGoal, cityDrones.Count);
                FlyingCombatDrone nearestDrone = null;
                float bestSq = float.MaxValue;
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                for (int i = 0; i < cityDrones.Count; i++)
                {
                    FlyingCombatDrone d = cityDrones[i];
                    if (d == null || d.IsDestroyed) continue;
                    float sq = (d.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; nearestDrone = d; }
                }
                if (nearestDrone != null)
                {
                    ActiveObjectivePos = nearestDrone.transform.position;
                }
                if (deadDrones >= goal)
                {
                    stage = CityStage.DestroySupplyDepots;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, -80f);
                    SpawnStageReinforcementWave();
                    ShowRadioToast("6/11 BAJARILDI! Shahar chetidagi 3 ta Dushman Yoqilg'i Omborini portlating!", 7.0f);
                }
                break;
            }

            case CityStage.DestroySupplyDepots:
            {
                OpenCityDestructibleTarget nearestDepot = null;
                float bestDepotSq = float.MaxValue;
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                int destroyedDepots = 0;
                for (int i = 0; i < depotTargets.Count; i++)
                {
                    OpenCityDestructibleTarget dep = depotTargets[i];
                    if (dep == null || dep.IsDestroyed) destroyedDepots++;
                    else
                    {
                        float sq = (dep.transform.position - refPos).sqrMagnitude;
                        if (sq < bestDepotSq)
                        {
                            bestDepotSq = sq;
                            nearestDepot = dep;
                        }
                    }
                }
                if (nearestDepot != null)
                {
                    ActiveObjectivePos = nearestDepot.transform.position + Vector3.up * 3.2f;
                }
                if (destroyedDepots >= depotTargets.Count && depotTargets.Count > 0)
                {
                    stage = CityStage.SecureIntelServer;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(-165f, 0.1f, 0f);
                    ActiveObjectivePos = intelTerminalObj != null ? intelTerminalObj.transform.position + Vector3.up * 1.6f : new Vector3(-180.5f, 1.6f, 14.5f);
                    ShowRadioToast("7/11 BAJARILDI! G'arbiy Sanoat Serveriga (-180, 14) borib [E] bilan kodni yuklang!", 7.0f);
                }
                break;
            }

            case CityStage.SecureIntelServer:
            {
                Vector3 serverPos = intelTerminalObj != null ? intelTerminalObj.transform.position : new Vector3(-180.5f, 0f, 14.5f);
                ActiveObjectivePos = serverPos + Vector3.up * 1.6f;
                if (playerTransform != null && !IsPlayerOperatingVehicle)
                {
                    float dSq = (playerTransform.position - serverPos).sqrMagnitude;
                    Keyboard kb = Keyboard.current;
                    if (dSq <= 4.6f * 4.6f && kb != null && kb.eKey.isPressed)
                    {
                        intelDownloadProgress = Mathf.Min(1f, intelDownloadProgress + dt / 2.8f);
                        if (intelDownloadProgress >= 1f)
                        {
                            if (intelScreenRend != null) intelScreenRend.material.color = new Color(0.24f, 0.96f, 0.48f);
                            if (intelLight != null) intelLight.color = new Color(0.24f, 0.96f, 0.48f);
                            stage = CityStage.DefeatCityAlphaBoss;
                            PlayStageChime();
                            CurrentCheckpointPos = new Vector3(-165f, 0.1f, 20f);
                            ShowRadioToast("8/11 BAJARILDI! Shimoldagi Shahar ALFA-MUTANT (0, 118) va uning 2 ta soqchisini yo'q qiling!", 7.0f);
                        }
                    }
                    else
                    {
                        intelDownloadProgress = Mathf.Max(0f, intelDownloadProgress - dt * 0.25f);
                    }
                }
                break;
            }

            case CityStage.DefeatCityAlphaBoss:
            {
                bool bossDead = cityBossMonster == null || cityBossMonster.IsDead;
                int aliveGuards = 0;
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                ArenaBotAgent nearGuard = null;
                float bestSq = float.MaxValue;
                for (int i = 0; i < bossGuards.Count; i++)
                {
                    ArenaBotAgent b = bossGuards[i];
                    if (b == null || b.IsDead) continue;
                    aliveGuards++;
                    float sq = (b.transform.position - refPos).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; nearGuard = b; }
                }

                if (!bossDead)
                {
                    ActiveObjectivePos = cityBossMonster.transform.position + Vector3.up * 2.2f;
                }
                else if (nearGuard != null)
                {
                    ActiveObjectivePos = nearGuard.transform.position + Vector3.up * 1.8f;
                }

                if (bossDead && aliveGuards == 0)
                {
                    stage = CityStage.HelicopterStrike;
                    PlayStageChime();
                    CurrentCheckpointPos = new Vector3(0f, 0.1f, 80f);
                    ShowRadioToast("9/11 BAJARILDI! Helipad (114, 52) dagi VERTOLYOTga o'tirib 4 ta Bio-Uyani portlating!", 7.0f);
                }
                break;
            }

            case CityStage.HelicopterStrike:
            {
                OpenCityDestructibleTarget nextTarget = null;
                float bestBioSq = float.MaxValue;
                Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
                int destroyedCount = 0;
                for (int i = 0; i < bioTargets.Count; i++)
                {
                    OpenCityDestructibleTarget bt = bioTargets[i];
                    if (bt == null || bt.IsDestroyed) destroyedCount++;
                    else
                    {
                        float sq = (bt.transform.position - refPos).sqrMagnitude;
                        if (sq < bestBioSq)
                        {
                            bestBioSq = sq;
                            nextTarget = bt;
                        }
                    }
                }

                if (cityHelicopter != null && !cityHelicopter.IsFlying && destroyedCount == 0)
                {
                    ActiveObjectivePos = cityHelicopter.transform.position + Vector3.up * 2.5f;
                }
                else if (nextTarget != null)
                {
                    ActiveObjectivePos = nextTarget.transform.position + Vector3.up * 4.5f;
                }

                if (destroyedCount >= bioTargets.Count && bioTargets.Count > 0)
                {
                    stage = CityStage.CityEvacuate;
                    PlayStageChime();
                    if (extractPortalObj != null) extractPortalObj.SetActive(false);
                    SpawnFinalC4AndExtractionSetup();
                    ShowRadioToast("SHAHAR BIO-UYALARI YO'Q QILINDI! Bio-Yadroga [E] bilan C4 o'rnating va 45 soniya Evakuatsiyani himoya qiling!", 7.5f);
                }
                break;
            }

            case CityStage.CityEvacuate:
            {
                if (!cityC4Detonated && cityC4Objective != null)
                {
                    ActiveObjectivePos = cityC4Objective.transform.position + Vector3.up * 2.2f;
                }
                else if (extractionDefenseActive && !extractionDefenseComplete)
                {
                    ActiveObjectivePos = MetroStationEntrancePos + Vector3.up * 2.2f;
                    extractionDefenseTimer = Mathf.Max(0f, extractionDefenseTimer - Time.deltaTime);
                    extractionWaveTimer -= Time.deltaTime;
                    if (extractionWaveTimer <= 0f)
                    {
                        extractionWaveTimer = 15.0f;
                        SpawnStageReinforcementWave();
                    }
                    if (extractionDefenseTimer <= 0f)
                    {
                        extractionDefenseComplete = true;
                        extractionDefenseActive = false;
                        PlayStageChime();
                        ShowRadioToast("EVAKUATSIYA TAYYOR! Yashil belgiga (M) kirib operatsiyani yakunlang!", 7.0f);
                    }
                }
                else
                {
                    ActiveObjectivePos = MetroStationEntrancePos + Vector3.up * 2.0f;
                    if (!metroDescentTriggered && playerTransform != null)
                    {
                        Vector3 delta = playerTransform.position - MetroStationEntrancePos;
                        delta.y = 0f;
                        if (delta.sqrMagnitude <= 4.6f * 4.6f && playerTransform.position.y <= 3.5f && !IsPlayerOperatingVehicle)
                        {
                            if (matchManager != null && matchManager.IsFullCampaignSequence)
                            {
                                TriggerVictory();
                            }
                            else
                            {
                                BeginMetroDescent();
                            }
                        }
                    }
                }
                break;
            }
        }
    }

    private void SpawnCityBarrelsAndGunshipBoss()
    {
        if (cityRoot == null) return;
        Transform root = cityRoot.transform;

        // Shahar maydonlari, zavod va garnizonlar bo'ylab 16 ta portlovchi qizil bochka:
        Vector3[] barrelSpots =
        {
            new Vector3(-16f, 0f, -68f), new Vector3( 16f, 0f, -68f),
            new Vector3(-24f, 0f, -22f), new Vector3( 24f, 0f, -22f),
            new Vector3(-62f, 0f, -14f), new Vector3( 62f, 0f,  14f),
            new Vector3(-86f, 0f,  84f), new Vector3( 86f, 0f, -84f),
            new Vector3(-12f, 0f,  42f), new Vector3( 12f, 0f,  42f),
            new Vector3(-160f, 0f, 18f), new Vector3( 160f, 0f, -18f),
            new Vector3(-10f, 0f, 114f), new Vector3( 10f, 0f, 114f),
            new Vector3( 22f, 0f, -92f), new Vector3( 10f, 0f, -90f)
        };
        for (int i = 0; i < barrelSpots.Length; i++)
        {
            ExplosiveFuelBarrel.Spawn(root, "City_ExplosiveBarrel_" + i, barrelSpots[i], i * 29f);
        }

        // Shahar osmonida patrul qiluvchi Dushman Jangovar Vertolyoti — Boss ("KOBRA-01"):
        hostileGunshipBoss = EnemyAttackHelicopter.SpawnBoss(
            new Vector3(48f, 30f, 132f),
            playerTransform,
            1200f,
            "KOBRA-01 JANGOVAR VERTOLYOT");
    }

    private void SpawnFinalC4AndExtractionSetup()
    {
        if (cityRoot == null || cityC4Objective != null) return;
        Vector3 c4Pos = MetroStationEntrancePos + new Vector3(-7.5f, 0f, 6.5f);

        GameObject coreVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        coreVisual.name = "CityFinal_BioCoreTarget";
        coreVisual.transform.SetParent(cityRoot.transform, false);
        coreVisual.transform.position = c4Pos + Vector3.up * 1.3f;
        coreVisual.transform.localScale = new Vector3(1.8f, 1.3f, 1.8f);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { color = new Color(0.68f, 0.16f, 0.10f) };
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.85f, 0.22f, 0.08f) * 2.2f);
        coreVisual.GetComponent<Renderer>().sharedMaterial = m;

        cityC4Objective = C4ExplosiveObjective.Spawn(
            cityRoot.transform,
            "CityFinal_C4_Charge",
            "BIO-RELE YADROSIGA C4 O'RNATING",
            c4Pos,
            playerTransform,
            coreVisual,
            OnFinalC4Detonated);
    }

    private void OnFinalC4Detonated()
    {
        cityC4Detonated = true;
        extractionDefenseActive = true;
        extractionDefenseComplete = false;
        extractionDefenseTimer = 45.0f;
        extractionWaveTimer = 4.0f;
        PlayStageChime();

        if (cityRoot != null)
        {
            TacticalVfxBank.SpawnAmbientSmokePlume(cityRoot.transform, MetroStationEntrancePos + Vector3.up * 0.4f, 2.6f);
        }
        if (hostileGunshipBoss == null || hostileGunshipBoss.IsDestroyed)
        {
            hostileGunshipBoss = EnemyAttackHelicopter.SpawnBoss(
                MetroStationEntrancePos + new Vector3(45f, 32f, 45f),
                playerTransform,
                1100f,
                "KOBRA-02 EVAKUATSIYA BOSSI");
        }
        ShowRadioToast("C4 PORTLADI! 45 SONIYA EVAKUATSIYA ZONASINI HIMOYA QILING — DUSHMAN VERTOLYOTI VA TO'LQIN KELMOQDA!", 7.5f);
    }

    private void TriggerVictory()
    {
        if (victoryTriggered) return;
        victoryTriggered = true;
        stage = CityStage.Victory;
        IsMissionComplete = true;
        missionElapsedTime = Time.time - missionStartTime;

        for (int i = 0; i < cityCars.Count; i++) if (cityCars[i] != null && cityCars[i].IsDriving) cityCars[i].ExitCar(true);
        if (cityHelicopter != null && cityHelicopter.IsFlying) cityHelicopter.ExitHelicopter(true);

        if (matchManager != null)
        {
            if (matchManager.localMovement != null) matchManager.localMovement.InputEnabled = false;
            if (matchManager.fpsWeapon != null) matchManager.fpsWeapon.InputEnabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SpawnStageReinforcementWave()
    {
        Vector3[] extraGuards =
        {
            new Vector3(-165f, 0f, 24f), new Vector3(-188f, 0f, 6f),
            new Vector3(-165f, 0f, -155f), new Vector3(165f, 0f, -155f)
        };
        for (int i = 0; i < extraGuards.Length; i++)
        {
            SpawnSoldier($"ReinfSoldier_{i}", extraGuards[i], extraGuards[i], 24f, 54f, 125f, 30f, false);
        }

        string[] zPrefabs =
        {
            "Monsters/Zombie/Prefabs/Zombie3",
            "Monsters/Zombie/Prefabs/Zombie2",
            "Monsters/Zombie/Prefabs/Zombie3"
        };
        Vector3[] extraZ =
        {
            new Vector3(-172f, 0f, 188f), new Vector3(-186f, 0f, 174f),
            new Vector3(-172f, 0f, -188f), new Vector3(172f, 0f, -188f),
            new Vector3(-174f, 0f, 12f), new Vector3(-190f, 0f, 20f)
        };
        for (int i = 0; i < extraZ.Length; i++)
        {
            SpawnRoamingZombie($"ReinfZombie_{i}", extraZ[i], zPrefabs[i % zPrefabs.Length], 150f, 30f);
        }
    }

    private int CountDeadStreetZombies()
    {
        int dead = 0;
        for (int i = 0; i < cityMonsters.Count; i++)
        {
            if (cityMonsters[i] == null || cityMonsters[i].IsDead) dead++;
        }
        return dead;
    }

    private int CountDestroyedCityDrones()
    {
        int destroyed = 0;
        for (int i = 0; i < cityDrones.Count; i++)
        {
            if (cityDrones[i] == null || cityDrones[i].IsDestroyed) destroyed++;
        }
        return destroyed;
    }

    private int CountDeadOutpostSoldiers()
    {
        int dead = 0;
        for (int i = 0; i < outpostBots.Count; i++)
        {
            if (outpostBots[i] == null || outpostBots[i].IsDead) dead++;
        }
        return dead;
    }

    private static Material MakeEmissiveMat(Shader sh, Color baseCol, Color emitCol)
    {
        Material m = new Material(sh) { color = baseCol };
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emitCol);
        return m;
    }

    private GameObject MakeStaticBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localScale = scale;
        if (!collider)
        {
            Collider c = o.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        o.GetComponent<Renderer>().sharedMaterial = mat;
        staticBatchCandidates.Add(o);
        return o;
    }

    private GameObject MakeStaticCylinder(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool collider)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localRotation = rot;
        o.transform.localScale = scale;
        if (!collider)
        {
            Collider c = o.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        o.GetComponent<Renderer>().sharedMaterial = mat;
        staticBatchCandidates.Add(o);
        return o;
    }

    private static Light CreatePointLight(string name, Transform parent, Vector3 pos, Color col, float range, float intensity)
    {
        GameObject o = new GameObject(name);
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        Light l = o.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = col;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    private void EnsureStyles()
    {
        if (objTitleStyle != null) return;
        objTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        objTitleStyle.normal.textColor = new Color(0.28f, 0.96f, 0.56f);
        objSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        objSubStyle.normal.textColor = Color.white;
        checklistStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        checklistStyle.normal.textColor = Color.white;
        toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        toastStyle.normal.textColor = new Color(1.0f, 0.86f, 0.28f);
        waypointStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        waypointStyle.normal.textColor = new Color(0.24f, 0.96f, 1.0f);
        promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        promptStyle.normal.textColor = new Color(1.0f, 0.78f, 0.22f);
        victoryTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        victoryTitleStyle.normal.textColor = new Color(0.28f, 0.98f, 0.52f);
        victoryBodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
        victoryBodyStyle.normal.textColor = Color.white;
        btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold };
    }

    void OnGUI()
    {
        if (matchManager == null || matchManager.Mode != MatchMode.OpenCity) return;
        if (solidTex == null) { solidTex = new Texture2D(1, 1); solidTex.SetPixel(0, 0, Color.white); solidTex.Apply(); }
        EnsureStyles();

        if (IsMissionComplete)
        {
            DrawVictoryOverlay();
            return;
        }
        if (matchManager.IsPaused || matchManager.IsLocalDead) return;
        DrawMetroEntrancePrompt();
        DrawExtractionDefenseHud();
    }

    private void DrawExtractionDefenseHud()
    {
        if (!extractionDefenseActive || extractionDefenseComplete) return;
        const float w = 310f;
        const float h = 34f;
        float x = (Screen.width - w) * 0.5f;
        float y = 26f;

        GUI.color = new Color(0.04f, 0.12f, 0.08f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        float fill = 1f - Mathf.Clamp01(extractionDefenseTimer / 45f);
        GUI.color = new Color(0.22f, 0.94f, 0.48f, 0.92f);
        GUI.DrawTexture(new Rect(x + 2f, y + h - 5f, (w - 4f) * fill, 3f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y + 3f, w, h - 8f), $"EVAKUATSIYA HIMOYASI: {Mathf.CeilToInt(extractionDefenseTimer)} s", promptStyle);
    }

    private void DrawMetroEntrancePrompt()
    {
        if (!nearMetroEntrance || metroDescentTriggered || IsPlayerOperatingVehicle) return;

        const float w = 228f;
        const float h = 30f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 46f;

        GUI.color = new Color(0.03f, 0.08f, 0.12f, 0.90f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.22f, 0.92f, 1.0f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y + 3f, w, h - 4f), "[E]  METROGA TUSHISH", promptStyle);
    }

    private void DrawObjectiveBanner()
    {
        string obj = string.Empty;
        switch (stage)
        {
            case CityStage.ClearPlazaZombies:
                obj = $"1/11 TOPSHIRIQ: Markaziy Maydon zombilarini yo'q qiling ({Mathf.Min(initialZombieTargetCount, CountDeadStreetZombies())}/{initialZombieTargetCount})";
                break;
            case CityStage.ClearFactoryComplex:
                int fDone = 0;
                for (int i = 0; i < factoryTargets.Count; i++) if (factoryTargets[i] == null || factoryTargets[i].IsDestroyed) fDone++;
                obj = $"2/11 TOPSHIRIQ: Zavod askarlari va 2 ta Bio-Generatorni yo'q qiling ({fDone}/{factoryTargets.Count})";
                break;
            case CityStage.HackWestRelay:
                obj = "3/11 TOPSHIRIQ: G'arbiy Aloqa Postiga (-92, 92) borib [E] bilan aloqani uzing";
                break;
            case CityStage.DestroyTurretCheckpoints:
                int tDone = 0;
                for (int i = 0; i < cityTurrets.Count; i++) if (cityTurrets[i] == null || cityTurrets[i].IsDestroyed) tDone++;
                obj = $"4/11 TOPSHIRIQ: Shahar chorrahalaridagi 4 ta Avtomat Turelni portlating ({tDone}/{cityTurrets.Count})";
                break;
            case CityStage.EliminateOutposts:
                obj = $"5/11 TOPSHIRIQ: Sharqiy va Janubiy Askar Garnizonlarini yo'q qiling ({CountDeadOutpostSoldiers()}/{outpostBots.Count})";
                break;
            case CityStage.InterceptDroneSwarm:
                int drGoal = Mathf.Min(DroneInterceptGoal, cityDrones.Count);
                obj = $"6/11 TOPSHIRIQ: Dushman Dronlarini urib tushiring ({Mathf.Min(drGoal, CountDestroyedCityDrones())}/{drGoal})";
                break;
            case CityStage.DestroySupplyDepots:
                int depDone = 0;
                for (int i = 0; i < depotTargets.Count; i++) if (depotTargets[i] == null || depotTargets[i].IsDestroyed) depDone++;
                obj = $"7/11 TOPSHIRIQ: 3 ta Yoqilg'i Omborini portlating ({depDone}/{depotTargets.Count})";
                break;
            case CityStage.SecureIntelServer:
                obj = "8/11 TOPSHIRIQ: Sanoat Serveridan (-180, 14) [E] bilan evakuatsiya kodini yuklang";
                break;
            case CityStage.DefeatCityAlphaBoss:
                obj = "9/11 TOPSHIRIQ: Shahar ALFA-MUTANT (0, 118) va soqchilarini yo'q qiling";
                break;
            case CityStage.HelicopterStrike:
                int done = 0;
                for (int i = 0; i < bioTargets.Count; i++) if (bioTargets[i] == null || bioTargets[i].IsDestroyed) done++;
                obj = $"10/11 TOPSHIRIQ: Vertolyot (114, 52) bilan 4 ta Bio-Uyani yo'q qiling ({done}/{bioTargets.Count})";
                break;
            case CityStage.CityEvacuate:
                obj = "11/11 TOPSHIRIQ: Markaziy Maydondagi (0, 0) Yashil Evakuatsiya zonasiga qo'ning";
                break;
        }

        const float w = 640f;
        const float h = 48f;
        float x = (Screen.width - w) * 0.5f;
        GUI.color = new Color(0.04f, 0.07f, 0.11f, 0.86f);
        GUI.DrawTexture(new Rect(x, 14f, w, h), solidTex);
        GUI.color = Color.white;
        string cityBannerTitle = (matchManager != null && matchManager.IsFullCampaignSequence)
            ? "3/3 BOSQICH: KATTA SHAHAR (FINAL)"
            : "KATTA SHAHAR (OPEN CITY)";
        GUI.Label(new Rect(x + 8f, 17f, w - 16f, 20f), cityBannerTitle, objTitleStyle);
        GUI.Label(new Rect(x + 8f, 37f, w - 16f, 22f), obj, objSubStyle);
    }

    private void DrawMissionChecklist()
    {
        const float x = 22f;
        const float y = 166f;
        const float w = 264f;
        const float h = 152f;

        GUI.color = new Color(0.03f, 0.06f, 0.11f, 0.78f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.24f, 0.85f, 1.0f, 0.65f);
        GUI.DrawTexture(new Rect(x, y, w, 2f), solidTex);

        int deadZ = Mathf.Min(initialZombieTargetCount, CountDeadStreetZombies());
        int deadOutpost = CountDeadOutpostSoldiers();
        int depotsDone = 0;
        for (int i = 0; i < depotTargets.Count; i++) if (depotTargets[i] == null || depotTargets[i].IsDestroyed) depotsDone++;
        int nestsDone = 0;
        for (int i = 0; i < bioTargets.Count; i++) if (bioTargets[i] == null || bioTargets[i].IsDestroyed) nestsDone++;

        DrawChecklistLine(x + 8f, y + 6f,   w - 16f, stage > CityStage.ClearPlazaZombies,   stage == CityStage.ClearPlazaZombies,
            $"1. Maydon zombilari ({deadZ}/{initialZombieTargetCount})");
        DrawChecklistLine(x + 8f, y + 26f,  w - 16f, stage > CityStage.ClearFactoryComplex, stage == CityStage.ClearFactoryComplex,
            "2. Zavod majmuasi va generatorlar");
        DrawChecklistLine(x + 8f, y + 46f,  w - 16f, stage > CityStage.HackWestRelay,       stage == CityStage.HackWestRelay,
            "3. Aloqa Posti (-92, 92) [E]");
        DrawChecklistLine(x + 8f, y + 66f,  w - 16f, stage > CityStage.DestroyTurretCheckpoints, stage == CityStage.DestroyTurretCheckpoints,
            $"4. Shahar turellari ({cityTurrets.Count})");
        DrawChecklistLine(x + 8f, y + 86f,  w - 16f, stage > CityStage.EliminateOutposts,   stage == CityStage.EliminateOutposts,
            $"5. Garnizon askarlari ({deadOutpost}/{outpostBots.Count})");
        DrawChecklistLine(x + 8f, y + 106f, w - 16f, stage > CityStage.InterceptDroneSwarm, stage == CityStage.InterceptDroneSwarm,
            $"6. Dronlarni urish ({Mathf.Min(DroneInterceptGoal, CountDestroyedCityDrones())}/{DroneInterceptGoal})");
        DrawChecklistLine(x + 8f, y + 126f, w - 16f, stage > CityStage.DestroySupplyDepots, stage == CityStage.DestroySupplyDepots,
            $"7. Omborlar ({depotsDone}/{depotTargets.Count}) & Server (-180, 14)");
        DrawChecklistLine(x + 8f, y + 146f, w - 16f, stage > CityStage.HelicopterStrike,    stage == CityStage.HelicopterStrike || stage == CityStage.DefeatCityAlphaBoss,
            $"8-11. Boss, Vertolyot ({nestsDone}/{bioTargets.Count}) & Evac");
        GUI.color = Color.white;
    }

    private void DrawChecklistLine(float x, float y, float w, bool done, bool active, string label)
    {
        checklistStyle.normal.textColor = done
            ? new Color(0.32f, 0.96f, 0.56f)
            : (active ? new Color(1.0f, 0.86f, 0.28f) : new Color(0.62f, 0.68f, 0.76f));
        string prefix = done ? "✓ " : (active ? "▶ " : "• ");
        GUI.Label(new Rect(x, y, w, 19f), prefix + label, checklistStyle);
    }

    private void DrawWaypoint()
    {
        if (playerCamera == null) return;
        Vector3 sp = playerCamera.WorldToScreenPoint(ActiveObjectivePos);
        float dist = playerTransform != null ? Vector3.Distance(playerTransform.position, ActiveObjectivePos) : 0f;

        bool behind = sp.z < 0f;
        float sx = behind ? (Screen.width - sp.x) : sp.x;
        float sy = behind ? Screen.height - 96f : (Screen.height - sp.y);
        sx = Mathf.Clamp(sx, 40f, Screen.width - 40f);
        sy = Mathf.Clamp(sy, 72f, Screen.height - 96f);

        GUI.color = stage == CityStage.CityEvacuate ? new Color(0.24f, 1.0f, 0.48f, 0.95f) : new Color(0.24f, 0.96f, 1.0f, 0.95f);
        GUI.DrawTexture(new Rect(sx - 6f, sy - 6f, 12f, 12f), solidTex);
        GUI.color = Color.white;
    }

    private void DrawHackPrompt()
    {
        if (playerTransform == null || IsPlayerOperatingVehicle) return;

        bool isRelayStage = stage == CityStage.HackWestRelay && relayTerminalObj != null
            && (playerTransform.position - relayTerminalObj.transform.position).sqrMagnitude <= 4.6f * 4.6f;
        bool isIntelStage = stage == CityStage.SecureIntelServer && intelTerminalObj != null
            && (playerTransform.position - intelTerminalObj.transform.position).sqrMagnitude <= 4.6f * 4.6f;
        if (!isRelayStage && !isIntelStage) return;

        float progress = isRelayStage ? relayHackProgress : intelDownloadProgress;
        string labelText = isRelayStage
            ? "[E] USHLAB TURING: ALOQA TERMINALI"
            : "[E] USHLAB TURING: SANOAT SERVERI (KOD YUKLASH)";

        const float w = 390f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 56f;
        GUI.color = new Color(0.04f, 0.08f, 0.12f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, 46f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y + 4f, w, 22f), labelText, promptStyle);
        GUI.color = new Color(0.16f, 0.22f, 0.28f, 1f);
        GUI.DrawTexture(new Rect(x + 24f, y + 30f, w - 48f, 8f), solidTex);
        GUI.color = new Color(0.24f, 0.96f, 0.54f, 1f);
        GUI.DrawTexture(new Rect(x + 24f, y + 30f, (w - 48f) * Mathf.Clamp01(progress), 8f), solidTex);
        GUI.color = Color.white;
    }

    private void DrawVictoryOverlay()
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.84f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), solidTex);

        const float w = 500f;
        const float h = 290f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        GUI.color = new Color(0.07f, 0.11f, 0.16f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.24f, 0.94f, 0.54f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 4f), solidTex);
        GUI.color = Color.white;

        bool fullCampaign = matchManager != null && matchManager.IsFullCampaignSequence;
        string vTitle = fullCampaign ? "KAMPANIYA TO'LIQ G'ALABA BILAN YAKUNLANDI!" : "G'ALABA! KATTA SHAHAR OZOD QILINDI!";
        int hs = matchManager != null ? matchManager.SessionHeadshots : 0;
        int acc = matchManager != null ? matchManager.SessionAccuracyPercent : 0;
        string rank = matchManager != null ? matchManager.GetSessionCombatRank() : "A";
        string vBody = fullCampaign
            ? $"1. Arena ✓   2. Metro Baza ✓   3. Katta Shahar ✓\n" +
              $"Vaqt: {missionElapsedTime:F1} s  |  Dushmanlar: {killsCount}  |  Headshot: {hs}\n" +
              $"Otish aniqligi: {acc}%   |   Jangovar daraja (Rank): [ {rank} ]"
            : $"Vaqt: {missionElapsedTime:F1} s  |  Dushmanlar: {killsCount}  |  Headshot: {hs}\n" +
              $"Otish aniqligi: {acc}%   |   Jangovar daraja (Rank): [ {rank} ]\n" +
              "Barcha shahar missiyalari va evakuatsiya bajarildi!";

        GUI.Label(new Rect(x + 20f, y + 20f, w - 40f, 36f), vTitle, victoryTitleStyle);
        GUI.Label(new Rect(x + 20f, y + 66f, w - 40f, 108f), vBody, victoryBodyStyle);

        if (GUI.Button(new Rect(x + 28f, y + h - 68f, 212f, 44f), fullCampaign ? "KAMPANIYANI QAYTADAN" : "QAYTA O'YNASH", btnStyle))
        {
            if (fullCampaign) matchManager.StartFullCampaign(matchManager.LocalPlayerName);
            else matchManager.StartOpenCity(matchManager.LocalPlayerName);
        }
        if (GUI.Button(new Rect(x + w - 226f, y + h - 68f, 198f, 44f), "BOSH MENYUGA", btnStyle))
        {
            matchManager.ReturnToLobby();
        }
    }
}
