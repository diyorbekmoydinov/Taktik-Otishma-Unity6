using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public enum MatchMode
{
    Lobby,
    Solo,
    Host,
    Client,
    Campaign,
    OpenCity,
    NightStealth,
    Survival
}

public sealed class PlayerRecord
{
    public int Id;
    public string Name;
    public int Kills;
    public int Deaths;
    public float Health;
    public float Shield;
    public bool IsDead;
    public float LastDamageTime;
    public float RespawnTimer;
    public RemoteSoldierAvatar Avatar;
}

public struct KillFeedEntry
{
    public string Text;
    public bool IsHeadshot;
    public float ExpireTime;
}

/// <summary>
/// PvP Arena Deathmatch o'yin boshqaruvchisi (Host-Authoritative UDP sinxronizatsiya).
/// 1v1 / 2v2 / 8 o'yinchigacha, Headshot, 3s Respawn, 10 ballgacha g'alaba.
/// </summary>
public class ArenaMatchManager : MonoBehaviour
{
    public static ArenaMatchManager Instance { get; private set; }

    [Header("Bog'lanishlar")]
    public ArenaNetSession session;
    public PlayerMovement localMovement;
    public HealthComponent localHealth;
    public PlayerCameraRig cameraRig;
    public FpsWeaponController fpsWeapon;
    public SciFiWeapon tpsWeapon;
    public NeonMetroMissionController missionController;
    public OpenCityMissionController openCityController;
    public NightStealthMissionController nightStealthController;
    public SurvivalWaveController survivalController;
    public DynamicCombatMusic combatMusic;
    public TacticalThinArrowHud thinArrowHud;
    public TacticalMinimapHud minimapHud;

    [Header("O'yin qoidalari")]
    public int winScore = 10;
    public float respawnDelay = 3.0f;
    public float maxHealth = 100f;
    public float maxShield = 50f;
    public float shieldRegenDelay = 4.0f;
    public float shieldRegenRate = 12.0f;

    public MatchMode Mode { get; private set; } = MatchMode.Lobby;
    public bool IsFullCampaignSequence { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsMatchOver { get; private set; }
    public bool IsLocalDead { get; private set; }
    public float LocalRespawnTimer { get; private set; }
    public float HitmarkerTimer { get; private set; }
    public bool HitmarkerIsHeadshot { get; private set; }
    public bool HitmarkerIsKill { get; private set; }
    public float DamageFlashAlpha { get; private set; }
    public float FlashBlindAlpha { get; private set; }
    public float StimFlashAlpha { get; private set; }
    public float DamageIndicatorTimer { get; private set; }
    public Vector3 LastDamageSourcePos { get; private set; }
    public bool HasDamageSource { get; private set; }
    public int StimpacksLeft { get; private set; } = 2;
    public bool IsArenaBeaconActive { get; private set; }
    public bool IsArenaPortalOpening { get; private set; }
    public string WinnerName { get; private set; } = string.Empty;
    public string LocalPlayerName { get; private set; } = "Askar";
    public int DesiredBotCount { get; set; } = 10;
    public bool TeamDeathmatchEnabled { get; set; } = true;

    public int GetPlayerTeam(int playerId) => (playerId & 1) == 0 ? 0 : 1;
    public int LocalPlayerTeam => GetPlayerTeam(localPlayerId);
    public static string GetTeamLabel(int teamId) => teamId == 0 ? "KO'K (ALFA)" : "QIZIL (BRAVO)";

    public bool AreTeammates(int idA, int idB)
    {
        return TeamDeathmatchEnabled
            && (Mode == MatchMode.Host || Mode == MatchMode.Client)
            && GetPlayerTeam(idA) == GetPlayerTeam(idB);
    }

    public void GetTeamScores(out int blueKills, out int redKills)
    {
        blueKills = 0;
        redKills = 0;
        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            if (GetPlayerTeam(kv.Key) == 0) blueKills += kv.Value.Kills;
            else redKills += kv.Value.Kills;
        }
    }

    // Sessiya jangovar statistikasi (Pause, TAB, Missiya yakuni va Match Summary uchun):
    public int SessionShotsFired { get; private set; }
    public int SessionShotsHit { get; private set; }
    public int SessionKills { get; private set; }
    public int SessionHeadshots { get; private set; }
    public int SessionDeaths { get; private set; }
    public float SessionStartTime { get; private set; }

    public int SessionAccuracyPercent => SessionShotsFired > 0
        ? Mathf.Clamp(Mathf.RoundToInt(100f * SessionShotsHit / SessionShotsFired), 0, 100)
        : 0;

    public float SessionElapsedSeconds => Mathf.Max(0f, Time.time - SessionStartTime);

    public string FormatSessionTime()
    {
        int totalSec = Mathf.FloorToInt(SessionElapsedSeconds);
        int mins = totalSec / 60;
        int secs = totalSec % 60;
        return $"{mins:D2}:{secs:D2}";
    }

    public string GetSessionCombatRank()
    {
        int acc = SessionAccuracyPercent;
        int score = SessionKills * 10 + SessionHeadshots * 8 + acc - SessionDeaths * 18;
        if (score >= 120 && SessionDeaths <= 1) return "S";
        if (score >= 75) return "A";
        if (score >= 35) return "B";
        return "C";
    }

    public void NotifyLocalShotHit()
    {
        if (Mode == MatchMode.Lobby || IsMatchOver) return;
        SessionShotsHit++;
    }

    public void RestartCurrentMode()
    {
        if (Mode == MatchMode.Lobby) return;
        IsPaused = false;
        string name = string.IsNullOrWhiteSpace(LocalPlayerName) ? GameSettingsAndSave.PlayerCallsign : LocalPlayerName;
        if (IsFullCampaignSequence)
        {
            StartFullCampaign(name);
            return;
        }
        switch (Mode)
        {
            case MatchMode.Campaign:
                StartCampaign(name);
                break;
            case MatchMode.OpenCity:
                StartOpenCity(name);
                break;
            case MatchMode.NightStealth:
                StartNightStealth(name);
                break;
            case MatchMode.Survival:
                StartSurvival(name);
                break;
            case MatchMode.Solo:
                StartSolo(name);
                break;
            default:
                ReturnToLobby();
                break;
        }
    }

    public bool IsOverlayOpen => Mode == MatchMode.Lobby || StageLoadingOverlay.IsLoading || IsPaused || IsLocalDead || IsMatchOver ||
                                 (missionController != null && missionController.IsMissionComplete) ||
                                 (openCityController != null && openCityController.IsMissionComplete) ||
                                 (nightStealthController != null && nightStealthController.IsMissionComplete) ||
                                 (survivalController != null && survivalController.IsGameOver);

    public readonly Dictionary<int, PlayerRecord> Players = new Dictionary<int, PlayerRecord>(ArenaNetSession.MaxPlayers);
    public readonly List<KillFeedEntry> KillFeed = new List<KillFeedEntry>(6);
    public readonly List<ArenaBotAgent> Bots = new List<ArenaBotAgent>(24);
    private readonly List<FlyingCombatDrone> arenaDrones = new List<FlyingCombatDrone>(4);

    private static readonly string[] BotNames =
    {
        "BOT_Alfa",
        "BOT_Bravo",
        "BOT_Delta",
        "BOT_Sigma",
        "BOT_Vektor",
        "BOT_Titan",
        "BOT_Kobra",
        "BOT_Bars",
        "BOT_Shtorm",
        "BOT_Grom",
        "BOT_Berkut",
        "BOT_Raptor",
        "BOT_Qalqon",
        "BOT_Burgut",
        "BOT_Volkov",
        "BOT_Sokol",
        "BOT_Yaguar",
        "BOT_Orion",
        "BOT_Vikhr",
        "BOT_Zenit"
    };

    private static readonly Vector3[] SpawnPoints =
    {
        new Vector3(-34f, 0.08f, -50f),
        new Vector3( 34f, 0.08f, -50f),
        new Vector3(-34f, 0.08f,  46f),
        new Vector3( 34f, 0.08f,  46f),
        new Vector3(-56f, 0.08f, -14f),
        new Vector3( 56f, 0.08f, -14f),
        new Vector3(  0f, 0.08f, -66f),
        new Vector3(  0f, 0.08f,  46f)
    };

    private static readonly Vector3 ArenaBeaconPos = new Vector3(0f, 0.02f, 0f);
    public static Vector3 ArenaBeaconWorldPos => ArenaBeaconPos;

    private AudioSource uiAudio;
    private float stateSendTimer;
    private float shieldSyncTimer;
    private float matchRestartTimer;
    private float arenaBotLodTimer;
    private int localPlayerId = 1;
    private float prevLocalVitals = 150f;
    private GameObject arenaBeaconRoot;
    private Transform arenaBeaconOuterBeam;
    private Transform arenaBeaconInnerBeam;
    private Transform arenaBeaconRingLow;
    private Transform arenaBeaconRingHigh;
    private Light arenaBeaconLight;
    private readonly List<Material> arenaBeaconMats = new List<Material>(4);
    private float arenaBeaconAnimTime;
    private float arenaPortalOpenTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (session == null) session = GetComponent<ArenaNetSession>();

        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.spatialBlend = 0f;
        uiAudio.volume = 1.0f;

        if (combatMusic == null) combatMusic = GetComponent<DynamicCombatMusic>();
        if (combatMusic == null) combatMusic = gameObject.AddComponent<DynamicCombatMusic>();

