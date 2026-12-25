using UnityEngine;

/// <summary>
/// Zero-GC protsedural adaptiv musiqa tizimi:
/// - Tinch / Maxfiy holatda sokin past pulsatsiyali musiqa
/// - Otishma va hujum paytida ritmik jangovar musiqa avtomatik kuchayadi
/// </summary>
public class DynamicCombatMusic : MonoBehaviour
{
    private static DynamicCombatMusic instance;

    private AudioSource calmSource;
    private AudioSource actionSource;
    private AudioClip calmClip;
    private AudioClip actionClip;

    private float combatHeat;
    private float calmBlend = 1f;
    private float actionBlend;
    private bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    public static void TriggerCombatHeat(float amount = 1.0f)
    {
        if (instance == null) return;
        instance.combatHeat = Mathf.Clamp01(Mathf.Max(instance.combatHeat, amount));
    }

    public static void NotifySettingsChanged()
    {
        if (instance != null)
        {
            instance.UpdateVolumesImmediate(0.05f);
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
    }

    void Start()
    {
        calmClip = CreateCalmLoopClip();
        actionClip = CreateCombatLoopClip();

        calmSource = gameObject.AddComponent<AudioSource>();
        calmSource.playOnAwake = false;
        calmSource.spatialBlend = 0f;
        calmSource.loop = true;
        calmSource.clip = calmClip;
        calmSource.volume = 0f;

        actionSource = gameObject.AddComponent<AudioSource>();
        actionSource.playOnAwake = false;
        actionSource.spatialBlend = 0f;
        actionSource.loop = true;
        actionSource.clip = actionClip;
        actionSource.volume = 0f;

        calmSource.Play();
        actionSource.Play();
        initialized = true;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (calmClip != null) Destroy(calmClip);
        if (actionClip != null) Destroy(actionClip);
    }

    void Update()
    {
        if (!initialized) return;
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        if (combatHeat > 0f)
        {
            combatHeat = Mathf.Max(0f, combatHeat - dt * 0.145f);
        }

        UpdateVolumesImmediate(dt);
    }

    private void UpdateVolumesImmediate(float dt)
    {
        if (!initialized || calmSource == null || actionSource == null) return;

        GameSettingsAndSave.EnsureLoaded();
        float userMusicVol = GameSettingsAndSave.MusicVolume;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool inLobby = mgr == null || mgr.Mode == MatchMode.Lobby;
        bool pausedOrLoading = mgr != null && (mgr.IsPaused || StageLoadingOverlay.IsLoading || mgr.IsLocalDead);

        float masterMul = inLobby ? 0.25f : (pausedOrLoading ? 0.30f : 1.0f);
        float targetAction = inLobby ? 0f : Mathf.Clamp01(combatHeat * 1.15f);
        float targetCalm = inLobby ? 0.45f : Mathf.Lerp(0.65f, 0.22f, targetAction);

        float lerpSpeed = Mathf.Clamp01(dt * 3.2f);
        calmBlend = Mathf.Lerp(calmBlend, targetCalm, lerpSpeed);
        actionBlend = Mathf.Lerp(actionBlend, targetAction, lerpSpeed);

        calmSource.volume = userMusicVol * 0.42f * masterMul * calmBlend;
        actionSource.volume = userMusicVol * 0.48f * masterMul * actionBlend;
    }

    private static AudioClip CreateCalmLoopClip()
    {
        const int sampleRate = 22050;
        const float duration = 4.0f;
        int len = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[len];

        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sampleRate;
            float fadeEdge = Mathf.Min(1f, Mathf.Min(t, duration - t) * 20f);

            float bass = Mathf.Sin(t * 2f * Mathf.PI * 55f) * 0.28f;
            float fifth = Mathf.Sin(t * 2f * Mathf.PI * 82.4f) * 0.16f;
            float pad = Mathf.Sin(t * 2f * Mathf.PI * 110f + Mathf.Sin(t * 2f * Mathf.PI * 0.5f) * 0.4f) * 0.12f;

            float pulsePhase = (t * 1.0f) % 1.0f;
            float pulseEnv = Mathf.Exp(-pulsePhase * 6.5f);
            float sonar = Mathf.Sin(t * 2f * Mathf.PI * 164.8f) * pulseEnv * 0.14f;

            data[i] = Mathf.Clamp((bass + fifth + pad + sonar) * fadeEdge, -0.75f, 0.75f);
        }

        AudioClip clip = AudioClip.Create("CalmTacticalLoop", len, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateCombatLoopClip()
    {
        const int sampleRate = 22050;
        const float duration = 4.0f;
        int len = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[len];

        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sampleRate;
            float fadeEdge = Mathf.Min(1f, Mathf.Min(t, duration - t) * 20f);

            // 120 BPM (2 zarba / soniya, 16-chi notalar)
            float barPos = (t * 2.0f) % 4.0f;
            float beatFrac = (t * 2.0f) % 1.0f;
            float subFrac = (t * 4.0f) % 1.0f;

            // Kick drum:
            float kickEnv = Mathf.Exp(-beatFrac * 14f);
            float kickFreq = Mathf.Lerp(120f, 44f, Mathf.Min(1f, beatFrac * 8f));
            float kick = Mathf.Sin(beatFrac * 2f * Mathf.PI * kickFreq) * kickEnv * 0.42f;

            // Pulsing synth bass (D minor -> C -> A# -> C):
            float rootFreq = barPos < 1.5f ? 73.42f : (barPos < 2.5f ? 65.41f : (barPos < 3.5f ? 58.27f : 65.41f));
            float bassEnv = Mathf.Exp(-subFrac * 7.5f);
            float rawSaw = ((t * rootFreq) % 1.0f) * 2f - 1f;
            float subSine = Mathf.Sin(t * 2f * Mathf.PI * rootFreq);
            float bass = (rawSaw * 0.16f + subSine * 0.28f) * (0.4f + 0.6f * bassEnv);

            // Tension lead pulse:
            float leadFreq = rootFreq * 3.0f;
            float lead = Mathf.Sin(t * 2f * Mathf.PI * leadFreq) * Mathf.Exp(-subFrac * 9.0f) * 0.12f;

            data[i] = Mathf.Clamp((kick + bass + lead) * fadeEdge, -0.82f, 0.82f);
        }

        AudioClip clip = AudioClip.Create("CombatActionLoop", len, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
