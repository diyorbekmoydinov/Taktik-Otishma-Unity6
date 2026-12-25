using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// "1-MISSIYA: METRO BAZA" — Call of Duty + Metro uslubidagi 5 zonali taktik kampaniya:
/// - Qorong'i yon xonalar ([F] Fonar bilan kirish, o'q-dori qutilari va pistirmalar)
/// - O'lgan askarlardan va harbiy qutilardan [E] bilan o'q yig'ish
/// - 4-zonada Bio-Laboratoriya maxluqlari va Qorong'i Karantin Xonasidagi [E] Terminalni buzish
/// </summary>
public class NeonMetroMissionController : MonoBehaviour
{
    private enum MissionStage
    {
        TunnelToBlastDoor = 0,
        HackSecurityTerminal = 1,
        CrossCityBridge = 2,
        HackQuarantineOverride = 3,
        ClearHeadquartersHall = 4,
        DefeatRooftopCommander = 5,
        DescendToUndergroundBase = 6,
        EnterExtractionPortal = 7,
        Completed = 8
    }

    public bool IsMissionActive { get; private set; }
    public bool IsMissionComplete { get; private set; }
    public bool IsPlayerDrivingEscapeCar => escapeCar != null && escapeCar.IsDriving;
    public Vector3 CurrentCheckpointPos { get; private set; } = new Vector3(0f, 0.25f, 2f);
    public float CurrentCheckpointYaw { get; private set; }

    private GameObject missionRoot;
    private readonly List<GameObject> hiddenSceneObjects = new List<GameObject>(16);
    private GameObject laserGateObj;
    private BoxCollider laserGateCollider;
    private Renderer terminalScreenRenderer;
    private Light terminalLight;
    private GameObject portalBeamObj;
    private Light portalBeaconLight;
    private GameObject z4LaserLockObj;
    private BoxCollider z4LaserLockCollider;
    private GameObject z5BunkerLockObj;
    private BoxCollider z5BunkerLockCollider;
    private Renderer quarantineScreenRenderer;
    private Light quarantineRoomLight;
    private Light z1DarkRoomLight;
    private Light z2DarkRoomLight;
    private bool quarantineUnlocked;
    private float darkLightFlickerTimer;

    private readonly List<Light> disabledDirectionalLights = new List<Light>(4);
    private bool hasSavedRenderSettings;
    private AmbientMode savedAmbientMode;
    private Color savedAmbientLight;
    private Color savedAmbientSkyColor;
    private Color savedAmbientEquatorColor;
    private Color savedAmbientGroundColor;
    private float savedAmbientIntensity;
    private float savedReflectionIntensity;
    private bool savedFog;
    private FogMode savedFogMode;
    private Color savedFogColor;
    private float savedFogDensity;
    private Material savedSkybox;
    private Light savedSun;

    private AudioSource missionAudio;
    private AudioSource ambientAudio;

    private Transform playerTransform;
    private PlayerMovement playerMovement;
    private Camera playerCamera;
    private ArenaMatchManager matchManager;

    private readonly List<ArenaBotAgent> missionBots = new List<ArenaBotAgent>(24);
    private readonly List<int> missionBotZones = new List<int>(24);
    private readonly List<LabMonsterAgent> missionMonsters = new List<LabMonsterAgent>(16);
    private readonly List<AutomatedSentryTurret> bunkerTurrets = new List<AutomatedSentryTurret>(4);
    private readonly List<FlyingCombatDrone> missionDrones = new List<FlyingCombatDrone>(12);
    private readonly List<OpenCityDestructibleTarget> undergroundReactors = new List<OpenCityDestructibleTarget>(4);
    private readonly List<Material> runtimeMats = new List<Material>(24);
    private readonly HashSet<Transform> dynamicSubtrees = new HashSet<Transform>();

    private GameObject z1RootObj;
    private GameObject z2RootObj;
    private GameObject z3RootObj;
    private GameObject z4RootObj;
    private GameObject z5RootObj;
    private GameObject z6RootObj;
    private GameObject skylineRootObj;
    private int currentSpawnZone = 1;

    private struct LabChamberEntry
    {
        public string Name;
        public Vector3 WorldPos;
        public float YawDeg;
        public bool IsBookHead;
        public string PrefabPath;
        public string AvatarPath;
        public string WalkState;
        public float MaxHp;
        public float MeleeDmg;
        public BreakableLabGlass Glass;
        public Light ChamberLight;
        public Renderer Monitor;
        public GameObject WiresObj;
        public bool IsAlphaBoss;
    }

    private readonly List<LabChamberEntry> labChambers = new List<LabChamberEntry>(16);
    private BreakableLabGlass undergroundBossGlass;
    private Texture2D crackedGlassTex;
    private EscapeCarController escapeCar;
    private GameObject escapeTunnelGateObj;
    private Collider escapeTunnelGateCollider;

    private ArenaBotAgent bossBot;
    private LabMonsterAgent undergroundBossMonster;
    private MissionStage stage = MissionStage.TunnelToBlastDoor;
    private bool checkpoint1Unlocked;
    private bool checkpoint3Unlocked;
    private bool checkpoint4Unlocked;
    private bool checkpoint6Unlocked;
    private bool terminalFocused;
    private string focusedTerminalPrompt = "[E]  OCHISH";
    private float missionStartTime;
    private float completionDuration;
    private float toastTimer;
    private string toastMessage = string.Empty;

    private Material floorMat;
    private Material wallMat;
    private Material coverMat;
    private Material cyanMat;
    private Material orangeMat;
    private Material whiteCyanMat;
    private Material laserRedMat;
    private Material terminalDoneMat;
    private Material propObsidianMat;
    private Material propTrimMat;
    private Material terminalScreenMat;
    private Material portalBeamMat;
    private Material darkSteelMat;
    private Material darkRoomMat;
    private Material ductMat;
    private Material glassScreenMat;
    private Material labGlassIntactMat;
    private Material labGlassCrackedMat;
    private Material bioFluidMat;
    private Material labAlarmScreenMat;
    private Material ammoCrateMat;

    private Texture2D solidTex;
    private GUIStyle objTitleStyle;
    private GUIStyle objSubStyle;
    private GUIStyle waypointStyle;
    private GUIStyle promptStyle;
    private GUIStyle toastStyle;
    private GUIStyle bossLabelStyle;
    private GUIStyle flashlightHudStyle;
    private GUIStyle victoryTitleStyle;
    private GUIStyle victoryBodyStyle;

    private static readonly Vector3 BlastDoorTarget = new Vector3(0f, 1.7f, 62f);
    private static readonly Vector3 TerminalWorldPos = new Vector3(14.2f, 1.35f, 89f);
    private static readonly Vector3 HqDoorTarget = new Vector3(0f, 1.7f, 176f);
    private static readonly Vector3 QuarantineOverridePos = new Vector3(-35.2f, 1.35f, 212f);
    private static readonly Vector3 RooftopDoorTarget = new Vector3(0f, 1.7f, 244f);
    private static readonly Vector3 BunkerGateTarget = new Vector3(0f, 1.8f, 318f);
    private static readonly Vector3 PortalWorldPos = new Vector3(0f, -7.8f, 478f);

    public void StartMission(ArenaMatchManager mgr, Transform playerTr, Camera cam)
    {
        TeardownMission();
        BallisticPool.GetOrCreate().ClearAllDecals();

        matchManager = mgr;
        playerTransform = playerTr;
        playerMovement = playerTr != null ? playerTr.GetComponent<PlayerMovement>() : null;
        playerCamera = cam != null ? cam : Camera.main;
        if (playerCamera != null) playerCamera.farClipPlane = 140f;

        HideStraySceneObjects();
        ApplyUndergroundAtmosphere();

        IsMissionActive = true;
        IsMissionComplete = false;
        stage = MissionStage.TunnelToBlastDoor;
        checkpoint1Unlocked = false;
        checkpoint3Unlocked = false;
        checkpoint4Unlocked = false;
        checkpoint6Unlocked = false;
        quarantineUnlocked = false;
        CurrentCheckpointPos = new Vector3(0f, 0.25f, 2f);
        CurrentCheckpointYaw = 0f;
        missionStartTime = Time.time;
        completionDuration = 0f;
        pendingOpenCityTransition = false;
        openCityTransitionTimer = 0f;

        EnsureAudioSources();
        BuildMissionMaterials();
        BuildMissionGeometry();
        Physics.SyncTransforms();

        // Barcha 6 zona (1..6 va yer osti nishabi) uchun fonda haqiqiy Unity NavMesh qurish:
        if (missionRoot != null)
        {
            RuntimeNavMeshSystem.RebuildAsyncForRoot(
                missionRoot.transform,
                new Bounds(new Vector3(0f, -2f, 285f), new Vector3(110f, 34f, 620f)),
                voxelSize: 0.25f);
        }

        if (playerMovement != null)
        {
            playerMovement.TeleportTo(CurrentCheckpointPos, CurrentCheckpointYaw);
        }

        SpawnCampaignEnemiesAndBoss();
        SpawnMetroExplosivesAndC4();
        TacticalGrenadeSystem.ResetGrenades(4);
        AlliedSquadMember.SpawnSquadForPlayer(playerTransform, 2);
        UpdateZoneStreaming();
        StartAmbientAudio();

        ShowRadioToast("MARKAZ: Otryadingiz (ALFA-1/2) yoningizda! [G] Granata, [F] Fonar!", 5.2f);
    }

    private void SpawnMetroExplosivesAndC4()
    {
        if (missionRoot == null) return;
        Transform root = missionRoot.transform;

        // Metro tunellari va bunker zonalari bo'ylab 10 ta portlovchi qizil yoqilg'i bochkasi:
        Vector3[] barrels =
        {
            new Vector3(-3.8f, 0.08f, 34f),
            new Vector3( 3.8f, 0.08f, 52f),
            new Vector3(-9.5f, 0.08f, 92f),
            new Vector3( 8.5f, 0.08f, 108f),
            new Vector3(-4.2f, 0.08f, 152f),
            new Vector3( 4.2f, 0.08f, 166f),
            new Vector3(-7.2f, 0.08f, 218f),
            new Vector3( 7.2f, 0.08f, 232f),
            new Vector3(-6.5f, 0.08f, 286f),
            new Vector3( 6.5f, -9.92f, 412f)
        };
        for (int i = 0; i < barrels.Length; i++)
        {
            ExplosiveFuelBarrel.Spawn(root, "Metro_ExplosiveBarrel_" + i, barrels[i], i * 41f);
        }

        // Zona-5 markaziy bunker o'q-dori omborini C4 bilan portlatish (ixtiyoriy taktik portlash):
        GameObject z5Depot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        z5Depot.name = "Z5_C4_BunkerDepot";
        z5Depot.transform.SetParent(root, false);
        z5Depot.transform.position = new Vector3(0f, 0.9f, 294f);
        z5Depot.transform.localScale = new Vector3(2.2f, 1.8f, 2.2f);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { color = new Color(0.55f, 0.16f, 0.12f) };
        z5Depot.GetComponent<Renderer>().sharedMaterial = m;
        C4ExplosiveObjective.Spawn(
            root,
            "Z5_C4_Charge",
            "BUNKER OMBORIGA C4 O'RNATING",
            new Vector3(0f, 0.08f, 292.6f),
            playerTransform,
            z5Depot,
            () => ShowRadioToast("C4 PORTLADI! Bunker o'q-dori ombori yo'q qilindi!", 4.5f));
    }

    private bool pendingOpenCityTransition;
    private float openCityTransitionTimer;

    public void OverrideIntroToast(string message, float duration = 6.0f)
    {
        ShowRadioToast(message, duration);
    }

    public void TeardownMission()
    {
        if (escapeCar != null && escapeCar.IsDriving)
        {
            escapeCar.ExitCar(true);
        }

        IsMissionActive = false;
        IsMissionComplete = false;
        AlliedSquadMember.ClearAllAllies();
        pendingOpenCityTransition = false;
        openCityTransitionTimer = 0f;
        terminalFocused = false;
        quarantineUnlocked = false;
        bossBot = null;
        undergroundBossMonster = null;
        missionBots.Clear();
        missionBotZones.Clear();
        bunkerTurrets.Clear();
        for (int i = 0; i < missionDrones.Count; i++)
        {
            if (missionDrones[i] != null) Destroy(missionDrones[i].gameObject);
        }
        missionDrones.Clear();
        undergroundReactors.Clear();
        dynamicSubtrees.Clear();
        z1RootObj = null;
        z2RootObj = null;
        z3RootObj = null;
        z4RootObj = null;
        z5RootObj = null;
        z6RootObj = null;
        skylineRootObj = null;

        for (int i = 0; i < missionMonsters.Count; i++)
        {
            if (missionMonsters[i] != null) Destroy(missionMonsters[i].gameObject);
        }
        missionMonsters.Clear();
        labChambers.Clear();
        undergroundBossGlass = null;
        escapeCar = null;
        escapeTunnelGateObj = null;
        escapeTunnelGateCollider = null;
        z4LaserLockObj = null;
        z4LaserLockCollider = null;
        z5BunkerLockObj = null;
        z5BunkerLockCollider = null;
        quarantineScreenRenderer = null;
        quarantineRoomLight = null;
        z1DarkRoomLight = null;
        z2DarkRoomLight = null;
        BallisticPool.ClearAllDecalsIfExists();

        if (ambientAudio != null && ambientAudio.isPlaying)
        {
            ambientAudio.Stop();
        }

        if (missionRoot != null)
        {
            Destroy(missionRoot);
            missionRoot = null;
        }
        RuntimeNavMeshSystem.Clear();
        for (int i = 0; i < hiddenSceneObjects.Count; i++)
        {
            if (hiddenSceneObjects[i] != null) hiddenSceneObjects[i].SetActive(true);
        }
        hiddenSceneObjects.Clear();
        RestoreUndergroundAtmosphere();

        for (int i = 0; i < runtimeMats.Count; i++)
        {
            if (runtimeMats[i] != null) Destroy(runtimeMats[i]);
        }
        runtimeMats.Clear();
    }

