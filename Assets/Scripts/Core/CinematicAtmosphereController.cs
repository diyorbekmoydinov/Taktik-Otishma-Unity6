using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Kino darajasidagi URP Post-Processing (ACES Filmic Tonemapping, Bloom, Color Grading, Vignette, Chromatic Aberration),
/// atmosferali masofa tumani (Fog), havodagi nozik chang/uchqun zarralari va past jonda yurak urishi tizimi (60 FPS safe).
/// </summary>
public class CinematicAtmosphereController : MonoBehaviour
{
    public static CinematicAtmosphereController Instance { get; private set; }

    private Volume globalVolume;
    private VolumeProfile profile;
    private Tonemapping tonemapping;
    private Bloom bloom;
    private ColorAdjustments colorAdj;
    private SplitToning splitToning;
    private WhiteBalance whiteBalance;
    private LiftGammaGain liftGammaGain;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private Vignette vignette;
    private ChromaticAberration chromAb;

    private float explosionPunch;
    private ParticleSystem ambientDustPs;
    private Camera cachedCam;
    private MatchMode lastAppliedMode = (MatchMode)(-1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null || FindAnyObjectByType<CinematicAtmosphereController>() != null) return;
        GameObject go = new GameObject("CinematicAtmosphereController");
        go.AddComponent<CinematicAtmosphereController>();
    }

    public static void TriggerExplosionPunch(float intensity = 1.0f)
    {
        if (Instance != null)
        {
            Instance.explosionPunch = Mathf.Clamp(Instance.explosionPunch + intensity, 0f, 1.4f);
        }
    }

    public static void ReapplyCurrentMode()
    {
        if (Instance != null)
        {
            ArenaMatchManager mgr = ArenaMatchManager.Instance;
            MatchMode curMode = mgr != null ? mgr.Mode : MatchMode.Solo;
            Instance.lastAppliedMode = curMode;
            Instance.ApplyModeAtmosphere(curMode);
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        SetupGlobalPostProcessing();
        SetupAtmosphericDustParticles();
    }

    private void SetupGlobalPostProcessing()
    {
        GameObject volObj = new GameObject("AAA_GlobalPostVolume");
        volObj.transform.SetParent(transform, false);
        globalVolume = volObj.AddComponent<Volume>();
        globalVolume.isGlobal = true;
        globalVolume.priority = 200f;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        globalVolume.profile = profile;

        tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.Override(TonemappingMode.ACES);

        bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.22f);
        bloom.scatter.Override(0.60f);
        bloom.highQualityFiltering.Override(false);
        bloom.tint.Override(Color.white);

        colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.postExposure.Override(0.08f);
        colorAdj.contrast.Override(12f);
        colorAdj.saturation.Override(6f);
        colorAdj.colorFilter.Override(Color.white);

        // URP SplitToning da 0.5 kulrang — neytral markaz (sariq filtr bermasligi uchun 0.5 atrofida ushlanadi):
        splitToning = profile.Add<SplitToning>(true);
        splitToning.shadows.Override(new Color(0.48f, 0.50f, 0.53f, 1f));
        splitToning.highlights.Override(new Color(0.51f, 0.505f, 0.50f, 1f));
        splitToning.balance.Override(0f);

        whiteBalance = profile.Add<WhiteBalance>(true);
        whiteBalance.temperature.Override(0f);
        whiteBalance.tint.Override(0f);

        liftGammaGain = profile.Add<LiftGammaGain>(true);
        liftGammaGain.lift.Override(new Vector4(1f, 1f, 1f, -0.006f));
        liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, 0.004f));
        liftGammaGain.gain.Override(new Vector4(1f, 1f, 1f, 0.008f));

        shadowsMidtonesHighlights = profile.Add<ShadowsMidtonesHighlights>(true);
        shadowsMidtonesHighlights.shadows.Override(new Vector4(0.99f, 1f, 1.01f, 0f));
        shadowsMidtonesHighlights.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
        shadowsMidtonesHighlights.highlights.Override(new Vector4(1f, 1f, 1f, 0f));

        vignette = profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.03f, 0.04f, 0.06f));
        vignette.intensity.Override(0.14f);
        vignette.smoothness.Override(0.50f);

        chromAb = profile.Add<ChromaticAberration>(true);
        chromAb.intensity.Override(0f);
    }

    private void SetupAtmosphericDustParticles()
    {
        GameObject psGo = new GameObject("AAA_AtmosphericDust");
        psGo.transform.SetParent(transform, false);
        ambientDustPs = psGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ambientDustPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
        main.maxParticles = 42;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new Color(1.0f, 0.96f, 0.88f, 0.24f);

        ParticleSystem.EmissionModule em = ambientDustPs.emission;
        em.rateOverTime = 7.5f;

        ParticleSystem.ShapeModule shape = ambientDustPs.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22f, 8f, 22f);

        ParticleSystem.ColorOverLifetimeModule col = ambientDustPs.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.25f), new GradientAlphaKey(0.28f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer psr = ambientDustPs.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = TacticalVfxBank.CreateSoftParticleMaterial(new Color(1f, 0.96f, 0.90f, 0.42f), additive: false);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (cachedCam == null)
        {
            cachedCam = Camera.main;
            if (cachedCam != null)
            {
                UniversalAdditionalCameraData camData = cachedCam.GetUniversalAdditionalCameraData();
                if (camData != null && !camData.renderPostProcessing)
                {
                    camData.renderPostProcessing = true;
                }
            }
        }

        if (cachedCam != null && ambientDustPs != null)
        {
            ambientDustPs.transform.position = cachedCam.transform.position + cachedCam.transform.forward * 6f;
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        MatchMode curMode = mgr != null ? mgr.Mode : MatchMode.Solo;
        if (curMode != lastAppliedMode)
        {
            lastAppliedMode = curMode;
            ApplyModeAtmosphere(curMode);
        }

        // Portlash zarbasi (Chromatic Aberration + Bloom pulsatsiyasi):
        if (explosionPunch > 0f)
        {
            explosionPunch = Mathf.MoveTowards(explosionPunch, 0f, dt * 2.4f);
        }

        // Past jon (HP < 45) paytida qizil Vignette, rang xiralashishi va yurak urishi:
        float lowHp01 = 0f;
        bool aliveInCombat = mgr != null && !mgr.IsLocalDead && !mgr.IsPaused && mgr.Mode != MatchMode.Lobby && !StageLoadingOverlay.IsLoading;
        if (aliveInCombat && mgr.localHealth != null)
        {
            float hp = mgr.localHealth.CurrentHealth;
            if (hp < 45f)
            {
                lowHp01 = Mathf.Clamp01((45f - hp) / 40f);
            }
        }

        float pulse = lowHp01 > 0.01f ? (0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(5.5f, 11.0f, lowHp01))) : 0f;

        if (vignette != null)
        {
            Color baseVigCol = curMode == MatchMode.Campaign ? new Color(0.02f, 0.03f, 0.05f) : new Color(0.03f, 0.04f, 0.06f);
            Color targetVigCol = Color.Lerp(baseVigCol, new Color(0.74f, 0.03f, 0.02f), lowHp01);
            vignette.color.Override(targetVigCol);
            float baseVig = curMode == MatchMode.Campaign ? 0.20f : (curMode == MatchMode.OpenCity ? 0.15f : 0.14f);
            float targetVigInt = baseVig + lowHp01 * (0.28f + pulse * 0.12f) + explosionPunch * 0.14f;
            vignette.intensity.Override(Mathf.Clamp(targetVigInt, 0.12f, 0.62f));
        }

        if (colorAdj != null)
        {
            float baseSat = curMode == MatchMode.Campaign ? 5f : (curMode == MatchMode.OpenCity ? 8f : 6f);
            colorAdj.saturation.Override(Mathf.Lerp(baseSat, -38f, lowHp01));
        }

        if (bloom != null)
        {
            float baseBloom = curMode == MatchMode.Campaign ? 0.32f : (curMode == MatchMode.OpenCity ? 0.25f : 0.22f);
            bloom.intensity.Override(baseBloom + explosionPunch * 0.55f);
        }

        if (chromAb != null)
        {
            chromAb.intensity.Override(Mathf.Clamp01(explosionPunch * 0.42f + lowHp01 * 0.14f));
        }
    }

    private void ApplyModeAtmosphere(MatchMode mode)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        if (mode == MatchMode.Campaign)
        {
            // 02 METRO — tiniq po'lat-ko'k yer osti muhiti, aniq dushman konturlari va yumshoq shift nuri (sariq tumansiz):
            RenderSettings.fogColor = new Color(0.055f, 0.075f, 0.095f);
            RenderSettings.fogDensity = 0.0072f;
            if (colorAdj != null)
            {
                colorAdj.postExposure.Override(0.14f);
                colorAdj.contrast.Override(15f);
                colorAdj.colorFilter.Override(Color.white);
            }
            if (splitToning != null)
            {
                splitToning.shadows.Override(new Color(0.46f, 0.49f, 0.53f, 1f));
                splitToning.highlights.Override(new Color(0.52f, 0.51f, 0.49f, 1f));
                splitToning.balance.Override(-4f);
            }
            if (whiteBalance != null)
            {
                whiteBalance.temperature.Override(-4f);
                whiteBalance.tint.Override(0f);
            }
            if (bloom != null)
            {
                bloom.threshold.Override(0.95f);
                bloom.tint.Override(new Color(1.0f, 0.97f, 0.93f));
            }
            if (liftGammaGain != null)
            {
                liftGammaGain.lift.Override(new Vector4(0.98f, 0.99f, 1.01f, -0.012f));
                liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, 0.010f));
                liftGammaGain.gain.Override(new Vector4(1.01f, 1.0f, 0.99f, 0.015f));
            }
            if (shadowsMidtonesHighlights != null)
            {
                shadowsMidtonesHighlights.shadows.Override(new Vector4(0.97f, 0.99f, 1.03f, 0f));
                shadowsMidtonesHighlights.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                shadowsMidtonesHighlights.highlights.Override(new Vector4(1.01f, 1.0f, 0.98f, 0f));
            }
        }
        else if (mode == MatchMode.OpenCity)
        {
            // 03 SHAHAR — tabiiy tiniq kechki quyosh, haqiqiy kulrang asfalt/beton va aniq 2K yumshoq soyalar:
            RenderSettings.fogColor = new Color(0.62f, 0.63f, 0.70f);
            RenderSettings.fogDensity = 0.00125f;
            ApplyOutdoorSunAndAmbient(
                sunRot: Quaternion.Euler(29f, -26f, 0f),
                sunColor: new Color(1.0f, 0.94f, 0.87f),
                sunIntensity: 2.50f,
                shadowStrength: 0.64f,
                skyCol: new Color(0.48f, 0.56f, 0.72f),
                eqCol: new Color(0.60f, 0.58f, 0.60f),
                gndCol: new Color(0.30f, 0.30f, 0.33f),
                ambientIntensity: 1.06f,
                reflectionIntensity: 0.96f);

            if (colorAdj != null)
            {
                colorAdj.postExposure.Override(0.10f);
                colorAdj.contrast.Override(13f);
                colorAdj.colorFilter.Override(Color.white);
            }
            if (splitToning != null)
            {
                splitToning.shadows.Override(new Color(0.47f, 0.49f, 0.53f, 1f));
                splitToning.highlights.Override(new Color(0.52f, 0.51f, 0.495f, 1f));
                splitToning.balance.Override(0f);
            }
            if (whiteBalance != null)
            {
                whiteBalance.temperature.Override(1.5f);
                whiteBalance.tint.Override(0f);
            }
            if (bloom != null)
            {
                bloom.threshold.Override(1.02f);
                bloom.tint.Override(new Color(1.0f, 0.98f, 0.95f));
            }
            if (liftGammaGain != null)
            {
                liftGammaGain.lift.Override(new Vector4(0.99f, 1.0f, 1.01f, -0.008f));
                liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, 0.005f));
                liftGammaGain.gain.Override(new Vector4(1.01f, 1.0f, 0.99f, 0.010f));
            }
            if (shadowsMidtonesHighlights != null)
            {
                shadowsMidtonesHighlights.shadows.Override(new Vector4(0.98f, 0.99f, 1.02f, 0f));
                shadowsMidtonesHighlights.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                shadowsMidtonesHighlights.highlights.Override(new Vector4(1.01f, 1f, 0.99f, 0f));
            }
        }
        else
        {
            // 01 ARENA — toza tabiiy kunduzgi yoritish, haqiqiy kulrang beton, aniq ko'rinadigan askarlar va 2K yumshoq soyalar:
            RenderSettings.fogColor = new Color(0.64f, 0.69f, 0.76f);
            RenderSettings.fogDensity = 0.00180f;
            ApplyOutdoorSunAndAmbient(
                sunRot: Quaternion.Euler(36f, -38f, 0f),
                sunColor: new Color(1.0f, 0.98f, 0.95f),
                sunIntensity: 2.35f,
                shadowStrength: 0.62f,
                skyCol: new Color(0.50f, 0.58f, 0.70f),
                eqCol: new Color(0.56f, 0.57f, 0.59f),
                gndCol: new Color(0.30f, 0.31f, 0.32f),
                ambientIntensity: 1.05f,
                reflectionIntensity: 0.95f);

            if (colorAdj != null)
            {
                colorAdj.postExposure.Override(0.08f);
                colorAdj.contrast.Override(12f);
                colorAdj.colorFilter.Override(Color.white);
            }
            if (splitToning != null)
            {
                splitToning.shadows.Override(new Color(0.48f, 0.50f, 0.53f, 1f));
                splitToning.highlights.Override(new Color(0.51f, 0.505f, 0.50f, 1f));
                splitToning.balance.Override(0f);
            }
            if (whiteBalance != null)
            {
                whiteBalance.temperature.Override(0f);
                whiteBalance.tint.Override(0f);
            }
            if (bloom != null)
            {
                bloom.threshold.Override(1.05f);
                bloom.tint.Override(Color.white);
            }
            if (liftGammaGain != null)
            {
                liftGammaGain.lift.Override(new Vector4(1f, 1f, 1f, -0.006f));
                liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, 0.004f));
                liftGammaGain.gain.Override(new Vector4(1f, 1f, 1f, 0.008f));
            }
            if (shadowsMidtonesHighlights != null)
            {
                shadowsMidtonesHighlights.shadows.Override(new Vector4(0.99f, 1f, 1.01f, 0f));
                shadowsMidtonesHighlights.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                shadowsMidtonesHighlights.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
            }
        }
    }

    private static void ApplyOutdoorSunAndAmbient(
        Quaternion sunRot,
        Color sunColor,
        float sunIntensity,
        float shadowStrength,
        Color skyCol,
        Color eqCol,
        Color gndCol,
        float ambientIntensity,
        float reflectionIntensity)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = skyCol;
        RenderSettings.ambientEquatorColor = eqCol;
        RenderSettings.ambientGroundColor = gndCol;
        RenderSettings.ambientIntensity = ambientIntensity;
        RenderSettings.reflectionIntensity = reflectionIntensity;

        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            Light[] all = FindObjectsByType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].type == LightType.Directional && all[i].enabled)
                {
                    sun = all[i];
                    break;
                }
            }
        }
        if (sun != null)
        {
            sun.transform.rotation = sunRot;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = shadowStrength;
            sun.shadowBias = 0.035f;
            sun.shadowNormalBias = 0.32f;
            RenderSettings.sun = sun;
        }
        DynamicGI.UpdateEnvironment();
    }
}
