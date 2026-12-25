using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// PlayerPrefs asosidagi doimiy o'yin sozlamalari va kampaniya/rekord saqlash tizimi.
/// </summary>
public static class GameSettingsAndSave
{
    private const string KeySens = "SF_MouseSens";
    private const string KeyMasterVol = "SF_MasterVol";
    private const string KeyMusicVol = "SF_MusicVol";
    private const string KeyGraphics = "SF_GraphicsTier";
    private const string KeyDifficulty = "SF_Difficulty";
    private const string KeyFpsFov = "SF_FpsFov";
    private const string KeyShowFps = "SF_ShowFps";
    private const string KeyCallsign = "SF_Callsign";
    private const string KeyHighestStage = "SF_HighestStage";
    private const string KeyTotalKills = "SF_TotalKills";
    private const string KeyTotalHeadshots = "SF_TotalHeadshots";
    private const string KeyBestSurvWave = "SF_BestSurvWave";
    private const string KeyBestSurvScore = "SF_BestSurvScore";

    private static bool loaded;

    public static float MouseSensitivity { get; set; } = 0.14f;
    public static float MasterVolume { get; set; } = 0.85f;
    public static float MusicVolume { get; set; } = 0.35f;
    public static int GraphicsTier { get; set; } = 1; // 0 = Past (Tez), 1 = O'rta, 2 = Yuqori
    public static int Difficulty { get; set; } = 1;   // 0 = Oson, 1 = O'rta, 2 = Qiyin
    public static float FpsFov { get; set; } = 64f;
    public static bool ShowFpsCounter { get; set; } = true;
    public static string PlayerCallsign { get; set; } = "Askar_1";
    public static int HighestStageUnlocked { get; private set; } = 1;
    public static int TotalKills { get; private set; }
    public static int TotalHeadshots { get; private set; }
    public static int BestSurvivalWave { get; private set; }
    public static int BestSurvivalScore { get; private set; }