    private void HideStraySceneObjects()
    {
        UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;

        GameObject playerRoot = playerTransform != null ? playerTransform.root.gameObject : null;
        GameObject camRoot = playerCamera != null ? playerCamera.transform.root.gameObject : null;

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject go = roots[i];
            if (go == null || !go.activeSelf) continue;
            if (go == missionRoot || go == SciFiArenaBootstrap.TrainingDeckRoot) continue;
            if (go == playerRoot || go == camRoot) continue;

            string n = go.name;
            if (n == "City_Sunlight" || n == "Tron_PostProcessVolume" ||
                n == "CinematicAtmosphereController" ||
                n == "BallisticPool" || n == "ArenaMultiplayerRoot" ||
                n == "Global Volume" || n == "Main Camera" ||
                n == "TacticalWeaponFlashlight" || n == "TacticalFlashlightBounce")
            {
                continue;
            }
            if (go.GetComponentInChildren<ArenaBotAgent>(true) != null ||
                go.GetComponentInChildren<LabMonsterAgent>(true) != null)
            {
                continue;
            }

            Light dir = go.GetComponent<Light>();
            if (dir != null && dir.type == LightType.Directional && go.GetComponentInChildren<MeshRenderer>(true) == null)
            {
                if (dir.enabled)
                {
                    dir.enabled = false;
                    disabledDirectionalLights.Add(dir);
                }
                continue;
            }

            go.SetActive(false);
            hiddenSceneObjects.Add(go);
        }
    }

    public void NotifyBotKilled(string botName)
    {
        if (!IsMissionActive || IsMissionComplete) return;

        bool inRooftopStage = stage == MissionStage.DefeatRooftopCommander ||
            (quarantineUnlocked && playerTransform != null && playerTransform.position.z >= 244.5f && stage < MissionStage.DescendToUndergroundBase);
        if (!inRooftopStage) return;

        if ((bossBot != null && bossBot.BotName == botName) ||
            ((botName == "TUREL_CHAP" || botName == "TUREL_ONG") && AreAllBunkerTurretsDestroyed()))
        {
            UnlockUndergroundBunker();
        }
    }

    void Awake()
    {
        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();
    }

    void OnDestroy()
    {
        TeardownMission();
        if (solidTex != null) Destroy(solidTex);
        if (crackedGlassTex != null) Destroy(crackedGlassTex);
    }

    void Update()
    {
        if (!IsMissionActive) return;

        float dt = Time.deltaTime;
        if (toastTimer > 0f) toastTimer = Mathf.Max(0f, toastTimer - dt);

        if (pendingOpenCityTransition)
        {
            openCityTransitionTimer -= dt;
            if (openCityTransitionTimer <= 0f)
            {
                pendingOpenCityTransition = false;
                if (matchManager != null)
                {
                    matchManager.AdvanceToOpenCityFromMetro();
                    return;
                }
            }
            return;
        }

        if (matchManager != null && (matchManager.IsPaused || matchManager.IsLocalDead || IsMissionComplete))
        {
            return;
        }

        UpdateDarkRoomEmergencyLights(dt);
        UpdateHallAmbientLighting(dt);

        if (playerTransform == null) return;

        if (playerTransform.position.y < -22f && playerMovement != null)
        {
            playerMovement.TeleportTo(CurrentCheckpointPos, CurrentCheckpointYaw);
            UpdateZoneStreaming();
            return;
        }

        UpdateZoneStreaming();
        UpdateMissionProgression();
    }

    private void ApplyUndergroundAtmosphere()
    {
        if (!hasSavedRenderSettings)
        {
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSkyColor = RenderSettings.ambientSkyColor;
            savedAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            savedAmbientGroundColor = RenderSettings.ambientGroundColor;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;
            savedFog = RenderSettings.fog;
            savedFogMode = RenderSettings.fogMode;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;
            savedSkybox = RenderSettings.skybox;
            savedSun = RenderSettings.sun;
            hasSavedRenderSettings = true;
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = HallAmbientColor;
        RenderSettings.ambientIntensity = HallAmbientIntensity;
        hallAmbientBlend = 1f;
        RenderSettings.reflectionIntensity = 0.88f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.055f, 0.075f, 0.095f);
        RenderSettings.fogDensity = 0.0072f;
        RenderSettings.sun = null;
        RenderSettings.skybox = null;
        CinematicAtmosphereController.ReapplyCurrentMode();
    }

    private static readonly Color HallAmbientColor = new Color(0.27f, 0.31f, 0.36f);
    private const float HallAmbientIntensity = 0.68f;
    private static readonly Color DarkRoomAmbientColor = new Color(0.08f, 0.10f, 0.13f);
    private const float DarkRoomAmbientIntensity = 0.30f;
    private static Material cachedVolumetricHaloMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetMetroStatics()
    {
        cachedVolumetricHaloMat = null;
    }
    private float hallAmbientBlend = 1f;

    private static bool IsInsideDarkSideRoom(Vector3 p)
    {
        // Z1 qorong'i ombor, Z2 generator xonasi, Z4 karantin xonasi (kichik yon xonalar):
        if (p.x >= 7.5f && p.x <= 28f && p.z >= 28.5f && p.z <= 55.5f) return true;
        if (p.x >= -37f && p.x <= -16.5f && p.z >= 72f && p.z <= 100f) return true;
        if (p.x >= -39f && p.x <= -16.5f && p.z >= 196.5f && p.z <= 227.5f) return true;
        return false;
    }

    private void UpdateHallAmbientLighting(float dt)
    {
        if (!hasSavedRenderSettings || playerTransform == null) return;

        bool inDarkRoom = IsInsideDarkSideRoom(playerTransform.position);
        float target = inDarkRoom ? 0f : 1f;
        hallAmbientBlend = Mathf.MoveTowards(hallAmbientBlend, target, dt * 2.6f);

        RenderSettings.ambientLight = Color.Lerp(DarkRoomAmbientColor, HallAmbientColor, hallAmbientBlend);
        RenderSettings.ambientIntensity = Mathf.Lerp(DarkRoomAmbientIntensity, HallAmbientIntensity, hallAmbientBlend);
    }

    private void RestoreUndergroundAtmosphere()
    {
        for (int i = 0; i < disabledDirectionalLights.Count; i++)
        {
            if (disabledDirectionalLights[i] != null) disabledDirectionalLights[i].enabled = true;
        }
        disabledDirectionalLights.Clear();

        if (!hasSavedRenderSettings) return;
        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientLight = savedAmbientLight;
        RenderSettings.ambientSkyColor = savedAmbientSkyColor;
        RenderSettings.ambientEquatorColor = savedAmbientEquatorColor;
        RenderSettings.ambientGroundColor = savedAmbientGroundColor;
        RenderSettings.ambientIntensity = savedAmbientIntensity;
        RenderSettings.reflectionIntensity = savedReflectionIntensity;
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.skybox = savedSkybox;
        RenderSettings.sun = savedSun;
        DynamicGI.UpdateEnvironment();
        hasSavedRenderSettings = false;
    }

    private void UpdateDarkRoomEmergencyLights(float dt)
    {
        darkLightFlickerTimer += dt;
        float flickA = 0.65f + 0.35f * Mathf.Sin(darkLightFlickerTimer * 9.5f) * Mathf.Cos(darkLightFlickerTimer * 3.1f);
        float flickB = 0.62f + 0.38f * Mathf.Sin(darkLightFlickerTimer * 7.2f + 1.4f);
        if (z1DarkRoomLight != null && (z1RootObj == null || z1RootObj.activeSelf)) z1DarkRoomLight.intensity = 0.14f * flickA;
        if (z2DarkRoomLight != null && (z2RootObj == null || z2RootObj.activeSelf)) z2DarkRoomLight.intensity = 0.14f * flickB;
        if (quarantineRoomLight != null && (z4RootObj == null || z4RootObj.activeSelf))
        {
            quarantineRoomLight.intensity = quarantineUnlocked ? 3.2f : (0.14f * flickA);
        }
    }

    private void UpdateZoneStreaming()
    {
        if (playerTransform == null) return;

        float pz = playerTransform.position.z;
        bool needZ1 = pz <= 94f;
        bool needZ2 = pz >= 40f && pz <= 146f;
        bool needZ3 = pz >= 84f && pz <= 204f;
        bool needZ4 = pz >= 146f && pz <= 274f;
        bool needZ5 = pz >= 216f && pz <= 398f;
        bool needZ6 = pz >= 292f;
        bool needSky = false;

        // 1. Avval kerakli zonalarni yoqamiz (botlar tushib ketmasligi uchun pol oldin yoqiladi):
        if (z1RootObj != null && needZ1 && !z1RootObj.activeSelf) z1RootObj.SetActive(true);
        if (z2RootObj != null && needZ2 && !z2RootObj.activeSelf) z2RootObj.SetActive(true);
        if (z3RootObj != null && needZ3 && !z3RootObj.activeSelf) z3RootObj.SetActive(true);
        if (z4RootObj != null && needZ4 && !z4RootObj.activeSelf) z4RootObj.SetActive(true);
        if (z5RootObj != null && needZ5 && !z5RootObj.activeSelf) z5RootObj.SetActive(true);
        if (z6RootObj != null && needZ6 && !z6RootObj.activeSelf) z6RootObj.SetActive(true);
        if (skylineRootObj != null && skylineRootObj.activeSelf != needSky) skylineRootObj.SetActive(needSky);

        // 2. Bot va maxluqlarni faol zonaga qarab boshqaramiz:
        Vector3 pPos = playerTransform.position;
        const float maxActiveDistSq = 65f * 65f;
        for (int i = 0; i < missionBots.Count; i++)
        {
            ArenaBotAgent bot = missionBots[i];
            if (bot == null) continue;
            int zone = i < missionBotZones.Count ? missionBotZones[i] : 0;
            bool zoneOn = IsZoneRequired(zone, needZ1, needZ2, needZ3, needZ4, needZ5, needZ6);
            if (!zoneOn)
            {
                float dSq = (bot.transform.position - pPos).sqrMagnitude;
                zoneOn = dSq <= maxActiveDistSq;
            }
            bot.SetZoneStreamingActive(zoneOn);
        }
        ArenaBotAgent.ApplyCrowdDetailLod(missionBots, pPos, 18f, 3, 20f, 4);

        for (int i = 0; i < missionMonsters.Count; i++)
        {
            LabMonsterAgent m = missionMonsters[i];
            if (m == null) continue;
            float mDistSq = (m.transform.position - pPos).sqrMagnitude;
            bool mActive = mDistSq <= maxActiveDistSq || (needZ6 && m.transform.position.z >= 330f);
            m.SetZoneStreamingActive(mActive);
        }
        LabMonsterAgent.ApplyCrowdShadowLod(missionMonsters, null, pPos, 15f, 24f, 3);

        for (int i = 0; i < missionDrones.Count; i++)
        {
            FlyingCombatDrone d = missionDrones[i];
            if (d == null || d.IsDestroyed) continue;
            bool dActive = (d.transform.position - pPos).sqrMagnitude <= 70f * 70f;
            d.SetZoneStreamingActive(dActive);
        }

        // 3. Uzoqdagi keraksiz zonalarni o'chirishdan oldin unda qolib ketgan ittifoqchi askarlarni xavfsiz polga o'tkazamiz:
        if (AlliedSquadMember.ActiveAllies.Count > 0 && playerTransform != null)
        {
            for (int i = 0; i < AlliedSquadMember.ActiveAllies.Count; i++)
            {
                AlliedSquadMember ally = AlliedSquadMember.ActiveAllies[i];
                if (ally == null || !ally.IsAlive || ally.IsMountedInAnyVehicle) continue;
                float az = ally.transform.position.z;
                bool allyZoneOff =
                    (az < 62f && !needZ1) ||
                    (az >= 62f && az < 118f && !needZ2) ||
                    (az >= 118f && az < 176f && !needZ3) ||
                    (az >= 176f && az < 244f && !needZ4) ||
                    (az >= 244f && az < 318f && !needZ5) ||
                    (az >= 318f && !needZ6);
                if (allyZoneOff)
                {
                    ally.SnapToSafeGroundNearPlayer();
                }
            }
        }
        if (z1RootObj != null && !needZ1 && z1RootObj.activeSelf) z1RootObj.SetActive(false);
        if (z2RootObj != null && !needZ2 && z2RootObj.activeSelf) z2RootObj.SetActive(false);
        if (z3RootObj != null && !needZ3 && z3RootObj.activeSelf) z3RootObj.SetActive(false);
        if (z4RootObj != null && !needZ4 && z4RootObj.activeSelf) z4RootObj.SetActive(false);
        if (z5RootObj != null && !needZ5 && z5RootObj.activeSelf) z5RootObj.SetActive(false);
        if (z6RootObj != null && !needZ6 && z6RootObj.activeSelf) z6RootObj.SetActive(false);
    }

    private static bool IsZoneRequired(int zone, bool z1, bool z2, bool z3, bool z4, bool z5, bool z6)
    {
        switch (zone)
        {
            case 1: return z1;
            case 2: return z2;
            case 3: return z3;
            case 4: return z4;
            case 5: return z5;
            case 6: return z6;
            default: return true;
        }
    }

    private void EnsureAudioSources()
    {
        if (missionAudio == null)
        {
            missionAudio = gameObject.AddComponent<AudioSource>();
            missionAudio.playOnAwake = false;
            missionAudio.spatialBlend = 0f;
            missionAudio.volume = 0.92f;
        }

        if (ambientAudio == null)
        {
            ambientAudio = gameObject.AddComponent<AudioSource>();
            ambientAudio.playOnAwake = false;
            ambientAudio.spatialBlend = 0f;
            ambientAudio.loop = true;
            ambientAudio.volume = 0.20f;
        }
    }

    private void StartAmbientAudio()
    {
        AudioClip amb = TacticalAudioBank.GetMetroAmbientClip();
        if (ambientAudio != null && amb != null)
        {
            ambientAudio.clip = amb;
            ambientAudio.volume = 0.20f;
            ambientAudio.Play();
        }
    }

    private void UpdateMissionProgression()
    {
        float z = playerTransform.position.z;

        if (!checkpoint1Unlocked && z >= 59f)
        {
            checkpoint1Unlocked = true;
            CurrentCheckpointPos = new Vector3(0f, 0.25f, 60f);
            CurrentCheckpointYaw = 0f;
            PlayZoneTransitionSound(0);
            if (stage == MissionStage.TunnelToBlastDoor)
            {
                stage = MissionStage.HackSecurityTerminal;
            }
        }

        terminalFocused = false;
        if (playerCamera != null)
        {
            bool z2GateLocked = laserGateObj != null && laserGateObj.activeSelf;
            bool z4GateLocked = !quarantineUnlocked && z4LaserLockObj != null && z4LaserLockObj.activeSelf;

            if (z2GateLocked && IsLookingAtTerminal(TerminalWorldPos, 4.2f, 0.15f))
            {
                terminalFocused = true;
                focusedTerminalPrompt = "[E]  OCHISH";
                Keyboard kb = Keyboard.current;
                if ((kb != null && kb.eKey.wasPressedThisFrame) || GamepadInput.InteractPressed)
                {
                    HackTerminalAndOpenGate();
                }
            }
            else if (z4GateLocked && IsLookingAtTerminal(QuarantineOverridePos, 4.2f, 0.15f))
            {
                terminalFocused = true;
                focusedTerminalPrompt = "[E]  OCHISH";
                Keyboard kb = Keyboard.current;
                if ((kb != null && kb.eKey.wasPressedThisFrame) || GamepadInput.InteractPressed)
                {
                    HackQuarantineTerminalAndUnlockRoof();
                }
            }
        }

        if (!checkpoint3Unlocked && z >= 174f)
        {
            checkpoint3Unlocked = true;
            CurrentCheckpointPos = new Vector3(0f, 0.25f, 173f);
            CurrentCheckpointYaw = 0f;
            PlayZoneTransitionSound(1);
            if (stage < MissionStage.HackQuarantineOverride)
            {
                stage = MissionStage.HackQuarantineOverride;
            }
        }

        // MUHIM: 5-zona faqat Karantin terminali ochilib, eshikdan (z = 244m) HAQIQATDAN o'tilgandagina faollashadi!
        // Aks holda eshik oldida (z = 242m) bosqich sakrab ketib, lazer to'siq abadiy yopiq qolardi.
        if (!checkpoint4Unlocked && quarantineUnlocked && z >= 244.8f)
        {
            checkpoint4Unlocked = true;
            CurrentCheckpointPos = new Vector3(0f, 0.25f, 247f);
            CurrentCheckpointYaw = 0f;
            PlayZoneTransitionSound(2);
            if (stage < MissionStage.DefeatRooftopCommander)
            {
                stage = MissionStage.DefeatRooftopCommander;
            }
        }

        if (quarantineUnlocked &&
            stage < MissionStage.DescendToUndergroundBase &&
            ((bossBot != null && bossBot.IsDead) || (bunkerTurrets.Count > 0 && AreAllBunkerTurretsDestroyed())))
        {
            UnlockUndergroundBunker();
        }

        // Himoya sinxronizatsiyasi: bosqich oldinga o'tgan bo'lsa tegishli lazer to'siq hech qachon yopiq qolmasin:
        if (stage >= MissionStage.CrossCityBridge && laserGateObj != null && laserGateObj.activeSelf)
        {
            if (laserGateCollider != null) laserGateCollider.enabled = false;
            laserGateObj.SetActive(false);
        }
        if ((quarantineUnlocked || stage >= MissionStage.ClearHeadquartersHall) && z4LaserLockObj != null && z4LaserLockObj.activeSelf)
        {
            if (z4LaserLockCollider != null) z4LaserLockCollider.enabled = false;
            z4LaserLockObj.SetActive(false);
        }
        if (stage >= MissionStage.DescendToUndergroundBase && z5BunkerLockObj != null && z5BunkerLockObj.activeSelf)
        {
            if (z5BunkerLockCollider != null) z5BunkerLockCollider.enabled = false;
            z5BunkerLockObj.SetActive(false);
        }

        if (!checkpoint6Unlocked && z >= 354f)
        {
            checkpoint6Unlocked = true;
            CurrentCheckpointPos = new Vector3(0f, -9.75f, 356f);
            CurrentCheckpointYaw = 0f;
            PlayZoneTransitionSound(0);
        }

        if (stage == MissionStage.DescendToUndergroundBase && undergroundBossGlass != null && z >= 445f)
        {
            undergroundBossGlass.TakeDamage(999f, new Vector3(0f, -8.5f, 460f), Vector3.back);
            undergroundBossGlass = null;
        }

        if (stage == MissionStage.DescendToUndergroundBase &&
            ((undergroundBossMonster != null && undergroundBossMonster.IsDead) ||
             (undergroundReactors.Count > 0 && AreAllUndergroundReactorsDestroyed())))
        {
            ActivateExtractionPortal();
        }

        if (stage == MissionStage.EnterExtractionPortal)
        {
            if (escapeCar == null)
            {
                Vector3 toPortal = playerTransform.position - PortalWorldPos;
                toPortal.y = 0f;
                if (toPortal.sqrMagnitude <= 4.2f * 4.2f)
                {
                    CompleteMission();
                }
            }
            else if (playerTransform.position.z >= 562f)
            {
                CompleteMission();
            }
        }
    }

    private void UnlockUndergroundBunker()
    {
        if (stage == MissionStage.DescendToUndergroundBase || stage == MissionStage.EnterExtractionPortal || IsMissionComplete) return;
        stage = MissionStage.DescendToUndergroundBase;
        CurrentCheckpointPos = new Vector3(0f, 0.25f, 314f);
        CurrentCheckpointYaw = 0f;

        if (z5BunkerLockCollider != null) z5BunkerLockCollider.enabled = false;
        if (z5BunkerLockObj != null) z5BunkerLockObj.SetActive(false);

        if (missionAudio != null)
        {
            missionAudio.pitch = 1.0f;
            missionAudio.PlayOneShot(TacticalAudioBank.GetDoorOpenClip(true), 0.72f);
        }

        ShowRadioToast("KOMANDIR YO'Q QILINDI! Bunker darvozasi ochildi — Yer Osti Bazaga tushing!", 5.5f);
    }

    private bool IsLookingAtTerminal(Vector3 terminalPos, float maxDist, float minDot)
    {
        if (playerCamera == null) return false;
        Vector3 toTerm = terminalPos - playerCamera.transform.position;
        float distSq = toTerm.sqrMagnitude;
        if (distSq > maxDist * maxDist || distSq < 0.01f) return false;
        if (distSq <= 2.5f * 2.5f) return true;
        float dot = Vector3.Dot(playerCamera.transform.forward, toTerm / Mathf.Sqrt(distSq));
        return dot >= minDot;
    }

    private void HackTerminalAndOpenGate()
    {
        if (stage < MissionStage.CrossCityBridge)
        {
            stage = MissionStage.CrossCityBridge;
        }
        CurrentCheckpointPos = new Vector3(0f, 0.25f, 109f);
        CurrentCheckpointYaw = 0f;

        if (laserGateCollider != null) laserGateCollider.enabled = false;
        if (laserGateObj != null) laserGateObj.SetActive(false);

        if (terminalScreenRenderer != null && terminalDoneMat != null)
        {
            terminalScreenRenderer.sharedMaterial = terminalDoneMat;
        }
        if (terminalLight != null)
        {
            terminalLight.color = new Color(0.28f, 0.88f, 0.42f);
        }

        if (missionAudio != null)
        {
            missionAudio.pitch = 1.0f;
            missionAudio.PlayOneShot(TacticalAudioBank.GetTerminalHackClip(), 0.65f);
            missionAudio.PlayOneShot(TacticalAudioBank.GetDoorOpenClip(true), 0.72f);
        }

        ShowRadioToast("3-ZONA: Lazer darvoza ochildi! Shahar ko'prigidan Bosh Shtabga o'ting!", 5.0f);
    }

    private void HackQuarantineTerminalAndUnlockRoof()
    {
        quarantineUnlocked = true;
        if (stage < MissionStage.ClearHeadquartersHall)
        {
            stage = MissionStage.ClearHeadquartersHall;
        }
        CurrentCheckpointPos = new Vector3(-16.5f, 0.25f, 212f);
        CurrentCheckpointYaw = 90f;

        if (z4LaserLockCollider != null) z4LaserLockCollider.enabled = false;
        if (z4LaserLockObj != null) z4LaserLockObj.SetActive(false);

        if (quarantineScreenRenderer != null && terminalDoneMat != null)
        {
            quarantineScreenRenderer.sharedMaterial = terminalDoneMat;
        }
        if (quarantineRoomLight != null)
        {
            quarantineRoomLight.color = new Color(0.75f, 0.96f, 0.82f);
            quarantineRoomLight.intensity = 3.2f;
        }

        if (missionAudio != null)
        {
            missionAudio.pitch = 1.0f;
            missionAudio.PlayOneShot(TacticalAudioBank.GetTerminalHackClip(), 0.65f);
            missionAudio.PlayOneShot(TacticalAudioBank.GetDoorOpenClip(true), 0.72f);
        }

        ShowRadioToast("KARANTIN OCHILDI! Endi Tom eshigi orqali KOMANDIR_VOLKOV tomon yo'l oling!", 5.0f);
    }

    private void ActivateExtractionPortal()
    {
        if (stage == MissionStage.EnterExtractionPortal || IsMissionComplete) return;
        stage = MissionStage.EnterExtractionPortal;

        if (z5BunkerLockCollider != null) z5BunkerLockCollider.enabled = false;
        if (z5BunkerLockObj != null) z5BunkerLockObj.SetActive(false);

        if (escapeTunnelGateCollider != null) escapeTunnelGateCollider.enabled = false;
        if (escapeTunnelGateObj != null) escapeTunnelGateObj.SetActive(false);
        if (escapeCar != null) escapeCar.IsUnlocked = true;

        if (portalBeamObj != null) portalBeamObj.SetActive(true);
        if (portalBeaconLight != null)
        {
            portalBeaconLight.color = new Color(0.24f, 0.92f, 0.42f);
            portalBeaconLight.intensity = 22f;
        }

        if (missionAudio != null)
        {
            missionAudio.pitch = 1.0f;
            missionAudio.PlayOneShot(TacticalAudioBank.GetDoorOpenClip(true), 0.72f);
        }

        ShowRadioToast("ALFA-MUTANT YO'Q QILINDI! URAL-4320 harbiy yuk mashinasiga [E] bilan o'tirib Escape tunnelidan haydab chiqib keting!", 6.5f);
    }

    private void CompleteMission()
    {
        if (stage == MissionStage.Completed) return;
        stage = MissionStage.Completed;
        completionDuration = Time.time - missionStartTime;

        // Zona o'tish/yakuniy musiqa foydalanuvchi talabiga binoan o'chirildi.

        if (matchManager != null && matchManager.IsFullCampaignSequence)
        {
            pendingOpenCityTransition = true;
            openCityTransitionTimer = 1.8f;
            ShowRadioToast("METRO TOZALANDI! URAL-4320 BILAN 3-BOSQICH: KATTA SHAHARGA CHIQILMOQDA...", 2.5f);
            return;
        }

        IsMissionComplete = true;
        if (escapeCar != null && escapeCar.IsDriving)
        {
            escapeCar.ExitCar(true);
        }
        if (matchManager != null)
        {
            matchManager.RefreshControlLock();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void PlayZoneTransitionSound(int variant)
    {
        if (missionAudio == null) return;
        AudioClip stinger = TacticalAudioBank.GetZoneTransitionStingerClip(variant);
        if (stinger != null)
        {
            missionAudio.pitch = 1.0f;
            missionAudio.PlayOneShot(stinger, 0.94f);
        }
    }

    private void ShowRadioToast(string msg, float duration)
    {
        // Ekranni toza saqlash uchun ortiqcha matnli radio xabarlar yashirildi:
        toastMessage = string.Empty;
        toastTimer = 0f;
    }

    private void BuildMissionMaterials()
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        floorMat = TronEnvironmentBuilder.CreateMetroWetFloorMaterial(new Vector2(4.5f, 14f));
        wallMat = TronEnvironmentBuilder.CreateWeatheredConcreteWallMaterial(new Vector2(6f, 1.8f), new Color(0.92f, 0.92f, 0.90f));
        coverMat = TronEnvironmentBuilder.CreateMetroTiledPillarMaterial(new Vector2(1.5f, 2.5f));

        cyanMat = CreateSolidMat(litShader, new Color(0.28f, 0.30f, 0.32f), 0.62f, 0.40f, false, Color.black);
        orangeMat = TronEnvironmentBuilder.CreateHazardConcreteMaterial(new Vector2(3f, 1f));
        whiteCyanMat = CreateSolidMat(litShader, new Color(0.95f, 0.98f, 1.0f), 0.05f, 0.90f, true, new Color(3.6f, 3.85f, 4.1f));
        laserRedMat = CreateSolidMat(litShader, new Color(0.90f, 0.12f, 0.08f), 0.15f, 0.80f, true, new Color(1.90f, 0.16f, 0.08f));
        terminalDoneMat = CreateSolidMat(litShader, new Color(0.18f, 0.65f, 0.30f), 0.10f, 0.80f, true, new Color(0.22f, 1.15f, 0.42f));
        propObsidianMat = CreateSolidMat(litShader, new Color(0.36f, 0.38f, 0.40f), 0.45f, 0.35f, false, Color.black);
        propTrimMat = CreateSolidMat(litShader, new Color(0.55f, 0.54f, 0.52f), 0.42f, 0.34f, false, Color.black);
        terminalScreenMat = CreateSolidMat(litShader, new Color(0.14f, 0.56f, 0.28f), 0.10f, 0.80f, true, new Color(0.18f, 0.90f, 0.40f));
        portalBeamMat = CreateSolidMat(litShader, new Color(0.22f, 0.82f, 0.36f), 0.05f, 0.85f, true, new Color(0.32f, 1.35f, 0.48f));
        darkSteelMat = CreateSolidMat(litShader, new Color(0.16f, 0.17f, 0.19f), 0.74f, 0.44f, false, Color.black);
        darkRoomMat = CreateSolidMat(litShader, new Color(0.07f, 0.07f, 0.09f), 0.06f, 0.14f, false, Color.black);
        ductMat = CreateSolidMat(litShader, new Color(0.36f, 0.38f, 0.40f), 0.68f, 0.42f, false, Color.black);
        glassScreenMat = CreateSolidMat(litShader, new Color(0.08f, 0.14f, 0.20f), 0.15f, 0.85f, true, new Color(0.10f, 0.26f, 0.36f));
        labGlassIntactMat = CreateGlassMat(litShader, new Color(0.62f, 0.88f, 0.92f, 0.22f), null);
        if (crackedGlassTex == null) crackedGlassTex = CreateCrackedGlassTexture(256);
        labGlassCrackedMat = CreateGlassMat(litShader, new Color(0.84f, 0.94f, 0.98f, 0.90f), crackedGlassTex);
        bioFluidMat = CreateSolidMat(litShader, new Color(0.14f, 0.82f, 0.72f), 0.08f, 0.85f, true, new Color(0.16f, 1.35f, 1.15f));
        labAlarmScreenMat = CreateSolidMat(litShader, new Color(0.92f, 0.14f, 0.12f), 0.10f, 0.80f, true, new Color(1.85f, 0.18f, 0.14f));
        ammoCrateMat = CreateSolidMat(litShader, new Color(0.24f, 0.28f, 0.18f), 0.35f, 0.30f, false, Color.black);

        runtimeMats.Add(floorMat);
        runtimeMats.Add(wallMat);
        runtimeMats.Add(coverMat);
        runtimeMats.Add(cyanMat);
        runtimeMats.Add(orangeMat);
        runtimeMats.Add(whiteCyanMat);
        runtimeMats.Add(laserRedMat);
        runtimeMats.Add(terminalDoneMat);
        runtimeMats.Add(propObsidianMat);
        runtimeMats.Add(propTrimMat);
        runtimeMats.Add(terminalScreenMat);
        runtimeMats.Add(portalBeamMat);
        runtimeMats.Add(darkSteelMat);
        runtimeMats.Add(darkRoomMat);
        runtimeMats.Add(ductMat);
        runtimeMats.Add(glassScreenMat);
        runtimeMats.Add(labGlassIntactMat);
        runtimeMats.Add(labGlassCrackedMat);
        runtimeMats.Add(bioFluidMat);
        runtimeMats.Add(labAlarmScreenMat);
        runtimeMats.Add(ammoCrateMat);
    }

    private Material CreateTexturedMat(Shader shader, Color baseCol, float met, float smooth, Texture2D alb, Texture2D em, Color emCol, Vector2 tiling)
    {
        Material m = CreateSolidMat(shader, baseCol, met, smooth, em != null, emCol);
        if (alb != null)
        {
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", tiling); }
        }
        if (em != null && m.HasProperty("_EmissionMap"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", em);
            m.SetTextureScale("_EmissionMap", tiling);
        }
        return m;
    }

    private static Material CreateSolidMat(Shader shader, Color baseCol, float met, float smooth, bool emissive, Color emCol)
    {
        Material m = new Material(shader);
        m.enableInstancing = true;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emissive && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emCol);
        }
        return m;
    }

    private static Material CreateGlassMat(Shader shader, Color tint, Texture2D mapTex)
    {
        Material m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
        if (mapTex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mapTex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", mapTex);
        }
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    private static Texture2D CreateCrackedGlassTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size - 0.5f;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v) * 2f;
                float ang = Mathf.Atan2(v, u);

                float spoke = Mathf.Abs(Mathf.Sin(ang * 7f + Mathf.Sin(r * 14f) * 0.45f));
                bool isRadialCrack = spoke < 0.055f && r < 0.92f;
                float ringMod = Mathf.Abs(((r * 4.5f) % 1f) - 0.5f);
                bool isRingCrack = ringMod < 0.025f && r > 0.14f && r < 0.85f;
                bool isCenterHole = r < 0.08f;

                if (isCenterHole || isRadialCrack || isRingCrack)
                {
                    pixels[y * size + x] = new Color32(236, 248, 255, 228);
                }
                else
                {
                    pixels[y * size + x] = new Color32(158, 224, 235, 62);
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private Material ScaleFloorMaterial(Material src, Vector2 tiling)
    {
        Material m = new Material(src);
        m.enableInstancing = true;
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
        if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
        if (m.HasProperty("_EmissionMap")) m.SetTextureScale("_EmissionMap", tiling);
        if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", tiling);
        if (m.HasProperty("_MetallicGlossMap")) m.SetTextureScale("_MetallicGlossMap", tiling);
        runtimeMats.Add(m);
        return m;
    }

    private void BuildMissionGeometry()
    {
        missionRoot = new GameObject("NeonMetro_Mission1");
        Transform root = missionRoot.transform;

        // ==================== ZONA 1: KENG QORONG'I METRO TUNELI (z = -4..62, kengligi 18m) ====================
        Transform z1 = new GameObject("Zone1_MetroTunnel").transform;
        z1.SetParent(root, false);
        z1RootObj = z1.gameObject;

        Material z1Floor = ScaleFloorMaterial(floorMat, new Vector2(4.5f, 16f));

        CreateBox("Z1_Floor", z1, new Vector3(0f, -0.5f, 29f), new Vector3(18.0f, 1.0f, 66f), z1Floor, true);
        CreateBox("Z1_Wall_L", z1, new Vector3(-9.0f, 2.8f, 29f), new Vector3(0.6f, 5.8f, 66f), wallMat, true);
        CreateBox("Z1_Wall_R_S", z1, new Vector3(9.0f, 2.8f, 18.25f), new Vector3(0.6f, 5.8f, 44.5f), wallMat, true);
        CreateBox("Z1_Wall_R_N", z1, new Vector3(9.0f, 2.8f, 52.75f), new Vector3(0.6f, 5.8f, 18.5f), wallMat, true);
        CreateBox("Z1_ArmoryDoorLintel", z1, new Vector3(9.0f, 4.15f, 42f), new Vector3(0.6f, 3.1f, 3.0f), wallMat, true);
        CreateTacticalDoor(z1, "Z1_DarkArmoryDoor", new Vector3(9.0f, 0f, 42f), Quaternion.Euler(0f, -90f, 0f), 3.0f, 2.58f);
        CreateBox("Z1_DarkDoorBeacon", z1, new Vector3(8.62f, 2.95f, 42f), new Vector3(0.12f, 0.18f, 0.85f), laserRedMat, false, Quaternion.identity, false);
        CreatePointLight("Z1_DarkDoorRedGlow", z1, new Vector3(7.8f, 2.75f, 42f), new Color(1.0f, 0.16f, 0.10f), 5.5f, 2.6f);
        CreateBox("Z1_BackWall", z1, new Vector3(0f, 2.8f, -4f), new Vector3(18.4f, 5.8f, 0.6f), wallMat, true);
        CreateBox("Z1_Roof", z1, new Vector3(0f, 5.8f, 29f), new Vector3(18.6f, 0.4f, 66f), wallMat, true);

        // 1-Zona Kengaytirigan Qorong'i Sharqiy Omborkhona ichidagi bio-kapsula:
        AddBioLabChamber(z1, "BioChamber_Z1_Armory", "TAJRIBA-01 (OMBOR ZOMBISI)", new Vector3(15.5f, 0f, 32.5f), 0f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 165f, 22f);
        CreateBox("Z1_DarkRoom_Floor", z1, new Vector3(18.0f, -0.5f, 42f), new Vector3(18.0f, 1.0f, 24.0f), darkRoomMat, true);
        CreateBox("Z1_DarkRoom_WallN", z1, new Vector3(18.0f, 2.8f, 54f), new Vector3(18.0f, 5.8f, 0.5f), darkRoomMat, true);
        CreateBox("Z1_DarkRoom_WallS", z1, new Vector3(18.0f, 2.8f, 30f), new Vector3(18.0f, 5.8f, 0.5f), darkRoomMat, true);
        CreateBox("Z1_DarkRoom_WallE", z1, new Vector3(27.0f, 2.8f, 42f), new Vector3(0.5f, 5.8f, 24.0f), darkRoomMat, true);
        CreateBox("Z1_DarkRoom_Roof", z1, new Vector3(18.0f, 5.65f, 42f), new Vector3(18.4f, 0.4f, 24.4f), darkRoomMat, true);
        z1DarkRoomLight = CreatePointLight("Z1_DarkRoom_Emergency", z1, new Vector3(18.0f, 4.6f, 42f), new Color(1.0f, 0.16f, 0.12f), 4.6f, 0.14f);
        CreateAmmoCrate(z1, "Z1_ArmoryAmmoCrate", new Vector3(24.5f, 0f, 42f), -90f, 60, 14);
        CreateNeonCoverBox(z1, "Z1_DarkRoom_Cover", new Vector3(17.0f, 0.85f, 42f), new Vector3(2.8f, 1.7f, 2.4f), orangeMat);
        SpawnPropModel("barrelLarge", z1, new Vector3(23.5f, 0f, 35.0f), Quaternion.identity, 1.35f, propObsidianMat, orangeMat, true);
        SpawnPropModel("barrelLarge", z1, new Vector3(23.5f, 0f, 49.0f), Quaternion.identity, 1.35f, propObsidianMat, cyanMat, true);

        GameObject z1Locker = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-storage-locker");
        if (z1Locker != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_DarkLocker1", z1Locker, new Vector3(1.1f, 2.2f, 0.75f), new Vector3(25.8f, 0f, 36.5f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_DarkLocker2", z1Locker, new Vector3(1.1f, 2.2f, 0.75f), new Vector3(25.8f, 0f, 38.0f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z1Shelf = RealisticPropHelper.LoadFirstAvailable("MetroProps/industrial-metal-shelving-unit");
        if (z1Shelf != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_DarkShelf1", z1Shelf, new Vector3(2.2f, 2.3f, 0.9f), new Vector3(21.5f, 0f, 52.8f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_DarkShelf2", z1Shelf, new Vector3(2.2f, 2.3f, 0.9f), new Vector3(16.0f, 0f, 52.8f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z1Supply = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-supply-crate", "CityProps/Real/pallet_with_boxes", "MetroProps/sci-fi-supply-box");
        if (z1Supply != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_DarkSupply", z1Supply, new Vector3(1.7f, 1.35f, 1.4f), new Vector3(21.2f, 0f, 47.6f), 25f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        for (float z = 0f; z <= 56f; z += 8f)
        {
            CreateBox("Z1_RibL", z1, new Vector3(-8.55f, 2.8f, z), new Vector3(0.3f, 5.6f, 0.45f), coverMat, false);
            if (Mathf.Abs(z - 40f) > 1f)
            {
                CreateBox("Z1_RibR", z1, new Vector3(8.55f, 2.8f, z), new Vector3(0.3f, 5.6f, 0.45f), coverMat, false);
            }
            CreateBox("Z1_RoofBeam", z1, new Vector3(0f, 5.45f, z), new Vector3(17.2f, 0.35f, 0.45f), darkSteelMat, false, Quaternion.identity, false);
            CreateRecessedCeilingFixture(z1, "Z1_RoofLampPanel_" + z, new Vector3(0f, 5.56f, z + 4f), new Vector3(7.4f, 0.08f, 1.4f));
            CreateBox("Z1_SkirtL", z1, new Vector3(-8.65f, 0.14f, z + 4f), new Vector3(0.08f, 0.08f, 7.6f), cyanMat, false, Quaternion.identity, false);
            CreateBox("Z1_SkirtR", z1, new Vector3(8.65f, 0.14f, z + 4f), new Vector3(0.08f, 0.08f, 7.6f), cyanMat, false, Quaternion.identity, false);
        }

        // Metro quvurlari, turniketlar va Metro vagoni (haqiqiy CC0 PBR modellar):
        for (float pz = 6f; pz <= 50f; pz += 11f)
        {
            SpawnPropModel("pipeStraight", z1, new Vector3(-7.8f, 4.3f, pz), Quaternion.Euler(0f, 90f, 0f), 0.75f, propObsidianMat, propTrimMat, false);
            if (Mathf.Abs((pz + 3f) - 42f) >= 2.2f)
            {
                SpawnPropModel("pipeStand", z1, new Vector3(8.0f, 0f, pz + 3f), Quaternion.identity, 1.3f, propObsidianMat, propTrimMat, true);
            }
        }

        // Metro poyezd vagoni (chap relsda, z = 14..32) + shimolda 2-metro vagoni va platforma jihozlari:
        GameObject trainPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/silver-subway-train-car",
            "MetroProps/blue-metro-train-car");
        GameObject blueTrainPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/blue-metro-train-car",
            "MetroProps/silver-subway-train-car");
        if (trainPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                z1, "Train_Body", trainPrefab,
                new Vector3(3.15f, 3.25f, 17.5f),
                new Vector3(-4.4f, 0.03f, 22f),
                0f, worldSpace: true, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        else
        {
            CreateBox("Train_Body", z1, new Vector3(-4.4f, 1.55f, 22f), new Vector3(2.8f, 2.9f, 16f), coverMat, true);
            CreateBox("Train_TrimL", z1, new Vector3(-2.98f, 1.65f, 22f), new Vector3(0.08f, 0.14f, 15.6f), cyanMat, false, Quaternion.identity, false);
            CreateBox("Train_FrontHeadlight", z1, new Vector3(-4.4f, 1.15f, 13.95f), new Vector3(2.2f, 0.25f, 0.10f), whiteCyanMat, false, Quaternion.identity, false);
        }
        if (blueTrainPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                z1, "Train_Body_North", blueTrainPrefab,
                new Vector3(3.15f, 3.25f, 17.5f),
                new Vector3(-4.4f, 0.03f, 48f),
                180f, worldSpace: true, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject ticketMachine = RealisticPropHelper.LoadFirstAvailable("MetroProps/ticket-vending-machine");
        if (ticketMachine != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_TicketKiosk_1", ticketMachine, new Vector3(1.1f, 2.1f, 1.1f), new Vector3(7.4f, 0f, 5.5f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_TicketKiosk_2", ticketMachine, new Vector3(1.1f, 2.1f, 1.1f), new Vector3(7.4f, 0f, 7.0f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject benchPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/railway-platform-bench");
        if (benchPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_PlatformBench_1", benchPrefab, new Vector3(0.95f, 1.0f, 2.2f), new Vector3(7.2f, 0f, 20f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_PlatformBench_2", benchPrefab, new Vector3(0.95f, 1.0f, 2.2f), new Vector3(7.2f, 0f, 33f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject platClock = RealisticPropHelper.LoadFirstAvailable("MetroProps/station-platform-clock");
        if (platClock != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z1, "Z1_PlatformClock", platClock, 1.35f, new Vector3(0f, 4.15f, 10f), 0f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        GameObject turnstilePrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/subway-turnstile");
        if (turnstilePrefab != null)
        {
            for (int t = 0; t < 3; t++)
            {
                RealisticPropHelper.SpawnFittedHorizontal(
                    z1, "Z1_Turnstile_" + t, turnstilePrefab,
                    new Vector3(1.1f, 1.1f, 1.35f),
                    new Vector3(4.6f + t * 1.45f, 0f, 9.5f),
                    0f, worldSpace: true, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
        }

        CreateBox("Train_RailL", z1, new Vector3(-5.3f, 0.02f, 29f), new Vector3(0.10f, 0.04f, 64f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Train_RailR", z1, new Vector3(-3.5f, 0.02f, 29f), new Vector3(0.10f, 0.04f, 64f), darkSteelMat, false, Quaternion.identity, false);

        // Tunnel ichidagi FBX bochka va taktik to'siqlar:
        SpawnPropModel("barrelLarge", z1, new Vector3(3.8f, 0f, 16f), Quaternion.identity, 1.35f, propObsidianMat, orangeMat, true);
        SpawnPropModel("barrel", z1, new Vector3(4.8f, 0f, 17.2f), Quaternion.identity, 1.05f, propObsidianMat, cyanMat, true);
        SpawnPropModel("barrelLarge", z1, new Vector3(2.4f, 0f, 33f), Quaternion.identity, 1.35f, propObsidianMat, cyanMat, true);
        SpawnPropModel("metalStructure", z1, new Vector3(-2.2f, 0f, 44f), Quaternion.identity, 1.65f, propObsidianMat, orangeMat, true);
        CreateNeonCoverBox(z1, "Z1_Cover_Center", new Vector3(3.8f, 0.85f, 27f), new Vector3(2.6f, 1.7f, 1.8f), cyanMat);
        GameObject airDuctPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/modular_airduct_circular_01/modular_airduct_circular_01_1k");
        if (airDuctPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_AirDuct_1", airDuctPrefab, new Vector3(1.1f, 1.1f, 6.0f), new Vector3(5.6f, 4.45f, 18f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_AirDuct_2", airDuctPrefab, new Vector3(1.1f, 1.1f, 6.0f), new Vector3(5.6f, 4.45f, 46f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
        }
        GameObject hazardBarrierPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/striped-road-barricade", "CityProps/Mint/concrete-jersey-barrier");
        if (hazardBarrierPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_PlatformEdgeBar_1", hazardBarrierPrefab, new Vector3(2.4f, 1.0f, 0.8f), new Vector3(-0.9f, 0f, 12f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z1, "Z1_PlatformEdgeBar_2", hazardBarrierPrefab, new Vector3(2.4f, 1.0f, 0.8f), new Vector3(-0.9f, 0f, 36f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject metroWallLamp = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/industrial_wall_lamp/industrial_wall_lamp_1k");
        if (metroWallLamp != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z1, "Z1_WallLamp_1", metroWallLamp, 0.65f, new Vector3(8.55f, 3.6f, 14f), -90f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(z1, "Z1_WallLamp_2", metroWallLamp, 0.65f, new Vector3(8.55f, 3.6f, 44f), -90f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        GameObject metroHangLamp = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/hanging_industrial_lamp/hanging_industrial_lamp_1k");
        if (metroHangLamp != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z1, "Z1_HangLamp_1", metroHangLamp, 0.72f, new Vector3(0f, 4.9f, 22f), 0f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(z1, "Z1_HangLamp_2", metroHangLamp, 0.72f, new Vector3(0f, 4.9f, 48f), 0f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        for (float lz = 6f; lz <= 54f; lz += 16f)
        {
            // Butun asosiy metro tuneli charaqlab yorug'; Z1_DarkRoom (+X) yonida nur kichkina xonaga sizmasligi uchun chaproqqa va torroqqa qo'yamiz:
            bool nearSideRoom = lz >= 28f && lz <= 56f;
            float lx = nearSideRoom ? -2.6f : 0f;
            float tunRange = nearSideRoom ? 13.5f : 26f;
            CreatePointLight("Z1_WhiteCeil_" + lz, z1, new Vector3(lx, 4.65f, lz), new Color(0.95f, 0.98f, 1.0f), tunRange, 210f);
        }

        // Z = 62m Portlash Eshigi (Blast Door — x = -1.5..1.5 ochiq):
        CreateBox("Z1_DoorWall_L", z1, new Vector3(-5.25f, 2.8f, 62f), new Vector3(7.5f, 5.8f, 0.6f), wallMat, true);
        CreateBox("Z1_DoorWall_R", z1, new Vector3(5.25f, 2.8f, 62f), new Vector3(7.5f, 5.8f, 0.6f), wallMat, true);
        CreateBox("Z1_DoorLintel", z1, new Vector3(0f, 4.15f, 62f), new Vector3(3.0f, 3.1f, 0.6f), wallMat, true);
        CreateTacticalDoor(z1, "Z1_BlastDoor", new Vector3(0f, 0f, 62f), Quaternion.Euler(0f, 180f, 0f), 3.0f, 2.58f);

        // ==================== ZONA 2: KATTA XAVFSIZLIK BAZASI VA LAZER DARVOZA (z = 62..114, kengligi 36m) ====================
        Transform z2 = new GameObject("Zone2_SecurityBase").transform;
        z2.SetParent(root, false);
        z2RootObj = z2.gameObject;

        Material z2Floor = ScaleFloorMaterial(floorMat, new Vector2(9f, 13f));

        CreateBox("Z2_Floor", z2, new Vector3(0f, -0.5f, 88f), new Vector3(36.4f, 1.0f, 52f), z2Floor, true);
        CreateBox("Z2_Wall_W_S", z2, new Vector3(-18.0f, 3.4f, 73.25f), new Vector3(0.6f, 7.0f, 22.5f), wallMat, true);
        CreateBox("Z2_Wall_W_N", z2, new Vector3(-18.0f, 3.4f, 100.75f), new Vector3(0.6f, 7.0f, 26.5f), wallMat, true);
        CreateBox("Z2_GenDoorLintel", z2, new Vector3(-18.0f, 4.75f, 86f), new Vector3(0.6f, 4.3f, 3.0f), wallMat, true);
        CreateTacticalDoor(z2, "Z2_DarkGenDoor", new Vector3(-18.0f, 0f, 86f), Quaternion.Euler(0f, 90f, 0f), 3.0f, 2.58f);
        CreateBox("Z2_DarkDoorBeacon", z2, new Vector3(-17.62f, 2.95f, 86f), new Vector3(0.12f, 0.18f, 0.85f), laserRedMat, false, Quaternion.identity, false);
        CreatePointLight("Z2_DarkDoorRedGlow", z2, new Vector3(-16.8f, 2.75f, 86f), new Color(1.0f, 0.16f, 0.10f), 5.5f, 2.6f);
        CreateBox("Z2_Wall_E", z2, new Vector3(18.0f, 3.4f, 88f), new Vector3(0.6f, 7.0f, 52f), wallMat, true);

        // 2-Zona Kengaytirigan G'arbiy Generator Xonasi ichidagi bio-kapsula:
        AddBioLabChamber(z2, "BioChamber_Z2_Gen", "TAJRIBA-02 (GENERATOR MAXLUGI)", new Vector3(-33.5f, 0f, 92.0f), 90f, false, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 240f, 30f);
        CreateBox("Z2_DarkGen_Floor", z2, new Vector3(-27.0f, -0.5f, 86f), new Vector3(18.0f, 1.0f, 26.0f), darkRoomMat, true);
        CreateBox("Z2_DarkGen_WallN", z2, new Vector3(-27.0f, 3.4f, 99f), new Vector3(18.0f, 7.0f, 0.5f), darkRoomMat, true);
        CreateBox("Z2_DarkGen_WallS", z2, new Vector3(-27.0f, 3.4f, 73f), new Vector3(18.0f, 7.0f, 0.5f), darkRoomMat, true);
        CreateBox("Z2_DarkGen_WallW", z2, new Vector3(-36.0f, 3.4f, 86f), new Vector3(0.5f, 7.0f, 26.0f), darkRoomMat, true);
        CreateBox("Z2_DarkGen_Roof", z2, new Vector3(-27.0f, 6.85f, 86f), new Vector3(18.4f, 0.4f, 26.4f), darkRoomMat, true);
        z2DarkRoomLight = CreatePointLight("Z2_DarkGen_Emergency", z2, new Vector3(-27.0f, 5.2f, 86f), new Color(1.0f, 0.16f, 0.12f), 4.6f, 0.14f);
        CreateAmmoCrate(z2, "Z2_GenAmmoCrate", new Vector3(-33.5f, 0f, 86f), 90f, 60, 14);
        SpawnPropModel("metalStructure", z2, new Vector3(-26.8f, 0f, 93.0f), Quaternion.identity, 1.95f, propObsidianMat, orangeMat, true);
        SpawnPropModel("barrelLarge", z2, new Vector3(-31.0f, 0f, 78.5f), Quaternion.identity, 1.35f, propObsidianMat, cyanMat, true);
        GameObject z2Gen = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-power-generator", "MetroProps/portable-generator", "CityProps/PH/portable_generator/portable_generator_1k");
        if (z2Gen != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "Z2_RealGenerator", z2Gen, 2.4f, new Vector3(-24.2f, 0f, 78.5f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z2PortGen = RealisticPropHelper.LoadFirstAvailable("MetroProps/portable-generator");
        if (z2PortGen != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "Z2_BackupGenerator", z2PortGen, 1.65f, new Vector3(-21.8f, 0f, 94.5f), 180f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z2Valve = RealisticPropHelper.LoadFirstAvailable("MetroProps/industrial-gate-valve");
        if (z2Valve != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "Z2_PipeValve", z2Valve, 1.35f, new Vector3(-34.8f, 0f, 76.2f), 45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z2Shelf = RealisticPropHelper.LoadFirstAvailable("MetroProps/industrial-metal-shelving-unit");
        if (z2Shelf != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z2, "Z2_DarkShelf", z2Shelf, new Vector3(2.2f, 2.3f, 0.9f), new Vector3(-29.0f, 0f, 74.2f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z2ToolCart = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/tool_cart/tool_cart_1k");
        if (z2ToolCart != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "Z2_GenToolCart", z2ToolCart, 1.15f, new Vector3(-22.8f, 0f, 89.2f), 115f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z2Lpg = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/small_lpg_tank/small_lpg_tank_1k");
        if (z2Lpg != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "Z2_GenLpgTank", z2Lpg, 0.82f, new Vector3(-25.8f, 0f, 76.2f), 20f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        CreateNeonCoverBox(z2, "Z2_DarkGen_Cover", new Vector3(-25.5f, 0.85f, 83f), new Vector3(3.0f, 1.7f, 2.0f), orangeMat);

        CreateBox("Z2_SouthWall_L", z2, new Vector3(-9.75f, 3.4f, 62f), new Vector3(16.5f, 7.0f, 0.6f), wallMat, true);
        CreateBox("Z2_SouthWall_R", z2, new Vector3(9.75f, 3.4f, 62f), new Vector3(16.5f, 7.0f, 0.6f), wallMat, true);
        CreateBox("Z2_Roof", z2, new Vector3(0f, 7.0f, 88f), new Vector3(36.8f, 0.4f, 52.6f), wallMat, true);
        CreateBox("Z2_WallRail_W", z2, new Vector3(-17.6f, 5.0f, 88f), new Vector3(0.08f, 0.14f, 50f), cyanMat, false, Quaternion.identity, false);
        CreateBox("Z2_WallRail_E", z2, new Vector3(17.6f, 5.0f, 88f), new Vector3(0.08f, 0.14f, 50f), orangeMat, false, Quaternion.identity, false);

        for (float cz = 72f; cz <= 104f; cz += 16f)
        {
            CreateRecessedCeilingFixture(z2, "Z2_CeilLampL_" + cz, new Vector3(-8.5f, 6.76f, cz), new Vector3(4.6f, 0.08f, 1.6f));
            CreateRecessedCeilingFixture(z2, "Z2_CeilLampR_" + cz, new Vector3(8.5f, 6.76f, cz), new Vector3(4.6f, 0.08f, 1.6f));
            // G'arbdagi Z2_DarkGen qorong'u xonasiga (-18 dan chapga) sizmasligi uchun ikki qator chiroqni +X tomonga suramiz:
            CreatePointLight("Z2_WhiteCeil_" + cz, z2, new Vector3(2.8f, 5.5f, cz), new Color(0.95f, 0.98f, 1.0f), 20.5f, 240f);
            CreatePointLight("Z2_WhiteCeilR_" + cz, z2, new Vector3(11.5f, 5.5f, cz), new Color(0.95f, 0.98f, 1.0f), 28f, 200f);
        }

        // Taktik to'siqlar va FBX tuzilmalar:
        CreateNeonCoverBox(z2, "Z2_Cover_W1", new Vector3(-8.5f, 0.85f, 75f), new Vector3(3.6f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z2, "Z2_Cover_C", new Vector3(-0.5f, 0.85f, 84f), new Vector3(4.2f, 1.7f, 2.2f), cyanMat);
        CreateNeonCoverBox(z2, "Z2_Cover_W2", new Vector3(-9.2f, 0.95f, 99f), new Vector3(4.0f, 1.9f, 2.2f), cyanMat);
        CreateNeonCoverBox(z2, "Z2_Cover_E1", new Vector3(6.5f, 0.85f, 71f), new Vector3(3.2f, 1.7f, 1.8f), orangeMat);
        SpawnPropModel("metalStructureCross", z2, new Vector3(2.2f, 0f, 98f), Quaternion.identity, 2.4f, propObsidianMat, orangeMat, true);
        SpawnPropModel("barrelLarge", z2, new Vector3(-13.5f, 0f, 86f), Quaternion.identity, 1.4f, propObsidianMat, cyanMat, true);
        SpawnPropModel("metalFence", z2, new Vector3(-3.5f, 0f, 106f), Quaternion.identity, 1.35f, propObsidianMat, cyanMat, true);
        if (airDuctPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z2, "Z2_AirDuct_1", airDuctPrefab, new Vector3(1.2f, 1.2f, 7.5f), new Vector3(-12.5f, 5.65f, 76f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(z2, "Z2_AirDuct_2", airDuctPrefab, new Vector3(1.2f, 1.2f, 7.5f), new Vector3(-12.5f, 5.65f, 98f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
        }
        if (hazardBarrierPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z2, "Z2_PlatformEdgeBar_1", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(-13.8f, 0f, 79f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z2, "Z2_PlatformEdgeBar_2", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(-13.8f, 0f, 93f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Kengaytirigan Sharqiy Nazorat Xonasi (Terminal xonasi: x = 8.0..17.6, z = 78..100):
        CreateBox("CtrlRoom_North", z2, new Vector3(12.8f, 2.5f, 100f), new Vector3(9.8f, 5.0f, 0.45f), wallMat, true);
        CreateBox("CtrlRoom_South", z2, new Vector3(12.8f, 2.5f, 78f), new Vector3(9.8f, 5.0f, 0.45f), wallMat, true);
        CreateBox("CtrlRoom_Roof", z2, new Vector3(12.8f, 5.15f, 89f), new Vector3(10.0f, 0.35f, 22.4f), wallMat, true);
        CreateBox("CtrlRoom_West_S", z2, new Vector3(8.0f, 2.5f, 81.2f), new Vector3(0.45f, 5.0f, 6.4f), wallMat, true);
        CreateBox("CtrlRoom_West_N", z2, new Vector3(8.0f, 2.5f, 93.8f), new Vector3(0.45f, 5.0f, 12.4f), wallMat, true);
        CreateBox("CtrlRoom_West_Lintel", z2, new Vector3(8.0f, 3.85f, 86.0f), new Vector3(0.45f, 2.3f, 3.2f), wallMat, true);
        CreateBox("CtrlRoom_CeilLamp", z2, new Vector3(12.8f, 4.92f, 89.0f), new Vector3(5.0f, 0.10f, 2.2f), whiteCyanMat, false, Quaternion.identity, false);
        CreateTacticalDoor(z2, "CtrlRoom_Door", new Vector3(8.0f, 0f, 86.0f), Quaternion.Euler(0f, -90f, 0f), 3.2f, 2.55f);

        // Interaktiv Xavfsizlik Terminali (14.2, 0, 89) va boshqaruv stoli:
        SpawnPropModel("consoleScreen", z2, new Vector3(14.2f, 0f, 89f), Quaternion.Euler(0f, -90f, 0f), 1.65f, propObsidianMat, orangeMat, true);
        SpawnPropModel("console", z2, new Vector3(15.2f, 0f, 92f), Quaternion.Euler(0f, -90f, 0f), 1.25f, propObsidianMat, cyanMat, true);
        GameObject ctrlCmd = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-command-table");
        if (ctrlCmd != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z2, "CtrlRoom_CommandTable", ctrlCmd, new Vector3(2.2f, 1.05f, 1.4f), new Vector3(12.2f, 0f, 94.5f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject ctrlMonitor = RealisticPropHelper.LoadFirstAvailable("MetroProps/curved-gaming-monitor");
        if (ctrlMonitor != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z2, "CtrlRoom_Monitor", ctrlMonitor, 0.95f, new Vector3(15.2f, 0.95f, 92f), -90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        GameObject screenObj = CreateBox("Terminal_HoloScreen", z2, new Vector3(13.75f, 1.35f, 89f), new Vector3(0.08f, 0.65f, 1.1f), terminalScreenMat, false, Quaternion.identity, false);
        dynamicSubtrees.Add(screenObj.transform);
        terminalScreenRenderer = screenObj.GetComponent<Renderer>();
        terminalLight = CreatePointLight("TerminalLight", z2, new Vector3(12.8f, 4.4f, 89f), new Color(0.98f, 0.99f, 1.0f), 22f, 22f);

        // Z = 114m Chiqish va Lazer Darvoza (gap -2.1..2.1):
        CreateBox("Z2_ExitWall_L", z2, new Vector3(-10.05f, 3.4f, 114f), new Vector3(15.9f, 7.0f, 0.8f), wallMat, true);
        CreateBox("Z2_ExitWall_R", z2, new Vector3(10.05f, 3.4f, 114f), new Vector3(15.9f, 7.0f, 0.8f), wallMat, true);
        CreateBox("Z2_ExitLintel", z2, new Vector3(0f, 5.45f, 114f), new Vector3(4.2f, 2.9f, 0.8f), wallMat, true);

        laserGateObj = new GameObject("LaserGate_Barrier");
        laserGateObj.transform.SetParent(z2, false);
        laserGateObj.transform.localPosition = new Vector3(0f, 0f, 114f);
        dynamicSubtrees.Add(laserGateObj.transform);
        laserGateCollider = laserGateObj.AddComponent<BoxCollider>();
        laserGateCollider.center = new Vector3(0f, 2.0f, 0f);
        laserGateCollider.size = new Vector3(4.2f, 4.0f, 0.5f);
        for (int b = 0; b < 4; b++)
        {
            float by = 0.65f + b * 0.75f;
            CreateBox("LaserBeam_" + b, laserGateObj.transform, new Vector3(0f, by, 0f), new Vector3(3.96f, 0.055f, 0.055f), laserRedMat, false, Quaternion.identity, false);
            CreateBox("LaserNodeL_" + b, laserGateObj.transform, new Vector3(-2.02f, by, 0f), new Vector3(0.10f, 0.12f, 0.14f), darkSteelMat, false, Quaternion.identity, false);
            CreateBox("LaserNodeR_" + b, laserGateObj.transform, new Vector3(2.02f, by, 0f), new Vector3(0.10f, 0.12f, 0.14f), darkSteelMat, false, Quaternion.identity, false);
        }

        // ==================== ZONA 3: YOPILGAN YER OSTI O'TISH TUNELI (z = 114..176, kengligi 24m) ====================
        Transform z3 = new GameObject("Zone3_CitySkybridge").transform;
        z3.SetParent(root, false);
        z3RootObj = z3.gameObject;

        Material z3Floor = ScaleFloorMaterial(floorMat, new Vector2(6f, 15f));

        CreateBox("Z3_BridgeFloor", z3, new Vector3(0f, -0.5f, 145f), new Vector3(24.4f, 1.0f, 62f), z3Floor, true);
        CreateBox("Z3_Wall_L", z3, new Vector3(-12.0f, 3.4f, 145f), new Vector3(0.6f, 7.0f, 62.6f), wallMat, true);
        CreateBox("Z3_Wall_R", z3, new Vector3(12.0f, 3.4f, 145f), new Vector3(0.6f, 7.0f, 62.6f), wallMat, true);
        CreateBox("Z3_Roof", z3, new Vector3(0f, 7.0f, 145f), new Vector3(24.8f, 0.5f, 62.6f), wallMat, true);
        CreateBox("Z3_BridgeTrimL", z3, new Vector3(-11.65f, 1.25f, 145f), new Vector3(0.08f, 0.10f, 61.5f), cyanMat, false, Quaternion.identity, false);
        CreateBox("Z3_BridgeTrimR", z3, new Vector3(11.65f, 1.25f, 145f), new Vector3(0.08f, 0.10f, 61.5f), orangeMat, false, Quaternion.identity, false);

        float[] bridgeArchZ = { 126f, 145f, 164f };
        for (int i = 0; i < bridgeArchZ.Length; i++)
        {
            float az = bridgeArchZ[i];
            CreateBox("Z3_ArchLegL_" + i, z3, new Vector3(-11.45f, 3.4f, az), new Vector3(0.65f, 6.8f, 0.9f), coverMat, false);
            CreateBox("Z3_ArchLegR_" + i, z3, new Vector3(11.45f, 3.4f, az), new Vector3(0.65f, 6.8f, 0.9f), coverMat, false);
            CreateBox("Z3_ArchTop_" + i, z3, new Vector3(0f, 6.58f, az), new Vector3(23.5f, 0.42f, 0.9f), darkSteelMat, false);
            CreateBox("Z3_ArchLamp_" + i, z3, new Vector3(0f, 6.32f, az), new Vector3(3.6f, 0.10f, 0.45f), whiteCyanMat, false, Quaternion.identity, false);
            CreatePointLight("Z3_TunnelLight_" + i, z3, new Vector3(0f, 5.4f, az), new Color(0.95f, 0.98f, 1.0f), 36f, 240f);
        }

        CreateNeonCoverBox(z3, "Z3_BridgeCover1", new Vector3(-5.5f, 0.75f, 128f), new Vector3(3.4f, 1.5f, 1.8f), cyanMat);
        CreateNeonCoverBox(z3, "Z3_BridgeCover2", new Vector3(5.5f, 0.75f, 144f), new Vector3(3.4f, 1.5f, 1.8f), orangeMat);
        CreateNeonCoverBox(z3, "Z3_BridgeCover3", new Vector3(-4.2f, 0.85f, 160f), new Vector3(4.0f, 1.7f, 1.8f), cyanMat);
        BuildArmoredConvoyVehicle(z3, "Z3_ArmoredTruck", new Vector3(-8.4f, 0f, 147f), 186f);
        CreateAmmoCrate(z3, "Z3_BridgeAmmoCrate", new Vector3(-2.6f, 0f, 145.5f), 90f, 60, 14);
        BuildFlamingOilDrum(z3, "Z3_FireDrum_1", new Vector3(8.6f, 0f, 134f));
        BuildFlamingOilDrum(z3, "Z3_FireDrum_2", new Vector3(-8.4f, 0f, 160f));
        SpawnPropModel("barrelLarge", z3, new Vector3(6.8f, 0f, 162f), Quaternion.identity, 1.35f, propObsidianMat, orangeMat, true);

        // Z = 176m Bosh Shtab Kirish Eshigi (gap -1.5..1.5):
        CreateBox("Z3_DoorWall_L", z3, new Vector3(-6.75f, 3.4f, 176f), new Vector3(10.5f, 7.0f, 0.8f), wallMat, true);
        CreateBox("Z3_DoorWall_R", z3, new Vector3(6.75f, 3.4f, 176f), new Vector3(10.5f, 7.0f, 0.8f), wallMat, true);
        CreateBox("Z3_DoorLintel", z3, new Vector3(0f, 4.75f, 176f), new Vector3(3.0f, 4.3f, 0.8f), wallMat, true);
        CreateTacticalDoor(z3, "Z3_HqEntranceDoor", new Vector3(0f, 0f, 176f), Quaternion.Euler(0f, 180f, 0f), 3.0f, 2.58f);

        // ==================== ZONA 4: ULKAN BOSH SHTAB ZALI VA KARANTIN (z = 176..244, kengligi 36m) ====================
        Transform z4 = new GameObject("Zone4_HeadquartersHall").transform;
        z4.SetParent(root, false);
        z4RootObj = z4.gameObject;

        Material z4Floor = ScaleFloorMaterial(floorMat, new Vector2(9f, 17f));

        CreateBox("Z4_Floor", z4, new Vector3(0f, -0.5f, 210f), new Vector3(36.4f, 1.0f, 68f), z4Floor, true);
        CreateBox("Z4_Wall_W_S", z4, new Vector3(-18.0f, 3.5f, 193.25f), new Vector3(0.6f, 7.2f, 34.5f), wallMat, true);
        CreateBox("Z4_Wall_W_N", z4, new Vector3(-18.0f, 3.5f, 228.75f), new Vector3(0.6f, 7.2f, 30.5f), wallMat, true);
        CreateBox("Z4_QuarantineDoorLintel", z4, new Vector3(-18.0f, 4.85f, 212f), new Vector3(0.6f, 4.5f, 3.0f), wallMat, true);
        CreateTacticalDoor(z4, "Z4_DarkQuarantineDoor", new Vector3(-18.0f, 0f, 212f), Quaternion.Euler(0f, 90f, 0f), 3.0f, 2.58f);
        CreateBox("Z4_DarkDoorBeacon", z4, new Vector3(-17.62f, 2.95f, 212f), new Vector3(0.12f, 0.18f, 0.85f), laserRedMat, false, Quaternion.identity, false);
        CreatePointLight("Z4_DarkDoorRedGlow", z4, new Vector3(-16.8f, 2.75f, 212f), new Color(1.0f, 0.16f, 0.10f), 5.5f, 2.6f);
        CreateBox("Z4_Wall_E", z4, new Vector3(18.0f, 3.5f, 210f), new Vector3(0.6f, 7.2f, 68f), wallMat, true);

        // 4-Zona Karantin Xonasidagi bio-kapsula:
        AddBioLabChamber(z4, "BioChamber_Z4_Quar", "TAJRIBA-06 (KARANTIN ZOMBISI)", new Vector3(-34.0f, 0f, 203.0f), 90f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 185f, 24f);
        CreateBox("Z4_DarkQuar_Floor", z4, new Vector3(-28.0f, -0.5f, 212f), new Vector3(20.0f, 1.0f, 28.0f), darkRoomMat, true);
        CreateBox("Z4_DarkQuar_WallN", z4, new Vector3(-28.0f, 3.5f, 226f), new Vector3(20.0f, 7.2f, 0.5f), darkRoomMat, true);
        CreateBox("Z4_DarkQuar_WallS", z4, new Vector3(-28.0f, 3.5f, 198f), new Vector3(20.0f, 7.2f, 0.5f), darkRoomMat, true);
        CreateBox("Z4_DarkQuar_WallW", z4, new Vector3(-38.0f, 3.5f, 212f), new Vector3(0.5f, 7.2f, 28.0f), darkRoomMat, true);
        CreateBox("Z4_DarkQuar_Roof", z4, new Vector3(-28.0f, 7.05f, 212f), new Vector3(20.4f, 0.4f, 28.4f), darkRoomMat, true);
        quarantineRoomLight = CreatePointLight("Z4_DarkQuar_Emergency", z4, new Vector3(-28.0f, 5.4f, 212f), new Color(1.0f, 0.15f, 0.12f), 4.6f, 0.14f);
        CreateAmmoCrate(z4, "Z4_QuarantineAmmoCrate", new Vector3(-32.5f, 0f, 222f), 180f, 60, 14);
        CreateNeonCoverBox(z4, "Z4_DarkQuar_Cover1", new Vector3(-27.0f, 0.85f, 206f), new Vector3(3.4f, 1.7f, 2.0f), orangeMat);
        CreateNeonCoverBox(z4, "Z4_DarkQuar_Cover2", new Vector3(-27.0f, 0.85f, 218f), new Vector3(3.4f, 1.7f, 2.0f), cyanMat);
        GameObject gurneyPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/hospital-gurney-stretcher");
        if (gurneyPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_QuarGurney1", gurneyPrefab, new Vector3(0.95f, 1.05f, 2.15f), new Vector3(-22.2f, 0f, 202.5f), 18f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_QuarGurney2", gurneyPrefab, new Vector3(0.95f, 1.05f, 2.15f), new Vector3(-22.2f, 0f, 221.5f), -22f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        GameObject bioBinPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/biohazard-waste-bag-bin");
        if (bioBinPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z4, "Z4_QuarBioBin1", bioBinPrefab, 1.05f, new Vector3(-35.2f, 0f, 217.5f), 75f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(z4, "Z4_QuarBioBin2", bioBinPrefab, 1.05f, new Vector3(-20.4f, 0f, 206.5f), -40f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject crashCartPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/medical-crash-cart");
        if (crashCartPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z4, "Z4_QuarCrashCart", crashCartPrefab, 1.25f, new Vector3(-31.2f, 0f, 201.2f), 40f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        SpawnPropModel("consoleScreen", z4, new Vector3(-35.2f, 0f, 212f), Quaternion.Euler(0f, 90f, 0f), 1.65f, propObsidianMat, orangeMat, true);
        GameObject qScreenObj = CreateBox("Quarantine_HoloScreen", z4, new Vector3(-34.75f, 1.35f, 212f), new Vector3(0.08f, 0.65f, 1.1f), labAlarmScreenMat, false, Quaternion.identity, false);
        dynamicSubtrees.Add(qScreenObj.transform);
        quarantineScreenRenderer = qScreenObj.GetComponent<Renderer>();
        CreateBox("Z4_SouthWall_L", z4, new Vector3(-9.75f, 3.5f, 176f), new Vector3(16.5f, 7.2f, 0.6f), wallMat, true);
        CreateBox("Z4_SouthWall_R", z4, new Vector3(9.75f, 3.5f, 176f), new Vector3(16.5f, 7.2f, 0.6f), wallMat, true);
        CreateBox("Z4_Roof", z4, new Vector3(0f, 7.15f, 210f), new Vector3(36.8f, 0.4f, 68.6f), wallMat, true);

        // Bosh Shtab shipi bo'ylab chiroqlar, ustunlar, HVAC va server stoykalari:
        CreateBox("Z4_BaseboardW_S", z4, new Vector3(-17.64f, 0.12f, 193.25f), new Vector3(0.14f, 0.24f, 34.0f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Z4_BaseboardW_N", z4, new Vector3(-17.64f, 0.12f, 228.75f), new Vector3(0.14f, 0.24f, 30.0f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Z4_BaseboardE", z4, new Vector3(17.64f, 0.12f, 210f), new Vector3(0.14f, 0.24f, 67.5f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Z4_FriezeW", z4, new Vector3(-17.62f, 6.75f, 210f), new Vector3(0.18f, 0.26f, 67.5f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Z4_FriezeE", z4, new Vector3(17.62f, 6.75f, 210f), new Vector3(0.18f, 0.26f, 67.5f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("Z4_HvacDuctW", z4, new Vector3(-11.2f, 6.62f, 210f), new Vector3(0.95f, 0.55f, 65f), ductMat, false, Quaternion.identity, false);
        CreateBox("Z4_HvacDuctE", z4, new Vector3(11.2f, 6.62f, 210f), new Vector3(0.95f, 0.55f, 65f), ductMat, false, Quaternion.identity, false);
        CreateBox("Z4_CableTrayC", z4, new Vector3(0f, 6.72f, 210f), new Vector3(1.10f, 0.16f, 65f), darkSteelMat, false, Quaternion.identity, false);
        if (airDuctPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_AirDuct_1", airDuctPrefab, new Vector3(1.2f, 1.2f, 8.0f), new Vector3(-14.0f, 5.85f, 194f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_AirDuct_2", airDuctPrefab, new Vector3(1.2f, 1.2f, 8.0f), new Vector3(14.0f, 5.85f, 224f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
        }

        for (float hz = 182f; hz <= 238f; hz += 10f)
        {
            if (Mathf.Abs(hz - 212f) > 1f)
            {
                CreateBox("Z4_ColW_" + hz, z4, new Vector3(-17.48f, 3.5f, hz), new Vector3(0.55f, 7.0f, 0.70f), coverMat, false);
            }
            CreateBox("Z4_ColE_" + hz, z4, new Vector3(17.48f, 3.5f, hz), new Vector3(0.55f, 7.0f, 0.70f), coverMat, false);
            CreateBox("Z4_CrossBeam_" + hz, z4, new Vector3(0f, 6.85f, hz), new Vector3(35.2f, 0.28f, 0.52f), darkSteelMat, false, Quaternion.identity, false);
            CreateRecessedCeilingFixture(z4, "Z4_CeilPanelL_" + hz, new Vector3(-7.4f, 6.92f, hz), new Vector3(4.8f, 0.08f, 2.0f));
            CreateRecessedCeilingFixture(z4, "Z4_CeilPanelR_" + hz, new Vector3(7.4f, 6.92f, hz), new Vector3(4.8f, 0.08f, 2.0f));
            // Z4_DarkQuar xonasi qorong'u qolishi uchun nur x chegarasidan oshmaydigan ikki qatorli yorug'lik:
            if (Mathf.Abs((hz - 186f) % 24f) < 1f)
            {
                CreatePointLight("Z4_WhiteOverhead_" + hz, z4, new Vector3(3.0f, 5.65f, hz), new Color(0.95f, 0.98f, 1.0f), 20.5f, 250f);
                CreatePointLight("Z4_WhiteOverheadR_" + hz, z4, new Vector3(11.5f, 5.65f, hz), new Color(0.95f, 0.98f, 1.0f), 28f, 210f);
            }

            float mz = hz + 4.8f;
            if (mz < 240f)
            {
                GameObject rackPrefab = RealisticPropHelper.LoadFirstAvailable(
                    "MetroProps/data-center-server-rack",
                    "CityProps/PH/worn_metal_rack/worn_metal_rack_1k");
                if (Mathf.Abs(hz - 192f) > 1f && Mathf.Abs(hz - 202f) > 1f && Mathf.Abs(hz - 212f) > 1f)
                {
                    if (rackPrefab != null)
                    {
                        RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_RackW_" + hz, rackPrefab, new Vector3(1.5f, 2.4f, 0.85f), new Vector3(-17.1f, 0f, mz), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
                    }
                    else
                    {
                        CreateBox("Z4_RackW_" + hz, z4, new Vector3(-17.2f, 1.35f, mz), new Vector3(0.70f, 2.7f, 1.8f), darkSteelMat, false);
                        CreateBox("Z4_ScrW_" + hz, z4, new Vector3(-16.82f, 1.65f, mz), new Vector3(0.05f, 0.85f, 1.35f), glassScreenMat, false, Quaternion.identity, false);
                    }
                }
                if (Mathf.Abs(hz - 212f) > 1f && Mathf.Abs(hz - 222f) > 1f)
                {
                    if (rackPrefab != null)
                    {
                        RealisticPropHelper.SpawnFittedHorizontal(z4, "Z4_RackE_" + hz, rackPrefab, new Vector3(1.5f, 2.4f, 0.85f), new Vector3(17.1f, 0f, mz), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
                    }
                    else
                    {
                        CreateBox("Z4_RackE_" + hz, z4, new Vector3(17.2f, 1.35f, mz), new Vector3(0.70f, 2.7f, 1.8f), darkSteelMat, false);
                        CreateBox("Z4_ScrE_" + hz, z4, new Vector3(16.82f, 1.65f, mz), new Vector3(0.05f, 0.85f, 1.35f), glassScreenMat, false, Quaternion.identity, false);
                    }
                }
            }
        }

        // Bosh Shtab ichidagi Bio-Laboratoriya Kameralari (faqat shisha oynasi sinib ochilgandagina ko'rinib chiqadi!):
        AddBioLabChamber(z4, "BioChamber_01", "TAJRIBA-03 (BOOKHEAD)", new Vector3(-15.5f, 0f, 196.5f), 90f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 260f, 32f);
        AddBioLabChamber(z4, "BioChamber_02", "TAJRIBA-04 (BIO-ZOMBI)", new Vector3(15.5f, 0f, 221.5f), -90f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 180f, 24f);
        AddBioLabChamber(z4, "BioChamber_03", "TAJRIBA-05 (BIO-YIRTQICH)", new Vector3(15.5f, 0f, 196.5f), -90f, false, "Monsters/Zombie/Prefabs/Zombie2", null, "Z_Walk_InPlace", 195f, 26f);

        // Kengaytirigan Bosh Shtab taktik to'siqlari:
        CreateNeonCoverBox(z4, "Z4_Cover_L1", new Vector3(-7.6f, 0.85f, 190f), new Vector3(3.8f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z4, "Z4_Cover_R1", new Vector3(7.6f, 0.85f, 198f), new Vector3(3.8f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z4, "Z4_Cover_C1", new Vector3(0f, 0.95f, 212f), new Vector3(4.6f, 1.9f, 2.4f), orangeMat);
        CreateNeonCoverBox(z4, "Z4_Cover_L2", new Vector3(-8.4f, 0.85f, 226f), new Vector3(3.8f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z4, "Z4_Cover_R2", new Vector3(8.4f, 0.85f, 228f), new Vector3(3.8f, 1.7f, 2.0f), cyanMat);
        SpawnPropModel("barrelLarge", z4, new Vector3(-13.8f, 0f, 184f), Quaternion.identity, 1.35f, propObsidianMat, orangeMat, true);
        SpawnPropModel("barrelLarge", z4, new Vector3(13.8f, 0f, 236f), Quaternion.identity, 1.35f, propObsidianMat, cyanMat, true);
        SpawnPropModel("consoleScreen", z4, new Vector3(-14.0f, 0f, 185.5f), Quaternion.Euler(0f, 90f, 0f), 1.8f, propObsidianMat, cyanMat, true);
        SpawnPropModel("console", z4, new Vector3(13.8f, 0f, 216f), Quaternion.Euler(0f, -90f, 0f), 1.4f, propObsidianMat, cyanMat, true);
        SpawnPropModel("metalStructureCross", z4, new Vector3(0f, 0f, 232f), Quaternion.identity, 2.4f, propObsidianMat, orangeMat, true);

        // Z = 244m Tomga Chiqish Eshigi va Karantin Lazer Qulfi (gap -1.5..1.5):
        CreateBox("Z4_ExitWall_L", z4, new Vector3(-9.75f, 3.5f, 244f), new Vector3(16.5f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z4_ExitWall_R", z4, new Vector3(9.75f, 3.5f, 244f), new Vector3(16.5f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z4_ExitLintel", z4, new Vector3(0f, 4.85f, 244f), new Vector3(3.0f, 4.5f, 0.8f), wallMat, true);
        CreateTacticalDoor(z4, "Z4_RooftopDoor", new Vector3(0f, 0f, 244f), Quaternion.Euler(0f, 180f, 0f), 3.0f, 2.58f);

        z4LaserLockObj = new GameObject("LaserGate_QuarantineLock");
        z4LaserLockObj.transform.SetParent(z4, false);
        z4LaserLockObj.transform.localPosition = new Vector3(0f, 0f, 243.68f);
        dynamicSubtrees.Add(z4LaserLockObj.transform);
        z4LaserLockCollider = z4LaserLockObj.AddComponent<BoxCollider>();
        z4LaserLockCollider.center = new Vector3(0f, 1.4f, 0f);
        z4LaserLockCollider.size = new Vector3(3.0f, 2.8f, 0.35f);
        for (int b = 0; b < 3; b++)
        {
            float by = 0.65f + b * 0.68f;
            CreateBox("QuarantineBeam_" + b, z4LaserLockObj.transform, new Vector3(0f, by, 0f), new Vector3(2.74f, 0.055f, 0.055f), laserRedMat, false, Quaternion.identity, false);
            CreateBox("QuarantineNodeL_" + b, z4LaserLockObj.transform, new Vector3(-1.40f, by, 0f), new Vector3(0.09f, 0.11f, 0.13f), darkSteelMat, false, Quaternion.identity, false);
            CreateBox("QuarantineNodeR_" + b, z4LaserLockObj.transform, new Vector3(1.40f, by, 0f), new Vector3(0.09f, 0.11f, 0.13f), darkSteelMat, false, Quaternion.identity, false);
        }

        // ==================== ZONA 5: YOPILGAN YER OSTI DEPO ZALI VA KOMANDIR (z = 244..318, kengligi 46m) ====================
        Transform z5 = new GameObject("Zone5_RooftopExtraction").transform;
        z5.SetParent(root, false);
        z5RootObj = z5.gameObject;

        Material plazaFloor = ScaleFloorMaterial(floorMat, new Vector2(11.5f, 18f));

        CreateBox("Z5_PlazaFloor", z5, new Vector3(0f, -0.5f, 281f), new Vector3(46.4f, 1.0f, 74f), plazaFloor, true);
        CreateBox("Z5_SouthWall_L", z5, new Vector3(-20.5f, 3.5f, 244f), new Vector3(5.6f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z5_SouthWall_R", z5, new Vector3(20.5f, 3.5f, 244f), new Vector3(5.6f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z5_PlazaWall_W", z5, new Vector3(-23.0f, 3.5f, 281f), new Vector3(0.6f, 7.2f, 74.6f), wallMat, true);
        CreateBox("Z5_PlazaWall_E", z5, new Vector3(23.0f, 3.5f, 281f), new Vector3(0.6f, 7.2f, 74.6f), wallMat, true);
        CreateBox("Z5_PlazaWall_NL", z5, new Vector3(-13.0f, 3.5f, 318f), new Vector3(20.4f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z5_PlazaWall_NR", z5, new Vector3(13.0f, 3.5f, 318f), new Vector3(20.4f, 7.2f, 0.8f), wallMat, true);
        CreateBox("Z5_BunkerLintel", z5, new Vector3(0f, 5.45f, 318f), new Vector3(6.0f, 3.7f, 0.8f), wallMat, true);
        CreateBox("Z5_Roof", z5, new Vector3(0f, 7.2f, 281f), new Vector3(46.8f, 0.5f, 74.6f), wallMat, true);
        CreateBox("Z5_PlazaTrim_W", z5, new Vector3(-22.62f, 3.8f, 281f), new Vector3(0.08f, 0.14f, 72f), cyanMat, false, Quaternion.identity, false);
        CreateBox("Z5_PlazaTrim_E", z5, new Vector3(22.62f, 3.8f, 281f), new Vector3(0.08f, 0.14f, 72f), orangeMat, false, Quaternion.identity, false);

        for (float pz = 256f; pz <= 306f; pz += 25f)
        {
            CreateBox("Z5_CrossBeam_" + pz, z5, new Vector3(0f, 6.8f, pz), new Vector3(45.4f, 0.35f, 0.7f), darkSteelMat, false, Quaternion.identity, false);
            CreateRecessedCeilingFixture(z5, "Z5_CeilLampL_" + pz, new Vector3(-9.5f, 6.90f, pz), new Vector3(5.2f, 0.08f, 1.8f));
            CreateRecessedCeilingFixture(z5, "Z5_CeilLampR_" + pz, new Vector3(9.5f, 6.90f, pz), new Vector3(5.2f, 0.08f, 1.8f));
            CreatePointLight("Z5_HallLightL_" + pz, z5, new Vector3(-10f, 5.6f, pz), new Color(0.94f, 0.97f, 1.0f), 42f, 260f);
            CreatePointLight("Z5_HallLightR_" + pz, z5, new Vector3(10f, 5.6f, pz), new Color(0.94f, 0.97f, 1.0f), 42f, 260f);
        }
        if (airDuctPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z5, "Z5_AirDuct_1", airDuctPrefab, new Vector3(1.3f, 1.3f, 9.0f), new Vector3(-16.0f, 5.9f, 268f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(z5, "Z5_AirDuct_2", airDuctPrefab, new Vector3(1.3f, 1.3f, 9.0f), new Vector3(16.0f, 5.9f, 294f), 0f, worldSpace: true, groundBottom: false, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);
        }

        z5BunkerLockObj = new GameObject("LaserGate_BunkerLock");
        z5BunkerLockObj.transform.SetParent(z5, false);
        z5BunkerLockObj.transform.localPosition = new Vector3(0f, 0f, 317.8f);
        dynamicSubtrees.Add(z5BunkerLockObj.transform);
        z5BunkerLockCollider = z5BunkerLockObj.AddComponent<BoxCollider>();
        z5BunkerLockCollider.center = new Vector3(0f, 1.8f, 0f);
        z5BunkerLockCollider.size = new Vector3(6.0f, 3.6f, 0.45f);
        for (int b = 0; b < 4; b++)
        {
            float by = 0.7f + b * 0.78f;
            CreateBox("BunkerBeam_" + b, z5BunkerLockObj.transform, new Vector3(0f, by, 0f), new Vector3(5.76f, 0.06f, 0.06f), laserRedMat, false, Quaternion.identity, false);
            CreateBox("BunkerNodeL_" + b, z5BunkerLockObj.transform, new Vector3(-2.92f, by, 0f), new Vector3(0.12f, 0.13f, 0.15f), darkSteelMat, false, Quaternion.identity, false);
            CreateBox("BunkerNodeR_" + b, z5BunkerLockObj.transform, new Vector3(2.92f, by, 0f), new Vector3(0.12f, 0.13f, 0.15f), darkSteelMat, false, Quaternion.identity, false);
        }

        CreateNeonCoverBox(z5, "Z5_Cover1_L", new Vector3(-10.2f, 0.85f, 258f), new Vector3(4.2f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z5, "Z5_Cover1_R", new Vector3(10.2f, 0.85f, 258f), new Vector3(4.2f, 1.7f, 2.0f), cyanMat);
        CreateNeonCoverBox(z5, "Z5_Cover2_C", new Vector3(0f, 0.90f, 274f), new Vector3(5.2f, 1.8f, 2.2f), orangeMat);
        CreateNeonCoverBox(z5, "Z5_Cover3_L", new Vector3(-10.6f, 0.85f, 290f), new Vector3(4.2f, 1.7f, 2.0f), orangeMat);
        CreateNeonCoverBox(z5, "Z5_Cover3_R", new Vector3(10.6f, 0.85f, 290f), new Vector3(4.2f, 1.7f, 2.0f), orangeMat);
        BuildArmoredConvoyVehicle(z5, "Z5_CommandTruck", new Vector3(17.6f, 0f, 272f), -162f);
        BuildFlamingOilDrum(z5, "Z5_FireDrum_L", new Vector3(-16.5f, 0f, 266f));
        BuildFlamingOilDrum(z5, "Z5_FireDrum_R", new Vector3(16.5f, 0f, 284f));
        CreateAmmoCrate(z5, "Z5_BunkerEntranceAmmo", new Vector3(-12.5f, 0f, 306f), 45f, 60, 14);

        GameObject z5Checkpoint = RealisticPropHelper.LoadFirstAvailable("MetroProps/military-checkpoint");
        if (z5Checkpoint != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z5, "Z5_MilitaryCheckpoint", z5Checkpoint, new Vector3(4.8f, 3.2f, 3.6f), new Vector3(-16.8f, 0f, 252f), 32f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z5Sandbags = RealisticPropHelper.LoadFirstAvailable("MetroProps/sandbag-wall-barricade");
        if (z5Sandbags != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z5, "Z5_SandbagPostL", z5Sandbags, new Vector3(3.8f, 1.25f, 1.3f), new Vector3(-6.4f, 0f, 306f), 12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z5, "Z5_SandbagPostR", z5Sandbags, new Vector3(3.8f, 1.25f, 1.3f), new Vector3(6.4f, 0f, 306f), -12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z5Stove = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/barrel_stove/barrel_stove_1k");
        if (z5Stove != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z5, "Z5_CampStove", z5Stove, 1.30f, new Vector3(-13.8f, 0f, 255f), 25f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z5Crate = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/wooden_crate_01/wooden_crate_01_1k");
        if (z5Crate != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z5, "Z5_SupplyCrate", z5Crate, 1.25f, new Vector3(-11.8f, 0f, 253.5f), -15f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        SpawnPropModel("station", z5, new Vector3(-17.5f, 0f, 304f), Quaternion.Euler(0f, 35f, 0f), 4.8f, propObsidianMat, propTrimMat, true);
        SpawnPropModel("satelliteDishLarge", z5, new Vector3(17.5f, 0f, 304f), Quaternion.Euler(0f, -145f, 0f), 4.6f, propObsidianMat, propTrimMat, true);
        GameObject z5Turret = AutomatedSentryTurret.LoadPreferredTurretPrefab();
        if (z5Turret != null)
        {
            GameObject turretL = RealisticPropHelper.SpawnFittedByMaxDim(z5, "Z5_BunkerTurret_L", z5Turret, 2.2f, new Vector3(-6.2f, 0f, 314.5f), 180f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            if (turretL != null)
            {
                dynamicSubtrees.Add(turretL.transform);
                AutomatedSentryTurret tL = turretL.AddComponent<AutomatedSentryTurret>();
                tL.Initialize("TUREL_CHAP", playerTransform, 180f, 220f, 0f, 322f, 115f);
                bunkerTurrets.Add(tL);
            }

            GameObject turretR = RealisticPropHelper.SpawnFittedByMaxDim(z5, "Z5_BunkerTurret_R", z5Turret, 2.2f, new Vector3(6.2f, 0f, 314.5f), 180f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            if (turretR != null)
            {
                dynamicSubtrees.Add(turretR.transform);
                AutomatedSentryTurret tR = turretR.AddComponent<AutomatedSentryTurret>();
                tR.Initialize("TUREL_ONG", playerTransform, 180f, 220f, 1.35f, 322f, 115f);
                bunkerTurrets.Add(tR);
            }
        }

        // ==================== ZONA 6: ULKAN YER OSTI MAXFIY BAZASI (Nishab z = 318..352, Bunker z = 352..492, kengligi 56m) ====================
        Transform z6 = new GameObject("Zone6_UndergroundBase").transform;
        z6.SetParent(root, false);
        z6RootObj = z6.gameObject;

        // Yer ostiga tushuvchi nishab yo'lak (y = 0 -> -10m, z = 318..352 — ikki uchi 2m ortiqcha qoplamali, tirqishsiz!):
        Quaternion rampRot = Quaternion.Euler(16.3895f, 0f, 0f);
        Material rampFloorMat = ScaleFloorMaterial(floorMat, new Vector2(3.5f, 9f));
        CreateBox("Z6_RampFloor", z6, new Vector3(0f, -5.48f, 335f), new Vector3(14.6f, 1.0f, 38.6f), rampFloorMat, true, rampRot);
        CreateBox("Z6_RampWall_L", z6, new Vector3(-7.2f, -2.5f, 335f), new Vector3(0.6f, 6.2f, 38.6f), wallMat, true, rampRot);
        CreateBox("Z6_RampWall_R", z6, new Vector3(7.2f, -2.5f, 335f), new Vector3(0.6f, 6.2f, 38.6f), wallMat, true, rampRot);
        CreateBox("Z6_RampRoof", z6, new Vector3(0f, 0.55f, 335f), new Vector3(15.0f, 0.4f, 38.6f), wallMat, true, rampRot);
        CreatePointLight("Z6_RampLight_1", z6, new Vector3(0f, 2.15f, 326f), new Color(0.96f, 0.98f, 1.0f), 34f, 210f);
        CreatePointLight("Z6_RampLight_2", z6, new Vector3(0f, -3.15f, 344f), new Color(0.96f, 0.98f, 1.0f), 34f, 210f);
        CreateBox("Z6_RampLampPanel_1", z6, new Vector3(0f, 2.94f, 326f), new Vector3(3.2f, 0.08f, 0.45f), whiteCyanMat, false, rampRot, false);
        CreateBox("Z6_RampLampPanel_2", z6, new Vector3(0f, -2.36f, 344f), new Vector3(3.2f, 0.08f, 0.45f), whiteCyanMat, false, rampRot, false);

        // Ulkan Yer Osti Zali (z = 352..492, 2 ta 70m bo'lak — URP 8 chiroq cheklovi har ikkala yarimni yoritishi uchun):
        Material z6Floor = ScaleFloorMaterial(floorMat, new Vector2(14f, 17.5f));
        CreateBox("Z6_Floor_S", z6, new Vector3(0f, -10.5f, 387f), new Vector3(56.4f, 1.0f, 70f), z6Floor, true);
        CreateBox("Z6_Floor_N", z6, new Vector3(0f, -10.5f, 457f), new Vector3(56.4f, 1.0f, 70f), z6Floor, true);
        CreateBox("Z6_Wall_W_S", z6, new Vector3(-28.0f, -5.0f, 387f), new Vector3(0.6f, 10.0f, 70f), wallMat, true);
        CreateBox("Z6_Wall_W_N", z6, new Vector3(-28.0f, -5.0f, 457f), new Vector3(0.6f, 10.0f, 70f), wallMat, true);
        CreateBox("Z6_Wall_E_S", z6, new Vector3(28.0f, -5.0f, 387f), new Vector3(0.6f, 10.0f, 70f), wallMat, true);
        CreateBox("Z6_Wall_E_N", z6, new Vector3(28.0f, -5.0f, 457f), new Vector3(0.6f, 10.0f, 70f), wallMat, true);
        CreateBox("Z6_Wall_NL", z6, new Vector3(-17.0f, -5.0f, 492f), new Vector3(22.0f, 10.0f, 0.8f), wallMat, true);
        CreateBox("Z6_Wall_NR", z6, new Vector3(17.0f, -5.0f, 492f), new Vector3(22.0f, 10.0f, 0.8f), wallMat, true);
        CreateBox("Z6_ExitLintel", z6, new Vector3(0f, -1.8f, 492f), new Vector3(12.0f, 3.6f, 0.8f), wallMat, true);
        escapeTunnelGateObj = CreateBox("Z6_EscapeGate", z6, new Vector3(0f, -6.8f, 492f), new Vector3(12.0f, 6.4f, 0.35f), orangeMat, true);
        GameObject gateShutter = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/rollershutter_door/rollershutter_door_1k", "MetroProps/sci-fi-airlock-door");
        if (gateShutter != null)
        {
            MeshRenderer gateMr = escapeTunnelGateObj.GetComponent<MeshRenderer>();
            if (gateMr != null) gateMr.enabled = false;
            RealisticPropHelper.SpawnFittedHorizontal(escapeTunnelGateObj.transform, "Z6_EscapeGateRealDoor", gateShutter, new Vector3(12.0f, 6.4f, 0.42f), Vector3.zero, 0f, worldSpace: false, groundBottom: false, uniformScale: false, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        dynamicSubtrees.Add(escapeTunnelGateObj.transform);
        escapeTunnelGateCollider = escapeTunnelGateObj.GetComponent<Collider>();

        // 6-Zona shimolidagi Evakuatsiya Mashina Tunneli (z = 486..588m, pol y = -10.0m, oxirgi devor kollayderli — askarlar tushib ketmaydi!):
        Material escapeFloorMat = ScaleFloorMaterial(floorMat, new Vector2(3f, 24f));
        CreateBox("Z6_EscapeFloor", z6, new Vector3(0f, -10.5f, 537f), new Vector3(13.6f, 1.0f, 102.0f), escapeFloorMat, true);
        CreateBox("Z6_EscapeWall_L", z6, new Vector3(-6.2f, -6.0f, 537f), new Vector3(0.6f, 8.2f, 102.0f), wallMat, true);
        CreateBox("Z6_EscapeWall_R", z6, new Vector3(6.2f, -6.0f, 537f), new Vector3(0.6f, 8.2f, 102.0f), wallMat, true);
        CreateBox("Z6_EscapeRoof", z6, new Vector3(0f, -1.9f, 537f), new Vector3(13.0f, 0.5f, 102.0f), wallMat, true);
        CreateBox("Z6_EscapeEndWall", z6, new Vector3(0f, -6.0f, 580f), new Vector3(13.6f, 8.4f, 0.9f), wallMat, true);
        for (float tz = 502f; tz <= 570f; tz += 22f)
        {
            CreateBox("Z6_EscapeStripL_" + tz, z6, new Vector3(-5.8f, -9.8f, tz), new Vector3(0.18f, 0.14f, 8.0f), portalBeamMat, false, Quaternion.identity, false);
            CreateBox("Z6_EscapeStripR_" + tz, z6, new Vector3(5.8f, -9.8f, tz), new Vector3(0.18f, 0.14f, 8.0f), portalBeamMat, false, Quaternion.identity, false);
            CreateBox("Z6_EscapeLamp_" + tz, z6, new Vector3(0f, -2.2f, tz), new Vector3(4.2f, 0.12f, 1.2f), whiteCyanMat, false, Quaternion.identity, false);
            CreatePointLight("Z6_EscapeLight_" + tz, z6, new Vector3(0f, -3.5f, tz), new Color(0.84f, 0.98f, 0.90f), 34f, 210f, false);
        }
        CreateBox("Z6_Wall_SL", z6, new Vector3(-17.6f, -5.0f, 352f), new Vector3(21.2f, 10.0f, 0.8f), wallMat, true);
        CreateBox("Z6_Wall_SR", z6, new Vector3(17.6f, -5.0f, 352f), new Vector3(21.2f, 10.0f, 0.8f), wallMat, true);
        CreateBox("Z6_Wall_SLintel", z6, new Vector3(0f, -1.8f, 352f), new Vector3(14.0f, 3.6f, 0.8f), wallMat, true);
        CreateBox("Z6_Roof_S", z6, new Vector3(0f, -0.25f, 387f), new Vector3(57.2f, 0.5f, 70.4f), wallMat, true);
        CreateBox("Z6_Roof_N", z6, new Vector3(0f, -0.25f, 457f), new Vector3(57.2f, 0.5f, 70.4f), wallMat, true);

        // Yer osti bazasi ustunlari, kuchli markaziy yorug'lik va shift tuzilmalari:
        for (float bz = 368f; bz <= 472f; bz += 26f)
        {
            CreateBox("Z6_PillarL_" + bz, z6, new Vector3(-13.5f, -5.2f, bz), new Vector3(1.6f, 9.6f, 1.6f), coverMat, true);
            CreateBox("Z6_PillarR_" + bz, z6, new Vector3(13.5f, -5.2f, bz), new Vector3(1.6f, 9.6f, 1.6f), coverMat, true);
            CreateBox("Z6_PillarRingL_" + bz, z6, new Vector3(-13.5f, -6.5f, bz), new Vector3(1.75f, 0.16f, 1.75f), orangeMat, false, Quaternion.identity, false);
            CreateBox("Z6_PillarRingR_" + bz, z6, new Vector3(13.5f, -6.5f, bz), new Vector3(1.75f, 0.16f, 1.75f), cyanMat, false, Quaternion.identity, false);
            CreateBox("Z6_Beam_" + bz, z6, new Vector3(0f, -0.8f, bz), new Vector3(55.4f, 0.5f, 0.8f), darkSteelMat, false, Quaternion.identity, false);
            CreateRecessedCeilingFixture(z6, "Z6_CeilLamp_" + bz, new Vector3(0f, -0.62f, bz), new Vector3(8.5f, 0.10f, 2.2f));
            CreatePointLight("Z6_CenterLight_" + bz, z6, new Vector3(0f, -2.2f, bz), new Color(0.95f, 0.97f, 1.0f), 46f, 280f, false);
        }

        // Yer osti taktik himoya bloklari, o'q qutilari va yonuvchi bochkalar:
        CreateNeonCoverBox(z6, "Z6_Cover_1L", new Vector3(-6.8f, -9.15f, 368f), new Vector3(4.2f, 1.7f, 2.2f), cyanMat);
        CreateNeonCoverBox(z6, "Z6_Cover_1R", new Vector3(6.8f, -9.15f, 376f), new Vector3(4.2f, 1.7f, 2.2f), orangeMat);
        CreateNeonCoverBox(z6, "Z6_Cover_2C", new Vector3(0f, -9.05f, 398f), new Vector3(5.6f, 1.9f, 2.4f), orangeMat);
        CreateNeonCoverBox(z6, "Z6_Cover_3L", new Vector3(-8.5f, -9.15f, 422f), new Vector3(4.4f, 1.7f, 2.2f), cyanMat);
        CreateNeonCoverBox(z6, "Z6_Cover_3R", new Vector3(8.5f, -9.15f, 430f), new Vector3(4.4f, 1.7f, 2.2f), cyanMat);
        CreateNeonCoverBox(z6, "Z6_Cover_4C", new Vector3(0f, -9.05f, 446f), new Vector3(6.0f, 1.9f, 2.4f), orangeMat);

        BuildArmoredConvoyVehicle(z6, "Z6_BunkerTruck", new Vector3(18.5f, -10.0f, 362f), -155f);
        GameObject z6BunkerPost = RealisticPropHelper.LoadFirstAvailable("MetroProps/concrete-bunker");
        if (z6BunkerPost != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_ConcreteBunker_W", z6BunkerPost, new Vector3(5.2f, 3.2f, 4.4f), new Vector3(-18.5f, -10.0f, 364f), 28f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z6Server = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-server-rack");
        if (z6Server != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_ServerBank_W", z6Server, new Vector3(1.6f, 2.5f, 1.0f), new Vector3(-13.5f, -10.0f, 412f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_ServerBank_E", z6Server, new Vector3(1.6f, 2.5f, 1.0f), new Vector3(13.5f, -10.0f, 412f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        BuildFlamingOilDrum(z6, "Z6_Fire_1", new Vector3(-18.5f, -10.0f, 382f));
        BuildFlamingOilDrum(z6, "Z6_Fire_2", new Vector3(18.5f, -10.0f, 420f));

        CreateAmmoCrate(z6, "Z6_Ammo_Entry", new Vector3(0f, -10.0f, 362f), 180f, 60, 14);
        CreateAmmoCrate(z6, "Z6_Ammo_Mid", new Vector3(-19.5f, -10.0f, 412f), 90f, 60, 14);
        CreateAmmoCrate(z6, "Z6_Ammo_Boss", new Vector3(19.5f, -10.0f, 448f), -90f, 60, 14);

        SpawnUndergroundBioReactor(z6, "Z6_BioReactor_W", new Vector3(-19.5f, -10.0f, 390f));
        SpawnUndergroundBioReactor(z6, "Z6_BioReactor_E", new Vector3(19.5f, -10.0f, 434f));

        // YER OSTI BAZASIDA HAMMA ZOMBILAR SIMLANGAN SHISHA KAPSULALAR ICHIDA (8 ta kapsula + 1 ta ALFA-MUTANT kapsulasi):
        AddBioLabChamber(z6, "BioChamber_Z6_W1", "YER-OSTI-01", new Vector3(-25.4f, -10.0f, 374f), 90f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 170f, 22f, true, false);
        AddBioLabChamber(z6, "BioChamber_Z6_E1", "YER-OSTI-02", new Vector3(25.4f, -10.0f, 378f), -90f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 230f, 26f, false, false);
        AddBioLabChamber(z6, "BioChamber_Z6_W2", "YER-OSTI-03", new Vector3(-25.4f, -10.0f, 398f), 90f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 230f, 26f, false, false);
        AddBioLabChamber(z6, "BioChamber_Z6_E2", "YER-OSTI-04", new Vector3(25.4f, -10.0f, 402f), -90f, false, "Monsters/Zombie/Prefabs/Zombie2", null, "Z_Walk_InPlace", 180f, 24f, true, false);
        AddBioLabChamber(z6, "BioChamber_Z6_W3", "YER-OSTI-05", new Vector3(-25.4f, -10.0f, 424f), 90f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 185f, 24f, true, false);
        AddBioLabChamber(z6, "BioChamber_Z6_E3", "YER-OSTI-06", new Vector3(25.4f, -10.0f, 428f), -90f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 240f, 28f, false, false);
        AddBioLabChamber(z6, "BioChamber_Z6_W4", "YER-OSTI-07", new Vector3(-25.4f, -10.0f, 448f), 90f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 240f, 28f, false, false);
        AddBioLabChamber(z6, "BioChamber_Z6_E4", "YER-OSTI-08", new Vector3(25.4f, -10.0f, 452f), -90f, false, "Monsters/Zombie/Prefabs/Zombie3", null, "Z_Walk_InPlace", 190f, 25f, true, false);
        AddBioLabChamber(z6, "BioChamber_Z6_Boss", "ALFA-MUTANT (YER OSTI XOJAYINI)", new Vector3(0f, -10.0f, 462f), 180f, true, "Monsters/BookHeadMonster/Prefabs/BookHeadMonster_withBlood", "Monsters/BookHeadMonster/Meshes/BookHeadMonster", "Z_Walk1_InPlace", 520f, 34f, true, true);

        // Yer ostidagi URAL-4320 Harbiy Yuk Mashinasi (z = 474, y = -10m):
        GameObject carGo = new GameObject("EscapeTruck_Ural4320");
        carGo.transform.SetParent(z6, false);
        escapeCar = carGo.AddComponent<EscapeCarController>();
        escapeCar.Initialize(
            new Vector3(0f, -10.0f, 474f),
            0f,
            playerTransform,
            CompleteMission,
            "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        escapeCar.PromptText = "[E] URAL-4320 HARBIY YUK MASHINASIGA O'TIRISH (QOCHISH)";
        dynamicSubtrees.Add(escapeCar.transform);
        if (hazardBarrierPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_TruckFlankBar_L1", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(-6.8f, -10.0f, 472f), 15f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_TruckFlankBar_R1", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(6.8f, -10.0f, 472f), -15f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_TruckFlankBar_L2", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(-7.5f, -10.0f, 466f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(z6, "Z6_TruckFlankBar_R2", hazardBarrierPrefab, new Vector3(2.8f, 1.0f, 0.85f), new Vector3(7.5f, -10.0f, 466f), 0f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Yer ostidagi Reaktor Bloklari va Yashil Signal Portali (z = 486, y = -10m):
        GameObject z6Reactor = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-reactor-core");
        if (z6Reactor != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z6, "Z6_Reactor_W", z6Reactor, 3.6f, new Vector3(-21.5f, -10.0f, 470f), 45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(z6, "Z6_Reactor_E", z6Reactor, 3.6f, new Vector3(21.5f, -10.0f, 470f), -45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject z6Comp = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/old_military_compressor/old_military_compressor_1k", "CityProps/PH/portable_generator/portable_generator_1k");
        if (z6Comp != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(z6, "Z6_MilitaryCompressor", z6Comp, 2.75f, new Vector3(-20.0f, -10.0f, 392f), 65f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        portalBeamObj = CreateBox("ExtractionFlare_Beam", z6, new Vector3(0f, -5.8f, 574f), new Vector3(0.65f, 8.2f, 0.65f), portalBeamMat, false, Quaternion.identity, false);
        dynamicSubtrees.Add(portalBeamObj.transform);
        portalBeamObj.SetActive(false);
        portalBeaconLight = CreatePointLight("PortalBeaconLight", z6, new Vector3(0f, -4.5f, 492f), new Color(0.28f, 0.94f, 0.45f), 28f, 16f);

        // Tashqarida Ko'prik (Z3) va Tom Maydoni (Z5) atrofida qad ko'targan 25 ta baland osmono'par bino (tunnelga xalaqit bermaydigan qilib):
        Vector4[] cityTowers =
        {
            new Vector4(-26f, 124f, 13f, 96f),  new Vector4(26f, 124f, 13f, 102f),
            new Vector4(-32f, 146f, 15f, 124f), new Vector4(32f, 146f, 15f, 118f),
            new Vector4(-28f, 168f, 14f, 108f), new Vector4(28f, 168f, 14f, 112f),
            new Vector4(-58f, 136f, 18f, 152f), new Vector4(58f, 136f, 18f, 148f),
            new Vector4(-62f, 166f, 20f, 168f), new Vector4(62f, 166f, 20f, 162f),

            new Vector4(-38f, 254f, 15f, 120f), new Vector4(38f, 254f, 15f, 126f),
            new Vector4(-40f, 282f, 16f, 138f), new Vector4(40f, 282f, 16f, 134f),
            new Vector4(-38f, 310f, 15f, 128f), new Vector4(38f, 310f, 15f, 132f),
            new Vector4(-68f, 270f, 20f, 165f), new Vector4(68f, 270f, 20f, 170f),
            new Vector4(-68f, 308f, 18f, 154f), new Vector4(68f, 308f, 18f, 158f),
            new Vector4(-48f, 344f, 16f, 142f), new Vector4(48f, 344f, 16f, 146f),
            new Vector4(-56f, 382f, 20f, 175f), new Vector4(-58f, 210f, 16f, 146f),
            new Vector4(36f, 210f, 16f, 150f)
        };
        skylineRootObj = TronEnvironmentBuilder.BuildSkyscraperRing(root, cityTowers, coverMat);

        // Har bir zona uchun real PBR aks ettirish (ReflectionProbe):
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z1_ReflectionProbe", z1, new Vector3(0f, 2.4f, 29f), new Vector3(19f, 7f, 68f));
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z2_ReflectionProbe", z2, new Vector3(0f, 2.8f, 88f), new Vector3(38f, 8f, 54f));
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z3_ReflectionProbe", z3, new Vector3(0f, 4.0f, 145f), new Vector3(26f, 12f, 64f));
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z4_ReflectionProbe", z4, new Vector3(0f, 2.9f, 210f), new Vector3(38f, 8f, 70f));
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z5_ReflectionProbe", z5, new Vector3(0f, 4.5f, 281f), new Vector3(48f, 14f, 76f));
        TronEnvironmentBuilder.CreateZoneReflectionProbe("Z6_ReflectionProbe", z6, new Vector3(0f, -5.0f, 422f), new Vector3(58f, 12f, 142f));

        // Har bir zonadagi statik devor/pol/qutilarni bitta Draw Call ga birlashtirish (Static Batching):
        CombineZoneStatics(z1);
        CombineZoneStatics(z2);
        CombineZoneStatics(z3);
        CombineZoneStatics(z4);
        CombineZoneStatics(z5);
        CombineZoneStatics(z6);
    }

    private void CombineZoneStatics(Transform zoneRoot)
    {
        if (zoneRoot == null) return;
        MeshFilter[] mfs = zoneRoot.GetComponentsInChildren<MeshFilter>(true);
        List<GameObject> statics = new List<GameObject>(mfs.Length);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            // Katta zal pol/devor/shiplarini bitta meshga qo'shmaymiz — URP 8 chiroq limiti har segmentga alohida ishlasin:
            string objName = mf.gameObject.name;
            if (objName.Contains("_Floor") || objName.Contains("_Wall_") || objName.Contains("_Roof")) continue;
            // Faqat yengil konstruksiya/qutilarni static batch qilamiz; 20K tri GLB prop'lar LODGroup culling da qolsin:
            if (mf.sharedMesh.vertexCount > 512) continue;
            if (mf.GetComponentInParent<LODGroup>() != null) continue;
            if (IsInsideDynamicSubtree(mf.transform)) continue;
            statics.Add(mf.gameObject);
        }
        TronEnvironmentBuilder.CombineStaticBatchSafely(statics, zoneRoot.gameObject);
    }

    private bool IsInsideDynamicSubtree(Transform tr)
    {
        Transform cur = tr;
        while (cur != null)
        {
            if (dynamicSubtrees.Contains(cur)) return true;
            cur = cur.parent;
        }
        return false;
    }

    private void SpawnCampaignEnemiesAndBoss()
    {
        Transform playerTr = playerTransform;

        // 1-Zona: Metro Tuneli dushmanlari va keng Omborkhona soqchilari (to'siqlar ortida suhbatlashuvchi juftliklar + elita!)
        currentSpawnZone = 1;
        ArenaBotAgent z1t1 = SpawnGuard("TUNNEL_1", new Vector3(2.2f, 0.08f, 24f), 90f, new Vector3(2.5f, 0.08f, 24f), 3.0f, 30f, 105f, 25f, false, playerTr);
        ArenaBotAgent z1t2 = SpawnGuard("TUNNEL_4", new Vector3(4.2f, 0.08f, 24.4f), 270f, new Vector3(2.5f, 0.08f, 24f), 3.0f, 30f, 105f, 25f, false, playerTr);
        z1t1.SetAssignedWeapon(WeaponId.AK74M);
        z1t2.SetAssignedWeapon(WeaponId.M16A3);
        z1t1.SetTalkingPartner(z1t2);
        z1t2.SetTalkingPartner(z1t1);

        // TUNNEL_2 — yangi SST-30 SMG tushadigan birinchi bot (o'yinchi erta sinab ko'radi!):
        SpawnGuard("TUNNEL_2", new Vector3(-2.6f, 0.08f, 38f), 180f, new Vector3(0f, 0.08f, 38f), 4.0f, 32f, 115f, 30f, false, playerTr).SetAssignedWeapon(WeaponId.Smg);
        SpawnGuard("TUNNEL_3", new Vector3(2.2f, 0.08f, 51f), 180f, new Vector3(0f, 0.08f, 50f), 4.0f, 34f, 120f, 30f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("TUNNEL_5", new Vector3(-2.4f, 0.08f, 55f), 180f, new Vector3(-1f, 0.08f, 54f), 3.8f, 32f, 125f, 35f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);

        ArenaBotAgent omb1 = SpawnGuard("OMBOR_SOQCHI", new Vector3(15.5f, 0.08f, 44.5f), 90f, new Vector3(16.0f, 0.08f, 43f), 3.0f, 22f, 110f, 25f, false, playerTr);
        ArenaBotAgent omb2 = SpawnGuard("OMBOR_SOQCHI_2", new Vector3(17.8f, 0.08f, 44.2f), 270f, new Vector3(17.0f, 0.08f, 43f), 3.0f, 22f, 110f, 25f, false, playerTr);
        omb1.SetAssignedWeapon(WeaponId.Saiga);
        omb2.SetAssignedWeapon(WeaponId.ACR);
        omb1.SetTalkingPartner(omb2);
        omb2.SetTalkingPartner(omb1);

        // 2-Zona: Keng Xavfsizlik Bazasi dushmanlari (suhbatlashuvchi soqchilar + elita hujumchilar):
        currentSpawnZone = 2;
        ArenaBotAgent z2a = SpawnGuard("BAZA_ALFA", new Vector3(-8.2f, 0.08f, 77f), 90f, new Vector3(-6f, 0.08f, 77f), 8.5f, 34f, 120f, 30f, false, playerTr);
        ArenaBotAgent z2b = SpawnGuard("BAZA_DELTA", new Vector3(-6.0f, 0.08f, 77.4f), 270f, new Vector3(-6f, 0.08f, 77f), 8.5f, 34f, 120f, 30f, false, playerTr);
        z2a.SetAssignedWeapon(WeaponId.AK74M);
        z2b.SetAssignedWeapon(WeaponId.M4DMR);
        z2a.SetTalkingPartner(z2b);
        z2b.SetTalkingPartner(z2a);

        SpawnGuard("BAZA_BRAVO", new Vector3(3.4f, 0.08f, 86.5f), 180f, new Vector3(2.5f, 0.08f, 88f), 7.0f, 34f, 120f, 30f, false, playerTr).SetAssignedWeapon(WeaponId.ACR);
        SpawnGuard("BAZA_SIGMA", new Vector3(-8.0f, 0.08f, 101f), 175f, new Vector3(-6f, 0.08f, 100f), 8.0f, 36f, 125f, 35f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("BAZA_TITAN", new Vector3(2.5f, 0.08f, 104f), 180f, new Vector3(0f, 0.08f, 103f), 7.5f, 34f, 145f, 45f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        SpawnGuard("BAZA_KOMANDO", new Vector3(11.8f, 0.08f, 92.5f), -90f, new Vector3(11.5f, 0.08f, 91f), 2.5f, 24f, 125f, 35f, false, playerTr).SetAssignedWeapon(WeaponId.ACR);
        SpawnGuard("BAZA_NAZORAT_2", new Vector3(12.5f, 0.08f, 83.5f), -90f, new Vector3(12.0f, 0.08f, 85f), 2.5f, 24f, 120f, 30f, false, playerTr).SetAssignedWeapon(WeaponId.Saiga);
        ArenaBotAgent g1 = SpawnGuard("GEN_SOQCHI", new Vector3(-24.5f, 0.08f, 83.5f), 0f, new Vector3(-25.0f, 0.08f, 85.5f), 3.0f, 22f, 120f, 30f, false, playerTr);
        ArenaBotAgent g2 = SpawnGuard("GEN_SOQCHI_2", new Vector3(-24.8f, 0.08f, 85.8f), 180f, new Vector3(-25.0f, 0.08f, 85.5f), 3.0f, 22f, 120f, 30f, false, playerTr);
        g1.SetAssignedWeapon(WeaponId.Saiga);
        g2.SetAssignedWeapon(WeaponId.AK74M);
        g1.SetTalkingPartner(g2);
        g2.SetTalkingPartner(g1);

        // 3-Zona: Shahar Osma Ko'prigi dushmanlari (kuchaytirilgan blokpost + suhbatlashuvchi juftlik):
        currentSpawnZone = 3;
        ArenaBotAgent k1 = SpawnGuard("KOPRIK_4", new Vector3(3.2f, 0.08f, 126f), 90f, new Vector3(2f, 0.08f, 126f), 7.0f, 36f, 125f, 35f, false, playerTr);
        ArenaBotAgent k2 = SpawnGuard("KOPRIK_5", new Vector3(5.3f, 0.08f, 126.4f), 270f, new Vector3(3f, 0.08f, 126f), 7.0f, 36f, 125f, 35f, false, playerTr);
        k1.SetAssignedWeapon(WeaponId.AK74M);
        k2.SetAssignedWeapon(WeaponId.M4DMR);
        k1.SetTalkingPartner(k2);
        k2.SetTalkingPartner(k1);

        SpawnGuard("KOPRIK_1", new Vector3(-5.2f, 0.08f, 138f), 180f, new Vector3(0f, 0.08f, 138f), 7.5f, 38f, 125f, 35f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("KOPRIK_2", new Vector3(5.2f, 0.08f, 152f), 180f, new Vector3(0f, 0.08f, 152f), 7.5f, 38f, 135f, 40f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        SpawnGuard("KOPRIK_3", new Vector3(-2.5f, 0.08f, 166f), 180f, new Vector3(0f, 0.08f, 166f), 7.5f, 38f, 130f, 35f, false, playerTr).SetAssignedWeapon(WeaponId.ACR);
        SpawnGuard("KOPRIK_6", new Vector3(3.5f, 0.08f, 168f), 180f, new Vector3(2f, 0.08f, 167f), 7.5f, 38f, 130f, 35f, false, playerTr).SetAssignedWeapon(WeaponId.Saiga);

        // 4-Zona: Kengaytirilgan Bosh Shtab Zali va Karantin Xonasi soqchilari:
        currentSpawnZone = 4;
        ArenaBotAgent s1 = SpawnGuard("SHTAB_ALFA", new Vector3(-7.4f, 0.08f, 192f), 90f, new Vector3(-6f, 0.08f, 192f), 8.5f, 36f, 130f, 35f, false, playerTr);
        ArenaBotAgent s2 = SpawnGuard("SHTAB_DELTA", new Vector3(-5.2f, 0.08f, 192.4f), 270f, new Vector3(-5f, 0.08f, 192f), 8.5f, 36f, 130f, 35f, false, playerTr);
        s1.SetAssignedWeapon(WeaponId.AK74M);
        s2.SetAssignedWeapon(WeaponId.ACR);
        s1.SetTalkingPartner(s2);
        s2.SetTalkingPartner(s1);

        SpawnGuard("SHTAB_BRAVO", new Vector3(6.5f, 0.08f, 204f), 180f, new Vector3(5f, 0.08f, 204f), 8.5f, 36f, 130f, 40f, false, playerTr).SetAssignedWeapon(WeaponId.M4DMR);
        SpawnGuard("SHTAB_SIGMA", new Vector3(-7.0f, 0.08f, 220f), 180f, new Vector3(-4f, 0.08f, 220f), 8.5f, 38f, 135f, 40f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("SHTAB_OMON", new Vector3(7.0f, 0.08f, 232f), 180f, new Vector3(4f, 0.08f, 232f), 8.0f, 36f, 145f, 45f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        SpawnGuard("SHTAB_TITAN", new Vector3(5.5f, 0.08f, 218f), 180f, new Vector3(4f, 0.08f, 218f), 8.0f, 36f, 140f, 40f, false, playerTr).SetAssignedWeapon(WeaponId.Saiga);
        SpawnGuard("SHTAB_GROM", new Vector3(-4.5f, 0.08f, 234f), 180f, new Vector3(-3f, 0.08f, 234f), 8.0f, 36f, 145f, 45f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        ArenaBotAgent q1 = SpawnGuard("KARANTIN_1", new Vector3(-26.0f, 0.08f, 211f), 0f, new Vector3(-25.5f, 0.08f, 212f), 3.5f, 22f, 125f, 35f, false, playerTr);
        ArenaBotAgent q2 = SpawnGuard("KARANTIN_2", new Vector3(-26.2f, 0.08f, 213.3f), 180f, new Vector3(-25.5f, 0.08f, 212f), 3.5f, 22f, 125f, 35f, false, playerTr);
        q1.SetAssignedWeapon(WeaponId.Saiga);
        q2.SetAssignedWeapon(WeaponId.AK74M);
        q1.SetTalkingPartner(q2);
        q2.SetTalkingPartner(q1);

        // 5-Zona: Tom Maydoni elita soqchilari va kuchaytirilgan Baza Komandiri KOMANDIR_VOLKOV:
        currentSpawnZone = 5;
        ArenaBotAgent r1 = SpawnGuard("SOQCHI_1", new Vector3(-8.4f, 0.08f, 272f), 90f, new Vector3(-6f, 0.08f, 272f), 8.5f, 40f, 135f, 40f, false, playerTr);
        ArenaBotAgent r2 = SpawnGuard("SOQCHI_2", new Vector3(-6.2f, 0.08f, 272.3f), 270f, new Vector3(-6f, 0.08f, 272f), 8.5f, 40f, 135f, 40f, false, playerTr);
        r1.SetAssignedWeapon(WeaponId.AK74M);
        r2.SetAssignedWeapon(WeaponId.M4DMR);
        r1.SetTalkingPartner(r2);
        r2.SetTalkingPartner(r1);

        SpawnGuard("SOQCHI_3", new Vector3(-12.5f, 0.08f, 286f), 180f, new Vector3(-9f, 0.08f, 286f), 8.5f, 40f, 145f, 45f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        SpawnGuard("SOQCHI_4", new Vector3(12.5f, 0.08f, 286f), 180f, new Vector3(9f, 0.08f, 286f), 8.5f, 42f, 135f, 40f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("VOLKOV_GUARD_L", new Vector3(-6.5f, 0.08f, 298f), 180f, new Vector3(-5f, 0.08f, 296f), 8.0f, 42f, 150f, 50f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        SpawnGuard("VOLKOV_GUARD_R", new Vector3(6.5f, 0.08f, 298f), 180f, new Vector3(5f, 0.08f, 296f), 8.0f, 42f, 145f, 45f, false, playerTr).SetAssignedWeapon(WeaponId.ACR);
        bossBot = SpawnGuard("KOMANDIR_VOLKOV", new Vector3(0f, 0.08f, 294f), 180f, new Vector3(0f, 0.08f, 294f), 10.0f, 48f, 420f, 160f, true, playerTr);
        bossBot.SetAssignedWeapon(WeaponId.AK74M);

        // Barcha 6 ta Shisha Bio-Kameralar ichidagi yashirin zombi/maxluqlar (faqat oyna singanda paydo bo'lib hujum qiladi):
        for (int i = 0; i < labChambers.Count; i++)
        {
            LabChamberEntry c = labChambers[i];
            Quaternion rot = Quaternion.Euler(0f, c.YawDeg, 0f);
            Vector3 breakoutDir = rot * Vector3.forward;
            Vector3 spawnPos = c.WorldPos + new Vector3(0f, 0.16f, 0f);
            LabMonsterAgent monster = SpawnLabMonster(
                c.Name,
                c.PrefabPath,
                spawnPos,
                c.YawDeg,
                breakoutDir,
                c.MaxHp,
                c.IsBookHead ? 1.28f : 1.18f,
                c.IsBookHead ? 2.45f : 2.30f,
                c.MeleeDmg,
                playerTr,
                c.AvatarPath,
                c.WalkState);
            if (c.Glass != null)
            {
                c.Glass.Initialize(monster, c.ChamberLight, c.Monitor, labGlassIntactMat, labGlassCrackedMat, labAlarmScreenMat, OnLabChamberBreached, c.Name, c.WiresObj);
            }
            if (c.IsAlphaBoss)
            {
                undergroundBossMonster = monster;
                undergroundBossGlass = c.Glass;
            }
        }

        // 6-ZONA: Yer Osti Bazasini qo'riqlovchi elita askarlar (suhbatlashuvchi juftliklar + og'ir qo'riqchilar):
        currentSpawnZone = 6;
        ArenaBotAgent b1 = SpawnGuard("BUNKER_ALFA", new Vector3(-6.2f, -9.92f, 384f), 90f, new Vector3(-5f, -9.92f, 384f), 9.5f, 38f, 145f, 45f, false, playerTr);
        ArenaBotAgent b2 = SpawnGuard("BUNKER_DELTA", new Vector3(-4.0f, -9.92f, 384.4f), 270f, new Vector3(-5f, -9.92f, 384f), 9.5f, 38f, 145f, 45f, false, playerTr);
        b1.SetAssignedWeapon(WeaponId.AK74M);
        b2.SetAssignedWeapon(WeaponId.ACR);
        b1.SetTalkingPartner(b2);
        b2.SetTalkingPartner(b1);

        ArenaBotAgent b3 = SpawnGuard("BUNKER_OMEGA", new Vector3(5.2f, -9.92f, 412f), 90f, new Vector3(6f, -9.92f, 412f), 9.5f, 38f, 155f, 50f, false, playerTr);
        ArenaBotAgent b4 = SpawnGuard("BUNKER_KOBRA", new Vector3(7.4f, -9.92f, 412.4f), 270f, new Vector3(6f, -9.92f, 412f), 9.5f, 38f, 150f, 45f, false, playerTr);
        b3.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        b4.SetAssignedWeapon(WeaponId.Saiga);
        b3.SetTalkingPartner(b4);
        b4.SetTalkingPartner(b3);

        SpawnGuard("BUNKER_BRAVO", new Vector3(6.0f, -9.92f, 428f), 180f, new Vector3(4f, -9.92f, 428f), 9.5f, 38f, 145f, 45f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        SpawnGuard("BUNKER_SIGMA", new Vector3(-8.5f, -9.92f, 444f), 180f, new Vector3(-6f, -9.92f, 444f), 9.5f, 38f, 155f, 50f, false, playerTr).ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);

        // Uchar Jangovar Dronlar (ko'paytirilgan va kuchaytirilgan):
        if (z2RootObj != null)
        {
            SpawnCombatDrone(z2RootObj.transform, new Vector3(-5f, 3.8f, 88f), playerTr, 115f);
            SpawnCombatDrone(z2RootObj.transform, new Vector3( 5f, 3.9f, 102f), playerTr, 115f);
        }
        if (z3RootObj != null)
        {
            SpawnCombatDrone(z3RootObj.transform, new Vector3(-5.5f, 4.6f, 138f), playerTr, 130f);
            SpawnCombatDrone(z3RootObj.transform, new Vector3( 5.5f, 4.6f, 156f), playerTr, 130f);
        }
        if (z4RootObj != null)
        {
            SpawnCombatDrone(z4RootObj.transform, new Vector3(-6f, 4.2f, 204f), playerTr, 130f);
            SpawnCombatDrone(z4RootObj.transform, new Vector3( 8f, 4.2f, 228f), playerTr, 135f);
        }
        if (z5RootObj != null)
        {
            SpawnCombatDrone(z5RootObj.transform, new Vector3(-8f, 4.3f, 270f), playerTr, 140f);
            SpawnCombatDrone(z5RootObj.transform, new Vector3( 8f, 4.3f, 288f), playerTr, 140f);
            SpawnCombatDrone(z5RootObj.transform, new Vector3( 0f, 4.8f, 304f), playerTr, 145f);
        }
        if (z6RootObj != null)
        {
            SpawnCombatDrone(z6RootObj.transform, new Vector3(-8f, -5.5f, 386f), playerTr, 145f);
            SpawnCombatDrone(z6RootObj.transform, new Vector3( 8f, -5.5f, 414f), playerTr, 150f);
            SpawnCombatDrone(z6RootObj.transform, new Vector3( 0f, -5.4f, 442f), playerTr, 155f);
            SpawnCombatDrone(z6RootObj.transform, new Vector3(-7f, -5.5f, 456f), playerTr, 155f);

            // 6-Zona Yer Osti Bio-Lab uchun real 3D o'zga sayyoralik tuxum-uyalari (alien-egg-pod):
            GameObject eggPod = RealisticPropHelper.LoadFirstAvailable("Monsters/Creatures/alien-egg-pod");
            if (eggPod != null)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(z6RootObj.transform, "Z6_BioEggPod_L1", eggPod, 1.85f, new Vector3(-11.5f, -10f, 396f), 25f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedByMaxDim(z6RootObj.transform, "Z6_BioEggPod_R1", eggPod, 1.95f, new Vector3( 11.5f, -10f, 418f), -45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedByMaxDim(z6RootObj.transform, "Z6_BioEggPod_L2", eggPod, 2.05f, new Vector3(-10.5f, -10f, 448f), 80f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedByMaxDim(z6RootObj.transform, "Z6_BioEggPod_R2", eggPod, 2.05f, new Vector3( 10.5f, -10f, 448f), -80f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
        }

        // 100% HAQIQIY SUYAK-ANIMATSIYALI MAXSUS MUTANTLAR (2-6 zonalarda — statik o'yinchoq modellarsiz!):
        SpawnMissionMutant("Z2_YUGURUVCHI_MUTANT", LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3(-13.5f, 0.08f, 94f), 145f, playerTr, 185f);
        SpawnMissionMutant("Z2_BIO_PORTLOVCHI", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(-28f, 0.08f, 89f), 90f, playerTr, 210f);

        SpawnMissionMutant("Z3_KISLOTA_MUTANT_1", LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(-4.5f, 0.08f, 146f), 180f, playerTr, 230f);
        SpawnMissionMutant("Z3_YUGURUVCHI_MUTANT", LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3(4.5f, 0.08f, 160f), 180f, playerTr, 200f);

        SpawnMissionMutant("Z4_KISLOTA_MUTANT", LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(-9.5f, 0.08f, 214f), 170f, playerTr, 245f);
        SpawnMissionMutant("Z4_BIO_PORTLOVCHI", LabMonsterAgent.MutantVariant.BioExploder, new Vector3(9.5f, 0.08f, 224f), 190f, playerTr, 220f);

        // Katta gigant Titan zombilari olib tashlandi — normal bo'yli kuchli kislota va yuguruvchi mutantlar qoldi:
        SpawnMissionMutant("Z5_ELITA_YUGURUVCHI", LabMonsterAgent.MutantVariant.StalkerSprinter, new Vector3(0f, 0.08f, 282f), 180f, playerTr, 240f);
        SpawnMissionMutant("Z6_KISLOTA_ELITA", LabMonsterAgent.MutantVariant.AcidSpitter, new Vector3(7.5f, -9.92f, 404f), 180f, playerTr, 260f);
    }

    private void SpawnMissionMutant(string label, LabMonsterAgent.MutantVariant variant, Vector3 pos, float yaw, Transform target, float hp)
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
        GameObject go = new GameObject("MetroMutant_" + label);
        LabMonsterAgent agent = go.AddComponent<LabMonsterAgent>();
        agent.AggroRange = 38f;
        agent.Initialize(label, prefabPath, pos, yaw, Vector3.forward, hp, 3.6f, 22f, target, avatarPath, "Z_Walk_InPlace", 1.35f, 2.55f);
        agent.ConfigureMutantVariant(variant);
        agent.StartRoamActive();
        missionMonsters.Add(agent);
    }

    private void SpawnCombatDrone(Transform parent, Vector3 pos, Transform target, float hp)
    {
        GameObject droneGo = new GameObject("CombatDrone");
        droneGo.transform.SetParent(parent, false);
        FlyingCombatDrone drone = droneGo.AddComponent<FlyingCombatDrone>();
        drone.Initialize(pos, target, hp);
        missionDrones.Add(drone);
    }

    private bool AreAllBunkerTurretsDestroyed()
    {
        for (int i = 0; i < bunkerTurrets.Count; i++)
        {
            if (bunkerTurrets[i] != null && !bunkerTurrets[i].IsDestroyed) return false;
        }
        return true;
    }

    private bool AreAllUndergroundReactorsDestroyed()
    {
        for (int i = 0; i < undergroundReactors.Count; i++)
        {
            if (undergroundReactors[i] != null && !undergroundReactors[i].IsDestroyed) return false;
        }
        return true;
    }

    private OpenCityDestructibleTarget GetNextAliveUndergroundReactor()
    {
        for (int i = 0; i < undergroundReactors.Count; i++)
        {
            if (undergroundReactors[i] != null && !undergroundReactors[i].IsDestroyed) return undergroundReactors[i];
        }
        return null;
    }

    private AutomatedSentryTurret GetNextAliveBunkerTurret()
    {
        for (int i = 0; i < bunkerTurrets.Count; i++)
        {
            if (bunkerTurrets[i] != null && !bunkerTurrets[i].IsDestroyed) return bunkerTurrets[i];
        }
        return null;
    }

    private void SpawnUndergroundBioReactor(Transform parent, string objName, Vector3 pos)
    {
        GameObject holder = new GameObject(objName);
        holder.transform.SetParent(parent, false);
        holder.transform.position = pos;
        dynamicSubtrees.Add(holder.transform);

        GameObject reactorPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/sci-fi-reactor-core",
            "MetroProps/sci-fi-cryo-pod",
            "CityProps/Mint/industrial-gas-cylinder");
        if (reactorPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                holder.transform, objName + "_Model", reactorPrefab, 2.5f,
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "ReactorCore";
        core.transform.SetParent(holder.transform, false);
        core.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        core.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
        Renderer coreR = core.GetComponent<Renderer>();
        coreR.sharedMaterial = orangeMat != null ? orangeMat : laserRedMat;

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "ReactorBeam";
        beam.transform.SetParent(holder.transform, false);
        beam.transform.localPosition = new Vector3(0f, 3.8f, 0f);
        beam.transform.localScale = new Vector3(0.16f, 2.2f, 0.16f);
        Destroy(beam.GetComponent<Collider>());
        beam.GetComponent<Renderer>().sharedMaterial = orangeMat != null ? orangeMat : laserRedMat;

        OpenCityDestructibleTarget target = holder.AddComponent<OpenCityDestructibleTarget>();
        target.InitializeTarget(220f, coreR, null, beam);
        undergroundReactors.Add(target);
    }

    private void AddBioLabChamber(
        Transform parent,
        string chamberObjName,
        string monsterLabel,
        Vector3 worldPos,
        float yawDeg,
        bool isBookHead,
        string prefabPath,
        string avatarPath,
        string walkState,
        float maxHp,
        float meleeDmg,
        bool withPointLight = true,
        bool isAlphaBoss = false)
    {
        BuildBioLabChamber(parent, chamberObjName, worldPos, yawDeg, withPointLight, out BreakableLabGlass glass, out Light chLight, out Renderer mon, out GameObject wiresObj);
        labChambers.Add(new LabChamberEntry
        {
            Name = monsterLabel,
            WorldPos = worldPos,
            YawDeg = yawDeg,
            IsBookHead = isBookHead,
            PrefabPath = prefabPath,
            AvatarPath = avatarPath,
            WalkState = walkState,
            MaxHp = maxHp,
            MeleeDmg = meleeDmg,
            Glass = glass,
            ChamberLight = chLight,
            Monitor = mon,
            WiresObj = wiresObj,
            IsAlphaBoss = isAlphaBoss
        });
    }

    private LabMonsterAgent SpawnLabMonster(
        string monsterName,
        string prefabPath,
        Vector3 pos,
        float yaw,
        Vector3 breakoutDir,
        float maxHp,
        float walkSpeedVal,
        float runSpeedVal,
        float meleeDmg,
        Transform playerTr,
        string avatarResourcePath,
        string walkAnimState)
    {
        GameObject obj = new GameObject(monsterName);
        LabMonsterAgent agent = obj.AddComponent<LabMonsterAgent>();
        agent.Initialize(
            monsterName,
            prefabPath,
            pos,
            yaw,
            breakoutDir,
            maxHp,
            walkSpeedVal,
            meleeDmg,
            playerTr,
            avatarResourcePath,
            walkAnimState,
            walkSpeedVal,
            runSpeedVal);
        missionMonsters.Add(agent);
        return agent;
    }

    private void OnLabChamberBreached(string label)
    {
        ShowRadioToast("DIQQAT! " + label + " KAPSULADAN CHIQDI! Zudlik bilan yo'q qiling!", 4.5f);
    }

    private void BuildBioLabChamber(
        Transform parent,
        string name,
        Vector3 worldPos,
        float yawDeg,
        bool createPointLight,
        out BreakableLabGlass glassComp,
        out Light chamberLight,
        out Renderer monitorRenderer,
        out GameObject wiresRoot)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = worldPos;
        root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        Transform tr = root.transform;

        // Taglik podium va yuqori po'lat ramka:
        CreateBox("ChamberBase", tr, new Vector3(0f, 0.08f, 0f), new Vector3(4.2f, 0.16f, 3.5f), darkSteelMat, true);
        CreateBox("ChamberHeader", tr, new Vector3(0f, 3.16f, 0f), new Vector3(4.3f, 0.32f, 3.6f), darkSteelMat, true);
        CreateBox("ChamberBackSteel", tr, new Vector3(0f, 1.58f, -1.62f), new Vector3(4.0f, 3.0f, 0.24f), darkSteelMat, false);
        CreateBox("ChamberSideWall_L", tr, new Vector3(-2.02f, 1.58f, 0f), new Vector3(0.24f, 3.0f, 3.4f), darkSteelMat, true);
        CreateBox("ChamberSideWall_R", tr, new Vector3(2.02f, 1.58f, 0f), new Vector3(0.24f, 3.0f, 3.4f), darkSteelMat, true);

        // Bio-suyuqlik cryo silindrlari va laboratoriya uskunalari:
        GameObject cryoPodPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/sci-fi-cryo-pod",
            "MetroProps/medical-oxygen-cylinder");
        for (int s = -1; s <= 1; s += 2)
        {
            float cx = s * 1.42f;
            if (cryoPodPrefab != null)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(
                    tr, "BioCryoPod_" + (s < 0 ? "L" : "R"), cryoPodPrefab, 2.25f,
                    new Vector3(cx, 0.16f, -1.05f), s < 0 ? 18f : -18f,
                    worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            }
            else
            {
                GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.name = "BioCryoTank_" + (s < 0 ? "L" : "R");
                cyl.transform.SetParent(tr, false);
                cyl.transform.localPosition = new Vector3(cx, 1.38f, -1.05f);
                cyl.transform.localScale = new Vector3(0.36f, 1.15f, 0.36f);
                Collider cc = cyl.GetComponent<Collider>();
                if (cc != null) Destroy(cc);
                Renderer cr = cyl.GetComponent<Renderer>();
                if (cr != null)
                {
                    if (bioFluidMat != null) cr.sharedMaterial = bioFluidMat;
                    cr.shadowCastingMode = ShadowCastingMode.Off;
                }

                CreateBox("BioTankCapTop_" + s, tr, new Vector3(cx, 2.58f, -1.05f), new Vector3(0.44f, 0.14f, 0.44f), darkSteelMat, false, Quaternion.identity, false);
                CreateBox("BioTankCapBot_" + s, tr, new Vector3(cx, 0.22f, -1.05f), new Vector3(0.44f, 0.14f, 0.44f), darkSteelMat, false, Quaternion.identity, false);
            }
            CreateBox("BioFeedPipe_" + s, tr, new Vector3(cx * 0.55f, 2.74f, -0.60f), new Vector3(Mathf.Abs(cx) + 0.2f, 0.10f, 0.10f), ductMat, false, Quaternion.identity, false);
        }

        // Xunuk qora chiziqlar (BioWires) olib tashlandi — shisha kapsula ichidagi maxluq toza ko'rinadi:
        wiresRoot = null;

        // Yuqoridan maxluqni yoritib turuvchi bio-laboratoriya chirog'i:
        CreateBox("ChamberLightBar", tr, new Vector3(0f, 2.94f, 0.15f), new Vector3(2.4f, 0.08f, 0.38f), bioFluidMat, false, Quaternion.identity, false);
        chamberLight = createPointLight
            ? CreatePointLight(name + "_BioLight", tr, new Vector3(0f, 2.65f, 0.15f), new Color(0.28f, 0.94f, 0.86f), 9.5f, 11f)
            : null;

        // Tashqi monitoring pulti va holat ekrani (buzilganda qizilga o'zgaradi):
        GameObject medConsolePrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/hospital-patient-monitor",
            "MetroProps/sci-fi-control-panel");
        if (medConsolePrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                tr, "ChamberConsoleModel", medConsolePrefab, 1.35f,
                new Vector3(2.48f, 0f, 1.48f), 0f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        else
        {
            CreateBox("ChamberConsoleStand", tr, new Vector3(2.48f, 0.62f, 1.48f), new Vector3(0.56f, 1.24f, 0.48f), darkSteelMat, true);
        }
        GameObject labCartPrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/medical-crash-cart",
            "MetroProps/biosafety-cabinet");
        if (labCartPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                tr, "ChamberMedCart", labCartPrefab, 1.45f,
                new Vector3(-2.58f, 0f, 1.35f), 22f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject labScopePrefab = RealisticPropHelper.LoadFirstAvailable(
            "MetroProps/laboratory-microscope",
            "MetroProps/benchtop-lab-centrifuge");
        if (labScopePrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                tr, "ChamberLabInstrument", labScopePrefab, 0.48f,
                new Vector3(-2.45f, 0.94f, 1.35f), -18f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        GameObject monObj = CreateBox("ChamberMonitorScreen", tr, new Vector3(2.48f, 1.44f, 1.56f), new Vector3(0.38f, 0.16f, 0.06f), terminalDoneMat, false, Quaternion.identity, false);
        dynamicSubtrees.Add(monObj.transform);
        monitorRenderer = monObj.GetComponent<Renderer>();

        // Oldingi sindiriladigan laboratoriya oynasi:
        GameObject glassObj = CreateBox(name + "_GlassPanel", tr, new Vector3(0f, 1.58f, 1.66f), new Vector3(3.84f, 2.86f, 0.08f), labGlassIntactMat, true, Quaternion.identity, false);
        dynamicSubtrees.Add(glassObj.transform);
        glassComp = glassObj.AddComponent<BreakableLabGlass>();
    }

    private ArenaBotAgent SpawnGuard(
        string botName,
        Vector3 pos,
        float yaw,
        Vector3 guardCenter,
        float guardRadius,
        float aggroDist,
        float hp,
        float shield,
        bool isBoss,
        Transform playerTr)
    {
        GameObject obj = new GameObject(botName);
        ArenaBotAgent bot = obj.AddComponent<ArenaBotAgent>();
        bot.Initialize(botName, pos, yaw, playerTr);
        bot.ConfigureCampaignBot(guardCenter, guardRadius, aggroDist, hp, shield, isBoss);
        missionBots.Add(bot);
        missionBotZones.Add(currentSpawnZone);
        if (matchManager != null) matchManager.Bots.Add(bot);
        return bot;
    }

    private void CreateTacticalDoor(Transform parent, string name, Vector3 pos, Quaternion rot, float width, float height)
    {
        GameObject doorRoot = new GameObject(name);
        doorRoot.transform.SetParent(parent, false);
        doorRoot.transform.localPosition = pos;
        doorRoot.transform.localRotation = rot;

        float halfW = width * 0.5f;
        float leafW = halfW - 0.02f;

        CreateBox("DoorTopTrack", doorRoot.transform, new Vector3(0f, height + 0.04f, 0f), new Vector3(width + 0.24f, 0.12f, 0.26f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("DoorJambL", doorRoot.transform, new Vector3(-halfW - 0.04f, height * 0.5f, 0f), new Vector3(0.08f, height, 0.24f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox("DoorJambR", doorRoot.transform, new Vector3(halfW + 0.04f, height * 0.5f, 0f), new Vector3(0.08f, height, 0.24f), darkSteelMat, false, Quaternion.identity, false);

        GameObject leafPrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/PH/rollershutter_door/rollershutter_door_1k",
            "MetroProps/sci-fi-sliding-door");

        GameObject leftPivot = BuildMetroDoorLeaf(doorRoot.transform, "DoorLeaf_L", new Vector3(-halfW * 0.5f, 0f, 0f), leafW, height, leafW * 0.5f - 0.22f, leafPrefab, out Renderer ledLeft);
        GameObject rightPivot = BuildMetroDoorLeaf(doorRoot.transform, "DoorLeaf_R", new Vector3(halfW * 0.5f, 0f, 0f), leafW, height, -leafW * 0.5f + 0.22f, leafPrefab, out Renderer ledRight);

        TacticalDoor door = doorRoot.AddComponent<TacticalDoor>();
        door.ConfigureSlidingDoor(leftPivot.transform, rightPivot.transform, halfW - 0.06f, ledLeft, ledRight);
    }

    private GameObject BuildMetroDoorLeaf(
        Transform doorRoot,
        string leafName,
        Vector3 pivotLocalPos,
        float leafWidth,
        float doorHeight,
        float ledLocalX,
        GameObject leafPrefab,
        out Renderer ledRenderer)
    {
        GameObject pivot = new GameObject(leafName);
        pivot.transform.SetParent(doorRoot, false);
        pivot.transform.localPosition = pivotLocalPos;
        dynamicSubtrees.Add(pivot.transform);

        if (leafPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                pivot.transform, "DoorModel", leafPrefab,
                new Vector3(leafWidth, doorHeight - 0.04f, 0.16f),
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, uniformScale: false,
                alignLongestHorizontalToZ: false, addBoxCollider: false);
            BoxCollider bc = pivot.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, doorHeight * 0.5f, 0f);
            bc.size = new Vector3(leafWidth, doorHeight - 0.04f, 0.16f);
        }
        else
        {
            CreateBox("DoorSlab", pivot.transform, new Vector3(0f, doorHeight * 0.5f, 0f), new Vector3(leafWidth, doorHeight - 0.04f, 0.14f), propObsidianMat, true);
            CreateBox("DoorRail", pivot.transform, new Vector3(0f, doorHeight * 0.48f, 0f), new Vector3(leafWidth + 0.02f, 0.08f, 0.17f), cyanMat, false, Quaternion.identity, false);
            CreateBox("DoorSeal", pivot.transform, new Vector3((leafName.EndsWith("_L") ? 1f : -1f) * (leafWidth * 0.5f - 0.03f), doorHeight * 0.5f, 0f), new Vector3(0.06f, doorHeight - 0.04f, 0.16f), darkSteelMat, false, Quaternion.identity, false);
        }

        string ledName = leafName.EndsWith("_L") ? "DoorStatusLED_L" : "DoorStatusLED_R";
        GameObject ledObj = CreateBox(ledName, pivot.transform, new Vector3(ledLocalX, 1.45f, 0f), new Vector3(0.22f, 0.08f, 0.19f), orangeMat, false, Quaternion.identity, false);
        ledRenderer = ledObj.GetComponent<Renderer>();
        return pivot;
    }

    private void CreateNeonCoverBox(Transform parent, string name, Vector3 pos, Vector3 size, Material trimMat)
    {
        float groundY = pos.y - size.y * 0.5f;
        GameObject coverPrefab = null;
        if (!string.IsNullOrEmpty(name) && name.StartsWith("Z3_"))
        {
            coverPrefab = RealisticPropHelper.LoadFirstAvailable(
                "CityProps/Mint/concrete-jersey-barrier",
                "CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k");
        }
        else if (size.x >= 4.5f)
        {
            coverPrefab = RealisticPropHelper.LoadFirstAvailable(
                "CityProps/Mint/shipping-container",
                "MetroProps/sandbag-wall-barricade",
                "MetroProps/sci-fi-cargo-crate");
        }
        else if (!string.IsNullOrEmpty(name) && (name.Contains("Cover1") || name.Contains("Cover_L") || name.Contains("Cover_1")))
        {
            coverPrefab = RealisticPropHelper.LoadFirstAvailable(
                "MetroProps/sandbag-wall-barricade",
                "MetroProps/sci-fi-supply-crate",
                "MetroProps/sci-fi-cargo-crate");
        }
        else
        {
            coverPrefab = RealisticPropHelper.LoadFirstAvailable(
                "MetroProps/sci-fi-supply-crate",
                "MetroProps/sci-fi-cargo-crate",
                "CityProps/PH/old_military_crate/old_military_crate_1k",
                "CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        }

        if (coverPrefab != null)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(pos.x, groundY, pos.z);

            // Har bir real 3D quti / qum qopi / to'siq o'zining ANIQ modeliga mos zich kolider oladi
            // (oldindek tepasida 70 sm ko'rinmas devor qolib o'qni to'smaydi!):
            if (size.x >= 3.2f && !name.StartsWith("Z3_") && size.x < 4.5f)
            {
                float halfOffset = size.x * 0.24f;
                GameObject altPrefab = RealisticPropHelper.LoadFirstAvailable(
                    "CityProps/PH/old_military_crate/old_military_crate_1k",
                    "CityProps/PH/wooden_military_crate/wooden_military_crate_1k") ?? coverPrefab;
                RealisticPropHelper.SpawnFittedHorizontal(
                    holder.transform, name + "_CrateL", coverPrefab,
                    new Vector3(size.x * 0.48f, size.y, size.z),
                    new Vector3(-halfOffset, 0f, 0f), 0f,
                    worldSpace: false, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedHorizontal(
                    holder.transform, name + "_CrateR", altPrefab,
                    new Vector3(size.x * 0.48f, size.y, size.z),
                    new Vector3(halfOffset, 0f, 0f), 180f,
                    worldSpace: false, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
            else if (name.StartsWith("Z3_") && size.x >= 3.0f)
            {
                RealisticPropHelper.SpawnFittedHorizontal(
                    holder.transform, name + "_BarL", coverPrefab,
                    new Vector3(size.x * 0.50f, size.y, size.z),
                    new Vector3(-size.x * 0.24f, 0f, 0f), 90f,
                    worldSpace: false, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: true, addBoxCollider: true);
                GameObject barAlt = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/striped-road-barricade") ?? coverPrefab;
                RealisticPropHelper.SpawnFittedHorizontal(
                    holder.transform, name + "_BarR", barAlt,
                    new Vector3(size.x * 0.48f, size.y, size.z),
                    new Vector3(size.x * 0.24f, 0f, 0f), 90f,
                    worldSpace: false, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: true, addBoxCollider: true);
            }
            else
            {
                RealisticPropHelper.SpawnFittedHorizontal(
                    holder.transform, name + "_Model", coverPrefab,
                    size, Vector3.zero, 0f,
                    worldSpace: false, groundBottom: true, uniformScale: true,
                    alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
            return;
        }

        CreateBox(name, parent, pos, size, coverMat, true);

        float baseY = pos.y - size.y * 0.5f + 0.07f;
        float capY = pos.y + size.y * 0.5f - 0.03f;
        CreateBox(name + "_BasePlinth", parent, new Vector3(pos.x, baseY, pos.z), new Vector3(size.x + 0.10f, 0.14f, size.z + 0.10f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox(name + "_TopCap", parent, new Vector3(pos.x, capY, pos.z), new Vector3(size.x + 0.08f, 0.10f, size.z + 0.08f), darkSteelMat, false, Quaternion.identity, false);

        float ribX = size.x * 0.32f;
        float ribH = Mathf.Max(0.4f, size.y - 0.24f);
        CreateBox(name + "_RibLN", parent, new Vector3(pos.x - ribX, pos.y, pos.z + size.z * 0.5f + 0.025f), new Vector3(0.12f, ribH, 0.05f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox(name + "_RibRN", parent, new Vector3(pos.x + ribX, pos.y, pos.z + size.z * 0.5f + 0.025f), new Vector3(0.12f, ribH, 0.05f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox(name + "_RibLS", parent, new Vector3(pos.x - ribX, pos.y, pos.z - size.z * 0.5f - 0.025f), new Vector3(0.12f, ribH, 0.05f), darkSteelMat, false, Quaternion.identity, false);
        CreateBox(name + "_RibRS", parent, new Vector3(pos.x + ribX, pos.y, pos.z - size.z * 0.5f - 0.025f), new Vector3(0.12f, ribH, 0.05f), darkSteelMat, false, Quaternion.identity, false);

        float trimY = capY - 0.09f;
        CreateBox(name + "_N", parent, new Vector3(pos.x, trimY, pos.z + size.z * 0.5f + 0.02f), new Vector3(size.x + 0.04f, 0.05f, 0.04f), trimMat, false, Quaternion.identity, false);
        CreateBox(name + "_S", parent, new Vector3(pos.x, trimY, pos.z - size.z * 0.5f - 0.02f), new Vector3(size.x + 0.04f, 0.05f, 0.04f), trimMat, false, Quaternion.identity, false);
    }

    private void CreateRecessedCeilingFixture(Transform parent, string name, Vector3 pos, Vector3 panelSize)
    {
        CreateBox(name + "_Frame", parent, new Vector3(pos.x, pos.y + 0.03f, pos.z),
            new Vector3(panelSize.x + 0.24f, panelSize.y + 0.06f, panelSize.z + 0.24f), darkSteelMat, false, Quaternion.identity, false);
        float tubeOffset = Mathf.Min(panelSize.z, panelSize.x) * 0.24f;
        if (panelSize.z >= panelSize.x)
        {
            CreateBox(name + "_TubeA", parent, pos + new Vector3(-tubeOffset, -0.02f, 0f), new Vector3(0.16f, panelSize.y * 0.7f, panelSize.z * 0.94f), whiteCyanMat, false, Quaternion.identity, false);
            CreateBox(name + "_TubeB", parent, pos + new Vector3(tubeOffset, -0.02f, 0f), new Vector3(0.16f, panelSize.y * 0.7f, panelSize.z * 0.94f), whiteCyanMat, false, Quaternion.identity, false);
        }
        else
        {
            CreateBox(name + "_TubeA", parent, pos + new Vector3(0f, -0.02f, -tubeOffset), new Vector3(panelSize.x * 0.94f, panelSize.y * 0.7f, 0.16f), whiteCyanMat, false, Quaternion.identity, false);
            CreateBox(name + "_TubeB", parent, pos + new Vector3(0f, -0.02f, tubeOffset), new Vector3(panelSize.x * 0.94f, panelSize.y * 0.7f, 0.16f), whiteCyanMat, false, Quaternion.identity, false);
        }
    }

    private void BuildArmoredConvoyVehicle(Transform parent, string name, Vector3 pos, float yawDeg)
    {
        GameObject vehiclePrefab = null;
        if (!string.IsNullOrEmpty(name) && name.IndexOf("Command", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            vehiclePrefab = RealisticPropHelper.LoadFirstAvailable(
                "Vehicles/CityCars/swat-armored-truck",
                "Vehicles/CityCars/armored-personnel-carrier",
                "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        }
        else if (!string.IsNullOrEmpty(name) && name.IndexOf("Bunker", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            vehiclePrefab = RealisticPropHelper.LoadFirstAvailable(
                "Vehicles/ExtraCars/ural-4320_soviet-army_truck",
                "Vehicles/CityCars/army-cargo-truck",
                "Vehicles/CityCars/armored-personnel-carrier");
        }
        else
        {
            vehiclePrefab = RealisticPropHelper.LoadFirstAvailable(
                "Vehicles/CityCars/armored-personnel-carrier",
                "Vehicles/CityCars/army-cargo-truck",
                "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        }

        if (vehiclePrefab != null)
        {
            float convoyLen = Mathf.Min(7.8f, RealisticPropHelper.GetRealisticVehicleLength(vehiclePrefab, 7.6f));
            RealisticPropHelper.SpawnFittedVehicleByLength(
                parent, name, vehiclePrefab, convoyLen,
                pos, yawDeg,
                worldSpace: false, addBoxCollider: true, maxColliderHeight: 3.1f);
            return;
        }

        GameObject truck = new GameObject(name);
        truck.transform.SetParent(parent, false);
        truck.transform.localPosition = pos;
        truck.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        Transform tr = truck.transform;

        // Zirhli korpus va yuk bo'limi (fallback):
        CreateBox("Chassis", tr, new Vector3(0f, 0.72f, 0f), new Vector3(2.35f, 0.38f, 5.4f), darkSteelMat, true);
        CreateBox("CabBody", tr, new Vector3(0f, 1.55f, 1.45f), new Vector3(2.26f, 1.35f, 1.95f), ammoCrateMat, true);
        CreateBox("Hood", tr, new Vector3(0f, 1.25f, 2.55f), new Vector3(2.15f, 0.78f, 0.85f), ammoCrateMat, true);
        CreateBox("Windshield", tr, new Vector3(0f, 1.78f, 2.43f), new Vector3(1.92f, 0.56f, 0.08f), glassScreenMat, false, Quaternion.Euler(-14f, 0f, 0f), false);
        CreateBox("CargoBed", tr, new Vector3(0f, 1.48f, -1.25f), new Vector3(2.32f, 1.24f, 3.1f), coverMat, true);
        CreateBox("SideStripeL", tr, new Vector3(-1.17f, 1.45f, -1.25f), new Vector3(0.05f, 0.14f, 2.9f), orangeMat, false, Quaternion.identity, false);
        CreateBox("SideStripeR", tr, new Vector3(1.17f, 1.45f, -1.25f), new Vector3(0.05f, 0.14f, 2.9f), orangeMat, false, Quaternion.identity, false);
        CreateBox("HeadlightL", tr, new Vector3(-0.78f, 1.12f, 2.99f), new Vector3(0.32f, 0.16f, 0.06f), whiteCyanMat, false, Quaternion.identity, false);
        CreateBox("HeadlightR", tr, new Vector3(0.78f, 1.12f, 2.99f), new Vector3(0.32f, 0.16f, 0.06f), whiteCyanMat, false, Quaternion.identity, false);

        // 6 ta harbiy g'ildirak:
        float[] wheelZ = { 2.05f, -0.55f, -2.05f };
        for (int i = 0; i < wheelZ.Length; i++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = $"Wheel_{i}_{side}";
                w.transform.SetParent(tr, false);
                w.transform.localPosition = new Vector3(side * 1.18f, 0.48f, wheelZ[i]);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                w.transform.localScale = new Vector3(0.96f, 0.22f, 0.96f);
                Collider wc = w.GetComponent<Collider>();
                if (wc != null) Destroy(wc);
                Renderer wr = w.GetComponent<Renderer>();
                if (wr != null) wr.sharedMaterial = darkSteelMat;
            }
        }
    }

    private void BuildFlamingOilDrum(Transform parent, string name, Vector3 pos)
    {
        GameObject drumRoot = new GameObject(name);
        drumRoot.transform.SetParent(parent, false);
        drumRoot.transform.localPosition = pos;
        Transform tr = drumRoot.transform;

        GameObject drumPrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/PH/Barrel_02/Barrel_02_1k",
            "CityProps/Mint/red-oil-drum",
            "CityProps/PH/Barrel_01/Barrel_01_1k");
        if (drumPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                tr, "OilDrumModel", drumPrefab, 1.14f, Vector3.zero, 25f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        else
        {
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "OilDrumBody";
            cyl.transform.SetParent(tr, false);
            cyl.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            cyl.transform.localScale = new Vector3(0.74f, 0.56f, 0.74f);
            Renderer cr = cyl.GetComponent<Renderer>();
            if (cr != null) cr.sharedMaterial = darkSteelMat;
        }

        CreateBox("EmberGlow", tr, new Vector3(0f, 1.15f, 0f), new Vector3(0.46f, 0.09f, 0.46f), laserRedMat, false, Quaternion.identity, false);
        CreatePointLight(name + "_FireLight", tr, new Vector3(0f, 1.55f, 0f), new Color(1.0f, 0.46f, 0.14f), 9.5f, 6.5f);
    }

    private static void CreateWireSegment(Transform parent, Vector3 startPos, Vector3 endPos, float radius, Material cableMat, Material nodeMat)
    {
        Vector3 delta = endPos - startPos;
        float len = delta.magnitude;
        if (len < 0.02f) return;

        GameObject cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cable.name = "BioWireCable";
        cable.transform.SetParent(parent, false);
        cable.transform.localPosition = (startPos + endPos) * 0.5f;
        cable.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta / len);
        cable.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        Collider cc = cable.GetComponent<Collider>();
        if (cc != null) Destroy(cc);
        Renderer cr = cable.GetComponent<Renderer>();
        if (cr != null)
        {
            if (cableMat != null) cr.sharedMaterial = cableMat;
            cr.shadowCastingMode = ShadowCastingMode.Off;
        }

        GameObject plug = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        plug.name = "BioWirePlug";
        plug.transform.SetParent(parent, false);
        plug.transform.localPosition = endPos;
        plug.transform.localScale = Vector3.one * (radius * 3.2f);
        Collider pc = plug.GetComponent<Collider>();
        if (pc != null) Destroy(pc);
        Renderer pr = plug.GetComponent<Renderer>();
        if (pr != null)
        {
            if (nodeMat != null) pr.sharedMaterial = nodeMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void CreateAmmoCrate(Transform parent, string name, Vector3 pos, float yawDeg, int rifleRounds, int shotgunShells)
    {
        GameObject crateObj = new GameObject(name);
        crateObj.transform.SetParent(parent, false);
        crateObj.transform.localPosition = pos;
        crateObj.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        Transform tr = crateObj.transform;

        GameObject cratePrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/PH/wooden_military_crate/wooden_military_crate_1k",
            "CityProps/PH/old_military_crate/old_military_crate_1k");
        GameObject ammoPackPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/ammo_box/ammo_box_1k");

        GameObject ammoTop;
        if (cratePrefab != null)
        {
            GameObject realBase = RealisticPropHelper.SpawnFittedHorizontal(
                tr, "CrateRealBase", cratePrefab,
                new Vector3(0.95f, 0.52f, 0.62f),
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: false, addBoxCollider: true);

            float topY = 0.48f;
            if (realBase != null && TronEnvironmentBuilder.TryComputeExactBounds(realBase, out Bounds cb))
            {
                topY = Mathf.Clamp(cb.max.y - tr.position.y, 0.25f, 0.85f);
            }

            if (ammoPackPrefab != null)
            {
                ammoTop = RealisticPropHelper.SpawnFittedByMaxDim(
                    tr, "CrateAmmoPack", ammoPackPrefab, 0.46f,
                    new Vector3(0f, topY, 0f), 14f,
                    worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            }
            else
            {
                ammoTop = CreateBox("CrateAmmoPack", tr, new Vector3(0f, topY + 0.04f, 0f), new Vector3(0.52f, 0.08f, 0.34f), orangeMat, false, Quaternion.identity, false);
            }
        }
        else
        {
            CreateBox("CrateBody", tr, new Vector3(0f, 0.24f, 0f), new Vector3(0.92f, 0.48f, 0.56f), ammoCrateMat, true);
            CreateBox("CrateStrapL", tr, new Vector3(-0.30f, 0.25f, 0f), new Vector3(0.06f, 0.50f, 0.58f), darkSteelMat, false, Quaternion.identity, false);
            CreateBox("CrateStrapR", tr, new Vector3(0.30f, 0.25f, 0f), new Vector3(0.06f, 0.50f, 0.58f), darkSteelMat, false, Quaternion.identity, false);
            CreateBox("CrateLatch", tr, new Vector3(0f, 0.34f, 0.29f), new Vector3(0.18f, 0.10f, 0.04f), orangeMat, false, Quaternion.identity, false);
            ammoTop = CreateBox("CrateAmmoPack", tr, new Vector3(0f, 0.51f, 0f), new Vector3(0.76f, 0.08f, 0.40f), orangeMat, false, Quaternion.identity, false);
        }

        dynamicSubtrees.Add(ammoTop.transform);
        AmmoSupplyCrate crate = crateObj.AddComponent<AmmoSupplyCrate>();
        crate.rifleRounds = rifleRounds;
        crate.shotgunShells = shotgunShells;
        crate.ammoVisualTop = ammoTop;
    }

    private static GameObject ResolveRealMetroPropPrefab(string propName)
    {
        switch (propName)
        {
            case "barrel":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/PH/Barrel_01/Barrel_01_1k", "CityProps/Mint/red-oil-drum");
            case "barrelLarge":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-fuel-barrel", "CityProps/PH/Barrel_02/Barrel_02_1k", "CityProps/Mint/industrial-gas-cylinder");
            case "pipeStraight":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/PH/modular_pipes/modular_pipes_1k", "CityProps/PH/modular_airduct_circular_01/modular_airduct_circular_01_1k");
            case "pipeCorner":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/PH/modular_industrial_pipes_01/modular_industrial_pipes_01_1k", "CityProps/PH/modular_pipes/modular_pipes_1k");
            case "pipeStand":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/PH/portable_welding_cart/portable_welding_cart_1k", "CityProps/Mint/industrial-gas-cylinder", "CityProps/PH/utility_box_02/utility_box_02_1k");
            case "metalFence":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/striped-road-barricade", "CityProps/Mint/concrete-jersey-barrier", "MetroProps/subway-turnstile");
            case "metalStructure":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/data-center-server-rack", "CityProps/PH/steel_frame_shelves_01/steel_frame_shelves_01_1k");
            case "metalStructureCross":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-hologram-projector", "CityProps/PH/worn_metal_rack/worn_metal_rack_1k");
            case "console":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-control-panel", "MetroProps/sci-fi-computer-terminal");
            case "consoleScreen":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-computer-terminal", "MetroProps/curved-gaming-monitor");
            case "station":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/construction-site-office-container", "CityProps/Mint/shipping-container");
            case "satelliteDishLarge":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-antenna-dish");
            case "spaceCraft1":
                return RealisticPropHelper.LoadFirstAvailable("CityProps/PH/old_military_compressor/old_military_compressor_1k", "CityProps/PH/portable_generator/portable_generator_1k");
            case "portal":
                return RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-hologram-projector");
            default:
                return null;
        }
    }

    private GameObject SpawnPropModel(
        string propName,
        Transform parent,
        Vector3 worldPos,
        Quaternion rot,
        float targetHeightMeters,
        Material mainMat,
        Material trimMat,
        bool solidCollider)
    {
        GameObject realPrefab = ResolveRealMetroPropPrefab(propName);
        if (realPrefab != null)
        {
            float yawDeg = rot.eulerAngles.y;
            float maxExtent = Mathf.Max(targetHeightMeters * 1.45f, targetHeightMeters);
            bool groundToPos = worldPos.y < 2.0f;
            return RealisticPropHelper.SpawnFittedHorizontal(
                parent,
                "RealProp_" + propName,
                realPrefab,
                new Vector3(maxExtent, targetHeightMeters, maxExtent),
                worldPos,
                yawDeg,
                worldSpace: false,
                groundBottom: groundToPos,
                uniformScale: true,
                alignLongestHorizontalToZ: false,
                addBoxCollider: solidCollider,
                clampBoxCollider: true);
        }

        GameObject prefab = Resources.Load<GameObject>("Props/" + propName);
        if (prefab == null)
        {
            return CreateBox("Fallback_" + propName, parent, worldPos + Vector3.up * (targetHeightMeters * 0.5f),
                new Vector3(targetHeightMeters, targetHeightMeters, targetHeightMeters), mainMat, solidCollider, rot);
        }

        GameObject inst = Instantiate(prefab, parent, false);
        inst.name = "Prop_" + propName;
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = rot;
        inst.transform.localScale = Vector3.one;

        Collider[] oldCols = inst.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < oldCols.Length; i++) Destroy(oldCols[i]);

        Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
        Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
        bool hasBounds = false;

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            int slotCount = Mathf.Max(1, r.sharedMaterials.Length);
            Material[] mats = new Material[slotCount];
            for (int m = 0; m < slotCount; m++)
            {
                mats[m] = (m % 2 == 0) ? mainMat : trimMat;
            }
            r.sharedMaterials = mats;

            if (!hasBounds)
            {
                combined = r.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }

        if (hasBounds && combined.size.y > 0.001f)
        {
            float scale = Mathf.Clamp(targetHeightMeters / combined.size.y, 0.01f, 100f);
            inst.transform.localScale = Vector3.one * scale;

            Bounds scaledBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasScaled = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasScaled) { scaledBounds = rends[i].bounds; hasScaled = true; }
                else scaledBounds.Encapsulate(rends[i].bounds);
            }

            Vector3 offset = new Vector3(
                worldPos.x - scaledBounds.center.x,
                worldPos.y - scaledBounds.min.y,
                worldPos.z - scaledBounds.center.z);
            inst.transform.position += offset;

            if (solidCollider)
            {
                bool lowCover = scaledBounds.size.y <= 2.35f;
                float trimmedY = Mathf.Max(0.28f, scaledBounds.size.y * (lowCover ? 0.74f : 0.86f));
                GameObject colObj = new GameObject("PropCol_" + propName);
                colObj.transform.SetParent(parent, false);
                colObj.transform.position = new Vector3(worldPos.x, worldPos.y + trimmedY * 0.5f, worldPos.z);
                colObj.transform.rotation = Quaternion.identity;
                colObj.transform.localScale = Vector3.one;
                BoxCollider bc = colObj.AddComponent<BoxCollider>();
                bc.size = new Vector3(
                    Mathf.Clamp(scaledBounds.size.x * 0.78f, 0.30f, targetHeightMeters * 1.9f),
                    trimmedY,
                    Mathf.Clamp(scaledBounds.size.z * 0.78f, 0.30f, targetHeightMeters * 1.9f));
            }
        }
        else
        {
            inst.transform.position = worldPos;
        }

        return inst;
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        return CreateBox(name, parent, pos, scale, mat, keepCollider, Quaternion.identity, true);
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Quaternion rot, bool castShadows = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;
        obj.transform.localScale = scale;

        if (!keepCollider)
        {
            Collider col = obj.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return obj;
    }

    private static Light CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float range, float intensity, bool castShadows = false, float shadowStrength = 0.58f)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;

        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range * 1.15f;
        l.intensity = intensity * 1.35f;
        l.shadows = LightShadows.None;

        // Shift chiroqlari ostida yumshoq kinematografik hajmli nur halosi (Poster-02 uslubida — 2 ta kesishgan shaffof quad):
        if (pos.y >= 3.2f && intensity >= 4.0f)
        {
            if (cachedVolumetricHaloMat == null)
            {
                cachedVolumetricHaloMat = TacticalVfxBank.CreateSoftParticleMaterial(new Color(1.0f, 0.95f, 0.86f, 0.09f), additive: true);
            }
            if (cachedVolumetricHaloMat != null)
            {
                for (int q = 0; q < 2; q++)
                {
                    GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    halo.name = q == 0 ? "VolumetricLampHalo_A" : "VolumetricLampHalo_B";
                    Destroy(halo.GetComponent<Collider>());
                    halo.transform.SetParent(obj.transform, false);
                    halo.transform.localPosition = new Vector3(0f, -1.15f, 0f);
                    halo.transform.localRotation = Quaternion.Euler(0f, q * 90f, 0f);
                    halo.transform.localScale = new Vector3(4.6f, 3.6f, 1f);
                    Renderer hr = halo.GetComponent<Renderer>();
                    if (hr != null)
                    {
                        hr.sharedMaterial = cachedVolumetricHaloMat;
                        hr.shadowCastingMode = ShadowCastingMode.Off;
                        hr.receiveShadows = false;
                    }
                }
            }
        }
        return l;
    }

    private void EnsureStyles()
    {
        if (objTitleStyle != null) return;

        objTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        objTitleStyle.normal.textColor = new Color(0.94f, 0.76f, 0.28f);

        objSubStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        objSubStyle.normal.textColor = Color.white;

        waypointStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        waypointStyle.normal.textColor = new Color(0.28f, 0.96f, 1.0f);

        promptStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        promptStyle.normal.textColor = new Color(1.0f, 0.78f, 0.22f);

        toastStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        toastStyle.normal.textColor = new Color(0.88f, 0.97f, 1.0f);

        bossLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        bossLabelStyle.normal.textColor = new Color(1.0f, 0.56f, 0.16f);

        flashlightHudStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        flashlightHudStyle.normal.textColor = new Color(0.75f, 0.92f, 1.0f);

        victoryTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        victoryTitleStyle.normal.textColor = new Color(0.94f, 0.76f, 0.28f);

        victoryBodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        victoryBodyStyle.normal.textColor = Color.white;
    }

    void OnGUI()
    {
        if (!IsMissionActive || solidTex == null || matchManager == null) return;
        EnsureStyles();

        if (IsMissionComplete)
        {
            DrawVictoryOverlay();
            return;
        }

        if (matchManager.IsPaused || matchManager.IsLocalDead) return;

        if (terminalFocused)
        {
            DrawTerminalPrompt();
        }
    }

    private void DrawObjectiveHeader()
    {
        string objText;
        switch (stage)
        {
            case MissionStage.TunnelToBlastDoor:
                objText = "1-ZONA: Metro tunelidan Portlash Eshigigacha boring";
                break;
            case MissionStage.HackSecurityTerminal:
                objText = "2-ZONA: Sharqiy xonadagi Terminal [E] orqali Lazer darvozani oching";
                break;
            case MissionStage.CrossCityBridge:
                objText = "3-ZONA: Shahar Osma Ko'prigidan o'tib Bosh Shtabga kiring";
                break;
            case MissionStage.HackQuarantineOverride:
                objText = "4-ZONA: Qorong'i G'arbiy Karantin xonasiga [F] fonar bilan kirib Terminalni [E] buzing";
                break;
            case MissionStage.ClearHeadquartersHall:
                objText = "4-ZONA: Oppoq Bosh Shtab zalidan o'tib Tom eshigigacha boring";
                break;
            case MissionStage.DefeatRooftopCommander:
                objText = "5-ZONA: KOMANDIR_VOLKOV va 2 ta Avtomat Turelni yo'q qiling";
                break;
            case MissionStage.DescendToUndergroundBase:
                int rxDone = 0;
                for (int i = 0; i < undergroundReactors.Count; i++)
                {
                    if (undergroundReactors[i] == null || undergroundReactors[i].IsDestroyed) rxDone++;
                }
                objText = $"6-ZONA: Bio-Reaktorlar ({rxDone}/{undergroundReactors.Count}) va ALFA-MUTANT ni yo'q qiling";
                break;
            default:
                objText = escapeCar != null && escapeCar.IsDriving
                    ? "MAQSAD: URAL-4320 yuk mashinasini Escape tunneli (oldinga) bo'ylab haydab chiqing!"
                    : "MAQSAD: [E] URAL-4320 yuk mashinasiga o'tirib Escape tunnelidan haydab chiqing!";
                break;
        }

        const float w = 520f;
        const float h = 44f;
        float x = (Screen.width - w) * 0.5f;
        const float y = 76f;

        GUI.color = new Color(0.06f, 0.07f, 0.08f, 0.86f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.94f, 0.76f, 0.28f, 0.92f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        string missionHeader = (matchManager != null && matchManager.IsFullCampaignSequence)
            ? "2/3 BOSQICH: YER OSTI METROSI"
            : "YER OSTI METROSI (6 ZONA)";
        GUI.Label(new Rect(x + 8f, y + 4f, w - 16f, 18f), missionHeader, objTitleStyle);
        GUI.Label(new Rect(x + 8f, y + 21f, w - 16f, 20f), objText, objSubStyle);
    }

    private void DrawBossHealthBarIfEngaged()
    {
        if (playerTransform == null) return;

        bool showVolkov = bossBot != null && !bossBot.IsDead && quarantineUnlocked && playerTransform.position.z >= 244.5f && playerTransform.position.z < 322f;
        bool showMutant = undergroundBossMonster != null && !undergroundBossMonster.IsDead && playerTransform.position.z >= 352f;
        if (!showVolkov && !showMutant) return;

        string bossTitle = showMutant ? "ALFA-MUTANT  [YER OSTI XOJAYINI]" : "KOMANDIR_VOLKOV  [SEKTOR KOMANDIRI]";
        float curHp = showMutant ? undergroundBossMonster.CurrentHealth : bossBot.CurrentHealth;
        float maxHp = showMutant ? undergroundBossMonster.MaxHealth : bossBot.MaxHealth;

        const float w = 360f;
        const float h = 34f;
        float x = (Screen.width - w) * 0.5f;
        const float y = 126f;

        GUI.color = new Color(0.06f, 0.04f, 0.03f, 0.86f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x, y + 1f, w, 18f), bossTitle, bossLabelStyle);

        float hpRatio = Mathf.Clamp01(curHp / Mathf.Max(1f, maxHp));
        GUI.color = new Color(0.22f, 0.07f, 0.04f, 0.95f);
        GUI.DrawTexture(new Rect(x + 12f, y + 20f, w - 24f, 9f), solidTex);
        GUI.color = showMutant ? new Color(0.95f, 0.14f, 0.16f, 0.98f) : new Color(1.0f, 0.42f, 0.06f, 0.98f);
        GUI.DrawTexture(new Rect(x + 12f, y + 20f, (w - 24f) * hpRatio, 9f), solidTex);
        GUI.color = Color.white;
    }

    public bool TryGetObjectiveWorldPos(out Vector3 targetPos)
    {
        if (!IsMissionActive || IsMissionComplete)
        {
            targetPos = Vector3.zero;
            return false;
        }
        switch (stage)
        {
            case MissionStage.TunnelToBlastDoor:
                targetPos = BlastDoorTarget;
                break;
            case MissionStage.HackSecurityTerminal:
                targetPos = TerminalWorldPos;
                break;
            case MissionStage.CrossCityBridge:
                targetPos = HqDoorTarget;
                break;
            case MissionStage.HackQuarantineOverride:
                targetPos = QuarantineOverridePos;
                break;
            case MissionStage.ClearHeadquartersHall:
                targetPos = RooftopDoorTarget;
                break;
            case MissionStage.DefeatRooftopCommander:
                if (bossBot != null && !bossBot.IsDead)
                {
                    targetPos = bossBot.transform.position + Vector3.up * 2.3f;
                }
                else
                {
                    AutomatedSentryTurret remTurret = GetNextAliveBunkerTurret();
                    targetPos = remTurret != null ? remTurret.transform.position + Vector3.up * 1.4f : BunkerGateTarget;
                }
                break;
            case MissionStage.DescendToUndergroundBase:
                if (playerTransform != null && playerTransform.position.z < 318f) targetPos = BunkerGateTarget;
                else
                {
                    OpenCityDestructibleTarget remReactor = GetNextAliveUndergroundReactor();
                    if (undergroundBossMonster != null && !undergroundBossMonster.IsDead)
                    {
                        targetPos = undergroundBossMonster.transform.position + Vector3.up * 2.3f;
                    }
                    else if (remReactor != null)
                    {
                        targetPos = remReactor.transform.position + Vector3.up * 1.6f;
                    }
                    else
                    {
                        targetPos = PortalWorldPos;
                    }
                }
                break;
            default:
                targetPos = escapeCar != null
                    ? (escapeCar.IsDriving ? new Vector3(0f, -8.5f, 568f) : escapeCar.transform.position + Vector3.up * 1.5f)
                    : PortalWorldPos;
                break;
        }
        return true;
    }

    private void DrawWaypointMarker()
    {
        if (playerCamera == null || playerTransform == null) return;

        Vector3 targetPos;
        switch (stage)
        {
            case MissionStage.TunnelToBlastDoor:
                targetPos = BlastDoorTarget;
                break;
            case MissionStage.HackSecurityTerminal:
                targetPos = TerminalWorldPos;
                break;
            case MissionStage.CrossCityBridge:
                targetPos = HqDoorTarget;
                break;
            case MissionStage.HackQuarantineOverride:
                targetPos = QuarantineOverridePos;
                break;
            case MissionStage.ClearHeadquartersHall:
                targetPos = RooftopDoorTarget;
                break;
            case MissionStage.DefeatRooftopCommander:
                if (bossBot != null && !bossBot.IsDead)
                {
                    targetPos = bossBot.transform.position + Vector3.up * 2.3f;
                }
                else
                {
                    AutomatedSentryTurret remTurret = GetNextAliveBunkerTurret();
                    targetPos = remTurret != null ? remTurret.transform.position + Vector3.up * 1.4f : BunkerGateTarget;
                }
                break;
            case MissionStage.DescendToUndergroundBase:
                if (playerTransform.position.z < 318f) targetPos = BunkerGateTarget;
                else
                {
                    OpenCityDestructibleTarget remReactor = GetNextAliveUndergroundReactor();
                    if (undergroundBossMonster != null && !undergroundBossMonster.IsDead)
                    {
                        targetPos = undergroundBossMonster.transform.position + Vector3.up * 2.3f;
                    }
                    else if (remReactor != null)
                    {
                        targetPos = remReactor.transform.position + Vector3.up * 1.6f;
                    }
                    else
                    {
                        targetPos = PortalWorldPos;
                    }
                }
                break;
            default:
                targetPos = escapeCar != null
                    ? (escapeCar.IsDriving ? new Vector3(0f, -8.5f, 568f) : escapeCar.transform.position + Vector3.up * 1.5f)
                    : PortalWorldPos;
                break;
        }

        float dist = Vector3.Distance(playerTransform.position, targetPos);
        Vector3 sp = playerCamera.WorldToScreenPoint(targetPos);
        if (sp.z < 0f)
        {
            sp.x = Screen.width - sp.x;
            sp.y = 40f;
        }

        float sx = Mathf.Clamp(sp.x, 42f, Screen.width - 42f);
        float sy = Mathf.Clamp(Screen.height - sp.y, 130f, Screen.height - 90f);

        Color wpCol = (stage == MissionStage.DefeatRooftopCommander || stage == MissionStage.DescendToUndergroundBase)
            ? new Color(1.0f, 0.48f, 0.10f)
            : (stage == MissionStage.EnterExtractionPortal
                ? new Color(0.28f, 0.92f, 0.42f)
                : new Color(0.94f, 0.76f, 0.28f));

        GUI.color = wpCol;
        GUI.DrawTexture(new Rect(sx - 6f, sy - 6f, 12f, 12f), solidTex);
        GUI.color = Color.white;
    }

    private void DrawTerminalPrompt()
    {
        if (!terminalFocused) return;

        const float w = 152f;
        const float h = 28f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 46f;

        GUI.color = new Color(0.04f, 0.09f, 0.12f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(1.0f, 0.72f, 0.20f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x, y + 2f, w, h - 4f), focusedTerminalPrompt, promptStyle);
    }

    private void DrawRadioToast()
    {
        if (toastTimer <= 0f || string.IsNullOrEmpty(toastMessage)) return;

        const float w = 640f;
        const float h = 34f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height - 135f;

        GUI.color = new Color(0.06f, 0.07f, 0.08f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.94f, 0.76f, 0.28f, 0.92f);
        GUI.DrawTexture(new Rect(x, y, 3f, h), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 12f, y + 4f, w - 24f, h - 8f), toastMessage, toastStyle);
    }

    private void DrawFlashlightIndicator()
    {
        // Ortiqcha yozuv olib tashlandi
    }

    private void DrawVictoryOverlay()
    {
        const float w = 460f;
        const float h = 260f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        GUI.color = new Color(0.04f, 0.05f, 0.06f, 0.86f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), solidTex);
        GUI.color = new Color(0.08f, 0.09f, 0.11f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.94f, 0.76f, 0.28f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 3f), solidTex);
        GUI.color = Color.white;

        bool fullCampaign = matchManager != null && matchManager.IsFullCampaignSequence;
        GUI.Label(new Rect(x + 16f, y + 20f, w - 32f, 36f),
            fullCampaign ? "KAMPANIYA G'ALABA BILAN YAKUNLANDI!" : "METRO MISSIYASI BAJARILDI!",
            victoryTitleStyle);

        PlayerRecord rec = matchManager.GetLocalRecord();
        int kills = rec != null ? rec.Kills : 0;
        int deaths = rec != null ? rec.Deaths : 0;
        int mins = Mathf.FloorToInt(completionDuration / 60f);
        int secs = Mathf.FloorToInt(completionDuration % 60f);

        string summaryBody = fullCampaign
            ? $"1. Mashg'ulot Arenasi ✓   2. Katta Shahar ✓   3. Yer Osti Metrosi ✓\nVaqt: {mins:00}:{secs:00}   |   Yo'q qilinganlar: {kills}   |   O'limlar: {deaths}"
            : $"3-BOSQICH: YER OSTI METROSI YAKUNLANDI\nVaqt: {mins:00}:{secs:00}   |   Yo'q qilinganlar: {kills}   |   O'limlar: {deaths}";
        GUI.Label(new Rect(x + 20f, y + 70f, w - 40f, 70f), summaryBody, victoryBodyStyle);

        if (GUI.Button(new Rect(x + 48f, y + 160f, w - 96f, 36f), fullCampaign ? "KAMPANIYANI QAYTADAN BOSHLASH" : "QAYTA O'YNASH"))
        {
            if (fullCampaign) matchManager.StartFullCampaign(matchManager.LocalPlayerName);
            else matchManager.StartCampaign(matchManager.LocalPlayerName);
        }

        if (GUI.Button(new Rect(x + 48f, y + 206f, w - 96f, 34f), "BOSH MENYUGA CHIQISH"))
        {
            matchManager.ReturnToLobby();
        }
    }
}