        if (thinArrowHud == null) thinArrowHud = GetComponent<TacticalThinArrowHud>();
        if (thinArrowHud == null) thinArrowHud = gameObject.AddComponent<TacticalThinArrowHud>();
        if (minimapHud == null) minimapHud = GetComponent<TacticalMinimapHud>();
        if (minimapHud == null) minimapHud = gameObject.AddComponent<TacticalMinimapHud>();
    }

    void Start()
    {
        GameSettingsAndSave.EnsureLoaded();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        BindEvents();
        if (localMovement != null) localMovement.ManageCursorLock = false;
        ReturnToLobby();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        DestroyArenaExitBeacon();
        UnbindEvents();
    }

    private void BindEvents()
    {
        if (session != null)
        {
            session.OnClientWelcome += HandleClientWelcome;
            session.OnPlayerJoined += HandlePlayerJoined;
            session.OnPlayerLeft += HandlePlayerLeft;
            session.OnRemoteState += HandleRemoteState;
            session.OnRemoteFire += HandleRemoteFire;
            session.OnHostHitClaim += HandleHostHitClaim;
            session.OnHealthSync += HandleHealthSync;
            session.OnHitConfirm += HandleHitConfirm;
            session.OnKillEvent += HandleKillEvent;
            session.OnRespawn += HandleRespawn;
            session.OnMatchOver += HandleMatchOver;
            session.OnMatchReset += HandleMatchReset;
            session.OnDisconnected += HandleDisconnected;
        }

        if (fpsWeapon != null) fpsWeapon.OnShotFired += HandleLocalShotFired;
        if (tpsWeapon != null) tpsWeapon.OnShotFired += HandleLocalShotFired;
    }

    private void UnbindEvents()
    {
        if (session != null)
        {
            session.OnClientWelcome -= HandleClientWelcome;
            session.OnPlayerJoined -= HandlePlayerJoined;
            session.OnPlayerLeft -= HandlePlayerLeft;
            session.OnRemoteState -= HandleRemoteState;
            session.OnRemoteFire -= HandleRemoteFire;
            session.OnHostHitClaim -= HandleHostHitClaim;
            session.OnHealthSync -= HandleHealthSync;
            session.OnHitConfirm -= HandleHitConfirm;
            session.OnKillEvent -= HandleKillEvent;
            session.OnRespawn -= HandleRespawn;
            session.OnMatchOver -= HandleMatchOver;
            session.OnMatchReset -= HandleMatchReset;
            session.OnDisconnected -= HandleDisconnected;
        }

        if (fpsWeapon != null) fpsWeapon.OnShotFired -= HandleLocalShotFired;
        if (tpsWeapon != null) tpsWeapon.OnShotFired -= HandleLocalShotFired;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (HitmarkerTimer > 0f) HitmarkerTimer = Mathf.Max(0f, HitmarkerTimer - dt);
        if (DamageFlashAlpha > 0f) DamageFlashAlpha = Mathf.Max(0f, DamageFlashAlpha - dt * 1.8f);
        if (FlashBlindAlpha > 0f) FlashBlindAlpha = Mathf.Max(0f, FlashBlindAlpha - dt * 0.55f);
        if (StimFlashAlpha > 0f) StimFlashAlpha = Mathf.Max(0f, StimFlashAlpha - dt * 1.6f);
        if (DamageIndicatorTimer > 0f) DamageIndicatorTimer = Mathf.Max(0f, DamageIndicatorTimer - dt);

        for (int i = KillFeed.Count - 1; i >= 0; i--)
        {
            if (Time.time >= KillFeed[i].ExpireTime)
            {
                KillFeed.RemoveAt(i);
            }
        }

        Keyboard kb = Keyboard.current;
        if (Mode != MatchMode.Lobby && !StageLoadingOverlay.IsLoading && ((kb != null && kb.escapeKey.wasPressedThisFrame) || GamepadInput.PausePressed))
        {
            TogglePause();
        }
        if (Mode != MatchMode.Lobby && !IsOverlayOpen && kb != null && kb.qKey.wasPressedThisFrame)
        {
            TryUseStimpack();
        }

        if (StageLoadingOverlay.IsLoading)
        {
            return;
        }

        if (IsLocalDead)
        {
            LocalRespawnTimer = Mathf.Max(0f, LocalRespawnTimer - dt);
        }

        if (Mode == MatchMode.Host)
        {
            UpdateHostSimulation(dt);
            UpdateArenaBotLod(dt);
        }
        else if (Mode == MatchMode.Solo || Mode == MatchMode.Campaign || Mode == MatchMode.OpenCity ||
                 Mode == MatchMode.NightStealth || Mode == MatchMode.Survival)
        {
            UpdateSoloSimulation(dt);
            if (Mode == MatchMode.Solo || Mode == MatchMode.NightStealth || Mode == MatchMode.Survival)
            {
                UpdateArenaBotLod(dt);
            }
        }

        if ((Mode == MatchMode.Host || Mode == MatchMode.Client) && session != null && session.IsConnected)
        {
            stateSendTimer += dt;
            if (stateSendTimer >= (1f / 30f))
            {
                stateSendTimer = 0f;
                SendLocalMovementState();
            }
        }
    }

    public void StartFullCampaign(string playerName)
    {
        DesiredBotCount = Mathf.Max(10, DesiredBotCount);
        StartArenaWithLoading(playerName, true);
    }

    public void StartCampaign(string playerName)
    {
        StartMetroWithLoading(playerName, false, null);
    }

    public void AdvanceToMetroFromArena()
    {
        GameSettingsAndSave.UnlockStage(2);
        StartMetroWithLoading(LocalPlayerName, true,
            "ARENA TOZALANDI! 2-BOSQICH: YER OSTI METROSI — Oxirida URAL-4320 da Katta Shaharga chiqing!");
    }

    public void AdvanceToOpenCityFromArena()
    {
        GameSettingsAndSave.UnlockStage(3);
        StartOpenCityWithLoading(LocalPlayerName, true, false);
    }

    public void AdvanceToMetroFromCity()
    {
        GameSettingsAndSave.UnlockStage(2);
        StartMetroWithLoading(LocalPlayerName, true,
            "SHAHAR METROSIGA TUSHDINGIZ! YER OSTI METROSI — Oxirida URAL-4320 da qoching!");
    }

    private void StartArenaWithLoading(string playerName, bool isFullCampaign)
    {
        Mode = MatchMode.Solo;
        IsPaused = false;
        IsMatchOver = false;
        ApplyControlLock();
        StageLoadingOverlay.RunTransition(
            "loading_arena",
            isFullCampaign ? "1-BOSQICH: MASHG'ULOT ARENASI" : "MASHG'ULOT ARENASI",
            "HARBIY MASHG'ULOT ARENASI YUKLANMOQDA",
            "3 xona va hovlidagi barcha askarlarni yo'q qiling — markazda nur yonib, Yer osti Metrosiga yo'l ochiladi.",
            () => StartSoloInternal(playerName, isFullCampaign),
            ApplyControlLock);
    }

    private void StartMetroWithLoading(string playerName, bool keepCampaignSequence, string introToast)
    {
        Mode = MatchMode.Campaign;
        IsPaused = false;
        IsMatchOver = false;
        ApplyControlLock();
        StageLoadingOverlay.RunTransition(
            "loading_metro",
            "2-BOSQICH: YER OSTI METROSI",
            "YER OSTI METROSI YUKLANMOQDA",
            "Zallar yorug', yon xonalar qorong'u — ehtiyot bo'ling! Oxirida URAL-4320 bilan Katta Shaharga chiqing.",
            () => StartCampaignInternal(playerName, keepCampaignSequence, introToast),
            ApplyControlLock);
    }

    private void StartCampaignInternal(string playerName, bool keepCampaignSequence, string introToast)
    {
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        Resources.UnloadUnusedAssets();
        CleanupMatchState();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        IsFullCampaignSequence = keepCampaignSequence;
        LocalPlayerName = CleanName(playerName, "Askar");
        Mode = MatchMode.Campaign;
        localPlayerId = 1;
        IsPaused = false;
        IsMatchOver = false;
        StimpacksLeft = 2;

        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(false);
        }

        if (missionController == null)
        {
            missionController = GetComponent<NeonMetroMissionController>();
            if (missionController == null)
            {
                missionController = gameObject.AddComponent<NeonMetroMissionController>();
            }
        }

        Players[1] = CreateRecord(1, LocalPlayerName);
        IsLocalDead = false;
        LocalRespawnTimer = 0f;
        prevLocalVitals = maxHealth + maxShield;
        if (localHealth != null) localHealth.ResetFull();
        if (fpsWeapon != null) fpsWeapon.ResetMagazine();

        Transform playerTr = localMovement != null ? localMovement.transform : null;
        Camera cam = cameraRig != null && cameraRig.cameraTransform != null
            ? cameraRig.cameraTransform.GetComponent<Camera>()
            : Camera.main;
        missionController.StartMission(this, playerTr, cam);
        if (!string.IsNullOrEmpty(introToast))
        {
            missionController.OverrideIntroToast(introToast);
        }

        ApplyControlLock();
    }

    public void StartOpenCity(string playerName)
    {
        StartOpenCityWithLoading(playerName, false, false);
    }

    public void AdvanceToOpenCityFromMetro()
    {
        GameSettingsAndSave.UnlockStage(3);
        StartOpenCityWithLoading(LocalPlayerName, true, true);
    }

    private void StartOpenCityWithLoading(string playerName, bool keepCampaignSequence, bool fromMetroEscape)
    {
        Mode = MatchMode.OpenCity;
        IsPaused = false;
        IsMatchOver = false;
        ApplyControlLock();
        StageLoadingOverlay.RunTransition(
            "loading_opencity",
            "3-BOSQICH: KATTA SHAHAR",
            "OLTIN-SHOM SHAHAR MAYDONI YUKLANMOQDA",
            "Katta Shaharda oxirgi missiyalarni bajarib, evakuatsiya bilan g'alaba qozoning!",
            () => StartOpenCityInternal(playerName, keepCampaignSequence, fromMetroEscape),
            ApplyControlLock);
    }

    private void StartOpenCityInternal(string playerName, bool keepCampaignSequence, bool fromMetroEscape)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        Resources.UnloadUnusedAssets();
        CleanupMatchState();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        PlayerFlashlightController.Instance?.SetFlashlight(false, false);
        IsFullCampaignSequence = keepCampaignSequence;
        LocalPlayerName = CleanName(playerName, "Askar");
        Mode = MatchMode.OpenCity;
        localPlayerId = 1;
        IsPaused = false;
        IsMatchOver = false;
        StimpacksLeft = 2;

        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(false);
        }

        if (openCityController == null)
        {
            openCityController = GetComponent<OpenCityMissionController>();
            if (openCityController == null)
            {
                openCityController = gameObject.AddComponent<OpenCityMissionController>();
            }
        }

        Players[1] = CreateRecord(1, LocalPlayerName);
        IsLocalDead = false;
        LocalRespawnTimer = 0f;
        prevLocalVitals = maxHealth + maxShield;
        if (localHealth != null) localHealth.ResetFull();
        if (fpsWeapon != null) fpsWeapon.ResetMagazine();

        Transform playerTr = localMovement != null ? localMovement.transform : null;
        Camera cam = cameraRig != null && cameraRig.cameraTransform != null
            ? cameraRig.cameraTransform.GetComponent<Camera>()
            : Camera.main;
        openCityController.StartMission(this, playerTr, cam, fromMetroEscape);

        ApplyControlLock();
    }

    public void StartSolo(string playerName)
    {
        StartArenaWithLoading(playerName, false);
    }

    private static void RebuildArenaNavMesh()
    {
        if (SciFiArenaBootstrap.TrainingDeckRoot == null) return;
        Physics.SyncTransforms();
        RuntimeNavMeshSystem.RebuildAsyncForRoot(
            SciFiArenaBootstrap.TrainingDeckRoot.transform,
            new Bounds(new Vector3(0f, 3f, 0f), new Vector3(204f, 20f, 224f)),
            voxelSize: 0.30f);
    }

    private void StartSoloInternal(string playerName, bool isFullCampaign)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
            RebuildArenaNavMesh();
        }
        GameObject manualCity = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (manualCity != null) manualCity.SetActive(false);

        CleanupMatchState();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        PlayerFlashlightController.Instance?.SetFlashlight(false, false);
        IsFullCampaignSequence = isFullCampaign;
        LocalPlayerName = CleanName(playerName, "Askar");
        Mode = MatchMode.Solo;
        localPlayerId = 1;
        IsPaused = false;
        StimpacksLeft = 2;

        Players[1] = CreateRecord(1, LocalPlayerName);
        SpawnLocalAtPosition(new Vector3(0f, 0.08f, -84f), 0f);
        SpawnArenaMissionBots();
        TacticalGrenadeSystem.ResetGrenades(4);
        AlliedSquadMember.SpawnSquadForPlayer(localMovement != null ? localMovement.transform : null, 2);
        ApplyControlLock();
    }

    public void StartNightStealth(string playerName)
    {
        Mode = MatchMode.NightStealth;
        IsPaused = false;
        IsMatchOver = false;
        ApplyControlLock();
        StageLoadingOverlay.RunTransition(
            "loading_arena",
            "4-BOSQICH: TUNGI MAXFIY OPERATSIYA",
            "TUNGI MAXFIY BAZAGA KIRILMOQDA",
            "[N] Tungi ko'rish | 2 aloqa terminalini o'chiring, markaziy radarga C4 o'rnating va chiqing!",
            () => StartNightStealthInternal(playerName),
            ApplyControlLock);
    }

    private void StartNightStealthInternal(string playerName)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
            RebuildArenaNavMesh();
        }
        GameObject manualCity = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (manualCity != null) manualCity.SetActive(false);

        CleanupMatchState();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        IsFullCampaignSequence = false;
        LocalPlayerName = CleanName(playerName, "Askar");
        Mode = MatchMode.NightStealth;
        localPlayerId = 1;
        IsPaused = false;
        StimpacksLeft = 2;

        if (nightStealthController == null)
        {
            nightStealthController = GetComponent<NightStealthMissionController>();
            if (nightStealthController == null) nightStealthController = gameObject.AddComponent<NightStealthMissionController>();
        }

        Players[1] = CreateRecord(1, LocalPlayerName);
        IsLocalDead = false;
        LocalRespawnTimer = 0f;
        prevLocalVitals = maxHealth + maxShield;
        if (localHealth != null) localHealth.ResetFull();

        Transform playerTr = localMovement != null ? localMovement.transform : null;
        Camera cam = cameraRig != null && cameraRig.cameraTransform != null
            ? cameraRig.cameraTransform.GetComponent<Camera>()
            : Camera.main;
        nightStealthController.StartMission(this, playerTr, cam);
        ApplyControlLock();
    }

    public void StartSurvival(string playerName)
    {
        Mode = MatchMode.Survival;
        IsPaused = false;
        IsMatchOver = false;
        ApplyControlLock();
        StageLoadingOverlay.RunTransition(
            "loading_arena",
            "TIRIK QOLISH: TO'LQIN REJIMI",
            "MUDOFAA ARENASI TAYYORLANMOQDA",
            "Askarlar, Zombilar va Dronlarni yengib, terminaldan qurol va Avto-Turel oling!",
            () => StartSurvivalInternal(playerName),
            ApplyControlLock);
    }

    private void StartSurvivalInternal(string playerName)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
            RebuildArenaNavMesh();
        }
        GameObject manualCity = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (manualCity != null) manualCity.SetActive(false);

        CleanupMatchState();
        TacticalAudioBank.PrewarmCombatClips();
        TacticalVfxBank.PrewarmCombatPools();
        GameSettingsAndSave.ApplyRuntimeSettings(localMovement);
        PlayerFlashlightController.Instance?.SetFlashlight(false, false);
        IsFullCampaignSequence = false;
        LocalPlayerName = CleanName(playerName, "Askar");
        Mode = MatchMode.Survival;
        localPlayerId = 1;
        IsPaused = false;
        StimpacksLeft = 2;

        if (survivalController == null)
        {
            survivalController = GetComponent<SurvivalWaveController>();
            if (survivalController == null) survivalController = gameObject.AddComponent<SurvivalWaveController>();
        }

        Players[1] = CreateRecord(1, LocalPlayerName);
        IsLocalDead = false;
        LocalRespawnTimer = 0f;
        prevLocalVitals = maxHealth + maxShield;
        if (localHealth != null) localHealth.ResetFull();

        Transform playerTr = localMovement != null ? localMovement.transform : null;
        survivalController.StartSurvival(this, playerTr);
        ApplyControlLock();
    }

    public void HostMatch(string playerName)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
        }

        CleanupMatchState();
        IsFullCampaignSequence = false;
        LocalPlayerName = CleanName(playerName, "Host_Askar");
        if (session == null) return;

        session.StartHost(LocalPlayerName, winScore);
        if (!session.IsHost)
        {
            ReturnToLobby();
            return;
        }

        Mode = MatchMode.Host;
        localPlayerId = 1;
        IsPaused = false;
        StimpacksLeft = 2;
        Players[1] = CreateRecord(1, LocalPlayerName);
        SpawnLocalAtBestPoint();
        SpawnBots(DesiredBotCount);
        ApplyControlLock();
    }

    public void JoinMatch(string hostIp, string playerName)
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
        }

        CleanupMatchState();
        IsFullCampaignSequence = false;
        LocalPlayerName = CleanName(playerName, "Askar");
        if (session == null) return;

        Mode = MatchMode.Client;
        IsPaused = false;
        session.StartClient(hostIp, LocalPlayerName);
        if (!session.IsClient)
        {
            Mode = MatchMode.Lobby;
            session.StartLanDiscovery();
        }
        ApplyControlLock();
    }

    public void ReturnToLobby()
    {
        missionController?.TeardownMission();
        openCityController?.TeardownMission();
        nightStealthController?.TeardownMission();
        survivalController?.TeardownMission();
        if (SciFiArenaBootstrap.TrainingDeckRoot != null)
        {
            SciFiArenaBootstrap.TrainingDeckRoot.SetActive(true);
        }
        GameObject manualCity = OpenCityMissionController.FindSceneRootByName(OpenCityMissionController.ManualCityBuildingsRootName);
        if (manualCity != null) manualCity.SetActive(false);

        if (session != null)
        {
            session.Disconnect(false);
            session.StartLanDiscovery();
        }

        CleanupMatchState();
        IsFullCampaignSequence = false;
        Mode = MatchMode.Lobby;
        IsPaused = false;
        ApplyControlLock();
    }

    public void TogglePause()
    {
        if (Mode == MatchMode.Lobby) return;
        IsPaused = !IsPaused;
        ApplyControlLock();
    }

    public void ReportLocalShotHit(int targetPlayerId, float damage, bool isHeadshot, Vector3 hitPoint)
    {
        if (AreTeammates(localPlayerId, targetPlayerId)) return;
        if (Mode == MatchMode.Host)
        {
            HostProcessHit(localPlayerId, targetPlayerId, damage, isHeadshot);
        }
        else if (Mode == MatchMode.Client && session != null && session.IsConnected)
        {
            session.SendHitClaim(targetPlayerId, damage, isHeadshot);
        }
    }

    public PlayerRecord GetLocalRecord()
    {
        return Players.TryGetValue(localPlayerId, out PlayerRecord rec) ? rec : null;
    }

    public int GetLeaderScore(out string leaderName)
    {
        int best = 0;
        leaderName = "--";
        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            if (kv.Value.Kills >= best)
            {
                best = kv.Value.Kills;
                leaderName = kv.Value.Name;
            }
        }
        return best;
    }

    private void HandleLocalShotFired(Vector3 muzzle, Vector3 target, Vector3 normal, bool hasHit)
    {
        if (Mode != MatchMode.Lobby && !IsMatchOver)
        {
            SessionShotsFired++;
        }
        DynamicCombatMusic.TriggerCombatHeat(0.58f);
        if ((Mode == MatchMode.Host || Mode == MatchMode.Client) && session != null && session.IsConnected)
        {
            session.SendFire(localPlayerId, muzzle, target, normal, hasHit);
        }
    }

    private void SendLocalMovementState()
    {
        if (localMovement == null) return;

        byte flags = 0;
        if (localMovement.IsGrounded) flags |= 1;
        if (localMovement.IsCrouching) flags |= 2;
        if (localMovement.IsAiming) flags |= 4;
        bool equipped = cameraRig != null && cameraRig.IsFirstPerson
            ? (fpsWeapon == null || !fpsWeapon.IsHolstered)
            : (localMovement.weaponMount == null || localMovement.weaponMount.IsWeaponEquipped);
        if (equipped) flags |= 8;

        PlayerNetState state = new PlayerNetState
        {
            PlayerId = localPlayerId,
            Position = localMovement.transform.position,
            Yaw = localMovement.CameraYaw,
            Pitch = localMovement.CameraPitch,
            MoveX = localMovement.LocalMoveX,
            MoveZ = localMovement.LocalMoveZ,
            Speed = localMovement.CurrentSpeed,
            VerticalVel = localMovement.VerticalVelocity,
            Flags = flags
        };
        session.SendLocalState(state);
    }

    private void UpdateArenaBotLod(float dt)
    {
        if (Bots.Count == 0 || localMovement == null) return;
        arenaBotLodTimer -= dt;
        if (arenaBotLodTimer > 0f) return;
        arenaBotLodTimer = 0.25f;
        ArenaBotAgent.ApplyCrowdDetailLod(Bots, localMovement.transform.position, 20f, 4, 22f, 5);
    }

    private void UpdateHostSimulation(float dt)
    {
        if (IsMatchOver)
        {
            matchRestartTimer -= dt;
            if (matchRestartTimer <= 0f)
            {
                HostResetRound();
            }
            return;
        }

        shieldSyncTimer += dt;
        bool syncShieldTick = shieldSyncTimer >= 0.25f;
        if (syncShieldTick) shieldSyncTimer = 0f;

        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            PlayerRecord rec = kv.Value;
            if (rec.IsDead)
            {
                rec.RespawnTimer -= dt;
                if (rec.RespawnTimer <= 0f)
                {
                    HostRespawnPlayer(rec);
                }
                continue;
            }

            if (rec.Shield < maxShield && Time.time - rec.LastDamageTime >= shieldRegenDelay)
            {
                rec.Shield = Mathf.Min(maxShield, rec.Shield + shieldRegenRate * dt);
                if (rec.Id == localPlayerId && localHealth != null)
                {
                    localHealth.SetVitals(rec.Health, rec.Shield, rec.IsDead);
                    prevLocalVitals = rec.Health + rec.Shield;
                }
                if (syncShieldTick)
                {
                    session.HostBroadcastHealth(rec.Id, rec.Health, rec.Shield, false);
                }
            }
        }
    }

    private void HostProcessHit(int shooterId, int targetId, float damage, bool isHeadshot)
    {
        if (IsMatchOver || shooterId == targetId) return;
        if (AreTeammates(shooterId, targetId)) return;
        if (!Players.TryGetValue(targetId, out PlayerRecord victim) || victim.IsDead) return;

        float dmg = Mathf.Clamp(damage, 1f, 80f);
        victim.LastDamageTime = Time.time;

        if (victim.Shield > 0f)
        {
            float absorbed = Mathf.Min(victim.Shield, dmg);
            victim.Shield -= absorbed;
            dmg -= absorbed;
        }
        if (dmg > 0f)
        {
            victim.Health = Mathf.Max(0f, victim.Health - dmg);
        }

        bool killed = victim.Health <= 0f;
        if (killed)
        {
            victim.IsDead = true;
            victim.Deaths++;
            victim.RespawnTimer = respawnDelay;
        }

        ApplyHealthToRecord(victim, victim.Health, victim.Shield, victim.IsDead);
        session.HostBroadcastHealth(victim.Id, victim.Health, victim.Shield, victim.IsDead);

        if (shooterId == localPlayerId) TriggerHitConfirm(isHeadshot, killed);
        else session.HostSendHitConfirm(shooterId, isHeadshot, killed);

        if (killed)
        {
            int killerKills = 0;
            if (Players.TryGetValue(shooterId, out PlayerRecord killer))
            {
                killer.Kills++;
                killerKills = killer.Kills;
            }

            RecordKillFeed(shooterId, victim.Id, isHeadshot);
            session.HostBroadcastKill(shooterId, victim.Id, isHeadshot, killerKills, victim.Deaths);

            bool reachedGoal = killerKills >= winScore;
            if (TeamDeathmatchEnabled)
            {
                GetTeamScores(out int blueKills, out int redKills);
                int shooterTeamScore = GetPlayerTeam(shooterId) == 0 ? blueKills : redKills;
                reachedGoal = shooterTeamScore >= winScore;
            }
            if (reachedGoal)
            {
                TriggerMatchOver(shooterId);
                session.HostBroadcastMatchOver(shooterId);
            }
        }
    }

    private void HostRespawnPlayer(PlayerRecord rec)
    {
        rec.Health = maxHealth;
        rec.Shield = maxShield;
        rec.IsDead = false;
        rec.LastDamageTime = -99f;

        Vector3 pos = PickBestSpawnPoint(out float yaw);
        ApplyRespawn(rec.Id, pos, yaw);
        session.HostBroadcastRespawn(rec.Id, pos, yaw);
        session.HostBroadcastHealth(rec.Id, rec.Health, rec.Shield, false);
    }

    private void HostResetRound()
    {
        IsMatchOver = false;
        WinnerName = string.Empty;
        KillFeed.Clear();

        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            PlayerRecord rec = kv.Value;
            rec.Kills = 0;
            rec.Deaths = 0;
            rec.Health = maxHealth;
            rec.Shield = maxShield;
            rec.IsDead = false;
            rec.LastDamageTime = -99f;
        }

        session.HostBroadcastMatchReset();
        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            HostRespawnPlayer(kv.Value);
        }
    }

    private void HandleClientWelcome(int assignedId, int hostWinScore, List<KeyValuePair<int, string>> roster)
    {
        localPlayerId = assignedId;
        winScore = hostWinScore;

        for (int i = 0; i < roster.Count; i++)
        {
            int pid = roster[i].Key;
            string pname = roster[i].Value;
            EnsurePlayerRecord(pid, pname);
        }

        SpawnLocalAtBestPoint();
        ApplyControlLock();
    }

    private void HandlePlayerJoined(int playerId, string playerName)
    {
        EnsurePlayerRecord(playerId, playerName);
    }

    private void HandlePlayerLeft(int playerId)
    {
        if (Players.TryGetValue(playerId, out PlayerRecord rec))
        {
            if (rec.Avatar != null) Destroy(rec.Avatar.gameObject);
            Players.Remove(playerId);
        }
    }

    private void HandleRemoteState(PlayerNetState state)
    {
        if (state.PlayerId == localPlayerId) return;
        PlayerRecord rec = EnsurePlayerRecord(state.PlayerId, "Askar_" + state.PlayerId);
        if (rec.Avatar != null)
        {
            rec.Avatar.ApplyNetworkState(state);
        }
    }

    private void HandleRemoteFire(int shooterId, Vector3 muzzle, Vector3 target, Vector3 normal, bool hasHit)
    {
        if (shooterId == localPlayerId) return;
        if (Players.TryGetValue(shooterId, out PlayerRecord rec) && rec.Avatar != null)
        {
            rec.Avatar.PlayRemoteShot(muzzle, target, normal, hasHit);
        }
    }

    private void HandleHostHitClaim(int shooterId, int targetId, float damage, bool isHeadshot)
    {
        if (Mode != MatchMode.Host) return;
        HostProcessHit(shooterId, targetId, damage, isHeadshot);
    }

    private void HandleHealthSync(int playerId, float health, float shield, bool isDead)
    {
        if (!Players.TryGetValue(playerId, out PlayerRecord rec)) return;
        ApplyHealthToRecord(rec, health, shield, isDead);
    }

    private void HandleHitConfirm(bool isHeadshot, bool isKill)
    {
        TriggerHitConfirm(isHeadshot, isKill);
    }

    private void HandleKillEvent(int killerId, int victimId, bool isHeadshot, int killerKills, int victimDeaths)
    {
        if (Players.TryGetValue(killerId, out PlayerRecord killer)) killer.Kills = killerKills;
        if (Players.TryGetValue(victimId, out PlayerRecord victim)) victim.Deaths = victimDeaths;
        RecordKillFeed(killerId, victimId, isHeadshot);
    }

    private void HandleRespawn(int playerId, Vector3 pos, float yaw)
    {
        ApplyRespawn(playerId, pos, yaw);
    }

    private void HandleMatchOver(int winnerId)
    {
        TriggerMatchOver(winnerId);
    }

    private void HandleMatchReset()
    {
        IsMatchOver = false;
        WinnerName = string.Empty;
        KillFeed.Clear();
        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            kv.Value.Kills = 0;
            kv.Value.Deaths = 0;
            kv.Value.IsDead = false;
            kv.Value.Health = maxHealth;
            kv.Value.Shield = maxShield;
        }
        if (localHealth != null) localHealth.ResetFull();
        IsLocalDead = false;
        ApplyControlLock();
    }

    private void HandleDisconnected(string reason)
    {
        CleanupMatchState();
        IsFullCampaignSequence = false;
        Mode = MatchMode.Lobby;
        IsPaused = false;
        if (session != null) session.StartLanDiscovery();
        ApplyControlLock();
    }

    private void ApplyHealthToRecord(PlayerRecord rec, float health, float shield, bool isDead)
    {
        rec.Health = health;
        rec.Shield = shield;
        rec.IsDead = isDead;

        if (rec.Id == localPlayerId)
        {
            float total = health + shield;
            if (total < prevLocalVitals - 0.5f)
            {
                DamageFlashAlpha = 0.55f;
                if (uiAudio != null) uiAudio.PlayOneShot(TacticalAudioBank.GetHurtClip(), 0.7f);
            }
            prevLocalVitals = total;

            if (localHealth != null) localHealth.SetVitals(health, shield, isDead);

            bool diedNow = isDead && !IsLocalDead;
            IsLocalDead = isDead;
            if (diedNow)
            {
                DamageFlashAlpha = 0.92f;
                if (uiAudio != null)
                {
                    uiAudio.pitch = 0.78f;
                    uiAudio.PlayOneShot(TacticalAudioBank.GetHurtClip(), 0.95f);
                }
                LocalRespawnTimer = respawnDelay;
                ApplyControlLock();
            }
        }
        else if (rec.Avatar != null)
        {
            rec.Avatar.SetDead(isDead);
        }
    }

    private void ApplyRespawn(int playerId, Vector3 pos, float yaw)
    {
        if (!Players.TryGetValue(playerId, out PlayerRecord rec)) return;
        rec.Health = maxHealth;
        rec.Shield = maxShield;
        rec.IsDead = false;

        if (playerId == localPlayerId)
        {
            IsLocalDead = false;
            LocalRespawnTimer = 0f;
            prevLocalVitals = maxHealth + maxShield;
            if (localHealth != null) localHealth.ResetFull();
            if (localMovement != null) localMovement.TeleportTo(pos, yaw);
            if (fpsWeapon != null) fpsWeapon.ResetMagazine();
            ApplyControlLock();
        }
        else if (rec.Avatar != null)
        {
            rec.Avatar.SetDead(false);
            rec.Avatar.Teleport(pos, yaw);
        }
    }

    public static event System.Action<bool, bool> OnLocalHitFeedback;

    private void TriggerHitConfirm(bool isHeadshot, bool isKill)
    {
        HitmarkerIsHeadshot = isHeadshot;
        HitmarkerIsKill = isKill;
        HitmarkerTimer = isKill ? 0.24f : 0.14f;

        if (uiAudio != null)
        {
            uiAudio.pitch = isKill ? 1.06f : 1.0f;
            uiAudio.PlayOneShot(TacticalAudioBank.GetHitmarkerClip(isHeadshot), isHeadshot ? 0.58f : 0.38f);
        }

        OnLocalHitFeedback?.Invoke(isHeadshot, isKill);
    }

    private void TriggerMatchOver(int winnerId)
    {
        IsMatchOver = true;
        matchRestartTimer = (IsFullCampaignSequence && winnerId == localPlayerId) ? 2.6f : 5.0f;
        if (TeamDeathmatchEnabled && (Mode == MatchMode.Host || Mode == MatchMode.Client))
        {
            WinnerName = GetTeamLabel(GetPlayerTeam(winnerId));
        }
        else
        {
            WinnerName = Players.TryGetValue(winnerId, out PlayerRecord rec) ? rec.Name : ("Askar_" + winnerId);
        }
        ApplyControlLock();
    }

    private void RecordKillFeed(int killerId, int victimId, bool isHeadshot)
    {
        string kName = Players.TryGetValue(killerId, out PlayerRecord k) ? k.Name : ("Askar_" + killerId);
        string vName = Players.TryGetValue(victimId, out PlayerRecord v) ? v.Name : ("Askar_" + victimId);
        string hsTag = isHeadshot ? " [HEADSHOT]" : "";

        KillFeed.Add(new KillFeedEntry
        {
            Text = $"{kName}  ->  {vName}{hsTag}",
            IsHeadshot = isHeadshot,
            ExpireTime = Time.time + 5.5f
        });
        if (KillFeed.Count > 4) KillFeed.RemoveAt(0);
    }

    private PlayerRecord EnsurePlayerRecord(int playerId, string playerName)
    {
        if (Players.TryGetValue(playerId, out PlayerRecord existing))
        {
            if (!string.IsNullOrWhiteSpace(playerName)) existing.Name = playerName;
            return existing;
        }

        PlayerRecord rec = CreateRecord(playerId, playerName);
        Players[playerId] = rec;

        if (playerId != localPlayerId)
        {
            Vector3 pos = PickBestSpawnPoint(out float yaw);
            GameObject go = new GameObject("RemotePlayer_" + playerId);
            RemoteSoldierAvatar avatar = go.AddComponent<RemoteSoldierAvatar>();
            avatar.Initialize(playerId, rec.Name, pos, yaw);
            avatar.ApplyTeamMarker(TeamDeathmatchEnabled && (Mode == MatchMode.Host || Mode == MatchMode.Client), GetPlayerTeam(playerId));
            rec.Avatar = avatar;
        }

        return rec;
    }

    private PlayerRecord CreateRecord(int id, string name)
    {
        return new PlayerRecord
        {
            Id = id,
            Name = name,
            Health = maxHealth,
            Shield = maxShield,
            LastDamageTime = -99f
        };
    }

    private void SpawnLocalAtBestPoint()
    {
        Vector3 pos = PickBestSpawnPoint(out float yaw);
        SpawnLocalAtPosition(pos, yaw);
    }

    private void SpawnLocalAtPosition(Vector3 pos, float yaw)
    {
        IsLocalDead = false;
        LocalRespawnTimer = 0f;
        prevLocalVitals = maxHealth + maxShield;
        if (localHealth != null) localHealth.ResetFull();
        if (localMovement != null) localMovement.TeleportTo(pos, yaw);
        if (fpsWeapon != null) fpsWeapon.ResetMagazine();
    }

    private Vector3 PickBestSpawnPoint(out float yawToCenter)
    {
        int bestIdx = 0;
        float bestMinDist = -1f;

        for (int i = 0; i < SpawnPoints.Length; i++)
        {
            Vector3 candidate = SpawnPoints[i];
            float minDist = 999f;

            foreach (KeyValuePair<int, PlayerRecord> kv in Players)
            {
                if (kv.Value.IsDead) continue;
                Vector3 pPos = kv.Value.Id == localPlayerId && localMovement != null
                    ? localMovement.transform.position
                    : (kv.Value.Avatar != null ? kv.Value.Avatar.transform.position : candidate);
                float d = (pPos - candidate).sqrMagnitude;
                if (d < minDist) minDist = d;
            }

            if (minDist > bestMinDist)
            {
                bestMinDist = minDist;
                bestIdx = i;
            }
        }

        Vector3 chosen = SpawnPoints[bestIdx];
        Vector3 toCenter = new Vector3(-chosen.x, 0f, -chosen.z);
        yawToCenter = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter.normalized).eulerAngles.y : 0f;
        return chosen;
    }

    public Vector3 PickFarSpawnPoint(out float yawToCenter)
    {
        return PickBestSpawnPoint(out yawToCenter);
    }

    /// <summary>Flashbang ko'r qilishi: strength 0..1 (oq ekran, ~1.8 s da so'nadi).</summary>
    public void ApplyFlashBlind(float strength)
    {
        FlashBlindAlpha = Mathf.Clamp01(Mathf.Max(FlashBlindAlpha, strength));
    }

    public void TriggerLocalHitFeedback(bool isHeadshot, bool isKill)
    {
        TriggerHitConfirm(isHeadshot, isKill);
    }

    public void NotifyBotKilled(string botName, bool isHeadshot, bool isStealthKill = false)
    {
        if (IsMatchOver) return;

        string tag = isStealthKill ? " [YASHIRIN]" : (isHeadshot ? " [HEADSHOT]" : "");
        KillFeed.Add(new KillFeedEntry
        {
            Text = $"{LocalPlayerName}  ->  {botName}{tag}",
            IsHeadshot = isHeadshot || isStealthKill,
            ExpireTime = Time.time + 5.5f
        });
        if (KillFeed.Count > 4) KillFeed.RemoveAt(0);

        if (Players.TryGetValue(localPlayerId, out PlayerRecord localRec))
        {
            localRec.Kills++;
            if (Mode == MatchMode.Host && localRec.Kills >= winScore)
            {
                TriggerMatchOver(localPlayerId);
                if (session != null)
                {
                    session.HostBroadcastMatchOver(localPlayerId);
                }
            }
        }

        SessionKills++;
        if (isHeadshot) SessionHeadshots++;
        GameSettingsAndSave.RecordKill(isHeadshot);
        DynamicCombatMusic.TriggerCombatHeat(0.75f);

        if (Mode == MatchMode.Solo)
        {
            CheckArenaClearAndActivateBeacon();
        }
        else if (Mode == MatchMode.Campaign && missionController != null)
        {
            missionController.NotifyBotKilled(botName);
        }
        else if (Mode == MatchMode.OpenCity && openCityController != null)
        {
            openCityController.NotifyBotKilled(botName);
        }
        else if (Mode == MatchMode.NightStealth && nightStealthController != null)
        {
            nightStealthController.NotifyBotKilled(botName);
        }
    }

    public void ApplyLocalDamageFromBot(string botName, float damage, bool isMelee = false, Vector3? attackerPos = null)
    {
        if (IsMatchOver || IsLocalDead || Mode == MatchMode.Lobby) return;
        FlyableHelicopterController activeHeli = FlyableHelicopterController.ActiveFlyingInstance;
        if (activeHeli != null && activeHeli.IsFlying)
        {
            // Uchayotgan zirhli vertolyotda yerdagi yaqin hujumlar va balandlikdagi o'qlar o'yinchining jonini yemaydi:
            if (isMelee || activeHeli.CurrentAltitudeAboveGround >= 3.8f) return;
        }
        if (!Players.TryGetValue(localPlayerId, out PlayerRecord rec)) return;

        float rem = Mathf.Clamp(damage * GameSettingsAndSave.DifficultyDamageMultiplier, 1f, isMelee ? 200f : 90f);
        rec.LastDamageTime = Time.time;
        DynamicCombatMusic.TriggerCombatHeat(0.95f);

        if (attackerPos.HasValue)
        {
            LastDamageSourcePos = attackerPos.Value;
            HasDamageSource = true;
            DamageIndicatorTimer = 1.35f;
        }

        if (rec.Shield > 0f)
        {
            float absorbed = Mathf.Min(rec.Shield, rem);
            rec.Shield -= absorbed;
            rem -= absorbed;
        }
        if (rem > 0f)
        {
            rec.Health = Mathf.Max(0f, rec.Health - rem);
        }

        if (isMelee)
        {
            DamageFlashAlpha = 1.0f;
            if (uiAudio != null)
            {
                uiAudio.pitch = Random.Range(0.95f, 1.05f);
                uiAudio.PlayOneShot(TacticalAudioBank.GetKnifeStabClip(), 0.95f);
            }
        }

        bool killed = rec.Health <= 0f;
        if (killed)
        {
            rec.IsDead = true;
            rec.Deaths++;
            SessionDeaths++;
            string meleeTag = isMelee ? " [PICHOQ]" : "";
            KillFeed.Add(new KillFeedEntry
            {
                Text = $"{botName}  ->  {LocalPlayerName}{meleeTag}",
                IsHeadshot = isMelee,
                ExpireTime = Time.time + 5.5f
            });
            if (KillFeed.Count > 4) KillFeed.RemoveAt(0);
        }

        ApplyHealthToRecord(rec, rec.Health, rec.Shield, killed);
        if (Mode == MatchMode.Host && session != null)
        {
            session.HostBroadcastHealth(rec.Id, rec.Health, rec.Shield, killed);
        }
    }

    /// <summary>
    /// Vertolyot qulashi / portlashi kabi halokatli hodisada o'yinchini zirh va zarar cheklovisiz darhol o'ldiradi.
    /// </summary>
    public void KillLocalPlayerImmediately(string causeName, Vector3? deathSourcePos = null)
    {
        if (IsMatchOver || IsLocalDead || Mode == MatchMode.Lobby) return;
        if (!Players.TryGetValue(localPlayerId, out PlayerRecord rec)) return;

        rec.LastDamageTime = Time.time;
        rec.Shield = 0f;
        rec.Health = 0f;
        rec.IsDead = true;
        rec.Deaths++;
        SessionDeaths++;
        DamageFlashAlpha = 1.0f;
        DynamicCombatMusic.TriggerCombatHeat(1.0f);

        if (deathSourcePos.HasValue)
        {
            LastDamageSourcePos = deathSourcePos.Value;
            HasDamageSource = true;
            DamageIndicatorTimer = 1.8f;
        }

        string label = string.IsNullOrEmpty(causeName) ? "VERTOLYOT HALOKATI" : causeName;
        KillFeed.Add(new KillFeedEntry
        {
            Text = $"{label}  ->  {LocalPlayerName}",
            IsHeadshot = false,
            ExpireTime = Time.time + 6.0f
        });
        if (KillFeed.Count > 4) KillFeed.RemoveAt(0);

        ApplyHealthToRecord(rec, 0f, 0f, true);
        if (Mode == MatchMode.Host && session != null)
        {
            session.HostBroadcastHealth(rec.Id, 0f, 0f, true);
        }
    }

    private void SpawnBots(int count)
    {
        int clamped = Mathf.Clamp(count, 0, BotNames.Length);
        Transform playerTr = localMovement != null ? localMovement.transform : null;

        int startIdx = 0;
        if (clamped >= 2)
        {
            ArenaBotAgent guardA = SpawnSingleBot(BotNames[0], new Vector3(-49.1f, 0.08f, 8.6f), 90f, playerTr);
            ArenaBotAgent guardB = SpawnSingleBot(BotNames[1], new Vector3(-46.9f, 0.08f, 8.6f), 270f, playerTr);
            guardA.SetTalkingPartner(guardB);
            guardB.SetTalkingPartner(guardA);
            startIdx = 2;
        }

        if (clamped >= 4)
        {
            ArenaBotAgent guardC = SpawnSingleBot(BotNames[2], new Vector3(46.9f, 0.08f, 8.6f), 90f, playerTr);
            ArenaBotAgent guardD = SpawnSingleBot(BotNames[3], new Vector3(49.1f, 0.08f, 8.6f), 270f, playerTr);
            guardC.SetTalkingPartner(guardD);
            guardD.SetTalkingPartner(guardC);
            startIdx = 4;
        }

        if (clamped >= 6)
        {
            ArenaBotAgent guardE = SpawnSingleBot(BotNames[4], new Vector3(-1.5f, 0.08f, 68.2f), 90f, playerTr);
            ArenaBotAgent guardF = SpawnSingleBot(BotNames[5], new Vector3(1.5f, 0.08f, 68.2f), 270f, playerTr);
            guardE.SetTalkingPartner(guardF);
            guardF.SetTalkingPartner(guardE);
            startIdx = 6;
        }

        for (int i = startIdx; i < clamped; i++)
        {
            Vector3 pos = SpawnPoints[(i + 1) % SpawnPoints.Length];
            Vector3 toCenter = new Vector3(-pos.x, 0f, -pos.z);
            float yaw = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter.normalized).eulerAngles.y : 0f;
            SpawnSingleBot(BotNames[i], pos, yaw, playerTr);
        }
    }

    private ArenaBotAgent SpawnSingleBot(string botName, Vector3 pos, float yaw, Transform playerTr)
    {
        GameObject botObj = new GameObject(botName);
        ArenaBotAgent bot = botObj.AddComponent<ArenaBotAgent>();
        bot.Initialize(botName, pos, yaw, playerTr);
        Bots.Add(bot);
        return bot;
    }

    private void SpawnArenaMissionBots()
    {
        Transform playerTr = localMovement != null ? localMovement.transform : null;

        // 1-xona (Room_West, -48, 8): 2 ta suhbatlashuvchi askar:
        ArenaBotAgent w1 = SpawnSingleBot(BotNames[0], new Vector3(-49.1f, 0.08f, 8.6f), 90f, playerTr);
        ArenaBotAgent w2 = SpawnSingleBot(BotNames[1], new Vector3(-46.9f, 0.08f, 8.6f), 270f, playerTr);
        w1.NoRespawn = true;
        w2.NoRespawn = true;
        w1.SetAssignedWeapon(WeaponId.AK74M);
        w2.SetAssignedWeapon(WeaponId.Saiga);
        w1.SetTalkingPartner(w2);
        w2.SetTalkingPartner(w1);

        // 2-xona (Room_East, +48, 8): 2 ta suhbatlashuvchi askar:
        ArenaBotAgent e1 = SpawnSingleBot(BotNames[2], new Vector3(46.9f, 0.08f, 8.6f), 90f, playerTr);
        ArenaBotAgent e2 = SpawnSingleBot(BotNames[3], new Vector3(49.1f, 0.08f, 8.6f), 270f, playerTr);
        e1.NoRespawn = true;
        e2.NoRespawn = true;
        e1.SetAssignedWeapon(WeaponId.M16A3);
        e2.SetAssignedWeapon(WeaponId.M4DMR);
        e1.SetTalkingPartner(e2);
        e2.SetTalkingPartner(e1);

        // 3-xona (Room_North, 0, 69): 2 ta elita askar (Snayper + Og'ir zirhli):
        ArenaBotAgent n1 = SpawnSingleBot(BotNames[4], new Vector3(-1.5f, 0.08f, 68.2f), 90f, playerTr);
        ArenaBotAgent n2 = SpawnSingleBot(BotNames[5], new Vector3(1.5f, 0.08f, 68.2f), 270f, playerTr);
        n1.NoRespawn = true;
        n2.NoRespawn = true;
        n1.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        n2.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        n1.SetTalkingPartner(n2);
        n2.SetTalkingPartner(n1);

        // 4-xona (Room_NorthEast, +46, 54): 2 ta qo'riqchi askar (ACR + Og'ir):
        ArenaBotAgent ne1 = SpawnSingleBot(BotNames[6], new Vector3(44.8f, 0.08f, 54.4f), 90f, playerTr);
        ArenaBotAgent ne2 = SpawnSingleBot(BotNames[7], new Vector3(47.2f, 0.08f, 54.4f), 270f, playerTr);
        ne1.NoRespawn = true;
        ne2.NoRespawn = true;
        ne1.SetAssignedWeapon(WeaponId.ACR);
        ne2.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
        ne1.SetTalkingPartner(ne2);
        ne2.SetTalkingPartner(ne1);

        // TO'SIQLAR ORTIDA SHUNCHAKI GAPLASHIB TURGAN 3 JUFT (6 TA) TASHQI ASKAR:
        // O'yinchi oldingi to'siq yo'lagidan (Z = -54..-20) o'tgach yoki o'q uzgach ular qurol olib jang boshlaydi!
        ArenaBotAgent t1a = SpawnSingleBot(BotNames[8], new Vector3(-14.2f, 0.08f, -6.5f), 85f, playerTr);
        ArenaBotAgent t1b = SpawnSingleBot(BotNames[9], new Vector3(-11.8f, 0.08f, -6.2f), 265f, playerTr);
        t1a.NoRespawn = true;
        t1b.NoRespawn = true;
        t1a.SetAssignedWeapon(WeaponId.AK74M);
        t1b.SetAssignedWeapon(WeaponId.M16A3);
        t1a.SetTalkingPartner(t1b);
        t1b.SetTalkingPartner(t1a);

        ArenaBotAgent t2a = SpawnSingleBot(BotNames[10], new Vector3(13.2f, 0.08f, -5.5f), 95f, playerTr);
        ArenaBotAgent t2b = SpawnSingleBot(BotNames[11], new Vector3(15.6f, 0.08f, -5.8f), 275f, playerTr);
        t2a.NoRespawn = true;
        t2b.NoRespawn = true;
        t2a.SetAssignedWeapon(WeaponId.Saiga);
        t2b.SetAssignedWeapon(WeaponId.M4DMR);
        t2a.SetTalkingPartner(t2b);
        t2b.SetTalkingPartner(t2a);

        ArenaBotAgent t3a = SpawnSingleBot(BotNames[12], new Vector3(-1.4f, 0.08f, 38.5f), 90f, playerTr);
        ArenaBotAgent t3b = SpawnSingleBot(BotNames[13], new Vector3(1.4f, 0.08f, 38.5f), 270f, playerTr);
        t3a.NoRespawn = true;
        t3b.NoRespawn = true;
        t3a.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
        t3b.SetAssignedWeapon(WeaponId.ACR);
        t3a.SetTalkingPartner(t3b);
        t3b.SetTalkingPartner(t3a);

        // Shimoliy va yon qanotlarda patrul qiluvchi 4 ta kuchli askar:
        ArenaBotAgent p1 = SpawnSingleBot(BotNames[14], new Vector3(-28f, 0.08f, 24f), 160f, playerTr);
        p1.NoRespawn = true;
        p1.SetAssignedWeapon(WeaponId.AK74M);

        ArenaBotAgent p2 = SpawnSingleBot(BotNames[15], new Vector3(28f, 0.08f, 24f), 200f, playerTr);
        p2.NoRespawn = true;
        p2.SetAssignedWeapon(WeaponId.M4DMR);

        ArenaBotAgent p3 = SpawnSingleBot(BotNames[16], new Vector3(-26f, 0.08f, 52f), 150f, playerTr);
        p3.NoRespawn = true;
        p3.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);

        ArenaBotAgent p4 = SpawnSingleBot(BotNames[17], new Vector3(24f, 0.08f, 52f), 210f, playerTr);
        p4.NoRespawn = true;
        p4.SetAssignedWeapon(WeaponId.Saiga);

        // Kengaytirilgan Arena osmonida 2 ta jangovar dron:
        SpawnArenaDrone(new Vector3(-20f, 5.2f, 28f), playerTr, 120f);
        SpawnArenaDrone(new Vector3( 20f, 5.4f, 50f), playerTr, 130f);

        // Shimoliy va qanot sektorlarida haqiqiy suyak-animatsiyali elita harbiy askarlar (o'yinchoq maxluqlarsiz!):
        ArenaBotAgent flankEast = SpawnSingleBot("ELITA_SHARQ", new Vector3(36f, 0.08f, 34f), 195f, playerTr);
        flankEast.NoRespawn = true;
        flankEast.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Assault);
        flankEast.SetAssignedWeapon(WeaponId.ACR);

        ArenaBotAgent flankWest = SpawnSingleBot("ELITA_GARB", new Vector3(-36f, 0.08f, 34f), 165f, playerTr);
        flankWest.NoRespawn = true;
        flankWest.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);

        ArenaBotAgent northBoss = SpawnSingleBot("ALFA_KOMANDIR", new Vector3(0f, 0.08f, 84f), 180f, playerTr);
        northBoss.NoRespawn = true;
        northBoss.ConfigureCampaignBot(new Vector3(0f, 0.08f, 80f), 14f, 58f, 260f, 110f, true);
        northBoss.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
    }

    private void SpawnArenaDrone(Vector3 pos, Transform target, float hp)
    {
        GameObject dObj = new GameObject("ArenaCombatDrone");
        FlyingCombatDrone drone = dObj.AddComponent<FlyingCombatDrone>();
        drone.Initialize(pos, target, hp);
        arenaDrones.Add(drone);
    }

    private bool AreAllArenaBotsDead()
    {
        if (Bots.Count == 0) return false;
        for (int i = 0; i < Bots.Count; i++)
        {
            if (Bots[i] != null && !Bots[i].IsDead) return false;
        }
        for (int i = 0; i < arenaDrones.Count; i++)
        {
            if (arenaDrones[i] != null && !arenaDrones[i].IsDestroyed) return false;
        }
        return true;
    }

    private void CheckArenaClearAndActivateBeacon()
    {
        if (Mode != MatchMode.Solo || IsArenaBeaconActive) return;
        if (AreAllArenaBotsDead())
        {
            ActivateArenaExitBeacon();
        }
    }

    private void ActivateArenaExitBeacon()
    {
        DestroyArenaExitBeacon();
        IsArenaBeaconActive = true;
        IsArenaPortalOpening = false;
        arenaBeaconAnimTime = 0f;
        arenaPortalOpenTimer = 0f;

        arenaBeaconRoot = new GameObject("Arena_ExitLightBeacon");
        arenaBeaconRoot.transform.position = ArenaBeaconPos;

        Material outerMat = CreateBeaconAdditiveMat(new Color(0.20f, 0.88f, 1.0f, 0.34f));
        Material innerMat = CreateBeaconAdditiveMat(new Color(0.82f, 0.98f, 1.0f, 0.65f));
        Material padMat = CreateBeaconAdditiveMat(new Color(0.26f, 0.92f, 1.0f, 0.52f));
        Material ringLowMat = CreateBeaconAdditiveMat(new Color(0.38f, 0.96f, 1.0f, 0.68f));
        Material ringHighMat = CreateBeaconAdditiveMat(new Color(0.95f, 0.86f, 0.35f, 0.65f));

        arenaBeaconOuterBeam = CreateBeaconCylinder("OuterBeam", arenaBeaconRoot.transform, new Vector3(0f, 18f, 0f), new Vector3(2.3f, 18f, 2.3f), outerMat).transform;
        arenaBeaconInnerBeam = CreateBeaconCylinder("InnerCoreBeam", arenaBeaconRoot.transform, new Vector3(0f, 18f, 0f), new Vector3(0.85f, 18f, 0.85f), innerMat).transform;
        CreateBeaconCylinder("BaseGlowPad", arenaBeaconRoot.transform, new Vector3(0f, 0.03f, 0f), new Vector3(4.6f, 0.03f, 4.6f), padMat);
        arenaBeaconRingLow = CreateBeaconCylinder("RingLow", arenaBeaconRoot.transform, new Vector3(0f, 0.75f, 0f), new Vector3(3.4f, 0.045f, 3.4f), ringLowMat).transform;
        arenaBeaconRingHigh = CreateBeaconCylinder("RingHigh", arenaBeaconRoot.transform, new Vector3(0f, 2.10f, 0f), new Vector3(2.4f, 0.045f, 2.4f), ringHighMat).transform;

        GameObject lightGo = new GameObject("ArenaBeaconPointLight");
        lightGo.transform.SetParent(arenaBeaconRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.8f, 0f);
        arenaBeaconLight = lightGo.AddComponent<Light>();
        arenaBeaconLight.type = LightType.Point;
        arenaBeaconLight.color = new Color(0.38f, 0.94f, 1.0f);
        arenaBeaconLight.range = 24f;
        arenaBeaconLight.intensity = 18f;
        arenaBeaconLight.shadows = LightShadows.None;

        if (uiAudio != null)
        {
            uiAudio.pitch = 1.0f;
            uiAudio.PlayOneShot(TacticalAudioBank.GetLaserGateDownClip(), 0.55f);
        }
    }

    private void UpdateArenaExitBeacon(float dt)
    {
        arenaBeaconAnimTime += dt;
        float pulse = 1f + Mathf.Sin(arenaBeaconAnimTime * 3.8f) * 0.12f;

        if (!IsArenaPortalOpening)
        {
            if (arenaBeaconOuterBeam != null) arenaBeaconOuterBeam.localScale = new Vector3(2.3f * pulse, 18f, 2.3f * pulse);
            if (arenaBeaconInnerBeam != null) arenaBeaconInnerBeam.localScale = new Vector3(0.85f * pulse, 18f, 0.85f * pulse);
            if (arenaBeaconRingLow != null)
            {
                arenaBeaconRingLow.localPosition = new Vector3(0f, 0.75f + Mathf.Sin(arenaBeaconAnimTime * 2.6f) * 0.18f, 0f);
            }
            if (arenaBeaconRingHigh != null)
            {
                arenaBeaconRingHigh.localPosition = new Vector3(0f, 2.10f - Mathf.Sin(arenaBeaconAnimTime * 2.6f) * 0.18f, 0f);
            }

            if (!IsLocalDead && localMovement != null)
            {
                Vector3 delta = localMovement.transform.position - ArenaBeaconPos;
                float horizDistSq = delta.x * delta.x + delta.z * delta.z;
                if (horizDistSq <= 3.1f * 3.1f)
                {
                    IsArenaPortalOpening = true;
                    arenaPortalOpenTimer = 0.70f;
                    if (uiAudio != null)
                    {
                        uiAudio.pitch = 1.12f;
                        uiAudio.PlayOneShot(TacticalAudioBank.GetTerminalHackClip(), 0.90f);
                    }
                }
            }
            return;
        }

        float t = 1f - Mathf.Clamp01(arenaPortalOpenTimer / 0.70f);
        float expand = Mathf.Lerp(1f, 2.8f, t);
        if (arenaBeaconOuterBeam != null) arenaBeaconOuterBeam.localScale = new Vector3(2.3f * expand, 18f, 2.3f * expand);
        if (arenaBeaconInnerBeam != null) arenaBeaconInnerBeam.localScale = new Vector3(0.85f * expand, 18f, 0.85f * expand);
        if (arenaBeaconRingLow != null) arenaBeaconRingLow.localPosition = new Vector3(0f, 0.75f + t * 5.5f, 0f);
        if (arenaBeaconRingHigh != null) arenaBeaconRingHigh.localPosition = new Vector3(0f, 2.10f + t * 5.5f, 0f);
        if (arenaBeaconLight != null) arenaBeaconLight.intensity = Mathf.Lerp(18f, 48f, t);

        arenaPortalOpenTimer -= dt;
        if (arenaPortalOpenTimer <= 0f)
        {
            IsArenaPortalOpening = false;
            AdvanceToMetroFromArena();
        }
    }

    private void DestroyArenaExitBeacon()
    {
        if (arenaBeaconRoot != null)
        {
            Destroy(arenaBeaconRoot);
            arenaBeaconRoot = null;
        }
        for (int i = 0; i < arenaBeaconMats.Count; i++)
        {
            if (arenaBeaconMats[i] != null) Destroy(arenaBeaconMats[i]);
        }
        arenaBeaconMats.Clear();
        arenaBeaconOuterBeam = null;
        arenaBeaconInnerBeam = null;
        arenaBeaconRingLow = null;
        arenaBeaconRingHigh = null;
        arenaBeaconLight = null;
        IsArenaBeaconActive = false;
        IsArenaPortalOpening = false;
    }

    private Material CreateBeaconAdditiveMat(Color col)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
        Material mat = new Material(sh);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        arenaBeaconMats.Add(mat);
        return mat;
    }

    private static GameObject CreateBeaconCylinder(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.layer = 2;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;
        Collider col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        return obj;
    }

    private void UpdateSoloSimulation(float dt)
    {
        if (IsMatchOver)
        {
            matchRestartTimer -= dt;
            if (matchRestartTimer <= 0f)
            {
                if (IsFullCampaignSequence && WinnerName == LocalPlayerName)
                {
                    AdvanceToMetroFromArena();
                    return;
                }

                IsMatchOver = false;
                WinnerName = string.Empty;
                KillFeed.Clear();
                if (Players.TryGetValue(localPlayerId, out PlayerRecord resetRec))
                {
                    resetRec.Kills = 0;
                    resetRec.Deaths = 0;
                    resetRec.Health = maxHealth;
                    resetRec.Shield = maxShield;
                    resetRec.IsDead = false;
                }
                SpawnLocalAtBestPoint();
                for (int i = 0; i < Bots.Count; i++)
                {
                    if (Bots[i] != null) Bots[i].RespawnNow();
                }
                ApplyControlLock();
            }
            return;
        }

        if (!Players.TryGetValue(localPlayerId, out PlayerRecord rec)) return;

        if (rec.IsDead)
        {
            if (LocalRespawnTimer <= 0f)
            {
                if (Mode == MatchMode.Campaign && missionController != null)
                {
                    IsLocalDead = false;
                    LocalRespawnTimer = 0f;
                    prevLocalVitals = maxHealth + maxShield;
                    if (localHealth != null) localHealth.ResetFull();
                    if (localMovement != null) localMovement.TeleportTo(missionController.CurrentCheckpointPos, missionController.CurrentCheckpointYaw);
                    if (fpsWeapon != null) fpsWeapon.RefillAllAmmo();
                }
                else if (Mode == MatchMode.OpenCity && openCityController != null)
                {
                    IsLocalDead = false;
                    LocalRespawnTimer = 0f;
                    prevLocalVitals = maxHealth + maxShield;
                    if (localHealth != null) localHealth.ResetFull();
                    if (localMovement != null) localMovement.TeleportTo(openCityController.CurrentCheckpointPos, openCityController.CurrentCheckpointYaw);
                    if (fpsWeapon != null) fpsWeapon.RefillAllAmmo();
                }
                else if (Mode == MatchMode.NightStealth && nightStealthController != null)
                {
                    IsLocalDead = false;
                    LocalRespawnTimer = 0f;
                    prevLocalVitals = maxHealth + maxShield;
                    if (localHealth != null) localHealth.ResetFull();
                    if (localMovement != null) localMovement.TeleportTo(nightStealthController.CurrentCheckpointPos, nightStealthController.CurrentCheckpointYaw);
                    if (fpsWeapon != null) fpsWeapon.RefillAllAmmo();
                }
                else if (Mode == MatchMode.Survival && survivalController != null)
                {
                    survivalController.TriggerGameOver();
                    return;
                }
                else
                {
                    SpawnLocalAtBestPoint();
                }
                rec.Health = maxHealth;
                rec.Shield = maxShield;
                rec.IsDead = false;
                ApplyControlLock();
            }
            return;
        }

        if (Time.time - rec.LastDamageTime >= shieldRegenDelay &&
            (rec.Shield < maxShield || rec.Health < maxHealth))
        {
            rec.Health = Mathf.Min(maxHealth, rec.Health + 18f * dt);
            rec.Shield = Mathf.Min(maxShield, rec.Shield + shieldRegenRate * dt);
            if (localHealth != null) localHealth.SetVitals(rec.Health, rec.Shield, false);
            prevLocalVitals = rec.Health + rec.Shield;
        }

        if (Mode == MatchMode.Solo)
        {
            if (!IsArenaBeaconActive && Bots.Count > 0)
            {
                CheckArenaClearAndActivateBeacon();
            }
            if (IsArenaBeaconActive)
            {
                UpdateArenaExitBeacon(dt);
            }
        }
    }

    public void RefreshControlLock()
    {
        ApplyControlLock();
    }

    public void AddStimpack(int count = 1)
    {
        StimpacksLeft = Mathf.Clamp(StimpacksLeft + Mathf.Max(1, count), 0, 3);
    }

    public bool TryUseStimpack()
    {
        if (StimpacksLeft <= 0 || IsLocalDead) return false;
        if (!Players.TryGetValue(localPlayerId, out PlayerRecord rec)) return false;
        if (rec.Health >= maxHealth - 1f && rec.Shield >= maxShield - 1f) return false;

        StimpacksLeft--;
        HealLocalPlayer(55f, 30f);
        StimFlashAlpha = 0.85f;
        return true;
    }

    public string GetActiveObjectiveSummary()
    {
        if (Mode == MatchMode.Solo)
        {
            if (IsArenaBeaconActive) return "Barcha dushmanlar yo'q qilindi — markazdagi moviy nurga kiring!";
            int alive = 0;
            for (int i = 0; i < Bots.Count; i++) if (Bots[i] != null && !Bots[i].IsDead) alive++;
            return $"3 ta xona va tashqaridagi barcha askarlarni yo'q qiling (Qoldi: {alive})";
        }
        if (Mode == MatchMode.NightStealth && nightStealthController != null)
        {
            switch (nightStealthController.Stage)
            {
                case NightStealthMissionController.StealthStage.DisableCommNodes:
                    return $"Tungi baza: 2 ta aloqa terminalini o'chiring ({nightStealthController.TerminalsDisabled}/2) | [N] NVG";
                case NightStealthMissionController.StealthStage.PlantRadarC4:
                    return "Markaziy ko'prikdagi Radarga C4 o'rnating [E]";
                case NightStealthMissionController.StealthStage.EscapeCountdown:
                    return $"Portlashgacha {nightStealthController.EscapeCountdown:F1}s — yashil chiqish nuriga yuguring!";
            }
        }
        if (Mode == MatchMode.Survival && survivalController != null)
        {
            return $"Tirik qolish: {survivalController.CurrentWave}-to'lqin | Dushman: {survivalController.EnemiesRemaining} | Balans: ${survivalController.Points}";
        }
        if (Mode == MatchMode.Campaign) return "2/3 Metro Baza: Qorong'i xonalar, Turellar va Bio-Reaktorlardan o'tib, URALda Katta Shaharga chiqing";
        if (Mode == MatchMode.OpenCity) return "3/3 Katta Shahar: Oxirgi shahar missiyalarini bajarib, vertolyotda evakuatsiya qiling";
        return "Taktik jang maydoni";
    }

    public void HealLocalPlayer(float hpAdd, float shieldAdd)
    {
        if (!Players.TryGetValue(localPlayerId, out PlayerRecord rec) || rec.IsDead) return;
        rec.Health = Mathf.Min(maxHealth, rec.Health + hpAdd);
        rec.Shield = Mathf.Min(maxShield, rec.Shield + shieldAdd);
        if (localHealth != null) localHealth.SetVitals(rec.Health, rec.Shield, false);
        prevLocalVitals = rec.Health + rec.Shield;
    }

    public void RefillLocalMagazine()
    {
        if (fpsWeapon != null) fpsWeapon.RefillAllAmmo();
    }

    private void ApplyControlLock()
    {
        bool missionFinished = (missionController != null && missionController.IsMissionComplete) ||
                               (openCityController != null && openCityController.IsMissionComplete) ||
                               (nightStealthController != null && nightStealthController.IsMissionComplete) ||
                               (survivalController != null && survivalController.IsGameOver);
        // Mashina/vertolyot haydash alohida holat: ApplyControlLock inputni QAYTA YOQMASLIGI kerak:
        bool operatingVehicle = (missionController != null && missionController.IsPlayerDrivingEscapeCar) ||
                                (openCityController != null && openCityController.IsPlayerOperatingVehicle);
        bool canPlay = Mode != MatchMode.Lobby && !StageLoadingOverlay.IsLoading && !IsPaused && !IsLocalDead && !IsMatchOver && !missionFinished && !operatingVehicle &&
                       (Mode != MatchMode.Client || (session != null && session.IsConnected));

        if (localMovement != null) localMovement.InputEnabled = canPlay;
        if (fpsWeapon != null) fpsWeapon.InputEnabled = canPlay;
        if (tpsWeapon != null) tpsWeapon.InputEnabled = canPlay;

        bool lockCursor = canPlay || operatingVehicle;
        Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockCursor;
    }

    private void CleanupMatchState()
    {
        foreach (KeyValuePair<int, PlayerRecord> kv in Players)
        {
            if (kv.Value.Avatar != null)
            {
                Destroy(kv.Value.Avatar.gameObject);
            }
        }
        Players.Clear();
        for (int i = 0; i < Bots.Count; i++)
        {
            if (Bots[i] != null) Destroy(Bots[i].gameObject);
        }
        Bots.Clear();
        for (int i = 0; i < arenaDrones.Count; i++)
        {
            if (arenaDrones[i] != null) Destroy(arenaDrones[i].gameObject);
        }
        arenaDrones.Clear();
        AlliedSquadMember.ClearAllAllies();
        for (int i = EnemyAttackHelicopter.ActiveHostileHelis.Count - 1; i >= 0; i--)
        {
            if (EnemyAttackHelicopter.ActiveHostileHelis[i] != null) Destroy(EnemyAttackHelicopter.ActiveHostileHelis[i].gameObject);
        }
        for (int i = HomingSamMissile.ActiveMissiles.Count - 1; i >= 0; i--)
        {
            if (HomingSamMissile.ActiveMissiles[i] != null) Destroy(HomingSamMissile.ActiveMissiles[i].gameObject);
        }
        for (int i = HostileAirRocket.ActiveRockets.Count - 1; i >= 0; i--)
        {
            if (HostileAirRocket.ActiveRockets[i] != null) Destroy(HostileAirRocket.ActiveRockets[i].gameObject);
        }
        KillFeed.Clear();
        DestroyArenaExitBeacon();
        WeaponPickup.ClearDroppedPickups();
        IsLocalDead = false;
        IsMatchOver = false;
        WinnerName = string.Empty;
        HitmarkerTimer = 0f;
        DamageFlashAlpha = 0f;
        SessionShotsFired = 0;
        SessionShotsHit = 0;
        SessionKills = 0;
        SessionHeadshots = 0;
        SessionDeaths = 0;
        SessionStartTime = Time.time;
    }

    private static string CleanName(string raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        string trimmed = raw.Trim();
        return trimmed.Length > 16 ? trimmed.Substring(0, 16) : trimmed;
    }
}