    public static float DifficultyDamageMultiplier
    {
        get
        {
            EnsureLoaded();
            switch (Difficulty)
            {
                case 0: return 0.70f;
                case 2: return 1.32f;
                default: return 1.0f;
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
    }

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySens, 0.14f), 0.04f, 0.40f);
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, 0.85f));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.35f));
        GraphicsTier = Mathf.Clamp(PlayerPrefs.GetInt(KeyGraphics, 1), 0, 2);
        Difficulty = Mathf.Clamp(PlayerPrefs.GetInt(KeyDifficulty, 1), 0, 2);
        FpsFov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFpsFov, 64f), 58f, 74f);
        ShowFpsCounter = PlayerPrefs.GetInt(KeyShowFps, 1) != 0;
        PlayerCallsign = PlayerPrefs.GetString(KeyCallsign, "Askar_1");
        if (string.IsNullOrWhiteSpace(PlayerCallsign)) PlayerCallsign = "Askar_1";
        HighestStageUnlocked = Mathf.Clamp(PlayerPrefs.GetInt(KeyHighestStage, 1), 1, 4);
        TotalKills = Mathf.Max(0, PlayerPrefs.GetInt(KeyTotalKills, 0));
        TotalHeadshots = Mathf.Max(0, PlayerPrefs.GetInt(KeyTotalHeadshots, 0));
        BestSurvivalWave = Mathf.Max(0, PlayerPrefs.GetInt(KeyBestSurvWave, 0));
        BestSurvivalScore = Mathf.Max(0, PlayerPrefs.GetInt(KeyBestSurvScore, 0));
    }

    public static void Save()
    {
        EnsureLoaded();
        PlayerPrefs.SetFloat(KeySens, Mathf.Clamp(MouseSensitivity, 0.04f, 0.40f));
        PlayerPrefs.SetFloat(KeyMasterVol, Mathf.Clamp01(MasterVolume));
        PlayerPrefs.SetFloat(KeyMusicVol, Mathf.Clamp01(MusicVolume));
        PlayerPrefs.SetInt(KeyGraphics, Mathf.Clamp(GraphicsTier, 0, 2));
        PlayerPrefs.SetInt(KeyDifficulty, Mathf.Clamp(Difficulty, 0, 2));
        PlayerPrefs.SetFloat(KeyFpsFov, Mathf.Clamp(FpsFov, 58f, 74f));
        PlayerPrefs.SetInt(KeyShowFps, ShowFpsCounter ? 1 : 0);
        PlayerPrefs.SetString(KeyCallsign, string.IsNullOrWhiteSpace(PlayerCallsign) ? "Askar_1" : PlayerCallsign.Trim());
        PlayerPrefs.SetInt(KeyHighestStage, HighestStageUnlocked);
        PlayerPrefs.SetInt(KeyTotalKills, TotalKills);
        PlayerPrefs.SetInt(KeyTotalHeadshots, TotalHeadshots);
        PlayerPrefs.SetInt(KeyBestSurvWave, BestSurvivalWave);
        PlayerPrefs.SetInt(KeyBestSurvScore, BestSurvivalScore);
        PlayerPrefs.Save();
    }

    public static void RecordKill(bool isHeadshot = false)
    {
        EnsureLoaded();
        TotalKills++;
        if (isHeadshot) TotalHeadshots++;
        if ((TotalKills % 5) == 0)
        {
            PlayerPrefs.SetInt(KeyTotalKills, TotalKills);
            PlayerPrefs.SetInt(KeyTotalHeadshots, TotalHeadshots);
        }
    }

    public static void UnlockStage(int stage)
    {
        EnsureLoaded();
        int clamped = Mathf.Clamp(stage, 1, 4);
        if (clamped > HighestStageUnlocked)
        {
            HighestStageUnlocked = clamped;
            PlayerPrefs.SetInt(KeyHighestStage, HighestStageUnlocked);
            PlayerPrefs.Save();
        }
    }

    public static void RecordSurvivalResult(int wave, int score)
    {
        EnsureLoaded();
        bool dirty = false;
        if (wave > BestSurvivalWave)
        {
            BestSurvivalWave = wave;
            PlayerPrefs.SetInt(KeyBestSurvWave, BestSurvivalWave);
            dirty = true;
        }
        if (score > BestSurvivalScore)
        {
            BestSurvivalScore = score;
            PlayerPrefs.SetInt(KeyBestSurvScore, BestSurvivalScore);
            dirty = true;
        }
        PlayerPrefs.SetInt(KeyTotalKills, TotalKills);
        if (dirty) PlayerPrefs.Save();
    }

    public static void ApplyRuntimeSettings(PlayerMovement pm = null)
    {
        EnsureLoaded();
        AudioListener.volume = MasterVolume;

        if (pm == null && ArenaMatchManager.Instance != null)
        {
            pm = ArenaMatchManager.Instance.localMovement;
        }
        if (pm != null)
        {
            pm.mouseSensitivity = MouseSensitivity;
        }
        if (ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.cameraRig != null)
        {
            ArenaMatchManager.Instance.cameraRig.fpsFov = Mathf.Clamp(FpsFov, 58f, 74f);
        }
        FpsCounterHud.SetVisible(ShowFpsCounter);

        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            switch (GraphicsTier)
            {
                case 0:
                    urp.renderScale = 0.82f;
                    urp.shadowDistance = 28f;
                    urp.msaaSampleCount = 1;
                    break;
                case 2:
                    urp.renderScale = 1.0f;
                    urp.shadowDistance = 72f;
                    urp.msaaSampleCount = 4;
                    break;
                default:
                    urp.renderScale = 0.96f;
                    urp.shadowDistance = 54f;
                    urp.msaaSampleCount = 4;
                    break;
            }
        }

        QualitySettings.lodBias = GraphicsTier == 0 ? 0.75f : (GraphicsTier == 2 ? 1.25f : 1.0f);
        QualitySettings.softParticles = false;
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadows = GraphicsTier == 0 ? UnityEngine.ShadowQuality.HardOnly : UnityEngine.ShadowQuality.All;
        Application.targetFrameRate = GraphicsTier == 2 ? 120 : 60;
        DynamicCombatMusic.NotifySettingsChanged();
    }
}
